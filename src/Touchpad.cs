using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Interop;
using System.Windows.Threading;

namespace Pinchdeck
{
    /// <summary>Reads the fingers from the precision touchpad and hands them to the judge.</summary>
    sealed class Touchpad
    {
        [StructLayout(LayoutKind.Sequential)]
        struct RAWINPUTDEVICE { public ushort UsagePage, Usage; public uint Flags; public IntPtr Target; }

        [DllImport("user32.dll", SetLastError = true)] static extern bool RegisterRawInputDevices(RAWINPUTDEVICE[] d, uint n, uint size);
        [DllImport("user32.dll")] static extern uint GetRawInputData(IntPtr h, uint cmd, byte[] data, ref uint size, uint header);
        [DllImport("user32.dll")] static extern uint GetRawInputDeviceInfoW(IntPtr dev, uint cmd, IntPtr data, ref uint size);
        [StructLayout(LayoutKind.Sequential)]
        struct RAWINPUTDEVICELIST { public IntPtr Device; public uint Type; }
        [DllImport("user32.dll")] static extern uint GetRawInputDeviceList([Out] RAWINPUTDEVICELIST[] list, ref uint n, uint size);
        [DllImport("hid.dll")] static extern int HidP_GetCaps(IntPtr pp, byte[] caps);
        [DllImport("hid.dll")] static extern int HidP_GetValueCaps(int type, byte[] caps, ref ushort n, IntPtr pp);
        [DllImport("hid.dll")] static extern int HidP_GetUsageValue(int type, ushort page, ushort link, ushort usage, out uint value, IntPtr pp, byte[] report, uint len);
        [DllImport("hid.dll")] static extern int HidP_GetUsages(int type, ushort page, ushort link, [Out] ushort[] usages, ref uint n, IntPtr pp, byte[] report, uint len);

        const int HidOk = 0x00110000;

        sealed class Device
        {
            public IntPtr Data;                                // preparsed report description, kept for the life of the process
            public List<ushort> Slots = new List<ushort>();    // one link collection per finger in a report
            public double MmX = 0.02, MmY = 0.02;
            public bool Ok;
        }

        readonly Dictionary<IntPtr, Device> devices = new Dictionary<IntPtr, Device>();
        readonly GestureJudge judge = new GestureJudge();
        readonly TouchLink link = new TouchLink();
        readonly WindowsGestures windows = new WindowsGestures();
        readonly Stopwatch clock = Stopwatch.StartNew();
        readonly List<Contact> frame = new List<Contact>();
        readonly Action<int> onPinch;
        readonly ushort[] usages = new ushort[32];
        byte[] buffer = new byte[1024];
        int expected;
        long heldUntil = -100000;
        HwndSource window;
        DispatcherTimer owner;
        volatile bool wanted, found;
        int eventsBefore;

        /// <summary>Set by the launcher: while it is on screen, four-finger swipes are left alone.</summary>
        public volatile bool LauncherVisible;

        /// <summary>This computer has a precision touchpad.</summary>
        public bool Found { get { return found; } }

        public Touchpad(Action<int> onPinch, bool on)
        {
            this.onPinch = onPinch;
            wanted = on;
            var t = new Thread(Run);
            t.SetApartmentState(ApartmentState.STA);
            t.IsBackground = true;
            t.Name = "touchpad";
            t.Start();
        }

        /// <summary>The fingers of a recognized pinch are leaving the pad: whatever they scroll by accident does not count.</summary>
        public bool Settling { get { return clock.ElapsedMilliseconds < Interlocked.Read(ref heldUntil); } }

        void Run()
        {
            try
            {
                window = new HwndSource(new HwndSourceParameters("Pinchdeck.Touchpad", 0, 0) { ParentWindow = new IntPtr(-3), WindowStyle = 0 });
                window.AddHook(Hook);
                FindPads();
                owner = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4) };
                owner.Tick += (s, e) => { owner.Interval = TimeSpan.FromSeconds(30); windows.Hold(wanted && !link.Linked); };
                Listen();
                Dispatcher.Run();
            }
            catch (Exception e) { Log.Write("touchpad", e); }
        }

        /// <summary>Switches the gesture on or off. Off means off: nothing is read and Windows has its gestures back.</summary>
        public void Enable(bool on)
        {
            wanted = on;
            if (window != null) window.Dispatcher.BeginInvoke(new Action(Listen));
        }

        void Listen()
        {
            const uint InBackground = 0x100, Remove = 0x1;
            var d = new[] { new RAWINPUTDEVICE { UsagePage = 0x0D, Usage = 0x05, Flags = wanted ? InBackground : Remove, Target = wanted ? window.Handle : IntPtr.Zero } };
            if (!RegisterRawInputDevices(d, 1, (uint)Marshal.SizeOf(typeof(RAWINPUTDEVICE))) && wanted)
                Log.Write("touchpad: cannot listen, error " + Marshal.GetLastWin32Error(), null);
            link.On = wanted;
            owner.Stop();
            if (wanted) { owner.Interval = TimeSpan.FromSeconds(4); owner.Start(); } // the Mission Control mod needs a moment to show up
            else windows.Hold(false);
        }

        // Reads the description of the pad right away, so that the first gesture does not have to wait for it.
        void FindPads()
        {
            uint n = 0, size = (uint)Marshal.SizeOf(typeof(RAWINPUTDEVICELIST));
            GetRawInputDeviceList(null, ref n, size);
            var list = new RAWINPUTDEVICELIST[n + 8];
            n = (uint)list.Length;
            int got = (int)GetRawInputDeviceList(list, ref n, size);
            IntPtr info = Marshal.AllocHGlobal(32);
            for (int i = 0; i < got; i++)
            {
                if (list[i].Type != 2) continue;
                uint s = 32;
                Marshal.WriteInt32(info, 32);
                if ((int)GetRawInputDeviceInfoW(list[i].Device, 0x2000000b, info, ref s) <= 0) continue;
                if (Marshal.ReadInt16(info, 20) == 0x0D && Marshal.ReadInt16(info, 22) == 0x05) DeviceOf(list[i].Device);
            }
            Marshal.FreeHGlobal(info);
        }

        IntPtr Hook(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool handled)
        {
            if (msg == 0x00FF) // WM_INPUT; left unhandled so that Windows frees its buffer
            {
                try { OnInput(l); }
                catch (Exception e) { Log.Write("touchpad input", e); }
            }
            return IntPtr.Zero;
        }

        void OnInput(IntPtr raw)
        {
            uint size = 0, head = (uint)(8 + 2 * IntPtr.Size);
            GetRawInputData(raw, 0x10000003, null, ref size, head);
            if (size == 0 || size > 65536) return;
            if (buffer.Length < size) buffer = new byte[size];
            if (GetRawInputData(raw, 0x10000003, buffer, ref size, head) != size) return;
            if (BitConverter.ToInt32(buffer, 0) != 2) return; // HID
            var dev = DeviceOf(IntPtr.Size == 8 ? new IntPtr(BitConverter.ToInt64(buffer, 8)) : new IntPtr(BitConverter.ToInt32(buffer, 8)));
            if (!dev.Ok) return;
            int each = BitConverter.ToInt32(buffer, (int)head), count = BitConverter.ToInt32(buffer, (int)head + 4);
            if (each <= 0 || count <= 0 || head + 8 + (long)each * count > size) return;
            var report = new byte[each];
            for (int i = 0; i < count; i++)
            {
                Buffer.BlockCopy(buffer, (int)head + 8 + i * each, report, 0, each);
                OnReport(dev, report);
            }
        }

        // A frame of five fingers may come in one report or be split over several; only the first one carries the count.
        void OnReport(Device dev, byte[] report)
        {
            uint n, len = (uint)report.Length;
            if (HidP_GetUsageValue(0, 0x0D, 0, 0x54, out n, dev.Data, report, len) != HidOk) return;
            if (n > 0) { expected = (int)n; frame.Clear(); seen = 0; }
            for (int s = 0; s < dev.Slots.Count && seen < expected; s++, seen++)
            {
                ushort link = dev.Slots[s];
                uint id, x, y, k = (uint)usages.Length;
                if (HidP_GetUsages(0, 0x0D, link, usages, ref k, dev.Data, report, len) != HidOk) continue;
                bool tip = false;
                for (int i = 0; i < k; i++) if (usages[i] == 0x42) tip = true;
                if (!tip) continue;
                if (HidP_GetUsageValue(0, 0x0D, link, 0x51, out id, dev.Data, report, len) != HidOk) continue;
                if (HidP_GetUsageValue(0, 0x01, link, 0x30, out x, dev.Data, report, len) != HidOk) continue;
                if (HidP_GetUsageValue(0, 0x01, link, 0x31, out y, dev.Data, report, len) != HidOk) continue;
                frame.Add(new Contact((int)id, x * dev.MmX, y * dev.MmY));
            }
            if (expected == 0 || seen < expected) return;
            expected = 0;
            OnFrame();
        }
        int seen;

        void OnFrame()
        {
            long now = clock.ElapsedMilliseconds;
            bool ours = judge.Ours;
            if (judge.Fingers == 0) eventsBefore = windows.Events;
            bool granted = windows.Events != eventsBefore;
            if (frame.Count == 0 && ours)
                Log.Trace((judge.Verdict == Gesture.None ? "no gesture: " : judge.Verdict + ": ") + judge.Summary + "; " + (link.Linked ? link.Report() : granted ? "windows kept out" : "windows saw it too"));
            var g = judge.Feed(frame, now);
            link.Publish(judge);
            if (judge.Ours && !ours) link.Post(0);
            if (judge.Verdict != Gesture.None) Interlocked.Exchange(ref heldUntil, now + 350);
            if (g == Gesture.None) return;
            if (g == Gesture.Pinch) { link.Post((int)g); onPinch(1); }
            else if (g == Gesture.Spread) onPinch(-1);
            else if (LauncherVisible) return;
            else if (link.Linked) link.Post((int)g);
            else if (granted) windows.Perform(g);
        }

        Device DeviceOf(IntPtr h)
        {
            Device d;
            if (devices.TryGetValue(h, out d)) return d;
            d = devices[h] = new Device();
            uint size = 0;
            GetRawInputDeviceInfoW(h, 0x20000005, IntPtr.Zero, ref size);
            if (size == 0) return d;
            d.Data = Marshal.AllocHGlobal((int)size);
            if ((int)GetRawInputDeviceInfoW(h, 0x20000005, d.Data, ref size) <= 0) return d;
            var caps = new byte[64];
            if (HidP_GetCaps(d.Data, caps) != HidOk) return d;
            ushort n = BitConverter.ToUInt16(caps, 48);
            if (n == 0) return d;
            var v = new byte[72 * n];
            if (HidP_GetValueCaps(0, v, ref n, d.Data) != HidOk) return d;
            for (int i = 0; i < n; i++)
            {
                int o = i * 72;
                ushort page = BitConverter.ToUInt16(v, o), link = BitConverter.ToUInt16(v, o + 6), usage = BitConverter.ToUInt16(v, o + 56);
                if (page == 0x0D && usage == 0x51 && !d.Slots.Contains(link)) d.Slots.Add(link);
                if (page == 0x01 && usage == 0x30) d.MmX = MmPerUnit(v, o, 105);
                if (page == 0x01 && usage == 0x31) d.MmY = MmPerUnit(v, o, 65);
            }
            d.Slots.Sort();
            d.Ok = d.Slots.Count > 0;
            if (d.Ok) found = true;
            Log.Trace(string.Format(System.Globalization.CultureInfo.InvariantCulture, "touchpad: {0} finger slots per report, {1:0.0000} x {2:0.0000} mm per unit", d.Slots.Count, d.MmX, d.MmY));
            return d;
        }

        /// <summary>Size of one step in millimetres, from the pad's own description; a usual pad size if that makes no sense.</summary>
        static double MmPerUnit(byte[] v, int o, double usualMm)
        {
            int exp = BitConverter.ToInt32(v, o + 32) & 0xF; if (exp > 7) exp -= 16;
            int unit = BitConverter.ToInt32(v, o + 36);
            double logical = (double)BitConverter.ToInt32(v, o + 44) - BitConverter.ToInt32(v, o + 40);
            double physical = (double)BitConverter.ToInt32(v, o + 52) - BitConverter.ToInt32(v, o + 48);
            if (logical <= 0) return 0.02;
            double mm = physical * Math.Pow(10, exp) * ((unit & 0xF) == 3 ? 25.4 : 10); // inches or centimetres
            if (mm < 30 || mm > 300) mm = usualMm;
            return mm / logical;
        }
    }
}
