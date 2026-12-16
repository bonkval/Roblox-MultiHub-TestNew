using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace RobloxMultiHub
{
    partial class MainForm
    {
        sealed class LaunchPeak
        {
            public long Resident;
            public long Private;
        }

        readonly Dictionary<Instance, LaunchPeak> launchPeaks = new Dictionary<Instance, LaunchPeak>();

        void SampleLaunchPeaks()
        {
            var active = new HashSet<Instance>(Launcher.Instances.Where(i => !i.UserClosed && UsageMonitor.Samples.ContainsKey(i.Pid)));
            foreach (Instance stale in launchPeaks.Keys.Where(i => !active.Contains(i)).ToList()) launchPeaks.Remove(stale);
            foreach (Instance instance in active)
            {
                if ((DateTime.Now - instance.Started).TotalSeconds > 60) continue;
                LaunchPeak peak;
                if (!launchPeaks.TryGetValue(instance, out peak)) launchPeaks[instance] = peak = new LaunchPeak();
                UsageSample usage = UsageMonitor.Samples[instance.Pid];
                peak.Resident = Math.Max(peak.Resident, usage.Ram);
                peak.Private = Math.Max(peak.Private, usage.PrivateBytes);
            }
        }

        async void CompareSessionMemory(Account account)
        {
            Instance instance = SessionInstance(account);
            if (instance == null) { AddLog("Launch an account before comparing window memory."); return; }
            if (Store.Settings.BackgroundSessionIds != null && Store.Settings.BackgroundSessionIds.Contains(account.Id))
            {
                AddLog("Turn off automatic background parking for this account before running the comparison.");
                return;
            }
            if (Store.Settings.MaxAlts && Store.Settings.MaxAltsMinimize)
            {
                AddLog("Turn off Max Alts automatic minimization before running the comparison.");
                return;
            }
            WinInfo window = WindowLayout.FindRobloxWindows().FirstOrDefault(w => w.Pid == instance.Pid && w.HasWindow && !w.Minimized);
            if (window == null) { AddLog("Restore the client at normal size before running a comparison."); return; }
            if (window.Rect.Width <= 248 || window.Rect.Height <= 150)
            {
                AddLog("Restore the client to normal size before comparing Tiny Tiles and Parked.");
                return;
            }

            using (var dialog = new Form
            {
                Text = "Memory comparison - " + AppState.Name(account),
                ClientSize = new Size(670, 350), StartPosition = FormStartPosition.CenterParent
            })
            {
                var report = new TextBox { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical,
                    Font = Theme.Mono, Tag = "log" };
                dialog.Controls.Add(report);
                string destination = instance.Spec == null ? "Current game" : instance.Spec.Describe();
                report.AppendText(destination + Environment.NewLine);
                LaunchPeak peak;
                report.AppendText(launchPeaks.TryGetValue(instance, out peak) ?
                    "First-minute peak after client detection: " + Mb(peak.Resident) + " resident, " + Mb(peak.Private) + " private." + Environment.NewLine :
                    "Launch peak unavailable. Relaunch this client while the hub is tracking it." + Environment.NewLine);
                report.AppendText("Samples begin after a 6-second settling period in each mode." + Environment.NewLine + Environment.NewLine);
                Button close = Ui.Btn("Close", 80, delegate { dialog.Close(); }, "");
                close.Dock = DockStyle.Bottom;
                dialog.Controls.Add(close);
                Theme.Apply(dialog);
                dialog.Show(this);
                try
                {
                    foreach (string mode in new[] { "Normal", "Tiny Tiles", "Parked" })
                    {
                        if (!ComparisonWindowAlive(dialog, window)) return;
                        if (mode == "Tiny Tiles")
                        {
                            using (new DpiScope())
                                if (!SetSessionRectangle(window.Hwnd, new Rectangle(window.Rect.X, window.Rect.Y, 248, 150))) return;
                        }
                        if (mode == "Parked") Native.ShowWindow(window.Hwnd, Native.SW_MINIMIZE);
                        report.AppendText("Measuring " + mode + "..." + Environment.NewLine);
                        await Task.Delay(6000);
                        var privateSamples = new List<double>();
                        var gpuSamples = new List<double>();
                        for (int i = 0; i < 5; i++)
                        {
                            if (!ComparisonWindowAlive(dialog, window)) return;
                            UsageSample sample;
                            if (UsageMonitor.Samples.TryGetValue(window.Pid, out sample))
                            {
                                privateSamples.Add(sample.PrivateBytes);
                                gpuSamples.Add(sample.Gpu);
                            }
                            if (i < 4) await Task.Delay(2100);
                        }
                        if (privateSamples.Count == 0) { report.AppendText("No usage samples available." + Environment.NewLine); continue; }
                        report.AppendText(mode + ": " + Mb(privateSamples.Average()) + " mean private memory, " +
                            gpuSamples.Average().ToString("0.0") + "% mean GPU." + Environment.NewLine);
                    }
                    if (!ComparisonWindowAlive(dialog, window)) return;
                    var clock = Stopwatch.StartNew();
                    RestoreComparisonWindow(window);
                    while (Native.IsIconic(window.Hwnd) && clock.ElapsedMilliseconds < 3000 && ComparisonWindowAlive(dialog, window))
                        await Task.Delay(50);
                    if (!dialog.IsDisposed)
                        report.AppendText("Restore to a visible window: " + (Native.IsIconic(window.Hwnd) ? "timed out" :
                            clock.ElapsedMilliseconds + " ms") + Environment.NewLine);
                }
                catch (Exception ex) { Log.Error("Memory comparison", ex); }
                finally { RestoreComparisonWindow(window); }
                if (!dialog.IsDisposed && dialog.Visible)
                {
                    var completion = new TaskCompletionSource<bool>();
                    dialog.FormClosed += delegate { completion.TrySetResult(true); };
                    await completion.Task;
                }
            }
        }

        static bool ComparisonWindowAlive(Form dialog, WinInfo window)
        {
            return !dialog.IsDisposed && dialog.Visible && SameComparisonWindow(window);
        }

        static bool SameComparisonWindow(WinInfo window)
        {
            uint owner;
            return Native.IsWindow(window.Hwnd) && Native.GetWindowThreadProcessId(window.Hwnd, out owner) != 0 &&
                owner == (uint)window.Pid;
        }

        static void RestoreComparisonWindow(WinInfo window)
        {
            if (!SameComparisonWindow(window)) return;
            if (Native.IsIconic(window.Hwnd)) Native.ShowWindow(window.Hwnd, Native.SW_RESTORE);
            using (new DpiScope()) SetSessionRectangle(window.Hwnd, window.Rect);
        }

        static string Mb(double bytes) { return (bytes / 1048576).ToString("0") + " MB"; }
    }
}
