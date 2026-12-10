using System;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;

namespace Pinchdeck
{
    /// <summary>
    /// Windows has gestures of its own for four fingers: switching desktops, and showing the desktop on the way down. It
    /// takes many pinches for that last one and minimizes every window. So while the pinch is on, Pinchdeck asks Windows for
    /// those touches (TouchpadGesturesController, Windows 11) and performs the swipes itself once the judge is sure.
    /// On older systems the call does not exist: the pinch still works, Windows just keeps reacting too.
    /// </summary>
    sealed class WindowsGestures
    {
        [ComImport, Guid("28c13cdd-e068-549f-89c6-1a440c6fc327"), InterfaceType(ComInterfaceType.InterfaceIsIInspectable)]
        interface IController
        {
            [PreserveSig] int GetEnabled([MarshalAs(UnmanagedType.U1)] out bool v);
            [PreserveSig] int SetEnabled([MarshalAs(UnmanagedType.U1)] bool v);
            [PreserveSig] int GetSupported(out uint v);
            [PreserveSig] int SetSupported(uint v);
            [PreserveSig] int AddPressed(ITouchHandler h, out long token);
            [PreserveSig] int RemovePressed(long token);
            [PreserveSig] int AddMoved(ITouchHandler h, out long token);
            [PreserveSig] int RemoveMoved(long token);
        }

        [ComImport, Guid("207ef171-1a73-51cd-a694-8840e09dbafa"), InterfaceType(ComInterfaceType.InterfaceIsIInspectable)]
        interface IStatics
        {
            [PreserveSig] int IsSupported([MarshalAs(UnmanagedType.U1)] out bool v);
            [PreserveSig] int CreateForProcess([MarshalAs(UnmanagedType.IUnknown)] out object o);
        }

        // TypedEventHandler<TouchpadGesturesController, PointerEventArgs>
        [ComImport, Guid("0b05a28c-2064-5b06-94f3-324fb004ece0"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        public interface ITouchHandler { [PreserveSig] int Invoke(IntPtr sender, IntPtr args); }

        sealed class Counter : ITouchHandler
        {
            public int N;
            public int Invoke(IntPtr sender, IntPtr args) { N++; return 0; }
        }

        [DllImport("combase.dll", CharSet = CharSet.Unicode)] static extern int WindowsCreateString(string s, int n, out IntPtr h);
        [DllImport("combase.dll")] static extern int WindowsDeleteString(IntPtr h);
        [DllImport("combase.dll")] static extern int RoGetActivationFactory(IntPtr cls, ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object f);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassNameW(IntPtr h, StringBuilder s, int n);

        const uint FourAndFive = 2 | 4; // movements only: taps and presses stay with Windows
        readonly Counter counter = new Counter();
        IController controller;
        bool tried, held, desktopShown;

        /// <summary>Grows while Windows hands us the touches; that it does is the proof that it keeps out of them.</summary>
        public int Events { get { return counter.N; } }

        /// <summary>Must be called on one and the same thread, which has a message loop.</summary>
        public void Hold(bool on)
        {
            if (on && !UsesDefaults()) on = false; // the user gave four fingers another meaning: theirs wins
            if (on == held) return;
            try
            {
                if (on && !tried) { tried = true; Create(); }
                if (controller == null) return;
                if (on && controller.SetSupported(FourAndFive) < 0) return;
                if (controller.SetEnabled(on) >= 0) held = on;
                Log.Trace("windows gestures: " + (held ? "ours" : "released"));
            }
            catch (Exception e) { Log.Write("windows gestures", e); controller = null; }
        }

        void Create()
        {
            if (Environment.OSVersion.Version.Build < 22000) return;
            const string name = "Windows.UI.Input.TouchpadGesturesController";
            IntPtr cls;
            if (WindowsCreateString(name, name.Length, out cls) < 0) return;
            object f;
            Guid iid = typeof(IStatics).GUID;
            int hr = RoGetActivationFactory(cls, ref iid, out f);
            WindowsDeleteString(cls);
            if (hr < 0) return;
            bool ok; object o;
            var statics = (IStatics)f;
            if (statics.IsSupported(out ok) < 0 || !ok || statics.CreateForProcess(out o) < 0 || o == null) return;
            var c = (IController)o;
            long token;
            if (c.AddPressed(counter, out token) >= 0 && c.AddMoved(counter, out token) >= 0) controller = c;
        }

        static bool UsesDefaults() { return Choice("FourFingerSlideEnabled", 1) == 1; }

        /// <summary>What the user picked in Settings, Bluetooth and devices, Touchpad.</summary>
        static int Choice(string name, int usual)
        {
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\PrecisionTouchPad"))
                {
                    object v = k == null ? null : k.GetValue(name);
                    return v is int && (int)v != -1 ? (int)v : usual;
                }
            }
            catch (Exception) { return usual; }
        }

        /// <summary>The same things Windows does for four fingers.</summary>
        public void Perform(Gesture g)
        {
            const ushort Win = 0x5B, Ctrl = 0x11, Tab = 0x09, D = 0x44, LeftKey = 0x25, RightKey = 0x27;
            bool desktop = DesktopInFront();
            if (g == Gesture.Left) Native.PressKeys(Win, Ctrl, RightKey); // the desktops follow the fingers
            else if (g == Gesture.Right) Native.PressKeys(Win, Ctrl, LeftKey);
            else if (g == Gesture.Up && desktopShown && desktop) Native.PressKeys(Win, D); // brings the windows back
            else if (g == Gesture.Up) Native.PressKeys(Win, Tab);
            else if (g == Gesture.Down && !desktop) Native.PressKeys(Win, D);
            desktopShown = g == Gesture.Down;
        }

        static bool DesktopInFront()
        {
            var s = new StringBuilder(64);
            GetClassNameW(Native.GetForegroundWindow(), s, s.Capacity);
            return s.ToString() == "WorkerW" || s.ToString() == "Progman";
        }
    }
}
