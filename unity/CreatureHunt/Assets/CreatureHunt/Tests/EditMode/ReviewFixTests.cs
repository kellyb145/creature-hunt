using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;
using CreatureHunt.Core;
using CreatureHunt.UI;
using NUnit.Framework;
using UnityEngine;

namespace CreatureHunt.Tests
{
    public class MainThreadQueueTests
    {
        [Test]
        public void Work_posted_from_another_thread_runs_only_when_the_main_thread_asks_and_only_once()
        {
            var queue = new MainThreadQueue();
            var ranOn = new List<int>();
            var worker = new Thread(() =>
            {
                queue.Post(() => ranOn.Add(Thread.CurrentThread.ManagedThreadId));
                queue.Post(() => ranOn.Add(Thread.CurrentThread.ManagedThreadId));
            });
            worker.Start();
            worker.Join();
            Assert.AreEqual(0, ranOn.Count, "nothing runs on the posting thread");

            Assert.AreEqual(2, queue.RunAll());
            Assert.AreEqual(0, queue.RunAll());

            CollectionAssert.AreEqual(new[] { Thread.CurrentThread.ManagedThreadId, Thread.CurrentThread.ManagedThreadId }, ranOn);
        }

        [Test]
        public void Work_runs_in_the_order_it_was_posted()
        {
            var queue = new MainThreadQueue();
            var order = new List<int>();
            for (int i = 0; i < 5; i++)
            {
                int n = i;
                queue.Post(() => order.Add(n));
            }

            queue.RunAll();

            CollectionAssert.AreEqual(new[] { 0, 1, 2, 3, 4 }, order);
        }
    }

    public class CameraCheckTests
    {
        [TestCase(false, 0.5, false, TestName = "Not yet answered is not blocked")]
        [TestCase(false, 3.0, true, TestName = "Refused is blocked after 3 seconds")]
        [TestCase(true, 60.0, false, TestName = "Allowed is never blocked")]
        public void The_camera_counts_as_blocked_only_once_the_question_has_had_time(bool granted, double seconds, bool blocked)
        {
            Assert.AreEqual(blocked, CameraCheck.IsBlocked(granted, seconds));
        }
    }

    public class ReopenButtonTests
    {
        static ScreenFacts Ready() => new ScreenFacts
        {
            Role = UiRole.None, State = SharedState.Idle, IsRecognized = true, IsTracking = true, CanSave = true,
            AimingAtSurface = true, SavedRoomExists = true,
        };

        [Test]
        public void Reopen_is_greyed_while_a_try_is_waiting()
        {
            ScreenFacts facts = Ready();
            facts.Reopen = ReopenState.Waiting;

            Assert.IsFalse(ButtonRules.For(ScreenButton.ReopenRoom, facts).Enabled);
            StringAssert.Contains("try", ButtonRules.For(ScreenButton.ReopenRoom, facts).Reason);
        }

        [Test]
        public void Reopen_waits_for_ARKit_to_start_tracking_after_launch()
        {
            ScreenFacts facts = Ready();
            facts.IsTracking = false;

            Assert.IsFalse(ButtonRules.For(ScreenButton.ReopenRoom, facts).Enabled);
        }

        [Test]
        public void Reopen_can_be_tried_again_after_a_try_ran_out_of_time()
        {
            ScreenFacts facts = Ready();
            facts.Reopen = ReopenState.TimedOut;
            facts.IsTracking = false;
            facts.IsRecognized = false;

            Assert.IsTrue(ButtonRules.For(ScreenButton.ReopenRoom, facts).Enabled);
        }
    }

    /// <summary>
    /// What only an iPad can show, pinned in the source so it cannot quietly go away. Each one was found in review.
    /// </summary>
    public class DeviceOnlyTests
    {
        static string Read(string path) => File.ReadAllText(Path.Combine(Application.dataPath, "CreatureHunt", path));

        static string Method(string source, string name)
        {
            int start = source.IndexOf(" " + name + "(", System.StringComparison.Ordinal);
            Assert.GreaterOrEqual(start, 0, name);
            int end = source.IndexOf("\n        }\n", start, System.StringComparison.Ordinal);
            return source.Substring(start, end - start);
        }

        [Test]
        public void The_iPad_never_locks_while_the_app_is_open()
        {
            // An iPad that locks resumes ARKit from where it was, with no relocalizing, so later positions are off.
            StringAssert.Contains("Screen.sleepTimeout = SleepTimeout.NeverSleep", Method(Read("UI/BareTestScreen.cs"), "Awake"));
        }

        [Test]
        public void Applying_a_map_also_resets_tracking_and_removes_old_surfaces()
        {
            string apply = Method(Read("Ar/ArRoomTracker.cs"), "TryApplyMap");
            StringAssert.IsMatch(@"ApplyWorldMap\(worldMap\);[\s\S]*session\.Reset\(\);", apply);
        }

        [Test]
        public void A_saved_map_is_handed_back_on_the_main_thread()
        {
            string tracker = Read("Ar/ArRoomTracker.cs");
            StringAssert.IsMatch(@"GetARWorldMapAsync\([\s\S]*mainThread\.Post\(", Method(tracker, "RequestMap"));
            StringAssert.Contains("mainThread.RunAll()", Method(tracker, "Update"));
        }

        [Test]
        public void The_camera_check_asks_ARKit_whether_permission_was_given()
        {
            string restart = Read("Ar/ArRestart.cs");
            StringAssert.Contains("CameraCheck.IsBlocked(IsCameraAllowed(camera)", Method(restart, "IsCameraBlocked"));
            StringAssert.Contains("camera.permissionGranted", Method(restart, "IsCameraAllowed"));
            StringAssert.Contains("ArRestart.IsCameraAllowed(cameraManager)", Read("Ar/ArRoomSource.cs"));
            StringAssert.Contains("ArRestart.IsCameraBlocked(cameraManager)", Read("Ar/ArRoomTracker.cs"));
            StringAssert.Contains("ArRestart.IsCameraBlocked(cameraManager)", Read("Ar/ArRoomSource.cs"));
        }

        [Test]
        public void The_hunt_hears_of_every_way_the_map_can_start_again()
        {
            string source = Read("Ar/ArRoomSource.cs");
            StringAssert.Contains("Screen.sleepTimeout = SleepTimeout.NeverSleep", Method(source, "Awake"));
            StringAssert.IsMatch(@"ArRestart\.NewMap\(session\);\s*watch\.StartedFresh\(\);", Method(source, "StartFreshScan"));
            StringAssert.Contains("subsystem.sessionDelegate = new TellingDelegate(watch)", Method(source, "Start"));
            StringAssert.IsMatch(@"OnSessionDidFailWithError\(subsystem, error\);\s*watch\.SessionStartedOver\(\);", source);
            StringAssert.Contains("watch.SessionStartedOver()", Method(source, "OnApplicationPause"));
        }

        [Test]
        public void The_ball_keeps_the_sphere_class_that_CreatePrimitive_needs()
        {
            // Unity strips engine classes nothing refers to, and CreatePrimitive(Sphere) needs SphereCollider.
            StringAssert.IsMatch(@"\bSphereCollider\b\s+\w+\s*;", Read("Ar/CreatureMarker.cs"));
        }
    }
}
