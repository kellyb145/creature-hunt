using System;
using System.Collections.Generic;
using System.Linq;

namespace CreatureHunt.Core
{
    public static class Species
    {
        // A new creature gets one line here: what the game calls it, and what the voice says in "You found the ...!".
        static readonly (string id, string spoken)[] Table =
        {
            ("cow", "cow"),
            ("donkey", "donkey"),
            ("deer", "deer"),
            ("alpaca", "alpaca"),
            ("bull", "bull"),
            ("fox", "fox"),
            ("shiba", "dog"),
            ("stag", "stag"),
            ("husky", "husky"),
            ("wolf", "wolf"),
            ("whitehorse", "white horse"),
            ("horse", "horse"),
        };

        public static readonly IReadOnlyList<string> All = Table.Select(species => species.id).ToArray();

        public static string SpokenName(string species)
        {
            foreach ((string id, string spoken) in Table)
                if (id == species)
                    return spoken;
            throw new ArgumentException($"There is no spoken name for \"{species}\".", nameof(species));
        }
    }
}
