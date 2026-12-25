using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor.Compilation;
using UnityEngine;

namespace CreatureHunt.Tests
{
    public class GameAssemblyTests
    {
        static string Read(string path) => File.ReadAllText(Path.Combine(Application.dataPath, "CreatureHunt", path));

        [Test]
        public void The_game_assembly_does_not_refer_to_AR()
        {
            StringAssert.DoesNotContain("XR", Read("Game/CreatureHunt.Game.asmdef"));
            StringAssert.DoesNotContain("CreatureHunt.Ar", Read("Game/CreatureHunt.Game.asmdef"));

            Assembly game = CompilationPipeline.GetAssemblies(AssembliesType.Player).Single(a => a.name == "CreatureHunt.Game");
            Assert.IsFalse(game.assemblyReferences.Any(reference => reference.name.Contains("XR") || reference.name == "CreatureHunt.Ar"));
        }

        [Test]
        public void The_iPad_app_leaves_the_pretend_room_out()
        {
            // The tests run with the iPad as the target.
            string[] inTheApp = CompilationPipeline.GetAssemblies(AssembliesType.PlayerWithoutTestAssemblies).Select(a => a.name).ToArray();

            CollectionAssert.Contains(inTheApp, "CreatureHunt.Game");
            CollectionAssert.Contains(inTheApp, "CreatureHunt.UI");
            CollectionAssert.DoesNotContain(inTheApp, "CreatureHunt.Pretend");
        }
    }
}
