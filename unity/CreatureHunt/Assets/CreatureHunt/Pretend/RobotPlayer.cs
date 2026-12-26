using System;
using System.Collections.Generic;
using System.Linq;
using CreatureHunt.Core;

namespace CreatureHunt.Pretend
{
    /// <summary>
    /// Plays the game by itself: walks the room's scanning path while looking about, then goes to each creature and taps it,
    /// or only looks at it. It walks through furniture, as it tests the game and not the room.
    /// </summary>
    public sealed class RobotPlayer
    {
        const float Speed = 1.0f;
        const float StopAt = 0.9f;
        const double TurnSeconds = 6;
        const double SettleSeconds = 1.0;
        const double WatchSeconds = 1.2;

        // As long as a grown-up holds the button.
        const double SecondsToHold = 2;

        readonly HuntGame game;
        readonly PracticeRoom room;
        readonly bool taps;
        readonly bool followsHints;
        Vec3 position;
        Vec3 facing = new Vec3(0, 0, 1);
        int nextPoint;
        int roundsOfRoom;
        double lastNow = double.NaN;
        double arrivedAt = double.NaN;
        double watchUntil = double.NaN;
        double askedSince = double.NaN;
        int target;
        RoomModel asked;
        bool wasScanning;
        double knowsPlaceFrom = double.NegativeInfinity;

        public SeekerLook Look { get; private set; }

        /// <summary>For so long after a scan began its iPad does not know where it is, as with ARKit.</summary>
        public double SecondsToStart { get; set; } = 2;

        /// <summary>False while somebody else presses the buttons.</summary>
        public bool PressesButtons { get; set; }

        /// <summary>True once it has walked the whole path.</summary>
        public bool HasSeenRoom => roundsOfRoom > 0;

        /// <summary>The creature it stands by and looks at, or 0 while it is walking.</summary>
        public int StandsBy => double.IsNaN(arrivedAt) || !double.IsNaN(watchUntil) ? 0 : target;

        /// <param name="followsHints">
        /// It does not know where the creatures are. It stands still until the arrow or the ring shows, goes where they
        /// lead, and taps only what is close in front of it.
        /// </param>
        public RobotPlayer(HuntGame game, PracticeRoom room, bool taps = true, bool pressesButtons = true, bool followsHints = false)
        {
            this.followsHints = followsHints;
            this.game = game;
            this.room = room;
            this.taps = taps;
            PressesButtons = pressesButtons;
            position = room.Walk[0];
            Look = new SeekerLook(position, new Vec3(0, 0, 1), true);
        }

        /// <summary>Call before the game's own Tick, and pass Look on to it.</summary>
        public void Tick(double now)
        {
            float step = double.IsNaN(lastNow) ? 0f : (float)(now - lastNow) * Speed;
            lastNow = now;
            if (game.Phase == GamePhase.Scanning && !wasScanning)
                knowsPlaceFrom = now + SecondsToStart;
            wasScanning = game.Phase == GamePhase.Scanning;
            switch (game.Phase)
            {
                case GamePhase.Start:
                    if (PressesButtons)
                        game.AskToScan();
                    break;
                case GamePhase.AskingGrownUp:
                    if (double.IsNaN(askedSince))
                        askedSince = now;
                    if (!PressesButtons || now - askedSince < SecondsToHold)
                        break;
                    askedSince = double.NaN;
                    game.AgreeToScan();
                    break;
                case GamePhase.Scanning:
                    Scan(now, step);
                    break;
                case GamePhase.Approving:
                    if (!PressesButtons)
                        break;
                    if (!game.IsSumRight)
                        game.Solve();
                    if (game.IsSumRight && game.Proposed != asked)
                    {
                        game.HoldApprove(true);
                        asked = game.Proposed;
                    }
                    break;
                case GamePhase.Hunting when followsHints:
                    FollowHints(now, step);
                    break;
                case GamePhase.Hunting:
                    Hunt(now, step);
                    break;
            }
            Look = new SeekerLook(Look.Position, Look.Forward, now >= knowsPlaceFrom);
        }

        void Scan(double now, float step)
        {
            if (nextPoint >= room.Walk.Count)
            {
                nextPoint = 0;
                roundsOfRoom++;
            }
            if (WalkTo(room.Walk[nextPoint], step))
                nextPoint++;
            double turn = now / TurnSeconds * 2 * Math.PI;
            // From nearly level to nearly at its own feet.
            float down = -1.3f + (float)Math.Cos(turn * 0.7);
            Look = new SeekerLook(position, new Vec3((float)Math.Sin(turn), down, (float)Math.Cos(turn)), true);
            if (PressesButtons && HasSeenRoom && game.CanFinishScan)
                game.FinishScan();
        }

        void Hunt(double now, float step)
        {
            HiddenCreature creature = game.Round.Creatures.FirstOrDefault(c => c.Id == target && !c.IsFound);
            if (creature == null)
            {
                // Watches what it found for a moment before it goes on.
                if (target != 0 && double.IsNaN(watchUntil))
                    watchUntil = now + WatchSeconds;
                if (now < watchUntil)
                    return;
                watchUntil = double.NaN;
                creature = game.Round.Creatures.Where(c => !c.IsFound).OrderBy(c => Flat.Distance(position, c.Pose.Position)).First();
                target = creature.Id;
                arrivedAt = double.NaN;
            }

            Vec3 p = creature.Pose.Position;
            if (Flat.Distance(position, p) > StopAt)
                WalkTo(new Vec3(p.X, position.Y, p.Z), step);
            else if (double.IsNaN(arrivedAt))
                arrivedAt = now;
            Look = new SeekerLook(position, new Vec3(p.X - position.X, p.Y + 0.1f - position.Y, p.Z - position.Z), true);

            if (taps && now - arrivedAt >= SettleSeconds)
                game.Tap(creature.Id);
        }

        void FollowHints(double now, float step)
        {
            const float closeBy = 1.3f, lookDown = -0.6f;
            const double inFront = 0.8;
            Hints hints = game.CurrentHints;
            if (now < watchUntil)
                return;
            HiddenCreature seen = game.Round.Creatures.FirstOrDefault(c => !c.IsFound && Flat.Distance(position, c.Pose.Position) <= closeBy
                && Cosine(facing, c.Pose.Position) > inFront);
            if (seen != null && taps)
            {
                Vec3 p = seen.Pose.Position;
                Look = new SeekerLook(position, new Vec3(p.X - position.X, p.Y + 0.1f - position.Y, p.Z - position.Z), true);
                target = seen.Id;
                if (double.IsNaN(arrivedAt))
                    arrivedAt = now;
                if (now - arrivedAt < SettleSeconds)
                    return;
                game.Tap(seen.Id);
                arrivedAt = double.NaN;
                watchUntil = now + WatchSeconds;
                return;
            }
            arrivedAt = double.NaN;
            if (hints.ShowRing)
            {
                // It sees the creature in the ring, and goes straight to it.
                Vec3 p = game.Round.Creatures.First(c => c.Id == hints.TargetId).Pose.Position;
                double angle = Math.Atan2(p.X - position.X, p.Z - position.Z);
                facing = new Vec3((float)Math.Sin(angle), 0, (float)Math.Cos(angle));
                if (seen == null)
                    WalkTo(new Vec3(p.X, position.Y, p.Z), step);
            }
            else if (hints.ShowArrow)
            {
                double angle = Math.Atan2(facing.X, facing.Z) + hints.ArrowDegrees * Math.PI / 180;
                facing = new Vec3((float)Math.Sin(angle), 0, (float)Math.Cos(angle));
                if (seen == null)
                    position = new Vec3(position.X + facing.X * step, position.Y, position.Z + facing.Z * step);
            }
            Look = new SeekerLook(position, new Vec3(facing.X, lookDown, facing.Z), true);
        }

        double Cosine(Vec3 way, Vec3 p)
        {
            double x = p.X - position.X, z = p.Z - position.Z, length = Math.Sqrt(x * x + z * z);
            return length == 0 ? 1 : (x * way.X + z * way.Z) / length;
        }

        // Gives true on arrival.
        bool WalkTo(Vec3 to, float step)
        {
            float distance = Flat.Distance(position, to);
            if (distance <= step)
            {
                position = to;
                return true;
            }
            position = new Vec3(position.X + (to.X - position.X) * step / distance, position.Y, position.Z + (to.Z - position.Z) * step / distance);
            return false;
        }
    }
}
