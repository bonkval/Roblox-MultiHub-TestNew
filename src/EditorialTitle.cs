using System;
using System.Drawing;
using System.Windows.Forms;

namespace RobloxMultiHub
{
    // The portfolio's heading reveal is drawn inside the label. The page and its controls stay put.
    sealed class EditorialTitle : Label
    {
        float reveal = 1;

        internal EditorialTitle(string title)
        {
            Text = title;
            AccessibleName = title;
            Font = Theme.Editorial;
            UseMnemonic = false;
            AutoSize = true;
            ForeColor = Theme.Text;
            BackColor = Color.Transparent;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        internal static void RevealIn(Control owner)
        {
            foreach (Control child in owner.Controls)
            {
                EditorialTitle heading = child as EditorialTitle;
                if (heading == null) { RevealIn(child); continue; }
                if (!SystemInformation.IsMenuAnimationEnabled) continue;
                heading.reveal = 0;
                Anim.Go(heading, 325, delegate(float progress)
                {
                    if (heading.IsDisposed) return;
                    heading.reveal = progress;
                    heading.Invalidate();
                }, null);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (RightToLeft == RightToLeft.Yes)
            {
                TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, Theme.Text,
                    TextFormatFlags.NoPrefix | TextFormatFlags.RightToLeft | TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
                return;
            }
            Graphics graphics = e.Graphics;
            graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            float left = 1f;
            float top = Math.Max(0, (Height - Font.GetHeight(graphics)) / 2);
            var elements = System.Globalization.StringInfo.GetTextElementEnumerator(Text);
            using (var format = (StringFormat)StringFormat.GenericTypographic.Clone())
            {
                format.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces;
                while (elements.MoveNext())
                {
                    string letter = elements.GetTextElement();
                    float delay = Math.Min(.55f, elements.ElementIndex * .018f);
                    float motion = Math.Max(0, Math.Min(1, (reveal - delay) / (1 - delay)));
                    if (motion > 0)
                    {
                        using (var ink = new SolidBrush(Color.FromArgb((int)(255 * motion), Theme.Text)))
                            graphics.DrawString(letter, Font, ink, left, top + 17 * (1 - motion), format);
                    }
                    float width = graphics.MeasureString(letter, Font, int.MaxValue, format).Width;
                    left += Math.Max(1, width - Font.SizeInPoints * .055f);
                }
            }
        }
    }

    sealed class EditorialRouteCover : Panel
    {
        public EditorialRouteCover()
        {
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Bg;
        }

        protected override void WndProc(ref Message message)
        {
            if (message.Msg == 0x84) { message.Result = (IntPtr)(-1); return; }
            base.WndProc(ref message);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            using (var rule = new Pen(Theme.Border))
                e.Graphics.DrawLine(rule, 0, Height - 1, Width, Height - 1);
        }
    }
}
