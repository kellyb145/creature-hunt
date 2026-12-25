using System;
using System.Collections.Generic;
using System.Linq;
using CreatureHunt.Core;
using CreatureHunt.Pretend;
using NUnit.Framework;

namespace CreatureHunt.Tests
{
    /// <summary>
    /// When the iPad's own map starts again or may have shifted. The first tests feed RoomWatch by hand. The others play the
    /// game on a made-up ARKit that starts over, stands still and shifts as the real one can.
    /// </summary>
    public class RoomWatchTests
    {
        const double Frame = 1 / 30.0;
        static readonly (ulong, ulong)[] None = new (ulong, ulong)[0];
        static readonly (ulong, ulong) Floor = (1, 1);
        static readonly (ulong, ulong) Table = (1, 2);

        sealed class Hand
        {
            public readonly RoomWatch Watch = new RoomWatch();
            public IReadOnlyCollection<(ulong, ulong)> Planes = None;
            public double Now;
            long picture;

            public void Wait(double seconds, bool tracking = true, bool startingOver = false, bool pictures = true, bool running = true)
            {
                for (double end = Now + seconds - Frame / 2; Now < end;)
                {
                    Now += Frame;
                    if (pictures)
                        picture++;
                    Watch.Tick(Now, new MapReport(running, tracking, startingOver, picture), Planes);
                }
            }

            // As when the app has just started.
            public Hand Begin()
            {
                Wait(1, tracking: false, startingOver: true);
                Wait(1);
                Assert.IsTrue(Watch.IsTracking);
                return this;
            }
        }

        [Test]
        public void Tracking_from_before_a_fresh_scan_does_not_count()
        {
            // ARKit starts over only at its next update, and until then it still reports the old map.
            Hand hand = new Hand().Begin();
            int before = hand.Watch.RoomNumber;
            hand.Watch.StartedFresh();
            Assert.AreEqual(before + 1, hand.Watch.RoomNumber);
            Assert.IsFalse(hand.Watch.IsTracking);
            hand.Wait(0.1);
            Assert.IsFalse(hand.Watch.IsTracking);

            hand.Wait(1.5, tracking: false, startingOver: true);
            hand.Wait(Frame);
            Assert.IsTrue(hand.Watch.IsTracking);
            Assert.AreEqual(before + 1, hand.Watch.RoomNumber, "starting over was the fresh scan's own doing");
        }

        [Test]
        public void If_ARKit_never_says_that_it_started_over_the_game_goes_on_after_two_seconds()
        {
            Hand hand = new Hand().Begin();
            hand.Watch.StartedFresh();
            hand.Wait(1.9);
            Assert.IsFalse(hand.Watch.IsTracking);
            hand.Wait(0.3);
            Assert.IsTrue(hand.Watch.IsTracking);
        }

        [Test]
        public void Starting_over_by_itself_gives_a_new_number_once()
        {
            // Initializing or relocalizing after the iPad already knew its place.
            Hand hand = new Hand().Begin();
            int before = hand.Watch.RoomNumber;
            hand.Wait(Frame, tracking: false, startingOver: true);
            Assert.AreEqual(before + 1, hand.Watch.RoomNumber);

            hand.Wait(5, tracking: false, startingOver: true);
            hand.Wait(5);
            Assert.AreEqual(before + 1, hand.Watch.RoomNumber);
            Assert.IsTrue(hand.Watch.IsTracking);
        }

        [Test]
        public void Poor_tracking_alone_gives_no_new_number()
        {
            // Too dark or too fast. PlaceGuard judges how long that may last.
            Hand hand = new Hand().Begin();
            int before = hand.Watch.RoomNumber;
            hand.Wait(5, tracking: false);
            Assert.IsFalse(hand.Watch.IsTracking);
            hand.Wait(1);
            Assert.IsTrue(hand.Watch.IsTracking);
            Assert.AreEqual(before, hand.Watch.RoomNumber);
        }

        [Test]
        public void A_session_that_failed_and_was_started_again_gives_a_new_number_at_once()
        {
            Hand hand = new Hand().Begin();
            int before = hand.Watch.RoomNumber;
            hand.Watch.SessionStartedOver();
            Assert.AreEqual(before + 1, hand.Watch.RoomNumber);
            Assert.IsFalse(hand.Watch.IsTracking);
        }

        [Test]
        public void Failing_again_and_again_before_any_tracking_gives_no_new_numbers()
        {
            // As without permission for the camera. A new number each time would start the scan again and again.
            Hand hand = new Hand().Begin();
            hand.Watch.StartedFresh();
            int before = hand.Watch.RoomNumber;
            for (int i = 0; i < 5; i++)
            {
                hand.Watch.SessionStartedOver();
                hand.Wait(0.5, tracking: false);
            }
            Assert.AreEqual(before, hand.Watch.RoomNumber);
        }

        [Test]
        public void Old_pictures_mean_lost_and_a_second_of_them_a_new_number()
        {
            // The package does not pass on ARKit's news of an interruption. All there is to see is that no new picture comes,
            // while the last report still says that all is well.
            Hand hand = new Hand().Begin();
            int before = hand.Watch.RoomNumber;
            hand.Wait(0.4, pictures: false);
            Assert.IsTrue(hand.Watch.IsTracking);
            hand.Wait(0.3, pictures: false);
            Assert.IsFalse(hand.Watch.IsTracking);
            Assert.AreEqual(before, hand.Watch.RoomNumber);
            hand.Wait(0.1);
            Assert.IsTrue(hand.Watch.IsTracking, "a short stop is forgiven");

            hand.Wait(1.2, pictures: false);
            Assert.AreEqual(before + 1, hand.Watch.RoomNumber);
            hand.Wait(60, pictures: false);
            hand.Wait(5);
            Assert.AreEqual(before + 1, hand.Watch.RoomNumber);
            Assert.IsTrue(hand.Watch.IsTracking);
        }

        [Test]
        public void When_the_app_itself_stands_still_for_a_moment_that_is_no_interruption()
        {
            Hand hand = new Hand().Begin();
            int before = hand.Watch.RoomNumber;
            hand.Now += 3;
            hand.Wait(Frame, pictures: false);
            Assert.IsTrue(hand.Watch.IsTracking);
            Assert.AreEqual(before, hand.Watch.RoomNumber);
        }

        [Test]
        public void A_session_that_was_stopped_gives_a_new_number()
        {
            Hand hand = new Hand().Begin();
            int before = hand.Watch.RoomNumber;
            hand.Wait(Frame, running: false);
            Assert.AreEqual(before + 1, hand.Watch.RoomNumber);
            Assert.IsFalse(hand.Watch.IsTracking);
        }

        [Test]
        public void Surfaces_of_the_old_map_are_left_out_until_ARKit_changes_them_in_the_new_one()
        {
            Hand hand = new Hand().Begin();
            hand.Planes = new[] { Floor };
            hand.Wait(0.1);
            Assert.IsFalse(hand.Watch.IsOld(Floor));

            hand.Watch.StartedFresh();
            Assert.IsTrue(hand.Watch.IsOld(Floor), "at once, not only in the next frame");
            // One more from the old map comes in late, and the old ones may still change.
            hand.Planes = new[] { Floor, Table };
            hand.Wait(0.1);
            hand.Watch.SurfaceChanged(Table);
            Assert.IsTrue(hand.Watch.IsOld(Floor) && hand.Watch.IsOld(Table));

            hand.Wait(1, tracking: false, startingOver: true);
            hand.Wait(1);
            Assert.IsTrue(hand.Watch.IsOld(Floor) && hand.Watch.IsOld(Table));
            hand.Planes = new (ulong, ulong)[] { Floor, Table, (2, 1) };
            hand.Wait(0.1);
            Assert.IsFalse(hand.Watch.IsOld((2, 1)));

            // ARKit still knows it and has just said where it is, so leaving it out would hide a thing in the way.
            hand.Watch.SurfaceChanged(Table);
            Assert.IsFalse(hand.Watch.IsOld(Table));
            Assert.IsTrue(hand.Watch.IsOld(Floor));
        }

        [Test]
        public void Nothing_is_given_as_new_before_the_first_place_is_known()
        {
            var hand = new Hand { Planes = new[] { Floor } };
            Assert.IsTrue(hand.Watch.IsOld(Floor));
        }

        // ARKit and a person who walks about with the iPad in a real room, whose floor is at height 0.
        sealed class PretendArKit
        {
            const double SecondsToStart = 1.5;
            const int FramesUntilOldPlanesGo = 5;

            public readonly HuntGame Game = new HuntGame(Species.All, 3);
            public readonly RoomWatch Watch = new RoomWatch();
            public readonly PracticeRoom Room = PracticeRooms.LivingRoom();
            public Vec3 At;
            public double Now;
            public bool PicturesStop;
            public bool SessionFails;
            public int Resets;

            // Where the map's zero point is in the real room.
            Vec3 zero;
            ulong map;
            long picture;
            double startsUntil = SecondsToStart;
            bool resetAsked;
            readonly List<(ulong map, Vec3 zero, int framesLeft)> oldMaps = new List<(ulong, Vec3, int)>();

            public PretendArKit()
            {
                At = Room.Walk[0];
                zero = At;
            }

            public void Shift(float x) => zero = new Vec3(zero.X + x, zero.Y, zero.Z);

            void AskReset()
            {
                resetAsked = true;
                Resets++;
            }

            public void Step()
            {
                Now += Frame;
                // A reset asked for in the frame before happens now, but this frame's report is still the old map's.
                bool startsOver = resetAsked;
                resetAsked = false;
                if (SessionFails)
                {
                    SessionFails = false;
                    AskReset();
                    Watch.SessionStartedOver();
                }
                bool tracking = PicturesStop || Now >= startsUntil;
                Vec3 place = Minus(At, zero);
                if (!PicturesStop)
                    picture++;
                for (int i = oldMaps.Count - 1; i >= 0; i--)
                    if (oldMaps[i].framesLeft == 0)
                        oldMaps.RemoveAt(i);
                    else
                        oldMaps[i] = (oldMaps[i].map, oldMaps[i].zero, oldMaps[i].framesLeft - 1);

                List<((ulong, ulong) id, RoomSurface surface)> planes = oldMaps.SelectMany(old => Planes(old.map, old.zero)).ToList();
                if (tracking)
                    planes.AddRange(Planes(map, zero));

                // From here on as ArRoomSource and HuntDirector do it.
                Watch.Tick(Now, new MapReport(true, tracking, !tracking, picture), planes.Select(plane => plane.id).ToList());
                PlayCues();
                Game.Tick(Now, new SeekerLook(place, new Vec3(0, 1, 0), Watch.IsTracking),
                    planes.Where(plane => !Watch.IsOld(plane.id)).Select(plane => plane.surface).ToList(), Watch.RoomNumber);
                PlayCues();

                if (startsOver)
                {
                    oldMaps.Add((map, zero, FramesUntilOldPlanesGo));
                    map++;
                    zero = At;
                    startsUntil = Now + SecondsToStart;
                }
                if (Game.ShowsCreatures)
                    foreach (HiddenCreature creature in Game.Round.Creatures)
                        Assert.AreEqual(0, creature.Pose.Position.Y + zero.Y, 0.02, "a creature is not on the real floor");
            }

            void PlayCues()
            {
                while (Game.TryTakeCue(out Cue cue))
                    if (cue.Kind == CueKind.ScanStarted)
                    {
                        AskReset();
                        Watch.StartedFresh();
                    }
            }

            IEnumerable<((ulong, ulong), RoomSurface)> Planes(ulong of, Vec3 from) => Room.Surfaces.Select((surface, i) =>
                ((of + 1, (ulong)i), new RoomSurface(surface.Id, surface.Kind, Minus(surface.Center, from), surface.Normal,
                    surface.Outline.Select(p => Minus(p, from)).ToList())));

            static Vec3 Minus(Vec3 a, Vec3 b) => new Vec3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);

            public void Wait(double seconds)
            {
                for (double end = Now + seconds - Frame / 2; Now < end;)
                    Step();
            }

            public void ScanRoom()
            {
                Wait(3);
                foreach (Vec3 to in Room.Walk)
                    while (Flat.Distance(At, to) > 0.001f)
                    {
                        float part = (float)Math.Min(1, Frame / Flat.Distance(At, to));
                        At = new Vec3(At.X + (to.X - At.X) * part, At.Y, At.Z + (to.Z - At.Z) * part);
                        Step();
                    }
                Wait(1);
                Assert.IsTrue(Game.CanFinishScan, "the scan was never enough");
            }

            public void Approve()
            {
                Game.FinishScan();
                for (int i = 0; i < 100 && !Game.IsAreaReady; i++)
                    Step();
                Game.Solve();
                Game.HoldApprove(true);
                Wait(2.2);
                Assert.AreEqual(GamePhase.Hunting, Game.Phase);
            }

            public PretendArKit Hunt()
            {
                Wait(3);
                Game.ScanNow();
                ScanRoom();
                Approve();
                return this;
            }
        }

        [Test]
        public void On_ARKit_a_scan_starts_the_map_over_only_once()
        {
            PretendArKit kit = new PretendArKit().Hunt();
            Assert.AreEqual(1, kit.Resets);
        }

        [Test]
        public void On_ARKit_a_failed_session_ends_the_hunt_in_the_same_frame_and_a_new_scan_works()
        {
            PretendArKit kit = new PretendArKit().Hunt();
            kit.SessionFails = true;
            kit.Step();
            Assert.IsNull(kit.Game.Round);
            Assert.AreEqual(GamePhase.AskingGrownUp, kit.Game.Phase);

            kit.Game.AgreeToScan();
            kit.ScanRoom();
            kit.Approve();
            Assert.LessOrEqual(kit.Resets, 4);
        }

        [Test]
        public void On_ARKit_a_small_silent_shift_during_an_interruption_ends_the_hunt()
        {
            // 0.2 m is too little for PlaceGuard to notice.
            PretendArKit kit = new PretendArKit().Hunt();
            kit.PicturesStop = true;
            kit.Wait(1.5);
            kit.PicturesStop = false;
            kit.Shift(0.2f);
            kit.Step();
            Assert.IsNull(kit.Game.Round);

            kit.Game.AgreeToScan();
            kit.ScanRoom();
            kit.Approve();
        }
    }
}
