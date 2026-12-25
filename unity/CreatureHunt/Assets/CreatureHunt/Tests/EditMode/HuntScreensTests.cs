using System;
using System.Collections.Generic;
using System.Linq;
using CreatureHunt.Core;
using CreatureHunt.Editor;
using CreatureHunt.Game;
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
                    Game.StartScan();
            }

            public void Wait(double seconds)
            {
                for (int i = (int)Math.Round(seconds / Child.Frame); i > 0; i--)
                {
                    Child.Tick();
                    Screens.Tick(Game, (float)Child.Frame);
                    foreach (Piece piece in new[] { Piece.House, Piece.Gear })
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
                    case HuntScreen.Scan:
                        Game.StartScan();
                        Child.Scan();
                        break;
                    case HuntScreen.Approve:
                        To(HuntScreen.Scan);
                        Game.FinishScan();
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
            bool isForGrownUps = screen == HuntScreen.Approve || screen == HuntScreen.GrownUps;
            Assert.AreEqual(isForGrownUps, player.Screens.GetComponentsInChildren<Text>().Length > 0);
        }

        [Test]
        public void Every_screen_has_its_own_buttons()
        {
            using var player = new Player(icons);
            CollectionAssert.AreEquivalent(new[] { Piece.Play, Piece.Easy, Piece.Medium, Piece.Hard, Piece.Short, Piece.Normal, Piece.Long, Piece.Gear }, player.Shown());
            player.Game.StartScan();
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
            player.Screens.ApprovalWords = ApprovalWords.For(player.Game.Proposed, player.Game.Look.Position);
            player.Wait(0.1);
            foreach (string danger in new[] { "stairs", "stoves", "fireplaces", "gates", "green squares", "blue line" })
                StringAssert.Contains(danger, player.Words());
            StringAssert.Contains(player.Game.Sum.Question, player.Words());
            CollectionAssert.DoesNotContain(player.Shown(), Piece.Approve, "not before the sum is right");
            CollectionAssert.DoesNotContain(player.Shown(), Piece.House, "nothing for a child to press");
        }

        [Test]
        public void Approving_needs_two_seconds_and_scan_again_needs_one_tap()
        {
            using var player = new Player(icons);
            player.To(HuntScreen.Approve);
            player.Down(Piece.Approve);
            player.Wait(3);
            Assert.AreEqual(GamePhase.Approving, player.Game.Phase, "the sum comes first");
            player.Game.AnswerSum(player.Game.Sum.Product);
            player.Wait(0.1);
            Assert.IsTrue(player.Screens.IsShown(Piece.Approve));
            Assert.IsFalse(player.Screens.IsShown(Piece.Answer1));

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
            Assert.AreEqual(GamePhase.Scanning, other.Game.Phase);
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
            StringAssert.Contains("abc1234", player.Words());
            StringAssert.Contains("Test screen", player.Words());
            StringAssert.Contains("Scan the room again", player.Words());
            player.Screens.Press(Piece.Back);
            player.Wait(0.1);
            Assert.AreEqual(HuntScreen.Start, player.Screens.Screen);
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
