using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

namespace RobloxMultiHub
{
    public sealed class ChatCalibration
    {
        public string AccountId;
        public long PlaceId;
        public int Width, Height, X, Y;
    }

    partial class MainForm
    {
        static readonly TimeSpan ClientIdleThreshold = TimeSpan.FromMinutes(19);
        static readonly TimeSpan DesktopIdleThreshold = TimeSpan.FromMinutes(2);
        readonly Dictionary<Instance, DateTime> lastChatAttempt = new Dictionary<Instance, DateTime>();
        bool chatPulseBusy;
        bool calibratingChat;

        void CalibrateChat(Account account)
        {
            if (!calibratingChat) CaptureChatButton(account);
        }

        async void CaptureChatButton(Account account)
        {
            Instance instance = SessionInstance(account);
            if (instance == null || instance.Spec == null || instance.Spec.PlaceId <= 0)
            {
                AddLog("Launch a known Roblox game before calibrating its chat button.");
                return;
            }
            if (System.Windows.Forms.MessageBox.Show(this,
                "Keep this client at the size you will use while away. Click OK, then hover over the chat toggle icon in the Roblox window for four seconds. No click is needed.",
                "Calibrate chat toggle", System.Windows.Forms.MessageBoxButtons.OKCancel) != System.Windows.Forms.DialogResult.OK) return;
            calibratingChat = true;
            try
            {
                FocusSession(account);
                await Task.Delay(4000);
                if (IsDisposed || SessionInstance(account) != instance) return;
                using (new DpiScope())
                {
                    WinInfo window = WindowLayout.FindRobloxWindows().FirstOrDefault(w => w.HasWindow && w.Pid == instance.Pid);
                    Native.POINT origin, pointer;
                    Native.RECT client;
                    if (window == null || Native.GetForegroundWindow() != window.Hwnd ||
                        !TryClient(window.Hwnd, out origin, out client) || !Native.GetCursorPos(out pointer) || !InsideWindow(window.Hwnd, pointer))
                    {
                        AddLog("Chat calibration skipped. Keep the pointer over the foreground Roblox chat button.");
                        return;
                    }
                    int x = pointer.X - origin.X, y = pointer.Y - origin.Y;
                    if (x < 0 || y < 0 || x >= client.Width || y >= client.Height)
                    {
                        AddLog("Move the pointer inside the Roblox game window and calibrate again.");
                        return;
                    }
                    if (Store.Settings.ChatCalibrations == null) Store.Settings.ChatCalibrations = new List<ChatCalibration>();
                    Store.Settings.ChatCalibrations.RemoveAll(c => c.AccountId == account.Id && c.PlaceId == instance.Spec.PlaceId);
                    Store.Settings.ChatCalibrations.Add(new ChatCalibration { AccountId = account.Id, PlaceId = instance.Spec.PlaceId,
                        Width = client.Width, Height = client.Height, X = x, Y = y });
                    Store.SaveSettings();
                    AddLog("Saved the chat-button position for " + AppState.Name(account) + " in this game and window size.");
                }
            }
            catch (Exception ex) { Log.Error("Chat calibration", ex); }
            finally { calibratingChat = false; }
        }

        bool CanTakeFocus()
        {
            return Store.Settings.ChatAntiAfk && clientActivity.Available && !calibratingChat && !IsDisposed && !Disposing &&
                clientActivity.DesktopIdle >= DesktopIdleThreshold &&
                (macroForm == null || macroForm.IsDisposed || !macroForm.Busy);
        }

        async void RunAntiAfk()
        {
            if (chatPulseBusy || !CanTakeFocus() || Store.Settings.ChatCalibrations == null) return;
            foreach (Instance stale in lastChatAttempt.Keys.Where(i => !Launcher.Instances.Contains(i)).ToList())
                lastChatAttempt.Remove(stale);
            var ready = Launcher.Instances.Where(i => !i.UserClosed && i.Spec != null && Launcher.IsAlive(i.Pid) &&
                clientActivity.IdleFor(i) >= ClientIdleThreshold &&
                (!lastChatAttempt.ContainsKey(i) || DateTime.UtcNow - lastChatAttempt[i] >= ClientIdleThreshold))
                .Select(i => new { Instance = i, Calibration = Store.Settings.ChatCalibrations.FirstOrDefault(c =>
                    c.AccountId == i.Account.Id && c.PlaceId == i.Spec.PlaceId) }).Where(pair => pair.Calibration != null).ToList();
            if (ready.Count == 0) return;
            chatPulseBusy = true;
            long generation = clientActivity.InputGeneration;
            try
            {
                foreach (var pair in ready)
                {
                    if (!CanTakeFocus() || generation != clientActivity.InputGeneration) break;
                    Instance instance = pair.Instance;
                    WinInfo window = WindowLayout.FindRobloxWindows().FirstOrDefault(w => w.HasWindow && !w.Minimized && w.Pid == instance.Pid);
                    if (window == null) continue;
                    if (window.Rect.Width < 120 || window.Rect.Height < 90) continue;
                    await AttemptChatToggle(instance, window, pair.Calibration, generation);
                }
            }
            catch (Exception ex) { Log.Error("Chat Anti-AFK", ex); }
            finally { chatPulseBusy = false; }
        }

        bool CanClick(IntPtr target, long generation)
        {
            return CanTakeFocus() && Native.GetForegroundWindow() == target && generation == clientActivity.InputGeneration;
        }

        async Task AttemptChatToggle(Instance instance, WinInfo window, ChatCalibration calibration, long generation)
        {
            Native.POINT origin, pointer;
            Native.RECT rect;
            using (new DpiScope())
            {
                if (!TryClient(window.Hwnd, out origin, out rect) || rect.Width != calibration.Width ||
                    rect.Height != calibration.Height || calibration.X < 0 || calibration.Y < 0 ||
                    calibration.X >= rect.Width || calibration.Y >= rect.Height || !Native.GetCursorPos(out pointer)) return;
            }
            IntPtr previous = Native.GetForegroundWindow();
            if (previous == IntPtr.Zero || generation != clientActivity.InputGeneration || !CanTakeFocus()) return;
            bool firstClick = false;
            bool moved = false;
            try
            {
                if (!Native.ForceForeground(window.Hwnd)) { lastChatAttempt[instance] = DateTime.UtcNow; return; }
                await Task.Delay(140);
                if (!CanClick(window.Hwnd, generation)) return;
                using (new DpiScope())
                {
                    if (!TryClient(window.Hwnd, out origin, out rect) || rect.Width != calibration.Width || rect.Height != calibration.Height)
                        return;
                    var target = new Native.POINT { X = origin.X + calibration.X, Y = origin.Y + calibration.Y };
                    if (!InsideWindow(window.Hwnd, target) || !CanClick(window.Hwnd, generation)) return;
                    moved = true;
                    if (!MoveChatPointer(target)) return;
                    if (!CanClick(window.Hwnd, generation) || !InsideWindow(window.Hwnd, target)) return;
                    ClickChat();
                    firstClick = true;
                    lastChatAttempt[instance] = DateTime.UtcNow;
                }
                await Task.Delay(180);
                using (new DpiScope())
                {
                    Native.POINT current;
                    Native.POINT recheckedOrigin;
                    if (!CanClick(window.Hwnd, generation) || !TryClient(window.Hwnd, out recheckedOrigin, out rect) ||
                        recheckedOrigin.X != origin.X || recheckedOrigin.Y != origin.Y ||
                        rect.Width != calibration.Width || rect.Height != calibration.Height ||
                        !Native.GetCursorPos(out current) || current.X != origin.X + calibration.X ||
                        current.Y != origin.Y + calibration.Y || !InsideWindow(window.Hwnd, current)) return;
                    ClickChat();
                }
                firstClick = false;
                AddLog("Anti-AFK input attempted for " + AppState.Name(instance.Account) + " (two chat clicks).");
            }
            finally
            {
                if (firstClick) AddLog("Anti-AFK stopped after one click for " + AppState.Name(instance.Account) + ".");
                if (generation == clientActivity.InputGeneration && Native.GetForegroundWindow() == window.Hwnd)
                {
                    if (moved) using (new DpiScope()) MoveChatPointer(pointer);
                    if (previous != IntPtr.Zero && previous != window.Hwnd && Native.IsWindow(previous))
                        Native.ForceForeground(previous);
                }
            }
        }

        static bool TryClient(IntPtr handle, out Native.POINT origin, out Native.RECT rectangle)
        {
            origin = new Native.POINT();
            return Native.GetClientRect(handle, out rectangle) && ClientToScreen(handle, ref origin);
        }

        static bool InsideWindow(IntPtr handle, Native.POINT point)
        {
            IntPtr hit = ClientActivity.WindowFromPoint(point);
            return hit != IntPtr.Zero && GetAncestor(hit, 2) == handle;
        }

        static bool MoveChatPointer(Native.POINT target)
        {
            System.Drawing.Rectangle desktop = System.Windows.Forms.SystemInformation.VirtualScreen;
            if (desktop.Width <= 0 || desktop.Height <= 0 || !desktop.Contains(target.X, target.Y)) return false;
            int x = (int)((((long)target.X - desktop.Left) * 65536 + desktop.Width - 1) / desktop.Width);
            int y = (int)((((long)target.Y - desktop.Top) * 65536 + desktop.Height - 1) / desktop.Height);
            Native.mouse_event(0xC001, x, y, 0, UIntPtr.Zero); // move, absolute, virtual desktop
            Native.POINT actual;
            return Native.GetCursorPos(out actual) && actual.X == target.X && actual.Y == target.Y;
        }

        static void ClickChat()
        {
            Native.mouse_event(0x0002, 0, 0, 0, UIntPtr.Zero);
            Native.mouse_event(0x0004, 0, 0, 0, UIntPtr.Zero);
        }

        [DllImport("user32.dll")]
        static extern bool ClientToScreen(IntPtr window, ref Native.POINT point);
        [DllImport("user32.dll")]
        static extern IntPtr GetAncestor(IntPtr handle, uint flags);
    }
}
