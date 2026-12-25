using System;
using System.Collections.Generic;
using System.Linq;

namespace CreatureHunt.Core
{
    /// <summary>What helps the child in one frame.</summary>
    public readonly struct Hints
    {
        static readonly IReadOnlyList<Vec3> NoFootprints = new Vec3[0];
        readonly IReadOnlyList<Vec3> footprints;

        /// <summary>The creature the hints lead to, or null when there are none.</summary>
        public readonly int? TargetId;

        public readonly bool ShowArrow;

        /// <summary>0 is straight ahead, 90 is to the right and -90 to the left.</summary>
        public readonly float ArrowDegrees;

        /// <summary>The time from one beat to the next, or 0 for no beat.</summary>
        public readonly double BeatSeconds;

        /// <summary>Places on the floor, the nearest to the child first.</summary>
        public IReadOnlyList<Vec3> Footprints => footprints ?? NoFootprints;

        public Hints(int targetId, IReadOnlyList<Vec3> footprints, bool showArrow, float arrowDegrees, double beatSeconds)
        {
            TargetId = targetId;
            this.footprints = footprints;
            ShowArrow = showArrow;
            ArrowDegrees = arrowDegrees;
            BeatSeconds = beatSeconds;
        }
    }

    /// <summary>
    /// Leads the child to the nearest creature: footprints when it is near, and an arrow with a quickening beat when nothing
    /// was found for a while. The clock it is given has to stand still while the game is paused.
    /// </summary>
    public sealed class HintRules
    {
        const float NearerToSwitch = 0.5f;

        const int FootprintCount = 5;
        const float FirstFootprint = 0.6f;

        // The trail is laid anew only after a real step. Otherwise it would slide along with every move of the iPad.
        const float MoveForNewTrail = 0.25f;

        const float SlowBeatMeters = 6f, FastBeatMeters = 0.5f;
        const double SlowBeat = 1.6, FastBeat = 0.25;

        // With less than this of its look along the floor, the iPad lies almost flat and faces no way.
        const double LeastForward = 0.1;

        HuntRound round;
        int left;
        double waitsSince;
        int? targetId;
        double facing;

        IReadOnlyList<Vec3> trail;
        Vec3 trailFrom;
        int trailTo;
        RoomModel trailRoom;

        /// <summary>Lets the wait for the arrow begin again.</summary>
        public void Restart(double now) => waitsSince = now;

        public Hints Tick(double now, Level level, SeekerLook look, HuntRound round, RoomModel room)
        {
            if (round != this.round || round.Left != left)
            {
                if (round != this.round)
                {
                    targetId = null;
                    trail = null;
                }
                this.round = round;
                left = round.Left;
                waitsSince = now;
            }
            if (!look.Tracking)
                return default;
            HiddenCreature target = Target(look.Position);
            targetId = target?.Id;
            if (target == null)
                return default;

            LevelRules rules = LevelRules.For(level);
            float meters = Flat.Distance(look.Position, target.Pose.Position);
            bool showArrow = now - waitsSince >= rules.ArrowAfterSeconds;
            float degrees = Degrees(look, target.Pose.Position);
            return new Hints(target.Id, meters <= rules.FootprintMeters ? Trail(look.Position, target, room) : null,
                showArrow, degrees, showArrow ? Beat(meters) : 0);
        }

        HiddenCreature Target(Vec3 from)
        {
            HiddenCreature nearest = null, before = null;
            float nearestMeters = float.PositiveInfinity;
            foreach (HiddenCreature creature in round.Creatures)
            {
                if (creature.IsFound)
                    continue;
                if (creature.Id == targetId)
                    before = creature;
                float meters = Flat.Distance(from, creature.Pose.Position);
                if (meters >= nearestMeters)
                    continue;
                nearest = creature;
                nearestMeters = meters;
            }
            return before != null && Flat.Distance(from, before.Pose.Position) - nearestMeters < NearerToSwitch ? before : nearest;
        }

        static double Beat(float meters)
        {
            double part = Math.Max(0, Math.Min(1, (meters - FastBeatMeters) / (SlowBeatMeters - FastBeatMeters)));
            return FastBeat + (SlowBeat - FastBeat) * part;
        }

        float Degrees(SeekerLook look, Vec3 target)
        {
            double x = look.Forward.X, z = look.Forward.Z;
            if (Math.Sqrt(x * x + z * z) >= LeastForward)
                facing = Math.Atan2(x, z);
            double toX = (double)target.X - look.Position.X, toZ = (double)target.Z - look.Position.Z;
            if (toX == 0 && toZ == 0)
                return 0;
            double degrees = (Math.Atan2(toX, toZ) - facing) * 180 / Math.PI;
            return (float)(degrees > 180 ? degrees - 360 : degrees <= -180 ? degrees + 360 : degrees);
        }

        IReadOnlyList<Vec3> Trail(Vec3 from, HiddenCreature target, RoomModel room)
        {
            if (trail == null || trailTo != target.Id || trailRoom != room || Flat.Distance(trailFrom, from) >= MoveForNewTrail)
            {
                trail = NewTrail(from, target.Pose.Position, room);
                trailFrom = from;
                trailTo = target.Id;
                trailRoom = room;
            }
            return trail;
        }

        static IReadOnlyList<Vec3> NewTrail(Vec3 from, Vec3 to, RoomModel room)
        {
            var prints = new List<Vec3>();
            float meters = Flat.Distance(from, to);
            if (room.FloorY == null || meters < FirstFootprint)
                return prints;
            for (int i = 0; i < FootprintCount; i++)
            {
                float part = (FirstFootprint + (meters - FirstFootprint) * i / (FootprintCount - 1)) / meters;
                var print = new Vec3(from.X + (to.X - from.X) * part, room.FloorY.Value, from.Z + (to.Z - from.Z) * part);
                if (room.Ground.CanStep(print) && !room.Uprights.Any(upright => Flat.Crosses(from, print, upright)))
                    prints.Add(print);
            }
            return prints;
        }
    }
}
