using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace RobloxMultiHub
{
    partial class MainForm
    {
        sealed class LayoutPosition
        {
            public WinInfo Window;
            public bool Borderless;
            public Rectangle VisibleRectangle;
        }

        List<LayoutPosition> undoPositions;

        void CaptureLayoutUndo()
        {
            using (new DpiScope())
                undoPositions = WindowLayout.FindRobloxWindows().Where(w => w.HasWindow).Select(w =>
                    new LayoutPosition { Window = w, Borderless = WindowLayout.IsBorderless(w.Hwnd), VisibleRectangle = WindowLayout.VisibleRect(w.Hwnd) }).ToList();
        }

        void UndoLayout()
        {
            if (undoPositions == null || undoPositions.Count == 0)
            {
                AddLog("There is no layout change to undo.");
                return;
            }
            List<LayoutPosition> previous = undoPositions;
            undoPositions = null;
            tileRestore.Clear();
            using (new DpiScope())
            {
                var current = WindowLayout.FindRobloxWindows().Where(w => w.HasWindow).ToDictionary(w => w.Hwnd);
                List<MonitorDesc> monitors = WindowLayout.GetMonitors();
                foreach (LayoutPosition saved in previous)
                {
                    WinInfo window;
                    if (!current.TryGetValue(saved.Window.Hwnd, out window) || window.Pid != saved.Window.Pid) continue;
                    if (saved.Window.Minimized) { WindowLayout.Minimize(window.Hwnd); continue; }
                    var layout = new LayoutSettings { Borderless = saved.Borderless, AlwaysOnTop = Store.Settings.Layout.AlwaysOnTop };
                    WindowLayout.Place(window, FitSavedRectangle(saved.VisibleRectangle, monitors), layout, false);
                }
            }
            RefreshWindowList();
            RefreshSessions();
            AddLog("Restored the previous window layout.");
        }

        void LocateSession(Account account)
        {
            Instance instance = SessionInstance(account);
            if (instance == null) return;
            using (new DpiScope())
            {
                WinInfo window = WindowLayout.FindRobloxWindows().FirstOrDefault(w => w.Pid == instance.Pid && w.HasWindow && !w.Minimized);
                if (window == null) { AddLog("Restore the client before locating its window."); return; }
                var outline = new WindowOutline(window.Rect);
                var timer = new System.Windows.Forms.Timer { Interval = 1100 };
                timer.Tick += delegate { timer.Dispose(); outline.Dispose(); };
                outline.Show();
                timer.Start();
            }
        }
    }

    sealed class WindowOutline : Form
    {
        internal WindowOutline(Rectangle target)
        {
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            TopMost = true;
            Bounds = target;
            BackColor = Color.FromArgb(141, 77, 207);
            var border = new Region(new Rectangle(Point.Empty, target.Size));
            if (target.Width > 12 && target.Height > 12)
                border.Exclude(new Rectangle(5, 5, target.Width - 10, target.Height - 10));
            Region = border;
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams parameters = base.CreateParams;
                parameters.ExStyle |= 0x08000000 | 0x00000080 | 0x00000020; // NOACTIVATE, TOOLWINDOW, TRANSPARENT
                return parameters;
            }
        }

        protected override void WndProc(ref Message message)
        {
            if (message.Msg == 0x0084) { message.Result = (IntPtr)(-1); return; } // HTTRANSPARENT
            base.WndProc(ref message);
        }
    }
}
