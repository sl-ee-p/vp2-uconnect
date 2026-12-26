// SongFile: the text of the last song (Media.Core LastSong) in LastSong.txt beside the EXE. An update leaves it there; removing the app
// deletes it with everything else in the folder (src/AppReg). A file cut off by a power loss is recognised by its missing last line.
using System.Collections.Generic;
using System.IO;
using System.Text;
using Media.Core;

namespace Vp2Media
{
    public sealed class SongFile : ISongStore
    {
        private readonly string path;

        public SongFile(string path) { this.path = path; }

        public string[] Load()
        {
            if (!File.Exists(path)) return null;
            List<string> l = new List<string>();
            using (StreamReader r = new StreamReader(path, Encoding.UTF8))
                for (string s = r.ReadLine(); s != null && l.Count < 10; s = r.ReadLine()) l.Add(s);
            return l.ToArray();
        }

        public void Save(string[] lines)
        {
            using (StreamWriter w = new StreamWriter(path, false, Encoding.UTF8))
                for (int i = 0; i < lines.Length; i++) w.WriteLine(lines[i]);
        }
    }
}
