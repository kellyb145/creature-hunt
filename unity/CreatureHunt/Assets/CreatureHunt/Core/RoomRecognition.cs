using System;
using System.Text.RegularExpressions;

namespace CreatureHunt.Core
{
    /// <summary>
    /// Decides when this iPad counts as knowing where it is. ARKit's own calls are made elsewhere; this only follows what
    /// they report, so the rules can be tested without an iPad.
    /// </summary>
    public sealed class RoomRecognition
    {
        enum Room { None, Map, Fresh }

        // The app starts a new AR session at launch, which is the same as a fresh scan.
        Room room = Room.Fresh;
        bool armed = true;

        public bool IsRecognized { get; private set; }

        /// <summary>Goes up whenever positions start to mean something else: a map applied, a fresh scan or a reset.</summary>
        public int RoomNumber { get; private set; }

        /// <summary>A saved or received map was handed to ARKit. It is recognized once ARKit relocalizes to it.</summary>
        public void MapApplied() => Change(Room.Map);

        /// <summary>The session was reset to scan a room from scratch. It is recognized once tracking has started over.</summary>
        public void FreshScanStarted() => Change(Room.Fresh);

        /// <summary>The session was reset and no room is wanted.</summary>
        public void SessionReset() => Change(Room.None);

        /// <summary>
        /// What the session reports each frame. Tracking seen before the change does not count: after a map the session must
        /// first be seen starting over (initializing or relocalizing), after a fresh scan it must first be seen not tracking.
        /// </summary>
        public void Observe(bool tracking, bool startingOver)
        {
            if (!tracking)
            {
                IsRecognized = false;
                if (room == Room.Fresh || (room == Room.Map && startingOver))
                    armed = true;
                return;
            }
            if (room != Room.None && armed)
                IsRecognized = true;
        }

        void Change(Room next)
        {
            room = next;
            armed = false;
            IsRecognized = false;
            RoomNumber++;
        }
    }

    public enum MappingProgress { NotAvailable, Limited, Extending, Mapped }

    public static class WorldMapping
    {
        /// <summary>A room can be saved once iPadOS has mapped enough of it.</summary>
        public static bool CanSave(MappingProgress progress) => progress == MappingProgress.Extending || progress == MappingProgress.Mapped;
    }

    public static class OsVersionText
    {
        static readonly Regex Number = new Regex(@"\d+(\.\d+)*", RegexOptions.CultureInvariant);

        /// <summary>Just the version number, so both iPads write it the same way and no device name goes over the link.</summary>
        public static string Normalize(string raw)
        {
            if (string.IsNullOrEmpty(raw))
                return "unknown";
            Match match = Number.Match(raw);
            return match.Success ? match.Value : "unknown";
        }
    }
}
