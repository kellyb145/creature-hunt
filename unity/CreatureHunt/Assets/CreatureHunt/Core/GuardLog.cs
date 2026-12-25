using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace CreatureHunt.Core
{
    /// <summary>
    /// Keeps on the iPad which guard ended or paused a hunt, for a try-out without a computer beside it. Only times and the
    /// numbers of the guards: no picture, no name, and no place in the room. It never leaves the iPad. How smooth each hunt was is
    /// kept in the same way, in a file of its own.
    /// </summary>
    public sealed class GuardLog
    {
        public const int MostLines = 100;

        readonly string path;

        public GuardLog(string path) => this.path = path;

        public void Add(string line, DateTime at)
        {
            List<string> lines = Lines();
            lines.Add(at.ToString("MM-dd HH:mm:ss ", CultureInfo.InvariantCulture) + line);
            File.WriteAllLines(path, lines.Skip(lines.Count - MostLines));
        }

        /// <summary>The newest line first, or nothing.</summary>
        public string Read() => string.Join("\n", Enumerable.Reverse(Lines()));

        List<string> Lines() => File.Exists(path) ? File.ReadAllLines(path).ToList() : new List<string>();
    }
}
