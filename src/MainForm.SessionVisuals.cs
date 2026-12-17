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
            bool needsScrollbar = sessionRows.Items.Count * 37 + 28 >= sessionRows.ClientSize.Height;
            int reserve = needsScrollbar ? SystemInformation.VerticalScrollBarWidth : 0;
            int width = Math.Max(100, sessionRows.Width - reserve);
            bool compact = sessionCompact.Checked;
            double[] weights = { .24, .28, .14, .07, .09, .09, .09 };
            if (compact || width < 625) weights[3] = 0;
            if (width < 490) weights[5] = 0;
            if (width < 420) weights[6] = 0;
            if (width < 350) weights[4] = 0;
            double total = 0;
            foreach (double weight in weights) total += weight;
            var sizes = new int[weights.Length];
            int remainder = width;
            for (int i = 0; i < weights.Length; i++)
            {
                sizes[i] = (int)(width * weights[i] / total);
                remainder -= sizes[i];
            }
            sizes[1] += remainder;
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
            if (Height < 85 || Width < 120) return;

            int center = Width / 2;
            int top = Math.Max(12, Height / 2 - 58);
            var icon = new Rectangle(center - 24, top, 48, 41);
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath tile = Shapes.Round(icon, 13))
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
