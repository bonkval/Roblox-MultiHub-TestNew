using System;
using System.Collections.Generic;
using System.Linq;

namespace RobloxMultiHub
{
    internal sealed class GamePresenceTransition
    {
        bool wasInGame;
        int confirmations;
        internal bool LeftGame { get; private set; }

        // Missing or unfamiliar samples do not count as evidence of a departure.
        internal bool Observe(int? presence)
        {
            if (presence == 2)
            {
                wasInGame = true;
                confirmations = 0;
                LeftGame = false;
                return false;
            }
            if (!presence.HasValue || presence < 0 || presence > 3)
            {
                confirmations = 0;
                return false;
            }
            if (!wasInGame || LeftGame || ++confirmations < 2) return false;
            LeftGame = true;
            return true;
        }
    }

    partial class MainForm
    {
        readonly Dictionary<Instance, GamePresenceTransition> gamePresence =
            new Dictionary<Instance, GamePresenceTransition>();

        bool LeftTrackedGame(Account account)
        {
            return Store.Settings.GameExitAlerts &&
                gamePresence.Any(item => item.Key.Account.Id == account.Id && !item.Key.UserClosed && item.Value.LeftGame);
        }

        void UpdateGameExitAlerts(List<Instance> sampled, Dictionary<long, PresenceInfo> reported)
        {
            if (!Store.Settings.GameExitAlerts) { gamePresence.Clear(); return; }
            var tracked = new HashSet<Instance>(sampled.Where(i => !i.UserClosed &&
                Store.Accounts.Contains(i.Account) && Launcher.Instances.Contains(i) && Launcher.IsAlive(i.Pid)));
            foreach (Instance old in gamePresence.Keys.Where(instance => !tracked.Contains(instance)).ToList())
                gamePresence.Remove(old);
            foreach (Instance instance in tracked)
            {
                GamePresenceTransition transition;
                if (!gamePresence.TryGetValue(instance, out transition))
                    gamePresence[instance] = transition = new GamePresenceTransition();
                PresenceInfo presence;
                int? type = reported.TryGetValue(instance.Account.UserId, out presence) ? (int?)presence.Type : null;
                if (!transition.Observe(type)) continue;
                AddLog(AppState.Name(instance.Account) + " is no longer in a Roblox game. Roblox did not report the reason.");
                SendSessionAlert(instance.Account, "no longer in game. Open Sessions to check or restart the client.", true);
            }
        }
    }
}
