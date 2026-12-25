using System;
using System.Collections.Generic;
using System.Linq;
using CreatureHunt.Core;

namespace CreatureHunt.Pretend
{
    /// <summary>A made-up room: its surfaces, and the path of the iPad that scans it.</summary>
    public sealed class PracticeRoom
    {
        public string Name { get; }
        public IReadOnlyList<RoomSurface> Surfaces { get; }
        public IReadOnlyList<Vec3> Walk { get; }

        public PracticeRoom(string name, IReadOnlyList<RoomSurface> surfaces, IReadOnlyList<Vec3> walk)
        {
            Name = name;
            Surfaces = surfaces;
            Walk = walk;
        }
    }

    /// <summary>Rooms made in code, so hunts can be tested and played on the PC without any real room.</summary>
    public static class PracticeRooms
    {
        const float WallHeight = 2.4f;
        const float IpadHeight = 1.4f;

        public static IReadOnlyList<PracticeRoom> All() => new[]
            { LivingRoom(), SmallRoom(), NoLabels(), BareFloor(), AlmostNothing(), StairsDown() };

        /// <summary>A table in the middle, a seat against a wall, and a "stove" the iPad finds but cannot name.</summary>
        public static PracticeRoom LivingRoom() => new PracticeRoom("LivingRoom", new List<RoomSurface>
        {
            Level("floor", SurfaceKind.Floor, 0, 0, 0, 4, 5),
            WallAlongX("wall-back", 0, 2.5f, 4, -1),
            WallAlongX("wall-front", 0, -2.5f, 4, 1),
            WallAlongZ("wall-left", -2, 0, 5, 1),
            WallAlongZ("wall-right", 2, 0, 5, -1),
            Level("table", SurfaceKind.Table, 0, 0.74f, 0, 1.2f, 0.7f),
            Level("seat", SurfaceKind.Seat, -1.6f, 0.45f, 0, 0.8f, 2),
            Level("stove", SurfaceKind.Other, 1, 0.90f, -2.2f, 0.6f, 0.6f),
        }, Loop(0.95f, 1.6f));

        public static PracticeRoom SmallRoom() => new PracticeRoom("SmallRoom", new List<RoomSurface>
        {
            Level("floor", SurfaceKind.Floor, 0, 0, 0, 2, 2),
            WallAlongX("wall-back", 0, 1, 2, -1),
            WallAlongX("wall-front", 0, -1, 2, 1),
            WallAlongZ("wall-left", -1, 0, 2, 1),
            WallAlongZ("wall-right", 1, 0, 2, -1),
        }, Loop(0.5f, 0.5f));

        /// <summary>The living room as an iPad sees it when it can name nothing.</summary>
        public static PracticeRoom NoLabels()
        {
            PracticeRoom room = LivingRoom();
            return new PracticeRoom("NoLabels", room.Surfaces.Select(surface => new RoomSurface(surface.Id, SurfaceKind.Other,
                surface.Center, surface.Normal, surface.Outline)).ToList(), room.Walk);
        }

        public static PracticeRoom BareFloor() => new PracticeRoom("BareFloor", new List<RoomSurface>
            { Level("floor", SurfaceKind.Floor, 0, 0, 0, 3, 3) }, Loop(0.75f, 0.75f));

        public static PracticeRoom AlmostNothing() => new PracticeRoom("AlmostNothing", new List<RoomSurface>
            { Level("floor", SurfaceKind.Floor, 0, 0, 0, 0.5f, 0.5f) }, Loop(0.4f, 0.4f));

        /// <summary>The living room with its back wall gone and stairs going down there.</summary>
        public static PracticeRoom StairsDown()
        {
            PracticeRoom room = LivingRoom();
            List<RoomSurface> surfaces = room.Surfaces.Where(surface => surface.Id != "wall-back").ToList();
            surfaces.Add(Level("landing", SurfaceKind.Floor, 0, -0.6f, 3.5f, 4, 2));
            return new PracticeRoom("StairsDown", surfaces, room.Walk);
        }

        static RoomSurface Level(string id, SurfaceKind kind, float x, float y, float z, float width, float depth) =>
            new RoomSurface(id, kind, new Vec3(x, y, z), new Vec3(0, 1, 0), new[]
            {
                new Vec3(x - width / 2, y, z - depth / 2), new Vec3(x - width / 2, y, z + depth / 2),
                new Vec3(x + width / 2, y, z + depth / 2), new Vec3(x + width / 2, y, z - depth / 2),
            });

        static RoomSurface WallAlongX(string id, float x, float z, float width, float facing) =>
            new RoomSurface(id, SurfaceKind.Wall, new Vec3(x, WallHeight / 2, z), new Vec3(0, 0, facing), new[]
            {
                new Vec3(x - width / 2, 0, z), new Vec3(x - width / 2, WallHeight, z),
                new Vec3(x + width / 2, WallHeight, z), new Vec3(x + width / 2, 0, z),
            });

        static RoomSurface WallAlongZ(string id, float x, float z, float width, float facing) =>
            new RoomSurface(id, SurfaceKind.Wall, new Vec3(x, WallHeight / 2, z), new Vec3(facing, 0, 0), new[]
            {
                new Vec3(x, 0, z - width / 2), new Vec3(x, WallHeight, z - width / 2),
                new Vec3(x, WallHeight, z + width / 2), new Vec3(x, 0, z + width / 2),
            });

        // Once round a rectangle, starting and ending at its front left corner, with a reading about every 0.2 m.
        static IReadOnlyList<Vec3> Loop(float halfWidth, float halfDepth)
        {
            var corners = new[] { (-halfWidth, -halfDepth), (-halfWidth, halfDepth), (halfWidth, halfDepth), (halfWidth, -halfDepth) };
            var path = new List<Vec3>();
            for (int i = 0; i < corners.Length; i++)
            {
                (float x, float z) from = corners[i], to = corners[(i + 1) % corners.Length];
                int parts = (int)Math.Ceiling((Math.Abs(to.x - from.x) + Math.Abs(to.z - from.z)) / 0.2f);
                for (int part = 0; part < parts; part++)
                    path.Add(new Vec3(from.x + (to.x - from.x) * part / parts, IpadHeight, from.z + (to.z - from.z) * part / parts));
            }
            path.Add(new Vec3(corners[0].Item1, IpadHeight, corners[0].Item2));
            return path;
        }
    }
}
