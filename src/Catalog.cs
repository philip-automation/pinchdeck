using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Pinchdeck
{
    /// <summary>Reads the same list the Start menu uses. All shell work happens on one background STA thread.</summary>
    sealed class Catalog
    {
        static PROPERTYKEY KeyAppId = new PROPERTYKEY("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3", 5);
        static PROPERTYKEY KeyTarget = new PROPERTYKEY("B9B4B3FC-2B51-4A42-B5D8-324146AFCF25", 2);
        static PROPERTYKEY KeyArgs = new PROPERTYKEY("436F2667-14E2-4FEB-B30A-146C53B5B674", 100);

        readonly BlockingCollection<Action> work = new BlockingCollection<Action>();

        public Catalog()
        {
            var t = new Thread(Run);
            t.SetApartmentState(ApartmentState.STA);
            t.IsBackground = true;
            t.Name = "shell";
            t.Start();
        }

        void Run()
        {
            foreach (var a in work.GetConsumingEnumerable())
            {
                try { a(); }
                catch (Exception e) { Log.Write("shell thread", e); }
            }
        }

        public void Post(Action a) { work.Add(a); }

        /// <summary>A file the user added by hand.</summary>
        public static AppItem FromFile(string path)
        {
            var a = new AppItem { Id = LayoutStore.FilePrefix + path, Target = path, Custom = true, Kind = Kind.Grid };
            string ext = Path.GetExtension(path).ToLowerInvariant();
            if (ext == ".exe")
                try { a.Name = (FileVersionInfo.GetVersionInfo(path).FileDescription ?? "").Trim(); } catch (Exception) { }
            if (a.Name.Length == 0) a.Name = ext == ".lnk" || ext == ".url" || ext == ".exe" || ext == ".appref-ms" ? Path.GetFileNameWithoutExtension(path) : Path.GetFileName(path.TrimEnd('\\'));
            return a;
        }

        static long StampOf(AppItem a)
        {
            try { return a.HasFile ? File.GetLastWriteTimeUtc(a.Target).Ticks : 0; } catch (Exception) { return 0; }
        }

        static bool Alive(AppItem a)
        {
            return a.Custom ? File.Exists(a.Target) || Directory.Exists(a.Target) : RealExe(a) != null;
        }

        public static List<AppItem> Enumerate(IEnumerable<string> added)
        {
#if DEMO
            if (added != null) return Demo.List();
#endif
            var list = new List<AppItem>();
            Guid folder = new Guid("1e87508d-89c2-42f0-8a7e-645a0f50ca58"); // FOLDERID_AppsFolder
            Guid iidItem = typeof(IShellItem2).GUID, iidEnum = typeof(IEnumShellItems).GUID;
            Guid bhid = new Guid("94f60519-2850-4924-aa5a-d15e84868039"); // BHID_EnumItems
            object o;
            int hr = Native.SHGetKnownFolderItem(ref folder, 0, IntPtr.Zero, ref iidItem, out o);
            if (hr < 0 || o == null) throw new COMException("AppsFolder", hr);
            object e;
            hr = ((IShellItem2)o).BindToHandler(IntPtr.Zero, ref bhid, ref iidEnum, out e);
            if (hr < 0 || e == null) throw new COMException("AppsFolder enum", hr);
            var en = (IEnumShellItems)e;
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            while (true)
            {
                object io; uint got;
                if (en.Next(1, out io, out got) != 0 || got == 0 || io == null) break;
                try
                {
                    var it = (IShellItem2)io;
                    IntPtr p;
                    var a = new AppItem();
                    if (it.GetDisplayName(0, out p) >= 0) a.Name = Native.TakeString(p).Trim();
                    if (it.GetString(ref KeyAppId, out p) >= 0) a.Id = Native.TakeString(p);
                    if (a.Id.Length == 0 && it.GetDisplayName(0x80018001, out p) >= 0) a.Id = Native.TakeString(p);
                    if (it.GetString(ref KeyTarget, out p) >= 0) a.Target = Native.TakeString(p);
                    if (it.GetString(ref KeyArgs, out p) >= 0) a.Args = Native.TakeString(p).Trim();
                    if (a.Id.Length > 0 && seen.Add(a.Id)) list.Add(a);
                }
                finally { Marshal.ReleaseComObject(io); }
            }
            Marshal.ReleaseComObject(e);
            Marshal.ReleaseComObject(o);
            foreach (string f in added) list.Add(FromFile(f));
            foreach (var a in list) a.Stamp = StampOf(a);
            Classifier.Classify(list, Alive, Environment.GetFolderPath(Environment.SpecialFolder.Windows));
            return list;
        }

        public static BitmapSource LoadIcon(AppItem a, int px)
        {
#if DEMO
            if (a.Id.StartsWith("demo.")) return Demo.Icon(a, px);
#endif
            if (a.IsWebApp)
            {
                BitmapSource web = WebAppIcon(a, px);
                if (web != null) return web;
            }
            bool blank;
            if (a.Custom) return ShellIcon(a.Target, px, out blank);
            BitmapSource icon = ShellIcon("shell:AppsFolder\\" + a.Id, px, out blank);
            if (icon != null && !blank) return icon;
            // The shortcut points to an icon file that no longer exists: ask the program itself.
            string exe = RealExe(a);
            if (exe != null)
            {
                BitmapSource own = ShellIcon(exe, px, out blank);
                if (own != null && !blank) return own;
            }
            return icon;
        }

        static BitmapSource ShellIcon(string name, int px, out bool blank)
        {
            object o = null;
            IntPtr hbm = IntPtr.Zero;
            blank = false;
            try
            {
                Guid iid = typeof(IShellItemImageFactory).GUID;
                if (Native.SHCreateItemFromParsingName(name, IntPtr.Zero, ref iid, out o) < 0 || o == null) return null;
                var size = new SIZE(); size.W = size.H = 256;
                if (((IShellItemImageFactory)o).GetImage(size, 0x4 /* icon only */, out hbm) < 0 || hbm == IntPtr.Zero) return null;
                BITMAP bm;
                if (Native.GetObjectW(hbm, Marshal.SizeOf(typeof(BITMAP)), out bm) == 0) return null;
                int w = bm.bmWidth, h = Math.Abs(bm.bmHeight);
                byte[] bits = Native.ReadBitmap(hbm, w, h);
                if (bits == null) return null;
                blank = IconArt.LooksBlank(bits, w, h);
                return IconArt.Render(bits, w, h, px);
            }
            finally
            {
                if (hbm != IntPtr.Zero) Native.DeleteObject(hbm);
                if (o != null) Marshal.ReleaseComObject(o);
            }
        }

        /// <summary>Discord and its kind are started through Update.exe; the program is in the newest app-* folder.</summary>
        static string RealExe(AppItem a)
        {
            if (!a.HasFile || !File.Exists(a.Target)) return null;
            string dir = Path.GetDirectoryName(a.Target);
            var m = System.Text.RegularExpressions.Regex.Match(a.Args, "--processStart[= ]+\"?([^\" ]+\\.exe)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            if (m.Success)
            {
                string best = null; DateTime when = DateTime.MinValue;
                foreach (string sub in Directory.GetDirectories(dir, "app-*"))
                {
                    string f = Path.Combine(sub, m.Groups[1].Value);
                    if (File.Exists(f) && File.GetLastWriteTimeUtc(f) > when) { best = f; when = File.GetLastWriteTimeUtc(f); }
                }
                return best; // null: only the updater is left, the program itself was removed
            }
            return a.Target;
        }

        /// <summary>Chrome and Edge keep the original pictures of installed web apps in the profile.</summary>
        static BitmapSource WebAppIcon(AppItem a, int px)
        {
            string id = a.Id.Substring(a.Id.IndexOf("._crx_", StringComparison.OrdinalIgnoreCase) + 6);
            int dot = id.IndexOf('.');
            if (dot >= 0) id = id.Substring(0, dot);
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string data = Path.Combine(local, a.Id.StartsWith("MSEdge", StringComparison.OrdinalIgnoreCase) ? @"Microsoft\Edge\User Data" : @"Google\Chrome\User Data");
            if (id.Length < 8 || !Directory.Exists(data)) return null;
            foreach (string profile in Directory.GetDirectories(data))
            {
                string res = Path.Combine(profile, @"Web Applications\Manifest Resources");
                if (!Directory.Exists(res)) continue;
                foreach (string app in Directory.GetDirectories(res))
                {
                    if (!SameWebApp(Path.GetFileName(app), id)) continue;
                    foreach (string size in new[] { "256", "512", "192", "128" })
                    {
                        string f = Path.Combine(app, "Icons\\" + size + ".png");
                        if (!File.Exists(f)) continue;
                        try
                        {
                            BitmapSource s;
                            using (var fs = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                                s = BitmapFrame.Create(fs, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
                            s = new FormatConvertedBitmap(s, PixelFormats.Pbgra32, null, 0);
                            var bits = new byte[s.PixelWidth * s.PixelHeight * 4];
                            s.CopyPixels(bits, s.PixelWidth * 4, 0);
                            return IconArt.Render(bits, s.PixelWidth, s.PixelHeight, px);
                        }
                        catch (Exception e) { Log.Write("web icon " + f, e); }
                    }
                }
            }
            return null;
        }

        /// <summary>The browser cuts the middle out of a long id: "gehjbl...pffjlahaf" for "gehjblblnk...lpffjlahaf".</summary>
        public static bool SameWebApp(string full, string cut)
        {
            if (cut.Length > full.Length) return false;
            int k = 0;
            while (k < cut.Length && full[k] == cut[k]) k++;
            int tail = 0;
            while (tail < cut.Length && full[full.Length - 1 - tail] == cut[cut.Length - 1 - tail]) tail++;
            return k + tail >= cut.Length;
        }
        /// <summary>Starts an app the way the Start menu does. Returns an error text or null.</summary>
        public static string Launch(AppItem a, bool admin)
        {
            IntPtr pidl = IntPtr.Zero;
            try
            {
                uint attr;
                int hr = Native.SHParseDisplayName(a.Custom ? a.Target : "shell:AppsFolder\\" + a.Id, IntPtr.Zero, out pidl, 0, out attr);
                if (hr < 0) return Lang.T("error.missing");
                var info = new SHELLEXECUTEINFO();
                info.cbSize = Marshal.SizeOf(typeof(SHELLEXECUTEINFO));
                info.fMask = Native.SEE_MASK_INVOKEIDLIST | Native.SEE_MASK_FLAG_NO_UI | Native.SEE_MASK_NOASYNC;
                info.lpVerb = admin ? "runas" : null;
                info.lpIDList = pidl;
                info.nShow = 1;
                if (Native.ShellExecuteExW(ref info)) return null;
                int err = Marshal.GetLastWin32Error();
                if (err == 1223) return null; // the user said no in the UAC prompt
                return new System.ComponentModel.Win32Exception(err).Message;
            }
            finally { if (pidl != IntPtr.Zero) Marshal.FreeCoTaskMem(pidl); }
        }

        public static void Reveal(AppItem a)
        {
            Process.Start(new ProcessStartInfo("explorer.exe", "/select,\"" + a.Target + "\"") { UseShellExecute = false });
        }
    }

    /// <summary>Tells when programs come and go: the shell announces changes of its list, the Start menu folders confirm them.</summary>
    sealed class AppWatcher
    {
        public const int Message = Native.WM_APP + 30;
        readonly List<FileSystemWatcher> folders = new List<FileSystemWatcher>();

        /// <summary><paramref name="window"/> gets <see cref="Message"/>; <paramref name="changed"/> is called from any thread.</summary>
        public AppWatcher(IntPtr window, Action changed)
        {
            try
            {
                IntPtr pidl; uint attr;
                if (Native.SHParseDisplayName("shell:AppsFolder", IntPtr.Zero, out pidl, 0, out attr) >= 0)
                {
                    var e = new SHChangeNotifyEntry { Pidl = pidl, Recursive = true };
                    // shell and file events, also from other processes; items and folders coming, going or renamed
                    if (Native.SHChangeNotifyRegister(window, 0x0001 | 0x0002 | 0x1000, 0x2101F, Message, 1, ref e) == 0) Log.Write("watch: no shell notifications", null);
                    Marshal.FreeCoTaskMem(pidl);
                }
            }
            catch (Exception e) { Log.Write("watch", e); }
            foreach (var f in new[] { Environment.SpecialFolder.Programs, Environment.SpecialFolder.CommonPrograms })
            {
                try
                {
                    string dir = Environment.GetFolderPath(f);
                    if (dir.Length == 0 || !Directory.Exists(dir)) continue;
                    var w = new FileSystemWatcher(dir) { IncludeSubdirectories = true, NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite };
                    w.Created += (s, e) => changed(); w.Deleted += (s, e) => changed(); w.Renamed += (s, e) => changed(); w.Changed += (s, e) => changed();
                    w.Error += (s, e) => changed();
                    w.EnableRaisingEvents = true;
                    folders.Add(w);
                }
                catch (Exception e) { Log.Write("watch", e); }
            }
        }
    }

    /// <summary>Brings icons of very different shapes to one visual size.</summary>
    static class IconArt
    {
        /// <summary>Bounds, coverage (0..1) and average brightness of everything that is not transparent.</summary>
        static bool Content(byte[] px, int w, int h, int inset, out Int32Rect box, out double fill, out double light)
        {
            int x0 = w, y0 = h, x1 = -1, y1 = -1; long solid = 0; double sum = 0, weight = 0;
            for (int y = inset; y < h - inset; y++)
                for (int x = inset; x < w - inset; x++)
                {
                    int i = (y * w + x) * 4; byte al = px[i + 3];
                    if (al <= 24) continue;
                    if (x < x0) x0 = x; if (x > x1) x1 = x;
                    if (y < y0) y0 = y; if (y > y1) y1 = y;
                    if (al > 128) solid++;
                    sum += 0.114 * px[i] + 0.587 * px[i + 1] + 0.299 * px[i + 2]; // premultiplied
                    weight += al / 255.0;
                }
            box = new Int32Rect(); fill = 0; light = 255;
            if (x1 < 0) return false;
            box = new Int32Rect(x0, y0, x1 - x0 + 1, y1 - y0 + 1);
            fill = (double)solid / ((double)box.Width * box.Height);
            light = sum / weight;
            return true;
        }

        /// <summary>The white sheet Windows shows when it has no icon.</summary>
        public static bool LooksBlank(byte[] px, int w, int h)
        {
            Int32Rect b; double fill, light;
            if (!Content(px, w, h, 0, out b, out fill, out light)) return true;
            double aspect = (double)b.Width / b.Height, chroma = 0; int n = 0;
            if (light < 205 || fill < 0.8 || aspect < 0.6 || aspect > 0.92) return false;
            for (int i = 0; i < px.Length; i += 4)
                if (px[i + 3] > 200)
                {
                    chroma += Math.Max(px[i], Math.Max(px[i + 1], px[i + 2])) - Math.Min(px[i], Math.Min(px[i + 1], px[i + 2]));
                    n++;
                }
            return n == 0 || chroma / n < 5;
        }

        static bool RingIsEmpty(byte[] px, int w, Int32Rect b, int inset)
        {
            int x0 = b.X + inset, y0 = b.Y + inset, x1 = b.X + b.Width - 1 - inset, y1 = b.Y + b.Height - 1 - inset;
            for (int x = x0; x <= x1; x++) if (px[(y0 * w + x) * 4 + 3] > 24 || px[(y1 * w + x) * 4 + 3] > 24) return false;
            for (int y = y0; y <= y1; y++) if (px[(y * w + x0) * 4 + 3] > 24 || px[(y * w + x1) * 4 + 3] > 24) return false;
            return true;
        }
        public static BitmapSource Render(byte[] px, int w, int h, int target)
        {
            bool anyAlpha = false, straight = false;
            for (int i = 0; i < px.Length; i += 4)
            {
                byte al = px[i + 3];
                if (al != 0) anyAlpha = true;
                if (px[i] > al || px[i + 1] > al || px[i + 2] > al) straight = true;
            }
            if (!anyAlpha) for (int i = 3; i < px.Length; i += 4) px[i] = 255;
            else if (straight)
                for (int i = 0; i < px.Length; i += 4)
                {
                    int al = px[i + 3];
                    px[i] = (byte)(px[i] * al / 255); px[i + 1] = (byte)(px[i + 1] * al / 255); px[i + 2] = (byte)(px[i + 2] * al / 255);
                }

            // The visible part of the picture.
            Int32Rect box; double fill, light;
            if (!Content(px, w, h, 0, out box, out fill, out light)) return null;
            // The shell draws icons that exist only in small sizes inside a thin frame: take what is inside it.
            if (fill < 0.2 && box.Width > w * 0.8 && RingIsEmpty(px, w, box, 5))
            {
                Int32Rect inner; double f, l;
                if (Content(px, w, h, box.X + 5, out inner, out f, out l)) { box = inner; fill = f; light = l; }
            }
            int bw = box.Width, bh = box.Height, big = Math.Max(bw, bh);
            double aspect = (double)Math.Min(bw, bh) / big;
            bool sharpSquare = fill > 0.985 && aspect > 0.94; // a plain square: round it off
            // A full square looks larger than a disc of the same width, so it gets a little less room.
            double room = aspect > 0.94 && fill > 0.88 ? 0.88 : aspect > 0.94 && fill > 0.74 ? 0.94 : 0.97;
            bool plate = light < 48 && fill < 0.72;            // a black drawing would be lost on the dark background
            if (plate) room = 0.60;
            else if (big <= 64) room = Math.Min(room, 0.72);   // do not blow a tiny icon up into a blur

            var src = BitmapSource.Create(w, h, 96, 96, PixelFormats.Pbgra32, null, px, w * 4);
            var crop = new CroppedBitmap(src, box);
            double k = target * room / big;
            double dw = bw * k, dh = bh * k;
            var rect = new Rect((target - dw) / 2, (target - dh) / 2, dw, dh);

            var group = new DrawingGroup();
            RenderOptions.SetBitmapScalingMode(group, BitmapScalingMode.HighQuality);
            using (var dc = group.Open())
            {
                if (plate)
                {
                    double s = target * 0.88, o = (target - s) / 2;
                    dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromRgb(244, 245, 247)), null, new Rect(o, o, s, s), s * 0.225, s * 0.225);
                }
                if (sharpSquare) dc.PushClip(new RectangleGeometry(rect, rect.Width * 0.225, rect.Height * 0.225));
                dc.DrawImage(crop, rect);
                if (sharpSquare) dc.Pop();
            }
            var v = new DrawingVisual();
            RenderOptions.SetBitmapScalingMode(v, BitmapScalingMode.HighQuality);
            using (var dc = v.RenderOpen()) dc.DrawDrawing(group);
            var rt = new RenderTargetBitmap(target, target, 96, 96, PixelFormats.Pbgra32);
            rt.Render(v);
            // A plain in-memory copy: cheaper to keep and safe to hand to the UI thread.
            var outBits = new byte[target * target * 4];
            rt.CopyPixels(outBits, target * 4, 0);
            var res = BitmapSource.Create(target, target, 96, 96, PixelFormats.Pbgra32, null, outBits, target * 4);
            res.Freeze();
            return res;
        }
    }

    /// <summary>The frosted picture of whatever was on screen when the launcher was opened.</summary>
    sealed class Backdrop
    {
        public BitmapSource Sharp, Blurred;
        const int F = 4;

        public static Backdrop Capture(RECT r)
        {
            int w = r.Right - r.Left, h = r.Bottom - r.Top;
            IntPtr screen = Native.GetDC(IntPtr.Zero), mem = IntPtr.Zero, bmp = IntPtr.Zero;
            byte[] bits = null;
            try
            {
                mem = Native.CreateCompatibleDC(screen);
                bmp = Native.CreateCompatibleBitmap(screen, w, h);
                IntPtr old = Native.SelectObject(mem, bmp);
                bool ok = Native.BitBlt(mem, 0, 0, w, h, screen, r.Left, r.Top, 0x00CC0020);
                Native.SelectObject(mem, old);
                if (ok) bits = Native.ReadBitmap(bmp, w, h);
            }
            finally
            {
                if (bmp != IntPtr.Zero) Native.DeleteObject(bmp);
                if (mem != IntPtr.Zero) Native.DeleteDC(mem);
                Native.ReleaseDC(IntPtr.Zero, screen);
            }
#if DEMO
            Demo.Screen.CopyPixels(bits, w * 4, 0);
#endif
            if (bits == null) bits = new byte[w * h * 4]; // a locked or protected screen: plain dark
            var b = new Backdrop();
            b.Sharp = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgr32, null, bits, w * 4);
            b.Sharp.Freeze();
            b.Blurred = Frost(bits, w, h);
            return b;
        }

        static BitmapSource Frost(byte[] src, int w, int h)
        {
            int sw = Math.Max(1, w / F), sh = Math.Max(1, h / F);
            var ch = new[] { new int[sw * sh], new int[sw * sh], new int[sw * sh] };
            System.Threading.Tasks.Parallel.For(0, sh, y =>
            {
                for (int x = 0; x < sw; x++)
                {
                    int b = 0, g = 0, r = 0;
                    for (int j = 0; j < F; j++)
                    {
                        int p = ((y * F + j) * w + x * F) * 4;
                        for (int i = 0; i < F; i++, p += 4) { b += src[p]; g += src[p + 1]; r += src[p + 2]; }
                    }
                    int o = y * sw + x;
                    ch[0][o] = b * 4; ch[1][o] = g * 4; ch[2][o] = r * 4; // 0..255 * 64
                }
            });
            System.Threading.Tasks.Parallel.For(0, 3, c =>
            {
                var tmp = new int[sw * sh];
                for (int pass = 0; pass < 3; pass++) { Box(ch[c], tmp, sw, sh, 13, true); Box(tmp, ch[c], sw, sh, 13, false); }
            });

            // White labels must stay readable over any wallpaper: the brighter the picture, the more it is dimmed.
            double sum = 0;
            for (int i = 0; i < sw * sh; i++) sum += 0.114 * ch[0][i] + 0.587 * ch[1][i] + 0.299 * ch[2][i];
            double mean = sum / (sw * sh) / 64.0;
            double dim = Math.Min(0.74, 62.0 / Math.Max(1, mean));
            var dst = new byte[sw * sh * 4];
            var rnd = new Random(7);
            for (int i = 0; i < sw * sh; i++)
            {
                double b = ch[0][i] / 64.0, g = ch[1][i] / 64.0, r = ch[2][i] / 64.0;
                double l = 0.114 * b + 0.587 * g + 0.299 * r;
                double k = dim;
                if (l * k > 96) k = 96 / l;                      // no bright patches under the text
                double noise = rnd.NextDouble() - 0.5;           // hides colour banding in dark gradients
                dst[i * 4] = Clamp((l + (b - l) * 1.45) * k + noise + 6);
                dst[i * 4 + 1] = Clamp((l + (g - l) * 1.45) * k + noise + 5);
                dst[i * 4 + 2] = Clamp((l + (r - l) * 1.45) * k + noise + 5);
                dst[i * 4 + 3] = 255;
            }
            var res = BitmapSource.Create(sw, sh, 96, 96, PixelFormats.Bgr32, null, dst, sw * 4);
            res.Freeze();
            return res;
        }

        static byte Clamp(double v) { return v <= 0 ? (byte)0 : v >= 255 ? (byte)255 : (byte)(v + 0.5); }

        static void Box(int[] s, int[] d, int w, int h, int r, bool horizontal)
        {
            int n = horizontal ? w : h, lines = horizontal ? h : w, step = horizontal ? 1 : w, next = horizontal ? w : 1;
            int win = 2 * r + 1;
            for (int l = 0; l < lines; l++)
            {
                int b = l * next; long sum = 0;
                for (int i = -r; i <= r; i++) sum += s[b + Math.Min(n - 1, Math.Max(0, i)) * step];
                for (int i = 0; i < n; i++)
                {
                    d[b + i * step] = (int)(sum / win);
                    sum += s[b + Math.Min(n - 1, i + r + 1) * step] - s[b + Math.Max(0, i - r) * step];
                }
            }
        }
    }
}
