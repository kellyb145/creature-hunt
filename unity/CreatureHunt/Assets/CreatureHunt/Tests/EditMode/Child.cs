using System;
using System.Collections.Generic;
using System.Linq;
using CreatureHunt.Core;
using CreatureHunt.Pretend;
using NUnit.Framework;

namespace CreatureHunt.Tests
{
    /// <summary>A child with an iPad in a practice room, moved by a test, and what the game told it. It looks up at the ceiling.</summary>
    sealed class Child
    {
        public const double Frame = 0.05;

        public readonly HuntGame Game;
        public readonly PracticeRoom Room;
        public readonly List<(double at, CueKind kind)> Cues = new List<(double, CueKind)>();
        public double Now;
        public Vec3 At;
        public int RoomNumber;

        public Child(PracticeRoom room = null, int seed = 4)
        {
            Room = room ?? PracticeRooms.LivingRoom();
            Game = new HuntGame(Species.InHunt, seed);
            At = Room.Walk[0];
        }

        /// <summary>One that has begun to hunt, with nothing told yet.</summary>
        public static Child Hunting(Level level)
        {
            var child = new Child();
            child.Game.SetLevel(level);
            child.Game.StartScan();
            child.Scan();
            child.Approve();
            child.Cues.Clear();
            return child;
        }

        public void Scan()
        {
            Stand(1);
            foreach (Vec3 step in Room.Walk)
                GoTo(step);
            Stand(1);
        }

        public void Approve()
        {
            Game.FinishScan();
            Assert.AreEqual(GamePhase.Approving, Game.Phase);
            for (int i = 0; i < 100 && !Game.IsAreaReady; i++)
                Tick();
            Game.AnswerSum(Game.Sum.Product);
            Game.HoldApprove(true);
            Stand(2.05);
            Game.HoldApprove(false);
            Assert.AreEqual(GamePhase.Hunting, Game.Phase);
        }

        public void Tick(bool tracking = true)
        {
            Now += Frame;
            Game.Tick(Now, new SeekerLook(At, new Vec3(0, 1, 0.2f), tracking), Room.Surfaces, RoomNumber);
            while (Game.TryTakeCue(out Cue cue))
                Cues.Add((Now, cue.Kind));
        }

        public void Stand(double seconds, bool tracking = true)
        {
            for (int i = (int)Math.Round(seconds / Frame); i > 0; i--)
                Tick(tracking);
        }

        /// <summary>At 1 m/s.</summary>
        public void GoTo(Vec3 to)
        {
            const float step = (float)Frame;
            for (to = new Vec3(to.X, At.Y, to.Z); Flat.Distance(At, to) > step; Tick())
            {
                float part = step / Flat.Distance(At, to);
                At = new Vec3(At.X + (to.X - At.X) * part, At.Y, At.Z + (to.Z - At.Z) * part);
            }
            At = to;
            Tick();
        }

        public void Find(HiddenCreature creature)
        {
            GoTo(creature.Pose.Position);
            Game.Tap(creature.Id);
            Assert.IsTrue(creature.IsFound);
        }

        public void FindAll()
        {
            foreach (HiddenCreature creature in Game.Round.Creatures.Where(creature => !creature.IsFound).ToList())
                Find(creature);
        }

        public IEnumerable<double> When(CueKind kind) => Cues.Where(cue => cue.kind == kind).Select(cue => cue.at);
    }
}
