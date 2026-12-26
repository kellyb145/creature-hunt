using System.Collections.Generic;
using System.Linq;
using CreatureHunt.Core;
using CreatureHunt.Game;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
#if UNITY_IOS && !UNITY_EDITOR
using UnityEngine.XR.ARKit;
#endif

namespace CreatureHunt.Ar
{
    /// <summary>
    /// The real room, from ARKit. It hands over every surface, also those without a label or an outline: what a surface means
    /// for hiding creatures is for RoomModel to say. When old places are worth nothing is decided by RoomWatch.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public sealed class ArRoomSource : MonoBehaviour, IRoomSource
    {
        const int FramesPerSecond = 30;
        const PlaneDetectionMode LevelAndUpright = PlaneDetectionMode.Horizontal | PlaneDetectionMode.Vertical;

        [SerializeField] ARSession session;
        [SerializeField] XROrigin origin;
        [SerializeField] ARPlaneManager planes;
        [SerializeField] ARCameraManager cameraManager;
        [SerializeField] ARAnchorManager anchors;

        readonly RoomWatch watch = new RoomWatch();
        IReadOnlyList<RoomSurface> surfaces = new List<RoomSurface>();
        ARAnchor[] watched = new ARAnchor[0];
        Vec3[] watchedPlaces = new Vec3[0];
        IEnumerable<(ulong, ulong)> planeIds;
        bool surfacesChanged;
        long picture;

        public bool IsTracking => watch.IsTracking;
        public int RoomNumber => watch.RoomNumber;
        public Camera Camera => origin.Camera;
        public Transform Space => origin.TrackablesParent;
        public IReadOnlyList<RoomSurface> Surfaces => surfaces;
        public bool IsCameraBlocked => ArRestart.IsCameraBlocked(cameraManager);
        public bool IsCameraAllowed => ArRestart.IsCameraAllowed(cameraManager);

        /// <summary>True once the iPad has named at least one surface.</summary>
        public bool HasLabels => surfaces.Any(surface => surface.Kind != SurfaceKind.Other);

        /// <summary>The same list each time, with new places in it: this is asked in every frame.</summary>
        public IReadOnlyList<Vec3> WatchedPlaces
        {
            get
            {
                for (int i = 0; i < watched.Length; i++)
                    watchedPlaces[i] = watched[i] == null ? new Vec3(float.NaN, float.NaN, float.NaN)
                        : RoomSpace.ToCore(Space.InverseTransformPoint(watched[i].transform.position));
                return watchedPlaces;
            }
        }

        /// <summary>ARKit holds each anchor to its spot of the real room, also when it corrects its map.</summary>
        public void Watch(IReadOnlyList<Vec3> places)
        {
            foreach (ARAnchor anchor in watched)
                if (anchor != null)
                    anchors.TryRemoveAnchor(anchor);
            var next = new ARAnchor[places?.Count ?? 0];
            watched = next;
            watchedPlaces = new Vec3[next.Length];
            for (int i = 0; i < next.Length; i++)
                AddAnchor(next, i, Space.TransformPoint(RoomSpace.ToUnity(places[i])));
        }

        // An anchor that ARKit does not give is a place that is not known. The game then goes by the others.
        async void AddAnchor(ARAnchor[] into, int index, Vector3 place)
        {
            try
            {
                if (anchors.subsystem == null || !anchors.subsystem.running)
                {
                    Debug.LogWarning("The approved area is not watched: there are no anchors.");
                    return;
                }
                Result<ARAnchor> result = await anchors.TryAddAnchorAsync(new Pose(place, Quaternion.identity));
                if (!result.status.IsSuccess())
                    Debug.LogWarning("One place of the approved area is not watched: ARKit gave no anchor.");
                else if (watched == into)
                    into[index] = result.value;
                else
                    anchors.TryRemoveAnchor(result.value);
            }
            catch (System.Exception problem)
            {
                // Nobody waits for this, so it would be lost.
                Debug.LogException(problem);
            }
        }

        public void StartFreshScan()
        {
            ArRestart.NewMap(session);
            watch.StartedFresh();
            surfaces = new List<RoomSurface>();
            surfacesChanged = true;
        }

        public void SetScanning(bool on) => planes.requestedDetectionMode = on ? LevelAndUpright : PlaneDetectionMode.None;

        public static SurfaceKind KindOf(PlaneClassifications kind)
        {
            switch (PlaneLabels.Classify(kind))
            {
                case PlaneLabels.Floor: return SurfaceKind.Floor;
                case PlaneLabels.Table: return SurfaceKind.Table;
                case PlaneLabels.Seat: return SurfaceKind.Seat;
                case PlaneLabels.Wall: return SurfaceKind.Wall;
                default: return SurfaceKind.Other;
            }
        }

        /// <summary>
        /// Everything is measured in the room's space. A level surface higher than the iPad was seen from below, so it faces
        /// down, whatever direction it came with. RoomModel then ignores it if it is out of reach, as a ceiling is.
        /// </summary>
        public static RoomSurface ToSurface(string id, SurfaceKind kind, Vector3 center, Vector3 normal, IReadOnlyList<Vector3> outline, float ipadY)
        {
            if (normal.y > 0.5f && center.y > ipadY)
                normal = -normal;
            return new RoomSurface(id, kind, RoomSpace.ToCore(center), RoomSpace.ToCore(normal), outline.Select(RoomSpace.ToCore).ToList());
        }

        void Awake()
        {
            // A locked iPad comes back with every place shifted and does not say so.
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            // Half of the camera's 60, for the older iPad. The scene tells the AR session not to set a speed of its own.
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = FramesPerSecond;
        }

        void OnEnable()
        {
            cameraManager.frameReceived += OnPicture;
            planes.trackablesChanged.AddListener(OnSurfaces);
        }

        void OnDisable()
        {
            cameraManager.frameReceived -= OnPicture;
            planes.trackablesChanged.RemoveListener(OnSurfaces);
        }

        void Start()
        {
            SetScanning(false);
#if UNITY_IOS && !UNITY_EDITOR
            if (session.subsystem is ARKitSessionSubsystem subsystem)
                subsystem.sessionDelegate = new TellingDelegate(watch);
#endif
        }

        void OnApplicationPause(bool paused)
        {
            if (!paused)
                watch.SessionStartedOver();
        }

        void Update()
        {
            XRSessionSubsystem subsystem = session.subsystem;
            bool running = subsystem != null && subsystem.running;
            bool tracking = running && subsystem.trackingState == TrackingState.Tracking;
            bool startingOver = running && !tracking && TrackingReport.IsStartingOver(subsystem.notTrackingReason);
            int room = watch.RoomNumber;
            bool wasTracking = watch.IsTracking;
            watch.Tick(Time.realtimeSinceStartupAsDouble, new MapReport(running, tracking, startingOver, picture), planeIds ??= PlaneIds());
            if (surfacesChanged || room != watch.RoomNumber || wasTracking != watch.IsTracking)
                ReadSurfaces();
        }

        void OnPicture(ARCameraFrameEventArgs frame) => picture = frame.timestampNs ?? picture + 1;

        void OnSurfaces(ARTrackablesChangedEventArgs<ARPlane> changes)
        {
            foreach (ARPlane plane in changes.added)
                watch.SurfaceChanged(IdOf(plane));
            foreach (ARPlane plane in changes.updated)
                watch.SurfaceChanged(IdOf(plane));
            surfacesChanged = true;
        }

        // Goes through them only when it is asked to, so one is enough for all frames.
        IEnumerable<(ulong, ulong)> PlaneIds()
        {
            foreach (ARPlane plane in planes.trackables)
                yield return IdOf(plane);
        }

        static (ulong, ulong) IdOf(ARPlane plane) => (plane.trackableId.subId1, plane.trackableId.subId2);

        // Always a new list, as the game may still be working with the last one.
        void ReadSurfaces()
        {
            surfacesChanged = false;
            var read = new List<RoomSurface>();
            float ipadY = Space.InverseTransformPoint(Camera.transform.position).y;
            foreach (ARPlane plane in planes.trackables)
            {
                if (watch.IsOld(IdOf(plane)))
                    continue;
                var outline = new List<Vector3>();
                if (plane.boundary.IsCreated)
                    foreach (Vector2 corner in plane.boundary)
                        outline.Add(Space.InverseTransformPoint(plane.transform.TransformPoint(new Vector3(corner.x, 0, corner.y))));
                read.Add(ToSurface(plane.trackableId.ToString(), KindOf(plane.classifications), Space.InverseTransformPoint(plane.center),
                    Space.InverseTransformDirection(plane.normal), outline, ipadY));
            }
            surfaces = read;
        }

#if UNITY_IOS && !UNITY_EDITOR
        // The package starts a failed session again by itself, with a new map, and tells nobody else.
        sealed class TellingDelegate : DefaultARKitSessionDelegate
        {
            readonly RoomWatch watch;

            public TellingDelegate(RoomWatch watch) => this.watch = watch;

            protected override void OnSessionDidFailWithError(ARKitSessionSubsystem subsystem, NSError error)
            {
                base.OnSessionDidFailWithError(subsystem, error);
                watch.SessionStartedOver();
            }
        }
#endif
    }
}
