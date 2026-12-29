// AppReg: put VP2Media, or with -define:VP2DRIVE our second app VP2Drive (docs/65), into the factory APPS menu, or take it out again (docs/59 A3,
// docs/61 §4). One build knows one app and writes only that one's places, here VP2Media's:
//   \Applications\VP2Media\                                     the app's folder
//   HKLM\Applications\VP2Media                                  two empty subkeys, as UConnectApp has them, and APP_MANIFEST: 28 values
//   \Applications\AppsRegSave_2.reg                            on removal: our own section is taken out
// live-manual and live-auto (docs/61 §5) are the exception: one value of the factory's, UConnectApp's AutoStart, live and in that file.
//
// The registry does not survive a restart (seen 2026-12-25). AppManager saves HKLM\Applications into AppsRegSave_1.reg at every shutdown,
// but HKLM\Application_Manifests into AppsRegSave_2.reg only after a change of its own, and loads both files at boot. So a manifest
// written straight into Application_Manifests is lost. Under the application's own key (the "old scheme") it is saved with the list, and at
// boot AppManager itself moves it to Application_Manifests and saves both files (CVTOAPPMANAGERDRV.DLL 0x10030170). We only write the former.
//
//   AppReg.exe OUT_DIR read
//   AppReg.exe OUT_DIR install | update PAYLOAD_DIR      PAYLOAD_DIR = the built PROG folder
//   AppReg.exe OUT_DIR remove
//   AppReg.exe OUT_DIR live-manual | live-auto           Uconnect LIVE no longer starts with the unit, or does so again
//   AppReg.exe OUT_DIR setup PAYLOAD_DIR | out           the public USB stick (tools/make_release.py): install, update or leave as it is, whichever fits; take out.
//                                                        They close the app first, wait until the unit has been up for 3 minutes, and leave OUT_DIR\RESULT.TXT for Finish.exe,
//                                                        and the songs saved in MEDIA beside it: the owner of a public stick has no other way to them
//
// Order: AppManager COUNTS the subkeys of Applications and READS that many from Application_Manifests (CVTOAPPMANAGERDRV.DLL
// 0x1002f6d4 / 0x1002ff40). With more manifests than applications the last one, perhaps UConnectApp's, would be left out. So removal
// clears the saved manifest first, then the live one, then the application key: a restart in between is harmless at every point.
// Log: OUT_DIR\APPREG_LOG.TXT, last line "end rc=N".
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Microsoft.Win32;

namespace Vp2AppReg
{
    public static class AppReg
    {
#if VP2DRIVE
        const string App = "VP2Drive", Other = "VP2Media", Swi = "v2d", MenuName = "VP2 Drive", Trace = "DriveTrace.txt";
        static readonly string[] Notes = { Trace, Trace + ".prev", "Wear.txt", "WearNow.txt" };
        const int Slot = 3, Category = 2;
#else
        const string App = "VP2Media", Other = "VP2Drive", Swi = "v2m", MenuName = "VP2 Media", Trace = "MediaTrace.txt";
        static readonly string[] Notes = { Trace, Trace + ".prev", "SavedTracks.txt" };
        const int Slot = 2, Category = 1;
#endif
        const string Live = "UConnectApp", Apps = "Applications", Manifests = "Application_Manifests", Manifest = "APP_MANIFEST";
        const string Saved = "AppsRegSave_2.reg", Work = "AppsRegSave_2.v2m", Trailer = "end ssw_RegistryAccessLib exported\n";
        static readonly string[] Subkeys = { "APP_PROG_ENTRIES", "APP_USER_ENTRIES" };

        static string logPath;
        static string appsDir = "\\Applications";

        sealed class Refused : Exception { public Refused(string why) : base(why) { } }

        static void Log(string s)
        {
            using (StreamWriter w = new StreamWriter(logPath, true, Encoding.UTF8))
                w.WriteLine(DateTime.Now.ToString("yyMMdd HH:mm:ss.fff") + " " + s);
        }

        static void Need(bool ok, string why) { if (!ok) throw new Refused(why); }

        static string AppDir { get { return Path.Combine(appsDir, App); } }
        static string Prog { get { return Path.Combine(AppDir, "PROG"); } }

        public static int Main(string[] args)
        {
            logPath = Path.Combine(args[0], "APPREG_LOG.TXT");
            string mode = args.Length > 1 ? args[1] : "";
            int rc = 0;
            Log("start AppReg " + mode);
            bool publicStick = mode == "setup" || mode == "out";
#if REHEARSAL
            appsDir = Environment.GetEnvironmentVariable("FAKE_APPS");
            string up = Environment.GetEnvironmentVariable("FAKE_UPTIME_MS");
            uint uptime = up == null ? 600000 : uint.Parse(up);
#else
            uint uptime = unchecked((uint)Environment.TickCount);
            Vp2Common.Watchdog.Arm(publicStick ? 400 : 150, new Action<string>(Log));
#endif
            if (publicStick && uptime < 180000)          // plugged in right after switching on, or still there from the last time: later, not never
            {
                Log("up for " + (uptime / 1000).ToString() + " s, waiting until 180 s");
#if !REHEARSAL
                System.Threading.Thread.Sleep((int)(181000 - uptime));
#endif
                uptime = 181000;
            }
            if (uptime < 180000)
            {
                Log("ABORT: uptime " + (uptime / 1000).ToString() + " s < 180 s (boot re-run of the stick); nothing done");
                return 3;
            }
            try
            {
                if (mode == "read") Read();
                else if (mode == "install") Install(args[2]);
                else if (mode == "update") Update(args[2]);
                else if (mode == "remove") Remove();
                else if (mode == "live-manual") LiveAutoStart(0);
                else if (mode == "live-auto") LiveAutoStart(1);
                else if (mode == "setup") Setup(args[2]);
                else if (mode == "out") TakeOut();
                else throw new Refused("unknown mode");
            }
            catch (Refused ex) { rc = 2; Log("REFUSED: " + ex.Message); Tell("REFUSED " + ex.Message); }
            catch (Exception ex) { rc = 1; Log("FAIL " + ex.GetType().Name + ": " + ex.Message); Tell("FAILED " + ex.GetType().Name + ": " + ex.Message); }
            Log("end rc=" + rc.ToString());
            return rc;
        }

        // ---- the public stick ----

        static string ResultFile { get { return Path.Combine(Path.GetDirectoryName(logPath), "RESULT.TXT"); } }
        static string DiedFile { get { return Path.Combine(Path.GetDirectoryName(logPath), "DIED.TXT"); } }
        static bool telling;

        /// <summary>One line for Finish.exe: INSTALLED, UPDATED, SAME, REMOVED, ABSENT, or REFUSED / FAILED and why.</summary>
        static void Tell(string s)
        {
            if (!telling) return;
            using (StreamWriter w = new StreamWriter(ResultFile, false, Encoding.UTF8)) w.WriteLine(s);
            File.Delete(DiedFile);
        }

        /// <summary>A stick that stays plugged in runs again at every start. If two runs in a row died halfway, no third one tries.</summary>
        static void Begin()
        {
            int died = 0;
            if (File.Exists(DiedFile)) died = Bytes(DiedFile).Length;
            telling = true;
            if (File.Exists(ResultFile)) File.Delete(ResultFile);
            if (died >= 2)
            {
                using (StreamWriter w = new StreamWriter(ResultFile, false, Encoding.UTF8)) w.WriteLine("REFUSED two earlier runs did not finish");
                telling = false;                        // the marks stay
                throw new Refused("two earlier runs did not finish");
            }
            using (FileStream s = new FileStream(DiedFile, FileMode.Append)) s.WriteByte((byte)'x');
        }

        /// <summary>The songs saved with a tap on the title, before anything is touched. Whatever is wrong with them must not stop the stick.</summary>
        static void Songs()
        {
#if !VP2DRIVE
            try
            {
                string there = Path.Combine(Prog, "SavedTracks.txt");
                if (!File.Exists(there)) return;
                byte[] b = Bytes(there);
                using (FileStream s = new FileStream(Path.Combine(Path.GetDirectoryName(logPath), "SavedTracks.txt"), FileMode.Create)) s.Write(b, 0, b.Length);
                Log("saved songs copied: " + b.Length.ToString() + " bytes");
            }
            catch (Exception ex) { Log("saved songs not copied: " + ex.GetType().Name + ": " + ex.Message); }
#endif
        }

        static void Setup(string payload)
        {
            Begin();
            Songs();
            bool known = Has(CheckFactory(), App);
            if (!known || !Complete())
            {
                if (known || Directory.Exists(AppDir)) { Log("left over from an attempt that was cut off: taken away first"); Undo(); }
                Install(payload);
                Tell("INSTALLED");
                return;
            }
            if (Same(payload, Prog) && Same(Path.Combine(payload, "ICONS"), Path.Combine(Prog, "ICONS"))) { Log("the same files are there: nothing to do"); Tell("SAME"); return; }
            Need(Closed(), App + " does not close");
            Update(payload);
            Tell("UPDATED");
        }

        static void TakeOut()
        {
            Begin();
            Songs();
            if (!Has(CheckFactory(), App) && !Directory.Exists(AppDir)) { Log(App + " is not there"); Tell("ABSENT"); return; }
            Need(Closed(), App + " does not close");
            Remove();
            Tell("REMOVED");
        }

        /// <summary>All our settings are there, where we wrote them or where AppManager has moved them at a start.</summary>
        static bool Complete()
        {
            foreach (string root in new string[] { Manifests, Apps })
                using (RegistryKey k = Registry.LocalMachine.OpenSubKey(root + "\\" + App + "\\" + Manifest))
                    if (k != null && k.GetValueNames().Length == Values().Count) return true;
            return false;
        }

        static bool Same(string from, string to)
        {
            if (!Directory.Exists(to)) return false;
            foreach (string f in Directory.GetFiles(from))
            {
                string t = Path.Combine(to, Path.GetFileName(f));
                if (!File.Exists(t) || new FileInfo(t).Length != new FileInfo(f).Length) return false;
                byte[] a = Bytes(f), b = Bytes(t);
                for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            }
            return true;
        }

        static bool Closed()
        {
#if REHEARSAL
            return Environment.GetEnvironmentVariable("FAKE_STAYS_OPEN") == null;
#elif PUBLIC_STICK
            return Vp2Proc.Proc.Stop(App + ".exe", new Action<string>(Log));
#else
            throw new Refused("only on the public stick");           // tools/vp2app.py closes the app in a run of its own
#endif
        }

        // ---- read ----

        static void Read()
        {
            Dump(Apps); Dump(Manifests); Dump("LUM"); Dump("SETTINGS");
            Log("folder " + AppDir + ": " + (Directory.Exists(AppDir) ? "exists" : "none"));
            if (Directory.Exists(Prog)) foreach (string f in Directory.GetFiles(Prog)) Log("  " + Path.GetFileName(f) + " " + new FileInfo(f).Length.ToString());
            foreach (string name in Notes)      // our app's own log and the half before it, DRIVE's notes on wear (docs/65 §2.14) and the songs saved in MEDIA, for the stick; the app may have them open
            {
                string trace = Path.Combine(Prog, name);
                if (!File.Exists(trace)) continue;
                using (FileStream s = new FileStream(Path.Combine(Path.GetDirectoryName(logPath), name), FileMode.Create))
                {
                    byte[] b = Bytes(trace);
                    s.Write(b, 0, b.Length);
                }
            }
        }

        static void Dump(string path)
        {
            using (RegistryKey k = Registry.LocalMachine.OpenSubKey(path))
            {
                if (k == null) { Log("[" + path + "] none"); return; }
                Log("[" + path + "]");
                foreach (string v in k.GetValueNames()) Log("  " + v + " = " + Show(k.GetValue(v)));
                foreach (string s in k.GetSubKeyNames()) Dump(path + "\\" + s);
            }
        }

        static string Show(object v)
        {
            byte[] b = v as byte[];
            if (b == null) return v is int ? "dword " + ((int)v).ToString("x8") : "sz " + v;
            bool zero = true;
            StringBuilder s = new StringBuilder("bin " + b.Length.ToString() + ":");
            foreach (byte x in b) { if (x != 0) zero = false; s.Append(' ').Append(x.ToString("x2")); }
            return zero ? "bin " + b.Length.ToString() + ": all 00" : s.ToString();
        }

        // ---- install ----

        /// <summary>The 28 values, named and typed as UConnectApp's on the unit (A1, 2026-12-25; the spelling Coutry is the factory's).</summary>
        static List<KeyValuePair<string, object>> Values()
        {
            List<KeyValuePair<string, object>> v = new List<KeyValuePair<string, object>>();
            Add(v, "AppID", 1);                              // AppManager numbers its list itself at boot
            Add(v, "AppSWI", Encoding.ASCII.GetBytes(Swi));
            byte[] bip = new byte[18];
            Encoding.ASCII.GetBytes(App).CopyTo(bip, 0);
            Add(v, "AppBIPID", bip);
            Add(v, "Version", 1200);
            Add(v, "RequiredFirmware", "8.0.44.1");
            Add(v, "RequiredManufacturer", "FGA");
            Add(v, "RequiredBrand", "*");
            Add(v, "RequiredCarline", "*");
            Add(v, "RequiredCoutryCode", "*");
            Add(v, "InstallByUser", 0);
            Add(v, "DeinstallByUser", 0);
            Add(v, "AutoStart", 0);
            Add(v, "StartableByUser", 1);
            Add(v, "StoppableByUser", 1);
            Add(v, "StartAllowedWhileCarInMotion", 1);
            Add(v, "EntryVisibleByUser", 1);
            Add(v, "RunstateOnShutdown", 0);
            Add(v, "RequiredRAM", 1);
            Add(v, "RequiredFlash", 1);
            Add(v, "RequiredMIPS", 1);
            Add(v, "ConflictingApps", new byte[320]);
            Add(v, "AppLabel", Label(MenuName));
            // Starting an app of category 1 stops the running one of category 1, and only that (CVTOAPPMANAGERDRV.DLL 0x100427c0, STATIC). Media shares
            // UConnectApp's 1, so the two never need their memory at once; Drive runs beside either (both DEVICE). 0, 254 and 255 mean something else to AppManager.
            Add(v, "CategoryID", Category);
            Add(v, "AppSCLabel", Label(""));                 // the icon carries the word
            Add(v, "AppSCPosition", Slot);
            Add(v, "AutoStartPriority", 0);
            Add(v, "StartTimeout", 60);
            Add(v, "ExtendedInit", 0);
            return v;
        }

        static void Add(List<KeyValuePair<string, object>> v, string name, object value) { v.Add(new KeyValuePair<string, object>(name, value)); }

        /// <summary>One label for every language (99), UTF-16 with its zero, no phonetics byte: the form of UConnectApp's.</summary>
        static byte[] Label(string text)
        {
            byte[] t = Encoding.Unicode.GetBytes(text + "\0");
            byte[] b = new byte[2 + t.Length];
            b[0] = 1; b[1] = 99;
            t.CopyTo(b, 2);
            return b;
        }

        static bool Exists(string path) { using (RegistryKey k = Registry.LocalMachine.OpenSubKey(path)) return k != null; }

        /// <summary>UConnectApp has to be there as A1 saw it, and both lists have to agree; else this is not the unit we know.</summary>
        static string[] CheckFactory()
        {
            string[] a = Names(Apps), m = Names(Manifests);
            foreach (string n in a) Need(Has(m, n) || Ours(n) || string.Compare(n, Other, true) == 0, n + " has no manifest");     // ours: until the restart after installing
            foreach (string n in m) Need(Has(a, n), n + " has a manifest but is no application");
            Need(Has(a, Live), Live + " is not registered");
            using (RegistryKey k = Registry.LocalMachine.OpenSubKey(Manifests + "\\" + Live + "\\" + Manifest))
            {
                Need(k != null, Live + " has no " + Manifest);
                List<string> have = new List<string>(k.GetValueNames());
                foreach (KeyValuePair<string, object> v in Values())
                {
                    Need(have.Contains(v.Key), Live + " has no value " + v.Key);
                    Need(k.GetValue(v.Key).GetType() == v.Value.GetType(), Live + ": " + v.Key + " has another type");
                }
                Need(have.Count == Values().Count, Live + " has " + have.Count.ToString() + " values");
            }
            return a;
        }

        static bool Ours(string name) { return string.Compare(name, App, true) == 0; }

        /// <summary>Registry names ignore case.</summary>
        static bool Has(string[] names, string name)
        {
            foreach (string n in names) if (string.Compare(n, name, true) == 0) return true;
            return false;
        }

        static string[] Names(string path)
        {
            using (RegistryKey k = Registry.LocalMachine.OpenSubKey(path))
            {
                Need(k != null, "no key " + path);
                return k.GetSubKeyNames();
            }
        }

        static void Install(string payload)
        {
            foreach (string n in CheckFactory())
            {
                Need(!Ours(n), App + " is already registered");
                using (RegistryKey k = Registry.LocalMachine.OpenSubKey((Has(Names(Manifests), n) ? Manifests : Apps) + "\\" + n + "\\" + Manifest))
                {
                    Need(k != null, n + " has no " + Manifest);
                    Need(!Equals(k.GetValue("AppSCPosition"), Slot), "slot " + Slot.ToString() + " is taken by " + n);
                }
            }
            Need(!Directory.Exists(AppDir), AppDir + " exists");
            Need(File.Exists(Path.Combine(payload, App + ".exe")), "no " + App + ".exe in the payload");
            Log("checks passed");
            try
            {
                CopyAll(payload);
                Register();
            }
            catch (Exception ex)
            {
                Log("undoing after " + ex.GetType().Name + ": " + ex.Message);
                Undo();
                throw;
            }
            Log("installed; AppManager takes it over at the next restart");
        }

        static void Register()
        {
            using (RegistryKey a = Registry.LocalMachine.CreateSubKey(Apps + "\\" + App))
                foreach (string s in Subkeys) a.CreateSubKey(s).Close();
            Log("key " + Apps + "\\" + App);
            Fault("between");
            using (RegistryKey k = Registry.LocalMachine.CreateSubKey(Apps + "\\" + App + "\\" + Manifest))
            {
                foreach (KeyValuePair<string, object> v in Values())
                {
                    k.SetValue(v.Key, v.Value, v.Value is int ? RegistryValueKind.DWord : v.Value is string ? RegistryValueKind.String : RegistryValueKind.Binary);
                    Fault("values");
                }
                k.Flush();
            }
            Registry.LocalMachine.Flush();
            using (RegistryKey k = Registry.LocalMachine.OpenSubKey(Apps + "\\" + App + "\\" + Manifest))
                foreach (KeyValuePair<string, object> v in Values())
                    if (Show(k.GetValue(v.Key)) != Show(v.Value)) throw new IOException("read back differs: " + v.Key);
            CheckFactory();
            Log("manifest written and read back: " + Values().Count.ToString() + " values");
        }

        // ---- files ----

        static void CopyAll(string payload)
        {
            Directory.CreateDirectory(Path.Combine(Prog, "ICONS"));
            int n = CopyDir(payload, Prog) + CopyDir(Path.Combine(payload, "ICONS"), Path.Combine(Prog, "ICONS"));
            Log("files copied and compared: " + n.ToString());
        }

        static int CopyDir(string from, string to)
        {
            int n = 0;
            foreach (string f in Directory.GetFiles(from))
            {
                string t = Path.Combine(to, Path.GetFileName(f));
                File.Copy(f, t, true);
                Fault("copy");
                byte[] a = Bytes(f), b = Bytes(t);
                bool same = a.Length == b.Length;
                for (int i = 0; same && i < a.Length; i++) same = a[i] == b[i];
                if (!same) throw new IOException("copy differs: " + t);
                n++;
            }
            return n;
        }

        static byte[] Bytes(string path)
        {
            using (FileStream s = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                byte[] b = new byte[(int)s.Length];
                int at = 0, got;
                while (at < b.Length && (got = s.Read(b, at, b.Length - at)) > 0) at += got;
                return b;
            }
        }

        /// <summary>New files for an app that is installed; no registry write. Fails while the app is running (its EXE is locked).</summary>
        static void Update(string payload)
        {
            Need(Has(CheckFactory(), App), App + " is not registered");
            Need(Directory.Exists(Prog), "no folder " + Prog);
            Need(File.Exists(Path.Combine(payload, App + ".exe")), "no " + App + ".exe in the payload");
            CopyAll(payload);
            DropOldImages(Path.Combine(payload, "ICONS"), Path.Combine(Prog, "ICONS"));
            Log("updated");
        }

        /// <summary>Images of an older version that the new one no longer has. Only after everything new is there and compared.</summary>
        static void DropOldImages(string from, string to)
        {
            int n = 0;
            foreach (string f in Directory.GetFiles(to))
                if (!File.Exists(Path.Combine(from, Path.GetFileName(f)))) { File.Delete(f); n++; }
            Log("old images removed: " + n.ToString());
        }

        // ---- Uconnect LIVE at start-up ----

        /// <summary>
        /// UConnectApp's AutoStart. AppManager starts at boot what has AutoStart 1 or was still running at the last shutdown (its key under LUM;
        /// CVTOAPPMANAGERDRV.DLL 0x1003c098, 0x1003e2e4, 0x1003dc90). It loads the value from AppsRegSave_2.reg, so that one digit is changed
        /// there, in place: same length, no other byte written. The live value follows, in case AppManager saves the file again before.
        /// </summary>
        static void LiveAutoStart(int want)
        {
            CheckFactory();
            string file = Path.Combine(appsDir, Saved), old = Text(file);
            Need(Whole(old), Saved + " is not as expected: left alone");
            string head = "\n[HKEY_LOCAL_MACHINE\\" + Manifests + "\\" + Live + "\\" + Manifest + "]\n", name = "\n\"AutoStart\"=dword:0000000";
            int from = old.IndexOf(head) + head.Length - 1, to = old.IndexOf("\n[", from), at = old.IndexOf(name, from);
            if (to < 0) to = old.Length;
            Need(old.IndexOf(head, from) < 0 && at >= 0 && at < to, "no AutoStart of " + Live + " in " + Saved);
            at += name.Length;
            Need((old[at] == '0' || old[at] == '1') && old[at + 1] == '\n', "AutoStart of " + Live + " is neither 0 nor 1");
            string text = old.Substring(0, at) + want.ToString() + old.Substring(at + 1);
            File.Copy(file, Path.Combine(Path.GetDirectoryName(logPath), Saved), true);
            if (text != old)
            {
                using (FileStream s = new FileStream(file, FileMode.Open, FileAccess.Write))
                {
                    s.Seek(2 * at, SeekOrigin.Begin);
                    s.WriteByte((byte)text[at]);              // UTF-16: the digit's low byte, the high one is 0 in both
                }
                if (Text(file) != text) throw new IOException("read back differs: " + file);
            }
            Log(Saved + ": AutoStart of " + Live + " " + old[at] + " -> " + text[at] + ", " + old.Length.ToString() + " characters as before");
            Fault("live");
            using (RegistryKey k = Registry.LocalMachine.OpenSubKey(Manifests + "\\" + Live + "\\" + Manifest, true))
            {
                k.SetValue("AutoStart", want, RegistryValueKind.DWord);
                k.Flush();
                if (!Equals(k.GetValue("AutoStart"), want)) throw new IOException("read back differs: AutoStart");
            }
            Registry.LocalMachine.Flush();
            CheckFactory();
            Log("Uconnect LIVE " + (want == 0 ? "no longer starts" : "starts") + " with the unit, from the next restart");
        }

        // ---- remove ----

        static void Remove()
        {
            Forget();
            Undo();
            CheckFactory();
            Need(!Exists(Manifests + "\\" + App) && !Exists(Apps + "\\" + App), "a key is left");
            Need(!Directory.Exists(AppDir), AppDir + " is left (is the app running? restart the unit and repeat)");
            Log("removed; the APPS menu follows after a restart");
        }

        /// <summary>
        /// Our section out of AppsRegSave_2.reg, where AppManager put it; every other character stays. The new text is written into our folder
        /// and read back before the file is replaced; if we die while replacing, the next run finds the finished text and completes it.
        /// The original goes to the stick first. (AppsRegSave_1.reg needs nothing: AppManager writes it anew at every shutdown.)
        /// </summary>
        static void Forget()
        {
            string file = Path.Combine(appsDir, Saved), work = Path.Combine(AppDir, Work);
            string old = File.Exists(file) ? Text(file) : "";
            string text;
            if (Whole(old) && !(File.Exists(work) && Whole(Text(work))))     // a broken work file: we died before touching the file
            {
                text = Without(old);
                if (text == old) { Log(Saved + " does not name " + App); return; }
                Need(Whole(text), "taking " + App + " out of " + Saved + " would break it");
                File.Copy(file, Path.Combine(Path.GetDirectoryName(logPath), Saved), true);
                Directory.CreateDirectory(AppDir);
                Write(work, text);
            }
            else
            {
                text = File.Exists(work) ? Text(work) : "";
                Need(Whole(text) && Without(text) == text, Saved + " is not as expected: left alone");
                Log("an earlier run died while replacing " + Saved + ": completing");
            }
            Write(file, text);
            File.Delete(work);
            Log("our section taken out of " + Saved + ": " + old.Length.ToString() + " -> " + text.Length.ToString() + " characters");
        }

        static void Write(string path, string text)
        {
            byte[] b = Encoding.Unicode.GetBytes(text);
            // Written over the old text and cut to length last: what comes before our section, on the unit LIVE's, never changes.
            using (FileStream s = new FileStream(path, FileMode.OpenOrCreate, FileAccess.Write))
            {
                s.Write(b, 0, b.Length / 2);
                if (path.EndsWith(".reg")) { s.Flush(); Fault("file"); }
                s.Write(b, b.Length / 2, b.Length - b.Length / 2);
                s.SetLength(b.Length);
            }
            if (Text(path) != text) throw new IOException("read back differs: " + path);
        }

        static string Text(string path) { byte[] b = Bytes(path); return Encoding.Unicode.GetString(b, 0, b.Length); }

        static bool Whole(string t)
        {
            return t.StartsWith("ssw_RegistryAccessLib exported\n") && t.EndsWith("\n" + Trailer)
                && t.IndexOf("\n[HKEY_LOCAL_MACHINE\\" + Manifests + "\\" + Live + "\\" + Manifest + "]\n") > 0;
        }

        /// <summary>The text without the sections of our key: a section runs from its [key] line to the next one or to the trailer.</summary>
        static string Without(string t)
        {
            string ours = "[HKEY_LOCAL_MACHINE\\" + Manifests + "\\" + App;
            StringBuilder s = new StringBuilder();
            bool skip = false;
            foreach (string line in t.Split('\n'))
            {
                if (line.StartsWith("[")) skip = line.StartsWith(ours + "]") || line.StartsWith(ours + "\\");
                else if (line + "\n" == Trailer) skip = false;
                if (!skip) s.Append(line).Append('\n');
            }
            return s.ToString(0, s.Length - 1);
        }

        /// <summary>Takes away whatever of ours is live: manifest first (see the top), then the application key, then the folder.</summary>
        static void Undo()
        {
            DeleteKeys(Manifests, new string[] { Manifest });
            DeleteKeys(Apps, new string[] { Manifest, Subkeys[0], Subkeys[1] });
            Registry.LocalMachine.Flush();
            try
            {
                foreach (string d in new string[] { Path.Combine(Prog, "ICONS"), Prog, AppDir })
                {
                    if (!Directory.Exists(d)) continue;
                    foreach (string f in Directory.GetFiles(d)) File.Delete(f);
                    Directory.Delete(d);                     // not recursive: anything unexpected stays and is reported
                }
                Log("folder gone");
            }
            catch (Exception ex) { Log("folder: " + ex.GetType().Name + " " + ex.Message); }
        }

        static void DeleteKeys(string parent, string[] subkeys)
        {
            string ours = parent + "\\" + App;
            if (!Exists(ours)) return;
            foreach (string s in subkeys) if (Exists(ours + "\\" + s)) Registry.LocalMachine.DeleteSubKey(ours + "\\" + s);
            Registry.LocalMachine.DeleteSubKey(ours);        // fails, and is reported, if it holds a subkey we did not make
            Log("deleted " + ours);
            Fault("undo");
        }

        /// <summary>Rehearsals make a step fail, or the process die, at a named place.</summary>
        [System.Diagnostics.Conditional("REHEARSAL")]
        static void Fault(string where)
        {
#if REHEARSAL
            if (Environment.GetEnvironmentVariable("FAKE_FAULT") == where) throw new IOException("rehearsed fault: " + where);
            if (Environment.GetEnvironmentVariable("FAKE_DIE") == where) Environment.Exit(9);
#endif
        }
    }
}
