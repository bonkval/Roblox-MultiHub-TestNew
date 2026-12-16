using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;

namespace RobloxMultiHub
{
    partial class MainForm
    {
        readonly Dictionary<int, IntPtr> parkedWindows = new Dictionary<int, IntPtr>();

        void ParkSession(Account account)
        {
            Instance instance = SessionInstance(account);
            if (instance == null) return;
            ParkWindows(WindowLayout.FindRobloxWindows().Where(window => window.Pid == instance.Pid));
            RefreshSessions();
        }

        void ParkGroup()
        {
            string group = sessionGroups.SelectedIndex > 0 ? sessionGroups.SelectedItem as string : null;
            if (group == null) { AddLog("Choose a group before parking its clients."); return; }
            var pids = new HashSet<int>(Launcher.Instances.Where(i => i.Account.Group == group && !i.UserClosed).Select(i => i.Pid));
            ParkWindows(WindowLayout.FindRobloxWindows().Where(window => pids.Contains(window.Pid)));
            RefreshSessions();
        }

        void ParkWindows(IEnumerable<WinInfo> windows)
        {
            foreach (WinInfo window in windows)
            {
                if (!window.HasWindow || window.Minimized) continue;
                Native.ShowWindow(window.Hwnd, Native.SW_MINIMIZE);
                if (Native.IsIconic(window.Hwnd)) parkedWindows[window.Pid] = window.Hwnd;
            }
        }

        bool IsSessionParked(Instance instance)
        {
            IntPtr handle;
            return parkedWindows.TryGetValue(instance.Pid, out handle) && Native.IsWindow(handle) && Native.IsIconic(handle);
        }

        void PruneParkedWindows()
        {
            foreach (int pid in parkedWindows.Keys.Where(pid => !Native.IsWindow(parkedWindows[pid]) ||
                !Launcher.Instances.Any(i => i.Pid == pid && Launcher.IsAlive(i.Pid))).ToArray())
                parkedWindows.Remove(pid);
        }
    }
}
