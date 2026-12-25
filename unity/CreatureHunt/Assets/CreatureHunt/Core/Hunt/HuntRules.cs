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

    public static class HuntSettings
    {
        /// <summary>
        /// Lets creatures use what the iPad calls a table, a seat or a wall: on tables, under tables and seats, and on walls.
        /// Off until a test on a real iPad has shown that it never calls a stove a table or an oven front a wall.
        /// </summary>
        public const bool TableAndWallSpots = false;
    }

    /// <summary>The numbers that make a level easy or hard.</summary>
    public sealed class LevelRules
    {
        static readonly LevelRules Easy = new LevelRules(3f, 20, true, 1f, 1.0f, Band.Open);
        static readonly LevelRules Medium = new LevelRules(2f, 60, false, 1f, 1.5f, Band.Open, Band.Tucked);
        static readonly LevelRules Hard = new LevelRules(1f, 120, false, 0.7f, 2.0f, Band.Open, Band.Tucked, Band.Tricky);

        /// <summary>Footprints show when a creature is this near.</summary>
        public float FootprintMeters { get; }

        /// <summary>The arrow shows after this long without a find.</summary>
        public double ArrowAfterSeconds { get; }

        /// <summary>The kinds of spot used, easiest first.</summary>
        public IReadOnlyList<Band> Bands { get; }

        public bool FindsByLooking { get; }
        public float CreatureScale { get; }

        /// <summary>Creatures hide at least this far from the child at the start, when there is room.</summary>
        public float FromSeekerMeters { get; }

        LevelRules(float footprintMeters, double arrowAfterSeconds, bool findsByLooking, float creatureScale, float fromSeekerMeters, params Band[] bands)
        {
            FootprintMeters = footprintMeters;
            ArrowAfterSeconds = arrowAfterSeconds;
            FindsByLooking = findsByLooking;
            CreatureScale = creatureScale;
            FromSeekerMeters = fromSeekerMeters;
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
