using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;

namespace RobloxMultiHub
{
    partial class MainForm
    {
        void UpdateSelectionLabel()
        {
            int hidden = sessionSelection.Count - sessionRows.SelectedItems.Count;
            sessionSelectionCount.Text = sessionSelection.Count + " selected" + (hidden > 0 ? "  |  " + hidden + " hidden" : "");
        }

        List<Account> ChosenSessions()
        {
            return Store.Accounts.Where(account => sessionSelection.Contains(account.Id)).ToList();
        }

        List<WinInfo> ChosenSessionWindows()
        {
            var pids = new HashSet<int>(Launcher.Instances.Where(i => !i.UserClosed && sessionSelection.Contains(i.Account.Id)).Select(i => i.Pid));
            return WindowLayout.FindRobloxWindows().Where(window => pids.Contains(window.Pid) && window.HasWindow).ToList();
        }

        void ParkSessionSelection()
        {
            ParkWindows(ChosenSessionWindows());
            RefreshSessions();
        }

        void RestoreSessionSelection()
        {
            foreach (WinInfo window in ChosenSessionWindows())
            {
                if (!window.Minimized) continue;
                Native.ShowWindow(window.Hwnd, Native.SW_RESTORE);
                parkedWindows.Remove(window.Pid);
            }
            RefreshSessions();
        }

        async void RetrySessionSelection()
        {
            if (launching) return;
            var candidates = new List<QueueEntry>();
            foreach (Account account in ChosenSessions())
            {
                if (SessionInstance(account) != null) continue;
                QueueEntry failed = batch.LastOrDefault(e => e.Account.Id == account.Id && (e.State == "Failed" || e.State == "Recoverable"));
                LaunchSpec target = failed == null ? null : failed.Destination;
                if (target == null) exitedSessions.TryGetValue(account.Id, out target);
                if (target != null) candidates.Add(new QueueEntry { Account = account, Destination = target.Copy() });
            }
            if (candidates.Count == 0) { AddLog("The selected accounts have no stopped or failed sessions to retry."); return; }
            List<QueueEntry> ready = ReviewLaunch(candidates);
            if (ready.Count == 0) return;
            ReplaceLaunchEntries(ready);
            SetLaunching(true);
            try { await ProcessLaunchQueue(ready); }
            catch (Exception ex) { Log.Error("Retry selected sessions", ex); }
            finally { SetLaunching(false); RefreshSessions(); }
        }
    }
}
