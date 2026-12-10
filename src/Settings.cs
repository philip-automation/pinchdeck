using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Input;
using Microsoft.Win32;

namespace Pinchdeck
{
    /// <summary>The user's choices, "key=value" in a small text file next to the layout.</summary>
    sealed class Settings
    {
        public const string DefaultHotkey = "Win+Alt+A";
        readonly string path;

        public bool Pinch = true;
        public string Hotkey = DefaultHotkey;
        public string Language = "auto";
        public string Size = "m";
        /// <summary>The copy the user chose to run without installing: do not offer it at every start.</summary>
        public string Portable = "";
        /// <summary>Write one line per four-finger touch to the log (only movements in millimetres).</summary>
        public bool Debug;

        public Settings(string file)
        {
            path = file;
            try
            {
                if (!File.Exists(path)) return;
                foreach (string line in File.ReadAllLines(path, Encoding.UTF8))
                {
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    string v = line.Substring(eq + 1).Trim();
                    switch (line.Substring(0, eq).Trim().ToLowerInvariant())
                    {
                        case "pinch": Pinch = v != "0"; break;
                        case "hotkey": Hotkey = v; break;
                        case "language": Language = v; break;
                        case "size": Size = v == "s" || v == "l" ? v : "m"; break;
                        case "portable": Portable = v; break;
                        case "debug": Debug = v == "1"; break;
                    }
                }
            }
            catch (Exception e) { Log.Write("settings load", e); }
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllLines(path, new[]
                {
                    "pinch=" + (Pinch ? "1" : "0"), "hotkey=" + Hotkey, "language=" + Language, "size=" + Size,
                    "portable=" + Portable, "debug=" + (Debug ? "1" : "0")
                }, new UTF8Encoding(false));
            }
            catch (Exception e) { Log.Write("settings save", e); }
        }
    }

    /// <summary>"Win+Alt+A" and what Windows needs to know about it.</summary>
    static class HotkeyText
    {
        public static bool Parse(string text, out ModifierKeys mods, out Key key)
        {
            mods = ModifierKeys.None; key = Key.None;
            if (string.IsNullOrEmpty(text)) return false;
            foreach (string p in text.Split('+').Select(x => x.Trim()))
            {
                switch (p.ToLowerInvariant())
                {
                    case "ctrl": mods |= ModifierKeys.Control; break;
                    case "alt": mods |= ModifierKeys.Alt; break;
                    case "shift": mods |= ModifierKeys.Shift; break;
                    case "win": mods |= ModifierKeys.Windows; break;
                    default:
                        string n = p.Length == 1 && char.IsDigit(p[0]) ? "D" + p : p;
                        if (key != Key.None || !Enum.TryParse(n, true, out key) || key == Key.None) return false;
                        break;
                }
            }
            return Allowed(mods, key);
        }

        /// <summary>A bare letter would take that letter away from every other program.</summary>
        public static bool Allowed(ModifierKeys mods, Key key)
        {
            if (key == Key.None || IsModifier(key)) return false;
            if (key >= Key.F1 && key <= Key.F24) return true;
            return (mods & ~ModifierKeys.Shift) != 0;
        }

        public static bool IsModifier(Key k)
        {
            return k == Key.LeftCtrl || k == Key.RightCtrl || k == Key.LeftAlt || k == Key.RightAlt || k == Key.LeftShift || k == Key.RightShift
                || k == Key.LWin || k == Key.RWin || k == Key.System || k == Key.ImeProcessed || k == Key.DeadCharProcessed;
        }

        public static string Make(ModifierKeys mods, Key key)
        {
            var p = new List<string>();
            if ((mods & ModifierKeys.Windows) != 0) p.Add("Win");
            if ((mods & ModifierKeys.Control) != 0) p.Add("Ctrl");
            if ((mods & ModifierKeys.Alt) != 0) p.Add("Alt");
            if ((mods & ModifierKeys.Shift) != 0) p.Add("Shift");
            string n = key.ToString();
            p.Add(key >= Key.D0 && key <= Key.D9 ? n.Substring(1) : n == "Return" ? "Enter" : n);
            return string.Join("+", p);
        }
    }

    /// <summary>"Start with Windows", the same switch that Task Manager shows.</summary>
    static class Autostart
    {
        const string Run = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string Approved = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
        const string Name = "Pinchdeck";

        public static bool On
        {
            get
            {
                try
                {
                    using (var k = Registry.CurrentUser.OpenSubKey(Run)) if (k == null || k.GetValue(Name) == null) return false;
                    using (var k = Registry.CurrentUser.OpenSubKey(Approved))
                    {
                        var v = k == null ? null : k.GetValue(Name) as byte[];
                        return v == null || v.Length == 0 || (v[0] & 1) == 0; // odd: switched off in Task Manager
                    }
                }
                catch (Exception e) { Log.Write("autostart", e); return false; }
            }
        }

        public static void Set(bool on, string exe)
        {
            try
            {
                using (var k = Registry.CurrentUser.CreateSubKey(Run))
                    if (on) k.SetValue(Name, "\"" + exe + "\" --background"); else k.DeleteValue(Name, false);
                using (var k = Registry.CurrentUser.OpenSubKey(Approved, true)) if (k != null) k.DeleteValue(Name, false);
            }
            catch (Exception e) { Log.Write("autostart", e); }
        }
    }
}
