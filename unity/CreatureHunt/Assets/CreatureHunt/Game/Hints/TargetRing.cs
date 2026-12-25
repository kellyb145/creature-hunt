using System;
using UnityEngine;

namespace CreatureHunt.Game
{
    /// <summary>A ring on the floor round the creature, in place of the arrow once the child is close: it is here, touch it.</summary>
    public sealed class TargetRing : IDisposable
    {
        const float Radius = 0.42f, AboveFloor = 0.03f;
        const float SecondsToChange = 0.3f;

        readonly Mesh mesh;
        readonly Transform ring;
        float shown, time;

        public bool IsVisible => shown > 0;

        public TargetRing(Transform space, Material material)
        {
            var shape = new SoftMesh { Gloss = 0.3f };
            shape.AddRing(Vector3.zero, Radius, 0.034f, 40, 8, ArrowView.White);
            shape.AddRing(Vector3.up * 0.018f, Radius, 0.024f, 40, 8, ArrowView.Orange);
            mesh = shape.ToMesh("Ring");
            ring = Stage.MakeThing("Ring", mesh, material).transform;
            ring.SetParent(space, false);
            ring.gameObject.SetActive(false);
        }

        /// <param name="place">Where the creature is, or null for no ring.</param>
        public void Tick(Vector3? place, float seconds)
        {
            time += seconds;
            if (place != null && ring.localPosition != place.Value + Vector3.up * AboveFloor)
            {
                ring.localPosition = place.Value + Vector3.up * AboveFloor;
                shown = 0;
            }
            shown = Mathf.MoveTowards(shown, place != null ? 1 : 0, seconds / SecondsToChange);
            ring.gameObject.SetActive(shown > 0);
            ring.localScale = Vector3.one * (Mathf.SmoothStep(0, 1, shown) * (1 + 0.05f * Mathf.Sin(time * 6)));
        }

        /// <summary>For when the iPad does not know its place any more or the hunt is over: nothing may stay in the room.</summary>
        public void HideAtOnce()
        {
            shown = 0;
            ring.gameObject.SetActive(false);
        }

        public void Dispose()
        {
            Clear.Away(mesh);
            if (ring != null)
                Clear.Away(ring.gameObject);
        }
    }
}
