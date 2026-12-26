using System;
using System.Collections.Generic;
using System.Linq;
using CreatureHunt.Core;
using CreatureHunt.Editor;
using CreatureHunt.Game;
using CreatureHunt.Pretend;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CreatureHunt.Tests
{
    public class HuntScreensTests
    {
        CreatureFactory factory;
        Icons icons;
        Material material;
        Func<int> fingersDown;

        [OneTimeSetUp]
        public void Draw()
        {
            material = new Material(Shader.Find("CreatureHunt/Soft"));
            factory = new CreatureFactory(CreatureImporter.LoadAll(), material);
            icons = new Icons(factory);
        }

        [OneTimeTearDown]
        public void Clean()
        {
            icons.Dispose();
            factory.Dispose();
            UnityEngine.Object.DestroyImmediate(material);
        }

        [SetUp]
        public void Begin()
        {
            fingersDown = HoldButton.FingersDown;
            HoldButton.FingersDown = () => 1;
        }

        [TearDown]
        public void End() => HoldButton.FingersDown = fingersDown;

        // A child with the screens in front of them. What is pressed goes to the game in the same way as in the app.
        sealed class Player : IDisposable
        {
            readonly GameObject canvas = new GameObject("Canvas", typeof(Canvas));
            public readonly HuntScreens Screens;
            public readonly List<Piece> Pressed = new List<Piece>();
            public readonly Child Child;
            public HuntGame Game => Child.Game;

            public Player(Icons icons, Child child = null)
            {
                Child = child ?? new Child();
                Screens = HuntScreens.Make(canvas.GetComponent<Canvas>(), icons, "abc1234");
                Screens.Pressed += Press;
                Screens.ApproveHeld += held => Game.HoldApprove(held);
                Wait(1);
            }

            void Press(Piece piece)
            {
                Pressed.Add(piece);
                if (piece == Piece.House)
                    Game.GoToStart();
                if (piece == Piece.ScanAgain)
                    Game.AskToScan();
                if (piece == Piece.BeginScan)
                    Game.StartScan();
                if (HuntLayout.DigitOf(piece) is int digit)
                    Game.TypeDigit(digit);
                if (piece == Piece.Delete)
                    Game.DeleteDigit();
                if (piece == Piece.Enter)
                    Game.EnterAnswer();
                if (piece == Piece.Gear)
                    Game.OpenSettings();
                if (piece == Piece.Back)
                    Game.CloseSettings();
            }

            public void Wait(double seconds)
            {
                for (int i = (int)Math.Round(seconds / Child.Frame); i > 0; i--)
                {
                    Child.Tick();
                    Screens.Tick(Game, (float)Child.Frame);
                    foreach (Piece piece in new[] { Piece.House, Piece.Gear, Piece.BeginScan, Piece.Approve })
                        if (Screens.IsShown(piece))
                            Screens.Hold(piece).Tick((float)Child.Frame);
                }
            }

            public Piece[] Shown() => Enum.GetValues(typeof(Piece)).Cast<Piece>().Where(Screens.IsShown).ToArray();

            public string Words() => string.Join("\n", Screens.GetComponentsInChildren<Text>().Select(text => text.text));

            public void To(HuntScreen screen)
            {
                switch (screen)
                {
                    case HuntScreen.CallGrownUp:
                        Game.AskToScan();
                        break;
                    case HuntScreen.Scan:
                        Game.ScanNow();
                        Child.Scan();
                        break;
                    case HuntScreen.Approve:
                        To(HuntScreen.Scan);
                        Game.FinishScan();
                        break;
                    case HuntScreen.ApproveTyping:
                        To(HuntScreen.Approve);
                        Game.TypeDigit(4);
                        break;
                    case HuntScreen.ApproveHold:
                        To(HuntScreen.Approve);
                        Game.Solve();
                        break;
                    case HuntScreen.Hunt:
                    case HuntScreen.Levels:
                        To(HuntScreen.Scan);
                        Child.Approve();
                        break;
                    case HuntScreen.Party:
                        To(HuntScreen.Hunt);
                        Child.FindAll();
                        Wait(2);
                        break;
                    case HuntScreen.GrownUps:
                        Finger down = Down(Piece.Gear);
                        Wait(3.1);
                        down.Up();
                        break;
                }
                Wait(1);
                if (screen == HuntScreen.Levels)
                    Screens.Press(Piece.Level);
                Wait(0.1);
                Assert.AreEqual(screen, Screens.Screen);
            }

            /// <summary>On the keys that are shown.</summary>
            public void TypeAnswer(int answer)
            {
                foreach (char digit in answer.ToString("00"))
                    Screens.Press(digit == '0' ? Piece.Key0 : Piece.Key1 + (digit - '1'));
                Screens.Press(Piece.Enter);
            }

            public Finger Down(Piece piece, int number = 0)
            {
                var finger = new Finger(Screens.Hold(piece), number);
                finger.Button.OnPointerDown(finger.Data);
                return finger;
            }

            public void Dispose() => UnityEngine.Object.DestroyImmediate(canvas);
        }

        sealed class Finger
        {
            public readonly HoldButton Button;
            public readonly PointerEventData Data;

            public Finger(HoldButton button, int number)
            {
                Button = button;
                Data = new PointerEventData(null) { pointerId = number };
            }

            public void Up() => Button.OnPointerUp(Data);
            public void SlideOff() => Button.OnPointerExit(Data);
        }

        [Test]
        public void Only_the_grown_ups_screens_have_words([Values] HuntScreen screen)
        {
            using var player = new Player(icons);
            player.To(screen);
            bool isForGrownUps = screen == HuntScreen.Approve || screen == HuntScreen.ApproveTyping || screen == HuntScreen.ApproveHold || screen == HuntScreen.GrownUps || screen == HuntScreen.CallGrownUp;
            Assert.AreEqual(isForGrownUps, player.Screens.GetComponentsInChildren<Text>().Length > 0);
        }

        [Test]
        public void Every_screen_has_its_own_buttons()
        {
            using var player = new Player(icons);
            CollectionAssert.AreEquivalent(new[] { Piece.Play, Piece.Easy, Piece.Medium, Piece.Hard, Piece.Short, Piece.Normal, Piece.Long, Piece.Gear }, player.Shown());
            player.Game.ScanNow();
            player.Wait(0.1);
            CollectionAssert.AreEquivalent(new[] { Piece.House, Piece.ScanPaw, Piece.Walker }, player.Shown(), "no check before the scan is enough");
            player.To(HuntScreen.Scan);
            CollectionAssert.Contains(player.Shown(), Piece.Check);
            player.To(HuntScreen.Hunt);
            CollectionAssert.AreEquivalent(new[] { Piece.House, Piece.Level, Piece.Slot1, Piece.Slot2, Piece.Slot3, Piece.Slot4 }, player.Shown());
            player.Child.FindAll();
            player.Wait(1);
            Assert.AreEqual(HuntScreen.Hunt, player.Screens.Screen, "the last find is seen first");
            player.Wait(1);
            CollectionAssert.AreEquivalent(new[] { Piece.House, Piece.Play }, player.Shown());
        }

        [Test]
        public void The_approve_screen_shows_the_area_and_all_four_things_to_block_off()
        {
            using var player = new Player(icons);
            player.To(HuntScreen.Approve);
            Assert.IsNotNull(player.Game.Proposed);
            StringAssert.Contains(ApprovalWords.Text, player.Words());
            StringAssert.Contains(player.Game.Sum.Question, player.Words());
            CollectionAssert.DoesNotContain(player.Shown(), Piece.Approve, "not before the sum is right");
            CollectionAssert.Contains(player.Shown(), Piece.House, "a way out for a child who got here alone");
        }

        const string KeepUp = "Keep the iPad up, facing the floor.";

        [Test]
        public void Who_types_the_answer_is_told_to_keep_the_iPad_up_and_sees_more_of_the_floor()
        {
            using var player = new Player(icons);
            player.To(HuntScreen.Approve);
            StringAssert.Contains(KeepUp, player.Words());
            Piece[] before = player.Shown();

            int answer = player.Game.Sum.Answer;
            player.Screens.Press(Piece.Key1 + (answer / 10 - 1));
            player.Wait(0.05);
            StringAssert.Contains(KeepUp, player.Words());
            CollectionAssert.AreEquivalent(before.Where(piece => piece != Piece.Words), player.Shown());
            player.Screens.Press(Piece.Delete);
            player.Wait(0.05);
            CollectionAssert.AreEquivalent(before, player.Shown(), "the words can be read again");

            // As fast as anybody types: no key is lost because the words went away.
            player.Screens.Press(Piece.Key1 + (answer / 10 - 1));
            player.Wait(0.05);
            player.Screens.Press(answer % 10 == 0 ? Piece.Key0 : Piece.Key1 + (answer % 10 - 1));
            player.Wait(0.05);
            player.Screens.Press(Piece.Enter);
            Assert.IsTrue(player.Game.IsSumRight);
        }

        [Test]
        public void After_a_wrong_answer_the_words_are_there_again()
        {
            using var player = new Player(icons);
            player.To(HuntScreen.Approve);
            player.TypeAnswer(11);
            player.Wait(0.1);
            Assert.IsTrue(player.Screens.IsShown(Piece.Words));
            StringAssert.Contains("Not right", player.Words());
        }

        [Test]
        public void Once_the_sum_is_right_only_one_line_is_left_and_scan_again_still_works()
        {
            using var player = new Player(icons);
            player.To(HuntScreen.ApproveHold);
            Piece[] left = { Piece.House, Piece.Panel, Piece.Question, Piece.ScanAgain, Piece.Approve };
            CollectionAssert.AreEquivalent(left, player.Shown());
            StringAssert.Contains("Look at all the green and yellow floor once more.", player.Words());
            StringAssert.DoesNotContain("GROWN-UP", player.Words());
            Finger finger = player.Down(Piece.Approve);
            player.Wait(1);
            CollectionAssert.AreEquivalent(left, player.Shown(), "while it is held");
            finger.Up();
            player.Wait(0.1);
            player.Screens.Press(Piece.ScanAgain);
            Assert.AreEqual(GamePhase.AskingGrownUp, player.Game.Phase);
        }

        [Test]
        public void The_grown_up_reads_why_the_room_has_to_be_scanned_again([Values] bool isAway)
        {
            using var player = new Player(icons);
            player.To(HuntScreen.CallGrownUp);
            Assert.IsFalse(player.Screens.IsShown(Piece.CallReason), "the first time");
            StringAssert.DoesNotContain("scanned again", player.Words());
            player.To(HuntScreen.Hunt);
            if (isAway)
                player.Game.WasAway(1);
            else
                player.Child.RoomNumber++;
            player.Wait(1);
            Assert.AreEqual(HuntScreen.CallGrownUp, player.Screens.Screen);
            Assert.IsTrue(player.Screens.IsShown(Piece.CallReason));
            StringAssert.Contains(isAway ? "The game was interrupted, so the room must be scanned again." : "The iPad lost its place, so the room must be scanned again.", player.Words());
            player.Game.Solve();
            player.Wait(0.1);
            Assert.IsTrue(player.Screens.IsShown(Piece.CallReason), "also beside the green button");
        }

        [Test]
        public void Approving_needs_two_seconds_and_scan_again_needs_one_tap()
        {
            using var player = new Player(icons);
            player.To(HuntScreen.Approve);
            player.Down(Piece.Approve);
            player.Wait(3);
            Assert.AreEqual(GamePhase.Approving, player.Game.Phase, "the sum comes first");
            player.Game.Solve();
            player.Wait(0.1);
            Assert.IsTrue(player.Screens.IsShown(Piece.Approve));
            Assert.IsFalse(player.Screens.IsShown(Piece.Key1));

            Finger finger = player.Down(Piece.Approve);
            player.Wait(1.9);
            Assert.AreEqual(GamePhase.Approving, player.Game.Phase);
            finger.Up();
            player.Wait(1);
            finger = player.Down(Piece.Approve);
            player.Wait(1);
            finger.SlideOff();
            player.Wait(1.5);
            Assert.AreEqual(GamePhase.Approving, player.Game.Phase);
            finger = player.Down(Piece.Approve);
            player.Wait(2.1);
            Assert.AreEqual(GamePhase.Hunting, player.Game.Phase);

            using var other = new Player(icons);
            other.To(HuntScreen.Approve);
            other.Screens.Press(Piece.ScanAgain);
            Assert.AreEqual(GamePhase.AskingGrownUp, other.Game.Phase);
        }

        [Test]
        public void The_button_says_that_the_area_is_safe_only_when_the_area_can_be_seen()
        {
            using var player = new Player(icons);
            player.To(HuntScreen.Scan);
            player.Game.FinishScan();
            player.Game.Solve();
            player.Wait(Child.Frame);
            Assert.IsFalse(player.Game.IsAreaReady);
            StringAssert.Contains("Please wait", player.Words());
            StringAssert.DoesNotContain("This area is safe", player.Words());
            player.Wait(5);
            Assert.IsTrue(player.Game.IsAreaReady);
            StringAssert.Contains("This area is safe", player.Words());

            player.Child.Tick(tracking: false);
            player.Screens.Tick(player.Game, 0.05f);
            StringAssert.Contains("Please wait", player.Words());
            StringAssert.Contains("lost its place", player.Words());
        }

        [Test]
        public void Approving_follows_the_finger_rules_of_the_house()
        {
            using var player = new Player(icons);
            player.To(HuntScreen.Approve);
            player.Game.Solve();
            player.Wait(1);
            List<Finger> hand = Enumerable.Range(0, 5).Select(number => player.Down(Piece.Approve, number)).ToList();
            player.Wait(5);
            Assert.AreEqual(0, player.Game.Approved, "five fingers on the button");
            hand.Skip(1).ToList().ForEach(finger => finger.Up());
            player.Wait(5);
            Assert.AreEqual(0, player.Game.Approved, "the one that is left over of a hand");
            hand[0].Up();

            HoldButton.FingersDown = () => 3;
            player.Down(Piece.Approve);
            player.Wait(5);
            Assert.AreEqual(0, player.Game.Approved, "one on the button and two beside it");
            HoldButton.FingersDown = () => 2;
            player.Wait(1);
            HoldButton.FingersDown = () => 3;
            player.Wait(0.1);
            HoldButton.FingersDown = () => 2;
            player.Wait(1.5);
            Assert.AreEqual(GamePhase.Approving, player.Game.Phase, "the two seconds began anew");
            player.Wait(0.6);
            Assert.AreEqual(GamePhase.Hunting, player.Game.Phase);
        }

        [Test]
        public void A_scan_begins_only_after_a_two_second_hold_on_a_still_screen()
        {
            using var player = new Player(icons);
            player.To(HuntScreen.CallGrownUp);
            Piece[] around = { Piece.Backdrop, Piece.House, Piece.Call, Piece.CallWords, Piece.Panel, Piece.Question };
            Piece[] keys = Enum.GetValues(typeof(Piece)).Cast<Piece>().Where(HuntLayout.IsKey).ToArray();
            CollectionAssert.AreEquivalent(around.Concat(keys), player.Shown(), "nothing to hold before the sum");
            StringAssert.Contains(player.Game.Sum.Question, player.Words());
            Quaternion before = player.Screens.Find(Piece.Call).rotation;
            player.Down(Piece.BeginScan).Up();
            player.TypeAnswer(11);
            player.Wait(5);
            StringAssert.Contains("Not right. Please wait 6 seconds", player.Words());
            Assert.IsFalse(player.Screens.CanPress(Piece.Key1));
            player.Wait(6);
            player.TypeAnswer(player.Game.Sum.Answer);
            player.Wait(0.1);
            CollectionAssert.AreEquivalent(around.Append(Piece.BeginScan), player.Shown());
            StringAssert.Contains("hold the green button", player.Words());
            Finger finger = player.Down(Piece.BeginScan);
            player.Wait(1.8);
            finger.Up();
            player.Wait(1);
            Assert.AreEqual(GamePhase.AskingGrownUp, player.Game.Phase);
            Assert.AreEqual(before, player.Screens.Find(Piece.Call).rotation);
            player.Down(Piece.BeginScan);
            player.Wait(2.1);
            Assert.AreEqual(GamePhase.Scanning, player.Game.Phase);
        }

        [Test]
        public void Off_the_approved_floor_only_the_picture_of_a_grown_up_and_the_way_out_are_left()
        {
            using var player = new Player(icons);
            player.To(HuntScreen.Hunt);
            for (int i = 0; i < 50; i++)
            {
                player.Child.At = new Vec3(player.Child.At.X, player.Child.At.Y + 0.05f, player.Child.At.Z);
                player.Wait(Child.Frame);
            }
            player.Wait(1);
            CollectionAssert.AreEquivalent(new[] { Piece.House, Piece.Notice, Piece.NoticeWords }, player.Shown());
        }

        [Test]
        public void Held_low_a_friendly_picture_shows_what_to_do_without_words()
        {
            using var player = new Player(icons);
            player.To(HuntScreen.Hunt);
            while (player.Child.At.Y > 0.2f)
            {
                player.Child.At = new Vec3(player.Child.At.X, player.Child.At.Y - 0.05f, player.Child.At.Z);
                player.Wait(Child.Frame);
            }
            player.Wait(1);
            Assert.AreEqual(Notice.HoldUp, player.Game.Notice);
            CollectionAssert.Contains(player.Shown(), Piece.Notice);
            Assert.IsEmpty(player.Words(), "a child cannot read");
            Image[] pictures = player.Screens.Find(Piece.Notice).GetComponentsInChildren<Image>();
            Assert.AreSame(icons[Icon.HoldUp], pictures.Last().sprite);
            // It goes up again and again, as the iPad should.
            var heights = new List<float>();
            for (int i = 0; i < 40; i++)
            {
                player.Wait(Child.Frame);
                heights.Add(pictures.Last().rectTransform.anchoredPosition.y);
            }
            Assert.Greater(heights.Max() - heights.Min(), 0.05f * player.Screens.Find(Piece.Notice).sizeDelta.y);
        }

        // As a part of the screen's height. With the words and the panel of before it was 0.0259 and 0.0268.
        const float ApprovalLetters = 0.035f;

        [Test]
        public void The_words_before_an_approval_are_large_and_all_fit([Values(1080, 1180)] int width)
        {
            float height = width == 1080 ? 810 : 820;
            using var player = new Player(icons);
            Text words = player.Screens.Find(Piece.Words).GetComponentInChildren<Text>(true);
            PixelRect place = HuntLayout.Compute(new PixelRect(0, 0, width, height), HuntScreen.Approve)[Piece.Words];
            HuntScreens.SetSize(words, Piece.Words, height);
            words.text = ApprovalWords.Text;
            const float inside = 0.96f;
            var maker = new TextGenerator();
            Assert.IsTrue(maker.Populate(words.text, words.GetGenerationSettings(new Vector2(place.Width, place.Height) * inside)));
            Assert.AreEqual(words.text.Length, maker.characterCountVisible);
            Debug.Log($"Letters of the approval: {maker.fontSizeUsedForBestFit / height:0.0000} of the height at {width}");
            Assert.GreaterOrEqual(maker.fontSizeUsedForBestFit, height * ApprovalLetters);
        }

        [Test]
        public void The_keys_type_the_answer_and_wait_after_a_wrong_one()
        {
            using var player = new Player(icons);
            player.To(HuntScreen.Approve);
            for (Piece key = Piece.Key1; key <= Piece.Enter; key++)
                Assert.IsTrue(player.Screens.CanPress(key), key.ToString());
            player.Game.TypeDigit(4);
            player.Wait(0.1);
            StringAssert.Contains(player.Game.Sum.Question + "?   4_", player.Words());
            player.Game.TypeDigit(4);
            player.Game.EnterAnswer();
            player.Wait(1.1);
            StringAssert.Contains("wait 9 seconds", player.Words());
            Assert.IsFalse(player.Screens.CanPress(Piece.Key1));
        }

        [Test]
        public void Leaving_a_hunt_needs_a_two_second_hold()
        {
            using var player = new Player(icons);
            player.To(HuntScreen.Hunt);
            Finger finger = player.Down(Piece.House);
            player.Wait(1.9);
            finger.Up();
            player.Wait(1);
            Assert.AreEqual(GamePhase.Hunting, player.Game.Phase, "1.9 seconds");

            finger = player.Down(Piece.House);
            player.Wait(1.5);
            finger.SlideOff();
            player.Wait(1);
            Assert.AreEqual(GamePhase.Hunting, player.Game.Phase, "a finger that slid off");

            player.Down(Piece.House);
            player.Wait(2);
            player.Wait(0.05);
            Assert.AreEqual(GamePhase.Start, player.Game.Phase);
        }

        [Test]
        public void Five_fingers_at_once_do_not_leave_the_hunt()
        {
            using var player = new Player(icons);
            player.To(HuntScreen.Hunt);
            List<Finger> hand = Enumerable.Range(0, 5).Select(number => player.Down(Piece.House, number)).ToList();
            player.Wait(5);
            Assert.AreEqual(GamePhase.Hunting, player.Game.Phase, "all on the house");

            hand.ForEach(finger => finger.Up());
            HoldButton.FingersDown = () => 5;
            player.Down(Piece.House);
            player.Wait(5);
            Assert.AreEqual(GamePhase.Hunting, player.Game.Phase, "one on the house and four beside it");

            HoldButton.FingersDown = () => 2;
            player.Wait(2.1);
            Assert.AreEqual(GamePhase.Start, player.Game.Phase, "one finger, and the thumb that holds the iPad");
        }

        [Test]
        public void A_press_just_after_the_screen_changed_was_meant_for_the_one_before()
        {
            using var player = new Player(icons);
            player.To(HuntScreen.Scan);
            player.Game.FinishScan();
            player.Wait(0.1);
            player.Screens.Press(Piece.ScanAgain);
            Assert.AreEqual(GamePhase.Approving, player.Game.Phase);
            Assert.IsEmpty(player.Pressed);
        }

        [Test]
        public void The_level_pictures_open_over_the_hunt_and_choosing_one_closes_them()
        {
            using var player = new Player(icons);
            player.To(HuntScreen.Levels);
            HuntRound round = player.Game.Round;
            player.Screens.Press(Piece.Hard);
            player.Wait(1);
            CollectionAssert.AreEqual(new[] { Piece.Level }, player.Pressed, "too soon after they opened");
            player.Screens.Press(Piece.Hard);
            player.Wait(0.1);
            CollectionAssert.AreEqual(new[] { Piece.Level, Piece.Hard }, player.Pressed);
            Assert.AreEqual(HuntScreen.Hunt, player.Screens.Screen);
            Assert.AreSame(round, player.Game.Round);

            player.Wait(1);
            player.Screens.Press(Piece.Level);
            player.Wait(3);
            Assert.AreEqual(HuntScreen.Levels, player.Screens.Screen);
            player.Wait(4);
            Assert.AreEqual(HuntScreen.Hunt, player.Screens.Screen, "they close by themselves");
        }

        [Test]
        public void A_paw_fills_with_the_face_of_each_one_found()
        {
            using var player = new Player(icons);
            player.To(HuntScreen.Hunt);
            Sprite Shown(Piece slot) => player.Screens.Find(slot).GetComponentsInChildren<Image>().Last().sprite;
            Assert.AreSame(icons[Icon.Paw], Shown(Piece.Slot1));
            HiddenCreature creature = player.Game.Round.Creatures[1];
            player.Child.Find(creature);
            player.Wait(0.1);
            Assert.AreSame(icons.Face(creature.Species), Shown(Piece.Slot1));
            Assert.AreSame(icons[Icon.Paw], Shown(Piece.Slot2));
        }

        [Test]
        public void With_the_camera_off_only_the_picture_the_words_and_the_way_out_are_left([Values(HuntScreen.Start, HuntScreen.Scan, HuntScreen.Hunt)] HuntScreen screen)
        {
            using var player = new Player(icons);
            player.To(screen);
            Piece[] before = player.Shown();
            player.Game.IsCameraBlocked = true;
            player.Wait(0.5);
            CollectionAssert.AreEquivalent(new[] { screen == HuntScreen.Start ? Piece.Gear : Piece.House, Piece.Notice, Piece.NoticeWords }, player.Shown());
            StringAssert.Contains("Settings", player.Words());
            player.Game.IsCameraBlocked = false;
            player.Wait(0.5);
            CollectionAssert.AreEquivalent(before, player.Shown());
        }

        [Test]
        public void The_gear_needs_three_seconds()
        {
            using var player = new Player(icons);
            Finger finger = player.Down(Piece.Gear);
            player.Wait(2.8);
            finger.Up();
            player.Wait(1);
            Assert.AreEqual(HuntScreen.Start, player.Screens.Screen);
            player.To(HuntScreen.GrownUps);
            Assert.IsFalse(player.Screens.IsShown(Piece.TestScreen), "the sum comes first");
            Assert.IsFalse(player.Screens.IsShown(Piece.NewRoom));
            Assert.IsTrue(player.Screens.IsShown(Piece.Key1));
            player.Game.Solve();
            player.Wait(0.1);
            player.Screens.Press(Piece.TestScreen);
            CollectionAssert.DoesNotContain(player.Pressed, Piece.TestScreen, "that was the last key hit twice");
            player.Wait(1);
            Assert.IsFalse(player.Screens.IsShown(Piece.Key1));
            StringAssert.Contains("abc1234", player.Words());
            StringAssert.Contains("Test screen", player.Words());
            StringAssert.Contains("Scan the room again", player.Words());
            player.Screens.Press(Piece.Back);
            player.Wait(0.1);
            Assert.AreEqual(HuntScreen.Start, player.Screens.Screen);
        }

        [Test]
        public void Behind_the_sum_the_grown_up_reads_how_smooth_the_last_hunt_was()
        {
            using var player = new Player(icons);
            Assert.AreEqual("The last hunt\nSpeed: not measured", player.Screens.LastSpeed, "before anybody hunted");
            player.Screens.LastSpeed = "12-25 10:44:05\nSpeed: 97% smooth, slowest 61 ms, passed";
            player.To(HuntScreen.GrownUps);
            Assert.IsFalse(player.Screens.IsShown(Piece.Speed), "the sum comes first");
            StringAssert.DoesNotContain("Speed", player.Words());
            player.Game.Solve();
            player.Wait(0.1);
            Assert.IsTrue(player.Screens.IsShown(Piece.Speed));
            StringAssert.Contains("Speed: 97% smooth, slowest 61 ms, passed", player.Words());
            player.Wait(1);
            player.Screens.Press(Piece.Back);
            player.Wait(1);
            Assert.IsFalse(player.Screens.IsShown(Piece.Speed));
        }

        [Test]
        public void The_last_level_and_size_are_remembered()
        {
            string[] keys = { "Hunt level", "Hunt size" };
            int[] before = keys.Select(key => PlayerPrefs.GetInt(key, -1)).ToArray();
            try
            {
                Choices.Forget();
                var game = new HuntGame(Species.InHunt, 1);
                Choices.ApplyTo(game);
                Assert.AreEqual((Level.Easy, RoundSize.Short), (game.Level, game.Size), "the first time");
                game.SetLevel(Level.Hard);
                game.SetSize(RoundSize.Normal);
                Choices.Save(game);
                game = new HuntGame(Species.InHunt, 2);
                Choices.ApplyTo(game);
                Assert.AreEqual((Level.Hard, RoundSize.Normal), (game.Level, game.Size));

                PlayerPrefs.SetInt(keys[0], 7);
                Choices.ApplyTo(game);
                Assert.AreEqual(Level.Easy, game.Level, "a level this version does not have");
            }
            finally
            {
                Choices.Forget();
                for (int i = 0; i < keys.Length; i++)
                    if (before[i] >= 0)
                        PlayerPrefs.SetInt(keys[i], before[i]);
            }
        }

        [Test]
        public void The_dancers_are_all_that_were_hidden_and_stand_on_the_stage()
        {
            var room = new GameObject("Room camera").AddComponent<Camera>();
            Stage stage = Stage.Make(room);
            var show = new StageShow(stage, factory, first: -5);
            try
            {
                using var player = new Player(icons);
                show.Tick(player.Game, 0.1f);
                Assert.IsTrue(show.IsShown);
                Assert.IsNotNull(show.Greeter);
                player.To(HuntScreen.Hunt);
                show.Prepare(player.Game.Round.Creatures.Select(creature => creature.Species).ToList());
                show.Tick(player.Game, 0.1f);
                Assert.IsFalse(show.IsShown);
                Assert.IsTrue(show.Greeter == null);
                Assert.IsTrue(show.Dancers.All(dancer => !dancer.gameObject.activeSelf));
                CreatureView[] made = show.Dancers.ToArray();

                player.Child.FindAll();
                player.Wait(2);
                show.Tick(player.Game, 0.1f);
                Assert.IsTrue(show.IsShown);
                CollectionAssert.AreEqual(made, show.Dancers, "nothing is made when the last one is found");
                foreach (CreatureView dancer in made)
                {
                    Assert.IsTrue(dancer.gameObject.activeSelf);
                    Assert.AreEqual(Move.Dance, dancer.Move);
                    Assert.IsTrue(dancer.GetComponentsInChildren<Renderer>(true).All(part => part.gameObject.layer == Stage.Layer));
                }
            }
            finally
            {
                show.Dispose();
                UnityEngine.Object.DestroyImmediate(stage.gameObject);
                UnityEngine.Object.DestroyImmediate(room.gameObject);
            }
        }
    }
}
