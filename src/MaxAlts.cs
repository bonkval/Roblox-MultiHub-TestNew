using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using System.Runtime.InteropServices;

namespace RobloxMultiHub
{
    // "Max alts": keeps the Roblox windows you are NOT playing light on the PC. The client in the
    // foreground is left at full speed; every other client gets Idle CPU priority plus Windows'
    // own efficiency mode (EcoQoS), and now and then a memory trim. Nothing inside Roblox is
    // touched - only the standard Windows process controls that Task Manager also uses.
    public static class MaxAlts
    {
        const int ProcessPowerThrottling = 4;
        const uint EXECUTION_SPEED = 0x1;
        const uint PROCESS_SET_INFORMATION = 0x0200;
        const uint PROCESS_SET_QUOTA = 0x0100;

        static DateTime pressureSince;
        static DateTime nextTrim;
        static DateTime nextFaultSample;
        static Task<double> faultSample;
        static double paging = -1;
        static double pagingBeforeTrim;
        static int trimmedPid;
        static long priorResident;

        // Called from the main timer (every couple of seconds).
        public static void Tick()
        {
            if (!Store.Settings.MaxAlts) return;
            int active = ActiveRobloxPid();

            // ONE window enumeration for the whole tick (MinimizeIfNeeded used to enumerate PER PID:
            // nine clients meant nine full desktop walks every two seconds)
            List<WinInfo> wins = null;
            if (Store.Settings.MaxAltsMinimize)
            {
                try { using (new DpiScope()) wins = WindowLayout.FindRobloxWindows(); }
                catch (Exception) { wins = null; }
            }

            foreach (int pid in Launcher.RobloxPids())
            {
                bool isActive = pid == active;
                if (isActive)
                {
                    SetPriority(pid, ProcessPriorityClass.Normal);
                    SetEfficiency(pid, false);
                    continue;
                }
                if (Store.Settings.MaxAltsIdle)
                {
                    SetPriority(pid, ProcessPriorityClass.Idle);
                    SetEfficiency(pid, true);
                }
                if (wins != null) MinimizeIfNeeded(pid, wins);

            }
            if (Store.Settings.MaxAltsTrim) TrimUnderPressure(active);
        }

        // Puts every Roblox client back to normal (called when the switch is turned off, or at shutdown).
        static void TrimUnderPressure(int activePid)
        {
            DateTime now = DateTime.UtcNow;
            int load;
            long total, available;
            if (!MemClean.Status(out load, out total, out available) || available > Math.Max(512L << 20, total / 16))
            {
                pressureSince = DateTime.MinValue;
                return;
            }
            if (pressureSince == DateTime.MinValue) pressureSince = now;
            if (faultSample != null && faultSample.IsCompleted)
            {
                paging = faultSample.Status == TaskStatus.RanToCompletion ? faultSample.Result : -1;
                faultSample = null;
            }
            if (faultSample == null && now >= nextFaultSample)
            {
                faultSample = Task.Run((Func<double>)CapProber.ReadFaults);
                nextFaultSample = now.AddSeconds(8);
            }
            UsageSample recent;
            if (trimmedPid != 0 && (paging > Math.Max(50, pagingBeforeTrim * 2) ||
                (UsageMonitor.Samples.TryGetValue(trimmedPid, out recent) && recent.Ram >= priorResident * 0.90)))
            {
                nextTrim = now.AddMinutes(3);
                trimmedPid = 0;
            }
            if ((now - pressureSince).TotalSeconds < 20 || now < nextTrim || paging < 0 || paging > 50) return;
            Instance candidate = Launcher.Instances.Where(i => !i.UserClosed && i.Pid != activePid &&
                    (DateTime.Now - i.Started).TotalMinutes >= 2 && UsageMonitor.Samples.ContainsKey(i.Pid))
                .OrderByDescending(i => UsageMonitor.Samples[i.Pid].Ram).FirstOrDefault();
            if (candidate == null) return;
            priorResident = UsageMonitor.Samples[candidate.Pid].Ram;
            if (priorResident < (256L << 20)) return;
            TrimWorkingSet(candidate.Pid);
            trimmedPid = candidate.Pid;
            pagingBeforeTrim = paging;
            nextTrim = now.AddSeconds(60);
        }

        public static void Reset()
        {
            foreach (int pid in Launcher.RobloxPids())
            {
                SetPriority(pid, ProcessPriorityClass.Normal);
                SetEfficiency(pid, false);
            }
        }

        // The process id of the Roblox window that currently has the keyboard focus, or -1 if the
        // foreground window is not a Roblox client (then every client counts as a background one).
        public static int ActiveRobloxPid()
        {
            IntPtr fg = Native.GetForegroundWindow();
            if (fg == IntPtr.Zero) return -1;
            uint pid;
            Native.GetWindowThreadProcessId(fg, out pid);
            foreach (int p in Launcher.RobloxPids())
                if (p == (int)pid) return p;
            return -1;
        }

        static void SetPriority(int pid, ProcessPriorityClass pc)
        {
            try
            {
                using (Process p = Process.GetProcessById(pid))
                    if (p.PriorityClass != pc) p.PriorityClass = pc;
            }
            catch (Exception) { }   // Roblox can protect its process; then we simply leave it alone
        }

        static void SetEfficiency(int pid, bool on)
        {
            IntPtr h = Native.OpenProcess(PROCESS_SET_INFORMATION, false, pid);
            if (h == IntPtr.Zero) return;
            try
            {
                PROCESS_POWER_THROTTLING_STATE s = new PROCESS_POWER_THROTTLING_STATE();
                s.Version = 1;
                s.ControlMask = EXECUTION_SPEED;
                s.StateMask = on ? EXECUTION_SPEED : 0;
                SetProcessInformation(h, ProcessPowerThrottling, ref s, Marshal.SizeOf(typeof(PROCESS_POWER_THROTTLING_STATE)));
            }
            catch (Exception) { }
            finally { Native.CloseHandle(h); }
        }

        static void TrimWorkingSet(int pid)
        {
            IntPtr h = Native.OpenProcess(PROCESS_SET_QUOTA, false, pid);
            if (h == IntPtr.Zero) return;
            try { EmptyWorkingSet(h); }
            catch (Exception) { }
            finally { Native.CloseHandle(h); }
        }

        static void MinimizeIfNeeded(int pid, List<WinInfo> wins)
        {
            foreach (WinInfo w in wins)
                if (w.Pid == pid && w.HasWindow && !w.Minimized) { WindowLayout.Minimize(w.Hwnd); return; }
        }

        [StructLayout(LayoutKind.Sequential)]
        struct PROCESS_POWER_THROTTLING_STATE
        {
            public uint Version;
            public uint ControlMask;
            public uint StateMask;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool SetProcessInformation(IntPtr hProcess, int infoClass, ref PROCESS_POWER_THROTTLING_STATE info, int size);

        [DllImport("psapi.dll")]
        static extern bool EmptyWorkingSet(IntPtr process);
    }
}
