using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace CreatureHunt.Ar
{
    /// <summary>Counts the planes ARKit has found, by what iPadOS thinks they are. iPads with an A12 chip or newer say; both test iPads do.</summary>
    public sealed class PlaneLabels : MonoBehaviour
    {
        public const string Floor = "floor";
        public const string Table = "table";
        public const string Seat = "seat";
        public const string Wall = "wall";
        public const string Other = "other";

        static readonly string[] Keys = { Floor, Table, Seat, Wall, Other };

        const PlaneClassifications WallLike = PlaneClassifications.WallFace | PlaneClassifications.InvisibleWallFace
            | PlaneClassifications.DoorFrame | PlaneClassifications.WindowFrame | PlaneClassifications.WallArt;

        [SerializeField] ARPlaneManager planes;

        public IReadOnlyDictionary<string, int> Counts
        {
            get
            {
                var found = new List<PlaneClassifications>();
                if (planes != null)
                {
                    foreach (ARPlane plane in planes.trackables)
                        found.Add(plane.classifications);
                }
                return Tally(found);
            }
        }

        public static string Classify(PlaneClassifications kind)
        {
            if ((kind & PlaneClassifications.Floor) != 0) return Floor;
            if ((kind & PlaneClassifications.Table) != 0) return Table;
            if ((kind & PlaneClassifications.SeatOfAnyType) != 0) return Seat;
            if ((kind & WallLike) != 0) return Wall;
            return Other;
        }

        public static IReadOnlyDictionary<string, int> Tally(IEnumerable<PlaneClassifications> found)
        {
            var counts = new Dictionary<string, int>();
            foreach (string key in Keys)
                counts[key] = 0;
            foreach (PlaneClassifications kind in found)
                counts[Classify(kind)]++;
            return counts;
        }
    }
}
