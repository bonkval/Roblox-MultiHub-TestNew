using System;
using System.Drawing;
using System.Windows.Forms;

namespace RobloxMultiHub
{
    public static class Theme
    {
        public static bool Dark = true;
        public static Color Bg, Panel, Panel2, Border, Text, Muted, Sel;
        public static Color Accent = Color.FromArgb(82, 51, 122);
        public static Color Good = Color.FromArgb(52, 168, 100);
        public static Color Bad = Color.FromArgb(226, 70, 70);
        public static Color Warn = Color.FromArgb(235, 160, 30);
        public static Color Info = Color.FromArgb(70, 150, 235);
        public static Color Purple = Color.FromArgb(165, 105, 230);

        static readonly string Typeface = FindTypeface();
        public static readonly Font Base = new Font(Typeface, 10.25F);
        public static readonly Font IconFont = new Font("Segoe MDL2 Assets", 11F);

        static string FindTypeface()
        {
            using (var variable = new Font("Segoe UI Variable Text", 9F))
                return variable.Name == "Segoe UI Variable Text" ? variable.Name : "Segoe UI";
        }
        public static readonly Font Bold = new Font(Typeface, 10.25F, FontStyle.Bold);
        public static readonly Font Small = new Font(Typeface, 9F);
        public static readonly Font Big = new Font(Typeface, 19F, FontStyle.Bold);
        public static readonly Font Editorial = new Font(Typeface, 37F, FontStyle.Bold);
        public static readonly Font Metadata = new Font("Cascadia Code", 9F);
        public static readonly Font Mono = new Font("Consolas", 8.5F);
        public static readonly Font Stat = new Font(Typeface, 14F, FontStyle.Bold);
        public static readonly Font CardName = new Font(Typeface, 10.5F, FontStyle.Bold);

        static Theme() { Set(true); }

        internal static readonly string[] AccentNames = { "Deep violet", "Dark plum", "Midnight blue", "Forest teal", "Dark wine" };
        static readonly Color[] AccentSwatches =
        {
            Color.FromArgb(82, 51, 122), Color.FromArgb(108, 45, 85), Color.FromArgb(38, 72, 119),
            Color.FromArgb(28, 81, 76), Color.FromArgb(112, 43, 55)
        };

        internal static Color DarkSwatch(string name)
        {
            int index = Array.IndexOf(AccentNames, name);
            return AccentSwatches[Math.Max(0, index)];
        }

        public static void Set(bool dark)
        {
            Dark = dark;
            Bg = dark ? Color.FromArgb(9, 11, 16) : Color.FromArgb(244, 246, 251);
            Panel = dark ? Color.FromArgb(16, 19, 27) : Color.FromArgb(252, 253, 255);
            Panel2 = dark ? Color.FromArgb(25, 29, 40) : Color.FromArgb(236, 240, 249);
            Border = dark ? Color.FromArgb(46, 51, 67) : Color.FromArgb(210, 216, 229);
            Text = dark ? Color.FromArgb(243, 245, 252) : Color.FromArgb(23, 28, 43);
            Muted = dark ? Color.FromArgb(174, 184, 207) : Color.FromArgb(70, 81, 111);
            Sel = dark ? Color.FromArgb(36, 43, 65) : Color.FromArgb(223, 232, 252);
            Accent = Text;
            Info = Muted;
            Purple = Muted;
        }

        // Recursively paints a control tree. Controls carry a role in Tag: "card", "muted", "section", "inset", "rows" ...
        public static void Apply(Control c)
        {
            string tag = c.Tag as string;
            if (tag == null) tag = "";
            NativeTheme.Apply(c);

            if (c is Form)
            {
                c.BackColor = Bg;
                c.ForeColor = Text;
            }
            else if (c is RoundButton || c is GradientButton || c is InfoIcon || c is DarkCombo)
            {
                if (c is DarkCombo)
                {
                    // the typing area of an editable combo (Group, Place ID) is drawn by Windows from these colours
                    c.BackColor = Panel2;
                    c.ForeColor = Text;
                }
                c.Invalidate();                       // these paint themselves from the theme colours
            }
            else if (c is RoundTextBox)
            {
                ((RoundTextBox)c).ApplyColors();
                return;                               // do not restyle the inner text box
            }
            else if (c is ListView)
            {
                c.BackColor = tag == "rows" ? Panel : Panel2;
                c.ForeColor = Text;
                ((ListView)c).BorderStyle = BorderStyle.None;
                c.Invalidate();
            }
            else if (c is TextBox)
            {
                c.BackColor = tag == "log" ? Panel : Panel2;
                c.ForeColor = Text;
                ((TextBox)c).BorderStyle = BorderStyle.None;
            }
            else if (c is ComboBox)
            {
                c.BackColor = Panel2;
                c.ForeColor = Text;
                ((ComboBox)c).FlatStyle = FlatStyle.Flat;
            }
            else if (c is NumericUpDown)
            {
                c.BackColor = Panel2;
                c.ForeColor = Text;
            }
            else if (c is Button)
            {
                Button b = (Button)c;
                b.FlatStyle = FlatStyle.Flat;
                b.FlatAppearance.BorderSize = 1;
                b.BackColor = Panel2;
                b.ForeColor = Text;
                b.FlatAppearance.BorderColor = Border;
            }
            else if (c is CheckBox || c is RadioButton)
            {
                c.ForeColor = tag == "muted" ? Muted : Text;
                c.BackColor = Color.Transparent;
            }
            else if (c is Label)
            {
                Color fc = Text;
                if (tag == "muted") fc = Muted;
                else if (tag == "section") fc = Text;
                else if (tag == "good") fc = Good;
                else if (tag == "bad") fc = Bad;
                else if (tag == "warn") fc = Warn;
                c.ForeColor = fc;
                c.BackColor = Color.Transparent;
            }
            else if (c is SplitContainer)
            {
                c.BackColor = Bg;
            }
            else if (c is Panel || c is TableLayoutPanel || c is FlowLayoutPanel)
            {
                if (tag == "card") c.BackColor = Panel;
                else if (tag == "card2") c.BackColor = Panel2;
                else if (tag == "panel2" || tag == "inset") c.BackColor = Panel2;
                else if (tag == "line") c.BackColor = Border;
                else if (tag == "accent") c.BackColor = Accent;
                else if (tag == "preview") c.BackColor = Bg;
                else c.BackColor = Bg;
                c.ForeColor = Text;
            }

            foreach (Control child in c.Controls) Apply(child);
        }
    }

    public class BufferedListView : ListView
    {
        public BufferedListView()
        {
            DoubleBuffered = true;
        }
    }

    public class BufferedPanel : Panel
    {
        public BufferedPanel()
        {
            DoubleBuffered = true;
            ResizeRedraw = true;
        }
    }

    public class DarkColors : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground { get { return Theme.Panel; } }
        public override Color MenuBorder { get { return Theme.Border; } }
        public override Color MenuItemBorder { get { return Theme.Accent; } }
        public override Color MenuItemSelected { get { return Theme.Sel; } }
        public override Color MenuItemSelectedGradientBegin { get { return Theme.Sel; } }
        public override Color MenuItemSelectedGradientEnd { get { return Theme.Sel; } }
        public override Color ImageMarginGradientBegin { get { return Theme.Panel; } }
        public override Color ImageMarginGradientMiddle { get { return Theme.Panel; } }
        public override Color ImageMarginGradientEnd { get { return Theme.Panel; } }
        public override Color SeparatorDark { get { return Theme.Border; } }
        public override Color SeparatorLight { get { return Theme.Border; } }
    }

    public static class ListStyle
    {
        public static void Attach(ListView list)
        {
            list.View = View.Details;
            list.FullRowSelect = true;
            list.HideSelection = false;
            list.OwnerDraw = true;
            list.GridLines = false;
            list.HeaderStyle = ColumnHeaderStyle.Nonclickable;
            list.BackColor = Theme.Panel;
            var rowHeight = new ImageList { ImageSize = new Size(1, 37), ColorDepth = ColorDepth.Depth32Bit };
            rowHeight.Images.Add(new Bitmap(1, 37));
            list.SmallImageList = rowHeight;
            list.Disposed += delegate { rowHeight.Dispose(); };
            list.DrawColumnHeader += DrawHeader;
            list.DrawSubItem += DrawCell;
            int hovered = -1;
            list.DrawItem += delegate(object sender, DrawListViewItemEventArgs e)
            {
                using (var fill = new SolidBrush(list.BackColor)) e.Graphics.FillRectangle(fill, e.Bounds);
                bool selected = e.Item.Selected;
                int hot = hovered;
                Rectangle row = Rectangle.Inflate(e.Bounds, -4, -2);
                if (selected || e.ItemIndex == hot)
                    GlassDrawing.Surface(e.Graphics, row, 10, selected ? Theme.Sel : Theme.Panel2, selected ? GlassDrawing.Rim : Theme.Border, selected ? .25f : 0);
                else
                    using (var line = new Pen(Theme.Border))
                        e.Graphics.DrawLine(line, row.Left + 8, row.Bottom, row.Right - 8, row.Bottom);
            };
            list.MouseMove += delegate(object sender, MouseEventArgs e)
            {
                ListViewItem item = list.GetItemAt(e.X, e.Y);
                int next = item == null ? -1 : item.Index;
                if (hovered == next) return;
                hovered = next;
                list.Invalidate();
            };
            list.MouseLeave += delegate { hovered = -1; list.Invalidate(); };
            if (list.Name == "SessionsTable") return;
            int[] ideal = new int[list.Columns.Count];
            for (int i = 0; i < ideal.Length; i++) ideal[i] = list.Columns[i].Width;
            Action fit = delegate { FitColumns(list, ideal); };
            list.ClientSizeChanged += delegate { fit(); };
            list.HandleCreated += delegate { fit(); };
        }

        static void FitColumns(ListView list, int[] ideal)
        {
            if (ideal.Length == 0 || list.ClientSize.Width < 60) return;
            int available = Math.Max(1, list.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - 5);
            int desired = 0;
            foreach (int width in ideal) desired += width;
            int remaining = available;
            for (int i = 0; i < ideal.Length; i++)
            {
                int width = i == ideal.Length - 1 ? remaining : Math.Min(remaining, desired > available ?
                    Math.Max(1, ideal[i] * available / Math.Max(1, desired)) : ideal[i]);
                if (list.Columns[i].Width != width) list.Columns[i].Width = width;
                remaining -= width;
            }
        }

        static void DrawHeader(object sender, DrawListViewColumnHeaderEventArgs e)
        {
            using (var fill = new SolidBrush(Theme.Panel2)) e.Graphics.FillRectangle(fill, e.Bounds);
            using (var rule = new Pen(GlassDrawing.Rim))
                e.Graphics.DrawLine(rule, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
            Rectangle text = Rectangle.Inflate(e.Bounds, -11, 0);
            if (text.Width <= 0) return;
            TextRenderer.DrawText(e.Graphics, e.Header.Text, Theme.Bold, text, Theme.Muted,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        static void DrawCell(object sender, DrawListViewSubItemEventArgs e)
        {
            var list = (ListView)sender;
            var area = Rectangle.Inflate(e.Bounds, -10, 0);
            if (area.Width <= 0) return;
            var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
            if (list.Name == "SessionsTable")
            {
                if (e.ColumnIndex == 0 && e.Item.BackColor != Theme.Panel)
                {
                    var mark = new Rectangle(e.Bounds.X + 5, e.Bounds.Y + 8, 3, Math.Max(3, e.Bounds.Height - 16));
                    using (var ink = new SolidBrush(Tint.Shift(e.Item.BackColor, 48))) e.Graphics.FillRectangle(ink, mark);
                }
                if (e.ColumnIndex == 2 && !string.IsNullOrEmpty(e.SubItem.Text))
                {
                    Color status = e.SubItem.Text == "Running" ? Theme.Good :
                        e.SubItem.Text == "Failed" || e.SubItem.Text == "Left game" ? Theme.Bad : Theme.Muted;
                    int width = Math.Min(area.Width, TextRenderer.MeasureText(e.SubItem.Text, Theme.Small).Width + 17);
                    var badge = new Rectangle(area.Left, area.Top + (area.Height - 23) / 2, width, 23);
                    GlassDrawing.Surface(e.Graphics, badge, 10, Tint.Mix(Theme.Panel2, status, 0.10f), Tint.Mix(Theme.Border, status, 0.35f));
                    TextRenderer.DrawText(e.Graphics, e.SubItem.Text, Theme.Small, Rectangle.Inflate(badge, -6, 0), Theme.Text, flags);
                    return;
                }
            }
            Font textFont = e.ColumnIndex == 0 ? Theme.Bold : list.Font;
            TextRenderer.DrawText(e.Graphics, e.SubItem.Text, textFont, area, Theme.Text, flags);
        }
    }

    // Small factory helpers so the page code stays readable.
    public static class Ui
    {
        public static readonly ToolTip Tips = MakeTips();

        static ToolTip MakeTips()
        {
            ToolTip t = new ToolTip();
            t.OwnerDraw = true;
            t.InitialDelay = 250;
            t.ReshowDelay = 100;
            t.AutoPopDelay = 30000;
            t.ShowAlways = true;
            t.Popup += TipPopup;
            t.Draw += TipDraw;
            return t;
        }

        static void TipPopup(object sender, PopupEventArgs e)
        {
            ToolTip t = (ToolTip)sender;
            string text = e.AssociatedControl == null ? "" : t.GetToolTip(e.AssociatedControl);
            Size sz = TextRenderer.MeasureText(text, Theme.Base, new Size(360, 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
            e.ToolTipSize = new Size(sz.Width + 26, sz.Height + 20);
        }

        static void TipDraw(object sender, DrawToolTipEventArgs e)
        {
            using (SolidBrush b = new SolidBrush(Theme.Panel2)) e.Graphics.FillRectangle(b, e.Bounds);
            using (Pen p = new Pen(Theme.Accent)) e.Graphics.DrawRectangle(p, 0, 0, e.Bounds.Width - 1, e.Bounds.Height - 1);
            TextRenderer.DrawText(e.Graphics, e.ToolTipText, Theme.Base, new Rectangle(13, 10, e.Bounds.Width - 26, e.Bounds.Height - 20), Theme.Text,
                TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
        }

        public static Label Lbl(string text, string tag)
        {
            Label l = new Label();
            l.Text = text;
            l.AutoSize = true;
            l.Tag = tag;
            l.Font = tag == "section" ? Theme.Bold : (tag == "muted" ? Theme.Small : (tag == "title" ? Theme.Big : Theme.Base));
            return l;
        }

        // Fixed-width caption in front of a control, so inputs line up.
        public static Label Fld(string text, int width)
        {
            Label l = Lbl(text, "");
            l.AutoSize = false;
            l.Width = width;
            l.Height = 22;
            l.TextAlign = ContentAlignment.MiddleLeft;
            return l;
        }

        public static RoundButton Btn(string text, int width, EventHandler click, string kind)
        {
            RoundButton b = new RoundButton();
            b.Kind = kind ?? "";
            b.Tag = kind ?? "";
            b.Text = Lang.T(text);        // every button is translatable without touching call sites
            b.FitText(width);
            if (click != null) b.Click += click;
            return b;
        }

        public static RoundTextBox Txt(int width, string text)
        {
            RoundTextBox t = new RoundTextBox();
            t.Width = width;
            t.Text = text ?? "";
            return t;
        }

        public static NumericUpDown Num(int min, int max, int value, int width)
        {
            NumericUpDown n = new GlassNumberBox();
            n.Minimum = min;
            n.Maximum = max;
            n.Value = Math.Max(min, Math.Min(max, value));
            n.Width = width;
            n.Font = Theme.Base;
            return n;
        }

        public static CheckBox Chk(string text, bool value, string tip)
        {
            CheckBox c = new GlassCheckBox();
            c.Text = text;
            c.AutoSize = true;
            c.Checked = value;
            c.Font = Theme.Base;
            if (!string.IsNullOrEmpty(tip)) Tips.SetToolTip(c, tip);
            return c;
        }

        public static RadioButton Rad(string text, bool value, string tip)
        {
            RadioButton r = new GlassRadioButton();
            r.Text = text;
            r.AutoSize = true;
            r.Checked = value;
            r.Font = Theme.Base;
            if (!string.IsNullOrEmpty(tip)) Tips.SetToolTip(r, tip);
            return r;
        }

        public static DarkCombo Cmb(int width, params string[] items)
        {
            DarkCombo c = new DarkCombo();
            c.Width = width;
            foreach (string s in items) c.Items.Add(s);
            if (c.Items.Count > 0) c.SelectedIndex = 0;
            return c;
        }

        public static ContextMenuStrip Menu()
        {
            ContextMenuStrip m = new ContextMenuStrip();
            m.Renderer = new ToolStripProfessionalRenderer(new DarkColors());
            m.BackColor = Theme.Panel;
            m.ForeColor = Theme.Text;
            m.Font = Theme.Base;
            return m;
        }

        public static ToolStripMenuItem Item(string text, EventHandler click)
        {
            ToolStripMenuItem i = new ToolStripMenuItem(text);
            i.BackColor = Theme.Panel;
            i.ForeColor = Theme.Text;
            if (click != null) i.Click += click;
            return i;
        }
    }

    // Sequential top-to-bottom layout inside a scrolling panel.
    // Every function gets: its control(s), a round (i) with the long explanation, and one short line below.
    public class PageBuilder
    {
        readonly System.Collections.Generic.List<Action> layout = new System.Collections.Generic.List<Action>();
        readonly int preferredWidth;
        bool arranging;
        int left, contentWidth;

        public readonly Panel Host;
        public int Y = 20;
        public const int PadX = 32;

        public PageBuilder(Panel host, int width)
        {
            Host = host;
            preferredWidth = width;
            Host.AutoScroll = true;
            Host.SizeChanged += delegate { Reflow(); };
            Host.HandleCreated += delegate { Reflow(); };
            Host.VisibleChanged += delegate
            {
                if (!Host.Visible || !Host.IsHandleCreated) return;
                Reflow();
                Host.BeginInvoke(new Action(Reflow));
            };
            Reflow();
        }

        void Reflow()
        {
            if (arranging || Host.IsDisposed) return;
            arranging = true;
            Host.SuspendLayout();
            try
            {
                int width = Host.ClientSize.Width > PadX * 3 ? Host.ClientSize.Width : preferredWidth;
                left = width < 540 ? 16 : PadX;
                contentWidth = Math.Max(80, Math.Min(1056, width - 2 * left - SystemInformation.VerticalScrollBarWidth - 2));
                Y = 20;
                foreach (Action item in layout) item();
                Host.AutoScrollMinSize = new Size(0, Y + 10);

            }
            finally { Host.ResumeLayout(true); arranging = false; }
        }

        void Register(Action place, params Control[] controls)
        {
            layout.Add(place);
            Host.SuspendLayout();
            try
            {
                foreach (Control control in controls) Host.Controls.Add(control);
                place();
                Host.AutoScrollMinSize = new Size(0, Y + 10);
            }
            finally { Host.ResumeLayout(false); }
        }

        void Move(Control control, int x, int y)
        {
            Point offset = Host.AutoScrollPosition;
            control.Location = new Point(x + offset.X, y + offset.Y);
        }

        public void Title(string title, string subtitle)
        {
            var heading = new EditorialTitle(Lang.T(title).Replace("&&", "&"));
            Register(delegate
            {
                Move(heading, left, Y);
                Y += heading.Height + 12;
            }, heading);
            if (!string.IsNullOrEmpty(subtitle)) Note(subtitle);
        }

        public void Section(string text)
        {
            var label = Ui.Lbl(Lang.T(text), "section");
            label.Font = Theme.Metadata;
            var line = new Panel { Tag = "line", Height = 1 };
            Register(delegate
            {
                Y += 28;
                line.Width = contentWidth;
                Move(line, left, Y);
                Y += 13;
                Move(label, left, Y);
                Y += label.Height + 18;
            }, label, line);
        }

        public Label Note(string text)
        {
            Label label = Ui.Lbl(Lang.T(text), "muted");
            label.AutoSize = false;
            Register(delegate
            {
                label.Width = Math.Min(contentWidth, 720);
                Size bounds = TextRenderer.MeasureText(label.Text, label.Font, new Size(label.Width, int.MaxValue),
                    TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
                label.Height = Math.Max(label.Font.Height, bounds.Height) + 4;
                Move(label, left, Y);
                Y += label.Height + 8;
            }, label);
            return label;
        }

        void PlaceRow(Control[] controls, string tip, int gap)
        {
            var row = new System.Collections.Generic.List<Control>(controls);
            if (!string.IsNullOrEmpty(tip)) row.Add(new InfoIcon(tip));
            int[] preferred = row.ConvertAll(control => control.Width).ToArray();
            Register(delegate
            {
                int x = 0, rowHeight = 0;
                var line = new System.Collections.Generic.List<Control>();
                Action flush = delegate
                {
                    int offset = 0;
                    foreach (Control control in line)
                    {
                        Move(control, left + offset, Y + (rowHeight - control.Height) / 2);
                        offset += control.Width + 8;
                    }
                    Y += rowHeight + 8;
                    rowHeight = 0;
                    x = 0;
                    line.Clear();
                };
                for (int index = 0; index < row.Count; index++)
                {
                    Control control = row[index];
                    int width = Math.Max(1, Math.Min(preferred[index], contentWidth));
                    if (!control.AutoSize)
                    {
                        control.MaximumSize = new Size(contentWidth, 10000);
                        control.Width = width;
                    }
                    else if (control is Label || control is CheckBox || control is RadioButton)
                    {
                        control.MaximumSize = new Size(contentWidth, 10000);
                    }
                    if (line.Count > 0 && x + control.Width > contentWidth) flush();
                    line.Add(control);
                    x += Math.Min(control.Width, contentWidth) + 8;
                    rowHeight = Math.Max(rowHeight, control.Height);
                }
                if (line.Count > 0) flush();
                Y += gap;
            }, row.ToArray());
        }

        public void Row(params Control[] controls) { PlaceRow(controls, null, 2); }

        public void Opt(string description, string tip, params Control[] controls)
        {
            PlaceRow(controls, tip, 3);
            if (string.IsNullOrEmpty(tip) && !string.IsNullOrEmpty(description)) Note(description);
        }

        public void RowTip(string tip, params Control[] controls) { PlaceRow(controls, tip, 2); }

        public void Hint(string text, string tip)
        {
            PlaceRow(new Control[] { Ui.Lbl(Lang.T(text), "muted") }, tip, 1);
        }

        public void Add(Control control)
        {
            int preferred = control.Width;
            Register(delegate
            {
                control.Width = Math.Min(preferred >= preferredWidth - 2 * PadX ? contentWidth : preferred, contentWidth);
                Move(control, left, Y);
                Y += control.Height + 10;
            }, control);
        }

        public void Gap(int amount) { Register(delegate { Y += amount; }); }
    }
}
