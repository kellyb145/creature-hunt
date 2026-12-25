using System.Collections.Generic;
using CreatureHunt.Core;
using CreatureHunt.Game;
using NUnit.Framework;

namespace CreatureHunt.Tests
{
    public class AppScreensTests
    {
        [TearDown]
        public void PutBack() => AppScreens.Load = AppScreens.LoadScene;

        [Test]
        public void The_test_screen_is_not_remembered()
        {
            // The app opens the first scene of the build, which is the game's, and nothing there may go on to another one.
            var loaded = new List<string>();
            AppScreens.Load = loaded.Add;
            AppScreens.OpenTest();
            AppScreens.OpenGame();
            CollectionAssert.AreEqual(new[] { "BareTest", "Hunt" }, loaded);

            loaded.Clear();
            AppScreens.OpenTest();
            loaded.Clear();
            using (var hunt = new DirectorInARoom())
                hunt.Frame();
            Assert.IsEmpty(loaded);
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
