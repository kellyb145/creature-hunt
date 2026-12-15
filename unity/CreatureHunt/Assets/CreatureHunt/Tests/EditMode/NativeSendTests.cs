using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

namespace CreatureHunt.Tests
{
    /// <summary>
    /// Objective-C is compiled only on the cloud Mac, so these read the source to catch the slips that would otherwise show
    /// up ten minutes into a cloud build, or as a crash on the iPad.
    /// </summary>
    public class NativeSendTests
    {
        static string Read(string path) => File.ReadAllText(Path.Combine(Application.dataPath, "CreatureHunt", path));

        static string NativeCode => Read("Ar/Plugins/iOS/CreatureHuntMultipeer.m");

        [Test]
        public void Every_native_function_the_link_imports_is_defined()
        {
            MatchCollection imports = Regex.Matches(Read("Ar/MultipeerLink.cs"), "EntryPoint = \"(CreatureHunt_\\w+)\"");
            Assert.Greater(imports.Count, 0);

            foreach (Match import in imports)
                StringAssert.IsMatch(@"\b" + import.Groups[1].Value + @"\s*\(", NativeCode);
        }

        [Test]
        public void The_native_send_uses_Apples_name_for_reliable_delivery()
        {
            // MultipeerConnectivity's MCSessionSendDataMode has two values: MCSessionSendDataReliable and MCSessionSendDataUnreliable.
            StringAssert.IsMatch(@"withMode:\s*MCSessionSendDataReliable\s*\]", NativeCode);
        }
    }
}
