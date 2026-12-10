using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Pinchdeck
{
    /// <summary>One icon with its label. Its place is driven only by <see cref="MoveTo"/>.</summary>
    sealed class Tile : Canvas
    {
        static readonly Brush HoverBrush = Frozen(0x18), SelectedBrush = Frozen(0x34);
        static readonly Brush NewBrush = FrozenNew();
        static Brush FrozenNew() { var b = new SolidColorBrush(Color.FromRgb(0x5A, 0xB8, 0xFF)); b.Freeze(); return b; }
        static readonly IEasingFunction Ease = FrozenEase();

        public readonly AppItem App;
        public readonly TranslateTransform Pos = new TranslateTransform();
        readonly ScaleTransform zoom = new ScaleTransform(1, 1);
        readonly Border plate = new Border();
        readonly Image image = new Image();
        readonly Border blank = new Border();
        readonly TextBlock label = new TextBlock();
        readonly System.Windows.Shapes.Ellipse news = new System.Windows.Shapes.Ellipse { Width = 9, Height = 9, Fill = NewBrush, IsHitTestVisible = false };
        bool hover, selected;

        static Brush Frozen(byte alpha) { var b = new SolidColorBrush(Color.FromArgb(alpha, 255, 255, 255)); b.Freeze(); return b; }
        static IEasingFunction FrozenEase() { var e = new CubicEase { EasingMode = EasingMode.EaseOut }; e.Freeze(); return e; }

        public Tile(AppItem app, FontFamily font)
        {
            App = app;
            var t = new TransformGroup();
            t.Children.Add(zoom);
            t.Children.Add(Pos);
            RenderTransform = t;
            plate.Background = Brushes.Transparent;
            plate.CornerRadius = new CornerRadius(22);
            blank.Background = Frozen(0x22);
            blank.Child = new TextBlock
            {
                Text = app.Name.Length > 0 ? app.Name.Substring(0, 1).ToUpper() : "?",
                Foreground = Brushes.White, FontFamily = font, FontWeight = FontWeights.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
            };
            blank.IsHitTestVisible = image.IsHitTestVisible = label.IsHitTestVisible = false;
            image.Stretch = Stretch.Fill;
            label.Text = app.Name;
            label.Foreground = Brushes.White;
            label.FontFamily = font;
            label.FontWeight = FontWeights.Medium;
            label.TextAlignment = TextAlignment.Center;
            label.TextWrapping = TextWrapping.Wrap;
            label.TextTrimming = TextTrimming.CharacterEllipsis;
            Children.Add(plate); Children.Add(blank); Children.Add(image); Children.Add(label); Children.Add(news);
            AutomationProperties.SetName(this, app.Name);
            MouseEnter += (s, e) => { hover = true; Paint(); };
            MouseLeave += (s, e) => { hover = false; Paint(); };
            ShowIcon();
        }

        public void ShowIcon()
        {
            image.Source = App.Icon;
            blank.Visibility = App.Icon == null ? Visibility.Visible : Visibility.Hidden;
            news.Visibility = App.IsNew ? Visibility.Visible : Visibility.Hidden;
        }

        public void Resize(double w, double h, double icon, double font)
        {
            Width = w; Height = h;
            zoom.CenterX = w / 2;
            double line = Math.Ceiling(font * 1.3);
            double pw = Math.Min(w - 6, icon + 66), ph = Math.Min(h - 4, icon + 8 + line * 2 + 18);
            double top = Math.Max(0, Math.Round((h - ph) / 2));
            Place(plate, (w - pw) / 2, top, pw, ph);
            Place(image, Math.Round((w - icon) / 2), top + 9, icon, icon);
            Place(blank, (w - icon * 0.88) / 2, top + 9 + icon * 0.06, icon * 0.88, icon * 0.88);
            blank.CornerRadius = new CornerRadius(icon * 0.2);
            ((TextBlock)blank.Child).FontSize = icon * 0.4;
            zoom.CenterY = top + 9 + icon / 2;
            label.FontSize = font;
            label.LineHeight = line;
            label.LineStackingStrategy = LineStackingStrategy.BlockLineHeight;
            label.MaxHeight = line * 2 + 1;
            SetLeft(label, (w - pw) / 2 + 5); SetTop(label, top + 9 + icon + 5); label.Width = pw - 10;
            SetLeft(news, (w + icon) / 2 - 8); SetTop(news, top + 8);
        }

        static void Place(FrameworkElement e, double x, double y, double w, double h)
        {
            SetLeft(e, x); SetTop(e, y); e.Width = w; e.Height = h;
        }

        public bool Selected { set { if (selected != value) { selected = value; Paint(); } } }
        public bool Pressed { set { image.Opacity = value ? 0.62 : 1; } }
        public void ClearHover() { hover = false; Paint(); }

        void Paint() { plate.Background = selected ? SelectedBrush : hover ? HoverBrush : Brushes.Transparent; }

        public void MoveTo(double x, double y, int ms)
        {
            Anim(Pos, TranslateTransform.XProperty, x, ms);
            Anim(Pos, TranslateTransform.YProperty, y, ms);
        }

        public void ZoomTo(double k, int ms)
        {
            Anim(zoom, ScaleTransform.ScaleXProperty, k, ms);
            Anim(zoom, ScaleTransform.ScaleYProperty, k, ms);
        }

        public static void Anim(IAnimatable o, DependencyProperty p, double to, int ms)
        {
            var d = (DependencyObject)o;
#if DEMO
            Demo.Animate(d, p, to, ms);
            return;
#else
            if (ms <= 0)
            {
                o.BeginAnimation(p, null);
                d.SetValue(p, to);
                return;
            }
            // The base value is already the final one, so nothing can get stuck half-way.
            double from = (double)d.GetValue(p);
            d.SetValue(p, to);
            var a = new DoubleAnimation(from, to, TimeSpan.FromMilliseconds(ms)) { EasingFunction = Ease, FillBehavior = FillBehavior.Stop };
            o.BeginAnimation(p, a, HandoffBehavior.SnapshotAndReplace);
#endif
        }
    }
}
