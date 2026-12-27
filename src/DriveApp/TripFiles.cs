// TripFiles: trips and best times as small text files beside the EXE (docs/65 §2.10). An update leaves them there; removing the app deletes them with everything
// else in the folder (src/AppReg). A line that was cut off by a power loss is recognised by its missing end (Drive.Core).
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Drive.Core;

namespace Vp2DriveApp
{
    public sealed class TripFiles : ITextStore
    {
        /// <summary>Only the end of a file that has grown over the years is read.</summary>
        public const int TailBytes = 4096;

        private readonly string dir;

        public TripFiles(string dir) { this.dir = dir; }

        public string[] Load(string name)
        {
            string path = Path.Combine(dir, name);
            if (!File.Exists(path)) return null;
            List<string> l = new List<string>();
            using (FileStream f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                if (f.Length > TailBytes) f.Seek(-TailBytes, SeekOrigin.End);        // begins in the middle of a line, which then does not count
                using (StreamReader r = new StreamReader(f, Encoding.ASCII))
                    for (string s = r.ReadLine(); s != null; s = r.ReadLine()) if (s.Length > 0) l.Add(s);
            }
            return l.ToArray();
        }

        public void Save(string name, string line) { Write(name, line, false); }

        public void Append(string name, string line) { Write(name, line, true); }

        private void Write(string name, string line, bool append)
        {
            // The line break comes first too: after a line that was cut off the next one must not continue it.
            using (StreamWriter w = new StreamWriter(Path.Combine(dir, name), append, Encoding.ASCII)) w.Write((append ? "\r\n" : "") + line + "\r\n");
        }
    }
}
