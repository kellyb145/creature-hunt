using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace CreatureHunt.Core
{
    public sealed class RoomInfo
    {
        public string Id { get; set; }
        public string OsVersion { get; set; }
        public DateTimeOffset SavedUtc { get; set; }
        public int SaveCount { get; set; }
        public int PlaneCount { get; set; }
        public PoseData? Creature { get; set; }
    }

    public enum RoomLoadError { None, NotFound, Damaged }

    /// <summary>
    /// Saved rooms, one file each: &lt;id&gt;.room. Saving goes through &lt;id&gt;.room.tmp and keeps the file it replaces
    /// as &lt;id&gt;.room.bak, so a cut-off or damaged save still leaves the previous one to open.
    /// </summary>
    public sealed class RoomStore
    {
        const string RoomSuffix = ".room";
        const string TempSuffix = ".room.tmp";
        const string PreviousSuffix = ".room.bak";
        const int FormatNumber = 1;
        static readonly byte[] Magic = Encoding.ASCII.GetBytes("CHRM");
        static readonly TimeSpan MaxOffset = TimeSpan.FromHours(14);

        readonly string folder;

        public RoomStore(string folder)
        {
            if (string.IsNullOrEmpty(folder))
                throw new ArgumentException("A folder is required.", nameof(folder));
            this.folder = folder;
        }

        public void Save(RoomInfo info, byte[] map)
        {
            if (info == null)
                throw new ArgumentNullException(nameof(info));
            if (map == null)
                throw new ArgumentNullException(nameof(map));
            string stem = FileStem(info.Id);

            byte[] bytes = Serialize(info, map);
            Directory.CreateDirectory(folder);
            string path = PathFor(stem, RoomSuffix);
            string temp = PathFor(stem, TempSuffix);
            string previous = PathFor(stem, PreviousSuffix);

            using (var file = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                file.Write(bytes, 0, bytes.Length);
                file.Flush(true);
            }

            if (!File.Exists(path))
            {
                File.Move(temp, path);
            }
            else if (TryReadFile(path, stem, out _, out _))
            {
                File.Replace(temp, path, previous);
            }
            else
            {
                // A damaged file must not become the previous copy and push out a good one.
                File.Delete(path);
                File.Move(temp, path);
            }
        }

        public RoomLoadError Load(string id, out RoomInfo info, out byte[] map, out bool usedPrevious)
        {
            string stem = FileStem(id);
            string path = PathFor(stem, RoomSuffix);
            string previous = PathFor(stem, PreviousSuffix);

            usedPrevious = false;
            if (TryReadFile(path, stem, out info, out map))
                return RoomLoadError.None;

            if (TryReadFile(previous, stem, out info, out map))
            {
                usedPrevious = true;
                return RoomLoadError.None;
            }

            return File.Exists(path) || File.Exists(previous) ? RoomLoadError.Damaged : RoomLoadError.NotFound;
        }

        /// <summary>Every room that can be opened, newest first. Damaged rooms are left out.</summary>
        public IReadOnlyList<RoomInfo> List()
        {
            var rooms = new List<RoomInfo>();
            if (!Directory.Exists(folder))
                return rooms;

            var stems = new HashSet<string>();
            foreach (string file in Directory.GetFiles(folder))
            {
                string name = Path.GetFileName(file);
                string stem = StemOf(name, RoomSuffix) ?? StemOf(name, PreviousSuffix);
                if (stem != null)
                    stems.Add(stem);
            }

            foreach (string stem in stems)
            {
                if (Load(stem, out RoomInfo info, out _, out _) == RoomLoadError.None)
                    rooms.Add(info);
            }
            return rooms.OrderByDescending(r => r.SavedUtc).ThenBy(r => r.Id, StringComparer.Ordinal).ToList();
        }

        static string StemOf(string fileName, string suffix)
        {
            if (!fileName.EndsWith(suffix, StringComparison.Ordinal))
                return null;
            string stem = fileName.Substring(0, fileName.Length - suffix.Length);
            return Guid.TryParseExact(stem, "D", out _) ? stem : null;
        }

        /// <summary>The file name stem for an id: only the plain GUID shapes are accepted, so an id can never be a path.</summary>
        static string FileStem(string id)
        {
            if (id == null || !(Guid.TryParseExact(id, "D", out Guid guid) || Guid.TryParseExact(id, "N", out guid)))
                throw new ArgumentException("A room id must be a GUID such as 6f9619ff-8b86-d011-b42d-00c04fc964ff.", nameof(id));
            return guid.ToString("D");
        }

        string PathFor(string stem, string suffix) => Path.Combine(folder, stem + suffix);

        static byte[] Serialize(RoomInfo info, byte[] map)
        {
            using var stream = new MemoryStream();
            using (var writer = new BinaryWriter(stream, Encoding.UTF8, true))
            {
                writer.Write(Magic);
                writer.Write(FormatNumber);
                Bytes.WriteString(writer, info.Id);
                Bytes.WriteString(writer, info.OsVersion ?? string.Empty);
                writer.Write(info.SavedUtc.UtcTicks);
                writer.Write(info.SavedUtc.Offset.Ticks);
                writer.Write(info.SaveCount);
                writer.Write(info.PlaneCount);
                writer.Write(info.Creature.HasValue);
                if (info.Creature.HasValue)
                {
                    PoseData pose = info.Creature.Value;
                    writer.Write(pose.Position.X);
                    writer.Write(pose.Position.Y);
                    writer.Write(pose.Position.Z);
                    writer.Write(pose.Qx);
                    writer.Write(pose.Qy);
                    writer.Write(pose.Qz);
                    writer.Write(pose.Qw);
                }
                writer.Write(map.Length);
                writer.Write(map);
            }
            return Bytes.Seal(stream);
        }

        /// <summary>
        /// Reads one room file. False for a missing, unreadable or damaged file, or one whose id is not the one asked for.
        /// A file that cannot be opened (for example because it is locked) counts as unreadable, and Load then reports it as damaged.
        /// </summary>
        static bool TryReadFile(string path, string stem, out RoomInfo info, out byte[] map)
        {
            info = null;
            map = null;

            byte[] data;
            try
            {
                if (!File.Exists(path))
                    return false;
                data = File.ReadAllBytes(path);
            }
            catch (IOException)
            {
                return false;
            }
            catch (UnauthorizedAccessException)
            {
                return false;
            }

            if (!Bytes.IsIntact(data))
                return false;

            var reader = new ByteReader(data, data.Length - Bytes.HashSize);
            byte[] magic = reader.ReadBytes(Magic.Length);
            if (!reader.Ok || !magic.SequenceEqual(Magic) || reader.ReadInt() != FormatNumber)
                return false;

            var room = new RoomInfo
            {
                Id = reader.ReadString(),
                OsVersion = reader.ReadString(),
            };
            long utcTicks = reader.ReadLong();
            long offsetTicks = reader.ReadLong();
            room.SaveCount = reader.ReadInt();
            room.PlaneCount = reader.ReadInt();
            if (reader.ReadBool())
            {
                var position = new Vec3(reader.ReadFloat(), reader.ReadFloat(), reader.ReadFloat());
                room.Creature = new PoseData(position, reader.ReadFloat(), reader.ReadFloat(), reader.ReadFloat(), reader.ReadFloat());
            }
            int mapLength = reader.ReadInt();
            byte[] mapBytes = reader.ReadBytes(mapLength);
            if (!reader.Ok || reader.Remaining != 0)
                return false;

            if (!Guid.TryParseExact(room.Id, "D", out Guid storedId) && !Guid.TryParseExact(room.Id, "N", out storedId))
                return false;
            if (storedId.ToString("D") != stem)
                return false;
            if (utcTicks < DateTime.MinValue.Ticks || utcTicks > DateTime.MaxValue.Ticks)
                return false;
            if (offsetTicks < -MaxOffset.Ticks || offsetTicks > MaxOffset.Ticks)
                return false;

            try
            {
                room.SavedUtc = new DateTimeOffset(new DateTime(utcTicks, DateTimeKind.Utc)).ToOffset(new TimeSpan(offsetTicks));
            }
            catch (ArgumentException)
            {
                // An offset that is not a whole number of minutes, or that pushes the local time out of range, is not a date we wrote.
                return false;
            }

            info = room;
            map = mapBytes;
            return true;
        }
    }
}
