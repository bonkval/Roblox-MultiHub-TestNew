using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace RobloxMultiHub
{
    // The hooks record timestamps only. Input payloads are never retained or transmitted.
    internal sealed class ClientActivity : IDisposable
    {
        delegate IntPtr InputHook(int code, IntPtr message, IntPtr data);
        readonly InputHook keyboard;
        readonly InputHook mouse;
        readonly Dictionary<int, TimeSpan> manualInput = new Dictionary<int, TimeSpan>();
        readonly System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
        IntPtr keyboardHandle, mouseHandle;
        TimeSpan lastPhysical;

        internal ClientActivity()
        {
            keyboard = KeyboardEvent;
            mouse = MouseEvent;
        }

        internal bool Available { get { return keyboardHandle != IntPtr.Zero && mouseHandle != IntPtr.Zero; } }
        internal TimeSpan DesktopIdle { get { return clock.Elapsed - lastPhysical; } }
        internal long InputGeneration { get; private set; }

        internal bool Start()
        {
            if (Available) return true;
            IntPtr module = GetModuleHandle(null);
            keyboardHandle = SetWindowsHookEx(13, keyboard, module, 0);
            mouseHandle = SetWindowsHookEx(14, mouse, module, 0);
            if (!Available) Dispose();
            return Available;
        }

        IntPtr KeyboardEvent(int code, IntPtr message, IntPtr data)
        {
            if (code >= 0 && (Marshal.ReadInt32(data, 8) & 0x10) == 0) Record(true, Native.GetForegroundWindow());
            return CallNextHookEx(keyboardHandle, code, message, data);
        }

        IntPtr MouseEvent(int code, IntPtr message, IntPtr data)
        {
            if (code >= 0 && (Marshal.ReadInt32(data, 12) & 1) == 0)
            {
                int kind = message.ToInt32();
                bool click = kind == 0x0201 || kind == 0x0204 || kind == 0x0207 || kind == 0x020B;
                IntPtr target = click ? WindowFromPoint(new Native.POINT { X = Marshal.ReadInt32(data), Y = Marshal.ReadInt32(data, 4) }) : IntPtr.Zero;
                Record(click, target);
            }
            return CallNextHookEx(mouseHandle, code, message, data);
        }

        void Record(bool qualifies, IntPtr target)
        {
            lastPhysical = clock.Elapsed;
            InputGeneration++;
            if (!qualifies || target == IntPtr.Zero) return;
            uint pid;
            Native.GetWindowThreadProcessId(target, out pid);
            Instance instance = Launcher.FindInstance((int)pid);
            if (instance != null && !instance.UserClosed) manualInput[instance.Pid] = lastPhysical;
        }

        internal TimeSpan IdleFor(Instance instance)
        {
            TimeSpan stamp;
            TimeSpan uptime = DateTime.Now - instance.Started;
            if (manualInput.TryGetValue(instance.Pid, out stamp))
            {
                TimeSpan elapsed = clock.Elapsed - stamp;
                if (elapsed <= uptime) return elapsed;
            }
            return uptime > TimeSpan.Zero ? uptime : TimeSpan.Zero;
        }

        internal void ForgetInactive()
        {
            var known = new HashSet<int>();
            foreach (Instance instance in Launcher.Instances) known.Add(instance.Pid);
            foreach (int pid in new List<int>(manualInput.Keys))
                if (!known.Contains(pid)) manualInput.Remove(pid);
        }

        public void Dispose()
        {
            if (keyboardHandle != IntPtr.Zero) UnhookWindowsHookEx(keyboardHandle);
            if (mouseHandle != IntPtr.Zero) UnhookWindowsHookEx(mouseHandle);
            keyboardHandle = mouseHandle = IntPtr.Zero;
            manualInput.Clear();
        }

        [DllImport("user32.dll", SetLastError = true)]
        static extern IntPtr SetWindowsHookEx(int type, InputHook callback, IntPtr module, uint thread);
        [DllImport("user32.dll")]
        static extern bool UnhookWindowsHookEx(IntPtr hook);
        [DllImport("user32.dll")]
        static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr message, IntPtr data);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        static extern IntPtr GetModuleHandle(string name);
        [DllImport("user32.dll")]
        internal static extern IntPtr WindowFromPoint(Native.POINT point);
    }
}
