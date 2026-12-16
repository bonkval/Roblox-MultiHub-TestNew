using System;
using System.Drawing;
using System.Windows.Forms;

namespace RobloxMultiHub
{
    partial class MainForm
    {
        NotifyIcon sessionAlerts;
        Account alertAccount;

        void SendSessionAlert(Account account, string message, bool gameExit = false)
        {
            if (!(gameExit ? Store.Settings.GameExitAlerts : Store.Settings.SessionAlerts) || IsDisposed || Disposing) return;
            if (sessionAlerts == null)
            {
                sessionAlerts = new NotifyIcon { Icon = Icon ?? SystemIcons.Application, Text = "ValMultiRBX" };
                sessionAlerts.BalloonTipClicked += delegate
                {
                    if (alertAccount == null || !Store.Accounts.Contains(alertAccount)) return;
                    if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
                    Show();
                    Activate();
                    OpenSessionDetails(alertAccount);
                };
                Disposed += delegate { sessionAlerts.Dispose(); };
            }
            if (sessionAlerts.Visible) { sessionAlerts.Visible = false; }
            alertAccount = account;
            sessionAlerts.Visible = true;
            sessionAlerts.ShowBalloonTip(5000, "ValMultiRBX", AppState.Name(account) + ": " + message, ToolTipIcon.Warning);
        }
    }
}
