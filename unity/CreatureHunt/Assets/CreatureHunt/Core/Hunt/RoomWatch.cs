using System;
using System.Collections.Generic;

namespace CreatureHunt.Core
{
    /// <summary>What the iPad's AR session says in one frame.</summary>
    public readonly struct MapReport
    {
        public readonly bool Running;
        public readonly bool Tracking;

        /// <summary>True while it builds its map from nothing or looks for an old one.</summary>
        public readonly bool StartingOver;

        /// <summary>The time stamp of the newest camera picture. Only whether it changes matters.</summary>
        public readonly long Picture;

        public MapReport(bool running, bool tracking, bool startingOver, long picture)
        {
            Running = running;
            Tracking = tracking;
            StartingOver = startingOver;
            Picture = picture;
        }
    }

    /// <summary>
    /// Decides when the iPad's map started again or may have shifted, so that no old place means anything any more. That is:
    /// the game asked for a new map; the AR package started a failed session again; the session was stopped; ARKit builds its
    /// map anew or looks for the old one; or no new picture came for a second, which is all there is to see of an
    /// interruption, as the package does not pass on ARKit's own news of it. Smaller jumps are for PlaceGuard.
    /// </summary>
    public sealed class RoomWatch
    {
        // Longer than any hiccup of the camera.
        const double SecondsUntilLost = 0.5;
        const double SecondsUntilNewRoom = 1.0;

        // When the app itself stands still, no picture can come, and that says nothing about the camera.
        const double LongestFrame = 0.1;

        // A new map always begins without tracking. If that was never seen, this much tracking is believed all the same.
        const double SecondsToBelieve = 2.0;

        readonly HashSet<(ulong, ulong)> old = new HashSet<(ulong, ulong)>();
        double last = double.NaN;
        long picture;
        double withoutPicture;
        double believed;

        // True from the start of a new map until the session is seen to begin it. Until then its reports are the old map's.
        bool isWaiting = true;
        bool hasTracked;

        /// <summary>Goes up when places given out before are worth nothing.</summary>
        public int RoomNumber { get; private set; }

        public bool IsTracking { get; private set; }

        /// <summary>The game has asked for a new map.</summary>
        public void StartedFresh() => NewRoom();

        /// <summary>
        /// Something else may have started the map again. Before anyone was given a place there is nothing to take back, and a
        /// session that fails again and again must not start the scan again each time.
        /// </summary>
        public void SessionStartedOver()
        {
            if (hasTracked)
                NewRoom();
            else
                Wait();
        }

        /// <summary>Call when the session has just said where a surface is.</summary>
        public void SurfaceChanged((ulong, ulong) id)
        {
            if (!isWaiting)
                old.Remove(id);
        }

        /// <summary>True for a surface that may still be where the old map had it.</summary>
        public bool IsOld((ulong, ulong) id) => isWaiting || old.Contains(id);

        /// <param name="surfaces">All surfaces the session holds now.</param>
        public void Tick(double now, MapReport report, IEnumerable<(ulong, ulong)> surfaces)
        {
            double passed = double.IsNaN(last) ? 0 : Math.Min(LongestFrame, Math.Max(0, now - last));
            last = now;
            bool isNewPicture = report.Picture != picture;
            picture = report.Picture;
            withoutPicture = isNewPicture ? 0 : withoutPicture + passed;

            if (hasTracked && (!report.Running || !report.Tracking && report.StartingOver || withoutPicture >= SecondsUntilNewRoom))
                NewRoom();
            if (isWaiting && isNewPicture && report.Running)
            {
                believed += passed;
                if (!report.Tracking || believed >= SecondsToBelieve)
                {
                    isWaiting = false;
                    old.Clear();
                    old.UnionWith(surfaces);
                }
            }
            IsTracking = !isWaiting && report.Running && report.Tracking && withoutPicture < SecondsUntilLost;
            hasTracked |= IsTracking;
        }

        void NewRoom()
        {
            RoomNumber++;
            hasTracked = false;
            Wait();
        }

        void Wait()
        {
            isWaiting = true;
            believed = 0;
            IsTracking = false;
        }
    }
}
