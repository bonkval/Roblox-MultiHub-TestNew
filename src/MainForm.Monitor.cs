using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace RobloxMultiHub
{
    public partial class MainForm
    {
        FlowLayoutPanel monitorHost;
        Label lblMonitorEmpty;
        readonly Dictionary<int, MonitorCard> monCards = new Dictionary<int, MonitorCard>();

        void BuildMonitorPage()
        {
            Panel page = NewPage("Monitor");

            var heading = new Panel { Dock = DockStyle.Top, Padding = new Padding(24, 18, 24, 8), Tag = "card" };
            Label title = new EditorialTitle(Lang.T("Monitor")) { Height = 75, AutoSize = false };
            title.Dock = DockStyle.Top;
            Label summary = Ui.Lbl("Live previews and resource usage for your Roblox clients.", "muted");
            summary.AutoSize = false;
            summary.Padding = new Padding(0, 4, 0, 0);
            summary.Dock = DockStyle.Fill;
            heading.Controls.Add(summary);
            heading.Controls.Add(title);
            heading.SizeChanged += delegate
            {
                int textWidth = Math.Max(100, heading.ClientSize.Width - heading.Padding.Horizontal);
                int lines = TextRenderer.MeasureText(summary.Text, summary.Font, new Size(textWidth, 1000), TextFormatFlags.WordBreak).Height;
                int height = heading.Padding.Vertical + title.Height + lines + 9;
                if (heading.Height != height) heading.Height = height;
            };
            heading.Height = 78;

            lblMonitorEmpty = Ui.Lbl("Launch an account to see its window and resource usage here.", "muted");
            lblMonitorEmpty.AutoSize = false;
            lblMonitorEmpty.TextAlign = ContentAlignment.MiddleCenter;
            lblMonitorEmpty.Dock = DockStyle.Fill;
            lblMonitorEmpty.Padding = new Padding(24);

            monitorHost = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoScroll = true,
                Padding = new Padding(16, 4, 16, 8), Tag = "card" };
            monitorHost.SizeChanged += delegate { FitMonitorCards(); };
            var content = new Panel { Dock = DockStyle.Fill, Tag = "card" };
            content.Controls.Add(monitorHost);
            content.Controls.Add(lblMonitorEmpty);
            page.Controls.Add(content);
            page.Controls.Add(heading);
        }

        void FitMonitorCards()
        {
            int width = Math.Min(336, Math.Max(200, monitorHost.ClientSize.Width - monitorHost.Padding.Horizontal -
                SystemInformation.VerticalScrollBarWidth - 20));
            foreach (MonitorCard card in monCards.Values)
                if (card.Width != width) card.Width = width;
        }

        void RefreshMonitor()
        {
            if (monitorHost == null) return;
            List<WinInfo> wins = WindowLayout.FindRobloxWindows();
            HashSet<int> seen = new HashSet<int>();

            int activePid = MaxAlts.ActiveRobloxPid();
            int previewsRemaining = 8;
            Rectangle viewport = monitorHost.ClientRectangle;
            monitorHost.SuspendLayout();
            foreach (WinInfo w in wins)
            {
                seen.Add(w.Pid);
                MonitorCard card;
                if (!monCards.TryGetValue(w.Pid, out card))
                {
                    card = new MonitorCard(FocusCard, MinimizeCard, CloseCard);
                    card.Pid = w.Pid;
                    monCards[w.Pid] = card;
                    monitorHost.Controls.Add(card);
                    // new cards grow into place; the flow panel pushes the others down smoothly
                    int full = card.Height;
                    card.Height = 24;
                    Anim.Go("moncard" + w.Pid, 200, delegate(float e)
                    {
                        card.Height = 24 + (int)((full - 24) * e);
                    }, delegate { card.Height = full; });
                }
                UsageSample s;
                UsageMonitor.Samples.TryGetValue(w.Pid, out s);
                List<double> cpuH, ramH;
                UsageMonitor.CpuHist.TryGetValue(w.Pid, out cpuH);
                UsageMonitor.RamHist.TryGetValue(w.Pid, out ramH);
                bool preview = previewsRemaining > 0 && monitorHost.Visible && card.Bounds.IntersectsWith(viewport);
                if (preview) previewsRemaining--;
                card.Update(w, s, cpuH, ramH, w.Pid == activePid, Store.Settings.MaxAlts, preview);
            }

            // drop cards whose process is gone
            foreach (int pid in new List<int>(monCards.Keys))
            {
                if (seen.Contains(pid)) continue;
                MonitorCard card = monCards[pid];
                monitorHost.Controls.Remove(card);
                card.Dispose();
                monCards.Remove(pid);
            }
            FitMonitorCards();
            monitorHost.ResumeLayout();
            lblMonitorEmpty.Visible = monCards.Count == 0;
            if (lblMonitorEmpty.Visible) lblMonitorEmpty.BringToFront();
        }

        void ClearMonitorPreviews()
        {
            foreach (MonitorCard card in monCards.Values) card.ClearPreview();
        }

        void FocusCard(MonitorCard c) { WindowLayout.Focus(c.Hwnd); }
        void MinimizeCard(MonitorCard c) { WindowLayout.Minimize(c.Hwnd); }

        void CloseCard(MonitorCard c)
        {
            Instance inst = Launcher.FindInstance(c.Pid);
            if (inst != null) { inst.UserClosed = true; Launcher.Instances.Remove(inst); }
            Launcher.KillPid(c.Pid);
            AddLog("Closed Roblox window (PID " + c.Pid + ") from the Monitor.");
            RefreshMonitor();
            UpdateStatusCells();
        }
    }

    // One live card on the Monitor page: name, a best-effort preview, CPU and memory sparklines and controls.
    public class MonitorCard : RoundPanel
    {
        public int Pid;
        public IntPtr Hwnd;

        readonly Label name = Ui.Lbl("", "cardname");
        readonly Label status = Ui.Lbl("", "muted");
        readonly PictureBox thumb = new PictureBox();
        readonly Label cpuLbl = Ui.Lbl("", "");
        readonly Label ramLbl = Ui.Lbl("", "");
        readonly Label upLbl = Ui.Lbl("", "muted");
        readonly Sparkline cpuSpark = new Sparkline();
        readonly Sparkline ramSpark = new Sparkline();
        readonly RoundButton bFocus, bMin, bClose;
        DateTime lastShot = DateTime.MinValue;

        public MonitorCard(Action<MonitorCard> onFocus, Action<MonitorCard> onMin, Action<MonitorCard> onClose)
        {
            Tag = "card2";
            Size = new Size(336, 236);
            Margin = new Padding(8);
            BackColor = Theme.Panel2;

            name.Font = Theme.CardName;
            name.Location = new Point(14, 10);
            name.AutoSize = true;
            Controls.Add(name);

            status.Location = new Point(14, 32);
            status.AutoSize = false;
            status.Size = new Size(308, 18);
            Controls.Add(status);

            thumb.Location = new Point(15, 52);
            thumb.Size = new Size(306, 96);
            thumb.BackColor = Theme.Bg;
            thumb.SizeMode = PictureBoxSizeMode.Normal;
            Controls.Add(thumb);

            cpuLbl.Location = new Point(14, 154);
            cpuLbl.AutoSize = false;
            cpuLbl.Size = new Size(120, 18);
            Controls.Add(cpuLbl);
            cpuSpark.Location = new Point(150, 153);
            cpuSpark.Size = new Size(170, 18);
            cpuSpark.BackColor = Theme.Panel2;
            cpuSpark.LineColor = Theme.Info;
            Controls.Add(cpuSpark);

            ramLbl.Location = new Point(14, 178);
            ramLbl.AutoSize = false;
            ramLbl.Size = new Size(120, 18);
            Controls.Add(ramLbl);
            ramSpark.Location = new Point(150, 177);
            ramSpark.Size = new Size(170, 18);
            ramSpark.BackColor = Theme.Panel2;
            ramSpark.LineColor = Theme.Purple;
            Controls.Add(ramSpark);

            upLbl.Location = new Point(14, 206);
            upLbl.AutoSize = false;
            upLbl.Size = new Size(110, 22);
            Controls.Add(upLbl);

            bFocus = Ui.Btn(Lang.T("Focus"), 66, delegate { onFocus(this); }, "");
            bMin = Ui.Btn(Lang.T("Min"), 54, delegate { onMin(this); }, "");
            bClose = Ui.Btn(Lang.T("Close"), 64, delegate { onClose(this); }, "danger");
            bFocus.Height = 24; bMin.Height = 24; bClose.Height = 24;
            bFocus.Location = new Point(132, 206);
            bMin.Location = new Point(202, 206);
            bClose.Location = new Point(260, 206);
            Controls.Add(bFocus); Controls.Add(bMin); Controls.Add(bClose);
        }

        public void Update(WinInfo w, UsageSample s, List<double> cpuH, List<double> ramH, bool active, bool maxAlts, bool preview)
        {
            Hwnd = w.Hwnd;
            string nm = string.IsNullOrEmpty(w.Account) ? ("PID " + w.Pid) : w.Account;
            name.Text = nm + (active && maxAlts ? "   ▶ playing" : "");
            name.ForeColor = Theme.Text;

            string st;
            if (!w.HasWindow) st = "starting / no window yet";
            else if (w.Minimized) st = "minimized";
            else st = Util.Short(string.IsNullOrEmpty(w.Title) ? "running" : w.Title, 46);
            if (maxAlts && !active && w.HasWindow) st += "  • throttled";
            status.Text = st;
            status.ForeColor = active && maxAlts ? Theme.Good : Theme.Muted;

            if (s != null)
            {
                cpuLbl.Text = "CPU  " + (UsageMonitor.CpuAvailable ? s.Cpu.ToString("0.0") + "%" : "n/a");
                ramLbl.Text = "RAM  " + Util.FormatBytes(s.Ram);
            }
            else { cpuLbl.Text = "CPU  -"; ramLbl.Text = "RAM  -"; }
            cpuLbl.ForeColor = Theme.Text;
            ramLbl.ForeColor = Theme.Text;
            cpuSpark.SetData(cpuH, 0);
            ramSpark.SetData(ramH, 0);

            Instance inst = Launcher.FindInstance(w.Pid);
            upLbl.Text = inst != null ? "up " + Fmt(DateTime.Now - inst.Started) : "";

            // refresh the preview at most every 3 s (PrintWindow is not free)
            if (!preview || w.Minimized || !w.HasWindow) ClearPreview();
            else if ((DateTime.UtcNow - lastShot).TotalSeconds >= 3)
            {
                lastShot = DateTime.UtcNow;
                Bitmap bmp = Thumb.Capture(w.Hwnd, thumb.Width, thumb.Height);
                Image old = thumb.Image;
                thumb.Image = bmp;              // may be null (GPU window came back black) - placeholder shows
                if (old != null) old.Dispose();
            }
        }

        public void ClearPreview()
        {
            Image previous = thumb.Image;
            if (previous == null) return;
            thumb.Image = null;
            previous.Dispose();
            lastShot = DateTime.MinValue;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) ClearPreview();
            base.Dispose(disposing);
        }

        static string Fmt(TimeSpan t)
        {
            if (t.TotalHours >= 1) return ((int)t.TotalHours) + "h " + t.Minutes + "m";
            if (t.TotalMinutes >= 1) return t.Minutes + "m " + t.Seconds + "s";
            return t.Seconds + "s";
        }
    }
}
