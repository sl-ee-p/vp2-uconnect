// Watchdog for our own EXEs on the unit. ssw_AutoLauncher starts one CMD.EXE at a time and CMD.EXE waits for the program,
// so a program that hangs blocks every later stick until the unit powers off (VERIFIED 2026-12-24: Proc.exe stuck in a
// cross-process GetWindowText). Arm() starts a background thread that kills this process after the deadline.
using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace Vp2Common
{
    public static class Watchdog
    {
        static readonly IntPtr CURRENT_PROCESS = new IntPtr(0x42);   // CE GetCurrentProcess(): SH_CURPROC + SYS_HANDLE_BASE

        [DllImport("coredll.dll")] static extern bool TerminateProcess(IntPtr h, uint code);

        public static void Arm(int seconds, Action<string> log)
        {
            Thread t = new Thread(delegate()
            {
                Thread.Sleep(seconds * 1000);
                if (log != null) log("WATCHDOG: deadline " + seconds + " s reached, terminating self");
                TerminateProcess(CURRENT_PROCESS, 9);
            });
            t.IsBackground = true;
            t.Start();
        }
    }
}
