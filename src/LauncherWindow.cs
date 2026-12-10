using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace Pinchdeck
{
    sealed class LauncherWindow : Window, ISettingsHost
    {
        enum State { Hidden, Opening, Open, Closing }
        enum Press { None, Tile, DragTile, Empty, DragPage }

        readonly Catalog catalog;
        readonly LayoutStore store;
        readonly Settings settings;
        public static readonly FontFamily Face = new FontFamily("Inter, Segoe UI Variable Text, Segoe UI");
        readonly FontFamily font = Face;
        readonly Stopwatch clock = Stopwatch.StartNew();
        readonly WheelPager pager = new WheelPager();

        readonly Grid root = new Grid(), content = new Grid();
        readonly Image sharp = new Image(), blurred = new Image();
        readonly Canvas strip = new Canvas(), dragLayer = new Canvas();
        readonly TranslateTransform slide = new TranslateTransform();
        readonly ScaleTransform zoom = new ScaleTransform(1, 1);
        readonly StackPanel dots = new StackPanel();
        readonly TextBlock nothing = new TextBlock(), hint = new TextBlock();
        readonly TextBox search;
        readonly Border pill = new Border();
        readonly ResourceDictionary styles;
        readonly Button gear;
        readonly SettingsSheet sheet;

        List<AppItem> apps = new List<AppItem>();
        List<AppItem> pendingApps;
        readonly Dictionary<AppItem, Tile> tiles = new Dictionary<AppItem, Tile>();
        List<Tile> shown = new List<Tile>();

        IntPtr hwnd;
        State stateNow = State.Hidden;
        State state
        {
            get { return stateNow; }
            set { stateNow = value; Trace("state " + value); }
        }
        void Trace(string s) { if (Testing) Log.Write(clock.ElapsedMilliseconds + " " + s, null); }
        long closedAt = -100000, menuClosedAt = -100000, openedAt = -100000;
        int openId;
        bool loaded, openWhenLoaded;
        bool modal;          // a file dialog of ours is open: losing the focus to it is fine
        string lookFor;      // just added by hand: go to it as soon as it is there
        public bool Quitting, Testing;
        public Touchpad Pad;
        public Action Opened;
        AppWatcher watcher;
        readonly DispatcherTimer changeTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1500) };

        // layout, in WPF units
        double W = 1920, H = 1080, left, top, cellW, cellH, iconSize, labelSize = 13.5;
        int cols = 7, rows = 5, iconPx = 104;
        int page, selected = -1;

        // mouse
        Press press = Press.None;
        Point pressAt;
        Tile pressTile;
        Vector grab;
        double slideBase;
        long pressTime;
        List<Tile> orderBefore;
        readonly DispatcherTimer edgeTimer = new DispatcherTimer(), closeTimer = new DispatcherTimer(), hintTimer = new DispatcherTimer(), trimTimer = new DispatcherTimer();
        int edgeDir;
        ContextMenu menu;

        public LauncherWindow(Catalog catalog, LayoutStore store, Settings settings)
        {
            this.catalog = catalog;
            this.store = store;
            this.settings = settings;
            styles = (ResourceDictionary)XamlReader.Parse(Styles.Xaml);
            Title = "Pinchdeck";
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.Manual;
            ShowInTaskbar = false;
            ShowActivated = false;
            Topmost = true;
            Background = Brushes.Black;
            UseLayoutRounding = true;
            TextOptions.SetTextRenderingMode(this, TextRenderingMode.Grayscale);
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);

            sharp.Stretch = blurred.Stretch = Stretch.Fill;
            RenderOptions.SetBitmapScalingMode(sharp, BitmapScalingMode.NearestNeighbor);
            RenderOptions.SetBitmapScalingMode(blurred, BitmapScalingMode.Linear);
            root.Background = Brushes.Black;
            root.ClipToBounds = true;
            root.Children.Add(sharp);
            root.Children.Add(blurred);
            root.Children.Add(content);
            strip.RenderTransform = slide;
            content.RenderTransform = zoom;
            content.RenderTransformOrigin = new Point(0.5, 0.5);
            content.Children.Add(strip);

            search = new TextBox { Style = (Style)styles["Search"], FontFamily = font };
            pill.Style = (Style)styles["Pill"];
            pill.Child = search;
            pill.MouseLeftButtonDown += (s, e) => { search.Focus(); e.Handled = true; };
            content.Children.Add(pill);

            dots.Orientation = Orientation.Horizontal;
            dots.HorizontalAlignment = HorizontalAlignment.Center;
            dots.VerticalAlignment = VerticalAlignment.Bottom;
            content.Children.Add(dots);

            foreach (var t in new[] { nothing, hint })
            {
                t.FontFamily = font; t.Foreground = Brushes.White; t.IsHitTestVisible = false;
                t.HorizontalAlignment = HorizontalAlignment.Center;
                content.Children.Add(t);
            }
            nothing.FontSize = 22; nothing.Opacity = 0.75; nothing.VerticalAlignment = VerticalAlignment.Center; nothing.Visibility = Visibility.Hidden;
            hint.FontSize = 14; hint.Opacity = 0; hint.VerticalAlignment = VerticalAlignment.Bottom;
            dragLayer.IsHitTestVisible = false;
            gear = new Button { Style = (Style)styles["Round"], HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom };
            gear.Content = new Path { Data = Geometry.Parse(Styles.Gear), Fill = Brushes.White, Stretch = Stretch.Uniform, Width = 21, Height = 21 };
            gear.Click += (s, e) => OpenSettings(0);
            content.Children.Add(gear);
            content.Children.Add(dragLayer);
            sheet = new SettingsSheet(this, styles, font);
            root.Children.Add(sheet);
            Content = root;
            SetTexts();

            root.AllowDrop = true;
            root.DragOver += (s, e) => { e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Link | DragDropEffects.Copy : DragDropEffects.None; e.Handled = true; };
            root.Drop += (s, e) => { e.Handled = true; var files = e.Data.GetData(DataFormats.FileDrop) as string[]; if (files != null) AddFiles(files); };

            search.TextChanged += (s, e) => { if (state != State.Hidden) OnSearch(); };
            PreviewKeyDown += OnKey;
            root.MouseLeftButtonDown += OnDown;
            root.MouseMove += OnMove;
            root.MouseLeftButtonUp += OnUp;
            root.MouseRightButtonUp += OnRight;
            root.LostMouseCapture += (s, e) => { if (press != Press.None && !root.IsMouseCaptured) CancelPress(); };
            root.PreviewMouseWheel += (s, e) => { if (sheet.IsOpen) return; e.Handled = true; Wheel(-e.Delta); };
            Deactivated += (s, e) => { Trace("deactivated"); if (!modal && (state == State.Open || state == State.Opening)) BeginClose(); };

            changeTimer.Tick += (s, e) => { changeTimer.Stop(); Refresh(); };
            edgeTimer.Tick += (s, e) => { edgeTimer.Interval = TimeSpan.FromMilliseconds(800); FlipWhileDragging(); };
            closeTimer.Tick += (s, e) => HideNow();
            trimTimer.Interval = TimeSpan.FromSeconds(8);
            trimTimer.Tick += (s, e) => { trimTimer.Stop(); if (state == State.Hidden) Native.TrimMemory(); };
            hintTimer.Interval = TimeSpan.FromSeconds(3);
            hintTimer.Tick += (s, e) => { hintTimer.Stop(); Tile.Anim(hint, OpacityProperty, 0, Ms(250)); };
        }

        bool Searching { get { return search.Text.Trim().Length > 0; } }
        int PerPage { get { return cols * rows; } }
        int Pages { get { return Math.Max(1, (shown.Count + PerPage - 1) / PerPage); } }
        public static int Ms(int ms) { return SystemParameters.ClientAreaAnimation ? ms : 0; }

        // ---------------------------------------------------------------- start, show, hide

        public void Prepare()
        {
            hwnd = new WindowInteropHelper(this).EnsureHandle();
            if (!Testing) // a normal window is easier to drive from test tools
                Native.SetWindowLongW(hwnd, Native.GWL_EXSTYLE, Native.GetWindowLongW(hwnd, Native.GWL_EXSTYLE) | Native.WS_EX_TOOLWINDOW);
            Native.SetDwm(hwnd, Native.DWMWA_TRANSITIONS_FORCEDISABLED, 1);
            Native.SetDwm(hwnd, Native.DWMWA_WINDOW_CORNER_PREFERENCE, 1);
            Native.SetDwm(hwnd, Native.DWMWA_BORDER_COLOR, unchecked((int)0xFFFFFFFE));
            HwndSource.FromHwnd(hwnd).AddHook(Hook);
            Measure(CursorMonitor());
            Refresh();
            ApplyHotkey(settings.Hotkey);
            watcher = new AppWatcher(hwnd, () => Dispatcher.BeginInvoke(new Action(ProgramsChanged)));
        }

        /// <summary>Something was installed or removed. Installers touch many files, so wait until it is quiet.</summary>
        void ProgramsChanged()
        {
            changeTimer.Stop();
            changeTimer.Start();
        }

        IntPtr Hook(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool handled)
        {
            if (msg == Native.WM_MOUSEHWHEEL)
            {
                handled = true;
                Wheel((short)((w.ToInt64() >> 16) & 0xFFFF));
            }
            else if (msg == WmHotkey) { handled = true; Toggle(); }
            else if (msg == AppWatcher.Message) { handled = true; ProgramsChanged(); }
            return IntPtr.Zero;
        }

        static RECT CursorMonitor()
        {
#if DEMO
            if (Demo.W > 0) return new RECT { Left = -6000, Top = 0, Right = -6000 + Demo.W, Bottom = Demo.H };
#endif
            POINT p;
            Native.GetCursorPos(out p);
            var mi = new MONITORINFO();
            mi.cbSize = Marshal.SizeOf(typeof(MONITORINFO));
            Native.GetMonitorInfoW(Native.MonitorFromPoint(p, 2), ref mi);
            return mi.rcMonitor;
        }

        public void Toggle()
        {
            Trace("toggle, state " + state + ", closed " + (clock.ElapsedMilliseconds - closedAt) + " ms ago");
            // The second half of a double click on the icon must not close what the first half opened.
            if (state != State.Hidden && clock.ElapsedMilliseconds - openedAt < 600) return;
            if (state == State.Open || state == State.Opening) { BeginClose(); return; }
            if (state == State.Closing) return;
            // The click that took the focus away also reached the taskbar icon: that was "close", not "open again".
            if (clock.ElapsedMilliseconds - closedAt < 250) return;
            if (!loaded) { openWhenLoaded = true; return; }
            Open();
        }

        /// <summary>Four or five fingers on the touchpad: together opens, apart closes.</summary>
        public void OnPinch(int direction)
        {
            Trace("pinch " + direction);
            if (direction < 0) { if (state == State.Open || state == State.Opening) BeginClose(); return; }
            if (state != State.Hidden || Native.GameIsFullScreen()) return;
            if (!loaded) { openWhenLoaded = true; return; }
            if (!TouchLink.MissionControlVisible()) { Open(); return; }
            // It has been told to go; wait for that, or its way out would take the focus back from us.
            var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) };
            t.Tick += (s, e) => { t.Stop(); if (state == State.Hidden) Open(); };
            t.Start();
        }

        void Open()
        {
            state = State.Opening;
            if (Pad != null) Pad.LauncherVisible = true;
            openedAt = clock.ElapsedMilliseconds;
            int id = ++openId;
            RECT r = CursorMonitor();
            var back = Backdrop.Capture(r);

            Native.SetDwm(hwnd, Native.DWMWA_CLOAK, 1); // drawn in full before anyone sees it: no flash
            MoveTo(r);
            Show();
            MoveTo(r);
            sharp.Source = back.Sharp;
            blurred.Source = back.Blurred;
            search.Text = "";
            Measure(r);
            Rebuild(0);
            GoTo(0, 0);
            Select(-1);
            Tile.Anim(blurred, OpacityProperty, 0, 0);
            Tile.Anim(content, OpacityProperty, 0, 0);
            SetZoom(1.14, 0);
            UpdateLayout();

            int frames = 0;
            bool done = false;
            EventHandler onFrame = null;
            var fallback = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) };
            Action go = () =>
            {
                if (done) return;
                done = true;
                CompositionTarget.Rendering -= onFrame;
                fallback.Stop();
                if (state == State.Opening && id == openId) Reveal();
            };
            onFrame = (s, e) => { if (++frames >= 3) go(); };
            fallback.Tick += (s, e) => go();
            CompositionTarget.Rendering += onFrame;
            fallback.Start();
        }

        void MoveTo(RECT r)
        {
            Native.SetWindowPos(hwnd, new IntPtr(-1), r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top, Native.SWP_NOACTIVATE);
        }

        void Reveal()
        {
            Native.SetDwm(hwnd, Native.DWMWA_CLOAK, 0);
            state = State.Open;
            TakeFocus(openId, 0);
            Tile.Anim(blurred, OpacityProperty, 1, Ms(240));
            Tile.Anim(content, OpacityProperty, 1, Ms(220));
            SetZoom(1, Ms(320));
            Refresh();
            if (Opened != null) Opened();
        }

        void TakeFocus(int id, int attempt)
        {
            if (state != State.Open || id != openId) return;
#if DEMO
            if (id > 0) return; // never disturb whoever is at the computer
#endif
            Native.SetForegroundWindow(hwnd);
            if (Native.GetForegroundWindow() != hwnd) { Native.ClaimInput(); Native.SetForegroundWindow(hwnd); }
            Activate();
            search.Focus();
            Keyboard.Focus(search);
            if (Native.GetForegroundWindow() == hwnd || attempt >= 6) return;
            var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(40) };
            t.Tick += (s, e) => { t.Stop(); TakeFocus(id, attempt + 1); };
            t.Start();
        }

        void SetZoom(double k, int ms)
        {
            Tile.Anim(zoom, ScaleTransform.ScaleXProperty, k, ms);
            Tile.Anim(zoom, ScaleTransform.ScaleYProperty, k, ms);
        }

        public void BeginClose()
        {
            if (state == State.Hidden || state == State.Closing) return;
            CancelPress();
            CloseMenu();
            state = State.Closing;
            int ms = Ms(190);
            sheet.Close(ms);
            Tile.Anim(content, OpacityProperty, 0, ms);
            Tile.Anim(blurred, OpacityProperty, 0, ms);
            SetZoom(1.1, ms);
            closeTimer.Interval = TimeSpan.FromMilliseconds(ms + 15);
            closeTimer.Start();
        }

        public void HideNow()
        {
            closeTimer.Stop(); edgeTimer.Stop(); hintTimer.Stop();
            if (state == State.Hidden) return;
            CancelPress();
            CloseMenu();
            sheet.Close(0);
            state = State.Hidden;
            if (Pad != null) Pad.LauncherVisible = false;
            closedAt = clock.ElapsedMilliseconds;
            Native.SetDwm(hwnd, Native.DWMWA_CLOAK, 1);
            Hide();
            sharp.Source = blurred.Source = null;
            Tile.Anim(hint, OpacityProperty, 0, 0);
            foreach (var t in tiles.Values) { t.ZoomTo(1, 0); t.Pressed = false; t.ClearHover(); }
            trimTimer.Stop();
            trimTimer.Start();
        }

        protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
        {
            if (!Quitting) { e.Cancel = true; BeginClose(); } // Alt+F4 only hides it
            base.OnClosing(e);
        }

        // ---------------------------------------------------------------- apps and icons

        void Refresh()
        {
            changeTimer.Stop();
            var added = store.Added.ToArray();
            catalog.Post(() =>
            {
                List<AppItem> list = null;
                try { list = Catalog.Enumerate(added); }
                catch (Exception e) { Log.Write("catalog", e); }
                Dispatcher.BeginInvoke(new Action(() => Apply(list)));
            });
        }

        void Apply(List<AppItem> list)
        {
            if (list == null || list.Count == 0)
            {
                if (loaded) return; // keep what we have
                var retry = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) }; // Explorer may still be starting
                retry.Tick += (s, e) => { retry.Stop(); Refresh(); };
                retry.Start();
                return;
            }
            if (press == Press.DragTile) { pendingApps = list; return; }

            var old = apps.ToDictionary(a => a.Id, StringComparer.OrdinalIgnoreCase);
            bool changed = apps.Count != list.Count;
            var next = new List<AppItem>();
            foreach (var a in list)
            {
                AppItem o;
                if (old.TryGetValue(a.Id, out o) && o.Name == a.Name && o.Target == a.Target)
                {
                    if (o.Kind != a.Kind) { o.Kind = a.Kind; changed = true; }
                    if (o.Stamp != a.Stamp) { o.Stamp = a.Stamp; o.IconPx = 0; } // updated: maybe a new icon
                    next.Add(o);
                }
                else { next.Add(a); changed = true; }
            }
            bool first = !loaded;
            loaded = true;
            if (changed)
            {
                var sel = selected >= 0 && selected < shown.Count ? shown[selected] : null;
                apps = next;
                store.Meet(next);
                var alive = new HashSet<AppItem>(next);
                foreach (var gone in tiles.Where(p => !alive.Contains(p.Key)).ToList())
                {
                    strip.Children.Remove(gone.Value);
                    tiles.Remove(gone.Key);
                }
                Rebuild(state == State.Open && !Searching ? Ms(220) : 0);
                Select(sel == null ? -1 : shown.IndexOf(sel));
                if (page >= Pages) GoTo(Pages - 1, 0);
            }
            LoadIcons();
            if (changed) sheet.AppsArrived();
            if (lookFor != null) ShowAdded();
            if (!first && state == State.Hidden) { trimTimer.Stop(); trimTimer.Start(); }
            if (first) catalog.Post(() => Dispatcher.BeginInvoke(new Action(trimTimer.Start))); // after the last icon
            if (first && openWhenLoaded) { openWhenLoaded = false; Open(); }
        }

        void LoadIcons()
        {
            // What is on the grid first, then the tools that only search can show.
            foreach (var a in apps.Where(x => x.Kind != Kind.Junk).OrderBy(x => store.InGrid(x) ? 0 : 1))
            {
                if (a.IconPx == iconPx) continue;
                a.IconPx = iconPx;
                var app = a; int px = iconPx;
                catalog.Post(() =>
                {
                    BitmapSource bmp = null;
                    try { bmp = Catalog.LoadIcon(app, px); }
                    catch (Exception e) { Log.Write("icon " + app.Id, e); }
                    if (bmp == null) return;
                    Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
                    {
                        if (app.IconPx != px) return;
                        app.Icon = bmp;
                        Tile t;
                        if (tiles.TryGetValue(app, out t)) t.ShowIcon();
                        sheet.IconArrived(app);
                    }));
                });
            }
        }

        // ---------------------------------------------------------------- layout

        void Measure(RECT r)
        {
            double dpi = VisualTreeHelper.GetDpi(this).DpiScaleX;
            W = (r.Right - r.Left) / dpi;
            H = (r.Bottom - r.Top) / dpi;
            bool small = settings.Size == "s", large = settings.Size == "l";
            int wide = small ? 9 : large ? 6 : 7, tall = small ? 6 : large ? 4 : 5;
            cols = W >= H ? wide : Math.Max(3, tall);
            rows = W >= H ? tall : wide;
            if (W < 1000) cols = Math.Max(3, (int)(W * 0.86 / (small ? 112 : large ? 168 : 140)));
            if (H < 800) rows = Math.Max(2, (int)((H - 170) / (small ? 112 : large ? 160 : 136)));
            double head = Math.Max(84, H * 0.135), foot = Math.Max(60, H * 0.095);
            cellW = Math.Floor(Math.Min(W * 0.84 / cols, 260));
            cellH = Math.Floor((H - head - foot) / rows);
            left = Math.Round((W - cellW * cols) / 2);
            top = Math.Round(head);
            labelSize = H >= 900 ? 13.5 : 12.5;
            iconSize = Math.Floor(Math.Max(48, Math.Min(Math.Min(cellH - 2 * labelSize * 1.3 - 34, cellW - 70), large ? 160 : small ? 80 : 128)));
            pill.Margin = new Thickness(0, Math.Round((head - 38) / 2) - 4, 0, 0);
            dots.Margin = new Thickness(0, 0, 0, Math.Round(foot * 0.36));
            hint.Margin = new Thickness(0, 0, 0, Math.Round(foot * 0.36) - 22);
            gear.Margin = new Thickness(0, 0, 24, Math.Round(foot * 0.36) - 8);
            foreach (var t in tiles.Values) t.Resize(cellW, cellH, iconSize, labelSize);
            int px = (int)Math.Round(iconSize * dpi);
            if (px != iconPx) { iconPx = px; if (loaded) LoadIcons(); }
        }

        Point Slot(int i)
        {
            int p = i / PerPage, k = i % PerPage;
            return new Point(p * W + left + (k % cols) * cellW, top + (k / cols) * cellH);
        }

        void Rebuild(int ms)
        {
            var items = Searching ? Search.Find(apps, search.Text, store.InGrid) : store.Arrange(apps);
            var before = new HashSet<Tile>(shown);
            shown = new List<Tile>(items.Count);
            foreach (var a in items)
            {
                Tile t;
                if (!tiles.TryGetValue(a, out t))
                {
                    t = new Tile(a, font);
                    t.Resize(cellW, cellH, iconSize, labelSize);
                    tiles[a] = t;
                    strip.Children.Add(t);
                }
                shown.Add(t);
            }
            var visible = new HashSet<Tile>(shown);
            foreach (var t in tiles.Values) t.Visibility = visible.Contains(t) ? Visibility.Visible : Visibility.Collapsed;
            for (int i = 0; i < shown.Count; i++) PlaceAt(i, before.Contains(shown[i]) ? ms : 0);
            nothing.Visibility = Searching && shown.Count == 0 ? Visibility.Visible : Visibility.Hidden;
            BuildDots();
        }

        void PlaceAt(int i, int ms)
        {
            Point p = Slot(i);
            shown[i].MoveTo(p.X, p.Y, ms);
        }

        void BuildDots()
        {
            int n = Pages;
            if (dots.Children.Count != n)
            {
                dots.Children.Clear();
                for (int i = 0; i < n; i++)
                {
                    int target = i;
                    var hit = new Border { Width = 24, Height = 24, Background = Brushes.Transparent };
                    hit.Child = new Ellipse { Width = 8, Height = 8, Fill = Brushes.White };
                    hit.MouseLeftButtonDown += (s, e) => { e.Handled = true; Select(-1); GoTo(target, Ms(420)); };
                    dots.Children.Add(hit);
                }
            }
            dots.Visibility = n > 1 ? Visibility.Visible : Visibility.Hidden;
            PaintDots();
        }

        void PaintDots()
        {
            for (int i = 0; i < dots.Children.Count; i++) ((Border)dots.Children[i]).Child.Opacity = i == page ? 0.95 : 0.32;
        }

        void GoTo(int p, int ms)
        {
            page = Math.Max(0, Math.Min(Pages - 1, p));
            Tile.Anim(slide, TranslateTransform.XProperty, -page * W, ms);
            PaintDots();
        }

        void Select(int i)
        {
            selected = i >= 0 && i < shown.Count ? i : -1;
            Tile on = selected >= 0 ? shown[selected] : null;
            foreach (var t in tiles.Values) t.Selected = t == on;
            if (selected >= 0 && selected / PerPage != page) GoTo(selected / PerPage, Ms(320));
        }

        void OnSearch()
        {
            CancelPress();
            Rebuild(0);
            GoTo(0, 0);
            Select(Searching && shown.Count > 0 ? 0 : -1);
        }

        void Hint(string text)
        {
            hint.Text = text;
            Tile.Anim(hint, OpacityProperty, 0.85, Ms(180));
            hintTimer.Stop();
            hintTimer.Start();
        }

        // ---------------------------------------------------------------- keyboard and wheel

        void OnKey(object sender, KeyEventArgs e)
        {
            if (sheet.IsOpen) return; // the settings have the keyboard
            if (state != State.Open) { if (state == State.Closing) e.Handled = true; return; }
            Key key = e.Key == Key.System ? e.SystemKey : e.Key;
            bool shift = (Keyboard.Modifiers & ModifierKeys.Shift) != 0;
            bool ctrl = (Keyboard.Modifiers & ModifierKeys.Control) != 0;
            if (ctrl && (key == Key.Left || key == Key.Right))
            {
                Select(-1);
                GoTo(page + (key == Key.Left ? -1 : 1), Ms(420));
                e.Handled = true;
                return;
            }
            switch (key)
            {
                case Key.Escape:
                    if (press != Press.None) CancelPress();
                    else if (search.Text.Length > 0) search.Text = "";
                    else BeginClose();
                    break;
                case Key.Enter: if (!e.IsRepeat && selected >= 0) Launch(shown[selected], false); break;
                case Key.Left: Step(-1); break;
                case Key.Right: Step(1); break;
                case Key.Up: Step(-cols); break;
                case Key.Down: Step(cols); break;
                case Key.Tab: Step(shift ? -1 : 1); break;
                case Key.PageUp: Select(-1); GoTo(page - 1, Ms(420)); break;
                case Key.PageDown: Select(-1); GoTo(page + 1, Ms(420)); break;
                case Key.Home: if (search.Text.Length > 0) return; Select(-1); GoTo(0, Ms(420)); break;
                case Key.End: if (search.Text.Length > 0) return; Select(-1); GoTo(Pages - 1, Ms(420)); break;
                case Key.Apps: if (selected >= 0) OpenMenu(shown[selected], false); break;
                case Key.OemComma: if (!ctrl) return; OpenSettings(0); break;
                default: return;
            }
            e.Handled = true;
        }

        void Step(int d)
        {
            if (shown.Count == 0 || press != Press.None) return;
            if (selected < 0) { Select(Math.Min(shown.Count - 1, page * PerPage)); return; }
            Select(Nav.Next(selected, d, cols, PerPage, shown.Count));
        }

        void Wheel(double delta)
        {
            if (state != State.Open || sheet.IsOpen || press != Press.None || (menu != null && menu.IsOpen) || (Pad != null && Pad.Settling)) return;
            int dir = pager.Feed(delta, clock.ElapsedMilliseconds);
            if (dir == 0) return;
            Select(-1);
            GoTo(page + dir, Ms(420));
        }

        // ---------------------------------------------------------------- mouse

        Tile TileAt(object source)
        {
            var d = source as DependencyObject;
            while (d != null && d != root)
            {
                var t = d as Tile;
                if (t != null) return t;
                d = d is Visual ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d);
            }
            return null;
        }

        void OnDown(object sender, MouseButtonEventArgs e)
        {
            if (state != State.Open || press != Press.None || clock.ElapsedMilliseconds - openedAt < 600) return;
            // This click only dismissed the menu. Its Closed event may come before or after the click itself.
            if (menu != null || clock.ElapsedMilliseconds - menuClosedAt < 180) { CloseMenu(); e.Handled = true; return; }
            pressAt = e.GetPosition(content);
            pressTime = clock.ElapsedMilliseconds;
            pressTile = TileAt(e.OriginalSource);
            press = pressTile != null ? Press.Tile : Press.Empty;
            slideBase = slide.X;
            if (pressTile != null) pressTile.Pressed = true;
            root.CaptureMouse();
            e.Handled = true;
        }

        void OnMove(object sender, MouseEventArgs e)
        {
            if (press == Press.None) return;
            Point p = e.GetPosition(content);
            Vector d = p - pressAt;
            if (press == Press.Tile && d.Length > 7 && !Searching) StartDrag();
            if (press == Press.Empty && Math.Abs(d.X) > 9) press = Press.DragPage;
            if (press == Press.DragTile) DragTo(p);
            if (press == Press.DragPage)
            {
                double x = slideBase + d.X, min = -(Pages - 1) * W;
                if (x > 0) x = x / 3; else if (x < min) x = min + (x - min) / 3; // rubber band
                Tile.Anim(slide, TranslateTransform.XProperty, x, 0);
            }
        }

        void OnUp(object sender, MouseButtonEventArgs e)
        {
            if (press == Press.None) return;
            Press was = press;
            Tile tile = pressTile;
            Vector d = e.GetPosition(content) - pressAt;
            if (was == Press.DragTile) EndDrag(true);
            Release();
            if (was == Press.Tile) { if (d.Length <= 7) Launch(tile, false); }
            else if (was == Press.Empty) BeginClose();
            else if (was == Press.DragPage)
            {
                double speed = Math.Abs(d.X) / Math.Max(1, clock.ElapsedMilliseconds - pressTime); // units per ms
                bool flip = Math.Abs(d.X) > W * 0.22 || (speed > 0.5 && Math.Abs(d.X) > 40);
                GoTo(page + (flip ? -Math.Sign(d.X) : 0), Ms(380));
            }
        }

        void Release()
        {
            press = Press.None;
            if (pressTile != null) { pressTile.Pressed = false; pressTile.ClearHover(); }
            pressTile = null;
            edgeTimer.Stop();
            edgeDir = 0;
            if (root.IsMouseCaptured) root.ReleaseMouseCapture();
            if (pendingApps != null) { var l = pendingApps; pendingApps = null; Apply(l); }
        }

        void CancelPress()
        {
            if (press == Press.None) return;
            if (press == Press.DragTile) EndDrag(false);
            else if (press == Press.DragPage) GoTo(page, Ms(300));
            Release();
        }

        void StartDrag()
        {
            press = Press.DragTile;
            Select(-1);
            orderBefore = shown.ToList();
            grab = pressAt - new Point(pressTile.Pos.X + slide.X, pressTile.Pos.Y);
            strip.Children.Remove(pressTile);
            dragLayer.Children.Add(pressTile);
            pressTile.Pressed = false;
            pressTile.ZoomTo(1.12, Ms(140));
            pressTile.Opacity = 0.92;
        }

        void DragTo(Point p)
        {
            pressTile.MoveTo(p.X - grab.X, p.Y - grab.Y, 0);
            MoveInOrder(p);
            int dir = p.X < 56 ? -1 : p.X > W - 56 ? 1 : 0;
            if (dir == edgeDir) return;
            edgeDir = dir;
            edgeTimer.Stop();
            if (dir != 0) { edgeTimer.Interval = TimeSpan.FromMilliseconds(450); edgeTimer.Start(); }
        }

        void MoveInOrder(Point p)
        {
            int at = shown.IndexOf(pressTile);
            int to = Nav.SlotAt(p.X, p.Y, left, top, cellW, cellH, cols, rows, page, shown.Count);
            if (to == at) return;
            shown.RemoveAt(at);
            shown.Insert(to, pressTile);
            for (int i = Math.Min(at, to); i <= Math.Max(at, to); i++)
                if (shown[i] != pressTile) PlaceAt(i, Ms(210));
        }

        void FlipWhileDragging()
        {
            if (press != Press.DragTile || edgeDir == 0) { edgeTimer.Stop(); return; }
            int to = page + edgeDir;
            if (to < 0 || to >= Pages) return;
            GoTo(to, Ms(380));
            MoveInOrder(Mouse.GetPosition(content));
        }

        void EndDrag(bool keep)
        {
            Tile t = pressTile;
            if (!keep)
            {
                shown = orderBefore.ToList();
                for (int i = 0; i < shown.Count; i++) if (shown[i] != t) PlaceAt(i, Ms(200));
            }
            bool moved = keep && !shown.SequenceEqual(orderBefore);
            orderBefore = null;
            double x = t.Pos.X, y = t.Pos.Y;
            dragLayer.Children.Remove(t);
            strip.Children.Add(t);
            t.MoveTo(x - slide.X, y, 0); // same place on screen, now inside the pages
            PlaceAt(shown.IndexOf(t), Ms(230));
            t.ZoomTo(1, Ms(230));
            t.Opacity = 1;
            if (moved) store.SetOrder(shown.Select(s => s.App.Id));
        }

        // ---------------------------------------------------------------- actions

        void Launch(Tile tile, bool admin)
        {
            if (state != State.Open) return;
            var app = tile.App;
            store.Opened(app);
            tile.ShowIcon();
            tile.ZoomTo(1.5, Ms(190));
            var th = new Thread(() =>
            {
                string error;
                try { error = Catalog.Launch(app, admin); }
                catch (Exception e) { Log.Write("launch " + app.Id, e); error = e.Message; }
                if (error == null) return;
                Log.Write("launch " + app.Id + ": " + error, null);
                MessageBox.Show(Lang.T("error.launch", app.Name) + "\n" + error, "Pinchdeck", MessageBoxButton.OK, MessageBoxImage.Warning,
                    MessageBoxResult.OK, MessageBoxOptions.DefaultDesktopOnly);
            });
            th.SetApartmentState(ApartmentState.STA);
            th.IsBackground = true;
            th.Start();
            BeginClose();
        }

        void OnRight(object sender, MouseButtonEventArgs e)
        {
            if (state != State.Open || press != Press.None) return;
            var v = e.OriginalSource as Visual;
            if (v != null && (v == pill || pill.IsAncestorOf(v) || gear.IsAncestorOf(v))) return;
            e.Handled = true;
            OpenMenu(TileAt(e.OriginalSource), true);
        }

        void OpenMenu(Tile tile, bool atMouse)
        {
            CloseMenu();
            var m = menu = new ContextMenu { Style = (Style)styles["Menu"], FontFamily = font };
            if (tile != null)
            {
                var a = tile.App;
                Add("open", () => Launch(tile, false));
                if (a.CanElevate) Add("admin", () => Launch(tile, true));
                if (a.HasFile)
                {
                    Add("reveal", () =>
                    {
                        try { Catalog.Reveal(a); } catch (Exception ex) { Log.Write("reveal", ex); }
                        BeginClose();
                    });
                }
                m.Items.Add(new Separator { Style = (Style)styles["Line"] });
                if (a.Custom) Add("hide", () => { store.Remove(a); Hint(Lang.T("hint.removed", a.Name)); Refresh(); });
                else if (store.InGrid(a)) Add("hide", () => { store.Hide(a); AfterChange(); Hint(Lang.T("hint.hidden", a.Name)); });
                else Add("show", () => { store.Unhide(a); AfterChange(); Hint(Lang.T("hint.shown", a.Name)); });
                if (!a.Custom && a.Kind == Kind.Grid) Add("uninstall", () => Uninstall(a));
                m.PlacementTarget = tile;
                if (!atMouse) m.Placement = PlacementMode.Center;
            }
            else
            {
                Add("add", AddFileByHand);
                Add("choose", () => OpenSettings(1));
                Add("sort", () => { store.Order.Clear(); store.Save(); AfterChange(); }, store.Order.Count > 0);
                m.Items.Add(new Separator { Style = (Style)styles["Line"] });
                Add("settings", () => OpenSettings(0));
                m.PlacementTarget = root;
            }
            m.Closed += (s, e) =>
            {
                menuClosedAt = clock.ElapsedMilliseconds;
                if (menu == m) menu = null;
                if (state == State.Open && !sheet.IsOpen) search.Focus();
            };
            m.IsOpen = true;
        }

        void Add(string text, Action act, bool enabled = true)
        {
            var i = new MenuItem { Header = Lang.T(text), IsEnabled = enabled, Style = (Style)styles["Item"] };
            i.Click += (s, e) => act();
            menu.Items.Add(i);
        }

        void CloseMenu()
        {
            var m = menu;
            menu = null;
            if (m != null) m.IsOpen = false;
        }

        void AfterChange()
        {
            Select(-1);
            Rebuild(Searching ? 0 : Ms(240));
            GoTo(page, Ms(300));
            LoadIcons();
        }

        /// <summary>Removing a program is Windows' job: open the page where it does that.</summary>
        void Uninstall(AppItem a)
        {
            string page = a.IsPackaged ? "ms-settings:appsfeatures-app?" + a.Id.Substring(0, a.Id.IndexOf('!')) : "ms-settings:appsfeatures";
            try { Process.Start(new ProcessStartInfo(page) { UseShellExecute = true }); }
            catch (Exception e) { Log.Write("uninstall page", e); }
            BeginClose();
        }

        // ---------------------------------------------------------------- files added by hand

        public void AddFileByHand()
        {
            if (state != State.Open) return;
            modal = true;
            // The dialog appears at the corner of its owner: a tiny helper window puts it in the middle of the screen.
            var corner = new Window
            {
                Owner = this, WindowStyle = WindowStyle.None, ShowInTaskbar = false, AllowsTransparency = true, Opacity = 0, Topmost = true, ShowActivated = false,
                WindowStartupLocation = WindowStartupLocation.Manual, Width = 1, Height = 1, Left = Left + Math.Max(0, (W - 960) / 2), Top = Top + Math.Max(0, (H - 600) / 2)
            };
            try
            {
                corner.Show();
                var d = new Microsoft.Win32.OpenFileDialog
                {
                    Title = Lang.T("add").TrimEnd('…'), Multiselect = true, DereferenceLinks = false, InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                    Filter = "*.exe, *.lnk, *.url|*.exe;*.lnk;*.url;*.appref-ms;*.bat;*.cmd|*.*|*.*"
                };
                if (d.ShowDialog(corner) == true) AddFiles(d.FileNames);
            }
            catch (Exception e) { Log.Write("add", e); }
            finally { corner.Close(); modal = false; }
            if (state == State.Open && !sheet.IsOpen) TakeFocus(openId, 0);
        }

        /// <summary>Programs, shortcuts, documents and folders: from the dialog, by drag and drop, or as arguments of Pinchdeck.exe.</summary>
        public void AddFiles(IEnumerable<string> files)
        {
            foreach (string f in files)
            {
                string path;
                try { path = System.IO.Path.GetFullPath(f); } catch (Exception) { continue; }
                if (!System.IO.File.Exists(path) && !System.IO.Directory.Exists(path)) continue;
                if (path.Equals(Program.ExePath, StringComparison.OrdinalIgnoreCase)) continue;
                var known = apps.FirstOrDefault(a => a.Kind != Kind.Junk && !a.Custom && a.Args.Length == 0 && path.Equals(a.Target, StringComparison.OrdinalIgnoreCase));
                if (known != null) { store.Unhide(known); lookFor = known.Id; }
                else { store.Add(path); lookFor = LayoutStore.FilePrefix + path; }
            }
            if (lookFor != null) Refresh();
        }

        void ShowAdded()
        {
            var app = apps.FirstOrDefault(a => a.Id.Equals(lookFor, StringComparison.OrdinalIgnoreCase));
            if (app == null || state != State.Open) return; // Open looks again
            lookFor = null;
            if (search.Text.Length > 0) search.Text = "";
            AfterChange();
            Select(shown.FindIndex(t => t.App == app));
            Hint(Lang.T("hint.shown", app.Name));
        }

        // ---------------------------------------------------------------- settings

        const int WmHotkey = 0x0312;

        public Settings Settings { get { return settings; } }
        public LayoutStore Store { get { return store; } }
        public IEnumerable<AppItem> Apps { get { return apps; } }
        #if DEMO
        public bool HasTouchpad { get { return true; } }
#else
        public bool HasTouchpad { get { return Pad != null && Pad.Found; } }
#endif
        public bool AutostartOn { get { return Autostart.On; } set { Autostart.Set(value, Program.ExePath); } }
        public void ApplyPinch() { if (Pad != null) Pad.Enable(settings.Pinch); }
        public void AppsChanged() { AfterChange(); if (store.Added.Count != apps.Count(a => a.Custom)) Refresh(); }
        public void Quit() { Program.Quit(); }

        void OpenSettings(int tab)
        {
            if (state != State.Open) return;
            CancelPress();
            Select(-1);
            sheet.Open(tab, W, H);
            sheet.Focus();
        }

        public void CloseSettings()
        {
            sheet.Close(Ms(170));
            if (state == State.Open) search.Focus();
        }

        /// <returns>False if another program has this shortcut already.</returns>
        public bool ApplyHotkey(string text)
        {
            Native.UnregisterHotKey(hwnd, 1);
            ModifierKeys mods; Key key;
            if (string.IsNullOrEmpty(text)) return true;
            if (!HotkeyText.Parse(text, out mods, out key)) return false;
            const uint noRepeat = 0x4000;
            if (Native.RegisterHotKey(hwnd, 1, (uint)mods | noRepeat, (uint)KeyInterop.VirtualKeyFromKey(key))) return true; // the bits are the same as in Windows
            Log.Write("shortcut " + text + " is taken", null);
            return false;
        }

        void SetTexts()
        {
            search.Tag = Lang.T("search");
            nothing.Text = Lang.T("nothing");
            System.Windows.Automation.AutomationProperties.SetName(search, Lang.T("search"));
            System.Windows.Automation.AutomationProperties.SetName(gear, Lang.T("settings"));
        }

        public void ApplyLook()
        {
            SetTexts();
            Measure(CursorMonitor());
            Rebuild(Ms(260));
            GoTo(page, 0);
            LoadIcons();
        }
    }
}
