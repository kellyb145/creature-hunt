using System;
using CreatureHunt.Core;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
#if UNITY_IOS && !UNITY_EDITOR
using Unity.Collections;
using UnityEngine.XR.ARKit;
#endif

namespace CreatureHunt.Ar
{
    /// <summary>
    /// This iPad's picture of the room, from ARKit. The rules for when the room counts as recognized are in
    /// RoomRecognition; this class only passes ARKit's reports to it and ARKit's calls on.
    /// </summary>
    public sealed class ArRoomTracker : MonoBehaviour, IRoomTracker
    {
        [SerializeField] ARSession session;
        [SerializeField] ARPlaneManager planes;

        readonly RoomRecognition recognition = new RoomRecognition();

        public string OsVersion
        {
#if UNITY_IOS && !UNITY_EDITOR
            get => OsVersionText.Normalize(UnityEngine.iOS.Device.systemVersion);
#else
            get => OsVersionText.Normalize(null);
#endif
        }

        public bool IsRecognized => recognition.IsRecognized;
        public int RoomNumber => recognition.RoomNumber;

        /// <summary>True once iPadOS has mapped enough of the room to save it.</summary>
        public bool CanSave => WorldMapping.CanSave(CurrentMapping());

        /// <summary>What ARKit reported at the last frame, for the status line.</summary>
        public bool IsTracking { get; private set; }

        public NotTrackingReason NotTrackingReason { get; private set; }

        /// <summary>True when ARKit says the camera cannot be used, for example because it was turned off in Settings.</summary>
        public bool CameraUnavailable => !IsTracking && NotTrackingReason == NotTrackingReason.CameraUnavailable;

        public int PlaneCount => planes != null ? planes.trackables.count : 0;

        void Update()
        {
            XRSessionSubsystem subsystem = session != null ? session.subsystem : null;
            bool tracking = subsystem != null && subsystem.running && subsystem.trackingState == TrackingState.Tracking;
            bool startingOver = !tracking && subsystem != null && TrackingReport.IsStartingOver(subsystem.notTrackingReason);
            IsTracking = tracking;
            NotTrackingReason = subsystem != null ? subsystem.notTrackingReason : NotTrackingReason.Unsupported;
            recognition.Observe(tracking, startingOver);
        }

        /// <summary>Switches to this map. Gives false, and changes nothing, when iPadOS cannot use it. Never throws.</summary>
        public bool TryApplyMap(byte[] map)
        {
            if (map == null || map.Length == 0)
                return false;
#if UNITY_IOS && !UNITY_EDITOR
            try
            {
                if (session == null || !(session.subsystem is ARKitSessionSubsystem subsystem))
                    return false;
                using (var native = new NativeArray<byte>(map, Allocator.Persistent))
                {
                    if (!ARWorldMap.TryDeserialize(native, out ARWorldMap worldMap))
                        return false;
                    try
                    {
                        // Applying a map that is not valid would quietly start an empty session instead.
                        if (!worldMap.valid)
                            return false;
                        subsystem.ApplyWorldMap(worldMap);
                    }
                    finally
                    {
                        worldMap.Dispose();
                    }
                }
                recognition.MapApplied();
                return true;
            }
            catch (Exception failure)
            {
                Debug.LogWarning("The room map could not be applied: " + failure.Message);
                return false;
            }
#else
            return false;
#endif
        }

        /// <summary>Asks iPadOS for the room as bytes. Exactly one of the two callbacks is called, on the main thread.</summary>
        public void RequestMap(Action<byte[]> onDone, Action<string> onError)
        {
            if (!CanSave)
            {
                onError("The iPad has not seen enough of the room yet.");
                return;
            }
#if UNITY_IOS && !UNITY_EDITOR
            if (!(session != null && session.subsystem is ARKitSessionSubsystem subsystem))
            {
                onError("The AR session is not running.");
                return;
            }
            subsystem.GetARWorldMapAsync((status, worldMap) =>
            {
                if (status != ARWorldMapRequestStatus.Success)
                {
                    onError("iPadOS could not make the room map: " + status);
                    return;
                }
                byte[] bytes;
                try
                {
                    using (NativeArray<byte> serialized = worldMap.Serialize(Allocator.Persistent))
                        bytes = serialized.ToArray();
                }
                catch (Exception failure)
                {
                    onError("The room map could not be turned into bytes: " + failure.Message);
                    return;
                }
                finally
                {
                    worldMap.Dispose();
                }
                onDone(bytes);
            });
#else
            onError("Rooms can only be saved on an iPad.");
#endif
        }

        /// <summary>Forgets the map and scans the room from scratch.</summary>
        public void StartFreshScan()
        {
            RestartArSession();
            recognition.FreshScanStarted();
        }

        /// <summary>Starts the AR session over with no room in mind.</summary>
        public void ResetSession()
        {
            RestartArSession();
            recognition.SessionReset();
        }

        void RestartArSession()
        {
#if UNITY_IOS && !UNITY_EDITOR
            // An invalid map clears the one ARKit would otherwise start from again.
            if (session != null && session.subsystem is ARKitSessionSubsystem subsystem)
                subsystem.ApplyWorldMap(default);
#endif
            if (session != null)
                session.Reset();
        }

        MappingProgress CurrentMapping()
        {
#if UNITY_IOS && !UNITY_EDITOR
            if (session != null && session.subsystem is ARKitSessionSubsystem subsystem)
                return (MappingProgress)(int)subsystem.worldMappingStatus;
#endif
            return MappingProgress.NotAvailable;
        }
    }
}
