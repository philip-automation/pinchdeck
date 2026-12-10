using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Interop;

[assembly: AssemblyTitle("Pinchdeck")]
[assembly: AssemblyDescription("Pinchdeck")]
[assembly: AssemblyProduct("Pinchdeck")]
[assembly: AssemblyCompany("Pinchdeck contributors")]
[assembly: AssemblyCopyright("MIT License")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8", FrameworkDisplayName = ".NET Framework 4.8")]

namespace Pinchdeck
{
    /// <summary>
    /// Pinchdeck.exe                  opens or closes the launcher; a freshly downloaded copy offers to install itself
    /// Pinchdeck.exe --background     starts hidden (this is what "Start with Windows" uses)
    /// Pinchdeck.exe "C:\some\file"   adds the file to the grid
    /// Pinchdeck.exe --install        installs without asking;  --uninstall [--silent]  removes everything
    /// Pinchdeck.exe --quit           ends the running copy
    /// </summary>
    static class Program
    {
        const string ControlTitle = "Pinchdeck.Control.5E1C7A2B";
        const int CmdToggle = 1, CmdQuit = 2, WM_COPYDATA = 0x004A;
        static Mutex instance;
        static HwndSource control;
        static LauncherWindow window;

        public static string ExePath { get { return Assembly.GetExecutingAssembly().Location; } }
        public static string Version { get { return Assembly.GetExecutingAssembly().GetName().Version.ToString(3); } }
        public static string SettingsFile { get { return Path.Combine(Log.Dir, "settings.txt"); } }

        [STAThread]
        static int Main(string[] args)
        {
            string cmd = args.Length > 0 && args[0].StartsWith("--") ? args[0].ToLowerInvariant() : "";
            if (cmd == "--quit") { Signal(CmdQuit, false); return 0; }
            if (cmd == "--install" || cmd == "--uninstall" || (cmd == "" && NeedsSetup())) return SetupMain(cmd, args.Contains("--silent"));

            bool first;
            instance = new Mutex(true, @"Local\Pinchdeck.Instance.5E1C7A2B", out first);
            string[] files = cmd == "" ? args : new string[0];
            if (!first)
            {
                if (files.Length > 0) foreach (string f in files) SendFile(f);
                else if (cmd != "--background") Signal(CmdToggle, true);
                return 0;
            }
            Run(cmd != "--background", files, args.Contains("--testing"));
            GC.KeepAlive(instance);
            return 0;
        }

        static bool NeedsSetup()
        {
            if (Setup.IsInstalledCopy) return false;
            return !ExePath.Equals(new Settings(SettingsFile).Portable, StringComparison.OrdinalIgnoreCase);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static int SetupMain(string cmd, bool silent)
        {
            Native.SetCurrentProcessExplicitAppUserModelID(Classifier.SelfId);
            Lang.Use(new Settings(SettingsFile).Language);
            return Setup.Start(cmd, silent);
        }

        // ---------------------------------------------------------------- talking to the running copy

        /// <summary>The quick path: a second start only pokes the running copy, without loading any UI.</summary>
        static IntPtr Running(bool wait)
        {
            for (int i = 0; i < (wait ? 100 : 1); i++) // it may still be starting
            {
                IntPtr h = Native.FindWindowW(null, ControlTitle);
                if (h != IntPtr.Zero)
                {
                    uint pid;
                    Native.GetWindowThreadProcessId(h, out pid);
                    Native.AllowSetForegroundWindow(pid);
                    return h;
                }
                if (wait) Thread.Sleep(50);
            }
            return IntPtr.Zero;
        }

        static void Signal(int command, bool wait)
        {
            IntPtr h = Running(wait);
            if (h != IntPtr.Zero) Native.PostMessageW(h, Native.WM_APP + command, IntPtr.Zero, IntPtr.Zero);
        }

        public static void ToggleRunning() { Signal(CmdToggle, true); }

        /// <summary>Asks the running copy to end and waits for it.</summary>
        public static void QuitRunning()
        {
            Signal(CmdQuit, false);
            for (int i = 0; i < 60 && Native.FindWindowW(null, ControlTitle) != IntPtr.Zero; i++) Thread.Sleep(50);
        }

        static void SendFile(string file)
        {
            IntPtr h = Running(true), result;
            if (h == IntPtr.Zero) return;
            string path = Path.GetFullPath(file);
            var data = new COPYDATASTRUCT { Kind = new IntPtr(1), Size = (path.Length + 1) * 2, Data = Marshal.StringToHGlobalUni(path) };
            Native.SendMessageTimeoutW(h, WM_COPYDATA, IntPtr.Zero, ref data, 2, 3000, out result);
            Marshal.FreeHGlobal(data.Data);
        }

        // ---------------------------------------------------------------- the launcher itself

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Run(bool showNow, string[] files, bool testing)
        {
            Native.SetCurrentProcessExplicitAppUserModelID(Classifier.SelfId);
            AppDomain.CurrentDomain.UnhandledException += (s, e) => Log.Write("fatal", e.ExceptionObject as Exception);
            try
            {
                Directory.CreateDirectory(Log.Dir); // remembers what was compiled last time: a quicker start
                System.Runtime.ProfileOptimization.SetProfileRoot(Log.Dir);
                System.Runtime.ProfileOptimization.StartProfile("startup.profile");
            }
            catch (Exception e) { Log.Write("profile", e); }

            var settings = new Settings(SettingsFile);
            Log.Debug = settings.Debug;
            Lang.Use(settings.Language);
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            var win = window = new LauncherWindow(new Catalog(), new LayoutStore(Path.Combine(Log.Dir, "layout.txt")), settings);
            app.DispatcherUnhandledException += (s, e) =>
            {
                // Never leave a broken full-screen window on top of the desktop.
                Log.Write("ui", e.Exception);
                e.Handled = true;
                win.HideNow();
            };
            control = new HwndSource(new HwndSourceParameters(ControlTitle, 0, 0) { WindowStyle = unchecked((int)0x80000000), ExtendedWindowStyle = Native.WS_EX_TOOLWINDOW });
            control.AddHook((IntPtr h, int msg, IntPtr w, IntPtr l, ref bool handled) =>
            {
                if (msg == Native.WM_APP + CmdToggle) { handled = true; win.Dispatcher.BeginInvoke(new Action(win.Toggle)); }
                else if (msg == Native.WM_APP + CmdQuit) { handled = true; Quit(); }
                else if (testing && (msg == Native.WM_APP + 3 || msg == Native.WM_APP + 4)) { handled = true; int dir = msg == Native.WM_APP + 3 ? 1 : -1; win.Dispatcher.BeginInvoke(new Action(() => win.OnPinch(dir))); }
                else if (msg == WM_COPYDATA)
                {
                    handled = true;
                    var data = (COPYDATASTRUCT)Marshal.PtrToStructure(l, typeof(COPYDATASTRUCT));
                    if (data.Kind != new IntPtr(1) || data.Size < 4 || data.Size > 70000) return IntPtr.Zero;
                    string path = Marshal.PtrToStringUni(data.Data, data.Size / 2 - 1);
                    win.Dispatcher.BeginInvoke(new Action(() => { win.AddFiles(new[] { path }); win.Toggle(); }));
                    return new IntPtr(1);
                }
                return IntPtr.Zero;
            });
            win.Testing = testing;
            win.Prepare();
            win.Pad = new Touchpad(dir => win.Dispatcher.BeginInvoke(new Action(() => win.OnPinch(dir))), settings.Pinch);
            if (files.Length > 0) win.AddFiles(files);
            if (showNow) win.Toggle();
            app.Run();
            if (win.Pad != null) win.Pad.Enable(false); // Windows gets its gestures back
        }

        public static void Quit()
        {
            window.Quitting = true;
            window.Dispatcher.BeginInvoke(new Action(() => { window.HideNow(); Application.Current.Shutdown(); }));
        }
    }
}
