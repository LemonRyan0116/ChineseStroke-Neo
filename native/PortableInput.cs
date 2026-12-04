using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Automation;
using System.Windows.Forms;
using Interlocked = System.Threading.Interlocked;
using Volatile = System.Threading.Volatile;

namespace T9StrokeNeo
{
    // The global shortcut is idle by default. A verified target is required for every hook.
    internal sealed class PortableInput : NativeWindow, IDisposable
    {
        private const int WmHotkey = 0x0312, WmKeyDown = 0x0100, WmKeyUp = 0x0101;
        private const int WmSysKeyDown = 0x0104, WmSysKeyUp = 0x0105;
        private const int WhKeyboardLl = 13, LlkhfInjected = 0x10;
        private const uint ModAlt = 1, ModControl = 2, ModShift = 4, ModNoRepeat = 0x4000;
#if NEO_RUNTIME_DIAGNOSTICS
        private const int RuntimeDiagnosticCookie = 0x4E454F02;
        internal static int RuntimeDiagnosticHostPid = 0;
        internal static int RuntimeDiagnosticHandled;
        internal static int RuntimeDiagnosticSubmissions;
        internal static string RuntimeDiagnosticLastCommit;
#endif
        private readonly NeoSession session;
        private readonly Control dispatcher = new Control();
        private readonly NotifyIcon tray;
        private readonly NeoMenuStrip menu;
        private readonly NeoTrayHeader trayState;
        private readonly ToolStripMenuItem trayToggle, trayLanguage;
        private readonly Bitmap[] trayImages = new Bitmap[3];
        private readonly Icon[] trayIcons;
        private NeoPalette trayPalette;
        private int trayIconState = -1;
        private readonly CandidatePopup popup;
        private readonly Timer timer = new Timer {Interval = 180};
        private readonly HookProc callback;
        private readonly AutomationFocusChangedEventHandler focusChanged;
        private readonly ShiftTap shift = new ShiftTap();
        private IntPtr hook, targetWindow, targetFocus;
        private Rectangle fieldBounds;
        private int[] elementId;
        private string query = "", lastCommit = "";
        private List<string> candidates = new List<string>();
        private int page, selected, epoch;
        private int shortcutId = 1;
        private bool hotkey, watchingFocus, disposed, followSession, settingsOpen;
        private bool chinese = true;
        private int queuedStrokes, focusCheckQueued;
        private int focusVersion;

        internal PortableInput(NeoSession session, Action exit)
        {
            this.session = session;
            dispatcher.CreateControl();
            callback = OnKey;
            focusChanged = OnFocusChanged;
            popup = new CandidatePopup(Commit, MovePage, OpenSettings);
            trayIcons = new[] {NeoPalette.LoadIcon("NeoTray.active"), NeoPalette.LoadIcon("NeoTray.english"),
                NeoPalette.LoadIcon("NeoTray.paused")};
            menu = new NeoMenuStrip {ShowImageMargin = false, MinimumSize = new Size(264, 0),
                Padding = new Padding(8, 8, 8, 8)};
            trayState = new NeoTrayHeader {AutoSize = false, Size = new Size(260, 52),
                TextAlign = ContentAlignment.MiddleLeft, ImageAlign = ContentAlignment.MiddleLeft};
            trayToggle = new ToolStripMenuItem("", null, delegate { Toggle(); });
            trayLanguage = new ToolStripMenuItem("", null, delegate { SwitchLanguage(); }) {Tag = "keyboard"};
            menu.Items.AddRange(new ToolStripItem[] {trayState, new ToolStripSeparator(), trayToggle, trayLanguage,
                new ToolStripMenuItem("設定…", null, delegate { OpenSettings(); }) {Tag = "settings"},
                new ToolStripMenuItem("退出 Neo", null, delegate { exit(); }) {Tag = "power"}});
            foreach (ToolStripItem item in menu.Items)
                if (item is ToolStripMenuItem) item.Padding = new Padding(12, 13, 12, 13);
            menu.Opening += delegate
            {
                UpdateTray();
                trayState.Image = TrayMenuImage(trayIconState);
                var palette = NeoPalette.Current(session.PrecisionDark);
                if (ReferenceEquals(palette, trayPalette)) return;
                trayPalette = palette;
                menu.Colors = palette;
                menu.Renderer = SystemInformation.HighContrast ? (ToolStripRenderer)new ToolStripSystemRenderer() :
                    new NeoMenuRenderer(palette, true);
                trayState.Colors = palette;
                foreach (ToolStripItem item in menu.Items) item.ForeColor = palette.Text;
            };
            tray = new NotifyIcon {Icon = trayIcons[2], ContextMenuStrip = menu, Visible = true};
            tray.DoubleClick += delegate { OpenSettings(); };
            CreateHandle(new CreateParams());
            RegisterShortcut(session.Preferences.Hotkey);
            UpdateTray();
            timer.Tick += delegate { CheckFocus(); };
        }

        protected override void WndProc(ref Message message)
        {
            if (message.Msg == WmHotkey && message.WParam.ToInt32() == shortcutId)
            {
                if (settingsOpen)
                {
                    var capture = Control.FromHandle(GetFocus()) as NeoHotkeyCapture;
                    if (capture != null) capture.AcceptKey(session.Preferences.Hotkey);
                }
                else Toggle();
                return;
            }
            base.WndProc(ref message);
        }

        internal void StartAutomatic()
        {
            if (hotkey && session.Preferences.AutoActivate)
            {
                followSession = true;
                UpdateTray();
                timer.Start();
            }
        }

        private void UpdateTray()
        {
            bool enabled = followSession || hook != IntPtr.Zero;
            int state = !enabled ? 2 : chinese ? 0 : 1;
            if (state != trayIconState)
            {
                tray.Icon = trayIcons[state];
                trayIconState = state;
            }
            SetTrayMenuState(enabled, hook != IntPtr.Zero, chinese);
        }

        private Bitmap TrayMenuImage(int state)
        {
            if (trayImages[state] == null)
            {
                string name = state == 0 ? "active" : state == 1 ? "english" : "paused";
                using (var stream = typeof(PortableInput).Assembly.GetManifestResourceStream("NeoTrayMenu." + name))
                using (var bitmap = new Bitmap(stream)) trayImages[state] = new Bitmap(bitmap);
            }
            return trayImages[state];
        }

        private void SetTrayMenuState(bool enabled, bool bound, bool inChinese)
        {
            string status = enabled && !bound ? "等待可輸入欄位" :
                !enabled ? "輸入已暫停" : inChinese ? "中文輸入已啟用" : "英文輸入";
            trayState.Status = status;
            trayToggle.Text = enabled ? "暫停輸入" : "啟用輸入";
            trayToggle.Tag = enabled ? "pause" : "play";
            trayLanguage.Enabled = enabled;
            trayLanguage.Text = inChinese ? "切換至英文" : "切換至中文";
            var languageKey = session.Preferences.KeyFor(InputAction.Language);
            trayLanguage.ShortcutKeyDisplayString = languageKey == Keys.None ? "" : NeoPreferences.KeyLabel(languageKey);
            string hint = "Neo · " + status + (hotkey ? " (" + session.Preferences.HotkeyLabel + ")" : " · 快捷鍵不可用");
            if (tray.Text != hint) tray.Text = hint;
        }

        private void SwitchLanguage()
        {
            if (settingsOpen || (!followSession && hook == IntPtr.Zero)) return;
            chinese = !chinese;
            ClearComposition();
            UpdateTray();
        }

        private void Toggle()
        {
            if (settingsOpen) return;
            if (hook != IntPtr.Zero || followSession) { Stop(); return; }
            if (session.Preferences.AutoActivate || session.FollowFocus) StartFollowing();
            else Arm();
        }

        private void StartFollowing()
        {
            followSession = true;
            UpdateTray();
            timer.Start();
        }

        private void Arm(bool showNotice = true)
        {
            GuiThreadInfo info;
            int[] focused;
            uint process;
            if (!ReadFocus(out info) ||
                GetWindowThreadProcessId(info.hwndFocus, out process) == 0 || process == GetCurrentProcessId() ||
                !ReadEditable(out focused, RememberFieldBounds))
            {
                if (showNotice && !followSession)
                    tray.ShowBalloonTip(2200, "Neo", "先點選可驗證的文字欄，再按 " + session.Preferences.HotkeyLabel + "。", ToolTipIcon.Info);
                return;
            }
            targetWindow = info.hwndActive;
            targetFocus = info.hwndFocus;
            elementId = focused;
            try
            {
                if (!watchingFocus)
                {
                    Automation.AddAutomationFocusChangedEventHandler(focusChanged);
                    watchingFocus = true;
                }
                hook = SetWindowsHookEx(WhKeyboardLl, callback, GetModuleHandle(null), 0);
                if (hook != IntPtr.Zero && ValidateTarget())
                {
                    timer.Start();
                    UpdateTray();
                    Render();
                    return;
                }
            }
            catch (ElementNotAvailableException) { }
            catch (InvalidOperationException) { }
            catch (COMException) { }
            if (followSession) ReleaseTarget();
            else Stop();
            if (showNotice) tray.ShowBalloonTip(2200, "Neo", "未能安全啟用此欄位。", ToolTipIcon.Info);
        }

        private bool RegisterShortcut(Keys key)
        {
            if (!NeoPreferences.IsHotkey(key)) return false;
            if (hotkey && key == session.Preferences.Hotkey) return true;
            uint modifiers = ModNoRepeat |
                ((key & Keys.Control) != 0 ? ModControl : 0) |
                ((key & Keys.Alt) != 0 ? ModAlt : 0) |
                ((key & Keys.Shift) != 0 ? ModShift : 0);
            int candidateId = shortcutId == 1 ? 2 : 1;
            if (!RegisterHotKey(Handle, candidateId, modifiers, (uint)(key & Keys.KeyCode))) return false;
            if (hotkey && !UnregisterHotKey(Handle, shortcutId))
            {
                UnregisterHotKey(Handle, candidateId);
                return false;
            }
            shortcutId = candidateId;
            hotkey = true;
            return true;
        }

        private void OpenSettings()
        {
            if (settingsOpen) return;
            settingsOpen = true;
            bool resumeFollowing = followSession;
            bool resumeField = hook != IntPtr.Zero;
            bool wasAuto = session.Preferences.AutoActivate;
            timer.Stop();
            ReleaseTarget();
            Post(delegate
            {
                try { session.OpenSettings(null, RegisterShortcut); }
                finally
                {
                    settingsOpen = false;
                    if (!disposed)
                    {
                        if (resumeFollowing && (session.Preferences.AutoActivate || session.FollowFocus) ||
                            !wasAuto && session.Preferences.AutoActivate) StartFollowing();
                        else
                        {
                            followSession = false;
                            if (resumeField) Arm(false);
                            UpdateTray();
                        }
                    }
                }
            });
        }

        private static bool ReadFocus(out GuiThreadInfo info)
        {
            info = new GuiThreadInfo {size = Marshal.SizeOf(typeof(GuiThreadInfo))};
#if NEO_RUNTIME_DIAGNOSTICS
            uint process;
            if (RuntimeDiagnosticHostPid <= 0 ||
                GetWindowThreadProcessId(GetForegroundWindow(), out process) == 0 || process != RuntimeDiagnosticHostPid)
                return false;
#endif
            return GetGUIThreadInfo(0, ref info) && info.hwndActive != IntPtr.Zero &&
                info.hwndFocus != IntPtr.Zero && GetForegroundWindow() == info.hwndActive;
        }

        private static bool ReadEditable(out int[] id, Action<AutomationElement> readGeometry = null)
        {
            return TryReadEditable(out id, GetFocusedElement, readGeometry);
        }

        private static AutomationElement GetFocusedElement() { return AutomationElement.FocusedElement; }

        internal static bool TryReadEditable(out int[] id, Func<AutomationElement> getFocusedElement,
            Action<AutomationElement> readGeometry = null)
        {
            id = null;
            int[] runtimeId;
            try
            {
                var element = getFocusedElement();
                if (element == null || !Equals(element.GetCurrentPropertyValue(AutomationElement.IsPasswordProperty, true), false) ||
                    !Equals(element.GetCurrentPropertyValue(AutomationElement.IsEnabledProperty, true), true)) return false;
                object pattern;
                if (element.TryGetCurrentPattern(ValuePattern.Pattern, out pattern))
                {
                    if (((ValuePattern)pattern).Current.IsReadOnly) return false;
                }
                else if (element.TryGetCurrentPattern(TextPattern.Pattern, out pattern))
                {
                    if (!Equals(((TextPattern)pattern).DocumentRange.GetAttributeValue(TextPattern.IsReadOnlyAttribute), false)) return false;
                }
                else return false;
                runtimeId = element.GetRuntimeId();
                if (runtimeId == null || runtimeId.Length == 0) return false;
                if (readGeometry != null) readGeometry(element);
            }
            catch (ElementNotAvailableException) { return false; }
            catch (InvalidOperationException) { return false; }
            catch (COMException) { return false; }
            id = runtimeId;
            return true;
        }

        private bool SameNativeFocus()
        {
            GuiThreadInfo info;
            return ReadFocus(out info) && targetWindow == info.hwndActive && targetFocus == info.hwndFocus;
        }

        private void RememberFieldBounds(AutomationElement element)
        {
            try { fieldBounds = CandidatePopup.FieldBounds(element); }
            catch (InvalidOperationException) { fieldBounds = Rectangle.Empty; }
            catch (COMException) { fieldBounds = Rectangle.Empty; }
        }

        private bool ValidateTarget(Action<AutomationElement> readGeometry = null)
        {
            int version = Volatile.Read(ref focusVersion);
            int[] current;
            return SameNativeFocus() && ReadEditable(out current, readGeometry) &&
                elementId.SequenceEqual(current) && SameNativeFocus() && Volatile.Read(ref focusVersion) == version;
        }

        private void OnFocusChanged(object sender, AutomationFocusChangedEventArgs args)
        {
            Interlocked.Increment(ref focusVersion);
            QueueFocusCheck();
        }

        private void QueueFocusCheck()
        {
            if (Interlocked.Exchange(ref focusCheckQueued, 1) != 0) return;
            if (!Post(delegate
            {
                Interlocked.Exchange(ref focusCheckQueued, 0);
                CheckFocus();
            })) Interlocked.Exchange(ref focusCheckQueued, 0);
        }

        private void CheckFocus()
        {
            if (settingsOpen) return;
            GuiThreadInfo info;
            if (hook != IntPtr.Zero && ReadFocus(out info))
            {
                var caret = CandidatePopup.NativeCaret(info);
                if (ValidateTarget(caret.IsEmpty ? (Action<AutomationElement>)RememberFieldBounds : null))
                {
                    if (popup.Visible)
                    {
                        var anchor = caret.IsEmpty ? fieldBounds : caret;
                        popup.Reposition(popup.WorkArea(info.hwndFocus, anchor), anchor);
                    }
                    return;
                }
            }
            if (hook != IntPtr.Zero)
            {
                if (!followSession) { Stop(); return; }
                ReleaseTarget();
                UpdateTray();
            }
            if (followSession && hook == IntPtr.Zero) Arm(false);
        }

        private bool Post(MethodInvoker operation)
        {
            try
            {
                if (!dispatcher.IsHandleCreated) return false;
                dispatcher.BeginInvoke(operation);
                return true;
            }
            catch (InvalidOperationException) { return false; }
        }

        private IntPtr OnKey(int code, IntPtr message, IntPtr data)
        {
            int kind = message.ToInt32();
            bool down = kind == WmKeyDown || kind == WmSysKeyDown;
            if (code < 0 || (!down && kind != WmKeyUp && kind != WmSysKeyUp) || hook == IntPtr.Zero)
                return CallNextHookEx(hook, code, message, data);
            if ((Marshal.ReadInt32(data, 8) & LlkhfInjected) != 0
#if NEO_RUNTIME_DIAGNOSTICS
                && Marshal.ReadIntPtr(data, 16) != new IntPtr(RuntimeDiagnosticCookie)
#endif
                )
                return CallNextHookEx(hook, code, message, data);
            if (!SameNativeFocus())
            {
                QueueFocusCheck();
#if NEO_RUNTIME_DIAGNOSTICS
                if (Marshal.ReadIntPtr(data, 16) == new IntPtr(RuntimeDiagnosticCookie)) return new IntPtr(1);
#endif
                return CallNextHookEx(hook, code, message, data);
            }
            var key = (Keys)Marshal.ReadInt32(data);
            bool control = IsDown(Keys.ControlKey), shiftDown = IsDown(Keys.ShiftKey);
            bool systemModifier = IsDown(Keys.Menu) || IsDown(Keys.LWin) || IsDown(Keys.RWin);
            bool modified = control || systemModifier;
            int currentEpoch = epoch;
            Keys languageKey = session.Preferences.KeyFor(InputAction.Language);
            if (languageKey != Keys.None && shift.Observe(key, down,
                systemModifier || (languageKey == Keys.ShiftKey ? control : shiftDown), languageKey))
            {
                Post(delegate {
                    if (currentEpoch != epoch || hook == IntPtr.Zero || !ValidateTarget()) return;
                    SwitchLanguage();
                });
            }
            if (kind != WmKeyDown || modified || shiftDown || !chinese)
                return CallNextHookEx(hook, code, message, data);
            if (!HandledKey(key, query.Length > 0, candidates.Count > 0, session.Preferences, queuedStrokes > 0))
            {
                if (key == Keys.Tab || key == Keys.Back || key == Keys.Return ||
                    (key >= Keys.A && key <= Keys.Z))
                    Post(delegate { if (currentEpoch == epoch && hook != IntPtr.Zero) ClearComposition(); });
                return CallNextHookEx(hook, code, message, data);
            }
            bool stroke = session.Preferences.StrokeFor(key) != '\0';
            if (stroke) queuedStrokes++;
            if (!Post(delegate
            {
                if (currentEpoch != epoch || hook == IntPtr.Zero) return;
                if (stroke) queuedStrokes--;
                ApplyQueuedKey(key);
            }))
            {
                if (stroke) queuedStrokes--;
                return CallNextHookEx(hook, code, message, data);
            }
#if NEO_RUNTIME_DIAGNOSTICS
            if (Marshal.ReadIntPtr(data, 16) == new IntPtr(RuntimeDiagnosticCookie)) RuntimeDiagnosticHandled++;
#endif
            return new IntPtr(1);
        }

        private static bool IsDown(Keys key) { return GetAsyncKeyState((int)key) < 0; }

        internal static bool HandledKey(Keys key, bool composing, bool hasCandidates, NeoPreferences preferences,
            bool strokePending = false)
        {
            if (preferences.StrokeFor(key) != '\0') return true;
            if (strokePending && IsDigit(key)) return true;
            if (!composing && !hasCandidates && !strokePending) return false;
            if (key == preferences.KeyFor(InputAction.Cancel)) return true;
            if (key == preferences.KeyFor(InputAction.Erase)) return composing || strokePending;
            return (hasCandidates || strokePending) && (IsDigit(key) || preferences.Commits(key) ||
                preferences.PageDirection(key) != 0 || key == Keys.Up || key == Keys.Down);
        }

        private static bool IsDigit(Keys key) { return key >= Keys.D0 && key <= Keys.D9; }

        private void ApplyQueuedKey(Keys key)
        {
            if (!chinese) return;
            if (candidates.Count > 0 && (IsDigit(key) || session.Preferences.Commits(key)))
            {
                // Commit performs the fresh editable-element and native-focus checks before sending.
                ApplyKey(key);
                return;
            }
            if (!ValidateTarget()) { CheckFocus(); return; }
            if (IsDigit(key))
            {
                // A digit queued behind strokes still belongs to the host if they produced no candidates.
                if (IsDown(Keys.ShiftKey) || IsDown(Keys.ControlKey) || IsDown(Keys.Menu) ||
                    IsDown(Keys.LWin) || IsDown(Keys.RWin) || !SameNativeFocus()) return;
                var events = new[] {
                    new Input {type = 1, value = new InputValue {key = new KeyboardInput {vk = (ushort)key}}},
                    new Input {type = 1, value = new InputValue {key = new KeyboardInput {vk = (ushort)key, flags = 2}}}
                };
                if (SendInput((uint)events.Length, events, Marshal.SizeOf(typeof(Input))) != events.Length) Stop();
            }
            else ApplyKey(key);
        }

        private void ApplyKey(Keys key)
        {
            char stroke = session.Preferences.StrokeFor(key);
            if (stroke != '\0')
            {
                if (stroke == 'p' || query == "p") query = "";
                if (query.Length < StrokeDictionary.MaximumCodeLength) query += stroke;
                Search();
                return;
            }
            if (key >= Keys.D0 && key <= Keys.D9)
            {
                int digit = key - Keys.D0;
                Commit(page * StrokeDictionary.PageSize + (digit + 9) % 10);
            }
            else if (session.Preferences.Commits(key)) Commit(selected);
            else if (key == session.Preferences.KeyFor(InputAction.Cancel)) ClearComposition();
            else if (key == session.Preferences.KeyFor(InputAction.Erase) && query.Length > 0) { query = query.Substring(0, query.Length - 1); Search(); }
            else if (session.Preferences.PageDirection(key) != 0) MovePage(session.Preferences.PageDirection(key));
            else if (key == Keys.Up || key == Keys.Down)
            {
                selected = Math.Max(0, Math.Min(candidates.Count - 1, selected + (key == Keys.Up ? -1 : 1)));
                page = selected / StrokeDictionary.PageSize;
                Render();
            }
        }

        private void Search()
        {
            candidates = query.Length == 0 ? new List<string>() : session.PortableCandidates(query, lastCommit);
            selected = page = 0;
            Render();
        }

        private void ClearComposition() { query = lastCommit = ""; Search(); }

        private void MovePage(int direction)
        {
            if (hook == IntPtr.Zero) return;
            int next = Math.Max(0, Math.Min(page + direction, (candidates.Count - 1) / StrokeDictionary.PageSize));
            if (next == page) return;
            page = next;
            selected = page * StrokeDictionary.PageSize;
            Render();
        }

        private void Commit(int index)
        {
            if (hook == IntPtr.Zero || index < 0 || index >= candidates.Count) return;
            if (!ValidateTarget()) { CheckFocus(); return; }
            string word = candidates[index];
            var events = UnicodeEvents(word);
            if (!SameNativeFocus() || SendInput((uint)events.Length, events, Marshal.SizeOf(typeof(Input))) != events.Length)
            {
                Stop();
                tray.ShowBalloonTip(2200, "Neo", "文字提交未完整完成，請檢查目標欄位。", ToolTipIcon.Warning);
                return;
            }
#if NEO_RUNTIME_DIAGNOSTICS
            RuntimeDiagnosticSubmissions++;
            RuntimeDiagnosticLastCommit = word;
#endif
            session.LearnCommit(lastCommit, word);
            lastCommit = HongKongVocabulary.ContextTail(lastCommit + word);
            query = "";
            candidates = session.Suggestions(lastCommit).ToList();
            selected = page = 0;
            Render();
        }

        internal static Input[] UnicodeEvents(string text)
        {
            var events = new Input[text.Length * 2];
            for (int i = 0; i < text.Length; i++)
            {
                events[2 * i] = new Input {type = 1, value = new InputValue {key = new KeyboardInput {scan = text[i], flags = 4}}};
                events[2 * i + 1] = new Input {type = 1, value = new InputValue {key = new KeyboardInput {scan = text[i], flags = 6}}};
            }
            return events;
        }

        private void Render()
        {
            if (hook == IntPtr.Zero) return;
            if (!chinese || query.Length == 0 && candidates.Count == 0) { popup.Hide(); return; }
            GuiThreadInfo info;
            if (!ReadFocus(out info) || targetWindow != info.hwndActive || targetFocus != info.hwndFocus)
            {
                if (!followSession) { Stop(); return; }
                ReleaseTarget();
                UpdateTray();
                return;
            }
            int start = page * StrokeDictionary.PageSize;
            var anchor = CandidatePopup.NativeCaret(info);
            if (anchor.IsEmpty) anchor = fieldBounds;
            popup.PageCount = Math.Max(1, (candidates.Count + StrokeDictionary.PageSize - 1) / StrokeDictionary.PageSize);
            popup.ShortcutHints = session.Preferences.PageHint;
            var languageKey = session.Preferences.KeyFor(InputAction.Language);
            if (languageKey != Keys.None) popup.ShortcutHints += "  ·  " + NeoPreferences.KeyLabel(languageKey) + " 中／英";
            popup.Display(query, candidates.Skip(start).Take(StrokeDictionary.PageSize).ToArray(),
                start, selected, page > 0, start + StrokeDictionary.PageSize < candidates.Count,
                popup.WorkArea(info.hwndFocus, anchor), anchor,
                chinese, session.PrecisionDark, session.CandidateFontSize);
        }

        private void ReleaseTarget()
        {
            ++epoch;
            queuedStrokes = 0;
            if (hook != IntPtr.Zero) { UnhookWindowsHookEx(hook); hook = IntPtr.Zero; }
            popup.Hide();
            popup.ResetPosition();
            shift.Reset();
            elementId = null;
            fieldBounds = Rectangle.Empty;
            targetWindow = targetFocus = IntPtr.Zero;
            query = lastCommit = "";
            candidates.Clear();
            page = selected = 0;
        }

        private void Stop()
        {
            followSession = false;
            chinese = true;
            timer.Stop();
            ReleaseTarget();
            if (watchingFocus)
            {
                try { Automation.RemoveAutomationFocusChangedEventHandler(focusChanged); }
                catch (ElementNotAvailableException) { }
                catch (InvalidOperationException) { }
                catch (COMException) { }
                watchingFocus = false;
            }
            UpdateTray();
        }

        internal void CaptureTray(string path)
        {
            foreach (int state in new[] {0, 1, 2})
            {
                menu.Show(new Point(32, 32));
                SetTrayMenuState(state != 2, state != 2, state == 0);
                trayState.Image = TrayMenuImage(state);
                Application.DoEvents();
                NeoPaint.CapturePopup(menu, path + (state == 0 ? "-active.png" : state == 1 ? "-english.png" : "-paused.png"));
                menu.Close();
            }
            UpdateTray();
        }

        internal string TestArmAndType(int expectedProcess)
        {
            Stop();
            GuiThreadInfo info;
            if (!ReadFocus(out info)) return "No foreground GUI thread and focused HWND available.";
            uint process;
            GetWindowThreadProcessId(info.hwndFocus, out process);
            if (process != expectedProcess) return "The fixture process was not the native focus owner.";
            int[] ignored;
            if (!ReadEditable(out ignored)) return "The fixture's focused element was not verified as an editable non-password UIA target.";
            Arm();
            if (hook == IntPtr.Zero) return "The focused target was verified but hook activation failed.";
            ApplyKey(Keys.O);
            ApplyKey(Keys.J);
            ApplyKey(Keys.D1);
            return hook != IntPtr.Zero ? null : "The target lost verification or Unicode submission failed.";
        }

        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr handle, out uint process);

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            Stop();
            if (hotkey) UnregisterHotKey(Handle, shortcutId);
            DestroyHandle();
            tray.Visible = false;
            tray.Dispose();
            foreach (var icon in trayIcons) icon.Dispose();
            menu.Dispose();
            foreach (var image in trayImages) if (image != null) image.Dispose();
            timer.Dispose();
            popup.Dispose();
            dispatcher.Dispose();
        }

        private delegate IntPtr HookProc(int code, IntPtr message, IntPtr data);
        [StructLayout(LayoutKind.Sequential)] internal struct Rect { internal int left, top, right, bottom; }
        [StructLayout(LayoutKind.Sequential)] internal struct GuiThreadInfo
        {
            internal int size, flags;
            internal IntPtr hwndActive, hwndFocus, capture, menu, moveSize, caret;
            internal Rect caretRect;
        }
        [StructLayout(LayoutKind.Sequential)] internal struct Input {internal uint type; internal InputValue value;}
        [StructLayout(LayoutKind.Explicit)] internal struct InputValue
        {
            [FieldOffset(0)] internal KeyboardInput key;
            [FieldOffset(0)] internal MouseInput mouse;
        }
        [StructLayout(LayoutKind.Sequential)] internal struct KeyboardInput
        {
            internal ushort vk, scan;
            internal uint flags, time;
            internal UIntPtr extra;
        }
        [StructLayout(LayoutKind.Sequential)] internal struct MouseInput
        {
            internal int dx, dy;
            internal uint data, flags, time;
            internal UIntPtr extra;
        }
        [DllImport("user32.dll")] private static extern bool RegisterHotKey(IntPtr hwnd, int id, uint modifiers, uint key);
        [DllImport("user32.dll")] private static extern bool UnregisterHotKey(IntPtr hwnd, int id);
        [DllImport("user32.dll")] private static extern bool GetGUIThreadInfo(uint thread, ref GuiThreadInfo info);
        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern IntPtr GetFocus();
        [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int key);
        [DllImport("user32.dll", SetLastError = true)] private static extern IntPtr SetWindowsHookEx(int type, HookProc proc, IntPtr module, uint thread);
        [DllImport("user32.dll")] private static extern bool UnhookWindowsHookEx(IntPtr handle);
        [DllImport("user32.dll")] private static extern IntPtr CallNextHookEx(IntPtr handle, int code, IntPtr message, IntPtr data);
        [DllImport("user32.dll", SetLastError = true)] private static extern uint SendInput(uint count, Input[] events, int size);
        [DllImport("kernel32.dll", CharSet = CharSet.Auto)] private static extern IntPtr GetModuleHandle(string name);
        [DllImport("kernel32.dll")] private static extern uint GetCurrentProcessId();
    }

    internal sealed class CandidatePopup : Form
    {
        private readonly Label label = new Label {TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true};
        private readonly Panel row = new Panel();
        private string language;
        private readonly Font keyFont = new Font("Segoe UI", 9, FontStyle.Bold);
        private readonly Font codeFont = new Font("Segoe UI", 10, FontStyle.Bold);
        private readonly Label hints = new Label {TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true};
        private readonly Font interfaceFont = new Font("Microsoft JhengHei UI", 9);
        private readonly int[] widths = new int[StrokeDictionary.PageSize];
        private NeoPalette palette;
        private string currentHints, compactHints;
        private int lastWorkWidth;
        private int layoutDpi;
        internal int PageCount { get; set; }
        internal bool CompactPreview { get; set; }
        internal string ShortcutHints { get; set; }
        private readonly Button[] candidateButtons = new Button[StrokeDictionary.PageSize];
        private readonly Button previousButton, nextButton;
        private readonly NeoButton gear = new NeoButton("settings") {Text = "", AccessibleName = "設定", AutoSize = false, TabStop = false,
            Size = new Size(32, 29)};
        private Font candidateFont;
        private int firstCandidateIndex;
        private Rectangle workArea;
        private Point dragOrigin, windowOrigin, dragScreenPoint;
        private Rectangle cachedMonitor, cachedWork, cachedUsableWork;
        private int workCheckedAt;
        private Point? manualPosition;
        private bool dragging;

        internal CandidatePopup(Action<int> select, Action<int> move, Action openSettings)
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            DoubleBuffered = true;
            StartPosition = FormStartPosition.Manual;
            Font = interfaceFont;
            ShortcutHints = "Space 翻頁  ·  Shift 中／英";
            label.Font = codeFont;
            label.Cursor = Cursors.SizeAll;
            label.MouseDown += delegate(object sender, MouseEventArgs e)
            {
                if (e.Button != MouseButtons.Left) return;
                dragging = true;
                dragOrigin = Cursor.Position;
                windowOrigin = Location;
                label.Capture = true;
            };
            label.MouseMove += delegate
            {
                if (!dragging) return;
                var cursor = Cursor.Position;
                if (!manualPosition.HasValue && cursor == dragOrigin) return;
                manualPosition = new Point(windowOrigin.X + cursor.X - dragOrigin.X, windowOrigin.Y + cursor.Y - dragOrigin.Y);
                dragScreenPoint = cursor;
                Reposition(WorkArea(IntPtr.Zero, Rectangle.Empty), Rectangle.Empty);
            };
            label.MouseUp += delegate { label.Capture = false; };
            label.MouseCaptureChanged += delegate { if (!label.Capture) dragging = false; };
            gear.Click += delegate { openSettings(); };
            for (int i = 0; i < candidateButtons.Length; i++)
            {
                int position = i;
                candidateButtons[i] = AddButton(delegate { select(firstCandidateIndex + position); });
            }
            previousButton = AddButton(delegate { move(-1); });
            nextButton = AddButton(delegate { move(1); });
            row.Paint += delegate(object sender, PaintEventArgs e)
            {
                if (palette == null) return;
                PaintUnavailableArrow(e.Graphics, previousButton);
                PaintUnavailableArrow(e.Graphics, nextButton);
            };
            Controls.AddRange(new Control[] {label, hints, row, gear});
        }

        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams
        {
            get { var parameters = base.CreateParams; parameters.ExStyle |= 0x08000000 | 0x80; return parameters; }
        }
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x0021) { m.Result = new IntPtr(3); return; }
            base.WndProc(ref m);
        }

        internal void Display(string query, string[] words, int start, int selected,
            bool previous, bool next, Rectangle work, Rectangle anchor, bool chinese, bool dark, int fontSize)
        {
            int currentPage = start / StrokeDictionary.PageSize + 1;
            string code = query.Length > 0
                ? (query.Length > 12 ? "…" + query.Substring(query.Length - 12) : query).ToUpperInvariant()
                : words.Length > 0 ? "聯想" : "";
            string mode = chinese ? "中" : "英";
            string page = currentPage + " / " + Math.Max(PageCount, currentPage + (next ? 1 : 0));
            string header = page + "    " + ShortcutHints;
            int separator = ShortcutHints.IndexOf('·');
            compactHints = page + "    " + (separator < 0 ? ShortcutHints : ShortcutHints.Substring(0, separator).TrimEnd());
            if (language != mode) { language = mode; Invalidate(); }
            if (label.Text != code)
            {
                label.Text = code;
                if (layoutDpi != 0 && label.Width != CodeWidth()) lastWorkWidth = 0;
            }
            currentHints = header;
            hints.Text = Width < Dip(360) ? compactHints : currentHints;
            hints.AccessibleDescription = header;
            var nextPalette = NeoPalette.Current(dark);
            if (!ReferenceEquals(nextPalette, palette))
            {
                palette = nextPalette;
                BackColor = palette.Surface;
                ForeColor = palette.Text;
                hints.ForeColor = palette.Muted;
                gear.Palette(palette.Surface, Color.Empty, palette.Base, palette.Text, palette.Text);
                Invalidate();
            }
            firstCandidateIndex = start;
            Font oldFont = null;
            bool resized = candidateFont == null || candidateFont.Size != fontSize;
            if (resized)
            {
                oldFont = candidateFont;
                candidateFont = new Font(interfaceFont.FontFamily, fontSize);
            }
            bool relayout = resized;
            for (int i = 0; i < candidateButtons.Length; i++)
            {
                var button = candidateButtons[i];
                string text = i < words.Length ? ((i + 1) % StrokeDictionary.PageSize) + "  " + words[i] : "";
                if (resized || button.Text != text)
                {
                    int width = text.Length == 0 ? 0 : TextRenderer.MeasureText(words[i], candidateFont).Width + 24;
                    relayout |= width != widths[i];
                    widths[i] = width;
                }
                UpdateButton(button, text, start + i == selected, i < words.Length, candidateFont);
            }
            UpdateButton(previousButton, "‹", false, previous, interfaceFont);
            UpdateButton(nextButton, "›", false, next, interfaceFont);
            row.Invalidate();
            if (oldFont != null) oldFont.Dispose();
            if (relayout) lastWorkWidth = 0;
            Reposition(work, anchor);
            if (!Visible) Show();
        }

        private int Dip(int value) { return (value * layoutDpi + 48) / 96; }
        private int CodeWidth()
        {
            return Math.Min(Dip(134), Math.Max(Dip(34), TextRenderer.MeasureText(label.Text, codeFont).Width + Dip(4)));
        }

        private void LayoutCandidates(int available)
        {
            lastWorkWidth = available;
            using (var graphics = CreateGraphics()) layoutDpi = (int)Math.Round(graphics.DpiX);
            int pad = Dip(8), gap = Dip(4), header = Dip(33);
            int baseline = Dip(CompactPreview ? 57 : 64), wide = Dip(CompactPreview ? 710 : 816), narrow = Dip(472);
            int requested = 2 * pad + Dip(CompactPreview ? 68 : 112) + 11 * gap;
            for (int i = 0; i < widths.Length; i++) requested += Math.Max(baseline, widths[i]);
            int columns = available >= Math.Max(wide, requested) ? 10 : 5;
            int rows = StrokeDictionary.PageSize / columns;
            int width = Math.Min(available, columns == 10 ? Math.Max(wide, requested) : narrow);
            if (columns == 5)
            {
                int needed = 0;
                for (int start = 0; start < widths.Length; start += columns)
                {
                    int line = 0;
                    for (int i = start; i < start + columns; i++) line += Math.Max(baseline, widths[i]);
                    needed = Math.Max(needed, line);
                }
                width = Math.Min(available, Math.Max(width, needed + 2 * pad + Dip(112) + columns * gap));
            }
            int itemHeight = Math.Max(Dip(36), candidateFont.Height + Dip(8));
            int contentWidth = Math.Max(1, width - 2 * pad);
            int contentHeight = itemHeight * rows + gap * (rows - 1);
            var size = new Size(width, 2 * pad + header - Dip(1) + contentHeight);
            if (ClientSize != size || (TopLevel && Region == null))
            {
                ClientSize = size;
                if (TopLevel) NeoPaint.ClipCorners(this, Dip(NeoPaint.Radius.Window));
            }
            label.SetBounds(Dip(46), Dip(2), CodeWidth(), Dip(30));
            hints.Text = width < Dip(360) ? compactHints : currentHints;
            int hintsX = label.Right + Dip(10);
            hints.SetBounds(hintsX, Dip(2), Math.Max(0, width - hintsX - Dip(41)), Dip(30));
            hints.Visible = width >= Dip(220);
            gear.SetBounds(width - Dip(36), Dip(3), Dip(29), Dip(28));
            row.SetBounds(pad, pad + header, contentWidth, contentHeight);
            int arrow = Math.Min(Dip(columns == 10 ? CompactPreview ? 34 : 56 : 112), contentWidth / 4);
            if (columns == 5)
                arrow = Math.Min(arrow, Math.Max(Dip(23), contentWidth - columns * (Dip(48) + gap)));
            int arrowSpace = columns == 10 ? 2 * arrow + gap : arrow;
            int cellsWidth = Math.Max(columns, contentWidth - arrowSpace - gap * columns);
            for (int start = 0; start < widths.Length; start += columns)
            {
                int preferredTotal = 0;
                for (int i = start; i < start + columns; i++)
                    preferredTotal += Math.Max(baseline, widths[i]);
                int minimum = Math.Min(Dip(32), cellsWidth / columns);
                int extra = cellsWidth - minimum * columns;
                int demand = preferredTotal - minimum * columns;
                int remaining = cellsWidth;
                int x = 0;
                for (int i = start; i < start + columns; i++)
                {
                    int preferred = Math.Max(baseline, widths[i]);
                    int itemWidth = preferredTotal <= cellsWidth
                        ? preferred + (cellsWidth - preferredTotal) / columns
                        : minimum + (preferred - minimum) * extra / demand;
                    if (i == start + columns - 1) itemWidth = remaining;
                    candidateButtons[i].SetBounds(x, start / columns * (itemHeight + gap), itemWidth, itemHeight);
                    remaining -= itemWidth;
                    x += itemWidth + gap;
                }
            }
            previousButton.SetBounds(Math.Max(0, contentWidth - arrowSpace), 0, arrow, itemHeight);
            nextButton.SetBounds(Math.Max(0, contentWidth - arrow), contentHeight - itemHeight, arrow, itemHeight);
        }

        internal Rectangle WorkArea(IntPtr target, Rectangle anchor)
        {
            Screen screen = manualPosition.HasValue ? Screen.FromPoint(dragScreenPoint) :
                anchor.IsEmpty ? Screen.FromHandle(target) : Screen.FromRectangle(anchor);
            Rectangle monitor = screen.Bounds, work = screen.WorkingArea;
            int now = Environment.TickCount;
            if (cachedMonitor == monitor && cachedWork == work && unchecked(now - workCheckedAt) < 1000)
                return cachedUsableWork;
            cachedMonitor = monitor;
            cachedWork = work;
            workCheckedAt = now;
            // Windows excludes fixed appbars from WorkingArea, while auto-hidden appbars can overlay it.
            for (uint edge = 0; edge < 4; edge++)
            {
                var appbar = new AppBarData {Size = (uint)Marshal.SizeOf(typeof(AppBarData)), Edge = edge,
                    Area = new PortableInput.Rect {left = monitor.Left, top = monitor.Top, right = monitor.Right, bottom = monitor.Bottom}};
                IntPtr window = SHAppBarMessage(0x0000000b, ref appbar);
                PortableInput.Rect bounds;
                if (window == IntPtr.Zero || !GetWindowRect(window, out bounds)) continue;
                int extent = edge == 0 || edge == 2 ? bounds.right - bounds.left : bounds.bottom - bounds.top;
                work = ReserveAutoHideEdge(work, monitor, edge, extent);
            }
            return cachedUsableWork = work;
        }

        internal static Rectangle ReserveAutoHideEdge(Rectangle work, Rectangle monitor, uint edge, int extent)
        {
            int strip = Math.Max(0, Math.Min(extent, (edge == 0 || edge == 2 ? monitor.Width : monitor.Height) / 3));
            switch (edge)
            {
                case 0: return Rectangle.FromLTRB(Math.Min(work.Right, Math.Max(work.Left, monitor.Left + strip)), work.Top, work.Right, work.Bottom);
                case 1: return Rectangle.FromLTRB(work.Left, Math.Min(work.Bottom, Math.Max(work.Top, monitor.Top + strip)), work.Right, work.Bottom);
                case 2: return Rectangle.FromLTRB(work.Left, work.Top, Math.Max(work.Left, Math.Min(work.Right, monitor.Right - strip)), work.Bottom);
                default: return Rectangle.FromLTRB(work.Left, work.Top, work.Right, Math.Max(work.Top, Math.Min(work.Bottom, monitor.Bottom - strip)));
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct AppBarData
        {
            internal uint Size;
            internal IntPtr Window;
            internal uint Callback, Edge;
            internal PortableInput.Rect Area;
            internal IntPtr Parameter;
        }

        [DllImport("shell32.dll")] private static extern IntPtr SHAppBarMessage(uint message, ref AppBarData data);
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr window, out PortableInput.Rect bounds);

        internal void Reposition(Rectangle work, Rectangle anchor)
        {
            if (work.Width <= 0 || work.Height <= 0) return;
            workArea = work;
            if (lastWorkWidth != workArea.Width && candidateFont != null) LayoutCandidates(workArea.Width);
            var nextLocation = Place(workArea, anchor, Size, manualPosition);
            if (Location != nextLocation) Location = nextLocation;
        }

        internal void ResetPosition()
        {
            dragging = false;
            label.Capture = false;
            manualPosition = null;
        }

        internal static Rectangle NativeCaret(PortableInput.GuiThreadInfo info)
        {
            var origin = new Point(info.caretRect.left, info.caretRect.top);
            int height = info.caretRect.bottom - info.caretRect.top;
            return info.caret != IntPtr.Zero && height > 0 && ClientToScreen(info.caret, ref origin)
                ? new Rectangle(origin, new Size(1, height)) : Rectangle.Empty;
        }

        internal static Rectangle FieldBounds(AutomationElement element)
        {
            var field = element.Current.BoundingRectangle;
            return field.IsEmpty || double.IsInfinity(field.Right) || double.IsInfinity(field.Bottom) ||
                double.IsNaN(field.Left) || double.IsNaN(field.Top) || field.Width <= 0 || field.Height <= 0
                ? Rectangle.Empty : Rectangle.FromLTRB((int)field.Left, (int)field.Top, (int)field.Right, (int)field.Bottom);
        }

        internal static Point Place(Rectangle work, Rectangle anchor, Size window, Point? manual)
        {
            var point = new Point(work.Left + 18, work.Bottom - window.Height - 18);
            if (!manual.HasValue && !anchor.IsEmpty && anchor.IntersectsWith(work))
            {
                int below = anchor.Bottom + 6;
                int above = anchor.Top - window.Height - 6;
                point = new Point(anchor.Left, below + window.Height > work.Bottom && above >= work.Top ? above : below);
            }
            if (manual.HasValue) point = manual.Value;
            return new Point(Math.Max(work.Left, Math.Min(point.X, work.Right - window.Width)),
                Math.Max(work.Top, Math.Min(point.Y, work.Bottom - window.Height)));
        }

        private Button AddButton(Action action)
        {
            var button = new NeoCandidateTile {DigitFont = keyFont, AutoSize = false, TabStop = false, Visible = false,
                AutoEllipsis = true, FlatStyle = FlatStyle.Flat, UseVisualStyleBackColor = false};
            button.Click += delegate { action(); };
            row.Controls.Add(button);
            return button;
        }

        private void UpdateButton(Button button, string text, bool active, bool visible, Font textFont)
        {
            // A page change used to discard the old control and cancel its pending mouse click.
            if (button.Capture) button.Capture = false;
            var tile = (NeoCandidateTile)button;
            Color back = active ? palette.Selection : palette.Surface;
            Color fore = active ? palette.OnSelection : palette.Text;
            if (!ReferenceEquals(button.Font, textFont)) button.Font = textFont;
            if (button.Text != text) button.Text = text;
            if (!ReferenceEquals(tile.Colors, palette))
            {
                tile.Colors = palette;
                button.Invalidate();
            }
            if (button.BackColor != back) button.BackColor = back;
            if (button.ForeColor != fore) button.ForeColor = fore;
            button.Visible = visible;
        }

        private void PaintUnavailableArrow(Graphics graphics, Button button)
        {
            if (button.Visible || button.Width < 2) return;
            NeoPaint.Card(graphics, Rectangle.Inflate(button.Bounds, -1, -1), Dip(NeoPaint.Radius.Candidate), palette.Base, palette.Divider);
            NeoPaint.Arrow(graphics, button.Bounds, button.Text == "‹", palette.Muted);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            if (palette == null || TopLevel || Parent == null) base.OnPaintBackground(e);
            else e.Graphics.Clear(Parent.BackColor);
            if (palette != null && layoutDpi > 0)
                NeoPaint.Card(e.Graphics, ClientRectangle, Dip(NeoPaint.Radius.Window), palette.Surface, palette.Border);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (palette == null || layoutDpi == 0) return;
            var g = e.Graphics;
            var badge = new Rectangle(Dip(8), Dip(7), Dip(28), Dip(21));
            NeoPaint.Card(g, badge, Dip(NeoPaint.Radius.Badge), palette.Base, palette.Divider);
            TextRenderer.DrawText(g, language ?? "", keyFont, badge, palette.Accent,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            using (var pen = new Pen(palette.Divider))
                g.DrawLine(pen, Dip(8), Dip(34), Width - Dip(8), Dip(34));
        }

        [DllImport("user32.dll")] private static extern bool ClientToScreen(IntPtr hwnd, ref Point point);

        protected override void Dispose(bool disposing)
        {
            if (disposing && Region != null) NeoPaint.ClipCorners(this, 0);
            base.Dispose(disposing);
            if (!disposing) return;
            if (candidateFont != null) candidateFont.Dispose();
            interfaceFont.Dispose();
            keyFont.Dispose();
            codeFont.Dispose();
        }
    }
}
