using System;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace T9StrokeNeo
{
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
                    if (int.TryParse(reader.ReadLine(), out value) && value >= 0 && value <= 1) result.Theme = value;
                    if (int.TryParse(reader.ReadLine(), out value) && value >= 0 && value <= 2) result.CandidateSize = value;
                    result.FollowFocus = reader.ReadLine() == "follow-focus";
                    result.TapShift = reader.ReadLine() != "shift-off";
                    result.SpacePages = reader.ReadLine() != "space-select";
                    result.TabCommits = reader.ReadLine() == "tab-select";
                    reader.ReadLine(); // Retire the v1 workbench visibility option.
                    result.AutoActivate = reader.ReadLine() != "manual-activation";
                    result.CompleteCodesOnly = reader.ReadLine() == "complete-only";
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
                    CompleteCodesOnly ? "complete-only" : "prefix-matches"}, new UTF8Encoding(false));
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
