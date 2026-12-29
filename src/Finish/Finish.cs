// Finish: the last program of the public USB stick (tools/make_release.py). Tells in plain words, in RESULT.txt on the stick, what became of the
// two apps, and restarts the unit once if one was installed or taken out: AppManager reads its list of apps only at the start.
//
//   Finish.exe LOG_DIR STICK_ROOT      LOG_DIR\MEDIA and LOG_DIR\DRIVE hold what AppReg left (src/AppReg, "the public stick")
//
// The restart is the one the unit does for its own diagnostics: SLS0: IOCTL 0x2D {mode 0, reason 5}, as src/Drive (docs/56).
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace Vp2Finish
{
    public static class Finish
    {
        [DllImport("coredll.dll", SetLastError = true)]
        static extern IntPtr CreateFileW(string name, uint access, uint share, IntPtr sa, uint disp, uint flags, IntPtr tmpl);
        [DllImport("coredll.dll", SetLastError = true)]
        static extern bool DeviceIoControl(IntPtr h, int code, byte[] inb, int insz, byte[] outb, int outsz, out int ret, IntPtr ov);
        [DllImport("coredll.dll")] static extern bool CloseHandle(IntPtr h);

        static string log;

        static void Log(string s)
        {
            using (StreamWriter w = new StreamWriter(log, true, Encoding.UTF8)) w.WriteLine(DateTime.Now.ToString("yyMMdd HH:mm:ss.fff") + " " + s);
        }

        static string Read(string dir)
        {
            string f = Path.Combine(dir, "RESULT.TXT");
            if (!File.Exists(f)) return "FAILED no result";
            using (StreamReader r = new StreamReader(f)) return r.ReadToEnd().Trim();
        }

        public static int Main(string[] args)
        {
            log = Path.Combine(args[0], "FINISH_LOG.TXT");
            Vp2Common.Watchdog.Arm(120, new Action<string>(Log));
            int rc = 0;
            try
            {
                string media = Read(Path.Combine(args[0], "MEDIA")), drive = Read(Path.Combine(args[0], "DRIVE"));
                Log("media: " + media);
                Log("drive: " + drive);
                bool restart = Changes(media) || Changes(drive);
                using (StreamWriter w = new StreamWriter(Path.Combine(args[1], "RESULT.txt"), false, Encoding.UTF8)) w.Write(Text(media, drive, restart, Songs(args[0], args[1])));
                if (restart) rc = Restart() ? 0 : 1;
            }
            catch (Exception ex) { rc = 1; Log("FAIL " + ex.GetType().Name + ": " + ex.Message); }
            Log("end rc=" + rc.ToString());
            return rc;
        }

        const string SongsFile = "SONGS - BRANI.txt";

        /// <summary>The songs saved in MEDIA, from where UnitMedia.exe has put them to the top of the stick: the LOG folder goes into bug reports, and what somebody listens to is not for those.
        /// True: they are there, from this run or, after a removal and its restart, from the one before.</summary>
        static bool Songs(string from, string to)
        {
            string at = Path.Combine(to, SongsFile);
            try
            {
                string f = Path.Combine(Path.Combine(from, "MEDIA"), "SavedTracks.txt");
                if (File.Exists(f))
                {
                    if (File.Exists(at)) File.Delete(at);
                    File.Move(f, at);
                    Log("songs moved to the top of the stick");
                }
            }
            catch (Exception ex) { Log("songs not moved: " + ex.GetType().Name + ": " + ex.Message); }
            return File.Exists(at);
        }

        public static bool Changes(string result) { return result == "INSTALLED" || result == "REMOVED"; }

        public static string Text(string media, string drive, bool restart, bool songs)
        {
            string s = "";
            foreach (bool it in new bool[] { false, true })
            {
                s += (it ? "ITALIANO" : "ENGLISH") + "\r\n\r\n" + Line("MEDIA", media, it) + Line("DRIVE", drive, it);
                if (restart) s += it ? "\r\nL'autoradio si riavvia da sola una volta. Poi si puo' togliere la chiavetta.\r\n" : "\r\nThe unit restarts by itself once. After that you can take the stick out.\r\n";
                if (songs) s += it ? "\r\nI brani salvati in MEDIA sono su questa chiavetta: " + SongsFile + "\r\n" : "\r\nThe songs you saved in MEDIA are on this stick: " + SongsFile + "\r\n";
                if (Bad(media) || Bad(drive))
                    s += it ? "\r\nSe non e' chiaro che cosa fare: apri una segnalazione su GitHub e allega la cartella AutoLaunch\\LOG di questa chiavetta.\r\n"
                        : "\r\nIf it is not clear what to do: open an issue on GitHub and attach the folder AutoLaunch\\LOG of this stick.\r\n";
                s += "\r\n";
            }
            return s;
        }

        static bool Bad(string result) { return result.StartsWith("REFUSED") || result.StartsWith("FAILED"); }

        static string Line(string app, string result, bool it)
        {
            string what;
            if (result == "INSTALLED") what = it ? "installata. La trovi nel menu APPS." : "installed. You find it in the APPS menu.";
            else if (result == "UPDATED") what = it ? "aggiornata. Riaprila dal menu APPS." : "updated. Open it again from the APPS menu.";
            else if (result == "SAME") what = it ? "gia' installata in questa versione. Niente da fare." : "already installed in this version. Nothing to do.";
            else if (result == "REMOVED") what = it ? "tolta." : "taken out.";
            else if (result == "ABSENT") what = it ? "non c'era. Niente da fare." : "was not there. Nothing to do.";
            else if (result == "REFUSED UConnectApp is not registered")
                what = it ? "NON installata: su questa autoradio manca Uconnect LIVE, che serve. Non e' stato cambiato niente." : "NOT installed: this unit has no Uconnect LIVE, which is needed. Nothing was changed.";
            else if (result.EndsWith("does not close"))
                what = it ? "NON cambiata: l'app non si chiude. Spegni e riaccendi l'autoradio e riprova." : "NOT changed: the app does not close. Switch the unit off and on, and try again.";
            else if (result.StartsWith("REFUSED"))
                what = (it ? "NON cambiata: questa autoradio non e' come quella su cui l'abbiamo provata. Motivo: " : "NOT changed: this unit is not like the one we tested on. Reason: ") + result.Substring(8);
            else what = (it ? "qualcosa e' andato storto. Motivo: " : "something went wrong. Reason: ") + result;
            return app + ": " + what + "\r\n";
        }

        static bool Restart()
        {
#if REHEARSAL
            Log("restart: rehearsed");
            return true;
#else
            IntPtr h = CreateFileW("SLS0:", 0xC0000000, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
            if (h == new IntPtr(-1)) { Log("restart: SLS0: does not open, error " + Marshal.GetLastWin32Error().ToString()); return false; }
            try
            {
                byte[] request = new byte[8];
                request[4] = 5;
                int ret;
                bool ok = DeviceIoControl(h, 0x2D, request, 8, null, 0, out ret, IntPtr.Zero);
                Log("restart: " + (ok ? "accepted" : "refused, error " + Marshal.GetLastWin32Error().ToString()));
                return ok;
            }
            finally { CloseHandle(h); }
#endif
        }
    }
}
