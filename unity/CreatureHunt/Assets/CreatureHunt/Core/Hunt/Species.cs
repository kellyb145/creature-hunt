using System;
using System.Collections.Generic;
using System.Linq;

namespace CreatureHunt.Core
{
    public static class Species
    {
        // A new creature gets one line here: what the game calls it, what the voice says in "You found the ...!", and whether
        // its real model is there. The others are stand-ins that wait for theirs, and nobody hunts them.
        static readonly (string id, string spoken, bool isReady)[] Table =
        {
            ("sprout", "lemon monster", true),
            ("spike", "baby dragon", true),
            ("bat", "bat", true),
            ("furball", "fluffy monster", true),
            ("jelly", "jelly monster", true),
            ("pear", "floppy monster", true),
            ("unicorn", "unicorn", true),
            ("ladybug", "ladybug", true),
            ("longneck", "dinosaur", true),
            ("cow", "cow", false),
            ("donkey", "donkey", false),
            ("deer", "deer", false),
            ("alpaca", "alpaca", false),
            ("bull", "bull", false),
            ("fox", "fox", false),
            ("shiba", "dog", false),
            ("stag", "stag", false),
            ("husky", "husky", false),
            ("wolf", "wolf", false),
            ("whitehorse", "white horse", false),
            ("horse", "horse", false),
        };

        public static readonly IReadOnlyList<string> All = Table.Select(species => species.id).ToArray();

        /// <summary>The creatures that hide in a hunt.</summary>
        public static readonly IReadOnlyList<string> InHunt = Table.Where(species => species.isReady).Select(species => species.id).ToArray();

        public static string SpokenName(string species)
        {
            foreach ((string id, string spoken, bool _) in Table)
                if (id == species)
                    return spoken;
            throw new ArgumentException($"There is no spoken name for \"{species}\".", nameof(species));
        }
    }
}
