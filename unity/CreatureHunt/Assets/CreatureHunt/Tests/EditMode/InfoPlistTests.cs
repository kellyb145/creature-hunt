using CreatureHunt.Editor;
using NUnit.Framework;
using UnityEditor.iOS.Xcode;

namespace CreatureHunt.Tests
{
    public class InfoPlistTests
    {
        [Test]
        public void Apply_writes_every_text_and_service_the_ipad_needs()
        {
            PlistElementDict root = new PlistDocument().root;

            InfoPlist.Apply(root, "abc1234");

            Assert.AreEqual("Creature Hunt uses the camera to show creatures in your room.",
                root["NSCameraUsageDescription"].AsString());
            Assert.AreEqual("Creature Hunt connects to the other iPad so you can play together.",
                root["NSLocalNetworkUsageDescription"].AsString());
            Assert.AreEqual("_creature-hunt._tcp", root["NSBonjourServices"].AsArray().values[0].AsString());
            Assert.AreEqual("_creature-hunt._udp", root["NSBonjourServices"].AsArray().values[1].AsString());
            Assert.AreEqual("abc1234", root["BuildSha"].AsString());
            Assert.IsEmpty(InfoPlist.FindMissing(root));
        }

        [TestCase("NSCameraUsageDescription")]
        [TestCase("NSLocalNetworkUsageDescription")]
        [TestCase("NSBonjourServices")]
        [TestCase("BuildSha")]
        public void FindMissing_names_a_key_that_is_gone(string key)
        {
            PlistElementDict root = new PlistDocument().root;
            InfoPlist.Apply(root, "abc1234");
            root.values.Remove(key);

            CollectionAssert.AreEqual(new[] { key }, InfoPlist.FindMissing(root));
        }

        [Test]
        public void FindMissing_names_a_key_that_is_blank()
        {
            PlistElementDict root = new PlistDocument().root;
            InfoPlist.Apply(root, "abc1234");
            root.SetString("NSCameraUsageDescription", "  ");

            CollectionAssert.AreEqual(new[] { "NSCameraUsageDescription" }, InfoPlist.FindMissing(root));
        }
    }
}
