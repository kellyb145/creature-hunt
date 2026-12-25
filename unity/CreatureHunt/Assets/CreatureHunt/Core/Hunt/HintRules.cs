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

        /// <summary>Only true when there is a safe way for the arrow to point along.</summary>
        public readonly bool ShowArrow;

        /// <summary>To the next point of the safe way: 0 is straight ahead, 90 is to the right and -90 to the left.</summary>
        public readonly float ArrowDegrees;

        /// <summary>True when the creature is so near that the child should look round and not walk on.</summary>
        public readonly bool IsHere;

        /// <summary>The time from one beat to the next, or 0 for no beat.</summary>
        public readonly double BeatSeconds;

        /// <summary>Places on the floor, the nearest to the child first.</summary>
        public IReadOnlyList<Vec3> Footprints => footprints ?? NoFootprints;

        public Hints(int targetId, IReadOnlyList<Vec3> footprints, bool showArrow, float arrowDegrees, bool isHere, double beatSeconds)
        {
            TargetId = targetId;
            this.footprints = footprints;
            ShowArrow = showArrow;
            ArrowDegrees = arrowDegrees;
            IsHere = isHere;
            BeatSeconds = beatSeconds;
        }
    }

    /// <summary>
    /// Leads the child to the nearest creature: footprints when it is near, and an arrow with a quickening beat when nothing
    /// was found for a while. Both follow the same safe way through the room. When there is none, only the beat helps. The
    /// clock it is given has to stand still while the game is paused.
    /// </summary>
    public sealed class HintRules
    {
        const float NearerToSwitch = 0.5f;

        const int FootprintCount = 5;
        const float FirstFootprint = 0.6f;

        // The trail is laid anew only after a real step. Otherwise it would slide along with every move of the iPad.
        const float MoveForNewTrail = 0.25f;

        // Hands that shake need no new way.
        const float MoveForNewWay = 0.015f;

        // As near as looking has to be to find a creature. From here the child need not walk on.
        const float Here = CatchRules.LookMeters;

        const float SlowBeatMeters = 6f, FastBeatMeters = 0.5f;
        const double SlowBeat = 1.6, FastBeat = 0.25;

        // With less than this of its look along the floor, the iPad lies almost flat and faces no way.
        const double LeastForward = 0.1;

        // For each creature of the round, how to get to it from everywhere in the room. Without an entry there is no safe way.
        readonly Dictionary<int, SafeWays.Goal> goals = new Dictionary<int, SafeWays.Goal>();
        HuntRound round;
        RoomModel room;
        int left;
        double waitsSince;
        int? targetId;
        double facing;

        SafeWay way;
        float metersToTarget;
        Vec3? wayFrom;

        IReadOnlyList<Vec3> trail;
        Vec3 trailFrom;
        int trailTo;

        /// <summary>Lets the wait for the arrow begin again.</summary>
        public void Restart(double now) => waitsSince = now;

        /// <summary>Works out the ways to all creatures of a new round, so that it need not be done while the child plays.</summary>
        public void Prepare(HuntRound round, RoomModel room)
        {
            this.round = round;
            this.room = room;
            left = -1;
            targetId = null;
            trail = null;
            way = null;
            wayFrom = null;
            goals.Clear();
            foreach (HiddenCreature creature in round.Creatures)
                if (room.Ways.GoalAt(creature.Pose.Position) is SafeWays.Goal goal)
                    goals.Add(creature.Id, goal);
        }

        public Hints Tick(double now, Level level, SeekerLook look, HuntRound round, RoomModel room)
        {
            if (round != this.round || room != this.room)
                Prepare(round, room);
            if (round.Left != left)
            {
                left = round.Left;
                waitsSince = now;
                wayFrom = null;
            }
            if (!look.Tracking)
                return default;
            if (wayFrom == null || Flat.Distance(wayFrom.Value, look.Position) >= MoveForNewWay)
                FindWay(look.Position);
            if (targetId == null)
                return default;

            LevelRules rules = LevelRules.For(level);
            bool isLate = now - waitsSince >= rules.ArrowAfterSeconds;
            float degrees = Degrees(look, way == null ? look.Position : way.Points[1]);
            return new Hints(targetId.Value, way != null && metersToTarget <= rules.FootprintMeters ? Trail(look.Position) : null,
                isLate && way != null, degrees, way != null && metersToTarget <= Here, isLate ? Beat(metersToTarget) : 0);
        }

        // The creature with the shortest safe way. Only when none has one, the nearest in a straight line.
        void FindWay(Vec3 from)
        {
            wayFrom = from;
            way = null;
            SafeWays.Start start = room.Ways.StartAt(from);
            targetId = Nearest(creature => goals.TryGetValue(creature.Id, out SafeWays.Goal goal) ? room.Ways.MetersTo(start, goal) : float.PositiveInfinity);
            if (targetId != null)
            {
                way = room.Ways.Find(start, goals[targetId.Value]);
                metersToTarget = way.Meters;
                return;
            }
            targetId = Nearest(creature => Flat.Distance(from, creature.Pose.Position));
        }

        int? Nearest(Func<HiddenCreature, float> metersTo)
        {
            int? nearest = null;
            float nearestMeters = float.PositiveInfinity, beforeMeters = float.PositiveInfinity;
            foreach (HiddenCreature creature in round.Creatures)
            {
                if (creature.IsFound)
                    continue;
                float meters = metersTo(creature);
                if (creature.Id == targetId)
                    beforeMeters = meters;
                if (meters >= nearestMeters)
                    continue;
                nearest = creature.Id;
                nearestMeters = meters;
            }
            bool keeps = !float.IsPositiveInfinity(beforeMeters) && beforeMeters - nearestMeters < NearerToSwitch;
            metersToTarget = keeps ? beforeMeters : nearestMeters;
            return keeps ? targetId : nearest;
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

        IReadOnlyList<Vec3> Trail(Vec3 from)
        {
            if (trail == null || trailTo != targetId || Flat.Distance(trailFrom, from) >= MoveForNewTrail)
            {
                trail = NewTrail();
                trailFrom = from;
                trailTo = targetId.Value;
            }
            return trail;
        }

        IReadOnlyList<Vec3> NewTrail()
        {
            var prints = new List<Vec3>();
            if (way.Meters < FirstFootprint)
                return prints;
            for (int i = 0; i < FootprintCount; i++)
            {
                Vec3 place = way.At(FirstFootprint + (way.Meters - FirstFootprint) * i / (FootprintCount - 1));
                var print = new Vec3(place.X, room.FloorY.Value, place.Z);
                if (room.Ground.CanStep(print))
                    prints.Add(print);
            }
            return prints;
        }
    }
}
