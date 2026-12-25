using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using CreatureHunt.Ar;
using CreatureHunt.Core;
using CreatureHunt.Game;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace CreatureHunt.UI
{
    /// <summary>
    /// The bare test: scan, save, host, join, place the creature, measure. It only wires the decisions made in the plain
    /// classes (ButtonRules, ProblemWatcher, RoomBook, ReopenAttempt, SharedSession) to Unity, ARKit and the buttons.
    /// All positions are in AR session space, which is the XR Origin's trackables parent: the creature, Place and Measure
    /// use that space and nothing else, because the other iPad's world space is different.
    /// </summary>
    public sealed class BareTestScreen : MonoBehaviour
    {
        const double NoticeSeconds = 6;
        const double SaveRetrySeconds = 2;

        [SerializeField] Canvas canvas;
        [SerializeField] ArRoomTracker tracker;
        [SerializeField] PlaneLabels planeLabels;
        [SerializeField] CreatureMarker marker;
        [SerializeField] ARRaycastManager raycasts;
        [SerializeField] XROrigin origin;
        [SerializeField] string buildSha = "";

        // One link for the whole app. A new SharedSession is built on it whenever the role changes.
        readonly MultipeerLink link = new MultipeerLink();
        readonly ProblemWatcher problems = new ProblemWatcher();
        readonly RoomBook book = new RoomBook();
        readonly List<ARRaycastHit> hits = new List<ARRaycastHit>();

        TestLog log;
        TestLogFile logFile;
        string guards = "";
        RoomStore rooms;
        ScreenUi ui;
        SharedSession session;
        UiRole role = UiRole.None;
        bool everTogether;
        bool busy;
        bool savedRoomExists;
        bool spaceSet;
        PoseData? placed;
        PoseData? aim;
        ReopenAttempt reopen;
        string notice = "";
        double noticeUntil;
        int savedChanges;
        double nextSaveTry;
        Rect lastSafeArea;
        Vector2Int lastSize;

        void Awake()
        {
            // A locked iPad resumes ARKit from where it was, without relocalizing, so every position after that is off.
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            logFile = new TestLogFile(Path.Combine(Application.persistentDataPath, "test-log.bin"));
            log = logFile.Load();
            savedChanges = log.Changes;
            guards = HuntDirector.OpenLog().Read();
            rooms = new RoomStore(Path.Combine(Application.persistentDataPath, "rooms"));
            savedRoomExists = rooms.List().Count > 0;
            ui = ScreenUi.Build(canvas.transform, OnPressed, () => ui.HideResults(), BackToGame);
        }

        void Update()
        {
            double now = Time.realtimeSinceStartupAsDouble;
            if (!spaceSet && origin.TrackablesParent != null)
            {
                marker.SetSpace(origin.TrackablesParent);
                spaceSet = true;
            }

            TickLink(now);
            aim = FindAim();
            if (session != null && session.State == SharedState.Together)
                everTogether = true;
            if (reopen != null)
                reopen.Tick(now, tracker.IsRecognized);

            PoseData? creature = SharedCreature();
            if (creature.HasValue && tracker.IsRecognized && spaceSet)
                marker.Show(creature.Value);
            else
                marker.Hide();

            ScreenFacts facts = Facts();
            problems.Update(now, facts);
            RefreshLayout();
            ShowState(now, facts);
            SaveLogIfChanged(now);
        }

        void OnApplicationPause(bool paused)
        {
            if (paused)
                SaveLogIfChanged(double.MaxValue);
        }

        void OnApplicationQuit() => SaveLogIfChanged(double.MaxValue);

        void BackToGame()
        {
            SaveLogIfChanged(double.MaxValue);
            // The game itself never talks to another iPad.
            link.Stop();
            AppScreens.OpenGame();
        }

        // Runs every frame on every screen, including Results, so the pairing never stalls behind the log.
        void TickLink(double now)
        {
            if (session != null)
            {
                session.Tick(now);
                return;
            }
            // Nothing is listening, so whatever the other iPad says is thrown away instead of piling up.
            while (link.TryReceive(out _)) { }
        }

        PoseData? SharedCreature() => role == UiRole.Guest ? session?.Creature : placed;

        PoseData? FindAim()
        {
            if (raycasts == null)
                return null;
            var center = new Vector2(Screen.width / 2f, Screen.height / 2f);
            if (!raycasts.Raycast(center, hits, TrackableType.PlaneWithinPolygon) || hits.Count == 0)
                return null;
            Pose pose = hits[0].sessionRelativePose;
            return new PoseData(new Vec3(pose.position.x, pose.position.y, pose.position.z),
                pose.rotation.x, pose.rotation.y, pose.rotation.z, pose.rotation.w);
        }

        ScreenFacts Facts()
        {
            return new ScreenFacts
            {
                CameraUnavailable = tracker.CameraUnavailable,
                Role = role,
                State = session != null ? session.State : SharedState.Idle,
                PeerOsVersion = session?.PeerOsVersion,
                Reopen = reopen != null ? reopen.State : ReopenState.Idle,
                IsRecognized = tracker.IsRecognized,
                IsTracking = tracker.IsTracking,
                CanSave = tracker.CanSave,
                EverTogether = everTogether,
                AimingAtSurface = aim.HasValue,
                HasCreature = SharedCreature().HasValue,
                SavedRoomExists = savedRoomExists,
                Busy = busy,
            };
        }

        void RefreshLayout()
        {
            Rect safe = Screen.safeArea;
            var size = new Vector2Int(Screen.width, Screen.height);
            if (safe == lastSafeArea && size == lastSize)
                return;
            lastSafeArea = safe;
            lastSize = size;
            var area = new PixelRect(safe.x, safe.y, safe.width, safe.height);
            ui.Apply(ScreenLayout.Compute(area), Mathf.Min(safe.width, safe.height));
        }

        void ShowState(double now, ScreenFacts facts)
        {
            foreach (ScreenButton button in Enum.GetValues(typeof(ScreenButton)))
                ui.SetButton(button, ButtonRules.For(button, facts).Enabled);

            string message = problems.Text;
            if (message.Length == 0 && now < noticeUntil)
                message = notice;
            string status = StatusLine.Format(tracker.IsTracking, tracker.NotTrackingReason.ToString(),
                session != null ? session.State : (SharedState?)null, tracker.RoomNumber, link.PeerCount);
            if (link.MoreThanTwoNearby)
                message = "More than two iPads nearby. " + message;
            if (buildSha.Length > 0)
                status += " | Build " + buildSha;

            ui.SetTexts(message, ButtonRules.WhyGreyed(facts), status);
            ui.SetAiming(aim.HasValue);
            if (ui.ResultsOpen)
                ui.UpdateResults(ResultsText());
        }

        void SaveLogIfChanged(double now)
        {
            if (log.Changes == savedChanges || now < nextSaveTry)
                return;
            try
            {
                logFile.Save(log);
                savedChanges = log.Changes;
            }
            catch (Exception failure) when (failure is IOException || failure is UnauthorizedAccessException)
            {
                // Try again shortly rather than every frame; the log in memory is still right.
                nextSaveTry = now + SaveRetrySeconds;
                Say("The test log could not be saved: " + failure.Message);
            }
        }

        void Say(string text)
        {
            notice = text;
            noticeUntil = Time.realtimeSinceStartupAsDouble + NoticeSeconds;
        }

        void OnPressed(ScreenButton button)
        {
            // The same rules that grey a button also stop its action, so a tap can never get past them.
            ScreenFacts facts = Facts();
            if (!ButtonRules.For(button, facts).Enabled)
                return;

            switch (button)
            {
                case ScreenButton.Scan: Scan(); break;
                case ScreenButton.SaveRoom: SaveRoom(); break;
                case ScreenButton.ReopenRoom: ReopenRoom(); break;
                case ScreenButton.Host: HostRoom(); break;
                case ScreenButton.Join: JoinRoom(); break;
                case ScreenButton.PlaceCreature: Place(); break;
                case ScreenButton.Measure: Measure(); break;
                case ScreenButton.Results: ui.ShowResults(ResultsText()); break;
            }
        }

        // Below it what the guards of the hunt did, as no computer is there to read the app's own log.
        string ResultsText() => log.ToText() + "\n\nWhat paused or ended a hunt, the newest first:\n" + guards;

        void EndSession()
        {
            session = null;
            role = UiRole.None;
            everTogether = false;
        }

        string Device => role == UiRole.Guest ? "second" : "first";

        void Scan()
        {
            EndSession();
            tracker.StartFreshScan();
            book.StartedFresh();
            placed = null;
            reopen = null;
            Say("Scanning a new room. Walk around and look at the floor, the furniture and the walls.");
        }

        void SaveRoom()
        {
            busy = true;
            tracker.RequestMap(map =>
            {
                busy = false;
                RoomInfo info = book.Next(tracker.OsVersion, DateTimeOffset.UtcNow, tracker.PlaneCount, placed);
                try
                {
                    rooms.Save(info, map);
                }
                catch (Exception failure) when (failure is IOException || failure is UnauthorizedAccessException)
                {
                    Say("The room could not be saved: " + failure.Message);
                    return;
                }
                book.Commit(info);
                savedRoomExists = true;
                log.AddSave(Device, info.SaveCount, info.PlaneCount, map.Length);
                foreach (KeyValuePair<string, int> count in planeLabels.Counts)
                    log.SetFurniture(count.Key, count.Value);
                Say($"Saved room (save {info.SaveCount}, {info.PlaneCount} surfaces, {map.Length / 1024} KB).");
            }, error =>
            {
                busy = false;
                Say(error);
            });
        }

        void ReopenRoom()
        {
            IReadOnlyList<RoomInfo> saved = rooms.List();
            if (saved.Count == 0)
            {
                savedRoomExists = false;
                Say("No saved room found.");
                return;
            }

            RoomLoadError error = rooms.Load(saved[0].Id, out RoomInfo info, out byte[] map, out _);
            if (error != RoomLoadError.None)
            {
                Say("The saved room could not be read: " + error);
                return;
            }

            EndSession();
            if (!tracker.TryApplyMap(map))
            {
                Say("iPadOS could not use the saved room. Scan it again and save it.");
                return;
            }
            book.Reopened(info);
            placed = info.Creature;
            double ageHours = Math.Max(0, (DateTimeOffset.UtcNow - info.SavedUtc).TotalHours);
            reopen = new ReopenAttempt(log, Device, ageHours);
            reopen.Begin(Time.realtimeSinceStartupAsDouble);
            Say("Reopening the room. Look around where you scanned it.");
        }

        void HostRoom()
        {
            busy = true;
            tracker.RequestMap(map =>
            {
                busy = false;
                try
                {
                    var next = new SharedSession(link, tracker, log);
                    next.Host(map);
                    if (placed.HasValue)
                        next.PlaceCreature(placed.Value);
                    EndSession();
                    session = next;
                    role = UiRole.Host;
                    reopen = null;
                }
                catch (ArgumentException failure)
                {
                    Say("This room can't be shared: " + failure.Message);
                }
            }, error =>
            {
                busy = false;
                Say(error);
            });
        }

        void JoinRoom()
        {
            EndSession();
            placed = null;
            reopen = null;
            session = new SharedSession(link, tracker, log);
            session.Join();
            role = UiRole.Guest;
        }

        void Place()
        {
            if (!aim.HasValue)
                return;
            placed = aim;
            if (role == UiRole.Host)
                session.PlaceCreature(aim.Value);
            Say("Creature placed.");
        }

        void Measure()
        {
            PoseData? creature = SharedCreature();
            if (!aim.HasValue || !creature.HasValue || session == null)
                return;
            float meters = Vec3.Distance(aim.Value.Position, creature.Value.Position);
            try
            {
                session.ReportOffset(meters);
            }
            catch (InvalidOperationException)
            {
                Say("Measure works once both iPads have been Together.");
                return;
            }
            Say(string.Format(CultureInfo.InvariantCulture, "Measured {0:0.0} cm from the creature.", meters * 100f));
        }
    }
}
