using System;
using System.Collections.Generic;
using System.Linq;
using CreatureHunt.Core;
using CreatureHunt.Game;
using UnityEngine;

namespace CreatureHunt.Pretend
{
    /// <summary>
    /// A practice room drawn on the PC, in place of a real room seen by an iPad. Everything starts gray, and gets its color
    /// once the scan has found it.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public sealed class PretendRoom : MonoBehaviour, IRoomSource
    {
        static readonly Color32 Unseen = SoftMesh.Painted(new Color32(105, 105, 110, 255), 0);

        [SerializeField] Camera roomCamera;
        [SerializeField] Material material;

        readonly Dictionary<RoomSurface, (Mesh mesh, Color32[] colors)> drawn = new Dictionary<RoomSurface, (Mesh, Color32[])>();
        readonly List<GameObject> pieces = new List<GameObject>();
        IReadOnlyList<Vec3> watched = new Vec3[0];
        Vec3[] watchedPlaces = new Vec3[0];
        PretendScan scan;
        bool scanning;
        int colored;
        double knowsPlaceFrom = double.NegativeInfinity;

        public PracticeRoom Room { get; private set; }

        /// <summary>Set to act as an iPad that does not know where it is.</summary>
        public bool TrackingLost { get; set; }

        /// <summary>For so long after a fresh scan began it does not know where it is, as ARKit does while it starts a new map.</summary>
        public double SecondsToStart { get; set; } = 2;

        public bool IsTracking => !TrackingLost && HuntDirector.Clock() >= knowsPlaceFrom;
        public Camera Camera => roomCamera;
        public Transform Space => transform;
        public IReadOnlyList<RoomSurface> Surfaces => scan.Seen;
        public int RoomNumber { get; private set; }

        /// <summary>Set to act as an iPad on which the camera was turned off.</summary>
        public bool IsCameraBlocked { get; set; }

        public bool IsCameraAllowed => !IsCameraBlocked;

        /// <summary>Set to act as an iPad that found out its map was wrong by this much.</summary>
        public Vec3 MapCorrection { get; set; }

        // The same list each time, as on the iPad.
        public IReadOnlyList<Vec3> WatchedPlaces
        {
            get
            {
                for (int i = 0; i < watchedPlaces.Length; i++)
                    watchedPlaces[i] = new Vec3(watched[i].X + MapCorrection.X, watched[i].Y + MapCorrection.Y, watched[i].Z + MapCorrection.Z);
                return watchedPlaces;
            }
        }

        public void Watch(IReadOnlyList<Vec3> places)
        {
            watched = places ?? new Vec3[0];
            watchedPlaces = new Vec3[watched.Count];
            MapCorrection = default;
        }

        public void StartFreshScan()
        {
            scan = new PretendScan(Room);
            RoomNumber++;
            knowsPlaceFrom = HuntDirector.Clock() + SecondsToStart;
            colored = 0;
            foreach ((Mesh mesh, Color32[] colors) in drawn.Values)
                mesh.colors32 = colors.Select(_ => Unseen).ToArray();
        }

        public void SetScanning(bool on) => scanning = on;

        /// <summary>Changes to another room and puts the camera at the start of its walk.</summary>
        public void Open(PracticeRoom room)
        {
            foreach ((Mesh mesh, Color32[] _) in drawn.Values)
                Destroy(mesh);
            drawn.Clear();
            foreach (GameObject piece in pieces)
                Destroy(piece);
            pieces.Clear();

            Room = room;
            foreach (RoomSurface surface in room.Surfaces)
                Draw(surface);
            StartFreshScan();
            // Nobody asked for this map, and it is there at once.
            knowsPlaceFrom = double.NegativeInfinity;
            scanning = false;
            roomCamera.transform.SetPositionAndRotation(transform.TransformPoint(RoomSpace.ToUnity(room.Walk[0])), Quaternion.Euler(20, 45, 0));
        }

        void Awake() => Open(PracticeRooms.LivingRoom());

        void Update()
        {
            if (!scanning)
                return;
            scan.Tick(HuntDirector.Clock(), RoomSpace.LookFrom(roomCamera.transform, transform, IsTracking));
            for (; colored < scan.Seen.Count; colored++)
            {
                (Mesh mesh, Color32[] colors) = drawn[scan.Seen[colored]];
                mesh.colors32 = colors;
            }
        }

        // Drawn by name and not by label, so that the room without labels still looks like a room.
        void Draw(RoomSurface surface)
        {
            var low = new Vector3(surface.Outline.Min(p => p.X), surface.Outline.Min(p => p.Y), surface.Outline.Min(p => p.Z));
            var high = new Vector3(surface.Outline.Max(p => p.X), surface.Outline.Max(p => p.Y), surface.Outline.Max(p => p.Z));
            var shape = new SoftMesh();
            if (surface.Id == "floor" || surface.Id == "landing")
                AddTiles(shape, low, high);
            else if (surface.Id.StartsWith("wall", StringComparison.Ordinal))
                AddWall(shape, low, high, RoomSpace.ToUnity(surface.Normal));
            else if (surface.Id == "table")
                AddTable(shape, low, high);
            else
                shape.AddBox(new Vector3((low.x + high.x) / 2, high.y / 2, (low.z + high.z) / 2), new Vector3(high.x - low.x, high.y, high.z - low.z),
                    0.05f, surface.Id == "seat" ? new Color32(90, 140, 190, 255) : new Color32(215, 215, 220, 255));

            Mesh mesh = shape.ToMesh(surface.Id);
            var piece = new GameObject(surface.Id, typeof(MeshFilter), typeof(MeshRenderer));
            piece.transform.SetParent(transform, false);
            piece.GetComponent<MeshFilter>().sharedMesh = mesh;
            piece.GetComponent<MeshRenderer>().sharedMaterial = material;
            // Drawn first, as the iPad's camera picture is, so that soft shadows lie on top of it.
            piece.GetComponent<MeshRenderer>().sortingOrder = -1;
            pieces.Add(piece);
            drawn[surface] = (mesh, mesh.colors32);
        }

        // Half-metre tiles, to show distance.
        static void AddTiles(SoftMesh shape, Vector3 low, Vector3 high)
        {
            const float tile = 0.5f, thick = 0.02f;
            int column = 0;
            for (float x = low.x; x < high.x - 0.01f; x += tile, column++)
            {
                int row = 0;
                for (float z = low.z; z < high.z - 0.01f; z += tile, row++)
                {
                    float width = Mathf.Min(tile, high.x - x), depth = Mathf.Min(tile, high.z - z);
                    Color32 color = (column + row) % 2 == 0 ? new Color32(190, 160, 125, 255) : new Color32(175, 145, 112, 255);
                    shape.AddBox(new Vector3(x + width / 2, low.y - thick / 2, z + depth / 2), new Vector3(width, thick, depth), 0, color);
                }
            }
        }

        static void AddWall(SoftMesh shape, Vector3 low, Vector3 high, Vector3 into)
        {
            const float thick = 0.05f;
            Vector3 size = high - low;
            size += new Vector3(Mathf.Abs(into.x), Mathf.Abs(into.y), Mathf.Abs(into.z)) * thick;
            Color32 color = Mathf.Abs(into.x) > 0.5f ? new Color32(220, 215, 200, 255) : new Color32(205, 212, 205, 255);
            shape.AddBox((low + high) / 2 - into * (thick / 2), size, 0, color);
        }

        static void AddTable(SoftMesh shape, Vector3 low, Vector3 high)
        {
            const float top = 0.04f, leg = 0.06f;
            var color = new Color32(150, 95, 60, 255);
            shape.AddBox(new Vector3((low.x + high.x) / 2, high.y - top / 2, (low.z + high.z) / 2), new Vector3(high.x - low.x, top, high.z - low.z), 0.01f, color);
            foreach (float x in new[] { low.x + leg, high.x - leg })
                foreach (float z in new[] { low.z + leg, high.z - leg })
                    shape.AddBox(new Vector3(x, (high.y - top) / 2, z), new Vector3(leg, high.y - top, leg), 0.01f, color);
        }
    }
}
