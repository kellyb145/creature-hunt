using System.Collections.Generic;
using System.Linq;

namespace CreatureHunt.Core
{
    /// <summary>One creature in its hiding place. Only HuntRound marks it found.</summary>
    public sealed class HiddenCreature
    {
        public int Id { get; }
        public string Species { get; }
        public PoseData Pose { get; }
        public Band Band { get; }
        public PropKind Prop { get; }

        /// <summary>True when the prop is closed around the creature.</summary>
        public bool InsideProp { get; }

        public float Scale { get; }
        public bool IsFound { get; internal set; }
        public byte FoundBy { get; internal set; }

        public HiddenCreature(int id, string species, PoseData pose, Band band, PropKind prop, bool insideProp, float scale)
        {
            Id = id;
            Species = species;
            Pose = pose;
            Band = band;
            Prop = prop;
            InsideProp = insideProp;
            Scale = scale;
        }
    }

    public enum CatchResult { Found, AlreadyFound, Unknown }

    /// <summary>A creature was found: which, by whom and when.</summary>
    public readonly struct HuntEvent
    {
        public readonly int CreatureId;
        public readonly byte Player;
        public readonly double At;

        public HuntEvent(int creatureId, byte player, double at)
        {
            CreatureId = creatureId;
            Player = player;
            At = at;
        }
    }

    /// <summary>The one place that knows where creatures are and which have been found.</summary>
    public sealed class HuntRound
    {
        readonly Queue<HuntEvent> events = new Queue<HuntEvent>();

        public IReadOnlyList<HiddenCreature> Creatures { get; }
        public int Left
        {
            get
            {
                // Asked in every frame, so without anything that leaves memory behind.
                int left = 0;
                for (int i = 0; i < Creatures.Count; i++)
                    left += Creatures[i].IsFound ? 0 : 1;
                return left;
            }
        }

        public bool IsOver => Left == 0;

        public HuntRound(IReadOnlyList<HiddenCreature> creatures) => Creatures = creatures.ToArray();

        public CatchResult TryCatch(byte player, int creatureId, double now)
        {
            HiddenCreature creature = Creatures.FirstOrDefault(c => c.Id == creatureId);
            if (creature == null)
                return CatchResult.Unknown;
            if (creature.IsFound)
                return CatchResult.AlreadyFound;
            creature.IsFound = true;
            creature.FoundBy = player;
            events.Enqueue(new HuntEvent(creatureId, player, now));
            return CatchResult.Found;
        }

        public bool TryTakeEvent(out HuntEvent e) => events.TryDequeue(out e);
    }
}
