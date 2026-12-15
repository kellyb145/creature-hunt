using System.Collections.Generic;
using CreatureHunt.Core;

namespace CreatureHunt.Tests
{
    /// <summary>Like the real one, it never recognizes a room in the same moment that the map is applied.</summary>
    public sealed class FakeTracker : IRoomTracker
    {
        bool recognized;
        int looksUntilRecognized;

        public string OsVersion { get; set; } = "26.1";
        public int RoomNumber { get; private set; }

        /// <summary>When true the room is recognized on the second look after a map is applied.</summary>
        public bool RecognizeOnApply { get; set; } = true;

        /// <summary>When true every map is turned down, as if iPadOS could not read it.</summary>
        public bool RefuseMaps { get; set; }

        public List<byte[]> AppliedMaps { get; } = new();

        public bool IsRecognized
        {
            get
            {
                if (looksUntilRecognized > 0 && --looksUntilRecognized == 0) recognized = true;
                return recognized;
            }
            set
            {
                looksUntilRecognized = 0;
                recognized = value;
            }
        }

        public bool TryApplyMap(byte[] map)
        {
            if (RefuseMaps) return false;
            AppliedMaps.Add((byte[])map.Clone());
            RoomNumber++;
            IsRecognized = false;
            if (RecognizeOnApply) looksUntilRecognized = 2;
            return true;
        }

        /// <summary>The iPad starts a fresh scan, so the map it was given no longer applies.</summary>
        public void StartFreshScan()
        {
            RoomNumber++;
            IsRecognized = false;
        }
    }
}
