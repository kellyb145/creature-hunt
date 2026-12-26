using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using CreatureHunt.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.iOS;

namespace CreatureHunt.Tests
{
    public class BuildIosTests
    {
        /// <summary>
        /// Small hands hold the iPad at its edges, and one swipe from there would end the hunt. Put off, the first swipe does
        /// nothing. iPadOS ignores this at the lower edge when the line there is hidden, so that has to stay.
        /// </summary>
        [Test]
        public void The_first_swipe_from_any_edge_belongs_to_the_game()
        {
            Assert.AreEqual(SystemGestureDeferMode.All, PlayerSettings.iOS.deferSystemGesturesMode);
            Assert.IsFalse(PlayerSettings.iOS.hideHomeButton);
            // The export sets it by itself too, whatever the project says.
            try
            {
                PlayerSettings.iOS.deferSystemGesturesMode = SystemGestureDeferMode.None;
                PlayerSettings.iOS.hideHomeButton = true;
                BuildIos.DeferEdgeGestures();
                Assert.AreEqual(SystemGestureDeferMode.All, PlayerSettings.iOS.deferSystemGesturesMode);
                Assert.IsFalse(PlayerSettings.iOS.hideHomeButton);
            }
            finally
            {
                PlayerSettings.iOS.deferSystemGesturesMode = SystemGestureDeferMode.All;
                PlayerSettings.iOS.hideHomeButton = false;
            }
        }

        /// <summary>
        /// Unity leaves engine classes out of the iPad app that it thinks nobody uses. The export checks a list of those the
        /// code makes by itself, and a class that is not on the list would be missed only on the iPad.
        /// </summary>
        [Test]
        public void Every_engine_class_the_code_makes_is_looked_for_in_the_export()
        {
            var made = new SortedSet<string>();
            foreach (string folder in new[] { "Game", "Ar", "UI" })
                foreach (string file in Directory.GetFiles(Path.Combine(Application.dataPath, "CreatureHunt", folder), "*.cs", SearchOption.AllDirectories))
                    foreach (Match match in Regex.Matches(File.ReadAllText(file), @"(?:typeof\(|AddComponent<|\bnew )(\w+)"))
                        made.Add(match.Groups[1].Value);
            Dictionary<string, Type> engine = AppDomain.CurrentDomain.GetAssemblies().Where(assembly => assembly.GetName().Name.StartsWith("UnityEngine."))
                .Where(assembly => assembly.GetName().Name.EndsWith("Module")).SelectMany(assembly => assembly.GetExportedTypes())
                .Where(type => type.Namespace == "UnityEngine" && type.IsSubclassOf(typeof(UnityEngine.Object)) && !type.IsSubclassOf(typeof(MonoBehaviour)))
                .GroupBy(type => type.Name).ToDictionary(group => group.Key, group => group.First());
            string[] needed = made.Where(engine.ContainsKey).ToArray();
            CollectionAssert.Contains(needed, "SkinnedMeshRenderer", "nothing was found to look for");

            // Some have the name of their part of the engine in front.
            string[] looked = BuildIos.NeededEngineClasses.Select(name => name.Substring(name.LastIndexOf(':') + 1)).ToArray();
            CollectionAssert.IsSubsetOf(needed, looked);
        }
    }
}
