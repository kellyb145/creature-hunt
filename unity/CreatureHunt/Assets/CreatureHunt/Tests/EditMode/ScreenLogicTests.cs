using System;
using System.Collections.Generic;
using System.IO;
using CreatureHunt.Core;
using CreatureHunt.UI;
using NUnit.Framework;

namespace CreatureHunt.Tests
{
    public class ProblemWatcherTests
    {
        static ScreenFacts Facts(SharedState state, UiRole role = UiRole.Host) =>
            new ScreenFacts { State = state, Role = role, PeerOsVersion = "26.2" };

        [Test]
        public void Nothing_is_wrong_at_the_start()
        {
            var watcher = new ProblemWatcher();

            watcher.Update(0, new ScreenFacts { State = SharedState.Idle });

            Assert.IsNull(watcher.Current);
            Assert.AreEqual("", watcher.Text);
        }

        [Test]
        public void LocalNetworkSilent_appears_after_20_seconds_in_Connecting_and_not_before()
        {
            var watcher = new ProblemWatcher();

            watcher.Update(100, Facts(SharedState.Connecting));
            watcher.Update(119.9, Facts(SharedState.Connecting));
            Assert.IsNull(watcher.Current);
            watcher.Update(120, Facts(SharedState.Connecting));

            Assert.AreEqual(Problem.LocalNetworkSilent, watcher.Current);
        }

        [Test]
        public void The_20_seconds_start_again_each_time_Connecting_is_entered()
        {
            var watcher = new ProblemWatcher();
            watcher.Update(0, Facts(SharedState.Connecting));
            watcher.Update(15, Facts(SharedState.Connecting));
            watcher.Update(16, Facts(SharedState.PeerLost));

            watcher.Update(30, Facts(SharedState.Connecting));
            watcher.Update(49, Facts(SharedState.Connecting));

            Assert.IsNull(watcher.Current);
            watcher.Update(50, Facts(SharedState.Connecting));
            Assert.AreEqual(Problem.LocalNetworkSilent, watcher.Current);
        }

        [TestCase(SharedState.PeerLost)]
        [TestCase(SharedState.SameRole)]
        [TestCase(SharedState.WaitingForMap)]
        [TestCase(SharedState.Together)]
        [TestCase(SharedState.Idle)]
        public void LocalNetworkSilent_never_appears_outside_Connecting(SharedState state)
        {
            var watcher = new ProblemWatcher();

            watcher.Update(0, Facts(state));
            watcher.Update(500, Facts(state));

            Assert.AreNotEqual(Problem.LocalNetworkSilent, watcher.Current);
        }

        [Test]
        public void The_message_goes_away_when_the_other_iPad_is_found()
        {
            var watcher = new ProblemWatcher();
            watcher.Update(0, Facts(SharedState.Connecting));
            watcher.Update(25, Facts(SharedState.Connecting));
            Assert.AreEqual(Problem.LocalNetworkSilent, watcher.Current);

            watcher.Update(26, Facts(SharedState.SendingMap));

            Assert.IsNull(watcher.Current);
        }

        [Test]
        public void Same_role_names_the_role_to_change()
        {
            var watcher = new ProblemWatcher();

            watcher.Update(0, Facts(SharedState.SameRole, UiRole.Host));
            Assert.AreEqual(Problem.SameRoleHost, watcher.Current);
            watcher.Update(1, Facts(SharedState.SameRole, UiRole.Guest));
            Assert.AreEqual(Problem.SameRoleJoin, watcher.Current);
        }

        [Test]
        public void Version_mismatch_carries_the_other_iPads_version()
        {
            var watcher = new ProblemWatcher();

            watcher.Update(0, Facts(SharedState.VersionMismatch));

            Assert.AreEqual(Problem.VersionMismatch, watcher.Current);
            StringAssert.Contains("other iPad: 26.2", watcher.Text);
        }

        [Test]
        public void A_refused_map_is_reported()
        {
            var watcher = new ProblemWatcher();

            watcher.Update(0, Facts(SharedState.MapRefused));

            Assert.AreEqual(Problem.MapRefused, watcher.Current);
        }

        [Test]
        public void A_reopen_that_timed_out_says_the_room_is_not_recognized_until_it_is()
        {
            var watcher = new ProblemWatcher();
            ScreenFacts facts = Facts(SharedState.Idle, UiRole.None);
            facts.Reopen = ReopenState.TimedOut;

            watcher.Update(0, facts);
            Assert.AreEqual(Problem.RoomNotRecognized, watcher.Current);

            facts.IsRecognized = true;
            watcher.Update(1, facts);
            Assert.IsNull(watcher.Current);
        }

        [Test]
        public void The_camera_comes_first()
        {
            var watcher = new ProblemWatcher();
            ScreenFacts facts = Facts(SharedState.SameRole);
            facts.CameraUnavailable = true;

            watcher.Update(0, facts);

            Assert.AreEqual(Problem.CameraDenied, watcher.Current);
        }
    }

    public class ButtonRulesTests
    {
        static ScreenFacts Ready() => new ScreenFacts
        {
            Role = UiRole.None, State = SharedState.Idle, IsRecognized = true, IsTracking = true, CanSave = true,
            AimingAtSurface = true, SavedRoomExists = true,
        };

        static void AssertEnabled(ScreenButton button, ScreenFacts facts)
        {
            ButtonState state = ButtonRules.For(button, facts);
            Assert.IsTrue(state.Enabled, button + ": " + state.Reason);
        }

        static void AssertGreyed(ScreenButton button, ScreenFacts facts)
        {
            ButtonState state = ButtonRules.For(button, facts);
            Assert.IsFalse(state.Enabled, button.ToString());
            Assert.IsNotEmpty(state.Reason, button + " must say why");
        }

        [Test]
        public void Results_is_always_available()
        {
            AssertEnabled(ScreenButton.Results, new ScreenFacts { Busy = true, CameraUnavailable = true });
        }

        [Test]
        public void A_scanned_and_recognized_iPad_can_do_everything_alone_except_measure()
        {
            ScreenFacts facts = Ready();

            AssertEnabled(ScreenButton.Scan, facts);
            AssertEnabled(ScreenButton.SaveRoom, facts);
            AssertEnabled(ScreenButton.ReopenRoom, facts);
            AssertEnabled(ScreenButton.Host, facts);
            AssertEnabled(ScreenButton.Join, facts);
            AssertEnabled(ScreenButton.PlaceCreature, facts);
            AssertGreyed(ScreenButton.Measure, facts);
        }

        [Test]
        public void Save_is_greyed_before_the_room_can_be_saved_and_says_to_look_around()
        {
            ScreenFacts facts = Ready();
            facts.CanSave = false;

            AssertGreyed(ScreenButton.SaveRoom, facts);
            Assert.AreEqual(ScreenMessages.For(Problem.NotSeenEnough), ButtonRules.For(ScreenButton.SaveRoom, facts).Reason);
        }

        [Test]
        public void Host_needs_a_room_that_can_be_saved_and_is_recognized()
        {
            ScreenFacts facts = Ready();
            facts.CanSave = false;
            AssertGreyed(ScreenButton.Host, facts);
            facts = Ready();
            facts.IsRecognized = false;
            AssertGreyed(ScreenButton.Host, facts);
        }

        [Test]
        public void Measure_needs_the_first_Together_the_room_the_creature_and_a_surface_under_the_dot()
        {
            ScreenFacts facts = Ready();
            facts.Role = UiRole.Guest;
            facts.EverTogether = true;
            facts.HasCreature = true;
            AssertEnabled(ScreenButton.Measure, facts);

            ScreenFacts without = facts;
            without.EverTogether = false;
            AssertGreyed(ScreenButton.Measure, without);
            without = facts;
            without.IsRecognized = false;
            AssertGreyed(ScreenButton.Measure, without);
            without = facts;
            without.HasCreature = false;
            AssertGreyed(ScreenButton.Measure, without);
            without = facts;
            without.AimingAtSurface = false;
            AssertGreyed(ScreenButton.Measure, without);
        }

        [Test]
        public void Only_the_host_or_a_lone_iPad_places_the_creature_on_a_surface()
        {
            ScreenFacts facts = Ready();
            AssertEnabled(ScreenButton.PlaceCreature, facts);
            facts.Role = UiRole.Host;
            AssertEnabled(ScreenButton.PlaceCreature, facts);
            facts.Role = UiRole.Guest;
            AssertGreyed(ScreenButton.PlaceCreature, facts);

            facts = Ready();
            facts.AimingAtSurface = false;
            AssertGreyed(ScreenButton.PlaceCreature, facts);
            facts = Ready();
            facts.IsRecognized = false;
            AssertGreyed(ScreenButton.PlaceCreature, facts);
        }

        [Test]
        public void A_guest_cannot_save_a_room()
        {
            ScreenFacts facts = Ready();
            facts.Role = UiRole.Guest;

            AssertGreyed(ScreenButton.SaveRoom, facts);
        }

        [Test]
        public void Reopen_needs_a_saved_room()
        {
            ScreenFacts facts = Ready();
            facts.SavedRoomExists = false;

            AssertGreyed(ScreenButton.ReopenRoom, facts);
        }

        [Test]
        public void While_busy_everything_but_Results_is_greyed()
        {
            ScreenFacts facts = Ready();
            facts.Busy = true;
            facts.EverTogether = true;
            facts.HasCreature = true;

            foreach (ScreenButton button in Enum.GetValues(typeof(ScreenButton)))
            {
                if (button == ScreenButton.Results) continue;
                AssertGreyed(button, facts);
            }
        }

        [Test]
        public void Without_a_camera_scan_host_and_join_are_greyed()
        {
            ScreenFacts facts = Ready();
            facts.CameraUnavailable = true;

            AssertGreyed(ScreenButton.Scan, facts);
            AssertGreyed(ScreenButton.Host, facts);
            AssertGreyed(ScreenButton.Join, facts);
        }

        [Test]
        public void WhyGreyed_names_each_greyed_button_and_is_empty_when_all_work()
        {
            ScreenFacts facts = Ready();

            string text = ButtonRules.WhyGreyed(facts);
            StringAssert.Contains("Measure", text);
            StringAssert.DoesNotContain("Scan", text);

            facts.EverTogether = true;
            facts.HasCreature = true;
            Assert.AreEqual("", ButtonRules.WhyGreyed(facts));
        }
    }

    public class StatusLineTests
    {
        [Test]
        public void The_line_shows_tracking_shared_state_room_and_peers()
        {
            string line = StatusLine.Format(true, "None", SharedState.Together, 3, 1);

            Assert.AreEqual("ARKit: tracking | Shared: Together | Room 3 | Peers 1", line);
        }

        [Test]
        public void Not_tracking_shows_the_reason_ARKit_gave()
        {
            string line = StatusLine.Format(false, "Relocalizing", SharedState.LiningUp, 4, 1);

            Assert.AreEqual("ARKit: not tracking (Relocalizing) | Shared: LiningUp | Room 4 | Peers 1", line);
        }

        [Test]
        public void With_no_session_it_says_so()
        {
            string line = StatusLine.Format(true, "None", null, 1, 0);

            Assert.AreEqual("ARKit: tracking | Shared: none | Room 1 | Peers 0", line);
        }
    }

    public class ReopenAttemptTests
    {
        [Test]
        public void A_recognized_room_is_logged_once_with_its_age_and_seconds()
        {
            var log = new TestLog();
            var attempt = new ReopenAttempt(log, "first", 9.5);
            attempt.Begin(100);

            attempt.Tick(104, false);
            Assert.AreEqual(ReopenState.Recognized, attempt.Tick(112, true));
            attempt.Tick(120, true);
            attempt.Tick(130, false);

            Assert.AreEqual(1, Occurrences(log.ToText(), "Reopen first: room 9.5 h old, 12 s, recognized"), log.ToText());
        }

        [Test]
        public void A_room_that_is_not_recognized_in_time_is_logged_once_as_not_recognized()
        {
            var log = new TestLog();
            var attempt = new ReopenAttempt(log, "first", 20);
            attempt.Begin(0);

            Assert.AreEqual(ReopenState.Waiting, attempt.Tick(29, false));
            Assert.AreEqual(ReopenState.TimedOut, attempt.Tick(31, false));
            attempt.Tick(40, true);

            Assert.AreEqual(1, Occurrences(log.ToText(), "not recognized"), log.ToText());
        }

        [Test]
        public void Nothing_is_logged_while_waiting_or_before_the_start()
        {
            var log = new TestLog();
            var attempt = new ReopenAttempt(log, "first", 20);

            attempt.Tick(5, true);
            attempt.Begin(0);
            attempt.Tick(5, false);

            Assert.IsFalse(log.ToText().Contains("Reopen first: room"));
        }

        [Test]
        public void Five_good_tries_on_an_old_room_pass()
        {
            var log = new TestLog();
            for (int i = 0; i < 5; i++)
            {
                var attempt = new ReopenAttempt(log, "first", 20);
                attempt.Begin(0);
                attempt.Tick(10, true);
            }

            Assert.AreEqual(Verdict.Pass, log.Reopen("first"));
        }

        static int Occurrences(string text, string part)
        {
            int count = 0;
            for (int at = text.IndexOf(part, StringComparison.Ordinal); at >= 0; at = text.IndexOf(part, at + 1, StringComparison.Ordinal))
                count++;
            return count;
        }
    }

    public class RoomBookTests
    {
        static readonly DateTimeOffset Noon = new DateTimeOffset(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);

        [Test]
        public void The_first_save_makes_a_new_id_and_count_1()
        {
            var book = new RoomBook();

            RoomInfo info = book.Next("26.1", Noon, 5, null);

            Assert.IsTrue(Guid.TryParseExact(info.Id, "D", out _));
            Assert.AreEqual(1, info.SaveCount);
            Assert.AreEqual("26.1", info.OsVersion);
            Assert.AreEqual(Noon, info.SavedUtc);
            Assert.AreEqual(5, info.PlaneCount);
            Assert.IsFalse(info.Creature.HasValue);
        }

        [Test]
        public void Saving_again_keeps_the_id_and_counts_up_once_committed()
        {
            var book = new RoomBook();
            RoomInfo first = book.Next("26.1", Noon, 5, null);
            book.Commit(first);

            RoomInfo second = book.Next("26.1", Noon.AddMinutes(10), 8, new PoseData(new Vec3(1, 2, 3), 0, 0, 0, 1));

            Assert.AreEqual(first.Id, second.Id);
            Assert.AreEqual(2, second.SaveCount);
            Assert.AreEqual(3f, second.Creature.Value.Position.Z);
        }

        [Test]
        public void A_save_that_failed_does_not_use_up_a_count()
        {
            var book = new RoomBook();
            book.Next("26.1", Noon, 5, null);

            RoomInfo again = book.Next("26.1", Noon, 5, null);

            Assert.AreEqual(1, again.SaveCount);
        }

        [Test]
        public void A_fresh_scan_starts_a_new_room()
        {
            var book = new RoomBook();
            RoomInfo first = book.Next("26.1", Noon, 5, null);
            book.Commit(first);

            book.StartedFresh();
            RoomInfo next = book.Next("26.1", Noon, 5, null);

            Assert.AreNotEqual(first.Id, next.Id);
            Assert.AreEqual(1, next.SaveCount);
        }

        [Test]
        public void A_reopened_room_goes_on_counting_from_where_it_was()
        {
            var book = new RoomBook();
            var saved = new RoomInfo { Id = Guid.NewGuid().ToString(), SaveCount = 2, SavedUtc = Noon, OsVersion = "26.1" };

            book.Reopened(saved);
            RoomInfo next = book.Next("26.1", Noon.AddDays(1), 9, null);

            Assert.AreEqual(saved.Id, next.Id);
            Assert.AreEqual(3, next.SaveCount);
        }
    }

    public class ScreenLayoutTests
    {
        static readonly (int w, int h)[] Sizes =
        {
            (2160, 1620), (1620, 2160), (2388, 1668), (1668, 2388), (1180, 820), (820, 1180),
        };

        static IEnumerable<PixelRect> AllRects(ScreenLayoutResult layout)
        {
            foreach (PixelRect rect in layout.Buttons) yield return rect;
            yield return layout.Message;
            yield return layout.Status;
            yield return layout.Why;
            yield return layout.Back;
        }

        [Test]
        public void Everything_fits_inside_the_safe_area_in_every_size_and_orientation()
        {
            foreach ((int w, int h) in Sizes)
            {
                var area = new PixelRect(20, 40, w - 60, h - 100);
                ScreenLayoutResult layout = ScreenLayout.Compute(area);

                foreach (PixelRect rect in AllRects(layout))
                    Assert.IsTrue(rect.IsInside(area), $"{w}x{h}: {rect} not inside {area}");
            }
        }

        [Test]
        public void Nothing_overlaps_and_the_aiming_dot_stays_clear()
        {
            foreach ((int w, int h) in Sizes)
            {
                var area = new PixelRect(0, 0, w, h);
                ScreenLayoutResult layout = ScreenLayout.Compute(area);
                var all = new List<PixelRect>(AllRects(layout));

                for (int i = 0; i < all.Count; i++)
                {
                    for (int j = i + 1; j < all.Count; j++)
                        Assert.IsFalse(all[i].Overlaps(all[j]), $"{w}x{h}: {all[i]} overlaps {all[j]}");
                    Assert.IsFalse(all[i].Contains(w / 2f, h / 2f), $"{w}x{h}: {all[i]} covers the dot");
                }
            }
        }

        [Test]
        public void Buttons_are_big_enough_to_tap_and_have_room_for_their_words()
        {
            foreach ((int w, int h) in Sizes)
            {
                ScreenLayoutResult layout = ScreenLayout.Compute(new PixelRect(0, 0, w, h));

                Assert.AreEqual(8, layout.Buttons.Length);
                foreach (PixelRect button in layout.Buttons)
                {
                    Assert.GreaterOrEqual(button.Height, 88f, $"{w}x{h} button height");
                    Assert.GreaterOrEqual(button.Width, 7 * layout.ButtonFontSize, $"{w}x{h} button width for 'Place creature'");
                }
            }
        }

        [Test]
        public void Each_button_has_its_own_place()
        {
            ScreenLayoutResult layout = ScreenLayout.Compute(new PixelRect(0, 0, 2160, 1620));

            Assert.AreEqual(8, layout.Buttons.Length);
            Assert.AreEqual(Enum.GetValues(typeof(ScreenButton)).Length, layout.Buttons.Length);
        }
    }

    public class TestLogFileTests
    {
        string folder;

        [SetUp]
        public void CreateFolder() => folder = Path.Combine(Path.GetTempPath(), "creature-hunt-log-" + Guid.NewGuid().ToString("N"));

        [TearDown]
        public void DeleteFolder()
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }

        static TestLog Sample()
        {
            var log = new TestLog();
            log.AddOffset("first", 310, 0.12f);
            log.AddSave("first", 1, 4, 1000);
            return log;
        }

        [Test]
        public void A_missing_file_gives_an_empty_log()
        {
            var file = new TestLogFile(Path.Combine(folder, "log.bin"));

            Assert.AreEqual(new TestLog().ToText(), file.Load().ToText());
        }

        [Test]
        public void A_saved_log_comes_back_after_a_new_start()
        {
            var path = Path.Combine(folder, "log.bin");
            new TestLogFile(path).Save(Sample());

            Assert.AreEqual(Sample().ToText(), new TestLogFile(path).Load().ToText());
        }

        [Test]
        public void Saving_twice_keeps_the_newest_and_the_one_before()
        {
            var path = Path.Combine(folder, "log.bin");
            var file = new TestLogFile(path);
            file.Save(new TestLog());
            file.Save(Sample());

            Assert.AreEqual(Sample().ToText(), file.Load().ToText());
            Assert.IsTrue(File.Exists(path + ".bak"));
            Assert.IsFalse(File.Exists(path + ".tmp"));
        }

        [Test]
        public void A_damaged_file_falls_back_to_the_copy_before_it()
        {
            var path = Path.Combine(folder, "log.bin");
            var file = new TestLogFile(path);
            file.Save(Sample());
            file.Save(Sample());
            File.WriteAllBytes(path, new byte[] { 1, 2, 3 });

            Assert.AreEqual(Sample().ToText(), file.Load().ToText());
        }

        [Test]
        public void A_damaged_file_and_no_copy_gives_an_empty_log_and_a_leftover_temporary_file_is_ignored()
        {
            var path = Path.Combine(folder, "log.bin");
            Directory.CreateDirectory(folder);
            File.WriteAllBytes(path, new byte[] { 9, 9, 9 });
            File.WriteAllBytes(path + ".tmp", new byte[] { 1 });

            Assert.AreEqual(new TestLog().ToText(), new TestLogFile(path).Load().ToText());
        }

        [Test]
        public void Saving_over_a_damaged_file_does_not_replace_a_good_copy()
        {
            var path = Path.Combine(folder, "log.bin");
            var file = new TestLogFile(path);
            file.Save(Sample());
            file.Save(Sample());
            File.WriteAllBytes(path, new byte[] { 1, 2, 3 });
            var other = new TestLog();
            other.AddOffset("second", 5, 0.5f);

            file.Save(other);
            File.Delete(path);

            Assert.AreEqual(Sample().ToText(), file.Load().ToText());
        }
    }

    public class ResultsPageTests
    {
        [Test]
        public void It_shows_the_log_then_how_smooth_the_hunts_were_and_then_the_guards()
        {
            string page = ResultsPage.For("the log", "01-02 03:04:05 Paused: height", "01-02 03:04:05 Speed: 97% smooth, slowest 61 ms, passed");
            int log = page.IndexOf("the log"), speed = page.IndexOf("Speed: 97%"), guards = page.IndexOf("Paused: height");
            Assert.IsTrue(log == 0 && speed > log && guards > speed, page);
        }

        [Test]
        public void What_is_not_there_is_said_and_does_not_look_like_a_pass()
        {
            string page = ResultsPage.For("the log", "", "");
            StringAssert.Contains("Speed: not measured", page);
            StringAssert.Contains("Nothing yet", page);
            StringAssert.DoesNotContain("passed", page);
        }
    }

    public class TestLogChangeTests
    {
        [Test]
        public void Changes_counts_every_change()
        {
            var log = new TestLog();
            Assert.AreEqual(0, log.Changes);

            log.AddOffset("first", 1, 0.1f);
            log.AddReopen("first", 9, 5, true);
            log.AddSave("first", 1, 2, 3);
            log.SetFurniture("floor", 1);

            Assert.AreEqual(4, log.Changes);
        }

        [Test]
        public void TryFromBytes_says_whether_the_bytes_were_a_log()
        {
            var log = new TestLog();
            log.AddOffset("first", 1, 0.1f);

            Assert.IsTrue(TestLog.TryFromBytes(log.ToBytes(), out TestLog loaded));
            Assert.AreEqual(log.ToText(), loaded.ToText());
            Assert.IsFalse(TestLog.TryFromBytes(new byte[] { 1, 2 }, out _));
            Assert.IsFalse(TestLog.TryFromBytes(null, out _));
        }
    }
}
