using System;
using System.IO;
using System.Linq;
using CreatureHunt.Core;
using NUnit.Framework;

namespace CreatureHunt.Tests
{
    public class GuardLogTests
    {
        static readonly DateTime Noon = new DateTime(2027, 3, 4, 12, 0, 5);
        string path;

        [SetUp]
        public void Begin() => path = Path.Combine(Path.GetTempPath(), "creature-hunt-guards-" + Guid.NewGuid() + ".txt");

        [TearDown]
        public void End() => File.Delete(path);

        [Test]
        public void Lines_are_there_after_the_app_was_closed_the_newest_first()
        {
            Assert.AreEqual("", new GuardLog(path).Read());
            new GuardLog(path).Add("one", Noon);
            new GuardLog(path).Add("two", Noon.AddSeconds(1));
            Assert.AreEqual("03-04 12:00:06 two\n03-04 12:00:05 one", new GuardLog(path).Read());
        }

        [Test]
        public void Only_the_last_lines_are_kept()
        {
            var log = new GuardLog(path);
            for (int i = 1; i <= GuardLog.MostLines + 5; i++)
                log.Add("line " + i, Noon);
            string[] lines = log.Read().Split('\n');
            Assert.AreEqual(GuardLog.MostLines, lines.Length);
            StringAssert.EndsWith("line " + (GuardLog.MostLines + 5), lines[0]);
            StringAssert.EndsWith("line 6", lines.Last());
        }
    }
}
