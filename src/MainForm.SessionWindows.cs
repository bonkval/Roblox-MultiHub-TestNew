using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace RobloxMultiHub
{
    partial class MainForm
    {
        readonly Dictionary<int, IntPtr> parkedWindows = new Dictionary<int, IntPtr>();

        void PeekSession(Account account)
        {
            Instance instance = SessionInstance(account);
            if (instance == null) return;
            WinInfo window = WindowLayout.FindRobloxWindows().FirstOrDefault(w => w.Pid == instance.Pid && w.HasWindow);
            if (window == null || window.Minimized)
            {
                AddLog("Restore " + AppState.Name(account) + " before capturing a snapshot.");
                return;
            }
            using (Bitmap image = Thumb.Capture(window.Hwnd, 640, 360))
            {
                if (image == null) { AddLog("No preview was available for " + AppState.Name(account) + "."); return; }
                using (var dialog = new Form
                {
                    Text = AppState.Name(account) + " - " + DateTime.Now.ToString("HH:mm:ss"),
                    StartPosition = FormStartPosition.CenterParent,
                    ClientSize = new Size(640, 360)
                })
                {
                    dialog.Controls.Add(new PictureBox { Image = image, Dock = DockStyle.Fill, SizeMode = PictureBoxSizeMode.Zoom });
                    Theme.Apply(dialog);
                    dialog.ShowDialog(this);
                }
            }
        }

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
