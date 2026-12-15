using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace CreatureHunt.Core
{
    public enum Verdict { NotEnoughData, Pass, Fail }

    /// <summary>What the two iPads measured during the bare test, and whether it met the pass marks.</summary>
    public sealed class TestLog
    {
        const float MaxOffsetMeters = 0.30f;
        const double FiveMinutesSeconds = 300;
        const double LaterDayHours = 8;
        const double MaxReopenSeconds = 30;
        const int ReopenTriesCounted = 5;
        const int ReopenTriesNeeded = 4;
        const int FormatNumber = 1;
        static readonly byte[] Magic = Encoding.ASCII.GetBytes("CHTL");

        readonly struct Offset
        {
            public readonly string Device;
            public readonly double Seconds;
            public readonly float Meters;

            public Offset(string device, double seconds, float meters)
            {
                Device = device;
                Seconds = seconds;
                Meters = meters;
            }
        }

        readonly struct Reopening
        {
            public readonly string Device;
            public readonly double RoomAgeHours;
            public readonly double Seconds;
            public readonly bool Recognized;

            public Reopening(string device, double roomAgeHours, double seconds, bool recognized)
            {
                Device = device;
                RoomAgeHours = roomAgeHours;
                Seconds = seconds;
                Recognized = recognized;
            }
        }

        readonly struct SaveEntry
        {
            public readonly string Device;
            public readonly int SaveCount;
            public readonly int PlaneCount;
            public readonly int MapBytes;

            public SaveEntry(string device, int saveCount, int planeCount, int mapBytes)
            {
                Device = device;
                SaveCount = saveCount;
                PlaneCount = planeCount;
                MapBytes = mapBytes;
            }
        }

        readonly List<Offset> offsets = new();
        readonly List<Reopening> reopenings = new();
        readonly List<SaveEntry> saves = new();
        readonly List<KeyValuePair<string, int>> furniture = new();

        /// <summary>Goes up with every change, so a screen can tell when the log needs saving again.</summary>
        public int Changes { get; private set; }

        public void AddOffset(string device, double secondsSinceLineUp, float meters)
        {
            Changes++;
            offsets.Add(new Offset(RequireText(device, nameof(device)), secondsSinceLineUp, meters));
        }

        /// <summary>True when exactly this reading is already here, so the other iPad can send it again without harm.</summary>
        public bool HasOffset(string device, double secondsSinceLineUp, float meters)
        {
            return offsets.Any(offset => offset.Device == device && offset.Seconds == secondsSinceLineUp && offset.Meters == meters);
        }

        public void AddReopen(string device, double roomAgeHours, double seconds, bool recognized)
        {
            Changes++;
            reopenings.Add(new Reopening(RequireText(device, nameof(device)), roomAgeHours, seconds, recognized));
        }

        public void AddSave(string device, int saveCount, int planeCount, int mapBytes)
        {
            Changes++;
            saves.Add(new SaveEntry(RequireText(device, nameof(device)), saveCount, planeCount, mapBytes));
        }

        /// <summary>Sets how many pieces of one kind of furniture were in the room; a second call for the same label replaces the first.</summary>
        public void SetFurniture(string label, int count)
        {
            RequireText(label, nameof(label));
            Changes++;
            int index = furniture.FindIndex(entry => entry.Key == label);
            var entry = new KeyValuePair<string, int>(label, count);
            if (index >= 0)
                furniture[index] = entry;
            else
                furniture.Add(entry);
        }

        /// <summary>Fail on any reading over 30 cm; Pass once two different devices each have a reading at five minutes or later.</summary>
        public Verdict SameSpot()
        {
            // Written as "not within" so that a broken reading (not a number) fails instead of slipping through.
            if (offsets.Any(offset => !(offset.Meters <= MaxOffsetMeters)))
                return Verdict.Fail;

            int devicesAtFiveMinutes = offsets
                .Where(offset => offset.Seconds >= FiveMinutesSeconds)
                .Select(offset => offset.Device)
                .Distinct()
                .Count();
            return devicesAtFiveMinutes >= 2 ? Verdict.Pass : Verdict.NotEnoughData;
        }

        /// <summary>Judged on the device's last five tries on a room at least 8 hours old: 4 of 5 recognized within 30 seconds passes.</summary>
        public Verdict Reopen(string device)
        {
            List<Reopening> tries = reopenings
                .Where(r => r.Device == device && r.RoomAgeHours >= LaterDayHours)
                .ToList();
            if (tries.Count < ReopenTriesCounted)
                return Verdict.NotEnoughData;

            int successes = tries
                .Skip(tries.Count - ReopenTriesCounted)
                .Count(r => r.Recognized && r.Seconds <= MaxReopenSeconds);
            return successes >= ReopenTriesNeeded ? Verdict.Pass : Verdict.Fail;
        }

        public string ToText()
        {
            CultureInfo c = CultureInfo.InvariantCulture;
            var text = new StringBuilder();
            foreach (Offset o in offsets)
                text.AppendLine(string.Format(c, "Offset {0}: {1:0.#} s after line-up, {2:0.0} cm", o.Device, o.Seconds, o.Meters * 100f));
            foreach (Reopening r in reopenings)
                text.AppendLine(string.Format(c, "Reopen {0}: room {1:0.##} h old, {2:0.#} s, {3}", r.Device, r.RoomAgeHours, r.Seconds, r.Recognized ? "recognized" : "not recognized"));
            foreach (SaveEntry s in saves)
                text.AppendLine(string.Format(c, "Save {0}: save {1}, {2} planes, map {3} bytes", s.Device, s.SaveCount, s.PlaneCount, s.MapBytes));
            foreach (KeyValuePair<string, int> f in furniture)
                text.AppendLine(string.Format(c, "Furniture {0}: {1}", f.Key, f.Value));

            text.AppendLine("Same spot: " + SameSpot());
            foreach (string device in reopenings.Select(r => r.Device).Distinct())
                text.AppendLine("Reopen " + device + ": " + Reopen(device));
            return text.ToString();
        }

        public byte[] ToBytes()
        {
            using var stream = new MemoryStream();
            using (var writer = new BinaryWriter(stream, Encoding.UTF8, true))
            {
                writer.Write(Magic);
                writer.Write(FormatNumber);

                writer.Write(offsets.Count);
                foreach (Offset o in offsets)
                {
                    Bytes.WriteString(writer, o.Device);
                    writer.Write(o.Seconds);
                    writer.Write(o.Meters);
                }

                writer.Write(reopenings.Count);
                foreach (Reopening r in reopenings)
                {
                    Bytes.WriteString(writer, r.Device);
                    writer.Write(r.RoomAgeHours);
                    writer.Write(r.Seconds);
                    writer.Write(r.Recognized);
                }

                writer.Write(saves.Count);
                foreach (SaveEntry s in saves)
                {
                    Bytes.WriteString(writer, s.Device);
                    writer.Write(s.SaveCount);
                    writer.Write(s.PlaneCount);
                    writer.Write(s.MapBytes);
                }

                writer.Write(furniture.Count);
                foreach (KeyValuePair<string, int> f in furniture)
                {
                    Bytes.WriteString(writer, f.Key);
                    writer.Write(f.Value);
                }
            }
            return Bytes.Seal(stream);
        }

        /// <summary>Reads a log written by ToBytes. Anything unreadable, including null, gives an empty log.</summary>
        public static TestLog FromBytes(byte[] data) => TryFromBytes(data, out TestLog log) ? log : new TestLog();

        /// <summary>Like FromBytes, but says whether the bytes were a log at all. The log is empty when they were not.</summary>
        public static bool TryFromBytes(byte[] data, out TestLog result)
        {
            result = new TestLog();
            if (!Bytes.IsIntact(data))
                return false;

            var reader = new ByteReader(data, data.Length - Bytes.HashSize);
            byte[] magic = reader.ReadBytes(Magic.Length);
            if (!reader.Ok || !magic.SequenceEqual(Magic) || reader.ReadInt() != FormatNumber)
                return false;

            var log = new TestLog();
            int offsetCount = reader.ReadCount(4 + 8 + 4);
            for (int i = 0; i < offsetCount && reader.Ok; i++)
                log.offsets.Add(new Offset(reader.ReadString(), reader.ReadDouble(), reader.ReadFloat()));

            int reopenCount = reader.ReadCount(4 + 8 + 8 + 1);
            for (int i = 0; i < reopenCount && reader.Ok; i++)
                log.reopenings.Add(new Reopening(reader.ReadString(), reader.ReadDouble(), reader.ReadDouble(), reader.ReadBool()));

            int saveCount = reader.ReadCount(4 + 4 + 4 + 4);
            for (int i = 0; i < saveCount && reader.Ok; i++)
                log.saves.Add(new SaveEntry(reader.ReadString(), reader.ReadInt(), reader.ReadInt(), reader.ReadInt()));

            int furnitureCount = reader.ReadCount(4 + 4);
            for (int i = 0; i < furnitureCount && reader.Ok; i++)
                log.furniture.Add(new KeyValuePair<string, int>(reader.ReadString(), reader.ReadInt()));

            if (!reader.Ok || reader.Remaining != 0)
                return false;
            result = log;
            return true;
        }

        static string RequireText(string value, string name)
        {
            if (string.IsNullOrEmpty(value))
                throw new ArgumentException("A name is required.", name);
            return value;
        }
    }
}
