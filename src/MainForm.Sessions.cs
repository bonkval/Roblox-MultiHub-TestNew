using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace RobloxMultiHub
{
    partial class MainForm
    {
        ListView sessionRows;
        TextBox sessionSearch;
        ComboBox sessionGroups;
        CheckBox sessionCompact;
        Label sessionDetail;

        void BuildSessionsPage()
        {
            Panel page = NewPage("Sessions");
            page.Padding = new Padding(12);
            var top = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 70, WrapContents = true };
            var title = Ui.Lbl("Sessions", "title");
            title.Width = 120;
            sessionSearch = new TextBox { Width = 150, AccessibleName = "Find account" };
            sessionGroups = new ComboBox { Width = 130, DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "Account group" };
            sessionCompact = new CheckBox { Text = "Compact", AutoSize = true };
            top.Controls.Add(title);
            top.Controls.Add(sessionSearch);
            top.Controls.Add(sessionGroups);
            top.Controls.Add(sessionCompact);
            sessionSearch.TextChanged += delegate { RefreshSessions(); };
            sessionGroups.DropDown += delegate { RefreshSessionGroups(); };
            sessionGroups.SelectedIndexChanged += delegate { RefreshSessions(); };
            sessionCompact.CheckedChanged += delegate
            {
                sessionRows.Font = sessionCompact.Checked ? Theme.Small : Theme.Base;
                sessionRows.Columns[3].Width = sessionCompact.Checked ? 0 : 65;
            };

            var footer = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 72, WrapContents = true };
            footer.Controls.Add(Ui.Btn("Launch", 74, delegate { WithSession(LaunchOne); }, ""));
            footer.Controls.Add(Ui.Btn("Focus", 65, delegate { WithSession(FocusSession); }, ""));
            footer.Controls.Add(Ui.Btn("Stop", 65, delegate { WithSession(StopAccount); }, ""));
            sessionDetail = Ui.Lbl("", "muted");
            sessionDetail.Margin = new Padding(8, 8, 0, 0);
            footer.Controls.Add(sessionDetail);

            sessionRows = new ListView
            {
                Dock = DockStyle.Fill, View = View.Details, MultiSelect = false,
                FullRowSelect = true, HideSelection = false, Tag = "rows"
            };
            sessionRows.Columns.Add("Account", 120);
            sessionRows.Columns.Add("Game", 122);
            sessionRows.Columns.Add("Status", 100);
            sessionRows.Columns.Add("CPU", 65);
            sessionRows.Columns.Add("RAM", 75);
            sessionRows.SelectedIndexChanged += delegate { UpdateSessionDetail(); };
            sessionRows.DoubleClick += delegate { WithSession(FocusSession); };
            page.Controls.Add(sessionRows);
            page.Controls.Add(footer);
            page.Controls.Add(top);
            RefreshSessionGroups();
        }

        void RefreshSessionGroups()
        {
            string selected = sessionGroups.SelectedItem as string;
            string[] groups = new[] { "All groups" }.Concat(Store.Accounts.Select(a => a.Group)
                .Where(g => !string.IsNullOrWhiteSpace(g)).Distinct().OrderBy(g => g)).ToArray();
            if (sessionGroups.Items.Cast<string>().SequenceEqual(groups)) return;
            sessionGroups.Items.Clear();
            sessionGroups.Items.AddRange(groups);
            sessionGroups.SelectedIndex = Math.Max(0, Array.IndexOf(groups, selected));
        }

        static Instance SessionInstance(Account account)
        {
            return Launcher.Instances.LastOrDefault(i => i.Account.Id == account.Id && Launcher.IsAlive(i.Pid));
        }

        void RefreshSessions()
        {
            if (sessionRows == null || sessionRows.IsDisposed) return;
            string query = sessionSearch.Text.Trim();
            string group = sessionGroups.SelectedIndex > 0 ? sessionGroups.SelectedItem as string : null;
            string selected = SelectedSessionId();
            var accounts = Store.Accounts.Where(a => (group == null || a.Group == group) &&
                (query.Length == 0 || (AppState.Name(a) + " " + a.Username + " " + a.Group).IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0));
            sessionRows.BeginUpdate();
            try
            {
                int index = 0;
                foreach (Account account in accounts)
                {
                    Instance instance = SessionInstance(account);
                    QueueEntry entry = batch.LastOrDefault(e => e.Account.Id == account.Id);
                    LaunchSpec target = instance != null ? instance.Spec : entry != null ? entry.Destination : SavedSpec(account);
                    LiveInfo live = AppState.Live(account);
                    string state = instance != null ? "Running" :
                        live.Locked ? "Locked" : live.CookieBad ? "Sign in again" :
                        entry != null && entry.State != "Running" ? entry.State : "Stopped";
                    UsageSample usage = null;
                    if (instance != null) UsageMonitor.Samples.TryGetValue(instance.Pid, out usage);
                    string[] values = { AppState.Name(account), target == null ? "" : target.Describe(), state,
                        usage == null ? "" : usage.Cpu.ToString("0.0") + "%",
                        usage == null ? "" : (usage.Ram / 1048576).ToString() + " MB" };
                    ListViewItem row;
                    if (index == sessionRows.Items.Count) row = sessionRows.Items.Add(new ListViewItem(values));
                    else
                    {
                        row = sessionRows.Items[index];
                        for (int col = 0; col < values.Length; col++)
                            if (row.SubItems[col].Text != values[col]) row.SubItems[col].Text = values[col];
                    }
                    row.Tag = account;
                    row.Selected = selected == account.Id;
                    index++;
                }
                while (sessionRows.Items.Count > index) sessionRows.Items.RemoveAt(sessionRows.Items.Count - 1);
            }
            finally { sessionRows.EndUpdate(); }
            UpdateSessionDetail();
        }

        string SelectedSessionId()
        {
            if (sessionRows.SelectedItems.Count == 0) return null;
            Account account = sessionRows.SelectedItems[0].Tag as Account;
            return account == null ? null : account.Id;
        }

        void WithSession(Action<Account> action)
        {
            string id = SelectedSessionId();
            Account account = Store.Accounts.FirstOrDefault(a => a.Id == id);
            if (account != null) action(account);
        }

        void UpdateSessionDetail()
        {
            sessionDetail.Text = "";
            WithSession(delegate(Account account)
            {
                Instance instance = SessionInstance(account);
                UsageSample usage;
                if (instance != null && UsageMonitor.Samples.TryGetValue(instance.Pid, out usage))
                    sessionDetail.Text = "GPU " + usage.Gpu.ToString("0.0") + "%";
            });
        }

        void FocusSession(Account account)
        {
            Instance instance = SessionInstance(account);
            if (instance == null) return;
            WinInfo window = WindowLayout.FindRobloxWindows().FirstOrDefault(w => w.Pid == instance.Pid && w.HasWindow);
            if (window == null) { AddLog("The window for " + AppState.Name(account) + " is still starting."); return; }
            if (window.Minimized) Native.ShowWindow(window.Hwnd, Native.SW_RESTORE);
            Native.ForceForeground(window.Hwnd);
        }
    }
}
