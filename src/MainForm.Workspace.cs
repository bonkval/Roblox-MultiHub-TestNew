using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace RobloxMultiHub
{
    partial class MainForm
    {
        FlowLayoutPanel workspaceBar;
        Label workspaceSummary;

        void BuildWorkspaceBar(Panel page)
        {
            workspaceBar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 45, WrapContents = false, Tag = "inset" };
            workspaceSummary = Ui.Lbl("", "muted");
            workspaceSummary.Width = 190;
            workspaceSummary.Margin = new Padding(8, 10, 2, 0);
            workspaceBar.Controls.Add(workspaceSummary);
            workspaceBar.Controls.Add(Ui.Btn("Resume", 84, delegate { ResumeWorkspace(false); }, "primary"));
            workspaceBar.Controls.Add(Ui.Btn("Review & edit", 113, delegate { ResumeWorkspace(true); }, ""));
            page.Controls.Add(workspaceBar);
        }

        void RefreshWorkspaceBar()
        {
            Preset preset = Store.Settings.LastWorkspace;
            workspaceBar.Visible = preset != null && preset.Entries.Count > 0;
            if (!workspaceBar.Visible) return;
            string groups = string.Join(", ", Store.Accounts.Where(a => preset.Entries.Any(e => e.AccountId == a.Id))
                .Select(a => a.Group).Where(g => !string.IsNullOrWhiteSpace(g)).Distinct().ToArray());
            string target = preset.Entries.Where(e => e.Spec != null).Select(e => e.Spec.Describe()).FirstOrDefault() ?? "Saved layout";
            workspaceSummary.Text = (groups.Length > 0 ? groups : preset.Entries.Count + " accounts") + "  |  " + target;
        }

        void RememberWorkspace()
        {
            if (!Launcher.Instances.Any(i => Launcher.IsAlive(i.Pid))) return;
            Preset preset = CapturePreset("Last workspace");
            if (preset == null || preset.Entries.Count == 0) return;
            Store.Settings.LastWorkspace = preset;
            Store.SaveSettings();
            if (workspaceBar != null) RefreshWorkspaceBar();
        }

        async void ResumeWorkspace(bool review)
        {
            Preset preset = Store.Settings.LastWorkspace;
            if (launching || preset == null) return;
            SetLaunching(true);
            try
            {
                var pending = new List<QueueEntry>();
                foreach (PresetEntry entry in preset.Entries)
                {
                    Account account = Store.Accounts.FirstOrDefault(a => a.Id == entry.AccountId);
                    if (account == null || SessionInstance(account) != null) continue;
                    LaunchSpec destination = entry.Spec == null ? SavedSpec(account) : entry.Spec.Copy();
                    pending.Add(new QueueEntry { Account = account, Destination = destination });
                }
                if (review)
                {
                    var workspaceIds = new HashSet<string>(preset.Entries.Select(entry => entry.AccountId));
                    foreach (Account account in Store.Accounts.Where(a => !workspaceIds.Contains(a.Id) && SessionInstance(a) == null))
                        pending.Add(new QueueEntry { Account = account, Destination = SavedSpec(account), IncludeByDefault = false });
                }
                if (pending.Count == 0)
                {
                    ApplyPresetLayoutOnly(preset);
                    return;
                }
                List<QueueEntry> ready = review ? ReviewLaunch(pending) :
                    pending.Where(entry => ReviewIssue(entry.Account, entry.Destination) == null).ToList();
                if (ready.Count == 0) { AddLog("No workspace accounts are ready to launch."); return; }
                batch.Clear();
                batch.AddRange(ready);
                await ProcessLaunchQueue(ready);
                if (!ready.Any(entry => entry.State == "Cancelled"))
                {
                    await RestorePresetWindows(preset, CancellationToken.None);
                    RememberWorkspace();
                }
            }
            catch (Exception ex) { Log.Error("Resume workspace", ex); AddLog("Could not resume the last workspace."); }
            finally { SetLaunching(false); }
        }
    }
}
