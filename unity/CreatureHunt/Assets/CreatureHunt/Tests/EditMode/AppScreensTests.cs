using System.Collections.Generic;
using CreatureHunt.Core;
using CreatureHunt.Game;
using NUnit.Framework;

namespace CreatureHunt.Tests
{
    public class AppScreensTests
    {
        bool before;

        [SetUp]
        public void Remember() => before = AppScreens.TestScreenWasLast;

        [TearDown]
        public void PutBack()
        {
            AppScreens.TestScreenWasLast = before;
            AppScreens.Load = AppScreens.LoadScene;
        }

        [Test]
        public void The_app_opens_the_game_unless_the_test_screen_was_used_last()
        {
            Assert.AreEqual("Hunt", AppScreens.Next(testScreenWasLast: false));
            Assert.AreEqual("BareTest", AppScreens.Next(testScreenWasLast: true));
        }

        [Test]
        public void The_test_screen_is_remembered_until_someone_goes_back_to_the_game()
        {
            var loaded = new List<string>();
            AppScreens.Load = loaded.Add;

            AppScreens.OpenTest();
            Assert.IsTrue(AppScreens.TestScreenWasLast);
            AppScreens.OpenLast();
            AppScreens.OpenGame();
            Assert.IsFalse(AppScreens.TestScreenWasLast);
            AppScreens.OpenLast();

            CollectionAssert.AreEqual(new[] { "BareTest", "BareTest", "Hunt" }, loaded, "the game's scene is open already when the app starts");
        }

        [Test]
        public void A_hold_counts_only_once_it_was_long_enough_without_a_break()
        {
            var hold = new HoldTimer(3);
            Assert.IsFalse(hold.Tick(true, 2.9f));
            Assert.IsFalse(hold.Tick(false, 0.1f));
            Assert.IsFalse(hold.Tick(true, 2.9f));
            Assert.IsTrue(hold.Tick(true, 0.2f));
            Assert.IsFalse(hold.Tick(true, 5f), "once for each time it is held");
            Assert.IsFalse(hold.Tick(false, 0.1f));
            Assert.IsTrue(hold.Tick(true, 3f));
        }
    }
}
