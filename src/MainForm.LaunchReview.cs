using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace RobloxMultiHub
{
    partial class MainForm
    {
        List<QueueEntry> ReviewLaunch(List<QueueEntry> candidates)
        {
            using (var dialog = new Form
            {
                Text = "Launch review",
                StartPosition = FormStartPosition.CenterParent,
                ClientSize = new Size(820, 410),
                MinimumSize = new Size(660, 300),
                MinimizeBox = false,
                MaximizeBox = false
            })
            using (var grid = new GlassReviewGrid
            {
                Dock = DockStyle.Fill,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                RowHeadersVisible = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                EnableHeadersVisualStyles = false,
                BackgroundColor = Theme.Panel,
                BorderStyle = BorderStyle.None
            })
            {
                grid.DefaultCellStyle.BackColor = Theme.Panel;
                grid.DefaultCellStyle.ForeColor = Theme.Text;
                grid.DefaultCellStyle.SelectionBackColor = Theme.Sel;
                grid.DefaultCellStyle.SelectionForeColor = Theme.Text;
                grid.ColumnHeadersDefaultCellStyle.BackColor = Theme.Panel2;
                grid.ColumnHeadersDefaultCellStyle.ForeColor = Theme.Text;
                grid.Columns.Add("account", "Account");
                grid.Columns.Add("target", "Destination");
                grid.Columns.Add("status", "Status");
                grid.Columns.Add("override", "New Place ID (optional)");
                grid.Columns.Add(new DataGridViewCheckBoxColumn { Name = "include", HeaderText = "Launch", FillWeight = 55, DefaultCellStyle = new DataGridViewCellStyle { Alignment = DataGridViewContentAlignment.MiddleCenter } });
                for (int column = 0; column < 3; column++) grid.Columns[column].ReadOnly = true;
                foreach (DataGridViewColumn column in grid.Columns) column.SortMode = DataGridViewColumnSortMode.NotSortable;

                var footer = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 46, FlowDirection = FlowDirection.RightToLeft };
                Button cancel = Ui.Btn("Back", 75, delegate { dialog.DialogResult = DialogResult.Cancel; }, "");
                var ready = new List<QueueEntry>();
                Button fixLogin = Ui.Btn("Fix selected login", 137, null, "");
                Button launch = Ui.Btn("Launch ready accounts", 172, delegate
                {
                    grid.EndEdit();
                    ready.Clear();
                    for (int i = 0; i < candidates.Count; i++)
                    {
                        QueueEntry entry = candidates[i];
                        if (Equals(grid.Rows[i].Cells[4].Value, true) && ReviewIssue(entry.Account, ReviewDestination(grid.Rows[i], entry)) == null)
                            ready.Add(new QueueEntry { Account = entry.Account, Destination = ReviewDestination(grid.Rows[i], entry) });
                    }
                    if (ready.Count > 0) dialog.DialogResult = DialogResult.OK;
                }, "");
                Action refresh = delegate
                {
                    int count = 0;
                    for (int i = 0; i < candidates.Count; i++)
                    {
                        DataGridViewRow row = grid.Rows[i];
                        QueueEntry entry = candidates[i];
                        LaunchSpec destination = ReviewDestination(row, entry);
                        string issue = ReviewIssue(entry.Account, destination);
                        row.Cells[1].Value = destination == null ? "Choose a Place ID" : destination.Describe();
                        row.Cells[2].Value = issue ?? "Ready";
                        if (issue == null && Equals(row.Cells[4].Value, true)) count++;
                    }
                    launch.Enabled = count > 0;
                    launch.Text = "Launch ready (" + count + ")";
                };
                foreach (QueueEntry entry in candidates) grid.Rows.Add(AppState.Name(entry.Account), "", "", "", entry.IncludeByDefault);
                grid.CellValueChanged += delegate(object sender, DataGridViewCellEventArgs args)
                {
                    if (args.RowIndex >= 0 && args.ColumnIndex >= 3) refresh();
                };
                footer.Controls.Add(cancel);
                footer.Controls.Add(launch);
                footer.Controls.Add(fixLogin);
                grid.CurrentCellDirtyStateChanged += delegate
                {
                    if (grid.IsCurrentCellDirty && grid.CurrentCell is DataGridViewCheckBoxCell)
                        grid.CommitEdit(DataGridViewDataErrorContexts.Commit);
                };
                fixLogin.Click += delegate
                {
                    if (grid.CurrentRow == null) return;
                    Account account = candidates[grid.CurrentRow.Index].Account;
                    if (!Dialogs.EditAccounts(dialog, new List<Account> { account })) return;
                    Store.SaveAccounts();
                    RefreshAccountList();
                    refresh();
                };
                dialog.Padding = new Padding(16);
                dialog.Controls.Add(grid);
                dialog.Controls.Add(footer);
                dialog.CancelButton = cancel;
                Theme.Apply(dialog);
                refresh();
                return dialog.ShowDialog(this) == DialogResult.OK ? ready : new List<QueueEntry>();
            }
        }

        static LaunchSpec ReviewDestination(DataGridViewRow row, QueueEntry entry)
        {
            string value = (Convert.ToString(row.Cells[3].Value) ?? "").Trim();
            if (value.Length == 0) return entry.Destination;
            long place = Util.ParsePlaceId(value);
            return place > 0 ? new LaunchSpec { Kind = "Game", PlaceId = place } : null;
        }

        static string ReviewIssue(Account account, LaunchSpec destination)
        {
            if (Launcher.Instances.Any(i => i.Account.Id == account.Id && Launcher.IsAlive(i.Pid)))
                return "Already running";
            LiveInfo live = AppState.Live(account);
            if (live.Locked) return "Account locked";
            if (live.CookieBad || account.LoginLost || string.IsNullOrWhiteSpace(account.Cookie)) return "Sign in again from Accounts";
            if (destination == null) return "Enter a valid Place ID";
            return null;
        }
    }
}
