// AppReg: put VP2Media into the factory APPS menu, or take it out again (docs/59 A3, docs/61 §4). Only our own places are written:
//   \Applications\VP2Media\                                     the app's folder
//   HKLM\Applications\VP2Media                                  with two empty subkeys, as UConnectApp has them
//   HKLM\Application_Manifests\VP2Media\APP_MANIFEST            the 28 values
// The factory's .reg backups are never written. AppManager reads them only when HKLM\Applications is missing: then our app is
// simply gone and Uconnect LIVE comes back as before.
//
//   AppReg.exe OUT_DIR read
//   AppReg.exe OUT_DIR install | update PAYLOAD_DIR      PAYLOAD_DIR = the built PROG folder
//   AppReg.exe OUT_DIR remove
//
// Order: AppManager COUNTS the subkeys of Applications and READS that many from Application_Manifests (CVTOAPPMANAGERDRV.DLL
// 0x1002f6d4 / 0x1002ff40). With more manifests than applications the last one, perhaps UConnectApp's, would be left out. So the
// manifest is written last and deleted first. Log: OUT_DIR\APPREG_LOG.TXT, last line "end rc=N".
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Microsoft.Win32;

namespace Vp2AppReg
{
    public static class AppReg
    {
        const string App = "VP2Media", Live = "UConnectApp", Apps = "Applications", Manifests = "Application_Manifests", Manifest = "APP_MANIFEST";
        const int Slot = 2;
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
#if REHEARSAL
            appsDir = Environment.GetEnvironmentVariable("FAKE_APPS");
            string up = Environment.GetEnvironmentVariable("FAKE_UPTIME_MS");
            uint uptime = up == null ? 600000 : uint.Parse(up);
#else
            uint uptime = unchecked((uint)Environment.TickCount);
            Vp2Common.Watchdog.Arm(150, new Action<string>(Log));
#endif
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
                else throw new Refused("unknown mode");
            }
            catch (Refused ex) { rc = 2; Log("REFUSED: " + ex.Message); }
            catch (Exception ex) { rc = 1; Log("FAIL " + ex.GetType().Name + ": " + ex.Message); }
            Log("end rc=" + rc.ToString());
            return rc;
        }

        // ---- read ----

        static void Read()
        {
            Dump(Apps); Dump(Manifests); Dump("LUM"); Dump("SETTINGS");
            Log("folder " + AppDir + ": " + (Directory.Exists(AppDir) ? "exists" : "none"));
            if (Directory.Exists(Prog)) foreach (string f in Directory.GetFiles(Prog)) Log("  " + Path.GetFileName(f) + " " + new FileInfo(f).Length.ToString());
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
            Add(v, "AppSWI", Encoding.ASCII.GetBytes("v2m"));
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
            Add(v, "AppLabel", Label("VP2 Media"));
            Add(v, "CategoryID", 1);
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
            Need(a.Length == m.Length, Apps + " has " + a.Length.ToString() + " entries, " + Manifests + " " + m.Length.ToString());
            foreach (string n in a) Need(Has(m, n), n + " has no manifest");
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
                Need(string.Compare(n, App, true) != 0, App + " is already registered");
                using (RegistryKey k = Registry.LocalMachine.OpenSubKey(Manifests + "\\" + n + "\\" + Manifest))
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
            Log("installed; the APPS menu shows it after a restart");
        }

        static void Register()
        {
            using (RegistryKey a = Registry.LocalMachine.CreateSubKey(Apps + "\\" + App))
                foreach (string s in Subkeys) a.CreateSubKey(s).Close();
            Log("key " + Apps + "\\" + App);
            Fault("between");
            using (RegistryKey k = Registry.LocalMachine.CreateSubKey(Manifests + "\\" + App + "\\" + Manifest))
            {
                foreach (KeyValuePair<string, object> v in Values())
                {
                    k.SetValue(v.Key, v.Value, v.Value is int ? RegistryValueKind.DWord : v.Value is string ? RegistryValueKind.String : RegistryValueKind.Binary);
                    Fault("values");
                }
                k.Flush();
            }
            Registry.LocalMachine.Flush();
            using (RegistryKey k = Registry.LocalMachine.OpenSubKey(Manifests + "\\" + App + "\\" + Manifest))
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
            using (FileStream s = new FileStream(path, FileMode.Open, FileAccess.Read))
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
            Log("updated");
        }

        // ---- remove ----

        static void Remove()
        {
            Undo();
            foreach (string f in new string[] { "AppsRegSave_1.reg", "AppsRegSave_2.reg", "AppsLUM.reg" })
            {
                string p = Path.Combine(appsDir, f);
                if (File.Exists(p) && Encoding.Unicode.GetString(Bytes(p), 0, (int)new FileInfo(p).Length).IndexOf(App) >= 0)
                    Log("NOTE: " + f + " names " + App + " (written by AppManager); it is only read when the registry is rebuilt");
            }
            CheckFactory();
            Need(!Exists(Manifests + "\\" + App) && !Exists(Apps + "\\" + App), "a key is left");
            Need(!Directory.Exists(AppDir), AppDir + " is left (is the app running? restart the unit and repeat)");
            Log("removed; the APPS menu follows after a restart");
        }

        /// <summary>Takes away whatever of ours is there: manifest first (see the top), then the application key, then the folder.</summary>
        static void Undo()
        {
            DeleteKeys(Manifests, new string[] { Manifest });
            DeleteKeys(Apps, Subkeys);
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
