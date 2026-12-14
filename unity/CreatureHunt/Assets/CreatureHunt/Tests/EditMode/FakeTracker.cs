using System.Collections.Generic;
using CreatureHunt.Core;

namespace CreatureHunt.Tests
{
    public sealed class FakeTracker : IRoomTracker
    {
        public string OsVersion { get; set; } = "26.1";
        public bool IsRecognized { get; set; }

        /// <summary>When true the room counts as recognized as soon as a map is applied.</summary>
        public bool RecognizeOnApply { get; set; } = true;

        public List<byte[]> AppliedMaps { get; } = new();

        public void ApplyMap(byte[] map)
        {
            AppliedMaps.Add((byte[])map.Clone());
            if (RecognizeOnApply) IsRecognized = true;
        }
    }
}
