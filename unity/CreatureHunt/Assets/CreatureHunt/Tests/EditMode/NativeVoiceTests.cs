using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

namespace CreatureHunt.Tests
{
    /// <summary>Reads the Objective-C of the voice, which only the cloud Mac compiles. See NativeSendTests.</summary>
    public class NativeVoiceTests
    {
        static string Read(string path) => File.ReadAllText(Path.Combine(Application.dataPath, "CreatureHunt", path));

        static string NativeCode => Read("Game/Plugins/iOS/CreatureHuntVoice.m");

        [Test]
        public void Every_native_function_the_voice_imports_is_defined()
        {
            string[] imports = Regex.Matches(Read("Game/Sound/IosVoice.cs"), "EntryPoint = \"(CreatureHunt_\\w+)\"").Cast<Match>()
                .Select(match => match.Groups[1].Value).ToArray();

            CollectionAssert.AreEquivalent(new[] { "CreatureHunt_speak", "CreatureHunt_stopSpeaking", "CreatureHunt_isSpeaking" }, imports);
            foreach (string import in imports)
                StringAssert.IsMatch(@"\n(void|bool) " + import + @"\([^)]*\)\n\{", NativeCode.Replace("\r\n", "\n"));
        }

        [Test]
        public void The_voice_is_American_English_and_is_heard_in_silent_mode()
        {
            StringAssert.Contains("voiceWithLanguage:@\"en-US\"", NativeCode);
            StringAssert.Contains("setCategory:AVAudioSessionCategoryPlayback", NativeCode);
            StringAssert.Contains("AVAudioSessionCategoryOptionMixWithOthers", NativeCode);
        }

        [Test]
        public void The_cloud_build_checks_that_the_voice_is_linked()
        {
            string workflow = File.ReadAllText(Path.Combine(Application.dataPath, "../../../.github/workflows/ios-build.yml"));
            StringAssert.Contains("grep -Eq '(AVFoundation|AVFAudio).framework' linked.txt", workflow);
        }
    }
}
