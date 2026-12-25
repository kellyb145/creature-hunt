using System;
using CreatureHunt.Core;
using UnityEngine;

namespace CreatureHunt.Game
{
    /// <summary>
    /// The fat arrow low on the screen. It lies flat like a compass and turns on the spot. Its white edge keeps it clear of a
    /// floor of any color.
    /// </summary>
    public sealed class ArrowView : IDisposable
    {
        const float Away = 2f, Size = 0.27f;

        // How high its middle is, as a part of the screen from the bottom.
        const float Height = 0.165f;
        const float Tilt = 48;
        const float SecondsToTurn = 0.12f, SecondsToChange = 0.25f;
        internal static readonly Color32 Orange = new Color32(255, 122, 20, 255), White = new Color32(255, 255, 255, 255);

        readonly Stage stage;
        readonly Transform root, arrow;
        readonly Mesh mesh;
        float turn, turning, time;

        // From 0 to 1, as it comes and goes.
        float shown;

        public bool IsVisible => shown > 0;

        /// <summary>Which way it points now, in degrees to the right of straight ahead.</summary>
        public float Degrees => Mathf.DeltaAngle(0, turn);

        public ArrowView(Stage stage, Material material)
        {
            this.stage = stage;
            root = new GameObject("Arrow").transform;
            arrow = Stage.MakeThing("Pointer", mesh = MakeArrow(), material).transform;
            arrow.SetParent(root, false);
            stage.Add(root.gameObject);
            root.gameObject.SetActive(false);
        }

        public void Tick(bool isWanted, float degrees, float seconds)
        {
            time += seconds;
            if (shown == 0)
            {
                turn = degrees;
                turning = 0;
            }
            shown = Mathf.MoveTowards(shown, isWanted ? 1 : 0, seconds / SecondsToChange);
            root.gameObject.SetActive(shown > 0);
            if (shown == 0)
                return;
            if (isWanted && seconds > 0)
                turn = Mathf.SmoothDampAngle(turn, degrees, ref turning, SecondsToTurn, Mathf.Infinity, seconds);

            root.localPosition = new Vector3(0, (Height * 2 - 1) * stage.HalfView(Away).y, Away);
            root.localRotation = Quaternion.Euler(-Tilt, 0, 0);
            root.localScale = Vector3.one * (Size * Mathf.SmoothStep(0, 1, shown));
            arrow.localRotation = Quaternion.Euler(0, turn, 0);
            // It nudges the way it points, as if to say: come on.
            float nudge = 0.06f * Mathf.Max(0, Mathf.Sin(time * 5));
            arrow.localPosition = arrow.localRotation * Vector3.forward * nudge;
        }

        public void HideAtOnce()
        {
            shown = 0;
            root.gameObject.SetActive(false);
        }

        static Mesh MakeArrow()
        {
            var shape = new SoftMesh { Gloss = 0.3f };
            AddArrow(shape, 0.09f, 0, 0.13f, White);
            AddArrow(shape, 0, 0.05f, 0.26f, Orange);
            return shape.ToMesh("Arrow");
        }

        // A head and a tail that run into each other. Wider makes both reach further out on all sides.
        static void AddArrow(SoftMesh shape, float wider, float bottom, float top, Color32 color)
        {
            float w = wider;
            var head = new[] { new Vector2(-0.56f - w * 1.9f, -0.02f - w), new Vector2(0, 0.66f + w * 1.7f), new Vector2(0.56f + w * 1.9f, -0.02f - w) };
            var tail = new[] { new Vector2(-0.21f - w, -0.62f - w), new Vector2(-0.21f - w, 0.12f), new Vector2(0.21f + w, 0.12f), new Vector2(0.21f + w, -0.62f - w) };
            shape.AddSlab(SoftMesh.Rounded(head, 0.16f), bottom, top, 0.16f, color);
            shape.AddSlab(SoftMesh.Rounded(tail, 0.12f), bottom, top - 0.005f, 0.16f, color);
        }

        public void Dispose()
        {
            Clear.Away(mesh);
            // When the program closes, the stage may be gone before.
            if (root != null)
                Clear.Away(root.gameObject);
        }
    }
}
