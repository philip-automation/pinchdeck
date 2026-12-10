using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Security.Principal;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace Pinchdeck
{
    /// <summary>
    /// The program is its own installer: it copies itself into the user's profile and registers there like any other app.
    /// Nothing outside the profile is touched, so no administrator rights are needed.
    /// </summary>
    static class Setup
    {
        const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\Pinchdeck";
        const string Site = "https://github.com/philip-automation/pinchdeck";

        static string Dir { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Programs\Pinchdeck"); } }
        static string Exe { get { return Path.Combine(Dir, "Pinchdeck.exe"); } }
        static string Shortcut { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Pinchdeck.lnk"); } }

        public static bool IsInstalledCopy { get { return Program.ExePath.Equals(Exe, StringComparison.OrdinalIgnoreCase); } }
        public static bool IsInstalled { get { return File.Exists(Exe); } }

        public static int Start(string cmd, bool silent)
        {
            try
            {
                if (cmd == "--install") { Install(); return 0; }
                if (cmd == "--uninstall" && silent) { Remove(); return 0; }
            }
            catch (Exception e) { Log.Write("setup", e); return 1; }
            new Application { ShutdownMode = ShutdownMode.OnMainWindowClose }.Run(new SetupWindow(cmd == "--uninstall"));
            return 0;
        }

        public static void Install()
        {
            bool update = IsInstalled;
            Program.QuitRunning();
            Directory.CreateDirectory(Dir);
            if (!IsInstalledCopy)
                for (int i = 0; ; i++)
                {
                    try { File.Copy(Program.ExePath, Exe, true); break; }
                    catch (IOException) { if (i >= 20) throw; Thread.Sleep(150); } // the old copy is still closing
                }
            try { File.Delete(Exe + ":Zone.Identifier"); } catch (Exception) { }

            ShellLink.Write(Shortcut, Exe, Dir, Classifier.SelfId);
            using (var k = Registry.CurrentUser.CreateSubKey(UninstallKey))
            {
                k.SetValue("DisplayName", "Pinchdeck");
                k.SetValue("DisplayVersion", Program.Version);
                k.SetValue("DisplayIcon", Exe + ",0");
                k.SetValue("Publisher", "Pinchdeck contributors");
                k.SetValue("InstallLocation", Dir);
                k.SetValue("UninstallString", "\"" + Exe + "\" --uninstall");
                k.SetValue("QuietUninstallString", "\"" + Exe + "\" --uninstall --silent");
                k.SetValue("URLInfoAbout", Site);
                k.SetValue("EstimatedSize", (int)(new FileInfo(Exe).Length / 1024), RegistryValueKind.DWord);
                k.SetValue("NoModify", 1, RegistryValueKind.DWord);
                k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
            }
            if (!update) Autostart.Set(true, Exe); // an update leaves the user's choice alone
            var settings = new Settings(Program.SettingsFile);
            if (settings.Portable.Length > 0) { settings.Portable = ""; settings.Save(); }
            Launch(Exe, "--background");
        }

        public static void Remove()
        {
            Program.QuitRunning();
            Autostart.Set(false, Exe);
            Registry.CurrentUser.DeleteSubKeyTree(UninstallKey, false);
            if (File.Exists(Shortcut)) File.Delete(Shortcut);
            for (int i = 0; i < 10 && Directory.Exists(Log.Dir); i++)
                try { Directory.Delete(Log.Dir, true); } catch (Exception) { Thread.Sleep(150); }
            if (!IsInstalled) return;
            // A running program cannot delete itself: leave that to the command line, a moment after we are gone.
            Process.Start(new ProcessStartInfo("cmd.exe", "/d /c ping -n 3 127.0.0.1 >nul & del /f /q \"" + Exe + "\" & rmdir \"" + Dir + "\"")
            {
                CreateNoWindow = true, UseShellExecute = false, WorkingDirectory = Path.GetTempPath()
            });
        }

        /// <summary>The launcher must not inherit administrator rights from the installer: every app it opens would get them too.</summary>
        static void Launch(string exe, string args)
        {
            if (new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator))
            {
                try
                {
                    dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
                    dynamic desktop = shell.Windows().FindWindowSW(0, 0, 8, 0, 1);
                    desktop.Document.Application.ShellExecute(exe, args, Path.GetDirectoryName(exe), "open", 1);
                    return;
                }
                catch (Exception e) { Log.Write("start through the desktop", e); }
            }
            Process.Start(new ProcessStartInfo(exe, args) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(exe) });
        }
    }

    /// <summary>A shortcut that carries the same application id as the program, so a taskbar pin belongs to it.</summary>
    static class ShellLink
    {
        [ComImport, Guid("00021401-0000-0000-C000-000000000046")]
        class Link { }

        [ComImport, Guid("000214F9-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IShellLinkW
        {
            void GetPath(IntPtr file, int n, IntPtr data, uint flags);
            void GetIDList(out IntPtr pidl);
            void SetIDList(IntPtr pidl);
            void GetDescription(IntPtr name, int n);
            void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string name);
            void GetWorkingDirectory(IntPtr dir, int n);
            void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string dir);
            void GetArguments(IntPtr args, int n);
            void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string args);
            void GetHotkey(out short key);
            void SetHotkey(short key);
            void GetShowCmd(out int show);
            void SetShowCmd(int show);
            void GetIconLocation(IntPtr path, int n, out int index);
            void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string path, int index);
            void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string path, uint reserved);
            void Resolve(IntPtr h, uint flags);
            void SetPath([MarshalAs(UnmanagedType.LPWStr)] string file);
        }

        [StructLayout(LayoutKind.Sequential)]
        struct PROPVARIANT { public ushort vt, a, b, c; public IntPtr p, q; }

        [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IPropertyStore
        {
            void GetCount(out uint n);
            void GetAt(uint i, out PROPERTYKEY key);
            void GetValue(ref PROPERTYKEY key, out PROPVARIANT v);
            void SetValue(ref PROPERTYKEY key, ref PROPVARIANT v);
            void Commit();
        }

        public static void Write(string file, string exe, string dir, string appId)
        {
            object o = new Link();
            var link = (IShellLinkW)o;
            link.SetPath(exe);
            link.SetWorkingDirectory(dir);
            link.SetIconLocation(exe, 0);
            var key = new PROPERTYKEY("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3", 5); // System.AppUserModel.ID
            var v = new PROPVARIANT { vt = 31, p = Marshal.StringToCoTaskMemUni(appId) };
            ((IPropertyStore)o).SetValue(ref key, ref v);
            ((IPropertyStore)o).Commit();
            ((IPersistFile)o).Save(file, true);
            Marshal.FreeCoTaskMem(v.p);
            Marshal.ReleaseComObject(o);
        }
    }

    /// <summary>The first thing a new user sees: one card, one button.</summary>
    sealed class SetupWindow : Window
    {
        readonly ResourceDictionary styles = (ResourceDictionary)XamlReader.Parse(Styles.Xaml);
        readonly StackPanel body = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        readonly TextBlock note = new TextBlock();

        public SetupWindow(bool remove)
        {
            Title = "Pinchdeck";
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            ResizeMode = ResizeMode.NoResize;
            Background = Brushes.Transparent;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Width = 540; Height = 600;
            FontFamily = LauncherWindow.Face;
            Foreground = Brushes.White;
            UseLayoutRounding = true;
            Icon = Art(48);

            var card = new Border
            {
                Margin = new Thickness(40), CornerRadius = new CornerRadius(30), BorderThickness = new Thickness(1),
                Background = new LinearGradientBrush(new GradientStopCollection { new GradientStop(Color.FromRgb(0x2E, 0x27, 0x4E), 0), new GradientStop(Color.FromRgb(0x1C, 0x1B, 0x2B), 0.55), new GradientStop(Color.FromRgb(0x15, 0x15, 0x20), 1) }, new Point(0.1, 0), new Point(0.6, 1)),
                BorderBrush = new LinearGradientBrush(Color.FromArgb(0x60, 255, 255, 255), Color.FromArgb(0x14, 255, 255, 255), 90),
                Effect = new DropShadowEffect { BlurRadius = 40, ShadowDepth = 12, Direction = 270, Opacity = 0.5 }
            };
            var g = new Grid();
            var close = new Button { Style = (Style)styles["Round"], HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 12, 12, 0) };
            close.Content = new System.Windows.Shapes.Path { Data = Geometry.Parse("M 0,0 L 11,11 M 11,0 L 0,11"), Stroke = Brushes.White, StrokeThickness = 1.6, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
            close.Click += (s, e) => Close();
            body.Margin = new Thickness(44, 20, 44, 20);
            g.Children.Add(body);
            g.Children.Add(close);
            card.Child = g;
            Content = card;
            card.MouseLeftButtonDown += (s, e) => { if (e.ButtonState == MouseButtonState.Pressed) DragMove(); };
            PreviewKeyDown += (s, e) => { if (e.Key == Key.Escape) Close(); };
            if (remove) RemovePage(); else InstallPage();
            Opacity = 0;
            Loaded += (s, e) => Tile.Anim(this, OpacityProperty, 1, LauncherWindow.Ms(220));
        }

        static BitmapSource Art(int size)
        {
            using (var s = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("logo.png"))
            {
                if (s == null) return null;
                var b = new BitmapImage();
                b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.DecodePixelWidth = size * 2; b.StreamSource = s; b.EndInit(); b.Freeze();
                return b;
            }
        }

        TextBlock Text(string s, double size, double opacity, double top, bool bold = false)
        {
            return new TextBlock
            {
                Text = s, FontSize = size, Opacity = opacity, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap,
                FontWeight = bold ? FontWeights.Bold : FontWeights.Normal, Margin = new Thickness(0, top, 0, 0), LineHeight = size * 1.4
            };
        }

        void Head(string title, string sub)
        {
            body.Children.Clear();
            body.Children.Add(new Image { Source = Art(104), Width = 104, Height = 104 });
            body.Children.Add(Text(title, 30, 1, 18, true));
            body.Children.Add(Text(sub, 15.5, 0.72, 4));
        }

        Button Add(string style, string text, double top, Action act)
        {
            var b = new Button { Style = (Style)styles[style], Content = text, Margin = new Thickness(0, top, 0, 0) };
            b.Click += (s, e) => act();
            body.Children.Add(b);
            return b;
        }

        void AddNote(string text, double top)
        {
            note.Text = text; note.FontSize = 12; note.Opacity = 0.5; note.TextAlignment = TextAlignment.Center; note.TextWrapping = TextWrapping.Wrap;
            note.Margin = new Thickness(0, top, 0, 0); note.LineHeight = 17;
            body.Children.Add(note);
        }

        void InstallPage()
        {
            Head("Pinchdeck", Lang.T("setup.tagline"));
            Button go = null;
            go = Add("Primary", Lang.T(Setup.IsInstalled ? "setup.update" : "setup.install"), 34, () => Work(go, Setup.Install, Done));
            go.IsDefault = true;
            Add("Quiet", Lang.T("setup.run"), 8, () =>
            {
                var settings = new Settings(Program.SettingsFile) { Portable = Program.ExePath };
                settings.Save();
                Process.Start(new ProcessStartInfo(Program.ExePath) { UseShellExecute = false });
                Close();
            });
            AddNote(Lang.T("setup.note"), 18);
        }

        void Work(Button b, Action job, Action then)
        {
            b.IsEnabled = false;
            var t = new Thread(() =>
            {
                Exception error = null;
                try { job(); } catch (Exception e) { error = e; Log.Write("setup", e); }
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (error == null) { then(); return; }
                    b.IsEnabled = true;
                    note.Text = Lang.T("setup.failed", error.Message);
                    note.Opacity = 0.95;
                }));
            });
            t.SetApartmentState(ApartmentState.STA);
            t.IsBackground = true;
            t.Start();
        }

        void Done()
        {
            body.Children.Clear();
            body.Children.Add(new Image { Source = Art(72), Width = 72, Height = 72 });
            body.Children.Add(Text(Lang.T("welcome"), 26, 1, 12, true));
            string key = new Settings(Program.SettingsFile).Hotkey;
            Tip("M 3,20 C 3,12 7,10 10,13 M 17,20 C 17,12 13,10 10,13 M 10,2 L 10,8 M 7,5.5 L 10,8.5 L 13,5.5", Lang.T("welcome.pinch"), 20);
            if (key.Length > 0) Tip("M 1,4 H 19 V 16 H 1 Z M 4,8 H 5 M 8,8 H 9 M 12,8 H 13 M 15.5,8 H 16.5 M 6,12 H 14", Lang.T("welcome.key", key.Replace("+", " + ")), 10);
            Tip("M 7,1 H 13 M 8,1 V 8 L 5,12 H 15 L 12,8 V 1 M 10,12 V 19", Lang.T("welcome.pin"), 10);
            Add("Primary", Lang.T("welcome.go"), 24, () => { Program.ToggleRunning(); Close(); }).IsDefault = true;
        }

        void Tip(string icon, string text, double top)
        {
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(38) });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.Children.Add(new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse(icon), Stroke = new SolidColorBrush(Color.FromRgb(0xC9, 0xA8, 0xFF)), StrokeThickness = 1.6, Width = 20, Height = 20,
                StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center
            });
            var t = new TextBlock { Text = text, FontSize = 13.5, Opacity = 0.85, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center, LineHeight = 19 };
            Grid.SetColumn(t, 1);
            g.Children.Add(t);
            body.Children.Add(new Border { CornerRadius = new CornerRadius(14), Background = new SolidColorBrush(Color.FromArgb(0x12, 255, 255, 255)), Padding = new Thickness(16, 11, 14, 11), Margin = new Thickness(0, top, 0, 0), Child = g });
        }

        void RemovePage()
        {
            Head(Lang.T("remove"), Lang.T("remove.sub"));
            Button go = null;
            go = Add("Primary", Lang.T("remove.do"), 34, () => Work(go, Setup.Remove, Close));
            Add("Quiet", Lang.T("cancel"), 8, Close);
            AddNote("", 8);
        }
    }
}
