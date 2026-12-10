using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Media.Imaging;

namespace Pinchdeck
{
    enum Kind
    {
        Grid,  // a real application: shown in the grid
        Tool,  // a system or developer tool: found by search only
        Junk   // uninstallers, manuals, links: never shown
    }

    sealed class AppItem
    {
        public string Id = "";
        public string Name = "";
        public string Target = "";
        public string Args = "";
        public Kind Kind;
        public BitmapSource Icon;
        public int IconPx;
        public string[] Keys;
        public bool Custom;   // a file the user added by hand; Target is its path
        public bool IsNew;    // installed since the launcher first ran, and not opened yet
        public long Stamp;    // when the program file changed last: a new version may have a new icon

        public bool IsPackaged { get { return Id.IndexOf('!') > 0 && Id.IndexOf('\\') < 0; } }
        public bool IsWebApp { get { return Id.IndexOf("._crx_", StringComparison.OrdinalIgnoreCase) >= 0; } }
        public bool HasFile { get { return !IsPackaged && !IsWebApp && Target.Length > 2 && char.IsLetter(Target[0]) && Target[1] == ':'; } }
        public bool CanElevate
        {
            get { return HasFile && new[] { ".exe", ".lnk", ".bat", ".cmd", ".msc" }.Any(x => Target.EndsWith(x, StringComparison.OrdinalIgnoreCase)); }
        }
    }

    /// <summary>Decides what is an application and what only clutters the list.</summary>
    static class Classifier
    {
        public const string SelfId = "Pinchdeck.App";

        static readonly string[] DocExt = { ".url", ".html", ".htm", ".chm", ".txt", ".pdf", ".rtf", ".md", ".ini", ".log", ".xml", ".doc", ".docx" };

        static readonly Regex JunkExe = new Regex(@"^(unins\d*|uninst.*|uninstall.*|msiexec|setlang|msoev|maintenancetool)\.exe$", RegexOptions.IgnoreCase);

        static readonly Regex JunkName = new Regex(
            @"\b(uninstall\w*|release notes|what's new|readme|read me|documentation|user('s)? guide|manuals?|web ?site|home ?page|faqs?|changelog|license( agreement)?|check for updates)\b" +
            @"|^(support|help|documentation)$|\bhelp$" +
            @"|^(удалить|удаление|деинсталл\w*|справка|документация|руководство|видалити|видалення|довідка)\b" +
            @"|\b(deinstall\w*|désinstall\w*|desinstal\w*|disinstall\w*|odinstaluj\w*|avinstaller\w*|kaldır\w*|verwijderen|handbuch|hilfe|lisez-moi|léame|leia-me)\b" +
            @"|卸载|解除安裝|卸載|アンインストール|제거|使用说明|取扱説明書",
            RegexOptions.IgnoreCase);

        static readonly Regex ToolExe = new Regex(
            @"^(cmd|powershell|powershell_ise|pwsh|pythonw?\d*|py|node|git-bash|git-cmd|git-gui|bash|wsl|perl|ruby|java|conhost|wscript|cscript|mmc|regsvr32|rundll32)\.exe$",
            RegexOptions.IgnoreCase);

        static readonly Regex ToolName = new Regex(
            @"\b(command prompt|safe mode|language changer|reset preferences|troubleshoot\w*|diagnostics?|crash report\w*|repair|benchmark)\b",
            RegexOptions.IgnoreCase);

        // Parts of application ids that are background helpers or Windows extras, not apps one opens.
        static readonly string[] ToolIds =
        {
            "privatebrowsingaumid", "microsoft.windows.administrativetools", "microsoft.windows.controlpanel",
            "microsoft.windows.mediaplayer32", "microsoft.windows.remotedesktop", "microsoft.windows.shell.rundialog",
            "microsoft.office.onenote.memorypreview", "microsoft.skydrive.desktop",
            "microsoft.ppiprojection", "quickassist", "xboxgamingoverlay", "realtekaudiocontrol", "inteloptanememory",
            "pythonsoftwarefoundation.", "clicktodoapp", "!windowsbackup", "webexperiencehost", "sechealthui",
            "microsoft.gethelp", "microsoft.getstarted", "microsoft.windowsfeedbackhub", "microsoft.mixedreality.portal",
            "microsoft.549981c3f5f10", "microsoftfamily", "microsoft.windows.narratorquickstart", "microsoft.startexperiencesapp"
        };

        // On Windows 10 these everyday programs still live in the Windows folder, among the tools.
        static readonly string[] WindowsApps = { "notepad.exe", "mspaint.exe", "snippingtool.exe", "wmplayer.exe" };

        public static void Classify(List<AppItem> all, Func<AppItem, bool> alive, string windowsDir)
        {
            foreach (var a in all) a.Kind = One(a, alive, windowsDir);

            // "Crop Images: Adobe Express Photos": a shortcut into an app that is already in the list.
            foreach (var g in all.Where(x => x.IsPackaged).GroupBy(x => x.Id.Substring(0, x.Id.IndexOf('!')), StringComparer.OrdinalIgnoreCase))
            {
                var names = g.Select(x => x.Name).ToList();
                foreach (var a in g)
                    if (names.Any(n => n.Length > 2 && a.Name.EndsWith(": " + n, StringComparison.OrdinalIgnoreCase)))
                        a.Kind = Kind.Junk;
            }

            // The same program listed several times with different switches: keep the plain entry.
            foreach (var g in all.Where(x => x.Kind == Kind.Grid && x.HasFile && !IsSharedStarter(x.Target)).GroupBy(x => x.Target, StringComparer.OrdinalIgnoreCase))
                foreach (var a in g.OrderBy(x => x.Args.Length == 0 ? 0 : 1).ThenBy(x => x.Name.Length).ThenBy(x => x.Name, StringComparer.Ordinal).Skip(1))
                    a.Kind = Kind.Tool;
        }

        // One exe that legitimately starts many different programs.
        static bool IsSharedStarter(string target)
        {
            string f = FileName(target).ToLowerInvariant();
            return f == "chrome_proxy.exe" || f == "msedge_proxy.exe" || f == "update.exe" || f == "steam.exe" || f == "explorer.exe";
        }

        static string FileName(string path)
        {
            int i = path.LastIndexOfAny(new[] { '\\', '/' });
            return i < 0 ? path : path.Substring(i + 1);
        }

        static string Ext(string path)
        {
            string f = FileName(path);
            int i = f.LastIndexOf('.');
            return i < 0 ? "" : f.Substring(i).ToLowerInvariant();
        }

        /// <summary>Steam, Epic and the others put a link into the Start menu instead of a program.</summary>
        static bool IsGameLink(string s)
        {
            return s.StartsWith("steam://rungameid/") || s.StartsWith("com.epicgames.launcher://apps/") || s.StartsWith("uplay://launch/")
                || s.StartsWith("battlenet://") || s.StartsWith("origin2://game/launch") || s.StartsWith("link2ea://launchgame");
        }

        static Kind One(AppItem a, Func<AppItem, bool> alive, string windowsDir)
        {
            string id = a.Id.ToLowerInvariant();
            if (a.Name.Trim().Length == 0 || a.Id.Equals(SelfId, StringComparison.OrdinalIgnoreCase)) return Kind.Junk;
            if (a.IsWebApp || a.Custom) return a.Custom && !alive(a) ? Kind.Junk : Kind.Grid;

            if (!a.IsPackaged)
            {
                if (IsGameLink(id) || IsGameLink(a.Target.ToLowerInvariant())) return Kind.Grid;
                if (id.StartsWith("http://") || id.StartsWith("https://") || a.Target.StartsWith("http", StringComparison.OrdinalIgnoreCase)) return Kind.Junk;
                if (DocExt.Contains(Ext(a.Target)) || JunkExe.IsMatch(FileName(a.Target)) || JunkName.IsMatch(a.Name)) return Kind.Junk;
                if (a.HasFile && !alive(a)) return Kind.Junk; // a shortcut left behind by a removed program
            }

            foreach (string t in ToolIds) if (id.Contains(t)) return Kind.Tool;
            if (a.IsPackaged) return Kind.Grid;

            if (id == "microsoft.windows.explorer" || WindowsApps.Contains(FileName(a.Target).ToLowerInvariant())) return Kind.Grid;
            if (a.Target.StartsWith(windowsDir.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase)) return Kind.Tool;
            if (Ext(a.Target) == ".msc" || Ext(a.Target) == ".cpl" || Ext(a.Target) == ".bat" || Ext(a.Target) == ".cmd") return Kind.Tool;
            if (ToolExe.IsMatch(FileName(a.Target)) || ToolName.IsMatch(a.Name)) return Kind.Tool;
            return Kind.Grid;
        }
    }

    /// <summary>Search that forgives the wrong keyboard layout and Russian spelling of English names.</summary>
    static class Search
    {
        const string En = "qwertyuiop[]asdfghjkl;'zxcvbnm,.`";
        const string Ru = "йцукенгшщзхъфывапролджэячсмитьбюё";
        const string HeEn = "ertyuiopasdfghjkl;'zxcvbnm,.";
        const string He = "קראטוןםפשדגכעיחלךף,זסבהנמצתץ";

        static readonly Dictionary<char, char> RuToEn = Map(Ru, En), EnToRu = Map(En, Ru), HeToEn = Map(He, HeEn);

        static readonly string[,] Translit =
        {
            {"щ","sch"},{"ш","sh"},{"ч","ch"},{"ж","zh"},{"ю","yu"},{"я","ya"},{"х","h"},{"ц","c"},{"а","a"},{"б","b"},{"в","v"},
            {"г","g"},{"д","d"},{"е","e"},{"з","z"},{"и","i"},{"й","y"},{"к","k"},{"л","l"},{"м","m"},{"н","n"},{"о","o"},{"п","p"},
            {"р","r"},{"с","s"},{"т","t"},{"у","u"},{"ф","f"},{"ъ",""},{"ы","y"},{"ь",""},{"э","e"}
        };

        // English name (lower case, whole word) -> what a Russian speaker would type.
        static readonly string[,] Alias =
        {
            {"chrome","хром браузер гугл"},{"calculator","калькулятор"},{"settings","настройки параметры"},{"notepad","блокнот"},
            {"camera","камера"},{"clock","часы будильник таймер"},{"photos","фото фотографии"},{"outlook","почта аутлук"},
            {"gmail","почта гмаил джимейл"},{"terminal","терминал консоль"},{"file explorer","проводник файлы"},{"microsoft store","магазин"},
            {"snipping tool","ножницы скриншот снимок"},{"sound recorder","диктофон запись звука"},{"paint","рисование пейнт"},
            {"word","ворд документ"},{"excel","эксель таблица"},{"powerpoint","презентация поверпоинт"},{"youtube","ютуб видео"},
            {"discord","дискорд"},{"whatsapp","ватсап вотсап"},{"unigram","телеграм telegram"},{"task manager","диспетчер задач"},
            {"control panel","панель управления"},{"vlc","плеер видео"},{"media player","плеер музыка"},{"illustrator","иллюстратор"},
            {"blender","блендер"},{"teams","тимс"},{"firefox","фаерфокс браузер"},{"edge","эдж браузер"},{"sticky notes","заметки"},
            {"obsidian","обсидиан заметки"},{"magnifier","лупа"},{"on-screen keyboard","экранная клавиатура"},{"virtual keyboard","клавиатура"},
            {"registry editor","реестр"},{"services","службы"},{"windows security","защитник безопасность"},{"cyberpunk","киберпанк игра"},
            {"acrobat","акробат пдф pdf"},{"qbittorrent","торрент"},{"bcuninstaller","удаление программ"},{"unigetui","обновление программ"},
            {"phone link","телефон"},{"claude","клод"},{"chatgpt","чатгпт"},{"drive","диск"},{"docs","документы"},{"sheets","таблицы"},{"slides","презентации"}
        };

        static Dictionary<char, char> Map(string from, string to)
        {
            var d = new Dictionary<char, char>();
            for (int i = 0; i < from.Length; i++) d[from[i]] = to[i];
            return d;
        }

        static string Swap(string s, Dictionary<char, char> map)
        {
            var sb = new StringBuilder(s.Length);
            foreach (char c in s) { char r; sb.Append(map.TryGetValue(c, out r) ? r : c); }
            return sb.ToString();
        }

        public static string Normalize(string s)
        {
            var sb = new StringBuilder(s.Length);
            foreach (char c in s.ToLowerInvariant())
            {
                if (c == '®' || c == '™' || c == '©' || c == '‎' || c == '‏') continue;
                if (c == 'ё') { sb.Append('е'); continue; }
                sb.Append(char.IsWhiteSpace(c) ? ' ' : c);
            }
            return Regex.Replace(sb.ToString(), " +", " ").Trim();
        }

        static string Latin(string s)
        {
            for (int i = 0; i < Translit.GetLength(0); i++) s = s.Replace(Translit[i, 0], Translit[i, 1]);
            return s;
        }

        /// <summary>Spelling by ear: "vls" for VLC, "fotoshop" for Photoshop, "eksel" for Excel.</summary>
        static string ByEar(string s, string c)
        {
            s = s.Replace("ph", "f").Replace("sch", "sh").Replace("w", "v").Replace("x", "ks").Replace("y", "i").Replace("c", c);
            var sb = new StringBuilder(s.Length);
            foreach (char ch in s) if (sb.Length == 0 || sb[sb.Length - 1] != ch) sb.Append(ch);
            return sb.ToString();
        }

        static string[] KeysOf(AppItem a)
        {
            if (a.Keys != null) return a.Keys;
            string n = Normalize(a.Name);
            var keys = new List<string> { n };
            for (int i = 0; i < Alias.GetLength(0); i++)
                if (Regex.IsMatch(n, @"(^|[^a-z])" + Regex.Escape(Alias[i, 0]) + @"($|[^a-z])")) keys.Add(Alias[i, 1]);
            return a.Keys = keys.ToArray();
        }

        // 0 = the name starts with the query, 1 = some word does, 2 = the query is inside a word, -1 = no match.
        static int Rank(string key, string q)
        {
            if (q.Length == 0) return -1;
            if (key.StartsWith(q, StringComparison.Ordinal)) return 0;
            int at = -1, best = -1;
            while ((at = key.IndexOf(q, at + 1, StringComparison.Ordinal)) >= 0)
            {
                if (!char.IsLetterOrDigit(key[at - 1])) return 1;
                best = 2;
            }
            if (best == 2 && q.Length < 2) return -1; // a single letter inside a word matches nearly everything
            return best;
        }

        public static int Score(AppItem a, string query)
        {
            string q = Normalize(query);
            if (q.Length == 0) return -1;
            // As typed first; the guesses about layout and spelling rank lower.
            var tries = new[] { q, Normalize(Swap(q, RuToEn)), Normalize(Swap(q, EnToRu)), Normalize(Swap(q, HeToEn)), Latin(q) };
            int best = int.MaxValue;
            for (int t = 0; t < tries.Length; t++)
            {
                if (t > 0 && tries[t] == q) continue;
                var keys = KeysOf(a);
                for (int k = 0; k < keys.Length; k++)
                {
                    int r = Rank(keys[k], tries[t]);
                    if (r < 0) continue;
                    if (k > 0 && r == 0) r = 1;
                    best = Math.Min(best, r * 10 + (k > 0 ? 3 : 0) + (t > 0 ? 5 : 0));
                }
            }
            if (best == int.MaxValue && q.Length > 1 && q.Any(ch => ch >= '\u0430' && ch <= '\u044f'))
            {
                string n = KeysOf(a)[0], l = Latin(q);
                foreach (string c in new[] { "k", "s" })
                {
                    int r = Rank(ByEar(n, c), ByEar(l, c));
                    if (r >= 0 && r < 2) best = Math.Min(best, r * 10 + 7);
                }
            }
            return best == int.MaxValue ? -1 : best;
        }

        public static List<AppItem> Find(IEnumerable<AppItem> all, string query, Func<AppItem, bool> inGrid)
        {
            return all.Where(a => a.Kind != Kind.Junk)
                .Select(a => new { a, s = Score(a, query) })
                .Where(x => x.s >= 0)
                .OrderBy(x => x.s + (inGrid(x.a) ? 0 : 4))
                .ThenBy(x => x.a.Name, StringComparer.CurrentCultureIgnoreCase)
                .Select(x => x.a).ToList();
        }
    }

    /// <summary>The user's own order, choices and additions, kept in a small text file.</summary>
    sealed class LayoutStore
    {
        readonly string path;
        public List<string> Order = new List<string>();
        public HashSet<string> Hidden = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public HashSet<string> Shown = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public HashSet<string> Known = new HashSet<string>(StringComparer.OrdinalIgnoreCase); // seen before: not new
        public List<string> Added = new List<string>();                                       // files added by hand

        public const string FilePrefix = "file:";

        public LayoutStore(string file) { path = file; Load(); }

        void Load()
        {
            foreach (string f in new[] { path, path + ".bak" })
            {
                try
                {
                    if (!File.Exists(f)) continue;
                    var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    foreach (string line in File.ReadAllLines(f, Encoding.UTF8))
                    {
                        int tab = line.IndexOf('\t');
                        if (tab <= 0 || tab == line.Length - 1) continue;
                        string key = line.Substring(0, tab), id = line.Substring(tab + 1);
                        if (key == "order") { if (seen.Add(id)) Order.Add(id); }
                        else if (key == "hide") Hidden.Add(id);
                        else if (key == "show") Shown.Add(id);
                        else if (key == "known") Known.Add(id);
                        else if (key == "add" && !Added.Contains(id, StringComparer.OrdinalIgnoreCase)) Added.Add(id);
                    }
                    return;
                }
                catch (Exception e) { Log.Write("layout load " + f, e); }
            }
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                var lines = Order.Select(x => "order\t" + x).Concat(Hidden.Select(x => "hide\t" + x)).Concat(Shown.Select(x => "show\t" + x))
                    .Concat(Added.Select(x => "add\t" + x)).Concat(Known.Select(x => "known\t" + x));
                string tmp = path + ".tmp";
                File.WriteAllLines(tmp, lines, new UTF8Encoding(false));
                if (File.Exists(path)) File.Replace(tmp, path, path + ".bak"); else File.Move(tmp, path);
            }
            catch (Exception e) { Log.Write("layout save", e); }
        }

        public bool InGrid(AppItem a)
        {
            if (a.Kind == Kind.Junk || Hidden.Contains(a.Id)) return false;
            return a.Kind == Kind.Grid || Shown.Contains(a.Id);
        }

        /// <summary>Marks what has been installed since last time. The very first list is the starting point, not news.</summary>
        public void Meet(List<AppItem> all)
        {
            bool first = Known.Count == 0, learned = false;
            foreach (var a in all)
            {
                if (a.Kind != Kind.Grid || a.Custom) continue;
                if (first) { Known.Add(a.Id); learned = true; }
                else a.IsNew = !Known.Contains(a.Id);
            }
            if (learned) Save();
        }

        public void Opened(AppItem a)
        {
            if (!a.IsNew) return;
            a.IsNew = false;
            if (Known.Add(a.Id)) Save();
        }

        /// <returns>False if the file is already there.</returns>
        public bool Add(string file)
        {
            if (Added.Contains(file, StringComparer.OrdinalIgnoreCase)) return false;
            Added.Add(file);
            Save();
            return true;
        }

        public void Remove(AppItem a)
        {
            Added.RemoveAll(x => x.Equals(a.Target, StringComparison.OrdinalIgnoreCase));
            Order.RemoveAll(x => x.Equals(a.Id, StringComparison.OrdinalIgnoreCase));
            Save();
        }

        public void Hide(AppItem a) { Shown.Remove(a.Id); if (a.Kind == Kind.Grid) Hidden.Add(a.Id); Save(); }
        public void Unhide(AppItem a) { Hidden.Remove(a.Id); if (a.Kind != Kind.Grid) Shown.Add(a.Id); Save(); }

        /// <summary>Alphabetical until the user drags something; after that their order, new apps last.</summary>
        public List<AppItem> Arrange(IEnumerable<AppItem> all)
        {
            var list = all.Where(InGrid).OrderBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase).ThenBy(a => a.Id, StringComparer.Ordinal).ToList();
            if (Order.Count == 0) return list;
            var pos = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < Order.Count; i++) pos[Order[i]] = i;
            return list.OrderBy(a => { int p; return pos.TryGetValue(a.Id, out p) ? p : int.MaxValue; }).ToList(); // stable sort
        }

        public void SetOrder(IEnumerable<string> ids)
        {
            // Apps that are missing right now (being updated, hidden) keep their place in the list's tail.
            var now = ids.ToList();
            var set = new HashSet<string>(now, StringComparer.OrdinalIgnoreCase);
            Order = now.Concat(Order.Where(x => !set.Contains(x))).ToList();
            Save();
        }
    }

    /// <summary>Turns wheel and touchpad deltas into single page flips (a touchpad keeps sending inertia).</summary>
    sealed class WheelPager
    {
        double acc, lastAbs; long lastEvent = -100000, lastFlip = -100000; bool locked;

        public int Feed(double delta, long now)
        {
            double abs = Math.Abs(delta);
            bool notch = abs >= 120 && abs % 120 == 0;
            long gap = now - lastEvent;
            lastEvent = now;
            if (notch)
            {
                acc = 0; locked = false; lastAbs = abs;
                if (now - lastFlip < 160) return 0;
                lastFlip = now;
                return Math.Sign(delta);
            }
            if (gap > 140) { acc = 0; locked = false; }
            else if (locked && now - lastFlip > 350 && abs > lastAbs * 1.5 + 6) { acc = 0; locked = false; } // a new swipe over old inertia
            lastAbs = abs;
            if (locked) return 0;
            if (acc != 0 && Math.Sign(acc) != Math.Sign(delta)) acc = 0;
            acc += delta;
            if (Math.Abs(acc) < 60) return 0;
            int dir = Math.Sign(acc);
            acc = 0; locked = true; lastFlip = now;
            return dir;
        }
    }

    static class Log
    {
        public static string Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Pinchdeck");
        public static bool Debug;
        static readonly object gate = new object();

        /// <summary>Only written when debug=1 is set in settings.txt.</summary>
        public static void Trace(string what) { if (Debug) Write(what, null); }

        public static void Write(string what, Exception e)
        {
            try
            {
                lock (gate)
                {
                    Directory.CreateDirectory(Dir);
                    string f = Path.Combine(Dir, "log.txt");
                    if (File.Exists(f) && new FileInfo(f).Length > 256 * 1024) File.Delete(f);
                    File.AppendAllText(f, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss ") + what + (e == null ? "" : ": " + e) + Environment.NewLine, Encoding.UTF8);
                }
            }
            catch { }
        }
    }
}
