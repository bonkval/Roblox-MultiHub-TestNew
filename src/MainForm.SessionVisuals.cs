using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace RobloxMultiHub
{
    partial class MainForm
    {
        static FlowLayoutPanel SessionToolbar(DockStyle dock)
        {
            var bar = new FlowLayoutPanel { Dock = dock, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
                WrapContents = true, Padding = new Padding(3, 7, 3, 7), Tag = "card" };
            return bar;
        }

        void FitSessionColumns()
        {
            if (sessionRows == null || sessionRows.Columns.Count != 7) return;
            int width = Math.Max(100, sessionRows.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - 3);
            bool compact = sessionCompact.Checked;
            int cpu = compact || width < 560 ? 0 : 62;
            int uptime = width < 500 ? 0 : 76;
            int ram = width < 350 ? 0 : 76;
            int idle = width < 420 ? 0 : 83;
            int state = Math.Min(125, Math.Max(75, width / 6));
            int flexible = Math.Max(1, width - cpu - uptime - ram - idle - state);
            int name = Math.Min(217, Math.Max(1, flexible * 45 / 100));
            int[] sizes = { name, Math.Max(1, flexible - name), state, cpu, ram, uptime, idle };
            for (int index = 0; index < sizes.Length; index++)
                if (sessionRows.Columns[index].Width != sizes[index]) sessionRows.Columns[index].Width = sizes[index];
        }
    }

    sealed class SessionEmptyState : BufferedPanel
    {
        bool noAccounts;

        internal void SetState(bool empty, bool hasNoAccounts)
        {
            if (Visible != empty) Visible = empty;
            if (noAccounts != hasNoAccounts) { noAccounts = hasNoAccounts; Invalidate(); }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var graphics = e.Graphics;
            graphics.Clear(Theme.Panel);
            int row = Math.Max(27, Theme.Base.Height + 9);
            using (var alt = new SolidBrush(Tint.Mix(Theme.Panel, Theme.Panel2, 0.44f)))
                for (int y = row; y < Height; y += row * 2) graphics.FillRectangle(alt, 0, y, Width, row);
            if (Height < 85 || Width < 120) return;

            int center = Width / 2;
            int top = Math.Max(12, Height / 2 - 58);
            var icon = new Rectangle(center - 24, top, 48, 41);
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath tile = Shapes.Round(icon, 9))
            using (var fill = new SolidBrush(Theme.Panel2))
            using (var edge = new Pen(Theme.Border))
            {
                graphics.FillPath(fill, tile);
                graphics.DrawPath(edge, tile);
            }
            TextRenderer.DrawText(graphics, "", Theme.IconFont, icon, Theme.Muted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            TextRenderer.DrawText(graphics, noAccounts ? "No accounts yet" : "No matching sessions", Theme.Bold,
                new Rectangle(8, top + 50, Width - 16, 23), Theme.Text, TextFormatFlags.HorizontalCenter);
            TextRenderer.DrawText(graphics, noAccounts ? "Add an account from Accounts to get started." : "Change the search or group filter.",
                Theme.Small, new Rectangle(12, top + 76, Width - 24, 45), Theme.Muted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.WordBreak);
        }
    }
}
