using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Pinchdeck
{
    /// <summary>
    /// Draws the pictures for the README: the real launcher window, off screen, with made-up apps and a painted wallpaper.
    /// usage: Pinchdeck.Demo.exe folder_with_wallpapers output_folder [scene ...]
    /// Animations run on a clock of their own, so every frame is exact no matter how long it takes to draw.
    /// </summary>
    static class Demo
    {
        public const int W = 1920, H = 1080;
        public static BitmapSource Screen;
        static string art, output;
        static LauncherWindow win;

        // ---------------------------------------------------------------- the clock

        sealed class Tween { public DependencyObject O; public DependencyProperty P; public double From, To, Ms, T; }
        static readonly List<Tween> tweens = new List<Tween>();

        public static void Animate(DependencyObject o, DependencyProperty p, double to, int ms)
        {
            tweens.RemoveAll(t => t.O == o && t.P == p);
            if (ms <= 0) { o.SetValue(p, to); return; }
            tweens.Add(new Tween { O = o, P = p, From = (double)o.GetValue(p), To = to, Ms = ms });
        }

        static void Step(double ms)
        {
            foreach (var t in tweens.ToList())
            {
                t.T = Math.Min(1, t.T + ms / t.Ms);
                t.O.SetValue(t.P, t.From + (t.To - t.From) * (1 - Math.Pow(1 - t.T, 3)));
                if (t.T >= 1) tweens.Remove(t);
            }
        }

        // ---------------------------------------------------------------- made-up apps

        sealed class Art { public string Name, A, B, Glyph; public double Size; public Action<DrawingContext> Draw; public string Ink = "FFFFFF"; }

        static readonly List<Art> apps = new List<Art>();

        static Color C(string hex) { return (Color)ColorConverter.ConvertFromString("#" + hex); }
        static Brush B(string hex) { return new SolidColorBrush(C(hex)); }
        static Brush G(string a, string b, double angle = 90) { return new LinearGradientBrush(C(a), C(b), angle); }
        static Pen Line(string hex, double w) { return new Pen(B(hex), w) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round }; }
        static Pen Line(Brush b, double w) { return new Pen(b, w) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round }; }

        static void App(string name, string a, string b, int glyph, double size = 124, string ink = "FFFFFF") { apps.Add(new Art { Name = name, A = a, B = b, Glyph = char.ConvertFromUtf32(glyph), Size = size, Ink = ink }); }
        static void App(string name, string a, string b, Action<DrawingContext> draw) { apps.Add(new Art { Name = name, A = a, B = b, Draw = draw }); }

        static void Words(DrawingContext dc, string s, double size, FontWeight weight, string ink, double cx, double cy, string face = "Segoe UI Variable Display, Segoe UI")
        {
            var t = new FormattedText(s, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(new FontFamily(face), FontStyles.Normal, weight, FontStretches.Normal), size, B(ink), 1.0);
            dc.DrawText(t, new Point(cx - t.Width / 2, cy - t.Height / 2));
        }

        static void MakeApps()
        {
            App("Calendar", "FFFFFF", "ECEEF6", dc =>
            {
                Words(dc, "THU", 38, FontWeights.Bold, "FF4B5C", 128, 66);
                Words(dc, "10", 122, FontWeights.SemiBold, "23263A", 128, 146);
            });
            App("Mail", "4FC3FF", "1773F2", 0xE715, 128);
            App("Photos", "FFFFFF", "F0F1F8", dc =>
            {
                string[] col = { "FF5E5B", "FF9F43", "FFD93B", "5AD17A", "2FB8C6", "3F8CFF", "8A63F6", "F062B0" };
                for (int i = 0; i < 8; i++)
                {
                    dc.PushTransform(new RotateTransform(i * 45, 128, 128));
                    dc.PushOpacity(0.82);
                    dc.DrawEllipse(B(col[i]), null, new Point(128, 82), 21, 33);
                    dc.Pop(); dc.Pop();
                }
            });
            App("Music", "FF6E8D", "F0264F", 0xEC4F, 132);
            App("Maps", "BDEBC2", "7FD69B", dc =>
            {
                dc.DrawGeometry(null, Line("FFFFFF", 26), Geometry.Parse("M 10,190 C 80,170 90,110 150,100 S 220,60 250,30"));
                dc.DrawGeometry(null, Line("FFD15C", 12), Geometry.Parse("M 10,190 C 80,170 90,110 150,100 S 220,60 250,30"));
                dc.DrawGeometry(B("5FB2FF"), null, Geometry.Parse("M 0,256 L 0,232 C 60,220 130,200 180,256 Z"));
                dc.DrawGeometry(G("FF6B6B", "E5304B"), null, Geometry.Parse("M 138,178 C 112,140 100,126 100,104 A 38,38 0 1 1 176,104 C 176,126 164,140 138,178 Z"));
                dc.DrawEllipse(Brushes.White, null, new Point(138, 103), 14, 14);
            });
            App("Notes", "FFFDF4", "F6F0DC", dc =>
            {
                dc.DrawRectangle(G("FFD95A", "FFB52E"), null, new Rect(0, 0, 256, 74));
                for (int i = 0; i < 4; i++) dc.DrawLine(Line("D8CFB4", 7), new Point(56, 112 + i * 30), new Point(i == 3 ? 138 : 200, 112 + i * 30));
            });
            App("Weather", "3C9BFF", "8FD4FF", dc =>
            {
                dc.DrawEllipse(G("FFE47A", "FFB62E"), null, new Point(160, 102), 42, 42);
                var cloud = new CombinedGeometry(new CombinedGeometry(new EllipseGeometry(new Point(98, 152), 38, 38), new EllipseGeometry(new Point(146, 136), 46, 46)), new RectangleGeometry(new Rect(92, 146, 102, 44), 22, 22));
                dc.DrawGeometry(G("FFFFFF", "E4F1FF"), null, cloud);
            });
            App("Files", "62B5FF", "2E7CF6", dc =>
            {
                dc.DrawGeometry(B("BFE0FF"), null, Geometry.Parse("M 52,84 Q 52,68 68,68 L 108,68 L 124,84 L 190,84 Q 204,84 204,98 L 204,120 L 52,120 Z"));
                dc.DrawRoundedRectangle(G("FFFFFF", "DCEBFF"), null, new Rect(46, 98, 164, 98), 16, 16);
            });
            App("Browser", "7B6CFF", "4A2FE0", dc =>
            {
                dc.DrawEllipse(null, Line("FFFFFF", 11), new Point(128, 128), 66, 66);
                dc.DrawGeometry(B("FFFFFF"), null, Geometry.Parse("M 168,88 L 144,144 L 88,168 L 112,112 Z"));
                dc.DrawGeometry(B("FF7A9C"), null, Geometry.Parse("M 168,88 L 144,144 L 112,112 Z"));
            });
            App("Messages", "72E88B", "1FB65A", dc =>
            {
                dc.DrawGeometry(Brushes.White, null, Geometry.Parse("M 128,64 C 174,64 206,90 206,124 C 206,158 174,184 128,184 C 118,184 108,183 99,180 L 64,196 L 73,166 C 58,155 50,140 50,124 C 50,90 82,64 128,64 Z"));
                foreach (int x in new[] { 94, 128, 162 }) dc.DrawEllipse(B("2BC066"), null, new Point(x, 124), 10, 10);
            });
            App("Camera", "5C6378", "2B2F3D", dc =>
            {
                dc.DrawEllipse(G("E9ECF5", "A9B0C4"), null, new Point(128, 130), 66, 66);
                dc.DrawEllipse(B("1A1D28"), null, new Point(128, 130), 54, 54);
                dc.DrawEllipse(new RadialGradientBrush(C("7FC8FF"), C("1B2A66")) { GradientOrigin = new Point(0.35, 0.3) }, null, new Point(128, 130), 36, 36);
                dc.DrawEllipse(B("C8FFFFFF"), null, new Point(114, 115), 10, 10);
                dc.DrawEllipse(B("FFC94D"), null, new Point(206, 56), 10, 10);
            });
            App("Calculator", "3B4056", "20232F", dc =>
            {
                dc.DrawRoundedRectangle(G("C9F2E4", "8FDDC6"), null, new Rect(54, 48, 148, 46), 12, 12);
                for (int r = 0; r < 3; r++) for (int c = 0; c < 3; c++)
                        dc.DrawRoundedRectangle(c == 2 ? G("FFB457", "FF8A2B") : B("59607B"), null, new Rect(54 + c * 52, 108 + r * 36, 44, 28), 9, 9);
            });
            App("Clock", "20222E", "0E0F16", dc =>
            {
                dc.DrawEllipse(G("FFFFFF", "E6E8F2"), null, new Point(128, 128), 82, 82);
                for (int i = 0; i < 12; i++)
                {
                    dc.PushTransform(new RotateTransform(i * 30, 128, 128));
                    dc.DrawLine(Line(i % 3 == 0 ? "2A2D3D" : "A5AABD", i % 3 == 0 ? 7 : 5), new Point(128, 60), new Point(128, i % 3 == 0 ? 70 : 66));
                    dc.Pop();
                }
                dc.DrawLine(Line("2A2D3D", 10), new Point(128, 128), new Point(94, 106)); dc.DrawLine(Line("2A2D3D", 8), new Point(128, 128), new Point(172, 92));
                dc.DrawLine(Line("FF4F5E", 4), new Point(120, 112), new Point(150, 180)); dc.DrawEllipse(B("FF4F5E"), null, new Point(128, 128), 7, 7);
            });
            App("Podcasts", "C07BFF", "7A2BE2", 0xE720, 120);
            App("Books", "FFB25E", "F2661F", 0xE736, 128);
            App("Reminders", "FFFFFF", "EEF0F7", dc =>
            {
                string[] col = { "3F8CFF", "FF5E5B", "FFB23E" };
                for (int i = 0; i < 3; i++)
                {
                    dc.DrawEllipse(null, Line(col[i], 7), new Point(74, 78 + i * 50), 13, 13); dc.DrawEllipse(B(col[i]), null, new Point(74, 78 + i * 50), 6, 6);
                    dc.DrawLine(Line("C9CDDB", 8), new Point(108, 78 + i * 50), new Point(192 - i * 14, 78 + i * 50));
                }
            });
            App("Store", "49D0FF", "1B6BFF", 0xE719, 122);
            App("Video", "FF5B77", "C9184A", dc => dc.DrawGeometry(Brushes.White, Line("FFFFFF", 16), Geometry.Parse("M 104,84 L 172,128 L 104,172 Z")));
            App("Terminal", "2B2F3F", "11131B", dc =>
            {
                dc.DrawGeometry(null, Line("6BF2B0", 15), Geometry.Parse("M 66,92 L 104,126 L 66,160"));
                dc.DrawLine(Line("F2F4FB", 15), new Point(124, 166), new Point(186, 166));
            });
            App("Code", "2BB7F5", "1160C9", dc =>
            {
                dc.DrawGeometry(null, Line("FFFFFF", 16), Geometry.Parse("M 92,88 L 54,128 L 92,168 M 164,88 L 202,128 L 164,168"));
                dc.DrawLine(Line("BDEBFF", 14), new Point(142, 78), new Point(114, 178));
            });
            App("Paint", "FFFFFF", "F1EEF9", dc =>
            {
                dc.DrawGeometry(null, Line(G("FF5E8A", "FF9A44", 0), 26), Geometry.Parse("M 56,178 C 90,120 104,196 140,150"));
                dc.DrawGeometry(null, Line(G("5B8CFF", "B05BFF", 0), 26), Geometry.Parse("M 62,104 C 96,60 118,124 152,86"));
                dc.PushTransform(new RotateTransform(40, 170, 130));
                dc.DrawRoundedRectangle(G("3A3F58", "23263A", 0), null, new Rect(158, 40, 24, 96), 8, 8); dc.DrawRectangle(B("D7DBE8"), null, new Rect(158, 128, 24, 18));
                dc.DrawGeometry(B("FF8A5C"), null, Geometry.Parse("M 158,146 L 182,146 Q 182,176 170,190 Q 158,176 158,146 Z"));
                dc.Pop();
            });
            App("Games", "8E7BFF", "4B2BD8", 0xE7FC, 138);
            App("Fitness", "1B1D27", "0B0C12", dc =>
            {
                string[] col = { "FF3D6E", "A6F23C", "35D6F2" };
                for (int i = 0; i < 3; i++)
                {
                    double r = 74 - i * 22;
                    dc.DrawEllipse(null, new Pen(new SolidColorBrush(C("40" + col[i])), 17), new Point(128, 128), r, r);
                    double a = (0.82 - i * 0.14) * 2 * Math.PI;
                    var g = new PathGeometry(new[] { new PathFigure(new Point(128, 128 - r), new[] { new ArcSegment(new Point(128 + r * Math.Sin(a), 128 - r * Math.Cos(a)), new Size(r, r), 0, a > Math.PI, SweepDirection.Clockwise, true) }, false) });
                    dc.DrawGeometry(null, Line(col[i], 17), g);
                }
            });
            App("Contacts", "D9C4A5", "B4966E", 0xE77B, 124);
            App("Stocks", "191B25", "0B0C11", dc =>
            {
                for (int i = 1; i < 4; i++) dc.DrawLine(Line("2E3242", 3), new Point(40, 50 + i * 40), new Point(216, 50 + i * 40));
                var g = Geometry.Parse("M 34,176 L 74,140 L 104,158 L 140,96 L 172,116 L 222,62");
                dc.DrawGeometry(G("5035E08C", "0035E08C"), null, Geometry.Parse("M 34,176 L 74,140 L 104,158 L 140,96 L 172,116 L 222,62 L 222,214 L 34,214 Z"));
                dc.DrawGeometry(null, Line("3CE58F", 11), g);
            });
            App("Translate", "35D0BA", "0E8F9A", dc =>
            {
                Words(dc, "A", 104, FontWeights.Bold, "FFFFFF", 92, 108);
                dc.DrawRoundedRectangle(Brushes.White, null, new Rect(124, 120, 86, 80), 20, 20);
                Words(dc, "あ", 56, FontWeights.Bold, "12939B", 167, 158, "Yu Gothic UI, Meiryo, Segoe UI");
            });
            App("Recorder", "FFFFFF", "F0F1F7", dc =>
            {
                double[] h = { 20, 46, 84, 118, 66, 132, 92, 54, 28 };
                for (int i = 0; i < h.Length; i++) dc.DrawLine(Line(i == 5 ? "FF3B4E" : "33374A", 10), new Point(48 + i * 20, 128 - h[i] / 2), new Point(48 + i * 20, 128 + h[i] / 2));
            });
            App("Wallet", "2C303F", "151720", dc =>
            {
                string[,] c = { { "58C6FF", "2E86F2" }, { "FFD25E", "FFA62E" }, { "6FE39A", "2DB56A" }, { "FF7E8E", "EB4161" } };
                for (int i = 0; i < 4; i++) dc.DrawRoundedRectangle(G(c[i, 0], c[i, 1]), null, new Rect(48, 58 + i * 24, 160, 90), 16, 16);
                dc.DrawGeometry(G("4A5068", "343949"), null, Geometry.Parse("M 48,150 L 98,150 Q 104,172 128,172 Q 152,172 158,150 L 208,150 L 208,190 Q 208,206 192,206 L 64,206 Q 48,206 48,190 Z"));
            });
            App("Slides", "FFA14F", "F0601C", dc =>
            {
                dc.DrawRoundedRectangle(Brushes.White, null, new Rect(50, 70, 156, 106), 14, 14);
                dc.DrawGeometry(B("FF9B4A"), null, Geometry.Parse("M 100,122 L 100,88 A 34,34 0 1 1 66,122 Z")); dc.DrawLine(Line("F4C9A6", 9), new Point(144, 104), new Point(186, 104)); dc.DrawLine(Line("F4C9A6", 9), new Point(144, 126), new Point(172, 126));
                dc.DrawLine(Line("FFFFFF", 10), new Point(128, 180), new Point(128, 204)); dc.DrawLine(Line("FFFFFF", 10), new Point(98, 206), new Point(158, 206));
            });
            App("Tables", "4FDB8B", "14935A", dc =>
            {
                dc.DrawRoundedRectangle(Brushes.White, null, new Rect(54, 60, 148, 136), 16, 16);
                dc.DrawRectangle(B("BFF0D3"), null, new Rect(54, 60 + 34, 50, 102)); foreach (int y in new[] { 94, 128, 162 }) dc.DrawLine(Line("43BF7C", 5), new Point(56, y), new Point(200, y));
                dc.DrawLine(Line("43BF7C", 5), new Point(104, 62), new Point(104, 194)); dc.DrawLine(Line("43BF7C", 5), new Point(152, 62), new Point(152, 194));
            });
            App("Writer", "5AA2FF", "2551D8", dc =>
            {
                dc.DrawGeometry(Brushes.White, null, Geometry.Parse("M 72,52 L 152,52 L 188,88 L 188,192 Q 188,206 174,206 L 72,206 Q 68,206 68,200 L 68,58 Q 68,52 72,52 Z")); dc.DrawGeometry(B("B9D3FF"), null, Geometry.Parse("M 152,52 L 188,88 L 152,88 Z"));
                for (int i = 0; i < 4; i++) dc.DrawLine(Line("8DB4FF", 8), new Point(90, 112 + i * 22), new Point(i == 3 ? 130 : 166, 112 + i * 22));
            });
            App("Design", "FF8FD0", "8B5CFF", dc =>
            {
                dc.PushOpacity(0.92);
                dc.DrawEllipse(B("FFE27A"), null, new Point(104, 108), 44, 44); dc.DrawRoundedRectangle(B("C0FFFFFF"), null, new Rect(112, 112, 84, 84), 20, 20); dc.Pop();
            });
            App("Home", "FFF3DC", "FFD9A0", 0xE80F, 128, "F08A24");
            App("Remote", "454B62", "242836", 0xE7F4, 124);
            App("Security", "43D7A8", "0F9A78", 0xEA18, 130);
            App("Downloads", "7EC8FF", "3E7DF0", 0xE896, 118);
            App("Music Studio", "2A2440", "120E20", dc =>
            {
                string[] col = { "FF5E8A", "FFB23E", "5AE0A0", "4FB2FF", "B57BFF" };
                double[] k = { 0.35, 0.7, 0.5, 0.82, 0.28 };
                for (int i = 0; i < 5; i++)
                {
                    double x = 58 + i * 35; dc.DrawLine(Line("4A4266", 8), new Point(x, 62), new Point(x, 194)); dc.DrawLine(Line(col[i], 8), new Point(x, 194 - 132 * k[i]), new Point(x, 194));
                    dc.DrawRoundedRectangle(Brushes.White, null, new Rect(x - 13, 194 - 132 * k[i] - 8, 26, 16), 7, 7);
                }
            });
            App("Chess", "F2E3CB", "D8BE95", dc =>
            {
                for (int r = 0; r < 4; r++) for (int c = 0; c < 4; c++) if ((r + c) % 2 == 1) dc.DrawRectangle(B("B98A58"), null, new Rect(c * 64, r * 64, 64, 64));
                Words(dc, "♞", 190, FontWeights.Normal, "2A1E16", 128, 118, "Segoe UI Symbol");
            });
            App("Settings", "AEB5C8", "6C7389", dc =>
            {
                var g = Geometry.Parse(Styles.Gear).Clone(); g.Transform = new MatrixTransform(7.6, 0, 0, 7.6, 128 - 12 * 7.6, 128 - 12 * 7.6);
                dc.DrawGeometry(G("FFFFFF", "E2E6F0"), null, g);
            });
            App("Planner", "FF9FB0", "F0476E", 0xE9D5, 124);
            App("Whiteboard", "FFFFFF", "EFF2F8", dc =>
            {
                dc.DrawRoundedRectangle(G("FFE680", "FFD13E"), null, new Rect(52, 56, 70, 70), 10, 10); dc.DrawRoundedRectangle(G("9BE3FF", "4DB8FF"), null, new Rect(134, 72, 70, 70), 10, 10); dc.DrawRoundedRectangle(G("FFB0C8", "FF7A9F"), null, new Rect(84, 138, 70, 62), 10, 10);
            });
            App("Scanner", "4A90FF", "2340C8", dc =>
            {
                dc.DrawGeometry(null, Line("FFFFFF", 12), Geometry.Parse("M 60,98 L 60,74 Q 60,60 74,60 L 98,60 M 158,60 L 182,60 Q 196,60 196,74 L 196,98 M 196,158 L 196,182 Q 196,196 182,196 L 158,196 M 98,196 L 74,196 Q 60,196 60,182 L 60,158"));
                dc.DrawLine(Line("6BFFE0", 10), new Point(72, 128), new Point(184, 128));
            });
            App("Radio", "FFCB57", "FF8E2B", dc =>
            {
                for (int i = 0; i < 3; i++) { double r = 26 + i * 24; dc.PushOpacity(1 - i * 0.25); dc.DrawEllipse(null, Line("FFFFFF", 11), new Point(128, 128), r, r); dc.Pop(); }
                dc.DrawEllipse(Brushes.White, null, new Point(128, 128), 12, 12);
            });
            App("Travel", "6FE0FF", "2A8BF2", 0xE709, 128);
        }

        static Geometry Squircle(double s)
        {
            var g = new StreamGeometry();
            using (var c = g.Open())
                for (int i = 0; i <= 240; i++)
                {
                    double a = i * Math.PI / 120, x = Math.Cos(a), y = Math.Sin(a);
                    var p = new Point(s / 2 + Math.Sign(x) * Math.Pow(Math.Abs(x), 2 / 5.0) * s / 2, s / 2 + Math.Sign(y) * Math.Pow(Math.Abs(y), 2 / 5.0) * s / 2);
                    if (i == 0) c.BeginFigure(p, true, true); else c.LineTo(p, true, true);
                }
            g.Freeze();
            return g;
        }

        public static BitmapSource Icon(AppItem a, int px)
        {
            var art = apps.First(x => x.Name == a.Name);
            var shape = Squircle(256);
            var v = new DrawingVisual();
            double k = px * 0.88 / 256, o = px * 0.06;
            using (var dc = v.RenderOpen())
            {
                dc.PushTransform(new MatrixTransform(k, 0, 0, k, o, o));
                dc.PushClip(shape);
                dc.DrawGeometry(new LinearGradientBrush(C(art.A), C(art.B), 90), null, shape);
                if (art.Draw != null) art.Draw(dc);
                else Words(dc, art.Glyph, art.Size, FontWeights.Normal, art.Ink, 128, 128, "Segoe Fluent Icons, Segoe MDL2 Assets");
                dc.DrawGeometry(null, new Pen(new LinearGradientBrush(Color.FromArgb(120, 255, 255, 255), Color.FromArgb(10, 255, 255, 255), 90), 5), shape);
                dc.Pop(); dc.Pop();
            }
            var rt = new RenderTargetBitmap(px, px, 96, 96, PixelFormats.Pbgra32);
            rt.Render(v); rt.Freeze();
            return rt;
        }

        static readonly HashSet<string> later = new HashSet<string> { "Travel" }; // "installed" during one of the scenes
        static bool arrived;

        public static List<AppItem> List()
        {
            return apps.Where(a => arrived || !later.Contains(a.Name)).Select(a => new AppItem { Name = a.Name, Id = "demo." + a.Name, Kind = Kind.Grid }).ToList();
        }

        // ---------------------------------------------------------------- the desktop before the launcher opens

        static BitmapSource Desktop(string wallpaper, bool windows)
        {
            var v = new DrawingVisual();
            RenderOptions.SetBitmapScalingMode(v, BitmapScalingMode.HighQuality);
            using (var dc = v.RenderOpen())
            {
                dc.DrawImage(Load(wallpaper), new Rect(0, 0, W, H));
                if (windows) { Picture(dc); Player(dc); }
                // a taskbar that could be anybody's
                dc.DrawRectangle(new SolidColorBrush(Color.FromArgb(0xD2, 0x1B, 0x1A, 0x2B)), null, new Rect(0, H - 56, W, 56));
                dc.DrawRectangle(new SolidColorBrush(Color.FromArgb(0x28, 255, 255, 255)), null, new Rect(0, H - 56, W, 1));
                string[] bar = { null, "Files", "Browser", "Mail", "Messages", "Music", "Code", "Notes" };
                double x = W / 2 - bar.Length * 27;
                foreach (string n in bar)
                {
                    BitmapSource ic = n == null ? Logo() : Icon(new AppItem { Name = n }, 64);
                    double s = n == null ? 42 : 40;
                    dc.DrawImage(ic, new Rect(x + (54 - s) / 2, H - 28 - s / 2, s, s));
                    if (n == "Code" || n == "Music") dc.DrawRoundedRectangle(B("B9A8FF"), null, new Rect(x + 20, H - 6, 14, 3), 1.5, 1.5);
                    x += 54;
                }
                Words(dc, "9:41 AM", 13, FontWeights.Normal, "FFFFFF", W - 52, H - 38); Words(dc, "12/10/2026", 13, FontWeights.Normal, "FFFFFF", W - 52, H - 18);
                Words(dc, "      ", 16, FontWeights.Normal, "FFFFFF", W - 150, H - 28, "Segoe Fluent Icons, Segoe MDL2 Assets");
            }
            return Shot(v);
        }

        static void Frame(DrawingContext dc, Rect r, string fill)
        {
            for (int i = 14; i > 0; i--) dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(7, 0, 0, 0)), null, new Rect(r.X - i * 1.6, r.Y - i * 0.8, r.Width + i * 3.2, r.Height + i * 2.6), 12 + i, 12 + i);
            dc.DrawRoundedRectangle(B(fill), new Pen(B("30FFFFFF"), 1), r, 11, 11);
            var pen = new Pen(B("B0FFFFFF"), 1.2);
            double y = r.Y + 20, x = r.Right - 24;
            dc.DrawLine(pen, new Point(x - 5, y - 5), new Point(x + 5, y + 5)); dc.DrawLine(pen, new Point(x + 5, y - 5), new Point(x - 5, y + 5));
            dc.DrawRectangle(null, pen, new Rect(x - 51, y - 5, 10, 10)); dc.DrawLine(pen, new Point(x - 98, y), new Point(x - 88, y));
        }

        static void Picture(DrawingContext dc)
        {
            var r = new Rect(210, 120, 1010, 640);
            Frame(dc, r, "FF10283F");
            Words(dc, "Morning over the glacier", 13, FontWeights.Normal, "C6DCEA", r.X + 100, r.Y + 20);
            var view = new Rect(r.X + 1, r.Y + 41, r.Width - 2, r.Height - 42);
            dc.PushClip(new RectangleGeometry(new Rect(view.X, view.Y - 20, view.Width, view.Height + 20), 10, 10)); dc.PushClip(new RectangleGeometry(view));
            dc.DrawImage(Load("glacier"), new Rect(view.X - 30, view.Y, view.Width + 60, (view.Width + 60) * 9 / 16));
            dc.Pop(); dc.Pop();
        }

        static void Player(DrawingContext dc)
        {
            var r = new Rect(1130, 360, 520, 560);
            Frame(dc, r, "FF241B33");
            var cover = new Rect(r.X + 120, r.Y + 64, 280, 280);
            dc.PushClip(new RectangleGeometry(cover, 22, 22)); dc.DrawImage(Load("meadow"), new Rect(cover.X - 210, cover.Y - 20, 570, 320)); dc.Pop();
            Words(dc, "Evening Waves", 24, FontWeights.SemiBold, "FFFFFF", r.X + 260, r.Y + 384); Words(dc, "Low Tide", 16, FontWeights.Normal, "B7A8CC", r.X + 260, r.Y + 416);
            dc.DrawRoundedRectangle(B("3D3052"), null, new Rect(r.X + 70, r.Y + 452, 380, 5), 2.5, 2.5); dc.DrawRoundedRectangle(G("8E6BFF", "FF6FA0", 0), null, new Rect(r.X + 70, r.Y + 452, 168, 5), 2.5, 2.5); dc.DrawEllipse(Brushes.White, null, new Point(r.X + 238, r.Y + 454.5), 7, 7);
            Words(dc, "", 24, FontWeights.Normal, "FFFFFF", r.X + 190, r.Y + 504, "Segoe Fluent Icons"); Words(dc, "", 34, FontWeights.Normal, "FFFFFF", r.X + 260, r.Y + 504, "Segoe Fluent Icons"); Words(dc, "", 24, FontWeights.Normal, "FFFFFF", r.X + 330, r.Y + 504, "Segoe Fluent Icons");
        }

        static BitmapSource Load(string name)
        {
            var b = new BitmapImage();
            b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.UriSource = new Uri(Path.Combine(art, name + ".png")); b.EndInit(); b.Freeze();
            return b;
        }

        static BitmapSource Logo()
        {
            var b = new BitmapImage();
            b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.DecodePixelWidth = 42; b.StreamSource = Assembly.GetExecutingAssembly().GetManifestResourceStream("logo.png"); b.EndInit(); b.Freeze();
            return b;
        }

        // ---------------------------------------------------------------- pictures

        static BitmapSource Shot(Visual v, int w = W, int h = H, double scale = 1)
        {
            var rt = new RenderTargetBitmap((int)(w * scale), (int)(h * scale), 96 * scale, 96 * scale, PixelFormats.Pbgra32);
            rt.Render(v); rt.Freeze();
            return rt;
        }

        static void Save(BitmapSource s, string name)
        {
            string f = Path.Combine(output, name + ".png");
            Directory.CreateDirectory(Path.GetDirectoryName(f));
            var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(s));
            using (var fs = File.Create(f)) e.Save(fs);
        }

        static void Window(string name) { var root = (FrameworkElement)win.Content; root.UpdateLayout(); Save(Shot(root), name); }

        static object Get(string f) { return typeof(LauncherWindow).GetField(f, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(win); }
        static void Set(string f, object v) { typeof(LauncherWindow).GetField(f, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(win, v); }
        static object Call(string m, params object[] a) { return typeof(LauncherWindow).GetMethod(m, BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance).Invoke(win, a); }
        static List<Tile> Shown { get { return (List<Tile>)Get("shown"); } }
        static TextBox SearchBox { get { return (TextBox)Get("search"); } }

        static async Task Open()
        {
            Call("Open");
            while (Get("stateNow").ToString() != "Open") await Task.Delay(20);
        }

        static async Task Settle(int ms = 1200) { Step(5000); await Task.Delay(ms); Step(5000); }
        static void Shut() { win.HideNow(); tweens.Clear(); }

        /// <summary>Saves frames 1/30 s apart.</summary>
        sealed class Reel
        {
            readonly string name; int n;
            public Reel(string name) { this.name = name; }
            public int Count { get { return n; } }
            public void Run(int frames) { for (int i = 0; i < frames; i++) { Step(1000 / 30.0); Window(name + "\\" + (n++).ToString("000")); } }
        }

        [STAThread]
        static void Main(string[] args)
        {
            art = Path.GetFullPath(args[0]); output = Path.GetFullPath(args[1]);
            var scenes = args.Skip(2).ToArray();
            Log.Dir = Path.Combine(Path.GetTempPath(), "pinchdeck-demo");
            if (Directory.Exists(Log.Dir)) Directory.Delete(Log.Dir, true);
            Directory.CreateDirectory(Log.Dir); Directory.CreateDirectory(output);
            MakeApps();
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            app.DispatcherUnhandledException += (s, e) => { File.AppendAllText(Path.Combine(output, "error.txt"), e.Exception + "\r\n"); e.Handled = true; app.Shutdown(1); };
            app.Startup += async (s, e) => { await Play(scenes); app.Shutdown(); };
            app.Run();
        }

        static async Task Play(string[] scenes)
        {
            Func<string, bool> wants = n => scenes.Length == 0 || scenes.Contains(n);
            Lang.Use("en");
            var settings = new Settings(Path.Combine(Log.Dir, "settings.txt"));
            var store = new LayoutStore(Path.Combine(Log.Dir, "layout.txt"));
            string[] first = { "Files", "Browser", "Mail", "Calendar", "Photos", "Music", "Messages", "Maps", "Notes", "Weather", "Camera", "Clock", "Reminders", "Books", "Code", "Terminal", "Video", "Games", "Store", "Podcasts", "Calculator", "Stocks", "Fitness", "Paint", "Design", "Wallet", "Translate", "Recorder", "Writer", "Tables", "Slides", "Music Studio", "Chess", "Home", "Settings" };
            store.SetOrder(first.Select(x => "demo." + x));
            Screen = Desktop("dusk", true);
            Save(Screen, "desktop");
            win = new LauncherWindow(new Catalog(), store, settings);
            win.Prepare();
            while (!(bool)Get("loaded")) await Task.Delay(50);
            await Settle(2500);

            if (wants("open"))
            {
                await Open();
                var r = new Reel("open"); r.Run(14);
                Set("stateNow", Enum.Parse(Get("stateNow").GetType(), "Open"));
                await Settle(); Window("grid");
                win.BeginClose(); ((DispatcherTimer)Get("closeTimer")).Stop();
                new Reel("close").Run(8);
                Shut();
            }
            if (wants("pages"))
            {
                await Open(); await Settle();
                Call("GoTo", 1, 420); new Reel("page").Run(14); await Settle(); Window("grid2"); Shut();
            }
            if (wants("search"))
            {
                await Open(); await Settle();
                var r = new Reel("search"); r.Run(10);
                foreach (char c in "music") { SearchBox.Text += c; SearchBox.CaretIndex = 9; await Task.Delay(30); r.Run(5); }
                r.Run(24); Window("search");
                SearchBox.Text = "сщву"; await Task.Delay(30); Window("search-layout");
                Shut();
            }
            if (wants("drag"))
            {
                await Open(); await Settle();
                var r = new Reel("drag"); r.Run(6);
                var tile = Shown[16];
                double w = (double)Get("cellW"), h = (double)Get("cellH"), l = (double)Get("left"), t = (double)Get("top");
                Func<int, Point> at = i => new Point(l + (i % 7 + 0.5) * w, t + (i / 7 + 0.42) * h);
                Point from = at(16), to = at(11);
                Set("press", Enum.Parse(Get("press").GetType(), "Tile")); Set("pressTile", tile); Set("pressAt", from);
                Call("StartDrag"); r.Run(5);
                int n = 24;
                for (int i = 1; i <= n; i++)
                {
                    double k = (1 - Math.Cos(Math.PI * i / n)) / 2, arc = Math.Sin(Math.PI * k) * 26;
                    Call("DragTo", new Point(from.X + (to.X - from.X) * k, from.Y + (to.Y - from.Y) * k - arc));
                    r.Run(1);
                }
                r.Run(8);
                Call("EndDrag", true); Set("press", Enum.Parse(Get("press").GetType(), "None")); Set("pressTile", null);
                r.Run(20);
                Shut();
                store.SetOrder(first.Select(x => "demo." + x));
            }
            if (wants("new"))
            {
                await Open(); await Settle(); Call("GoTo", 1, 0);
                var r = new Reel("new"); r.Run(8);
                arrived = true; Call("Refresh"); await Task.Delay(1500); r.Run(30); Window("new-app"); Shut();
            }
            if (wants("settings"))
            {
                await Open(); await Settle();
                Call("OpenSettings", 0); await Settle(); ((DispatcherTimer)Get("hintTimer")).Stop(); Window("settings");
                win.CloseSettings(); await Settle(600);
                Call("OpenSettings", 1); await Settle(); Window("apps"); win.CloseSettings(); await Settle(600);
                Shut();
            }
            if (wants("walls"))
                foreach (string n in new[] { "glacier", "meadow" })
                {
                    Screen = Desktop(n, false); Save(Screen, "desktop-" + n);
                    await Open(); await Settle(); Window("grid-" + n); Shut();
                }
            if (wants("setup"))
            {
                foreach (string lang in new[] { "en", "ru", "de", "ja" })
                {
                    Lang.Use(lang);
                    foreach (string page in new[] { "install", "done", "remove" })
                    {
                        var w = new SetupWindow(page == "remove") { WindowStartupLocation = WindowStartupLocation.Manual, Left = -4000, Top = 0, ShowActivated = false, ShowInTaskbar = false };
                        w.Show();
                        if (page == "done") typeof(SetupWindow).GetMethod("Done", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(w, null);
                        await Task.Delay(500); Step(5000); await Task.Delay(100);
                        var c = (FrameworkElement)w.Content;
                        Save(Shot(c, 540, 600, 2), "setup-" + page + "-" + lang);
                        w.Close();
                    }
                }
                Lang.Use("en");
            }
            File.WriteAllText(Path.Combine(output, "done.txt"), "ok");
        }
    }
}
