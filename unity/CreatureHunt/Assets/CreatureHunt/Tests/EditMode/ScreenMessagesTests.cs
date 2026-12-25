using CreatureHunt.Core;
using NUnit.Framework;

namespace CreatureHunt.Tests
{
    public class ScreenMessagesTests
    {
        [Test]
        public void CameraDenied_text()
        {
            Assert.AreEqual("Creature Hunt can't see. Open Settings, Apps, Creature Hunt, and turn on Camera.",
                ScreenMessages.For(Problem.CameraDenied));
        }

        [Test]
        public void LocalNetworkSilent_text()
        {
            Assert.AreEqual("Can't find the other iPad. On both, open Settings, Apps, Creature Hunt, and check that Local Network is on.",
                ScreenMessages.For(Problem.LocalNetworkSilent));
        }

        [Test]
        public void VersionMismatch_text_names_the_other_iPads_version()
        {
            Assert.AreEqual("These iPads have different iPadOS versions (other iPad: 26.2). Update both, then try again.",
                ScreenMessages.For(Problem.VersionMismatch, "26.2"));
        }

        [Test]
        public void RoomNotRecognized_text()
        {
            Assert.AreEqual("This room doesn't look familiar. Try again where you started, or scan it fresh.",
                ScreenMessages.For(Problem.RoomNotRecognized));
        }

        [Test]
        public void NotSeenEnough_text()
        {
            Assert.AreEqual("Look around a bit more before saving.", ScreenMessages.For(Problem.NotSeenEnough));
        }

        [Test]
        public void SameRole_texts_tell_which_iPad_to_change()
        {
            Assert.AreEqual("Both iPads chose Host. On one of them, tap Join instead.", ScreenMessages.For(Problem.SameRoleHost));
            Assert.AreEqual("Both iPads chose Join. On one of them, tap Host instead.", ScreenMessages.For(Problem.SameRoleJoin));
        }

        [Test]
        public void MapRefused_text()
        {
            Assert.AreEqual("The other iPad couldn't use this room. On the first iPad, scan the room again, then tap Host.",
                ScreenMessages.For(Problem.MapRefused));
        }

        [Test]
        public void Every_problem_has_a_text()
        {
            foreach (Problem problem in System.Enum.GetValues(typeof(Problem)))
                Assert.IsNotEmpty(ScreenMessages.For(problem, "x"), problem.ToString());
        }
    }
}
