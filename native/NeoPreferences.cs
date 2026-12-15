using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace T9StrokeNeo
{
    internal enum StorageMode { SessionOnly, Manual, Automatic }

    internal enum InputAction { Horizontal, Vertical, Left, Dot, Turn, Wildcard, Punctuation,
        Previous, Next, Commit, Cancel, Erase, Language, Count }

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
        internal bool ChinesePunctuation = true;
        internal const Keys DefaultHotkey = Keys.Control | Keys.Alt | Keys.J;
        internal Keys Hotkey = DefaultHotkey;
        internal const Keys DefaultComposeHotkey = Keys.Control | Keys.Alt | Keys.K;
        internal Keys ComposeHotkey = DefaultComposeHotkey;
        internal bool ComposeQuickKey = true;
        internal string ComposeApplications = "";

        internal static string NormalizeComposeApplications(string value)
        {
            return string.Join(", ", value.Split(',').Select(name => name.Trim())
                .Where(name => name.Length > 4 && name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) &&
                    name.IndexOfAny(Path.GetInvalidFileNameChars()) < 0)
                .Distinct(StringComparer.OrdinalIgnoreCase).Take(12));
        }

        internal bool PrefersCompose(string image)
        {
            return ComposeApplications.Length != 0 && ComposeApplications.Split(',')
                .Any(name => string.Equals(name.Trim(), image, StringComparison.OrdinalIgnoreCase));
        }

        internal bool UsesComposeQuickKey { get { return ComposeQuickKey && !HasPrimary(Keys.Q); } }
        internal bool StartupSound = true, ExitSound = true;
        internal int Volume = 50;
        internal StorageMode? Storage;
        private Keys[] overrides;
        private static readonly Keys[] DefaultKeys = {Keys.U, Keys.I, Keys.O, Keys.J, Keys.K, Keys.L, Keys.P,
            Keys.OemMinus, Keys.Space, Keys.Enter, Keys.Escape, Keys.Back, Keys.ShiftKey};

        internal Keys KeyFor(InputAction action)
        {
            if (HasOverride(action)) return overrides[(int)action];
            if (action == InputAction.Next && !SpacePages) return Keys.PageDown;
            if (action == InputAction.Commit && TabCommits) return Keys.Tab;
            if (action == InputAction.Language && !TapShift) return Keys.None;
            return DefaultKeys[(int)action];
        }

        private bool HasOverride(InputAction action)
        {
            return overrides != null && overrides[(int)action] != Keys.None;
        }

        internal bool TrySetKey(InputAction action, Keys key)
        {
            if (!CanBind(action, key)) return false;
            for (int i = 0; i < (int)InputAction.Count; i++)
                if (i != (int)action && KeyFor((InputAction)i) == key) return false;
            int paging = PageDirection(key);
            if ((paging < 0 && action != InputAction.Previous) || (paging > 0 && action != InputAction.Next) ||
                (action != InputAction.Commit && Commits(key))) return false;
            // Publish a fresh array so a settings snapshot keeps its original bindings.
            var updated = overrides == null ? new Keys[(int)InputAction.Count] : (Keys[])overrides.Clone();
            updated[(int)action] = key;
            overrides = updated;
            return true;
        }

        internal bool ResetKey(InputAction action)
        {
            return TrySetKey(action, DefaultKeys[(int)action]);
        }

        internal void ResetInputKeys()
        {
            overrides = null;
            TapShift = SpacePages = true;
            TabCommits = false;
            ComposeQuickKey = true;
            ComposeApplications = "";
        }

        internal void DisableLanguageTap()
        {
            if (HasOverride(InputAction.Language))
            {
                var updated = (Keys[])overrides.Clone();
                updated[(int)InputAction.Language] = Keys.None;
                overrides = updated;
            }
            TapShift = false;
        }

        internal static bool CanBind(InputAction action, Keys key)
        {
            if (action == InputAction.Language) return key == Keys.ShiftKey || key == Keys.ControlKey;
            bool letter = key >= Keys.A && key <= Keys.Z;
            if (action <= InputAction.Punctuation) return letter;
            return letter || key == Keys.Space || key == Keys.Tab || key == Keys.Enter || key == Keys.Escape ||
                key == Keys.Back || key == Keys.PageUp || key == Keys.PageDown || key == Keys.OemMinus ||
                key == Keys.Oemplus || (key >= Keys.F2 && key <= Keys.F11);
        }

        internal char StrokeFor(Keys key)
        {
            const string symbols = "uiojklp";
            for (int i = 0; i < symbols.Length; i++)
                if (KeyFor((InputAction)i) == key) return symbols[i];
            return '\0';
        }

        private bool HasPrimary(Keys key)
        {
            for (int i = 0; i < (int)InputAction.Count; i++)
                if (KeyFor((InputAction)i) == key) return true;
            return false;
        }

        internal string PageHint { get { return KeyLabel(KeyFor(InputAction.Previous)) + " / " +
            KeyLabel(KeyFor(InputAction.Next)) + " 翻頁"; } }

        internal string BindingLabel(InputAction action)
        {
            Keys primary = KeyFor(action);
            string label = KeyLabel(primary);
            if (action == InputAction.Previous && primary != Keys.PageUp && PageDirection(Keys.PageUp) == -1)
                label += " / PgUp";
            if (action == InputAction.Next)
            {
                if (primary != Keys.Oemplus && PageDirection(Keys.Oemplus) == 1) label += " / =";
                if (primary != Keys.PageDown && PageDirection(Keys.PageDown) == 1) label += " / PgDn";
            }
            if (action == InputAction.Commit && primary != Keys.Space && Commits(Keys.Space))
                label += " / Space";
            return label;
        }

        internal static string KeyLabel(Keys key)
        {
            switch (key)
            {
                case Keys.None: return "停用";
                case Keys.ShiftKey: return "Shift";
                case Keys.ControlKey: return "Ctrl";
                case Keys.OemMinus: return "−";
                case Keys.Oemplus: return "=";
                case Keys.Back: return "Backspace";
                case Keys.Enter: return "Enter";
                case Keys.Escape: return "Esc";
                case Keys.PageUp: return "PgUp";
                case Keys.PageDown: return "PgDn";
                default: return key.ToString();
            }
        }
        internal string HotkeyLabel { get { return ShortcutLabel(Hotkey); } }
        internal string ComposeHotkeyLabel { get { return ShortcutLabel(ComposeHotkey); } }

        internal static string ShortcutLabel(Keys binding)
        {
            Keys key = binding & Keys.KeyCode;
            return ((binding & Keys.Control) != 0 ? "Ctrl+" : "") +
                ((binding & Keys.Alt) != 0 ? "Alt+" : "") +
                ((binding & Keys.Shift) != 0 ? "Shift+" : "") +
                (key >= Keys.D0 && key <= Keys.D9 ? ((char)key).ToString() : KeyLabel(key));
        }

        internal static bool IsHotkey(Keys binding)
        {
            Keys modifiers = binding & Keys.Modifiers;
            Keys key = binding & Keys.KeyCode;
            return (modifiers == (Keys.Control | Keys.Alt) || modifiers == (Keys.Control | Keys.Shift) ||
                modifiers == (Keys.Alt | Keys.Shift) || modifiers == (Keys.Control | Keys.Alt | Keys.Shift)) &&
                (key >= Keys.A && key <= Keys.Z || key >= Keys.D0 && key <= Keys.D9);
        }

        internal NeoPreferences Copy() { return (NeoPreferences)MemberwiseClone(); }

        internal bool Matches(NeoPreferences other)
        {
            return Theme == other.Theme && CandidateSize == other.CandidateSize &&
                FollowFocus == other.FollowFocus && TapShift == other.TapShift && SpacePages == other.SpacePages &&
                TabCommits == other.TabCommits && AutoActivate == other.AutoActivate &&
                CompleteCodesOnly == other.CompleteCodesOnly && ChinesePunctuation == other.ChinesePunctuation && Hotkey == other.Hotkey &&
                ComposeHotkey == other.ComposeHotkey && ComposeQuickKey == other.ComposeQuickKey &&
                ComposeApplications == other.ComposeApplications && StartupSound == other.StartupSound && ExitSound == other.ExitSound &&
                Volume == other.Volume && Storage == other.Storage &&
                (overrides ?? EmptyBindings).SequenceEqual(other.overrides ?? EmptyBindings);
        }

        private static readonly Keys[] EmptyBindings = new Keys[(int)InputAction.Count];

        internal bool Commits(Keys key)
        {
            return key == KeyFor(InputAction.Commit) || (!SpacePages && !HasOverride(InputAction.Commit) &&
                key == Keys.Space && !HasPrimary(key));
        }

        internal int PageDirection(Keys key)
        {
            if (key == KeyFor(InputAction.Previous)) return -1;
            if (key == KeyFor(InputAction.Next)) return 1;
            if (HasPrimary(key) || Commits(key)) return 0;
            if (!HasOverride(InputAction.Previous) && key == Keys.PageUp) return -1;
            if (!HasOverride(InputAction.Next) && (key == Keys.PageDown || key == Keys.Oemplus)) return 1;
            return 0;
        }

        private void LoadBindings(string line)
        {
            if (line == null || !line.StartsWith("keys-v1\t", StringComparison.Ordinal)) return;
            var fields = line.Substring("keys-v1\t".Length).Split(',');
            if (fields.Length != (int)InputAction.Count) return;
            var bindings = new Keys[fields.Length];
            for (int i = 0; i < fields.Length; i++)
            {
                int value;
                if (!int.TryParse(fields[i], out value) || value != 0 && !CanBind((InputAction)i, (Keys)value)) return;
                bindings[i] = (Keys)value;
            }
            overrides = bindings;
            var used = new System.Collections.Generic.HashSet<Keys>();
            for (int i = 0; i < fields.Length; i++)
            {
                Keys key = KeyFor((InputAction)i);
                if (key != Keys.None && !used.Add(key)) { overrides = null; return; }
            }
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
                    if (int.TryParse(reader.ReadLine(), out value))
                    {
                        var hotkey = (Keys)value;
                        // Older files stored the base key and always used Ctrl+Alt.
                        if ((hotkey & Keys.Modifiers) == 0) hotkey |= Keys.Control | Keys.Alt;
                        if (IsHotkey(hotkey)) result.Hotkey = hotkey;
                    }
                    result.StartupSound = reader.ReadLine() != "silent-startup";
                    result.ExitSound = reader.ReadLine() != "silent-exit";
                    if (int.TryParse(reader.ReadLine(), out value) && value >= 0 && value <= 100) result.Volume = value;
                    if (int.TryParse(reader.ReadLine(), out value) && value >= 0 && value <= 2)
                        result.Storage = (StorageMode)value;
                    result.LoadBindings(reader.ReadLine());
                    result.ChinesePunctuation = reader.ReadLine() != "ascii-punctuation";
                    if (int.TryParse(reader.ReadLine(), out value) && (value == 0 || IsHotkey((Keys)value)))
                        result.ComposeHotkey = (Keys)value;
                    if (result.ComposeHotkey == result.Hotkey) result.ComposeHotkey = Keys.None;
                    result.ComposeQuickKey = reader.ReadLine() != "compose-q-off";
                    result.ComposeApplications = NormalizeComposeApplications(reader.ReadLine() ?? "");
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
                    Volume.ToString(), Storage.HasValue ? ((int)Storage.Value).ToString() : "",
                    "keys-v1\t" + string.Join(",", (overrides ?? EmptyBindings).Select(key => ((int)key).ToString())),
                    ChinesePunctuation ? "chinese-punctuation" : "ascii-punctuation", ((int)ComposeHotkey).ToString(), ComposeQuickKey ? "compose-q-on" : "compose-q-off", ComposeApplications},
                    new UTF8Encoding(false));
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

        internal bool Observe(Keys key, bool down, bool modified, Keys modifier = Keys.ShiftKey)
        {
            bool isModifier = modifier == Keys.ShiftKey ?
                key == Keys.ShiftKey || key == Keys.LShiftKey || key == Keys.RShiftKey :
                modifier == Keys.ControlKey &&
                (key == Keys.ControlKey || key == Keys.LControlKey || key == Keys.RControlKey);
            if (down)
            {
                if (pressed != Keys.None || !isModifier)
                {
                    if (pressed != key) combined = true;
                }
                else { pressed = key; combined = modified; }
                return false;
            }
            if (!isModifier || key != pressed) return false;
            bool tap = !combined && !modified;
            Reset();
            return tap;
        }

        internal void Reset() { pressed = Keys.None; combined = false; }
    }
}
