using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace RobloxMultiHub
{
    public static class Tint
    {
        public static Color Shift(Color c, int d)
        {
            return Color.FromArgb(Clamp(c.R + d), Clamp(c.G + d), Clamp(c.B + d));
        }

        public static Color Mix(Color a, Color b, float t)
        {
            return Color.FromArgb((int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
        }

        static int Clamp(int v) { return v < 0 ? 0 : (v > 255 ? 255 : v); }
    }

    // Portfolio-style text navigation and square action buttons.
    public class RoundButton : Button
    {
        public string Kind = "";
        public bool Active;
        public string Glyph = "";
        public bool LeftAlign;
        public float Opacity = 1f;
        public float TextOpacity = 1f;
        bool pressed;
        float hover;
        bool hot;

        public RoundButton()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            Cursor = Cursors.Hand;
            Font = Theme.Base;
            Height = 35;
        }

        public void FitText(int minimum)
        {
            Width = Math.Max(minimum, TextRenderer.MeasureText(Text, Font).Width + 25);
        }

        void HoverTo(bool enter)
        {
            hot = enter;
            float from = hover;
            if (!SystemInformation.IsMenuAnimationEnabled)
            {
                hover = enter ? 1 : 0;
                Invalidate();
                return;
            }
            Anim.Go(this, 240, delegate(float progress)
            {
                if (IsDisposed) return;
                hover = from + ((enter ? 1 : 0) - from) * progress;
                Invalidate();
            }, null);
        }

        protected override void OnMouseEnter(EventArgs e) { HoverTo(true); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e)
        {
            pressed = false;
            HoverTo(false);
            base.OnMouseLeave(e);
        }
        protected override void OnMouseDown(MouseEventArgs e) { pressed = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { pressed = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
        protected override void Dispose(bool disposing)
        {
            if (disposing) Anim.Cancel(this);
            base.Dispose(disposing);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics graphics = e.Graphics;
            Color paper = Parent == null ? Theme.Panel : Parent.BackColor;
            graphics.Clear(paper);
            if (Width < 5 || Height < 5) return;
            Rectangle bounds = new Rectangle(1, 1, Width - 3, Height - 3);
            bool nav = Kind == "nav";
            bool theme = Kind == "theme";
            bool primary = Kind == "primary" || (Kind == "toggle" && Active);
            Color foreground = primary ? Theme.Bg : Theme.Text;
            Color fill = primary ? Theme.Text : paper;
            Color edge = primary ? Theme.Text : Theme.Border;
            if (nav)
            {
                foreground = Active ? Theme.Text : Tint.Mix(Theme.Muted, Theme.Text, hover);
                fill = paper;
            }
            else if (primary)
            {
                fill = Tint.Mix(fill, paper, hover);
                foreground = Tint.Mix(foreground, Theme.Text, hover);
            }
            else
            {
                fill = Tint.Mix(paper, Theme.Panel2, hover);
                edge = Tint.Mix(edge, Theme.Text, hover);
                if (Kind == "danger") foreground = Theme.Bad;
            }
            if (pressed) fill = Theme.Sel;
            if (!Enabled) { fill = paper; foreground = Theme.Muted; edge = Theme.Border; }
            if (!nav || hover > .02f || Active)
                GlassDrawing.Surface(graphics, bounds, theme ? bounds.Height / 2 : 10,
                    nav ? Tint.Mix(paper, Theme.Sel, Active ? 1 : hover) : fill, edge, (Enabled ? hover : 0) * .42f);
            if (nav && !string.IsNullOrEmpty(Text))
            {
                int length = TextRenderer.MeasureText(Text, Font).Width - 5;
                int underline = Active ? length : (int)(length * hover);
                if (underline > 0)
                    using (var ink = new Pen(GlassDrawing.Highlight))
                        graphics.DrawLine(ink, (Width - underline) / 2, Height - 6, (Width + underline) / 2, Height - 6);
            }

            TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix |
                TextFormatFlags.EndEllipsis | (LeftAlign ? TextFormatFlags.Left : TextFormatFlags.HorizontalCenter);
            Rectangle textBounds = Rectangle.Inflate(bounds, -5, 0);
            foreground = Tint.Mix(fill, foreground, Math.Max(0, Math.Min(1, TextOpacity * Opacity)));
            if (nav && hot && string.IsNullOrEmpty(Glyph) && hover > 0 && hover < 1)
            {
                int travel = Math.Max(1, Font.Height);
                graphics.SetClip(new Rectangle(0, (Height - travel) / 2, Width, travel));
                TextRenderer.DrawText(graphics, Text, Font, new Rectangle(textBounds.X, textBounds.Y - (int)(travel * hover),
                    textBounds.Width, textBounds.Height), foreground, flags | TextFormatFlags.PreserveGraphicsClipping);
                textBounds.Y += (int)(travel * (1 - hover));
                TextRenderer.DrawText(graphics, Text, Font, textBounds, foreground, flags | TextFormatFlags.PreserveGraphicsClipping);
                graphics.ResetClip();
            }
            else TextRenderer.DrawText(graphics, Text, Font, textBounds, foreground, flags);

            if (!string.IsNullOrEmpty(Glyph))
                TextRenderer.DrawText(graphics, Glyph, Theme.IconFont, bounds, foreground,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            if (Focused && ShowFocusCues)
                ControlPaint.DrawFocusRectangle(graphics, Rectangle.Inflate(bounds, -3, -3), Theme.Text, fill);
        }
    }

    public class MultiCombo : Control
    {
        public string[] Items = new string[0];
        public bool[] Checked = new bool[0];
        public event EventHandler Changed;
        bool hover;
        MultiPopup popup;

        public MultiCombo()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            Width = 260;
            Cursor = Cursors.Hand;
            Font = Theme.Base;
            Height = 28;
        }

        public bool IsChecked(int i) { return i >= 0 && i < Checked.Length && Checked[i]; }
        public void SetChecked(int i, bool v)
        {
            if (i < 0 || i >= Checked.Length) return;
            Checked[i] = v;
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (popup != null) popup.Close();
            else
            {
                popup = new MultiPopup(this);
                popup.FormClosed += delegate { popup = null; Invalidate(); };
                popup.Show(this);
            }
            base.OnMouseDown(e);
        }

        int CheckedCount
        {
            get
            {
                int n = 0;
                foreach (bool b in Checked) if (b) n++;
                return n;
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : Theme.Panel);
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath p = Shapes.Round(r, 8))
            {
                using (SolidBrush b = new SolidBrush(Theme.Panel2)) g.FillPath(b, p);
                using (Pen pen = new Pen((hover || Focused) ? Theme.Accent : Theme.Border)) g.DrawPath(pen, p);
            }
            string text = CheckedCount == 0 ? "None"
                : CheckedCount == Checked.Length && Checked.Length > 1 ? "All"
                : CheckedCount + " of " + Checked.Length;
            using (SolidBrush cb = new SolidBrush(Theme.Accent))
                g.FillRectangle(cb, 8, Height / 2 - 3, 6, 6);
            TextRenderer.DrawText(g, text, Font, new Rectangle(22, 0, Width - 40, Height), Theme.Text,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            int cx = Width - 16, cy = Height / 2;
            using (Pen arrow = new Pen(Theme.Muted, 1.8f))
                g.DrawLines(arrow, new Point[] { new Point(cx - 4, cy - 2), new Point(cx, cy + 2), new Point(cx + 4, cy - 2) });
        }

        class MultiPopup : Form
        {
            readonly MultiCombo owner;
            readonly Panel list = new Panel();
            int hot = -1;
            ClickAway filter;

            public MultiPopup(MultiCombo owner)
            {
                this.owner = owner;
                FormBorderStyle = FormBorderStyle.None;
                ShowInTaskbar = false;
                StartPosition = FormStartPosition.Manual;
                BackColor = Theme.Panel;
                DoubleBuffered = true;
                list.Dock = DockStyle.Fill;
                list.Paint += Draw;
                list.MouseMove += delegate(object s, MouseEventArgs e) { SetHot(e.Y / 28); };
                list.MouseLeave += delegate { SetHot(-1); };
                list.MouseDown += delegate(object s, MouseEventArgs e)
                {
                    int i = e.Y / 28;
                    if (i < 0 || i >= owner.Items.Length) return;
                    owner.Checked[i] = !owner.Checked[i];       // toggle, stay open
                    list.Invalidate();
                    owner.Invalidate();
                    if (owner.Changed != null) owner.Changed(owner, EventArgs.Empty);
                };
                Controls.Add(list);
                int h = owner.Items.Length * 28 + 4;
                Point p = owner.Parent.PointToScreen(owner.Location);
                Bounds = new Rectangle(p.X, p.Y + owner.Height + 2, Math.Max(owner.Width, 180), h);
                Screen sc = Screen.FromControl(owner);
                if (Bottom > sc.WorkingArea.Bottom) Top = p.Y - h - 4;   // flip up near the screen bottom
            }

            protected override bool ShowWithoutActivation { get { return true; } }
            protected override CreateParams CreateParams
            {
                get
                {
                    CreateParams cp = base.CreateParams;
                    cp.ExStyle |= 0x08000000 | 0x00000080;      // WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW
                    return cp;
                }
            }

            protected override void OnShown(EventArgs e)
            {
                base.OnShown(e);
                int full = Bounds.Height;                        // slide open from a sliver
                Height = 4;
                Anim.Go(owner, 130, delegate(float f) { Height = Math.Max(4, (int)(full * f)); }, null);
            }

            void SetHot(int i)
            {
                if (i == hot) return;
                hot = i < owner.Items.Length ? i : -1;
                list.Invalidate();
            }

            void Draw(object s, PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (System.Drawing.Drawing2D.GraphicsPath p = Shapes.Round(new Rectangle(0, 0, Width - 1, Height - 1), 8))
                {
                    using (SolidBrush b = new SolidBrush(Theme.Panel)) g.FillPath(b, p);
                    using (Pen pen = new Pen(Theme.Border)) g.DrawPath(pen, p);
                }
                for (int i = 0; i < owner.Items.Length; i++)
                {
                    Rectangle r = new Rectangle(2, i * 28 + 2, Width - 4, 28);
                    if (i == hot)
                        using (SolidBrush b = new SolidBrush(Theme.Panel2)) g.FillRectangle(b, r);
                    Rectangle box = new Rectangle(10, r.Y + (r.Height - 16) / 2, 16, 16);
                    using (GraphicsPath bp = Shapes.Round(box, 4))
                    {
                        using (SolidBrush b = new SolidBrush(owner.Checked[i] ? Theme.Accent : Theme.Bg)) g.FillPath(b, bp);
                        using (Pen pen = new Pen(owner.Checked[i] ? Theme.Accent : Theme.Muted)) g.DrawPath(pen, bp);
                    }
                    if (owner.Checked[i])
                        using (Pen tick = new Pen(Color.White, 2f))
                            g.DrawLines(tick, new Point[] { new Point(box.X + 4, box.Y + 8), new Point(box.X + 7, box.Y + 11), new Point(box.X + 12, box.Y + 5) });
                    TextRenderer.DrawText(g, owner.Items[i], Theme.Base,
                        new Rectangle(box.Right + 8, r.Y, r.Width - box.Width - 20, r.Height), i == hot ? Theme.Text : Theme.Muted,
                        TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                }
            }

            class ClickAway : IMessageFilter
            {
                readonly MultiPopup p;
                public ClickAway(MultiPopup p) { this.p = p; }
                public bool PreFilterMessage(ref Message m)
                {
                    if (m.Msg == 0x201 || m.Msg == 0x204 || m.Msg == 0x020A)
                    {
                        Point pt = Cursor.Position;
                        if (!p.Bounds.Contains(pt)) p.Close();
                    }
                    return false;
                }
            }

            protected override void OnHandleCreated(EventArgs e)
            {
                base.OnHandleCreated(e);
                filter = new ClickAway(this);
                Application.AddMessageFilter(filter);
            }

            protected override void OnFormClosed(FormClosedEventArgs e)
            {
                if (filter != null) Application.RemoveMessageFilter(filter);
                base.OnFormClosed(e);
            }
        }
    }

    // Combo box that follows the theme (the standard one stays white) with a rounded closed box.
    public class DarkCombo : ComboBox
    {
        bool hover;
        ToolStripDropDown popup;

        public DarkCombo()
        {
            DrawMode = DrawMode.OwnerDrawFixed;
            DropDownStyle = ComboBoxStyle.DropDownList;
            FlatStyle = FlatStyle.Flat;
            ItemHeight = 28;
            Font = Theme.Base;
            BackColor = Theme.Panel2;             // the typing area is drawn by Windows from these
            ForeColor = Theme.Text;
            // Windows paints the typing area of a DISABLED editable combo with its own white brush
            // and ignores BackColor (measured). While disabled we switch to DropDownList style,
            // which the control's own dark painting fully covers, and restore style + text after.
            EnabledChanged += delegate
            {
                if (!Enabled)
                {
                    wasEditable = DropDownStyle == ComboBoxStyle.DropDown;
                    savedText = Text;
                    if (wasEditable) DropDownStyle = ComboBoxStyle.DropDownList;
                }
                else if (wasEditable)
                {
                    DropDownStyle = ComboBoxStyle.DropDown;
                    Text = savedText;
                }
            };
        }

        bool wasEditable;
        string savedText;

        protected override void OnDrawItem(DrawItemEventArgs e)
        {
            if (e.Index < 0) return;
            bool hot = (e.State & DrawItemState.Selected) != 0;
            using (SolidBrush b = new SolidBrush(hot ? Theme.Sel : Theme.Panel2)) e.Graphics.FillRectangle(b, e.Bounds);
            string text = GetItemText(Items[e.Index]);
            TextRenderer.DrawText(e.Graphics, text, Font, new Rectangle(e.Bounds.Left + 8, e.Bounds.Top, e.Bounds.Width - 12, e.Bounds.Height),
                Theme.Text,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override bool ProcessCmdKey(ref Message message, Keys keyData)
        {
            if (DropDownStyle == ComboBoxStyle.DropDownList && (keyData == Keys.F4 || keyData == (Keys.Alt | Keys.Down) || keyData == Keys.Space))
            {
                OpenChoices();
                return true;
            }
            return base.ProcessCmdKey(ref message, keyData);
        }

        protected override void WndProc(ref Message message)
        {
            if (Enabled && DropDownStyle == ComboBoxStyle.DropDownList && message.Msg == 0x0201)
            {
                Focus();
                OpenChoices();
                return;
            }
            base.WndProc(ref message);
            if (message.Msg == 0x000F && IsHandleCreated)
            {
                using (Graphics graphics = Graphics.FromHwnd(Handle)) PaintBox(graphics);
            }
            else if ((message.Msg == 0x0317 || message.Msg == 0x0318) && message.WParam != IntPtr.Zero)
            {
                using (Graphics graphics = Graphics.FromHdc(message.WParam)) PaintBox(graphics);
            }
        }

        void OpenChoices()
        {
            if (popup != null) { popup.Close(); return; }
            OnDropDown(EventArgs.Empty);
            if (Items.Count == 0) return;
            var choices = new ListBox
            {
                DrawMode = DrawMode.OwnerDrawFixed, ItemHeight = 32, BorderStyle = BorderStyle.None,
                IntegralHeight = false, BackColor = Theme.Panel2, ForeColor = Theme.Text, Font = Font,
                AccessibleName = AccessibleName ?? "Choices"
            };
            foreach (object item in Items) choices.Items.Add(GetItemText(item));
            choices.SelectedIndex = Math.Max(0, SelectedIndex);
            choices.DrawItem += delegate(object sender, DrawItemEventArgs args)
            {
                if (args.Index < 0) return;
                using (var fill = new SolidBrush(Theme.Panel2)) args.Graphics.FillRectangle(fill, args.Bounds);
                if ((args.State & DrawItemState.Selected) != 0)
                    GlassDrawing.Surface(args.Graphics, Rectangle.Inflate(args.Bounds, -2, -1), 8, Theme.Sel, Theme.Border, .12f);
                TextRenderer.DrawText(args.Graphics, Convert.ToString(choices.Items[args.Index]), Font,
                    Rectangle.Inflate(args.Bounds, -10, 0), Theme.Text,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            };
            var menu = new ToolStripDropDown
            {
                Padding = new Padding(5), BackColor = Theme.Panel2, ForeColor = Theme.Text, AutoSize = true,
                Renderer = new ToolStripProfessionalRenderer(new DarkColors())
            };
            int width = Math.Max(Width - 10, 135);
            var host = new ToolStripControlHost(choices)
            {
                AutoSize = false, Margin = Padding.Empty, Padding = Padding.Empty,
                Size = new Size(width, Math.Min(9, Items.Count) * choices.ItemHeight)
            };
            menu.Items.Add(host);
            popup = menu;
            Action choose = delegate
            {
                if (choices.SelectedIndex >= 0 && choices.SelectedIndex < Items.Count)
                {
                    SelectedIndex = choices.SelectedIndex;
                    OnSelectionChangeCommitted(EventArgs.Empty);
                }
                if (!menu.IsDisposed && menu.Visible) menu.Close();
            };
            choices.MouseUp += delegate(object sender, MouseEventArgs args)
            {
                if (args.Button == MouseButtons.Left && choices.IndexFromPoint(args.Location) >= 0) choose();
            };
            choices.KeyDown += delegate(object sender, KeyEventArgs args)
            {
                if (args.KeyCode == Keys.Enter) { args.SuppressKeyPress = true; choose(); }
                if (args.KeyCode == Keys.Escape) { args.SuppressKeyPress = true; if (!menu.IsDisposed && menu.Visible) menu.Close(); }
            };
            menu.Closed += delegate
            {
                popup = null;
                if (IsHandleCreated && !IsDisposed)
                    BeginInvoke(new Action(delegate { menu.Dispose(); }));
                else menu.Dispose();
                if (!IsDisposed) { OnDropDownClosed(EventArgs.Empty); Invalidate(); }
            };
            menu.Show(this, new Point(0, Height + 3));
            choices.Focus();
            Invalidate();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && popup != null) popup.Close();
            base.Dispose(disposing);
        }

        void PaintBox(Graphics graphics)
        {
            if (Width < 24 || Height < 12) return;
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            bool list = DropDownStyle == ComboBoxStyle.DropDownList;
            if (list)
            {
                using (var surround = new SolidBrush(Parent == null ? Theme.Panel : Parent.BackColor)) graphics.FillRectangle(surround, ClientRectangle);
                GlassDrawing.Surface(graphics, ClientRectangle, 9, Theme.Panel2, GlassDrawing.Rim, Focused || hover || popup != null ? .50f : 0f);
                TextRenderer.DrawText(graphics, Text, Font, new Rectangle(10, 0, Width - 34, Height), Enabled ? Theme.Text : Theme.Muted,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }
            else
            {
                using (var fill = new SolidBrush(Theme.Panel2))
                    graphics.FillRectangle(fill, Width - 27, 1, 26, Height - 2);
                using (var border = new Pen(Focused || hover ? GlassDrawing.Highlight : GlassDrawing.Rim))
                    graphics.DrawRectangle(border, 0, 0, Width - 1, Height - 1);
            }
            GlassDrawing.Chevron(graphics, Width - 16, Height / 2, popup != null, Enabled ? Theme.Text : Theme.Muted);
        }
    }

    // Panel with softly rounded corners (the big cards of the window).
    public class RoundPanel : Panel
    {
        public int Radius = 14;
        public bool GlassSurface;

        public RoundPanel()
        {
            DoubleBuffered = true;
            ResizeRedraw = true;
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : Theme.Bg);
            if (Width < 4 || Height < 4) return;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            if (GlassSurface) GlassDrawing.Surface(g, ClientRectangle, Radius, BackColor, GlassDrawing.Rim);
            else
            {
                using (GraphicsPath path = Shapes.Round(r, Math.Max(1, Radius)))
                {
                    using (SolidBrush b = new SolidBrush(BackColor)) g.FillPath(b, path);
                    using (Pen pen = new Pen(Theme.Border)) g.DrawPath(pen, path);
                }
            }
        }
    }

    // Text input with rounded border. Wraps a borderless TextBox and forwards the members the app uses.
    public class RoundTextBox : Control
    {
        string cue = "";

        public string Cue
        {
            get { return cue; }
            set { cue = value ?? ""; UpdateCue(); }
        }

        void UpdateCue()
        {
            if (tb.IsHandleCreated) SendCue(tb.Handle, 0x1501, IntPtr.Zero, cue);
        }

        [DllImport("user32.dll", EntryPoint = "SendMessageW", CharSet = CharSet.Unicode)]
        static extern IntPtr SendCue(IntPtr window, uint message, IntPtr option, string text);

        readonly TextBox tb = new TextBox();
        bool focused;

        public RoundTextBox()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            tb.BorderStyle = BorderStyle.None;
            tb.Font = Theme.Base;
            tb.HandleCreated += delegate { UpdateCue(); };
            Controls.Add(tb);
            Height = 34;
            tb.TextChanged += delegate { OnTextChanged(EventArgs.Empty); };
            tb.KeyDown += delegate(object s, KeyEventArgs e) { OnKeyDown(e); };
            tb.Enter += delegate { focused = true; Invalidate(); OnEnter(EventArgs.Empty); };
            tb.Leave += delegate { focused = false; Invalidate(); OnLeave(EventArgs.Empty); };
            ApplyColors();
            LayoutInner();
        }

        public override string Text
        {
            get { return tb.Text; }
            set { tb.Text = value; }
        }

        public bool UseSystemPasswordChar
        {
            get { return tb.UseSystemPasswordChar; }
            set { tb.UseSystemPasswordChar = value; }
        }

        public bool ReadOnly
        {
            get { return tb.ReadOnly; }
            set { tb.ReadOnly = value; }
        }

        public new bool Focused { get { return tb.Focused; } }

        public void Tip(string text)
        {
            Ui.Tips.SetToolTip(this, text);
            Ui.Tips.SetToolTip(tb, text);
        }

        public void ApplyColors()
        {
            bool inset = (Tag as string) == "inset";
            tb.BackColor = inset ? Theme.Bg : Theme.Panel2;
            tb.ForeColor = Enabled ? Theme.Text : Theme.Muted;
            Invalidate();
        }

        void LayoutInner()
        {
            tb.Left = 12;
            tb.Width = Math.Max(10, Width - 24);
            tb.Top = Math.Max(0, (Height - tb.Height) / 2);
        }

        protected override void OnResize(EventArgs e) { base.OnResize(e); LayoutInner(); }
        protected override void OnFontChanged(EventArgs e) { base.OnFontChanged(e); tb.Font = Font; LayoutInner(); }
        protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); ApplyColors(); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); tb.Focus(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : Theme.Panel);
            if (Width < 6 || Height < 6) return;
            Color fill = (Tag as string) == "inset" ? Theme.Bg : Theme.Panel2;
            GlassDrawing.Surface(g, ClientRectangle, 9, fill, GlassDrawing.Rim, focused ? .67f : 0);
        }
    }

    // Small round "i" next to an option; hovering it shows the long explanation.
    public class InfoIcon : Control
    {
        bool hover;

        public InfoIcon(string tip)
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            Size = new Size(20, 20);
            Cursor = Cursors.Help;
            Ui.Tips.SetToolTip(this, tip);
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : Theme.Panel);
            Rectangle r = new Rectangle(1, 1, 17, 17);
            using (SolidBrush b = new SolidBrush(hover ? Theme.Accent : Theme.Panel2)) g.FillEllipse(b, r);
            using (Pen pen = new Pen(hover ? Theme.Accent : Theme.Muted)) g.DrawEllipse(pen, r);
            TextRenderer.DrawText(g, "i", Theme.Bold, new Rectangle(1, 0, 18, 19), hover ? Color.White : Theme.Muted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
        }
    }

    // Gives scrollbars (and spin buttons) the dark / light Windows look instead of the plain grey classic one.
    public static class NativeTheme
    {
        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        static extern int SetWindowTheme(IntPtr hwnd, string appName, string idList);

        static readonly ConditionalWeakTable<Control, object> hooked = new ConditionalWeakTable<Control, object>();

        static bool Wanted(Control c)
        {
            if (c is Form) return false;
            if (c is ListView || c is NumericUpDown) return true;
            TextBox tb = c as TextBox;
            if (tb != null) return tb.Multiline;
            if (c.GetType().Name == "UpDownButtons") return true;
            ScrollableControl sc = c as ScrollableControl;
            return sc != null && sc.AutoScroll;
        }

        public static void Apply(Control c)
        {
            if (!Wanted(c)) return;
            object o;
            if (!hooked.TryGetValue(c, out o))
            {
                hooked.Add(c, new object());
                c.HandleCreated += delegate { Set(c); };
            }
            if (c.IsHandleCreated) Set(c);
        }

        static void Set(Control c)
        {
            try { SetWindowTheme(c.Handle, Theme.Dark ? "DarkMode_Explorer" : "Explorer", null); }
            catch (Exception) { }
        }
    }

    // Small clickable Discord logo (the real Discord mark, embedded as a PNG).
    public class DiscordIcon : System.Windows.Forms.Control
    {
        const string LogoB64 = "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";
        static Image logo;
        bool hover;

        public DiscordIcon()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            Size = new Size(30, 24);
            Cursor = System.Windows.Forms.Cursors.Hand;
            BackColor = Color.Transparent;
            if (logo == null)
            {
                try { logo = Image.FromStream(new System.IO.MemoryStream(Convert.FromBase64String(LogoB64))); }
                catch (Exception) { }
            }
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(System.Windows.Forms.PaintEventArgs e)
        {
            if (logo == null) return;
            Graphics g = e.Graphics;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int s = Math.Min(Width, Height) + (hover ? 2 : 0);   // the real Discord mark, square, fit to the control
            int x = (Width - s) / 2;
            int y = (Height - s) / 2;
            g.DrawImage(logo, new Rectangle(x, y, s, s));
        }
    }
}
