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

        readonly HuntGame game;
        readonly PracticeRoom room;
        readonly bool taps;
        Vec3 position;
        int nextPoint;
        int roundsOfRoom;
        double lastNow = double.NaN;
        double arrivedAt = double.NaN;
        int target;

        public SeekerLook Look { get; private set; }

        /// <summary>The creature it is going to, or 0.</summary>
        public int Target => target;

        public RobotPlayer(HuntGame game, PracticeRoom room, bool taps = true)
        {
            this.game = game;
            this.room = room;
            this.taps = taps;
            position = room.Walk[0];
            Look = new SeekerLook(position, new Vec3(0, 0, 1), true);
        }

        /// <summary>Call before the game's own Tick, and pass Look on to it.</summary>
        public void Tick(double now)
        {
            float step = double.IsNaN(lastNow) ? 0f : (float)(now - lastNow) * Speed;
            lastNow = now;
            switch (game.Phase)
            {
                case GamePhase.Start:
                    game.StartScan();
                    break;
                case GamePhase.Scanning:
                    Scan(now, step);
                    break;
                case GamePhase.Hunting:
                    Hunt(now, step);
                    break;
            }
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
            Look = new SeekerLook(position, new Vec3((float)Math.Sin(turn), -0.6f, (float)Math.Cos(turn)), true);
            if (roundsOfRoom > 0 && game.CanFinishScan)
                game.FinishScan();
        }

        void Hunt(double now, float step)
        {
            HiddenCreature creature = game.Round.Creatures.FirstOrDefault(c => c.Id == target && !c.IsFound);
            if (creature == null)
            {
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
