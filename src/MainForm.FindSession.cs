using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace RobloxMultiHub
{
    partial class MainForm
    {
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData != (Keys.Control | Keys.K)) return base.ProcessCmdKey(ref msg, keyData);
            ShowSessionFinder();
            return true;
        }

        void ShowSessionFinder()
        {
            using (var picker = new Form
            {
                Text = "Find and switch accounts",
                StartPosition = FormStartPosition.CenterParent,
                ClientSize = new Size(460, 340),
                ShowInTaskbar = false,
                MinimizeBox = false,
                MaximizeBox = false
            })
            {
                var search = new TextBox { Dock = DockStyle.Top, AccessibleName = "Username, alias, or group" };
                var results = new ListBox { Dock = DockStyle.Fill };
                var matches = Store.Accounts.ToList();
                Account chosen = null;
                Action select = delegate
                {
                    if (results.SelectedIndex < 0) return;
                    chosen = matches[results.SelectedIndex];
                    picker.DialogResult = DialogResult.OK;
                };
                Action refresh = delegate
                {
                    string query = search.Text.Trim();
                    matches = Store.Accounts.Where(a => (AppState.Name(a) + " " + a.Username + " " + a.Group)
                        .IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0).OrderBy(a => AppState.Name(a)).ToList();
                    results.Items.Clear();
                    foreach (Account account in matches)
                    {
                        Instance instance = SessionInstance(account);
                        string state = instance == null ? "Stopped" : IsSessionParked(instance) ? "Parked" : "Running";
                        results.Items.Add(AppState.Name(account) + "   " + state);
                    }
                    if (results.Items.Count > 0) results.SelectedIndex = 0;
                };
                search.TextChanged += delegate { refresh(); };
                search.KeyDown += delegate(object sender, KeyEventArgs e)
                {
                    if (e.KeyCode == Keys.Down && results.Items.Count > 0) { results.Focus(); e.SuppressKeyPress = true; }
                };
                results.DoubleClick += delegate { select(); };
                Button open = Ui.Btn("Open account", 115, delegate { select(); }, "");
                Button close = Ui.Btn("Back", 75, delegate { picker.DialogResult = DialogResult.Cancel; }, "");
                var footer = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 43, FlowDirection = FlowDirection.RightToLeft };
                footer.Controls.Add(open);
                footer.Controls.Add(close);
                picker.Controls.Add(results);
                picker.Controls.Add(search);
                picker.Controls.Add(footer);
                picker.AcceptButton = open;
                picker.CancelButton = close;
                Theme.Apply(picker);
                refresh();
                picker.ActiveControl = search;
                if (picker.ShowDialog(this) != DialogResult.OK || chosen == null) return;
                if (SessionInstance(chosen) != null) FocusSession(chosen);
                else OpenSessionDetails(chosen);
            }
        }

        void OpenSessionDetails(Account account)
        {
            attentionOnly = false;
            ShowPage("Sessions");
            sessionSelection.Clear();
            sessionSearch.Text = "";
            sessionGroups.SelectedIndex = 0;
            RefreshSessions();
            foreach (ListViewItem row in sessionRows.Items)
            {
                if (((Account)row.Tag).Id != account.Id) continue;
                row.Selected = true;
                row.Focused = true;
                row.EnsureVisible();
                sessionRows.Focus();
                break;
            }
        }
    }
}
