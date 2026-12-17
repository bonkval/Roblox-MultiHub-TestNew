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

        readonly Dictionary<IntPtr, Rectangle> tileRestore = new Dictionary<IntPtr, Rectangle>();

        void TileVisibleSessions()
        {
            using (new DpiScope())
            {
                if (tileRestore.Count > 0)
                {
                    foreach (var saved in tileRestore)
                        if (Native.IsWindow(saved.Key) && !Native.IsIconic(saved.Key))
                            SetSessionRectangle(saved.Key, saved.Value);
                    tileRestore.Clear();
                    return;
                }
                CaptureLayoutUndo();
                string group = sessionGroups.SelectedIndex > 0 ? sessionGroups.SelectedItem as string : null;
                var tracked = new HashSet<int>(Launcher.Instances.Where(i => group == null || i.Account.Group == group).Select(i => i.Pid));
                Rectangle work = Screen.FromHandle(Handle).WorkingArea;
                int width = Math.Min(248, work.Width), height = Math.Min(150, work.Height);
                int cols = Math.Max(1, work.Width / width), rows = Math.Max(1, work.Height / height);
                int index = 0;
                foreach (WinInfo window in WindowLayout.FindRobloxWindows())
                {
                    if (index >= cols * rows) break;
                    if (!window.HasWindow || window.Minimized || !tracked.Contains(window.Pid)) continue;
                    var target = new Rectangle(work.Left + (index % cols) * width,
                        work.Bottom - (index / cols + 1) * height, width, height);
                    if (SetSessionRectangle(window.Hwnd, target))
                    {
                        tileRestore[window.Hwnd] = window.Rect;
                        index++;
                    }
                }
                if (index > 0) AddLog("Tiled " + index + " clients. Press Tiny tiles again to restore their previous positions.");
            }
        }

        static bool SetSessionRectangle(IntPtr handle, Rectangle rectangle)
        {
            return Native.SetWindowPos(handle, IntPtr.Zero, rectangle.X, rectangle.Y, rectangle.Width, rectangle.Height,
                Native.SWP_NOACTIVATE | Native.SWP_NOZORDER | Native.SWP_NOSENDCHANGING);
        }

        sealed class ClosedSession
        {
            public LaunchSpec Destination;
            public Rectangle? Placement;
        }

        readonly Dictionary<string, ClosedSession> closedSessions = new Dictionary<string, ClosedSession>();

        void CloseForLater(Account account)
        {
            Instance instance = SessionInstance(account);
            if (instance == null || instance.Spec == null) return;
            if (GlassPrompt.Show(this, "Close " + AppState.Name(account) + " and leave its Roblox session? You can try to rejoin later.",
                "Close for later", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
            SaveClosedSession(account, instance);
            StopAccount(account);
            RefreshSessions();
        }

        void SaveClosedSession(Account account, Instance instance)
        {
            var session = new ClosedSession { Destination = instance.Spec.Copy() };
            using (new DpiScope())
            {
                WinInfo window = WindowLayout.FindRobloxWindows().FirstOrDefault(w => w.Pid == instance.Pid && w.HasWindow && !w.Minimized);
                if (window != null)
                {
                    Rectangle beforeTile;
                    session.Placement = tileRestore.TryGetValue(window.Hwnd, out beforeTile) ? beforeTile : window.Rect;
                }
            }
            closedSessions[account.Id] = session;
            SaveRecovery();
        }

        void RestartSession(Account account)
        {
            Instance instance = SessionInstance(account);
            if (launching || instance == null || instance.Spec == null) return;
            if (GlassPrompt.Show(this, "Leave and try to rejoin " + AppState.Name(account) + "'s current destination?",
                "Restart session", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
            SaveClosedSession(account, instance);
            StopAccount(account);
            RejoinClosed(account);
        }

        async void RejoinClosed(Account account)
        {
            if (launching || SessionInstance(account) != null) return;
            ClosedSession session;
            if (!closedSessions.TryGetValue(account.Id, out session)) return;
            SetLaunching(true);
            try
            {
                await RunLaunch(new List<Account> { account }, session.Destination, false);
                Instance relaunched = SessionInstance(account);
                if (relaunched != null)
                {
                    using (new DpiScope())
                    {
                        WinInfo window = WindowLayout.FindRobloxWindows().FirstOrDefault(w => w.Pid == relaunched.Pid && w.HasWindow);
                        if (window != null && session.Placement.HasValue)
                            SetSessionRectangle(window.Hwnd, FitSavedRectangle(session.Placement.Value, WindowLayout.GetMonitors()));
                    }
                    closedSessions.Remove(account.Id);
                    SaveRecovery();
                }
                RefreshSessions();
            }
            catch (Exception ex) { Log.Error("Rejoin session", ex); AddLog("Could not rejoin the saved destination."); }
            finally { SetLaunching(false); }
        }

        void ToggleBackgroundProfile(Account account)
        {
            if (Store.Settings.BackgroundSessionIds == null) Store.Settings.BackgroundSessionIds = new List<string>();
            List<string> selected = Store.Settings.BackgroundSessionIds;
            if (!selected.Remove(account.Id)) selected.Add(account.Id);
            Store.SaveSettings();
        }

        void ApplySessionBackgroundProfiles()
        {
            List<string> selected = Store.Settings.BackgroundSessionIds;
            if (selected == null || selected.Count == 0) return;
            int foreground = MaxAlts.ActiveRobloxPid();
            var pids = new HashSet<int>(Launcher.Instances.Where(i => !i.UserClosed && i.Pid != foreground &&
                (DateTime.Now - i.Started).TotalSeconds >= 20 && selected.Contains(i.Account.Id)).Select(i => i.Pid));
            if (pids.Count > 0) ParkWindows(WindowLayout.FindRobloxWindows().Where(w => pids.Contains(w.Pid)));
        }

        void EditGameProfile(Account account)
        {
            Instance instance = SessionInstance(account);
            LaunchSpec destination = instance == null ? SavedSpec(account) : instance.Spec;
            if (destination == null || destination.PlaceId <= 0) { AddLog("Set or launch a game for this account first."); return; }
            GamePerformanceProfile existing = GamePerformanceProfile.Find(destination.PlaceId);
            using (var dialog = new Form { Text = "Performance for place " + destination.PlaceId,
                ClientSize = new Size(420, 230), StartPosition = FormStartPosition.CenterParent })
            {
                var body = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown,
                    WrapContents = false, Padding = new Padding(10) };
                var fps = Ui.Num(0, 1000, existing == null ? 0 : existing.LaunchFps, 110);
                var ram = Ui.Num(0, 32768, existing == null ? 0 : existing.AvailableRamMb, 110);
                var graphics = Ui.Chk("Use current Performance graphics settings", existing != null && existing.Graphics != null, null);
                body.Controls.Add(Ui.Lbl("Launch FPS (0 uses the existing account or global cap)", ""));
                body.Controls.Add(fps);
                body.Controls.Add(Ui.Lbl("RAM available before launch, MB (0 uses the default gate)", ""));
                body.Controls.Add(ram);
                body.Controls.Add(graphics);
                UsageSample measured;
                if (instance != null && UsageMonitor.Samples.TryGetValue(instance.Pid, out measured))
                    body.Controls.Add(Ui.Lbl("This session: " + (measured.Ram / 1048576) + " MB resident RAM", "muted"));
                body.Controls.Add(Ui.Btn("Save", 80, delegate { dialog.DialogResult = DialogResult.OK; }, "primary"));
                dialog.Controls.Add(body);
                Theme.Apply(dialog);
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                if (Store.Settings.GameProfiles == null) Store.Settings.GameProfiles = new List<GamePerformanceProfile>();
                if (existing != null) Store.Settings.GameProfiles.Remove(existing);
                if (fps.Value != 0 || ram.Value != 0 || graphics.Checked)
                    Store.Settings.GameProfiles.Add(new GamePerformanceProfile { PlaceId = destination.PlaceId,
                        LaunchFps = (int)fps.Value, AvailableRamMb = (int)ram.Value, Graphics = graphics.Checked ?
                        (existing != null && existing.Graphics != null ? existing.Graphics :
                        Json.From<GfxSettings>(Json.To(Store.Settings.Gfx))) : null });
                Store.SaveSettings();
            }
        }

        void BuildSessionWindowMenu()
        {
            var menu = new ContextMenuStrip();
            ToolStripMenuItem close = (ToolStripMenuItem)Ui.Item("Close for later", delegate { WithSession(CloseForLater); });
            ToolStripMenuItem rejoin = (ToolStripMenuItem)Ui.Item("Rejoin saved destination", delegate { WithSession(RejoinClosed); });
            menu.Items.Add(close);
            menu.Items.Add(rejoin);
            var restart = (ToolStripMenuItem)Ui.Item("Restart client", delegate { WithSession(RestartSession); });
            menu.Items.Add(restart);
            var background = (ToolStripMenuItem)Ui.Item("Minimize when in background", delegate { WithSession(ToggleBackgroundProfile); });
            menu.Items.Add(background);
            menu.Items.Add(Ui.Item("Calibrate chat toggle...", delegate { WithSession(CalibrateChat); }));
            menu.Items.Add(Ui.Item("Locate window", delegate { WithSession(LocateSession); }));
            menu.Items.Add(Ui.Item("Game performance profile...", delegate { WithSession(EditGameProfile); }));
            menu.Opening += delegate(object sender, System.ComponentModel.CancelEventArgs e)
            {
                close.Enabled = rejoin.Enabled = background.Enabled = restart.Enabled = false;
                WithSession(delegate(Account account)
                {
                    background.Enabled = true;
                    background.Checked = Store.Settings.BackgroundSessionIds != null && Store.Settings.BackgroundSessionIds.Contains(account.Id);
                    bool running = SessionInstance(account) != null;
                    close.Enabled = running;
                    restart.Enabled = running && !launching;
                    rejoin.Enabled = !running && closedSessions.ContainsKey(account.Id);
                });
                e.Cancel = !background.Enabled;
            };
            sessionRows.ContextMenuStrip = menu;
            sessionRows.Disposed += delegate { menu.Dispose(); };
            sessionRows.MouseDown += delegate(object sender, MouseEventArgs e)
            {
                if (e.Button != MouseButtons.Right) return;
                ListViewItem row = sessionRows.GetItemAt(e.X, e.Y);
                if (row != null) row.Selected = true;
            };
        }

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
