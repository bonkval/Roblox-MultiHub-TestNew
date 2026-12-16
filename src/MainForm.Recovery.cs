using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace RobloxMultiHub
{
    partial class MainForm
    {
        Button reviewRecovery;
        bool recoveryLoaded;
        bool preservingRecoveryOnExit;

        void ReplaceLaunchEntries(IEnumerable<QueueEntry> next)
        {
            var ids = new HashSet<string>(next.Select(entry => entry.Account.Id));
            batch.RemoveAll(entry => ids.Contains(entry.Account.Id) ||
                (entry.State != "Recoverable" && entry.State != "Failed"));
            batch.AddRange(next);
        }

        void LoadRecovery()
        {
            if (recoveryLoaded) return;
            recoveryLoaded = true;
            foreach (SessionRecoveryRecord record in Store.Settings.RecoveryQueue ?? new List<SessionRecoveryRecord>())
            {
                Account account = Store.Accounts.FirstOrDefault(a => a.Id == record.AccountId);
                if (account != null && record.Destination != null)
                    batch.Add(new QueueEntry { Account = account, Destination = record.Destination, State = "Recoverable" });
            }
            foreach (SessionRecoveryRecord record in Store.Settings.ClosedForLater ?? new List<SessionRecoveryRecord>())
            {
                if (record.Destination == null || !Store.Accounts.Any(a => a.Id == record.AccountId)) continue;
                var session = new ClosedSession { Destination = record.Destination };
                int[] rect = record.Rectangle;
                if (rect != null && rect.Length == 4 && rect[2] > 0 && rect[3] > 0)
                    session.Placement = new Rectangle(rect[0], rect[1], rect[2], rect[3]);
                closedSessions[record.AccountId] = session;
            }
        }

        void SaveRecovery()
        {
            Store.Settings.RecoveryQueue = batch.Where(entry => entry.State == "Queued" || entry.State == "Starting" ||
                entry.State == "Failed" || entry.State == "Recoverable").Select(entry => new SessionRecoveryRecord
                {
                    AccountId = entry.Account.Id, Destination = entry.Destination.Copy(), State = entry.State
                }).ToList();
            Store.Settings.ClosedForLater = closedSessions.Select(pair =>
            {
                Rectangle? placement = pair.Value.Placement;
                return new SessionRecoveryRecord
                {
                    AccountId = pair.Key, Destination = pair.Value.Destination.Copy(),
                    Rectangle = placement.HasValue ? new[] { placement.Value.X, placement.Value.Y,
                        placement.Value.Width, placement.Value.Height } : null
                };
            }).ToList();
            Store.SaveSettings();
        }

        async void ReviewAndResumeRecovery()
        {
            if (launching) return;
            var saved = batch.Where(entry => entry.State == "Recoverable").ToList();
            if (saved.Count == 0) return;
            List<QueueEntry> ready = ReviewLaunch(saved);
            if (ready.Count == 0) return;
            var ids = new HashSet<string>(ready.Select(entry => entry.Account.Id));
            batch.RemoveAll(entry => entry.State == "Recoverable" && ids.Contains(entry.Account.Id));
            batch.AddRange(ready);
            SetLaunching(true);
            try { await ProcessLaunchQueue(ready); }
            catch (Exception ex) { Log.Error("Queue recovery", ex); AddLog("Could not resume the saved queue."); }
            finally { SetLaunching(false); }
        }
    }
}
