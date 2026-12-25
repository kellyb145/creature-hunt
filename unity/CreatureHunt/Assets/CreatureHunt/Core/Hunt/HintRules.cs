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

        /// <summary>Only true when there is a safe way for the arrow to point along, and never together with the ring.</summary>
        public readonly bool ShowArrow;

        /// <summary>
        /// True when a ring round the creature takes the place of the arrow: the child sees it close by, and can go straight to it.
        /// </summary>
        public readonly bool ShowRing;

        /// <summary>To the next point of the safe way: 0 is straight ahead, 90 is to the right and -90 to the left.</summary>
        public readonly float ArrowDegrees;

        /// <summary>True when the creature is near and nothing is in between, so that the child should look round and not walk on.</summary>
        public readonly bool IsHere;

        /// <summary>The time from one beat to the next, or 0 for no beat.</summary>
        public readonly double BeatSeconds;

        /// <summary>Places on the floor, the nearest to the child first.</summary>
        public IReadOnlyList<Vec3> Footprints => footprints ?? NoFootprints;

        public Hints(int targetId, IReadOnlyList<Vec3> footprints, bool showArrow, bool showRing, float arrowDegrees, bool isHere, double beatSeconds)
        {
            TargetId = targetId;
            this.footprints = footprints;
            ShowArrow = showArrow;
            ShowRing = showRing;
            ArrowDegrees = arrowDegrees;
            IsHere = isHere;
            BeatSeconds = beatSeconds;
        }
    }

    /// <summary>
    /// Leads the child to the nearest creature: footprints when it is near, and an arrow with a quickening beat when nothing
    /// was found for a while. All of them follow the same safe way through the room. When there is none, there is no help at all:
    /// a beat that quickens would lead straight to the gate or the stairs in between. The clock it is given has to stand still
    /// while the game is paused.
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

        // The creature the child asked for by touching it, until the next find. Nobody waits for the arrow then.
        int? wantedId;
        double facing;

        SafeWay way;
        float metersToTarget;
        Vec3? wayFrom;

        IReadOnlyList<Vec3> trail;
        Vec3 trailFrom;
        int trailTo;

        /// <summary>Lets the wait for the arrow begin again.</summary>
        public void Restart(double now) => waitsSince = now;

        /// <summary>
        /// For a creature the child sees but cannot walk straight to: shows the arrow to it at once. Gives false when no safe way
        /// goes there from here.
        /// </summary>
        public bool LeadTo(int creatureId, Vec3 from)
        {
            if (!HasWay(creatureId, room.Ways.StartAt(from)))
                return false;
            wantedId = creatureId;
            wayFrom = null;
            return true;
        }

        bool HasWay(int creatureId, SafeWays.Start start) => !float.IsPositiveInfinity(MetersTo(creatureId, start));

        float MetersTo(int creatureId, SafeWays.Start start) =>
            goals.TryGetValue(creatureId, out SafeWays.Goal goal) ? room.Ways.MetersTo(start, goal) : float.PositiveInfinity;

        HiddenCreature Find(int creatureId)
        {
            for (int i = 0; i < round.Creatures.Count; i++)
                if (round.Creatures[i].Id == creatureId)
                    return round.Creatures[i];
            throw new InvalidOperationException("The hints lead to a creature that is not in this round.");
        }

        /// <summary>Works out the ways to all creatures of a new round, so that it need not be done while the child plays.</summary>
        public void Prepare(HuntRound round, RoomModel room)
        {
            this.round = round;
            this.room = room;
            left = -1;
            targetId = null;
            wantedId = null;
            trail = null;
            way = null;
            wayFrom = null;
            goals.Clear();
            foreach (HiddenCreature creature in round.Creatures)
                if (room.Ways.GoalAt(creature.Pose.Position) is SafeWays.Goal goal)
                    goals.Add(creature.Id, goal);
        }

        /// <param name="isInView">Tells whether the child sees a creature on the screen. Without it nothing is in view.</param>
        public Hints Tick(double now, Level level, SeekerLook look, HuntRound round, RoomModel room, Func<HiddenCreature, bool> isInView = null)
        {
            if (round != this.round || room != this.room)
                Prepare(round, room);
            if (round.Left != left)
            {
                left = round.Left;
                waitsSince = now;
                wayFrom = null;
                wantedId = null;
            }
            if (!look.Tracking)
                return default;
            if (wayFrom == null || Flat.Distance(wayFrom.Value, look.Position) >= MoveForNewWay)
                FindWay(look.Position);
            if (targetId == null)
                return default;

            LevelRules rules = LevelRules.For(level);
            bool helps = wantedId != null || now - waitsSince >= rules.ArrowAfterSeconds;
            HiddenCreature target = Find(targetId.Value);
            bool isHere = Flat.Distance(look.Position, target.Pose.Position) <= Here && room.Ways.IsStraightSafe(look.Position, target.Pose.Position);
            // The ring draws the child straight to the creature, and the arrow would cover it.
            bool showsRing = helps && isHere && isInView != null && isInView(target);
            return new Hints(targetId.Value, metersToTarget <= rules.FootprintMeters ? Trail(look.Position) : null,
                helps && !showsRing, showsRing, Degrees(look, way.Points[1]), isHere, helps ? Beat(metersToTarget) : 0);
        }

        // The creature the child asked for, or else the one with the shortest safe way.
        void FindWay(Vec3 from)
        {
            wayFrom = from;
            way = null;
            SafeWays.Start start = room.Ways.StartAt(from);
            targetId = wantedId != null && HasWay(wantedId.Value, start) ? wantedId : Nearest(start);
            if (targetId == null)
                return;
            way = room.Ways.Find(start, goals[targetId.Value]);
            metersToTarget = way.Meters;
        }

        int? Nearest(SafeWays.Start start)
        {
            int? nearest = null;
            float nearestMeters = float.PositiveInfinity, beforeMeters = float.PositiveInfinity;
            for (int i = 0; i < round.Creatures.Count; i++)
            {
                HiddenCreature creature = round.Creatures[i];
                if (creature.IsFound)
                    continue;
                float meters = MetersTo(creature.Id, start);
                if (creature.Id == targetId)
                    beforeMeters = meters;
                if (meters >= nearestMeters)
                    continue;
                nearest = creature.Id;
                nearestMeters = meters;
            }
            bool keeps = !float.IsPositiveInfinity(beforeMeters) && beforeMeters - nearestMeters < NearerToSwitch;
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
