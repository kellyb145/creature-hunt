using CreatureHunt.Core;
using UnityEngine;

namespace CreatureHunt.Game
{
    /// <summary>
    /// Draws the area a grown-up is asked to approve: green squares where creatures may hide, and yellow where a child may be led on
    /// the way to them. The edge of the floor has no line, as it says nothing about where children will go.
    /// </summary>
    public sealed class AreaView : MonoBehaviour
    {
        const float Square = SafeGround.Grid * 0.88f;
        const float Thick = 0.01f;

        // Without gaps, as it is one piece of floor and not places. The green lies on top of it.
        const float YellowThick = 0.004f;
        internal static readonly Color32 Green = new Color32(60, 200, 90, 255);
        internal static readonly Color32 Yellow = new Color32(255, 205, 40, 255);

        Mesh mesh;

        public static AreaView Make(Transform space, Material material, RoomModel room)
        {
            var holder = new GameObject("Area to approve", typeof(MeshFilter), typeof(MeshRenderer));
            holder.transform.SetParent(space, false);
            AreaView view = holder.AddComponent<AreaView>();
            var shape = new SoftMesh();
            foreach (FloorPiece piece in room.Ways.OtherFloor)
                shape.AddBox(RoomSpace.ToUnity(piece.Middle) + Vector3.up * YellowThick, new Vector3(piece.Width, YellowThick, piece.Depth), 0, Yellow);
            foreach (Vec3 place in room.Ways.HidingPlaces)
                shape.AddBox(RoomSpace.ToUnity(place) + Vector3.up * Thick, new Vector3(Square, Thick, Square), 0, Green);
            view.mesh = shape.ToMesh("Area to approve");
            holder.GetComponent<MeshFilter>().sharedMesh = view.mesh;
            holder.GetComponent<MeshRenderer>().sharedMaterial = material;
            return view;
        }

        void OnDestroy() => Destroy(mesh);
    }
}
