using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace RobloxMultiHub
{
    partial class MainForm
    {
        sealed class QueueEntry
        {
            public Account Account;
            public LaunchSpec Destination;
            public string State = "Queued";
            public bool Stalled;
            public bool IncludeByDefault = true;
            public string Failure;
        }

        readonly List<QueueEntry> batch = new List<QueueEntry>();
        Label queueStatus;
        Button queuePause, queueCancel, queueRetry;
        ListBox queueDetails;
        bool queuePaused;

        void BuildQueueBar()
        {
            var shell = new RoundPanel { Dock = DockStyle.Fill, Radius = 10, Padding = new Padding(6, 3, 6, 3),
                GlassSurface = true, Tag = "card", Margin = new Padding(0, 3, 0, 0) };
            var bar = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Tag = "card" };
            shell.Controls.Add(bar);
            queueStatus = Ui.Lbl("Queue idle", "muted");
            queueStatus.Margin = new Padding(8, 9, 12, 0);
            bar.Controls.Add(queueStatus);
            bar.Controls.Add(Ui.Btn("Details", 75, delegate { ShowQueueDetails(); }, ""));
            queuePause = Ui.Btn("Pause", 80, delegate
            {
                queuePaused = !queuePaused;
                RefreshQueue(queuePaused ? "Paused by you" : null);
            }, "");
            queueCancel = Ui.Btn("Cancel pending", 118, delegate { StopLaunch(); }, "");
            queueRetry = Ui.Btn("Retry failed", 95, delegate { RetryFailedQueue(); }, "");
            bar.Controls.Add(queuePause);
            bar.Controls.Add(queueCancel);
            bar.Controls.Add(queueRetry);
            reviewRecovery = Ui.Btn("Review & resume", 134, delegate { ReviewAndResumeRecovery(); }, "primary");
            bar.Controls.Add(reviewRecovery);
            LoadRecovery();
            root.Controls.Add(shell, 0, 2);
            RefreshQueue(null);
        }

        void ShowQueueDetails()
        {
            if (queueDetails != null) { queueDetails.FindForm().Activate(); return; }
            var dialog = new Form { Text = "Launch queue", StartPosition = FormStartPosition.CenterParent, Size = new Size(600, 350) };
            queueDetails = new ListBox { Dock = DockStyle.Fill, HorizontalScrollbar = true };
            dialog.Controls.Add(queueDetails);
            dialog.FormClosed += delegate { queueDetails = null; dialog.Dispose(); };
            Theme.Apply(dialog);
            RefreshQueueDetails();
            dialog.Show(this);
        }

        void RefreshQueueDetails()
        {
            if (queueDetails == null) return;
            queueDetails.BeginUpdate();
            try
            {
                queueDetails.Items.Clear();
                foreach (QueueEntry entry in batch)
                    queueDetails.Items.Add(entry.State + "  |  " + AppState.Name(entry.Account) + "  |  " + entry.Destination.Describe());
            }
            finally { queueDetails.EndUpdate(); }
        }

        void RefreshQueue(string reason)
        {
            int pending = batch.Count(e => e.State == "Queued");
            int failed = batch.Count(e => e.State == "Failed");
            QueueEntry current = batch.FirstOrDefault(e => e.State == "Starting");
            string summary = reason ?? (current == null ? "Launch queue" : "Starting " + AppState.Name(current.Account));
            queueStatus.Text = batch.Count == 0 ? "Queue idle" : summary + "  |  " + pending + " pending  |  " + failed + " failed";
            queuePause.Text = queuePaused ? "Resume" : "Pause";
            queuePause.Enabled = launchCts != null && pending > 0;
            queueCancel.Enabled = queuePause.Enabled && !launchCts.IsCancellationRequested;
            queueRetry.Enabled = !launching && launchCts == null && failed > 0;
            reviewRecovery.Visible = batch.Any(entry => entry.State == "Recoverable");
            reviewRecovery.Enabled = !launching;
            RefreshQueueDetails();
        }

        async void RetryFailedQueue()
        {
            if (launching) return;
            List<QueueEntry> retry = batch.Where(e => e.State == "Failed" && Store.Accounts.Contains(e.Account)).ToList();
            if (retry.Count == 0) return;
            foreach (QueueEntry entry in retry) entry.State = "Queued";
            SetLaunching(true);
            try { await ProcessLaunchQueue(retry); }
            catch (Exception ex) { Log.Error("Retry queue", ex); AddLog("Retry failed: " + ex.Message); }
            finally { SetLaunching(false); }
        }

        async Task ProcessLaunchQueue(List<QueueEntry> entries)
        {
            using (var cancellation = new CancellationTokenSource())
            {
                launchCts = cancellation;
                SaveRecovery();
                queuePaused = false;
                CancellationToken token = cancellation.Token;
                int delay = Math.Max(0, Store.Settings.LaunchDelaySec);
                RefreshQueue(null);
                try
                {
                    foreach (QueueEntry entry in entries)
                    {
                        while (queuePaused) await Task.Delay(250, token);
                        token.ThrowIfCancellationRequested();
                        if (Launcher.RobloxUpdating())
                        {
                            RefreshQueue("Waiting for Roblox update");
                            for (int w = 0; w < 720 && Launcher.RobloxUpdating(); w++)
                                await Task.Delay(500, token);
                        }
                        token.ThrowIfCancellationRequested();
                        GamePerformanceProfile profile = GamePerformanceProfile.Find(entry.Destination.PlaceId);
                        int requestedRam = profile == null ? 0 : profile.AvailableRamMb;
                        bool recovering = false;
                        while (true)
                        {
                            token.ThrowIfCancellationRequested();
                            string pressure = entries.Count > 1 || requestedRam > 0 ? MemClean.LaunchPressure(recovering, requestedRam) : null;
                            recovering = pressure != null;
                            string reason = queuePaused ? "Paused by you" : pressure;
                            if (reason == null) break;
                            RefreshQueue(reason);
                            await Task.Delay(1000, token);
                        }
                        entry.Stalled = false;
                        entry.State = "Starting";
                        entry.Failure = null;
                        RecordSessionEvent(entry.Account, "Starting");
                        SaveRecovery();
                        RefreshQueue(null);
                        try
                        {
                            Account account = entry.Account;
                            LaunchSpec destination = entry.Destination.Copy();
                            Launcher.BreakerClear(account);
                            bool resolved = destination.Kind != "Private" || !string.IsNullOrEmpty(destination.LinkCode) ||
                                string.IsNullOrEmpty(destination.ShareCode) || await ResolveSavedShare(account, destination);
                            if (!resolved)
                            {
                                entry.State = "Failed";
                                entry.Failure = "Could not resolve the private server. Check access or update the invite.";
                            }
                            else
                            {
                                Task<bool> launch = Launcher.LaunchAsync(account, destination, line =>
                                {
                                    AddLog(line);
                                    if (line.IndexOf("failed", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                        line.IndexOf("not launched", StringComparison.OrdinalIgnoreCase) >= 0)
                                        entry.Failure = line;
                                });
                                if (await Task.WhenAny(launch, Task.Delay(25000)) != launch && !launch.IsCompleted)
                                {
                                    entry.Stalled = true;
                                    SendSessionAlert(account, "the launch is taking longer than expected");
                                    RefreshQueue("Still waiting for " + AppState.Name(account));
                                }
                                entry.State = await launch ? "Running" : "Failed";
                            }
                        }
                        catch (Exception ex)
                        {
                            entry.State = "Failed";
                            entry.Failure = ex.Message;
                            Log.Error("Queue account launch", ex);
                            AddLog("Launch failed for " + AppState.Name(entry.Account) + ": " + ex.Message);
                        }
                        entry.Stalled = false;
                        RefreshQueue(queuePaused ? "Paused by you" : null);
                        if (entry.State == "Failed" && string.IsNullOrEmpty(entry.Failure))
                            entry.Failure = "Roblox did not confirm a running client. Check the destination or retry.";
                        RecordSessionEvent(entry.Account, entry.State == "Failed" ? entry.Failure : entry.State);
                        SaveRecovery();
                        UpdateStatusCells();
                        if (entry != entries[entries.Count - 1]) await Task.Delay(delay * 1000, token);
                    }
                }
                catch (OperationCanceledException) { if (!token.IsCancellationRequested) throw; }
                finally
                {
                    if (!preservingRecoveryOnExit)
                        foreach (QueueEntry entry in entries.Where(e => e.State == "Queued")) entry.State = "Cancelled";
                    launchCts = null;
                    SaveRecovery();
                    queuePaused = false;
                    RefreshQueue(null);
                }
            }
        }
    }
}
