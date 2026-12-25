using System;
using System.Collections.Generic;
using CreatureHunt.Core;
using UnityEngine;

namespace CreatureHunt.Game
{
    /// <summary>Paw marks on the floor that lead to a creature. The few there can be are made once and used again.</summary>
    public sealed class FootprintTrail : IDisposable
    {
        const int Most = 5;
        const float AboveFloor = 0.004f;
        const float SecondsApart = 0.13f, SecondsToGrow = 0.22f;
        const float SecondsToMove = 0.12f;
        static readonly Color32 Pink = new Color32(236, 52, 130, 255), White = new Color32(255, 255, 255, 255);

        readonly Mesh mesh;
        readonly GameObject root;
        readonly Transform[] marks = new Transform[Most];
        readonly Vector3[] places = new Vector3[Most], speeds = new Vector3[Most];
        readonly float[] turns = new float[Most];
        IReadOnlyList<Vec3> shown;
        int count;
        int? target;
        float time;

        /// <summary>How many marks can be seen now.</summary>
        public int Visible
        {
            get
            {
                int visible = 0;
                foreach (Transform mark in marks)
                    if (root.activeSelf && mark.gameObject.activeSelf && mark.localScale.x > 0)
                        visible++;
                return visible;
            }
        }

        public FootprintTrail(Transform space, Material material)
        {
            mesh = MakePaw();
            root = new GameObject("Footprints");
            root.transform.SetParent(space, false);
            for (int i = 0; i < Most; i++)
            {
                marks[i] = Stage.MakeThing("Footprint", mesh, material).transform;
                marks[i].SetParent(root.transform, false);
            }
            root.SetActive(false);
        }

        /// <param name="child">Where the child is, in the room's space.</param>
        public void Tick(Hints hints, Vec3 child, float seconds)
        {
            time += seconds;
            root.SetActive(hints.Footprints.Count > 0);
            if (!root.activeSelf)
            {
                shown = null;
                target = null;
                return;
            }
            bool isNew = target != hints.TargetId;
            if (isNew)
            {
                target = hints.TargetId;
                time = 0;
                count = 0;
            }
            if (shown != hints.Footprints)
                Lay(hints.Footprints, child);
            for (int i = 0; i < Most; i++)
            {
                marks[i].gameObject.SetActive(i < count);
                if (i >= count)
                    continue;
                // One after the other, so that they seem to walk to the creature.
                float grown = Mathf.Clamp01((time - i * SecondsApart) / SecondsToGrow);
                marks[i].localScale = Vector3.one * (grown * (1 + 0.35f * Mathf.Sin(grown * Mathf.PI)));
                if (seconds > 0)
                    marks[i].localPosition = Vector3.SmoothDamp(marks[i].localPosition, places[i], ref speeds[i], SecondsToMove, Mathf.Infinity, seconds);
                marks[i].localRotation = Quaternion.Euler(0, turns[i], 0);
            }
        }

        void Lay(IReadOnlyList<Vec3> prints, Vec3 child)
        {
            shown = prints;
            int before = count;
            count = Mathf.Min(prints.Count, Most);
            Vector3 last = RoomSpace.ToUnity(child);
            for (int i = 0; i < count; i++)
            {
                places[i] = RoomSpace.ToUnity(prints[i]) + Vector3.up * AboveFloor;
                Vector3 way = places[i] - last;
                turns[i] = Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg + (i % 2 == 0 ? -10 : 10);
                last = places[i];
                if (i < before)
                    continue;
                marks[i].localPosition = places[i];
                speeds[i] = Vector3.zero;
            }
        }

        // One paw 17 cm wide: a big pad and four toes, pink on white, a centimeter high.
        static Mesh MakePaw()
        {
            var shape = new SoftMesh { Gloss = 0.15f };
            foreach ((float wider, float low, float high, Color32 color) in new[] { (0.011f, 0f, 0.004f, White), (0f, 0.0045f, 0.006f, Pink) })
            {
                shape.AddCushion(new Vector3(0, low, -0.028f), 0.052f + wider, 0.042f + wider, high, 0, color, 18);
                foreach (int side in new[] { -1, 1 })
                {
                    shape.AddCushion(new Vector3(side * 0.024f, low, 0.054f), 0.017f + wider, 0.025f + wider, high, side * 6, color);
                    shape.AddCushion(new Vector3(side * 0.062f, low, 0.022f), 0.016f + wider, 0.023f + wider, high, side * 24, color);
                }
            }
            return shape.ToMesh("Footprint");
        }

        public void Dispose()
        {
            Clear.Away(mesh);
            Clear.Away(root);
        }
    }
}
