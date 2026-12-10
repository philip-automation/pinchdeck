using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace Pinchdeck
{
    /// <summary>What the settings need from the launcher.</summary>
    interface ISettingsHost
    {
        Settings Settings { get; }
        LayoutStore Store { get; }
        IEnumerable<AppItem> Apps { get; }
        bool HasTouchpad { get; }
        bool AutostartOn { get; set; }
        void ApplyPinch();
        bool ApplyHotkey(string text);
        void ApplyLook();
        void AppsChanged();
        void AddFileByHand();
        void CloseSettings();
        void Quit();
    }

    /// <summary>The settings, drawn inside the launcher as one sheet of dark glass.</summary>
    sealed class SettingsSheet : Grid
    {
        readonly ISettingsHost host;
        readonly ResourceDictionary styles;
        readonly FontFamily font;
        readonly Border card = new Border();
        readonly ScaleTransform zoom = new ScaleTransform(1, 1);
        readonly DockPanel body = new DockPanel();
        Button recorder;
        TextBlock hotkeyNote;
        bool recording;
        int tab;
        readonly Dictionary<AppItem, Image> icons = new Dictionary<AppItem, Image>();

        public bool IsOpen { get; private set; }

        public SettingsSheet(ISettingsHost host, ResourceDictionary styles, FontFamily font)
        {
            this.host = host; this.styles = styles; this.font = font;
            Visibility = Visibility.Collapsed;
            Focusable = true;
            FocusVisualStyle = null;
            KeyboardNavigation.SetTabNavigation(this, KeyboardNavigationMode.Cycle);
            Background = new SolidColorBrush(Color.FromArgb(0x59, 0, 0, 0));
            TextElement.SetFontFamily(this, font);
            TextElement.SetForeground(this, Brushes.White);
            card.CornerRadius = new CornerRadius(26);
            card.Background = new LinearGradientBrush(Color.FromRgb(0x2C, 0x2D, 0x3C), Color.FromRgb(0x1C, 0x1D, 0x28), 90);
            card.BorderBrush = new LinearGradientBrush(Color.FromArgb(0x5C, 255, 255, 255), Color.FromArgb(0x18, 255, 255, 255), 90);
            card.BorderThickness = new Thickness(1);
            card.Padding = new Thickness(26, 22, 26, 20);
            card.HorizontalAlignment = HorizontalAlignment.Center;
            card.VerticalAlignment = VerticalAlignment.Center;
            card.RenderTransform = zoom;
            card.RenderTransformOrigin = new Point(0.5, 0.5);
            card.Effect = new DropShadowEffect { BlurRadius = 60, ShadowDepth = 18, Direction = 270, Opacity = 0.5 };
            card.Child = body;
            Children.Add(card);
            // Nothing that happens here reaches the grid underneath; a click beside the card closes it.
            MouseLeftButtonDown += (s, e) => { e.Handled = true; if (e.OriginalSource == this) host.CloseSettings(); else StopRecording(); };
            MouseLeftButtonUp += (s, e) => e.Handled = true;
            MouseRightButtonDown += (s, e) => e.Handled = true;
            MouseRightButtonUp += (s, e) => e.Handled = true;
            PreviewKeyDown += OnKey;
        }

        public void Open(int which, double roomW, double roomH)
        {
            tab = which;
            card.Width = Math.Min(620, roomW - 48);
            card.MaxHeight = roomH - 64;
            Build();
            IsOpen = true;
            IsHitTestVisible = true;
            Visibility = Visibility.Visible;
            Tile.Anim(this, OpacityProperty, 0, 0); Tile.Anim(this, OpacityProperty, 1, LauncherWindow.Ms(180));
            Zoom(0.94, 0); Zoom(1, LauncherWindow.Ms(260));
        }

        public void Close(int ms)
        {
            if (!IsOpen) return;
            StopRecording();
            IsOpen = false;
            IsHitTestVisible = false;
            Tile.Anim(this, OpacityProperty, 0, ms);
            Zoom(0.96, ms);
            var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms + 10) };
            t.Tick += (s, e) => { t.Stop(); if (!IsOpen) { Visibility = Visibility.Collapsed; body.Children.Clear(); } };
            t.Start();
        }

        void Zoom(double k, int ms) { Tile.Anim(zoom, ScaleTransform.ScaleXProperty, k, ms); Tile.Anim(zoom, ScaleTransform.ScaleYProperty, k, ms); }

        // ---------------------------------------------------------------- building blocks

        TextBlock Text(string s, double size, double opacity = 1, bool bold = false)
        {
            return new TextBlock
            {
                Text = s, FontSize = size, Opacity = opacity, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
                TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center
            };
        }

        Button Push(string text, Action act)
        {
            var b = new Button { Content = text, Style = (Style)styles["Button"] };
            b.Click += (s, e) => act();
            return b;
        }

        CheckBox Switch(string name, bool on, Action<bool> act)
        {
            var c = new CheckBox { Style = (Style)styles["Switch"], IsChecked = on, VerticalAlignment = VerticalAlignment.Center };
            AutomationProperties.SetName(c, name);
            c.Click += (s, e) => act(c.IsChecked == true);
            return c;
        }

        FrameworkElement Segments(string[] texts, int chosen, Action<int> act)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            string group = Guid.NewGuid().ToString();
            for (int i = 0; i < texts.Length; i++)
            {
                int n = i;
                var r = new RadioButton { Content = texts[i], Style = (Style)styles["Segment"], GroupName = group, IsChecked = i == chosen };
                r.Click += (s, e) => act(n);
                row.Children.Add(r);
            }
            return new Border { CornerRadius = new CornerRadius(11), Background = Glass(0x16), Padding = new Thickness(3), Child = row, VerticalAlignment = VerticalAlignment.Center };
        }

        static Brush Glass(byte a) { var b = new SolidColorBrush(Color.FromArgb(a, 255, 255, 255)); b.Freeze(); return b; }

        FrameworkElement Row(string title, TextBlock sub, FrameworkElement control)
        {
            var g = new Grid { MinHeight = 62, Margin = new Thickness(18, 0, 16, 0) };
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var left = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 10, 18, 10) };
            left.Children.Add(Text(title, 14.5, 1, true));
            if (sub != null) { sub.Margin = new Thickness(0, 2, 0, 0); left.Children.Add(sub); }
            g.Children.Add(left);
            SetColumn(control, 1);
            g.Children.Add(control);
            return g;
        }

        Border Group(params FrameworkElement[] rows)
        {
            var p = new StackPanel();
            for (int i = 0; i < rows.Length; i++)
            {
                if (i > 0) p.Children.Add(new Border { Height = 1, Background = Glass(0x14), Margin = new Thickness(18, 0, 0, 0) });
                p.Children.Add(rows[i]);
            }
            return new Border { CornerRadius = new CornerRadius(16), Background = Glass(0x0E), BorderBrush = Glass(0x12), BorderThickness = new Thickness(1), Child = p, Margin = new Thickness(0, 14, 0, 0) };
        }

        // ---------------------------------------------------------------- pages

        void Build()
        {
            body.Children.Clear();
            icons.Clear();
            card.Height = double.NaN;
            var head = new Grid();
            head.Children.Add(Text(Lang.T("settings"), 21, 1, true));
            var tabs = Segments(new[] { Lang.T("tab.general"), Lang.T("tab.apps") }, tab, i => { tab = i; StopRecording(); Build(); });
            tabs.HorizontalAlignment = HorizontalAlignment.Right;
            head.Children.Add(tabs);
            DockPanel.SetDock(head, Dock.Top);
            body.Children.Add(head);
            if (tab == 0) General(); else AppsPage();
        }

        void General()
        {
            var set = host.Settings;
            var foot = new Grid { Margin = new Thickness(4, 18, 0, 0) };
            foot.Children.Add(Text(Lang.T("version", Program.Version), 12.5, 0.55));
            var quit = Push(Lang.T("quit"), host.Quit);
            quit.HorizontalAlignment = HorizontalAlignment.Right;
            foot.Children.Add(quit);
            DockPanel.SetDock(foot, Dock.Bottom);
            body.Children.Add(foot);

            bool pad = host.HasTouchpad;
            var pinch = Switch(Lang.T("pinch"), set.Pinch && pad, on => { set.Pinch = on; set.Save(); host.ApplyPinch(); });
            pinch.IsEnabled = pad;

            hotkeyNote = Text(Lang.T("hotkey.sub"), 12.5, 0.6);
            recorder = Push("", ToggleRecording);
            recorder.MinWidth = 120;
            AutomationProperties.SetName(recorder, Lang.T("hotkey"));
            ShowHotkey();

            int size = set.Size == "s" ? 0 : set.Size == "l" ? 2 : 1;
            var all = new StackPanel();
            all.Children.Add(Group(
                Row(Lang.T("pinch"), Text(Lang.T(pad ? "pinch.sub" : "pinch.none"), 12.5, 0.6), pinch),
                Row(Lang.T("hotkey"), hotkeyNote, recorder),
                Row(Lang.T("start"), Text(Lang.T("start.sub"), 12.5, 0.6), Switch(Lang.T("start"), host.AutostartOn, on => host.AutostartOn = on))));
            all.Children.Add(Group(
                Row(Lang.T("size"), null, Segments(new[] { Lang.T("size.s"), Lang.T("size.m"), Lang.T("size.l") }, size, i =>
                {
                    set.Size = i == 0 ? "s" : i == 2 ? "l" : "m"; set.Save(); host.ApplyLook();
                })),
                Row(Lang.T("language"), null, LanguageButton())));
            body.Children.Add(new ScrollViewer { Style = (Style)styles["Scroll"], Content = all });
        }

        FrameworkElement LanguageButton()
        {
            var set = host.Settings;
            int at = Array.IndexOf(Lang.Codes, set.Language);
            Button b = null;
            b = Push((at < 0 ? Lang.T("language.auto") : Lang.Names[at]) + "   ▾", () =>
            {
                var m = new ContextMenu { Style = (Style)styles["Menu"], FontFamily = font, PlacementTarget = b, Placement = PlacementMode.Bottom };
                for (int i = -1; i < Lang.Codes.Length; i++)
                {
                    string code = i < 0 ? "auto" : Lang.Codes[i];
                    var item = new MenuItem { Header = i < 0 ? Lang.T("language.auto") : Lang.Names[i], Style = (Style)styles["Item"] };
                    item.Click += (s, e) => { set.Language = code; set.Save(); Lang.Use(code); host.ApplyLook(); Build(); };
                    m.Items.Add(item);
                }
                m.IsOpen = true;
            });
            return b;
        }

        void AppsPage()
        {
            card.Height = Math.Min(720, card.MaxHeight);
            var sub = Text(Lang.T("apps.sub"), 12.5, 0.6);
            sub.Margin = new Thickness(0, 12, 0, 0);
            DockPanel.SetDock(sub, Dock.Top);
            body.Children.Add(sub);

            var bar = new DockPanel { Margin = new Thickness(0, 14, 0, 0) };
            var add = Push(Lang.T("apps.add"), host.AddFileByHand);
            add.Margin = new Thickness(10, 0, 0, 0);
            DockPanel.SetDock(add, Dock.Right);
            bar.Children.Add(add);
            var filter = new TextBox { Style = (Style)styles["Search"], Tag = Lang.T("apps.filter") };
            bar.Children.Add(new Border { CornerRadius = new CornerRadius(11), Background = Glass(0x16), Height = 36, Child = filter });
            DockPanel.SetDock(bar, Dock.Top);
            body.Children.Add(bar);

            var list = new StackPanel();
            var rows = new List<KeyValuePair<AppItem, FrameworkElement>>();
            foreach (var a in host.Apps.Where(x => x.Kind != Kind.Junk).OrderBy(x => x.Custom ? 0 : x.Kind == Kind.Grid ? 1 : 2).ThenBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase))
            {
                var r = AppRow(a);
                rows.Add(new KeyValuePair<AppItem, FrameworkElement>(a, r));
                list.Children.Add(r);
            }
            filter.TextChanged += (s, e) =>
            {
                string q = filter.Text.Trim();
                foreach (var r in rows) r.Value.Visibility = q.Length == 0 || Search.Score(r.Key, q) >= 0 ? Visibility.Visible : Visibility.Collapsed;
            };
            var box = new Border { CornerRadius = new CornerRadius(16), Background = Glass(0x0E), BorderBrush = Glass(0x12), BorderThickness = new Thickness(1), Margin = new Thickness(0, 12, 0, 4), Padding = new Thickness(0, 5, 0, 5) };
            box.Child = new ScrollViewer { Style = (Style)styles["Scroll"], Content = list };
            body.Children.Add(box);
            filter.Loaded += (s, e) => filter.Focus();
        }

        FrameworkElement AppRow(AppItem a)
        {
            var g = new Grid { Height = 50, Margin = new Thickness(14, 0, 16, 0) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(46) });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var icon = new Image { Source = a.Icon, Width = 34, Height = 34, HorizontalAlignment = HorizontalAlignment.Left };
            RenderOptions.SetBitmapScalingMode(icon, BitmapScalingMode.HighQuality);
            g.Children.Add(icon);
            icons[a] = icon;
            var t = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
            var name = Text(a.Name, 13.5);
            name.TextWrapping = TextWrapping.NoWrap; name.TextTrimming = TextTrimming.CharacterEllipsis;
            t.Children.Add(name);
            string note = a.Custom ? Lang.T("apps.own") : a.Kind == Kind.Tool ? Lang.T("apps.tool") : null;
            if (note != null) t.Children.Add(Text(note, 11.5, 0.5));
            SetColumn(t, 1);
            g.Children.Add(t);
            var sw = Switch(a.Name, host.Store.InGrid(a), on =>
            {
                if (a.Custom) { host.Store.Remove(a); host.AppsChanged(); Build(); return; }
                if (on) host.Store.Unhide(a); else host.Store.Hide(a);
                host.AppsChanged();
            });
            SetColumn(sw, 2);
            g.Children.Add(sw);
            return g;
        }

        /// <summary>The list of programs has changed while the page was on screen.</summary>
        public void IconArrived(AppItem a) { Image i; if (icons.TryGetValue(a, out i)) i.Source = a.Icon; }
        public void AppsArrived() { if (IsOpen && tab == 1) Build(); }

        // ---------------------------------------------------------------- the keyboard shortcut

        void ShowHotkey()
        {
            recorder.Content = recording ? Lang.T("hotkey.press") : host.Settings.Hotkey.Length == 0 ? Lang.T("hotkey.off") : host.Settings.Hotkey.Replace("+", " + ");
        }

        void ToggleRecording()
        {
            if (recording) { StopRecording(); return; }
            recording = true;
            host.ApplyHotkey(""); // or the old shortcut would answer instead of being typed
            ShowHotkey();
            recorder.Focus();
        }

        void StopRecording()
        {
            if (!recording) return;
            recording = false;
            host.ApplyHotkey(host.Settings.Hotkey);
            ShowHotkey();
        }

        void OnKey(object sender, KeyEventArgs e)
        {
            Key key = e.Key == Key.System ? e.SystemKey : e.Key;
            if (!recording)
            {
                if (key == Key.Escape) { e.Handled = true; host.CloseSettings(); }
                return;
            }
            e.Handled = true;
            if (key == Key.Escape) { StopRecording(); return; }
            if (key == Key.Back || key == Key.Delete) { Keep(""); return; }
            if (!HotkeyText.Allowed(Keyboard.Modifiers, key)) return;
            string text = HotkeyText.Make(Keyboard.Modifiers, key);
            if (host.ApplyHotkey(text)) { Keep(text); return; }
            hotkeyNote.Text = Lang.T("hotkey.taken", text);
            hotkeyNote.Opacity = 0.95;
        }

        void Keep(string text)
        {
            host.Settings.Hotkey = text;
            host.Settings.Save();
            hotkeyNote.Text = Lang.T("hotkey.sub"); hotkeyNote.Opacity = 0.6;
            StopRecording();
        }
    }
}
