using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;

namespace RobloxMultiHub
{
    partial class MainForm
    {
        readonly Dictionary<string, Queue<string>> sessionEvents = new Dictionary<string, Queue<string>>();

        void RecordSessionEvent(Account account, string message)
        {
            if (string.IsNullOrWhiteSpace(message)) return;
            Queue<string> recent;
            if (!sessionEvents.TryGetValue(account.Id, out recent))
                sessionEvents[account.Id] = recent = new Queue<string>();
            if (recent.Count >= 5) recent.Dequeue();
            recent.Enqueue(DateTime.Now.ToString("HH:mm") + " " + message);
        }

        async void JoinAnotherServer(Account account)
        {
            if (launching) return;
            QueueEntry failed = batch.LastOrDefault(e => e.Account.Id == account.Id && e.State == "Failed");
            LaunchSpec target = failed == null ? null : failed.Destination;
            if (target == null) exitedSessions.TryGetValue(account.Id, out target);
            if (target == null || target.PlaceId <= 0 || target.Kind == "Game")
            {
                AddLog("No alternative public game destination is available for this session.");
                return;
            }
            SetLaunching(true);
            try { await RunLaunch(new List<Account> { account }, new LaunchSpec { PlaceId = target.PlaceId }, false); }
            catch (Exception ex) { Log.Error("Join another server", ex); }
            finally { SetLaunching(false); }
        }
    }
}
