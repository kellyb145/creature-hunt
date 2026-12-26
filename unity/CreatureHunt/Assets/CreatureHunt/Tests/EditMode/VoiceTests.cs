using System;
using System.Collections.Generic;
using System.Linq;
using CreatureHunt.Core;
using CreatureHunt.Game;
using NUnit.Framework;

namespace CreatureHunt.Tests
{
    public class VoiceTests
    {
        /// <summary>Each line takes 3 s to say.</summary>
        sealed class FakeVoice : IVoice
        {
            public readonly List<string> Said = new List<string>();
            public double Now;
            double endsAt;

            public bool IsSpeaking => Now < endsAt;

            public void Say(string text)
            {
                Said.Add(text);
                endsAt = Now + 3;
            }

            public void Stop() => endsAt = Now;
        }

        FakeVoice voice;
        VoiceQueue queue;

        [SetUp]
        public void Begin()
        {
            voice = new FakeVoice();
            queue = new VoiceQueue(voice);
        }

        void Add(double now, VoiceLine line, string species = "")
        {
            Run(now);
            queue.Add(line, species, now);
            queue.Tick(now);
        }

        void Run(double until)
        {
            for (; voice.Now < until - 0.001; voice.Now = Math.Min(until, voice.Now + 0.1))
                queue.Tick(voice.Now);
            queue.Tick(until);
        }

        static string[] Words(params VoiceLine[] lines) => lines.Select(line => VoiceLines.Text(line, "cow")).ToArray();

        [Test]
        public void Every_line_has_words()
        {
            foreach (VoiceLine line in Enum.GetValues(typeof(VoiceLine)))
                foreach (string species in Species.All)
                {
                    string text = VoiceLines.Text(line, species);
                    StringAssert.IsMatch(@"^[A-Z][A-Za-z ,.!'-]+[.!]$", text, line.ToString());
                }
            string[] all = Enum.GetValues(typeof(VoiceLine)).Cast<VoiceLine>().Select(line => VoiceLines.Text(line, "cow")).ToArray();
            CollectionAssert.AllItemsAreUnique(all);
        }

        [Test]
        public void The_approval_step_calls_a_grown_up_and_tells_what_to_do()
        {
            string text = VoiceLines.Text(VoiceLine.CheckArea);
            foreach (string word in new[] { "Grown-up", "keep me up, facing the floor", "green", "yellow", "Block off", "safe", "sum" })
                StringAssert.Contains(word, text);
        }

        [Test]
        public void What_is_said_before_an_approval_speaks_to_the_grown_up_and_sends_no_child_walking()
        {
            foreach (VoiceLine line in new[] { VoiceLine.ScanFloor, VoiceLine.ScanSafe, VoiceLine.ScanMore, VoiceLine.ScanDone, VoiceLine.ScanLost, VoiceLine.FloorInDoubt, VoiceLine.CheckArea, VoiceLine.HoldArea })
                StringAssert.StartsWith("Grown-up, ", VoiceLines.Text(line), line.ToString());
            foreach (VoiceLine line in new[] { VoiceLine.CallGrownUp, VoiceLine.CallAfterLoss, VoiceLine.CallAfterBreak, VoiceLine.GetGrownUp, VoiceLine.CameraOff })
                StringAssert.Contains("stand still and call a grown-up", VoiceLines.Text(line), line.ToString());
            foreach (VoiceLine line in new[] { VoiceLine.Welcome, VoiceLine.LostLook })
                foreach (string word in new[] { "go", "walk", "find", "come" })
                    CollectionAssert.DoesNotContain(VoiceLines.Text(line).ToLowerInvariant().Split(' ', '.', '!', ','), word, line.ToString());
        }

        [Test]
        public void After_a_loss_the_same_call_also_says_why()
        {
            foreach ((VoiceLine line, string why) in new[] { (VoiceLine.CallAfterLoss, "I lost my place"), (VoiceLine.CallAfterBreak, "the game was interrupted") })
            {
                string text = VoiceLines.Text(line);
                StringAssert.StartsWith("Please stand still and call a grown-up! Grown-up, " + why + ", so the room must be scanned again.", text);
                StringAssert.EndsWith("Please solve the sum on the screen.", text);
                Assert.IsTrue(VoiceLines.IsWarning(line) && VoiceLines.IsSafety(line), "it is a call like the other one");
                // Whoever holds the iPad may be a child.
                StringAssert.DoesNotContain("button", text);
            }
        }

        // The queue gives a line 12 seconds. The slowest voice needs about 0.07 s for a letter.
        [Test]
        public void Every_line_is_over_before_the_queue_gives_it_up()
        {
            foreach (VoiceLine line in Enum.GetValues(typeof(VoiceLine)))
                Assert.LessOrEqual(VoiceLines.Text(line, "cow").Length * 0.07, 12, line.ToString());
        }

        // A new creature needs a line in Species.cs, and nothing else.
        [Test]
        public void Every_species_has_a_name_that_can_be_said()
        {
            foreach (string species in Species.All)
            {
                StringAssert.IsMatch("^[a-z]+( [a-z]+)*$", Species.SpokenName(species), species);
                Assert.AreEqual($"You found the {Species.SpokenName(species)}!", VoiceLines.Text(VoiceLine.Found, species));
            }
            CollectionAssert.AllItemsAreUnique(Species.All);
            Assert.AreEqual("white horse", Species.SpokenName("whitehorse"));
            Assert.AreEqual("dog", Species.SpokenName("shiba"));
        }

        [Test]
        public void A_species_without_a_name_is_an_error_and_not_silence()
        {
            Assert.Throws<ArgumentException>(() => Species.SpokenName("nobody"));
            Assert.Throws<ArgumentException>(() => VoiceLines.Text(VoiceLine.Found));
        }

        [Test]
        public void Lines_wait_for_each_other()
        {
            Add(0, VoiceLine.Welcome);
            Add(0, VoiceLine.Easy);
            CollectionAssert.AreEqual(Words(VoiceLine.Welcome), voice.Said);
            Run(3.5);
            CollectionAssert.AreEqual(Words(VoiceLine.Welcome, VoiceLine.Easy), voice.Said);
        }

        [Test]
        public void A_find_interrupts_other_lines()
        {
            Add(0, VoiceLine.HuntStart);
            Add(0.5, VoiceLine.ComeCloser);
            Add(1, VoiceLine.Found, "cow");
            CollectionAssert.AreEqual(Words(VoiceLine.HuntStart, VoiceLine.Found), voice.Said);
            Run(9);
            Assert.AreEqual(2, voice.Said.Count, "coming closer means nothing any more");
        }

        [Test]
        public void A_find_does_not_interrupt_a_safety_line([Values(VoiceLine.LookUp, VoiceLine.LostLook, VoiceLine.CallGrownUp, VoiceLine.GetGrownUp)] VoiceLine safety)
        {
            Add(0, safety);
            Add(1, VoiceLine.Found, "cow");
            CollectionAssert.AreEqual(Words(safety), voice.Said);
            Run(3.5);
            CollectionAssert.AreEqual(Words(safety, VoiceLine.Found), voice.Said);
        }

        [Test]
        public void A_warning_comes_at_once_in_place_of_anything_else(
            [Values(VoiceLine.GetGrownUp, VoiceLine.CallGrownUp, VoiceLine.CameraOff)] VoiceLine warning,
            [Values(VoiceLine.HoldUp, VoiceLine.Found, VoiceLine.LookUp, VoiceLine.FollowArrow)] VoiceLine before)
        {
            Add(0, before, "cow");
            queue.Add(VoiceLine.ComeCloser, "", 0.5);
            Add(1, warning);
            CollectionAssert.AreEqual(Words(before, warning), voice.Said);
            Run(20);
            Assert.AreEqual(2, voice.Said.Count, "what waited is about something that is over");
        }

        [Test]
        public void A_warning_is_said_again_however_soon_it_is_needed_again()
        {
            // Down the first steps, back up, and down again.
            Add(0, VoiceLine.GetGrownUp);
            queue.EndTalk(3.2);
            Add(3.5, VoiceLine.GetGrownUp);
            CollectionAssert.AreEqual(Words(VoiceLine.GetGrownUp, VoiceLine.GetGrownUp), voice.Said);
        }

        [Test]
        public void A_warning_is_heard_to_the_end_whatever_happens_meanwhile()
        {
            Add(0, VoiceLine.GetGrownUp);
            Run(1);
            queue.EndTalk(1);
            queue.Add(VoiceLine.GetGrownUp, "", 1);
            queue.Add(VoiceLine.Found, "cow", 1);
            queue.EndTalk(1.1);
            queue.Answer(VoiceLine.Hard, 1.2);
            queue.EndInvitations(1.2);
            Run(2.9);
            Assert.IsTrue(voice.IsSpeaking);
            CollectionAssert.AreEqual(Words(VoiceLine.GetGrownUp), voice.Said);
            Run(3.5);
            CollectionAssert.AreEqual(Words(VoiceLine.GetGrownUp, VoiceLine.Hard), voice.Said);
        }

        [Test]
        public void Of_more_warnings_each_is_heard_however_long_it_waits()
        {
            Add(0, VoiceLine.CameraOff);
            Add(0.1, VoiceLine.GetGrownUp);
            Add(0.2, VoiceLine.CallGrownUp);
            queue.Add(VoiceLine.Welcome, "", 0.2);
            queue.EndTalk(0.3);
            Run(12);
            CollectionAssert.AreEqual(Words(VoiceLine.CameraOff, VoiceLine.GetGrownUp, VoiceLine.CallGrownUp), voice.Said);
        }

        [Test]
        public void The_end_of_a_hunt_ends_all_other_talk()
        {
            Add(0, VoiceLine.Found, "cow");
            queue.Add(VoiceLine.FollowArrow, "", 0.5);
            queue.EndTalk(1);
            Assert.IsFalse(voice.IsSpeaking);
            Run(10);
            Assert.AreEqual(1, voice.Said.Count);
        }

        [Test]
        public void An_invitation_ends_as_soon_as_there_is_nothing_to_go_to([Values(VoiceLine.HuntStart, VoiceLine.FollowArrow, VoiceLine.ComeCloser, VoiceLine.TouchIt)] VoiceLine invitation)
        {
            Add(0, invitation);
            queue.EndInvitations(1);
            Assert.IsFalse(voice.IsSpeaking);
            Add(2, VoiceLine.Found, "cow");
            queue.Add(invitation, "", 9);
            queue.EndInvitations(2.5);
            Assert.IsTrue(voice.IsSpeaking);
            Run(20);
            CollectionAssert.AreEqual(Words(invitation, VoiceLine.Found), voice.Said);
        }

        [Test]
        public void A_child_hears_only_how_to_hold_the_iPad_and_never_what_to_press()
        {
            string call = VoiceLines.Text(VoiceLine.CallGrownUp).ToLowerInvariant();
            foreach (string word in new[] { "button", "hold", "press", "green" })
                StringAssert.DoesNotContain(word, call);
            StringAssert.Contains("grown-up, please solve the sum", call);
            StringAssert.Contains("Hold me up a little!", VoiceLines.Text(VoiceLine.HoldUp));
            StringAssert.StartsWith("Stand still", VoiceLines.Text(VoiceLine.HoldUp));
        }

        [Test]
        public void A_safety_line_goes_before_all_that_wait()
        {
            Add(0, VoiceLine.Found, "cow");
            Add(0.1, VoiceLine.Party);
            Add(0.2, VoiceLine.LookUp);
            Run(3.5);
            CollectionAssert.AreEqual(Words(VoiceLine.Found, VoiceLine.LookUp), voice.Said);
        }

        [Test]
        public void The_last_find_is_heard_before_the_party()
        {
            Add(0, VoiceLine.HuntStart);
            queue.Add(VoiceLine.Found, "cow", 0);
            queue.Add(VoiceLine.Party, "", 0);
            Run(4);
            CollectionAssert.AreEqual(Words(VoiceLine.HuntStart, VoiceLine.Found, VoiceLine.Party), voice.Said);
        }

        [Test]
        public void A_line_that_waited_over_4_seconds_is_dropped()
        {
            Add(0, VoiceLine.Welcome);
            Add(0, VoiceLine.Easy);
            Add(0.1, VoiceLine.Short);
            Add(2.5, VoiceLine.Medium);
            Run(20);
            CollectionAssert.AreEqual(Words(VoiceLine.Welcome, VoiceLine.Easy, VoiceLine.Medium), voice.Said);
        }

        [Test]
        public void The_same_line_is_not_repeated_within_8_seconds()
        {
            Add(0, VoiceLine.ComeCloser);
            Add(4, VoiceLine.ComeCloser);
            Add(7.9, VoiceLine.ComeCloser);
            Run(8);
            Assert.AreEqual(1, voice.Said.Count);
            Add(8.1, VoiceLine.ComeCloser);
            Assert.AreEqual(2, voice.Said.Count);

            Add(20, VoiceLine.Welcome);
            Add(20.1, VoiceLine.Easy);
            Add(20.2, VoiceLine.Easy);
            Run(40);
            Assert.AreEqual(4, voice.Said.Count, "not twice in the queue either");
        }

        [Test]
        public void Every_find_is_said_however_fast_they_come()
        {
            Add(0, VoiceLine.Found, "cow");
            Add(1, VoiceLine.Found, "cow");
            Assert.AreEqual(2, voice.Said.Count);
        }

        [Test]
        public void Silence_ends_the_line_and_forgets_those_that_wait()
        {
            Add(0, VoiceLine.Welcome);
            Add(0, VoiceLine.Easy);
            queue.Silence();
            Assert.IsFalse(voice.IsSpeaking);
            Run(10);
            Assert.AreEqual(1, voice.Said.Count);
        }

        [Test]
        public void A_voice_that_never_says_it_is_done_does_not_silence_the_game()
        {
            var stuck = new StuckVoice();
            queue = new VoiceQueue(stuck);
            queue.Add(VoiceLine.Welcome, "", 0);
            queue.Tick(0);
            queue.Add(VoiceLine.Party, "", 13);
            queue.Tick(13);
            Assert.AreEqual(2, stuck.Said);
        }

        [Test]
        public void Each_level_and_size_button_says_its_name_when_tapped()
        {
            // At once and each time, also when tapped quickly one after the other.
            VoiceLine[] names = { VoiceLine.Easy, VoiceLine.Medium, VoiceLine.Hard, VoiceLine.Medium, VoiceLine.Short, VoiceLine.Normal, VoiceLine.Long, VoiceLine.Long };
            Add(0, VoiceLine.Welcome);
            double now = 1;
            foreach (VoiceLine name in names)
            {
                Run(now += 0.3);
                queue.Answer(name, now);
            }
            CollectionAssert.AreEqual(Words(VoiceLine.Welcome).Concat(Words(names)), voice.Said);
        }

        [Test]
        public void A_button_does_not_cut_a_line_about_safety_short()
        {
            Add(0, VoiceLine.LookUp);
            Run(1);
            queue.Answer(VoiceLine.Hard, 1);
            Assert.AreEqual(1, voice.Said.Count);
            Run(3.5);
            CollectionAssert.AreEqual(Words(VoiceLine.LookUp, VoiceLine.Hard), voice.Said);
        }

        sealed class StuckVoice : IVoice
        {
            public int Said;
            public bool IsSpeaking => true;
            public void Say(string text) => Said++;
            public void Stop() { }
        }
    }
}
