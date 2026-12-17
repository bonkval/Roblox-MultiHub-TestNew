using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace RobloxMultiHub
{
    partial class MainForm
    {
        ListView sessionRows;
        RoundTextBox sessionSearch;
        SessionEmptyState sessionEmpty;
        ComboBox sessionGroups;
        RoundButton sessionCompact;
        bool compactSessions;
        Label sessionDetail;
        Label sessionDetailTitle;
        readonly ClientActivity clientActivity = new ClientActivity();
        Panel sessionDetailPanel;
        bool sessionDetailsHidden;
        Button sessionResolve;
        Label sessionSelectionCount;
        bool refreshingSessionRows;
        readonly System.Collections.Generic.HashSet<string> sessionSelection =
            new System.Collections.Generic.HashSet<string>();
        Button attentionButton;
        bool attentionOnly;
        readonly System.Collections.Generic.Dictionary<string, LaunchSpec> exitedSessions =
            new System.Collections.Generic.Dictionary<string, LaunchSpec>();

        void BuildSessionsPage()
        {
            Panel page = NewPage("Sessions");
            page.Padding = new Padding(28, 20, 28, 16);
            var top = SessionToolbar(DockStyle.Top);
            var title = new EditorialTitle("Sessions") { Dock = DockStyle.Top, AutoSize = false, Height = 75 };
            sessionSearch = Ui.Txt(166, "");
            sessionSearch.AccessibleName = "Find account";
            sessionSearch.Cue = "Search accounts";
            sessionGroups = new DarkCombo { Width = 136, DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "Account group" };
            sessionCompact = Ui.Btn("Compact", 91, null, "toggle");
            sessionCompact.Active = compactSessions;
            sessionCompact.AccessibleName = "Compact session rows";
            Ui.Tips.SetToolTip(sessionCompact, "Show a denser session grid");

            top.Controls.Add(sessionSearch);
            top.Controls.Add(sessionGroups);
            top.Controls.Add(Ui.Btn("Group style", 87, delegate { EditSessionGroupStyle(); }, ""));
            top.Controls.Add(sessionCompact);
            attentionButton = Ui.Btn("Needs attention", 160, delegate
            {
                attentionOnly = !attentionOnly;
                RefreshSessions();
            }, "");
            top.Controls.Add(attentionButton);
            top.Controls.Add(Ui.Btn("Compare RAM", 112, delegate { WithSession(CompareSessionMemory); }, ""));
            top.Controls.Add(Ui.Btn("Tiny tiles", 82, delegate { TileVisibleSessions(); }, ""));
            top.Controls.Add(Ui.Btn("Undo layout", 96, delegate { UndoLayout(); }, ""));
            sessionSearch.TextChanged += delegate { RefreshSessions(); };
            sessionGroups.DropDown += delegate { RefreshSessionGroups(); };
            sessionGroups.SelectedIndexChanged += delegate { RefreshSessions(); };
            sessionCompact.Click += delegate
            {
                compactSessions = !compactSessions;
                sessionCompact.Active = compactSessions;
                sessionCompact.Invalidate();
                sessionRows.Font = compactSessions ? Theme.Small : Theme.Base;
                FitSessionColumns();
            };

            var footer = SessionToolbar(DockStyle.Bottom);
            sessionSelectionCount = Ui.Lbl("0 selected", "muted");
            sessionSelectionCount.Margin = new Padding(5, 9, 8, 0);
            footer.Controls.Add(sessionSelectionCount);
            footer.Controls.Add(Ui.Btn("Select visible", 100, delegate
            {
                foreach (ListViewItem row in sessionRows.Items) row.Selected = true;
            }, ""));
            footer.Controls.Add(Ui.Btn("Clear selection", 106, delegate
            {
                sessionSelection.Clear();
                RefreshSessions();
            }, ""));
            footer.Controls.Add(Ui.Btn("Launch", 74, delegate { WithSession(LaunchOne); }, "primary"));
            footer.Controls.Add(Ui.Btn("Focus", 65, delegate { WithSession(FocusSession); }, ""));
            footer.Controls.Add(Ui.Btn("Park selected", 102, delegate { ParkSessionSelection(); }, ""));
            footer.Controls.Add(Ui.Btn("Restore selected", 110, delegate { RestoreSessionSelection(); }, ""));
            footer.Controls.Add(Ui.Btn("Retry selected", 104, delegate { RetrySessionSelection(); }, ""));
            footer.Controls.Add(Ui.Btn("Park group", 90, delegate { ParkGroup(); }, ""));
            footer.Controls.Add(Ui.Btn("Stop", 65, delegate { WithSession(StopAccount); }, ""));
            sessionResolve = Ui.Btn("Resolve", 103, delegate { WithSession(ResolveSessionIssue); }, "");
            footer.Controls.Add(sessionResolve);
            footer.Controls.Add(Ui.Btn("Another server", 110, delegate { WithSession(JoinAnotherServer); }, ""));
            footer.Controls.Add(Ui.Btn("Peek", 62, delegate { WithSession(PeekSession); }, ""));


            sessionRows = new BufferedListView
            {
                Name = "SessionsTable", Dock = DockStyle.Fill, View = View.Details, MultiSelect = true,
                FullRowSelect = true, HideSelection = false, Tag = "rows"
            };
            sessionRows.Columns.Add("Account", 155);
            sessionRows.Columns.Add("Game", 190);
            sessionRows.Columns.Add("Status", 100);
            sessionRows.Columns.Add("CPU", 65);
            sessionRows.Columns.Add("RAM", 83);
            sessionRows.Columns.Add("Uptime", 72);
            sessionRows.Columns.Add("No input", 77);
            ListStyle.Attach(sessionRows);
            sessionRows.SizeChanged += delegate { FitSessionColumns(); };
            sessionRows.HandleCreated += delegate { FitSessionColumns(); };
            sessionRows.ItemSelectionChanged += delegate(object sender, ListViewItemSelectionChangedEventArgs e)
            {
                Account account = e.Item.Tag as Account;
                if (refreshingSessionRows || account == null) return;
                if (e.IsSelected) sessionSelection.Add(account.Id);
                else sessionSelection.Remove(account.Id);
                UpdateSelectionLabel();
                UpdateSessionDetail();
            };
            sessionRows.DoubleClick += delegate { WithSession(FocusSession); };
            BuildSessionWindowMenu();
            footer.Controls.Add(Ui.Btn("Details", 72, delegate
            {
                sessionDetailsHidden = !sessionDetailsHidden;
                sessionDetailPanel.Visible = !sessionDetailsHidden;
            }, ""));
            sessionDetailPanel = new RoundPanel { Dock = DockStyle.Right, Width = 230, Padding = new Padding(22, 18, 15, 18), Tag = "inset", Radius = 14, GlassSurface = true,
                Visible = !sessionDetailsHidden };
            sessionDetailTitle = Ui.Lbl("Session details", "cardname");
            sessionDetailTitle.Dock = DockStyle.Top;
            sessionDetailTitle.Height = 27;
            sessionDetailTitle.AutoSize = false;
            sessionDetail = Ui.Lbl("Select an account to see details.", "muted");
            sessionDetail.AutoSize = false;
            sessionDetail.Dock = DockStyle.Fill;
            sessionDetailPanel.Controls.Add(sessionDetail);
            sessionDetailPanel.Controls.Add(sessionDetailTitle);
            var table = new RoundPanel { Dock = DockStyle.Fill, Radius = 15, GlassSurface = true, Padding = new Padding(7), Tag = "card" };
            table.Controls.Add(sessionRows);
            sessionEmpty = new SessionEmptyState { Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right };
            table.Controls.Add(sessionEmpty);
            table.SizeChanged += delegate
            {
                int header = TextRenderer.MeasureText("Account", Theme.Bold).Height + 8;
                sessionEmpty.Bounds = new Rectangle(7, header + 7, Math.Max(0, table.ClientSize.Width - 14),
                    Math.Max(0, table.ClientSize.Height - header - 14));
            };
            sessionEmpty.BringToFront();
            page.Controls.Add(table);
            page.Controls.Add(sessionDetailPanel);
            page.Controls.Add(footer);
            page.Controls.Add(top);
            page.Controls.Add(title);
            BuildWorkspaceBar(page);
            RefreshWorkspaceBar();
            RefreshSessionGroups();
        }

        void RefreshSessionGroups()
        {
            string selected = sessionGroups.SelectedItem as string;
            string[] groups = new[] { "All groups" }.Concat(Store.Accounts.Select(a => a.Group)
                .Where(g => !string.IsNullOrWhiteSpace(g)).Distinct().OrderByDescending(g => g == Store.Settings.FavoriteGroup).ThenBy(g => g)).ToArray();
            if (sessionGroups.Items.Cast<string>().SequenceEqual(groups)) return;
            sessionGroups.Items.Clear();
            sessionGroups.Items.AddRange(groups);
            sessionGroups.SelectedIndex = Math.Max(0, Array.IndexOf(groups, selected));
        }

        void EditSessionGroupStyle()
        {
            string group = sessionGroups.SelectedIndex > 0 ? sessionGroups.SelectedItem as string : null;
            if (group == null) { AddLog("Choose a group to set its color or pin it."); return; }
            var settings = Store.Settings;
            if (settings.GroupColors == null) settings.GroupColors = new System.Collections.Generic.Dictionary<string, string>();
            using (var dialog = new Form { Text = group, ClientSize = new Size(300, 140), StartPosition = FormStartPosition.CenterParent })
            {
                var swatch = Ui.Cmb(180, new[] { "Default" }.Concat(Theme.AccentNames).ToArray());
                string saved;
                swatch.SelectedIndex = settings.GroupColors.TryGetValue(group, out saved) ?
                    Math.Max(0, swatch.Items.IndexOf(saved)) : 0;
                var pin = Ui.Chk("Pin as favorite group", settings.FavoriteGroup == group, null);
                var body = new FlowLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(10),
                    FlowDirection = FlowDirection.TopDown, WrapContents = false };
                body.Controls.Add(swatch);
                body.Controls.Add(pin);
                body.Controls.Add(Ui.Btn("Save", 75, delegate { dialog.DialogResult = DialogResult.OK; }, "primary"));
                dialog.Controls.Add(body);
                Theme.Apply(dialog);
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                if (swatch.SelectedIndex <= 0) settings.GroupColors.Remove(group);
                else settings.GroupColors[group] = swatch.SelectedItem.ToString();
                if (pin.Checked) settings.FavoriteGroup = group;
                else if (settings.FavoriteGroup == group) settings.FavoriteGroup = "";
                Store.SaveSettings();
                RefreshSessionGroups();
                RefreshSessions();
            }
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
            sessionSelection.RemoveWhere(id => !Store.Accounts.Any(a => a.Id == id));
            int attentionCount = Store.Accounts.Count(a => SessionIssue(a) != null);
            attentionButton.Text = attentionOnly ? "Show all sessions" : "Needs attention (" + attentionCount + ")";
            var accounts = Store.Accounts.Where(a => (!attentionOnly || SessionIssue(a) != null) && (group == null || a.Group == group) &&
                (query.Length == 0 || (AppState.Name(a) + " " + a.Username + " " + a.Group).IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0));
            refreshingSessionRows = true;
            sessionRows.BeginUpdate();
            try
            {
                int index = 0;
                foreach (Account account in accounts)
                {
                    Instance instance = SessionInstance(account);
                    QueueEntry entry = batch.LastOrDefault(e => e.Account.Id == account.Id);
                    LaunchSpec target = instance != null ? instance.Spec : entry != null ? entry.Destination : SavedSpec(account);
                    string issue = SessionIssue(account);
                    string state = instance != null ? (issue ?? (IsSessionParked(instance) ? "Parked" : "Running")) :
                        issue != null ? issue :
                        entry != null && entry.State != "Running" ? entry.State : closedSessions.ContainsKey(account.Id) ? "Closed for later" : "Stopped";
                    UsageSample usage = null;
                    if (instance != null) UsageMonitor.Samples.TryGetValue(instance.Pid, out usage);
                    string[] values = { AppState.Name(account), target == null ? "" : target.Describe(), state,
                        usage == null ? "" : usage.Cpu.ToString("0.0") + "%",
                        usage == null ? "" : (usage.Ram / 1048576).ToString() + " MB",
                        instance == null ? "" : ActivityTime(DateTime.Now - instance.Started),
                        instance == null || !clientActivity.Available ? "" : ActivityTime(clientActivity.IdleFor(instance)) + (clientActivity.IdleFor(instance) >= ClientIdleThreshold ? " idle" : "") };
                    ListViewItem row;
                    if (index == sessionRows.Items.Count) row = sessionRows.Items.Add(new ListViewItem(values));
                    else
                    {
                        row = sessionRows.Items[index];
                        for (int col = 0; col < values.Length; col++)
                            if (row.SubItems[col].Text != values[col]) row.SubItems[col].Text = values[col];
                    }
                    row.Tag = account;
                    row.BackColor = Theme.Panel;
                    string swatch;
                    if (!string.IsNullOrWhiteSpace(account.Group) && Store.Settings.GroupColors != null &&
                        Store.Settings.GroupColors.TryGetValue(account.Group, out swatch))
                        row.BackColor = Theme.DarkSwatch(swatch);
                    row.Selected = sessionSelection.Contains(account.Id);
                    index++;
                }
                while (sessionRows.Items.Count > index) sessionRows.Items.RemoveAt(sessionRows.Items.Count - 1);
            }
            finally { sessionRows.EndUpdate(); refreshingSessionRows = false; }
            UpdateSelectionLabel();
            FitSessionColumns();
            sessionEmpty.SetState(sessionRows.Items.Count == 0, Store.Accounts.Count == 0);
            UpdateSessionDetail();
        }

        static string ActivityTime(TimeSpan duration)
        {
            if (duration < TimeSpan.Zero) duration = TimeSpan.Zero;
            return duration.TotalHours >= 1 ? ((int)duration.TotalHours) + "h " + duration.Minutes + "m" :
                duration.Minutes + "m " + duration.Seconds + "s";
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
            sessionResolve.Text = "Resolve";
            sessionDetailTitle.Text = "Session details";
            sessionDetail.Text = "Select an account to see details.";
            WithSession(delegate(Account account)
            {
                sessionDetailTitle.Text = AppState.Name(account);
                string issue = SessionIssue(account);
                sessionResolve.Text = issue == "Sign in again" ? "Sign in again" :
                    issue == "Left game" ? "Restart client" : issue == "Launch failed" || issue == "Client exited" ? "Retry" : "Resolve";
                Instance instance = SessionInstance(account);
                QueueEntry entry = batch.LastOrDefault(e => e.Account.Id == account.Id);
                LaunchSpec target = instance != null ? instance.Spec : entry != null ? entry.Destination : SavedSpec(account);
                sessionDetail.Text = (target == null ? "No game selected" : target.Describe()) + Environment.NewLine +
                    (SessionIssue(account) ?? (entry == null ? (instance == null ? "Stopped" : "Running") : entry.State));
                UsageSample usage;
                if (instance != null && UsageMonitor.Samples.TryGetValue(instance.Pid, out usage))
                {
                    var history = UsageMonitor.PrivateHist.ContainsKey(instance.Pid) ? UsageMonitor.PrivateHist[instance.Pid] : null;
                    string trend = "";
                    if (history != null && history.Count >= 10)
                    {
                        double change = history.Skip(history.Count - 5).Average() - history.Take(5).Average();
                        trend = "  |  " + change.ToString("+0;-0;0") + " MB recently";
                        if ((DateTime.Now - instance.Started).TotalMinutes >= 2 && history.Count >= 30 &&
                            change >= 128 && history.Skip(10).Take(5).Average() > history.Take(5).Average() + 30)
                            trend += " (rising)";
                    }
                    sessionDetail.Text += Environment.NewLine + Environment.NewLine +
                        "Resident RAM    " + (usage.Ram / 1048576) + " MB" + Environment.NewLine +
                        "Private memory  " + (usage.PrivateBytes / 1048576) + " MB" + Environment.NewLine +
                        "CPU             " + usage.Cpu.ToString("0.0") + "%" + Environment.NewLine +
                        "GPU             " + usage.Gpu.ToString("0.0") + "%" + Environment.NewLine + trend;
                }
                DateTime attempted;
                if (instance != null && lastChatAttempt.TryGetValue(instance, out attempted))
                    sessionDetail.Text += Environment.NewLine + "Last chat attempt " + attempted.ToLocalTime().ToString("HH:mm:ss");
                System.Collections.Generic.Queue<string> recentEvents;
                if (sessionEvents.TryGetValue(account.Id, out recentEvents))
                    sessionDetail.Text += Environment.NewLine + Environment.NewLine + "Recent activity" +
                        Environment.NewLine + string.Join(Environment.NewLine, recentEvents.Reverse().ToArray());
            });
        }

        string SessionIssue(Account account)
        {
            LiveInfo live = AppState.Live(account);
            if (live.Locked) return "Locked";
            if (live.CookieBad || account.LoginLost) return "Sign in again";
            if (batch.Any(e => e.Account.Id == account.Id && e.State == "Starting" && e.Stalled)) return "Launch stalled";
            if (batch.Any(e => e.Account.Id == account.Id && e.State == "Failed")) return "Launch failed";
            if (exitedSessions.ContainsKey(account.Id)) return "Client exited";
            if (LeftTrackedGame(account)) return "Left game";
            return null;
        }

        void TrackSessionExits()
        {
            PruneParkedWindows();
            foreach (Instance instance in Launcher.Instances)
            {
                if (instance.UserClosed) continue;
                if (Launcher.IsAlive(instance.Pid)) exitedSessions.Remove(instance.Account.Id);
                else if (instance.Spec != null && !exitedSessions.ContainsKey(instance.Account.Id))
                {
                    exitedSessions.Add(instance.Account.Id, instance.Spec.Copy());
                    RecordSessionEvent(instance.Account, "Client exited");
                    GamePresenceTransition transition;
                    if (!gamePresence.TryGetValue(instance, out transition) || !transition.LeftGame)
                        SendSessionAlert(instance.Account, "the Roblox client exited", Store.Settings.GameExitAlerts);
                }
            }
            foreach (string id in exitedSessions.Keys.Where(i => !Store.Accounts.Any(a => a.Id == i)).ToArray())
                exitedSessions.Remove(id);
        }

        async void ResolveSessionIssue(Account account)
        {
            string issue = SessionIssue(account);
            if (issue == "Sign in again") { AddByBrowser(); return; }
            if (issue == "Locked") { AddLog("Check " + AppState.Name(account) + " on Roblox before signing in again."); return; }
            if (launching || issue == null) return;
            if (issue == "Left game") { RestartSession(account); return; }
            QueueEntry entry = batch.LastOrDefault(e => e.Account.Id == account.Id && e.State == "Failed");
            LaunchSpec destination;
            if (entry != null) destination = entry.Destination;
            else if (!exitedSessions.TryGetValue(account.Id, out destination)) return;
            SetLaunching(true);
            try { await RunLaunch(new System.Collections.Generic.List<Account> { account }, destination, false); }
            catch (Exception ex) { Log.Error("Resolve session", ex); AddLog("Could not retry " + AppState.Name(account) + "."); }
            finally { SetLaunching(false); }
        }

        void FocusSession(Account account)
        {
            Instance instance = SessionInstance(account);
            if (instance == null) return;
            WinInfo window = WindowLayout.FindRobloxWindows().FirstOrDefault(w => w.Pid == instance.Pid && w.HasWindow);
            if (window == null) { AddLog("The window for " + AppState.Name(account) + " is still starting."); return; }
            if (window.Minimized) Native.ShowWindow(window.Hwnd, Native.SW_RESTORE);
            parkedWindows.Remove(instance.Pid);
            Native.ForceForeground(window.Hwnd);
        }
    }
}
