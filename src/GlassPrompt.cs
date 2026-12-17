using System;
using System.Drawing;
using System.Windows.Forms;

namespace RobloxMultiHub
{
    internal static class GlassPrompt
    {
        internal static DialogResult Show(string message, string title = "ValMultiRBX",
            MessageBoxButtons buttons = MessageBoxButtons.OK, MessageBoxIcon icon = MessageBoxIcon.None)
        {
            return Show(null, message, title, buttons, icon);
        }

        internal static DialogResult Show(IWin32Window owner, string message, string title = "ValMultiRBX",
            MessageBoxButtons buttons = MessageBoxButtons.OK, MessageBoxIcon icon = MessageBoxIcon.None)
        {
            Rectangle work = owner == null ? Screen.PrimaryScreen.WorkingArea : Screen.FromHandle(owner.Handle).WorkingArea;
            int width = Math.Min(570, Math.Max(300, work.Width - 36));
            int paragraphHeight = TextRenderer.MeasureText(message, Theme.Base, new Size(width - 56, 10000),
                TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height + 12;
            int height = Math.Min(Math.Max(174, paragraphHeight + 114), Math.Max(150, work.Height - 70));
            using (var dialog = new Form
            {
                Text = title, AccessibleName = title, ClientSize = new Size(width, height),
                FormBorderStyle = FormBorderStyle.None, ShowInTaskbar = false,
                StartPosition = owner == null ? FormStartPosition.CenterScreen : FormStartPosition.CenterParent
            })
            using (var shape = Shapes.Round(new Rectangle(Point.Empty, dialog.ClientSize), 18))
            {
                dialog.Region = new Region(shape);
                var surface = new RoundPanel { Dock = DockStyle.Fill, Radius = 18, GlassSurface = true, Tag = "card",
                    Padding = new Padding(23, 17, 23, 16) };
                var heading = Ui.Lbl(title, "");
                heading.Font = Theme.Big;
                heading.AutoEllipsis = true;
                heading.AutoSize = false;
                heading.Height = 42;
                heading.Dock = DockStyle.Top;
                if (icon == MessageBoxIcon.Warning) heading.Tag = "warn";
                if (icon == MessageBoxIcon.Error) heading.Tag = "bad";
                var footer = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 42,
                    FlowDirection = FlowDirection.RightToLeft, WrapContents = false, Tag = "card" };
                var body = new TextBox { Dock = DockStyle.Fill, ReadOnly = true, Multiline = true,
                    Text = message, BorderStyle = BorderStyle.None, WordWrap = true, Font = Theme.Base,
                    ScrollBars = paragraphHeight + 114 > height ? ScrollBars.Vertical : ScrollBars.None, Tag = "log",
                    TabStop = false, AccessibleName = "Message" };

                DialogResult[] options = buttons == MessageBoxButtons.YesNoCancel ?
                    new[] { DialogResult.Yes, DialogResult.No, DialogResult.Cancel } :
                    buttons == MessageBoxButtons.YesNo ? new[] { DialogResult.Yes, DialogResult.No } :
                    buttons == MessageBoxButtons.OKCancel ? new[] { DialogResult.OK, DialogResult.Cancel } :
                    new[] { DialogResult.OK };
                for (int index = 0; index < options.Length; index++)
                {
                    DialogResult result = options[index];
                    var button = Ui.Btn(result == DialogResult.OK ? "OK" : result.ToString(), 76, null, index == 0 ? "primary" : "");
                    button.DialogResult = result;
                    footer.Controls.Add(button);
                    if (index == 0) dialog.AcceptButton = button;
                    if (index == options.Length - 1) dialog.CancelButton = button;
                }
                surface.Controls.Add(body);
                surface.Controls.Add(footer);
                surface.Controls.Add(heading);
                dialog.Controls.Add(surface);
                Theme.Apply(dialog);
                return owner == null ? dialog.ShowDialog() : dialog.ShowDialog(owner);
            }
        }
    }
}
