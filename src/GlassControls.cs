using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace RobloxMultiHub
{
    internal static class GlassDrawing
    {
        internal static Color Rim { get { return Theme.Dark ? Color.FromArgb(65, 65, 65) : Color.FromArgb(207, 213, 225); } }
        internal static Color Highlight { get { return Theme.Dark ? Color.FromArgb(218, 218, 218) : Color.FromArgb(64, 81, 132); } }

        internal static void Surface(Graphics graphics, Rectangle bounds, int radius, Color fill, Color border, float energy = 0f)
        {
            if (bounds.Width < 2 || bounds.Height < 2) return;
            var previous = graphics.SmoothingMode;
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle edge = new Rectangle(bounds.X, bounds.Y, bounds.Width - 1, bounds.Height - 1);
            using (var shape = Shapes.Round(edge, Math.Max(1, Math.Min(radius, Math.Min(edge.Width, edge.Height) / 2))))
            using (var sheen = new LinearGradientBrush(edge, Tint.Shift(fill, Theme.Dark ? 12 : 8), fill, 90f))
            using (var rim = new Pen(Tint.Mix(border, Highlight, energy)))
            {
                graphics.FillPath(sheen, shape);
                graphics.DrawPath(rim, shape);
                if (edge.Width > 2 * radius + 6)
                {
                    using (var specular = new Pen(Color.FromArgb(Theme.Dark ? 28 : 112, Color.White)))
                        graphics.DrawLine(specular, edge.Left + radius, edge.Top + 1, edge.Right - radius, edge.Top + 1);
                }
            }
            graphics.SmoothingMode = previous;
        }

        internal static void Chevron(Graphics graphics, int x, int y, bool up, Color color)
        {
            using (var pen = new Pen(color, 1.45f))
            {
                pen.StartCap = pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;
                int direction = up ? -1 : 1;
                graphics.DrawLines(pen, new[]
                {
                    new Point(x - 4, y - 2 * direction), new Point(x, y + 2 * direction), new Point(x + 4, y - 2 * direction)
                });
            }
        }

        internal static void Toggle(Graphics graphics, Rectangle box, bool selected, bool radio)
        {
            Color fill = selected ? Tint.Mix(Theme.Panel2, Highlight, Theme.Dark ? 0.24f : 0.13f) : Theme.Panel2;
            Surface(graphics, box, radio ? box.Height / 2 : 5, fill, selected ? Highlight : Rim);
            if (!selected) return;
            var previous = graphics.SmoothingMode;
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            if (radio)
            {
                using (var ink = new SolidBrush(Highlight))
                    graphics.FillEllipse(ink, Rectangle.Inflate(box, -5, -5));
            }
            else
            {
                using (var pen = new Pen(Highlight, 1.8f))
                {
                    pen.StartCap = pen.EndCap = LineCap.Round;
                    pen.LineJoin = LineJoin.Round;
                    graphics.DrawLines(pen, new[]
                    {
                        new Point(box.X + 4, box.Y + 8), new Point(box.X + 7, box.Y + 11), new Point(box.X + 12, box.Y + 5)
                    });
                }
            }
            graphics.SmoothingMode = previous;
        }

        internal static void Choice(PaintEventArgs e, ButtonBase choice, bool selected, bool radio)
        {
            Color paper = choice.Parent == null ? Theme.Panel : choice.Parent.BackColor;
            using (var background = new SolidBrush(paper))
                e.Graphics.FillRectangle(background, choice.ClientRectangle);
            int size = Math.Min(17, choice.Height - 4);
            if (size < 10) return;
            bool rtl = choice.RightToLeft == RightToLeft.Yes;
            var box = new Rectangle(rtl ? choice.Width - size - 2 : 2, (choice.Height - size) / 2, size, size);
            Toggle(e.Graphics, box, selected, radio);
            var text = new Rectangle(rtl ? 2 : size + 10, 0, Math.Max(1, choice.Width - size - 12), choice.Height);
            var flags = TextFormatFlags.WordBreak | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.PreserveGraphicsClipping;
            if (rtl) flags |= TextFormatFlags.Right | TextFormatFlags.RightToLeft;
            TextRenderer.DrawText(e.Graphics, choice.Text, choice.Font, text, choice.Enabled ? choice.ForeColor : Theme.Muted, flags);
            if (choice.Focused)
                ControlPaint.DrawFocusRectangle(e.Graphics, Rectangle.Inflate(text, 0, -2), Theme.Text, choice.Parent == null ? Theme.Panel : choice.Parent.BackColor);
        }

    }

    internal sealed class GlassCheckBox : CheckBox
    {
        public GlassCheckBox()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Color.Transparent;
        }

        public override Size GetPreferredSize(Size proposed)
        {
            int width = proposed.Width > 30 ? proposed.Width - 29 : 10000;
            Size label = TextRenderer.MeasureText(Text, Font, new Size(width, 10000), TextFormatFlags.WordBreak);
            return new Size(label.Width + 29, Math.Max(label.Height + 10, 27));
        }

        protected override void OnPaint(PaintEventArgs e) { GlassDrawing.Choice(e, this, Checked, false); }
    }

    internal sealed class GlassRadioButton : RadioButton
    {
        public GlassRadioButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Color.Transparent;
        }

        public override Size GetPreferredSize(Size proposed)
        {
            int width = proposed.Width > 30 ? proposed.Width - 29 : 10000;
            Size label = TextRenderer.MeasureText(Text, Font, new Size(width, 10000), TextFormatFlags.WordBreak);
            return new Size(label.Width + 29, Math.Max(label.Height + 10, 27));
        }

        protected override void OnPaint(PaintEventArgs e) { GlassDrawing.Choice(e, this, Checked, true); }
    }

    internal sealed class GlassNumberBox : NumericUpDown
    {
        readonly Stepper stepper;

        public GlassNumberBox()
        {
            BorderStyle = BorderStyle.None;
            stepper = new Stepper(this) { TabStop = false, AccessibleName = "Increase or decrease value" };
            Controls.Add(stepper);
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            if (stepper == null) return;
            int oldButtonsLeft = Width - 22;
            foreach (Control child in Controls)
            {
                if (child == stepper) continue;
                if (child is TextBox)
                    child.SetBounds(6, Math.Max(0, (Height - child.Height) / 2), Math.Max(2, oldButtonsLeft - 10), child.Height);
                else child.Visible = false;
            }
            stepper.SetBounds(Math.Max(0, Width - 22), 0, Math.Min(22, Width), Height);
        }

        sealed class Stepper : Control
        {
            readonly GlassNumberBox owner;
            int hot = -1;

            internal Stepper(GlassNumberBox number)
            {
                owner = number;
                SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            }

            protected override void OnMouseMove(MouseEventArgs e)
            {
                int next = e.Y < Height / 2 ? 0 : 1;
                if (hot != next) { hot = next; Invalidate(); }
                base.OnMouseMove(e);
            }

            protected override void OnMouseLeave(EventArgs e) { hot = -1; Invalidate(); base.OnMouseLeave(e); }

            protected override void OnMouseDown(MouseEventArgs e)
            {
                if (Enabled && e.Button == MouseButtons.Left)
                {
                    owner.Focus();
                    if (e.Y < Height / 2) owner.UpButton();
                    else owner.DownButton();
                }
                base.OnMouseDown(e);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                e.Graphics.Clear(Theme.Panel2);
                if (Width < 4 || Height < 10) return;
                GlassDrawing.Surface(e.Graphics, ClientRectangle, 6, hot < 0 ? Theme.Panel2 : Theme.Sel, GlassDrawing.Rim);
                int middle = Height / 2;
                using (var border = new Pen(Theme.Border)) e.Graphics.DrawLine(border, 4, middle, Width - 4, middle);
                GlassDrawing.Chevron(e.Graphics, Width / 2, middle / 2 + 1, true, Enabled ? Theme.Text : Theme.Muted);
                GlassDrawing.Chevron(e.Graphics, Width / 2, middle + (Height - middle) / 2 - 1, false, Enabled ? Theme.Text : Theme.Muted);
            }
        }
    }
    internal sealed class GlassReviewGrid : DataGridView
    {
        internal GlassReviewGrid()
        {
            DoubleBuffered = true;
            ColumnHeadersHeight = 38;
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            RowTemplate.Height = 39;
            CellBorderStyle = DataGridViewCellBorderStyle.None;
            ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            AllowUserToResizeRows = false;
            Font = Theme.Base;
        }

        protected override void OnCellPainting(DataGridViewCellPaintingEventArgs e)
        {
            if (e.ColumnIndex < 0) { base.OnCellPainting(e); return; }
            var column = Columns[e.ColumnIndex];
            var bounds = e.CellBounds;
            bool header = e.RowIndex < 0;
            bool selected = (e.State & DataGridViewElementStates.Selected) != 0;
            Color surface = header ? Theme.Panel2 : selected ? Theme.Sel : Theme.Panel;
            using (var fill = new SolidBrush(surface)) e.Graphics.FillRectangle(fill, bounds);
            using (var rule = new Pen(Theme.Border))
                e.Graphics.DrawLine(rule, bounds.Left, bounds.Bottom - 1, bounds.Right, bounds.Bottom - 1);
            if (!header && column is DataGridViewCheckBoxColumn)
            {
                GlassDrawing.Toggle(e.Graphics,
                    new Rectangle(bounds.Left + (bounds.Width - 17) / 2, bounds.Top + (bounds.Height - 17) / 2, 17, 17),
                    Equals(e.Value, true), false);
            }
            else if (header || CurrentCell == null || CurrentCell.RowIndex != e.RowIndex ||
                CurrentCell.ColumnIndex != e.ColumnIndex || !IsCurrentCellInEditMode)
            {
                var text = Rectangle.Inflate(bounds, -10, 0);
                if (text.Width > 0)
                    TextRenderer.DrawText(e.Graphics, Convert.ToString(e.FormattedValue), header ? Theme.Bold : Font,
                        text, header ? Theme.Muted : Theme.Text, TextFormatFlags.VerticalCenter |
                        TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
            }
            if (!header && Focused && CurrentCell != null && CurrentCell.RowIndex == e.RowIndex && CurrentCell.ColumnIndex == e.ColumnIndex)
                ControlPaint.DrawFocusRectangle(e.Graphics, Rectangle.Inflate(bounds, -3, -3), Theme.Muted, surface);
            e.Handled = true;
        }
    }
}
