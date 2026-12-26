using System.Collections.Generic;
using CreatureHunt.Core;
using UnityEngine;

namespace CreatureHunt.Game
{
    /// <summary>Where the game gets the room from: ARKit on the iPad, or a made-up room on the PC.</summary>
    public interface IRoomSource
    {
        /// <summary>False while the iPad does not know where it is.</summary>
        bool IsTracking { get; }

        Camera Camera { get; }

        /// <summary>The space that surfaces and creatures are measured in.</summary>
        Transform Space { get; }

        IReadOnlyList<RoomSurface> Surfaces { get; }

        /// <summary>Goes up each time old positions stop meaning anything.</summary>
        int RoomNumber { get; }

        bool IsCameraBlocked { get; }

        /// <summary>True once the camera may be used. iPadOS asks for that the first time, and stops the game meanwhile.</summary>
        bool IsCameraAllowed { get; }

        /// <summary>
        /// Keeps an eye on these places of the real room, in Space, instead of on those before. Null for none.
        /// </summary>
        void Watch(IReadOnlyList<Vec3> places);

        /// <summary>Where the watched places are now, in the same order. NaN for one that is not known.</summary>
        IReadOnlyList<Vec3> WatchedPlaces { get; }

        /// <summary>Forgets everything seen and starts over.</summary>
        void StartFreshScan();

        /// <summary>Turns looking for new surfaces on or off.</summary>
        void SetScanning(bool on);
    }
}
