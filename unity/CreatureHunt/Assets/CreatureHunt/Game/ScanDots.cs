using System;
using CreatureHunt.Core;
using UnityEngine;

namespace CreatureHunt.Game
{
    /// <summary>Soft dots on the floor where creatures could hide, that spread out during a scan as somebody walks.</summary>
    public sealed class ScanDots : IDisposable
    {
        const float Radius = 0.075f, Thick = 0.006f;
        static readonly Color32 Mint = new Color32(120, 235, 170, 255);

        readonly GameObject holder;
        Mesh mesh;
        RoomModel shown;

        public int Count { get; private set; }

        public ScanDots(Transform space, Material material)
        {
            holder = Stage.MakeThing("Scan dots", null, material);
            holder.transform.SetParent(space, false);
        }

        public void Tick(HuntGame game)
        {
            holder.SetActive(game.Phase == GamePhase.Scanning && game.Look.Tracking);
            if (shown == game.Checked)
                return;
            shown = game.Checked;
            Count = shown?.Ways.HidingPlaces.Count ?? 0;
            var shape = new SoftMesh();
            for (int i = 0; i < Count; i++)
                shape.AddCushion(RoomSpace.ToUnity(shown.Ways.HidingPlaces[i]), Radius, Radius, Thick, 0, Mint, 16);
            Clear.Away(mesh);
            mesh = shape.ToMesh("Scan dots");
            holder.GetComponent<MeshFilter>().sharedMesh = mesh;
        }

        public void Dispose()
        {
            Clear.Away(mesh);
            if (holder != null)
                Clear.Away(holder);
        }
    }
}
