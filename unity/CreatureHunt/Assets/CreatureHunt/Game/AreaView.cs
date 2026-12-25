using System.Collections.Generic;
using CreatureHunt.Core;
using UnityEngine;

namespace CreatureHunt.Game
{
    /// <summary>Draws the area a grown-up is asked to approve: green squares where creatures may hide, and a blue line round the floor.</summary>
    public sealed class AreaView : MonoBehaviour
    {
        const float Square = SafeGround.Grid * 0.88f;
        const float Thick = 0.01f;
        const float LineWidth = 0.05f;
        static readonly Color32 Green = new Color32(60, 200, 90, 255);
        static readonly Color32 Blue = new Color32(40, 110, 240, 255);

        Mesh mesh;

        public static AreaView Make(Transform space, Material material, RoomModel room)
        {
            var holder = new GameObject("Area to approve", typeof(MeshFilter), typeof(MeshRenderer));
            holder.transform.SetParent(space, false);
            AreaView view = holder.AddComponent<AreaView>();
            var shape = new SoftMesh();
            foreach (Vec3 place in room.Ground.Places)
                shape.AddBox(RoomSpace.ToUnity(place) + Vector3.up * Thick, new Vector3(Square, Thick, Square), 0, Green);
            foreach (RoomSurface floor in room.Floors)
                AddOutline(shape, floor.Outline);
            view.mesh = shape.ToMesh("Area to approve");
            holder.GetComponent<MeshFilter>().sharedMesh = view.mesh;
            holder.GetComponent<MeshRenderer>().sharedMaterial = material;
            return view;
        }

        static void AddOutline(SoftMesh shape, IReadOnlyList<Vec3> outline)
        {
            for (int i = 0; i < outline.Count; i++)
            {
                Vector3 a = RoomSpace.ToUnity(outline[i]), b = RoomSpace.ToUnity(outline[(i + 1) % outline.Count]);
                if ((b - a).sqrMagnitude < 1e-6f)
                    continue;
                shape.AddBox((a + b) / 2 + Vector3.up * Thick, new Vector3(LineWidth, Thick, (b - a).magnitude + LineWidth), 0, Blue,
                    Quaternion.LookRotation(b - a));
            }
        }

        void OnDestroy() => Destroy(mesh);
    }
}
