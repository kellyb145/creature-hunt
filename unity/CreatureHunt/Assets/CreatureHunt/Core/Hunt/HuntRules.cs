using System;
using System.Collections.Generic;

namespace CreatureHunt.Core
{
    public enum Level { Easy, Medium, Hard }

    /// <summary>How well a spot hides a creature, easiest first.</summary>
    public enum Band { Open, Tucked, Tricky }

    public enum RoundSize { Short, Normal, Long }

    /// <summary>Things the game draws for a creature to hide behind or in.</summary>
    public enum PropKind { None, Bush, Log, Box }

    /// <summary>The numbers that make a level easy or hard.</summary>
    public sealed class LevelRules
    {
        static readonly LevelRules Easy = new LevelRules(3f, 20, true, 1f, Band.Open);
        static readonly LevelRules Medium = new LevelRules(2f, 60, false, 1f, Band.Open, Band.Tucked);
        static readonly LevelRules Hard = new LevelRules(1f, 120, false, 0.7f, Band.Open, Band.Tucked, Band.Tricky);

        /// <summary>Footprints show when a creature is this near.</summary>
        public float FootprintMeters { get; }

        /// <summary>The arrow shows after this long without a find.</summary>
        public double ArrowAfterSeconds { get; }

        /// <summary>The kinds of spot used, easiest first.</summary>
        public IReadOnlyList<Band> Bands { get; }

        public bool FindsByLooking { get; }
        public float CreatureScale { get; }

        LevelRules(float footprintMeters, double arrowAfterSeconds, bool findsByLooking, float creatureScale, params Band[] bands)
        {
            FootprintMeters = footprintMeters;
            ArrowAfterSeconds = arrowAfterSeconds;
            FindsByLooking = findsByLooking;
            CreatureScale = creatureScale;
            Bands = bands;
        }

        public static LevelRules For(Level level) => level switch
        {
            Level.Easy => Easy,
            Level.Medium => Medium,
            Level.Hard => Hard,
            _ => throw new ArgumentOutOfRangeException(nameof(level), level, null),
        };
    }

    public static class RoundSizes
    {
        /// <summary>How many creatures one player hunts.</summary>
        public static int Count(RoundSize size) => size switch
        {
            RoundSize.Short => 4,
            RoundSize.Normal => 6,
            RoundSize.Long => 8,
            _ => throw new ArgumentOutOfRangeException(nameof(size), size, null),
        };
    }
}
