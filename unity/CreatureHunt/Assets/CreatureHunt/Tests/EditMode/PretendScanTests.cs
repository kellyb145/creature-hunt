using System.Collections.Generic;
using System.Linq;
using CreatureHunt.Core;
using CreatureHunt.Pretend;
using NUnit.Framework;

namespace CreatureHunt.Tests
{
    public class PretendScanTests
    {
        static readonly PracticeRoom Room = new PracticeRoom("one top", new[]
            { RoomModelTests.Flat("top", SurfaceKind.Table, 0, 0.7f, 3, 1, 1) }, new[] { new Vec3(0, 1.4f, 0) });

        static SeekerLook From(float z, float forwardZ, bool tracking = true) =>
            new SeekerLook(new Vec3(0, 0.7f, z), new Vec3(0, 0, forwardZ), tracking);

        static int SeenAfter(double seconds, SeekerLook look)
        {
            var scan = new PretendScan(Room);
            for (int i = 0; i <= seconds * 20 + 0.5; i++)
                scan.Tick(i * 0.05, look);
            return scan.Seen.Count;
        }

        [Test]
        public void A_surface_appears_after_half_a_second_of_facing_it()
        {
            Assert.AreEqual(0, SeenAfter(0.4, From(0, 1)));
            Assert.AreEqual(1, SeenAfter(0.5, From(0, 1)));
        }

        [Test]
        public void Not_from_behind_nor_from_far_nor_without_tracking()
        {
            Assert.AreEqual(0, SeenAfter(3, From(0, -1)));
            Assert.AreEqual(0, SeenAfter(3, From(-2, 1)));
            Assert.AreEqual(0, SeenAfter(3, From(0, 1, tracking: false)));
        }

        [Test]
        public void A_robot_sees_a_tiny_floor_and_still_cannot_start()
        {
            PracticeRoom room = PracticeRooms.AlmostNothing();
            var game = new HuntGame(Species.All, 3);
            var robot = new RobotPlayer(game, room);
            var scan = new PretendScan(room);
            for (double now = 0; now < 20; now += 0.05)
            {
                robot.Tick(now);
                scan.Tick(now, robot.Look);
                game.Tick(now, robot.Look, scan.Seen);
            }

            Assert.AreEqual(1, scan.Seen.Count);
            Assert.AreEqual(GamePhase.Scanning, game.Phase);
        }

        [Test]
        public void A_robot_stays_to_watch_what_it_found()
        {
            PracticeRoom room = PracticeRooms.LivingRoom();
            var game = new HuntGame(Species.All, 3);
            var robot = new RobotPlayer(game, room);
            double now = 0;
            void Step()
            {
                now += 0.05;
                robot.Tick(now);
                game.Tick(now, robot.Look, room.Surfaces);
            }
            while (now < 300 && (game.Round == null || game.Round.Left == game.Round.Creatures.Count))
                Step();
            SeekerLook atTheFind = robot.Look;
            for (int i = 0; i < 15; i++)
                Step();

            Assert.AreEqual(3, game.Round.Left);
            Assert.AreEqual(atTheFind.Forward, robot.Look.Forward);
            Assert.AreEqual(0, robot.StandsBy, "it waits for nothing more here");
        }

        [Test]
        public void A_robot_that_has_to_look_around_finishes_a_round_in_every_playable_room()
        {
            foreach (PracticeRoom room in PracticeRooms.All().Where(room => room.Name != "AlmostNothing"))
            {
                var game = new HuntGame(Species.All, 3);
                var robot = new RobotPlayer(game, room);
                var scan = new PretendScan(room);
                for (double now = 0; now < 600 && game.Phase != GamePhase.Party; now += 0.05)
                {
                    robot.Tick(now);
                    scan.Tick(now, robot.Look);
                    game.Tick(now, robot.Look, scan.Seen);
                }

                Assert.AreEqual(GamePhase.Party, game.Phase, room.Name);
                Assert.AreEqual(room.Surfaces.Count, scan.Seen.Count, room.Name + ": the robot should have seen it all");
            }
        }
    }
}
