using System;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace T9StrokeNeo
{
    internal enum StorageMode { SessionOnly, Manual, Automatic }

    internal sealed class NeoPreferences
    {
        internal int Theme = 1;
        internal int CandidateSize;
        internal bool FollowFocus;
        internal bool TapShift = true;
        internal bool SpacePages = true;
        internal bool TabCommits;
        internal bool AutoActivate = true;
        internal bool CompleteCodesOnly;
        internal const Keys DefaultHotkey = Keys.J;
        internal Keys Hotkey = DefaultHotkey;
        internal bool StartupSound, ExitSound;
        internal int Volume = 50;
        internal StorageMode? Storage;
        internal string HotkeyLabel { get { return "Ctrl+Alt+" + (Hotkey >= Keys.D0 && Hotkey <= Keys.D9
            ? ((char)Hotkey).ToString() : Hotkey.ToString()); } }

        internal static bool IsHotkey(Keys key)
        {
            return key >= Keys.A && key <= Keys.Z || key >= Keys.D0 && key <= Keys.D9;
        }

        internal NeoPreferences Copy() { return (NeoPreferences)MemberwiseClone(); }

        internal bool Matches(NeoPreferences other)
        {
            return Theme == other.Theme && CandidateSize == other.CandidateSize &&
                FollowFocus == other.FollowFocus && TapShift == other.TapShift && SpacePages == other.SpacePages &&
                TabCommits == other.TabCommits && AutoActivate == other.AutoActivate &&
                CompleteCodesOnly == other.CompleteCodesOnly && Hotkey == other.Hotkey &&
                StartupSound == other.StartupSound && ExitSound == other.ExitSound &&
                Volume == other.Volume && Storage == other.Storage;
        }

        internal bool Commits(Keys key)
        {
            return key == (TabCommits ? Keys.Tab : Keys.Enter) || (!SpacePages && key == Keys.Space);
        }

        internal int PageDirection(Keys key)
        {
            if (key == Keys.PageUp || key == Keys.OemMinus) return -1;
            if (key == Keys.PageDown || key == Keys.Oemplus || (SpacePages && key == Keys.Space)) return 1;
            return 0;
        }

        internal static NeoPreferences Load(string path)
        {
            var result = new NeoPreferences();
            if (!File.Exists(path)) return result;
            using (var stream = File.OpenRead(path))
            {
                if (stream.Length > 1024) return result;
                using (var reader = new StreamReader(stream, new UTF8Encoding(false, true)))
                {
                    if (reader.ReadLine() != "neo-preferences-v1") return result;
                    int value;
                    if (int.TryParse(reader.ReadLine(), out value) && value >= 0 && value <= 2) result.Theme = value;
                    if (int.TryParse(reader.ReadLine(), out value) && value >= 0 && value <= 2) result.CandidateSize = value;
                    result.FollowFocus = reader.ReadLine() == "follow-focus";
                    result.TapShift = reader.ReadLine() != "shift-off";
                    result.SpacePages = reader.ReadLine() != "space-select";
                    result.TabCommits = reader.ReadLine() == "tab-select";
                    reader.ReadLine(); // Retire the v1 workbench visibility option.
                    result.AutoActivate = reader.ReadLine() != "manual-activation";
                    result.CompleteCodesOnly = reader.ReadLine() == "complete-only";
                    if (int.TryParse(reader.ReadLine(), out value) && IsHotkey((Keys)value)) result.Hotkey = (Keys)value;
                    result.StartupSound = reader.ReadLine() == "startup-sound";
                    result.ExitSound = reader.ReadLine() == "exit-sound";
                    if (int.TryParse(reader.ReadLine(), out value) && value >= 0 && value <= 100) result.Volume = value;
                    if (int.TryParse(reader.ReadLine(), out value) && value >= 0 && value <= 2)
                        result.Storage = (StorageMode)value;
                }
            }
            return result;
        }

        internal void Save(string path)
        {
            string staged = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllLines(staged, new[] {"neo-preferences-v1", Theme.ToString(), CandidateSize.ToString(),
                    FollowFocus ? "follow-focus" : "one-field", TapShift ? "shift-on" : "shift-off",
                    SpacePages ? "space-page" : "space-select", TabCommits ? "tab-select" : "enter-select",
                    "start-tray", AutoActivate ? "auto-activation" : "manual-activation",
                    CompleteCodesOnly ? "complete-only" : "prefix-matches", ((int)Hotkey).ToString(),
                    StartupSound ? "startup-sound" : "silent-startup", ExitSound ? "exit-sound" : "silent-exit",
                    Volume.ToString(), Storage.HasValue ? ((int)Storage.Value).ToString() : ""}, new UTF8Encoding(false));
                if (File.Exists(path)) File.Replace(staged, path, null);
                else File.Move(staged, path);
            }
            finally { if (File.Exists(staged)) File.Delete(staged); }
        }
    }

    internal sealed class ShiftTap
    {
        private Keys pressed;
        private bool combined;

        internal bool Observe(Keys key, bool down, bool modified)
        {
            bool isShift = key == Keys.ShiftKey || key == Keys.LShiftKey || key == Keys.RShiftKey;
            if (down)
            {
                if (pressed != Keys.None || !isShift)
                {
                    if (pressed != key) combined = true;
                }
                else { pressed = key; combined = modified; }
                return false;
            }
            if (!isShift || key != pressed) return false;
            bool tap = !combined && !modified;
            Reset();
            return tap;
        }

        internal void Reset() { pressed = Keys.None; combined = false; }
    }
}
