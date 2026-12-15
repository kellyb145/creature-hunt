using System;
using System.IO;

namespace CreatureHunt.Core
{
    /// <summary>
    /// Keeps the test log on disk between launches. A save goes through "&lt;path&gt;.tmp" and keeps the file it replaces as
    /// "&lt;path&gt;.bak", the same way RoomStore does, so a crash in the middle of a save loses nothing.
    /// </summary>
    public sealed class TestLogFile
    {
        readonly string path;

        public TestLogFile(string path)
        {
            if (string.IsNullOrEmpty(path))
                throw new ArgumentException("A path is required.", nameof(path));
            this.path = path;
        }

        string TempPath => path + ".tmp";
        string PreviousPath => path + ".bak";

        /// <summary>The saved log, else the one saved before it, else an empty log.</summary>
        public TestLog Load()
        {
            if (TryRead(path, out TestLog log) || TryRead(PreviousPath, out log))
                return log;
            return new TestLog();
        }

        public void Save(TestLog log)
        {
            if (log == null)
                throw new ArgumentNullException(nameof(log));
            byte[] bytes = log.ToBytes();
            string folder = Path.GetDirectoryName(Path.GetFullPath(path));
            Directory.CreateDirectory(folder);

            using (var file = new FileStream(TempPath, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                file.Write(bytes, 0, bytes.Length);
                file.Flush(true);
            }

            if (!File.Exists(path))
            {
                File.Move(TempPath, path);
            }
            else if (TryRead(path, out _))
            {
                File.Replace(TempPath, path, PreviousPath);
            }
            else
            {
                // A damaged file must not become the previous copy and push out a good one.
                File.Delete(path);
                File.Move(TempPath, path);
            }
        }

        static bool TryRead(string file, out TestLog log)
        {
            log = null;
            try
            {
                return File.Exists(file) && TestLog.TryFromBytes(File.ReadAllBytes(file), out log);
            }
            catch (IOException)
            {
                return false;
            }
            catch (UnauthorizedAccessException)
            {
                return false;
            }
        }
    }
}
