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
#if NEO_FIELD_DIAGNOSTICS
        private RuntimeDiagnostics diagnostics;
#endif
        private readonly NeoSession session;
        private readonly Control dispatcher = new Control();
        private readonly NotifyIcon tray;
        private readonly NeoMenuStrip menu;
        private readonly NeoTrayHeader trayState;
        private readonly ToolStripMenuItem trayToggle, trayLanguage, trayCompose;
        private readonly Bitmap[] trayImages = new Bitmap[3];
        private readonly Icon[] trayIcons;
        private NeoPalette trayPalette;
        private int trayIconState = -1;
        private readonly CandidatePopup popup;
        private SmartCompose compose;
        private bool composing;
        private IntPtr resumeWindow, resumeFocus;
        private bool composePreferred, composeIntent, qPressed;
        private int qEpoch, qFocusVersion, composeSourceEpoch = -1;
        private const int FocusPollMilliseconds = 180;
        internal const int IdleFocusPollMilliseconds = 6 * FocusPollMilliseconds;
        private readonly Timer timer = new Timer {Interval = FocusPollMilliseconds};
        private readonly HookProc callback;
        private readonly AutomationFocusChangedEventHandler focusChanged;
        private readonly ShiftTap shift = new ShiftTap();
        private readonly Dictionary<Keys, DismissalPress> dismissalPresses = new Dictionary<Keys, DismissalPress>();
        private readonly byte[] punctuationKeyState = new byte[256];
        private readonly char[] punctuationBuffer = new char[8];
        private IntPtr hook, targetWindow, targetFocus;
        private Rectangle fieldBounds;
        private int[] elementId;
        private string query = "", lastCommit = "";
        private string[] predictions = Array.Empty<string>();
        private readonly List<string> committedTerms = new List<string>(6);
        private List<string> candidates = new List<string>();
        private int selected, epoch;
        private int shortcutId, composeShortcutId;
        private Keys registeredDirect, registeredCompose;
        private bool hotkey { get { return shortcutId != 0; } }
        private bool watchingFocus, disposed, followSession, settingsOpen;
        private bool chinese = true;
        private int queuedKeys, queuedStrokes, focusCheckQueued;
        private bool afterHostDigit;

        private sealed class DismissalPress
        {
            internal bool Dismissed;
        }
        private int focusVersion;
        private int lastFocusCheckTick, lastCheckedFocusVersion;
        private RejectedFocusPoll rejectedFocusPoll;
        private bool triedRejectedFocusSubscription;

        internal struct RejectedFocusPoll
        {
            private IntPtr active, focus;
            private uint thread, process;
            private int version, tick;

            internal RejectedFocusPoll(IntPtr active, IntPtr focus, uint thread, uint process, int version, int tick)
            {
                this.active = active;
                this.focus = focus;
                this.thread = thread;
                this.process = process;
                this.version = version;
                this.tick = tick;
            }

            internal bool ShouldWait(IntPtr active, IntPtr focus, uint thread, uint process, int version, int now)
            {
                return this.focus != IntPtr.Zero && this.focus == focus && this.active == active &&
                    this.thread == thread && this.process == process && this.version == version &&
                    unchecked((uint)(now - tick)) < IdleFocusPollMilliseconds;
            }
        }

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
            trayCompose = new ToolStripMenuItem("Smart Compose…", null, delegate
            {
                // Wait for the tray menu to close before asking Windows to activate the tool window.
                Post(ComposeCommand);
            }) {Tag = "keyboard"};
            menu.Items.AddRange(new ToolStripItem[] {trayState, new ToolStripSeparator(), trayToggle, trayLanguage, trayCompose,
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
            tray.MouseClick += delegate(object sender, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left && !composing) Post(ComposeCommand);
            };
            CreateHandle(new CreateParams());
            RegisterShortcuts(session.Preferences.Hotkey, Keys.None);
            RegisterShortcuts(registeredDirect, session.Preferences.ComposeHotkey);
            UpdateTray();
            timer.Tick += delegate { CheckFocus(timerTick: true); };
        }

#if NEO_FIELD_DIAGNOSTICS
        internal void StartDiagnostics()
        {
            try
            {
                diagnostics = new RuntimeDiagnostics(session, () => trayIconState == 0 ? "Chinese" :
                    trayIconState == 1 ? "English" : "Paused", () => popup.WorkCacheEntries);
                var entry = new ToolStripMenuItem("診斷記錄");
                entry.DropDownItems.Add(new ToolStripMenuItem("停止監測", null, delegate { diagnostics.Stop(); }));
                var host = new ToolStripMenuItem("手動標記宿主分類");
                string[] names = {"未分類", "瀏覽器", "辦公室應用程式", "編輯器", "通訊", "遊戲", "其他"};
                foreach (RuntimeDiagnostics.HostCategory category in Enum.GetValues(typeof(RuntimeDiagnostics.HostCategory)))
                {
                    var item = new ToolStripMenuItem(names[(int)category]) {Checked = (int)category == 0};
                    item.Click += delegate
                    {
                        foreach (ToolStripMenuItem other in host.DropDownItems) other.Checked = false;
                        item.Checked = true;
                        diagnostics.SetHost(category);
                    };
                    host.DropDownItems.Add(item);
                }
                entry.DropDownItems.Add(host);
                menu.Items.Insert(menu.Items.Count - 1, entry);
                diagnostics.Stopped += delegate
                {
                    entry.Text = "診斷監測已停止";
                    entry.Enabled = false;
                };
                if (!diagnostics.Start()) ShowDiagnosticsUnavailable();
            }
            catch (System.IO.IOException) { ShowDiagnosticsUnavailable(); }
            catch (UnauthorizedAccessException) { ShowDiagnosticsUnavailable(); }
        }

        private void ShowDiagnosticsUnavailable()
        {
            tray.ShowBalloonTip(3500, "Neo Diagnostics",
                "診斷記錄未能啟動，請核對工作區及其他診斷執行個體。", ToolTipIcon.Warning);
        }
#endif

        protected override void WndProc(ref Message message)
        {
            int id = message.Msg == WmHotkey ? message.WParam.ToInt32() : 0;
            if (message.Msg == WmHotkey && id != 0 && (id == shortcutId || id == composeShortcutId))
            {
                Keys binding = id == shortcutId ? registeredDirect : registeredCompose;
                long packed = message.LParam.ToInt64();
                if ((packed >> 16 & 0xffff) != (int)(binding & Keys.KeyCode) ||
                    (packed & 7) != ShortcutModifiers(binding)) return;
                if (settingsOpen)
                {
                    var capture = Control.FromHandle(GetFocus()) as NeoHotkeyCapture;
                    if (capture != null) capture.AcceptKey(binding);
                }
                else if (id == composeShortcutId) ComposeCommand();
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
            trayCompose.ShortcutKeyDisplayString = composeShortcutId == 0 ? "" : session.Preferences.ComposeHotkeyLabel;
            if (composing) hint = "Neo · Smart Compose";
            else if (enabled && !bound && composeShortcutId != 0)
                hint = "Neo · " + status + " · Compose " + session.Preferences.ComposeHotkeyLabel;
            if (tray.Text != hint) tray.Text = hint;
        }

        private void SwitchLanguage()
        {
            if (settingsOpen || (!followSession && hook == IntPtr.Zero)) return;
            chinese = !chinese;
            afterHostDigit = false;
            rejectedFocusPoll = default(RejectedFocusPoll);
            ClearComposition();
            UpdateTray();
            if (followSession && hook == IntPtr.Zero) QueueFocusCheck();
        }

        private void Toggle()
        {
            if (settingsOpen) return;
            if (composing) { compose.EndSession(); return; }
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

        private void Arm(bool showNotice = true, bool timerTick = false)
        {
            if (composing || disposed) return;
            GuiThreadInfo info;
            uint process = 0;
            uint thread = ReadFocus(out info) ? GetWindowThreadProcessId(info.hwndFocus, out process) : 0;
            bool nativeTarget = thread != 0 && process != GetCurrentProcessId();
#if NEO_FIELD_DIAGNOSTICS
            if (!nativeTarget) RuntimeDiagnostics.Count(RuntimeDiagnostics.Counter.NativeArmRejected);
#endif
            int version = Volatile.Read(ref focusVersion);
            // Delay only timer retries for an unchanged, previously rejected English target.
            // Every actual arm attempt obtains the current UIA element and validates it.
            if (nativeTarget && timerTick && followSession && !chinese && watchingFocus &&
                rejectedFocusPoll.ShouldWait(info.hwndActive, info.hwndFocus, thread, process, version, Environment.TickCount))
                return;
            rejectedFocusPoll = default(RejectedFocusPoll);

            int[] focused = null;
            bool canOpenCompose = false, nativeComposeIntent = false;
            var result = nativeTarget ? ProbeEditable(out focused, element =>
            {
                RememberFieldBounds(element);
                canOpenCompose = IsComposeTextIntent(element, process, info.hwndFocus, out nativeComposeIntent);
            }) : EditableResult.FocusUnavailable;
            if (result != EditableResult.Allowed)
            {
                if (followSession && !chinese && IsStableEditableRejection(result))
                {
                    if (!watchingFocus && !triedRejectedFocusSubscription)
                    {
                        triedRejectedFocusSubscription = true;
                        // Observe logical focus moves even when both elements share a native HWND.
                        // Wait for a fresh rejection after subscription before deferring any retries.
                        try { WatchFocus(); }
                        catch (ElementNotAvailableException) { }
                        catch (InvalidOperationException) { }
                        catch (COMException) { }
                    }
                    else if (watchingFocus && Volatile.Read(ref focusVersion) == version)
                    {
                        rejectedFocusPoll = new RejectedFocusPoll(
                            info.hwndActive, info.hwndFocus, thread, process, version, Environment.TickCount);
                    }
                }
                if (showNotice && !followSession)
                    tray.ShowBalloonTip(2200, "Neo", "此欄位無法啟用直接輸入。可從系統匣開啟 Smart Compose。", ToolTipIcon.Info);
                return;
            }
            targetWindow = info.hwndActive;
            targetFocus = info.hwndFocus;
            elementId = focused;
            composeIntent = canOpenCompose;
            composePreferred = nativeComposeIntent && session.Preferences.ComposeApplications.Length != 0 &&
                session.Preferences.PrefersCompose(ProcessImage(process));
            try
            {
                WatchFocus();
                hook = SetWindowsHookEx(WhKeyboardLl, callback, GetModuleHandle(null), 0);
#if NEO_FIELD_DIAGNOSTICS
                RuntimeDiagnostics.Count(hook == IntPtr.Zero ? RuntimeDiagnostics.Counter.HookAttachFailures :
                    RuntimeDiagnostics.Counter.HookAttaches);
#endif
                if (hook != IntPtr.Zero && ValidateTarget())
                {
                    lastCheckedFocusVersion = version;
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

        private void WatchFocus()
        {
            if (watchingFocus) return;
            Automation.AddAutomationFocusChangedEventHandler(focusChanged);
            watchingFocus = true;
        }

        private int ExistingShortcut(Keys key)
        {
            if (key == Keys.None) return 0;
            if (key == registeredDirect) return shortcutId;
            return key == registeredCompose ? composeShortcutId : 0;
        }

        private int AddShortcut(Keys key, int reserved)
        {
            int id = 1;
            while (id == shortcutId || id == composeShortcutId || id == reserved) id++;
            return RegisterHotKey(Handle, id, ModNoRepeat | ShortcutModifiers(key), (uint)(key & Keys.KeyCode)) ? id : 0;
        }

        private static uint ShortcutModifiers(Keys key)
        {
            return ((key & Keys.Control) != 0 ? ModControl : 0) |
                ((key & Keys.Alt) != 0 ? ModAlt : 0) |
                ((key & Keys.Shift) != 0 ? ModShift : 0);
        }

        private bool RegisterShortcuts(Keys direct, Keys composition)
        {
            if (direct != Keys.None && direct == composition) return false;
            int directId = ExistingShortcut(direct);
            int composeId = ExistingShortcut(composition);
            bool newDirect = directId == 0 && direct != Keys.None;
            if (newDirect && (directId = AddShortcut(direct, composeId)) == 0) return false;
            if (composeId == 0 && composition != Keys.None && (composeId = AddShortcut(composition, directId)) == 0)
            {
                if (newDirect) UnregisterHotKey(Handle, directId);
                return false;
            }
            if (shortcutId != 0 && shortcutId != directId && shortcutId != composeId) UnregisterHotKey(Handle, shortcutId);
            if (composeShortcutId != 0 && composeShortcutId != directId && composeShortcutId != composeId)
                UnregisterHotKey(Handle, composeShortcutId);
            shortcutId = directId;
            composeShortcutId = composeId;
            registeredDirect = direct;
            registeredCompose = composition;
            return true;
        }

        private bool ApplyShortcutSettings(Keys direct, Keys composition)
        {
            // An unchanged shortcut unavailable at startup must not prevent editing the other one.
            if (direct == session.Preferences.Hotkey && shortcutId == 0) direct = Keys.None;
            if (composition == session.Preferences.ComposeHotkey && composeShortcutId == 0) composition = Keys.None;
            return RegisterShortcuts(direct, composition);
        }

        private void ComposeCommand()
        {
            if (settingsOpen || disposed) return;
            if (composing) { compose.Confirm(); return; }
            OpenCompose("");
        }

        private void OpenCompose(string draft, string strokes = "", bool bindSubmission = false)
        {
            if (compose == null)
            {
                compose = new SmartCompose(session);
                compose.Finished += ResumeAfterCompose;
            }
            var workArea = Screen.FromHandle(GetForegroundWindow()).WorkingArea;
            resumeWindow = targetWindow;
            resumeFocus = targetFocus;
            var originalId = elementId;
            composeSourceEpoch = bindSubmission ? epoch : -1;
            var window = targetWindow;
            var field = targetFocus;
            Func<string, bool> submit = bindSubmission && NativeComposeTarget.IsWritable(field) ?
                new Func<string, bool>(text => SubmitCompose(window, field, originalId, text)) : null;
            composing = true;
            timer.Stop();
            ReleaseTarget();
            UpdateTray();
            compose.Open(workArea, draft, strokes, submit);
        }

        private static bool SubmitCompose(IntPtr window, IntPtr field, int[] originalId, string text)
        {
            GuiThreadInfo info;
            int[] currentId;
            if (!ReadFocus(out info) || info.hwndActive != window || info.hwndFocus != field ||
                !ReadEditable(out currentId) || originalId == null || !originalId.SequenceEqual(currentId))
                return false;
            return NativeComposeTarget.TryInsert(field, text, () =>
                ReadFocus(out info) && info.hwndActive == window && info.hwndFocus == field);
        }

        private void ResumeAfterCompose()
        {
            composing = false;
            composeSourceEpoch = -1;
            var window = resumeWindow;
            var focus = resumeFocus;
            resumeWindow = resumeFocus = IntPtr.Zero;
            if (disposed) return;
            UpdateTray();
            if (compose.HasRetainedDraft)
                tray.ShowBalloonTip(3600, "Neo", "請檢查原欄是否已收到文字。再次開啟 Smart Compose 可取回草稿。", ToolTipIcon.Info);
            // Let Windows restore foreground focus when the temporary tool window hides.
            // In one-field mode, only re-arm the previously bound field after fresh validation.
            if (followSession) timer.Start();
            else if (window != IntPtr.Zero)
                Post(delegate
                {
                    GuiThreadInfo info;
                    if (!composing && !settingsOpen && !followSession && hook == IntPtr.Zero &&
                        ReadFocus(out info) && info.hwndActive == window && info.hwndFocus == focus) Arm(false);
                });
        }

        private void OpenSettings()
        {
            if (settingsOpen || composing) return;
            settingsOpen = true;
            bool resumeFollowing = followSession;
            bool resumeField = hook != IntPtr.Zero;
            bool wasAuto = session.Preferences.AutoActivate;
            timer.Stop();
            ReleaseTarget();
            Post(delegate
            {
                try { session.OpenSettings(null, ApplyShortcutSettings); }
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
            return ProbeEditable(out id, readGeometry) == EditableResult.Allowed;
        }

        private static EditableResult ProbeEditable(out int[] id, Action<AutomationElement> readGeometry)
        {
#if NEO_FIELD_DIAGNOSTICS
            long started = RuntimeDiagnostics.MeasureStart();
#endif
            var result = ReadEditableResult(out id, GetFocusedElement, readGeometry);
#if NEO_FIELD_DIAGNOSTICS
            RuntimeDiagnostics.UiaFinished(started, result);
#endif
            return result;
        }

        private static AutomationElement GetFocusedElement() { return AutomationElement.FocusedElement; }

        internal enum EditableResult
        {
            Allowed, FocusUnavailable, Password, PasswordUnknown, DisabledOrUnknown,
            ReadOnlyOrUnknown, PatternUnavailable, RuntimeIdUnavailable
        }

        internal static bool IsStableEditableRejection(EditableResult result)
        {
            return result == EditableResult.PasswordUnknown || result == EditableResult.ReadOnlyOrUnknown ||
                result == EditableResult.PatternUnavailable;
        }

        internal static EditableResult ReadEditableResult(out int[] id, Func<AutomationElement> getFocusedElement,
            Action<AutomationElement> readGeometry = null)
        {
            id = null;
            int[] runtimeId;
            try
            {
                var element = getFocusedElement();
                if (element == null) return EditableResult.FocusUnavailable;
                var password = element.GetCurrentPropertyValue(AutomationElement.IsPasswordProperty, true);
                if (Equals(password, true)) return EditableResult.Password;
                if (!Equals(password, false)) return EditableResult.PasswordUnknown;
                if (!Equals(element.GetCurrentPropertyValue(AutomationElement.IsEnabledProperty, true), true))
                    return EditableResult.DisabledOrUnknown;
                object pattern;
                if (element.TryGetCurrentPattern(ValuePattern.Pattern, out pattern))
                {
                    if (((ValuePattern)pattern).Current.IsReadOnly) return EditableResult.ReadOnlyOrUnknown;
                }
                else if (element.TryGetCurrentPattern(TextPattern.Pattern, out pattern))
                {
                    if (!Equals(((TextPattern)pattern).DocumentRange.GetAttributeValue(TextPattern.IsReadOnlyAttribute), false))
                        return EditableResult.ReadOnlyOrUnknown;
                }
                else return EditableResult.PatternUnavailable;
                runtimeId = element.GetRuntimeId();
                if (runtimeId == null || runtimeId.Length == 0) return EditableResult.RuntimeIdUnavailable;
                if (readGeometry != null) readGeometry(element);
            }
            catch (ElementNotAvailableException) { return EditableResult.FocusUnavailable; }
            catch (InvalidOperationException) { return EditableResult.FocusUnavailable; }
            catch (COMException) { return EditableResult.FocusUnavailable; }
            id = runtimeId;
            return EditableResult.Allowed;
        }

        private static bool IsComposeTextIntent(AutomationElement element, uint process, IntPtr field,
            out bool nativeText)
        {
            var current = element.Current;
            return IsComposeTextIntent(current.ProcessId == process, current.HasKeyboardFocus,
                current.ControlType == ControlType.Edit || current.ControlType == ControlType.Document,
                current.NativeWindowHandle, unchecked((int)field.ToInt64()), out nativeText);
        }

        internal static bool IsComposeTextIntent(bool sameProcess, bool keyboardFocus, bool textControl,
            int elementWindow, int focusedWindow, out bool nativeText)
        {
            bool focusedText = sameProcess && keyboardFocus && textControl && focusedWindow != 0;
            nativeText = focusedText && elementWindow == focusedWindow;
            // Virtual Edit/Document controls can open Neo's own editor. Their host HWND is
            // only a focus anchor and must never stand in for the editable control on submit.
            return focusedText && (nativeText || elementWindow == 0);
        }

        private static string ProcessImage(uint process)
        {
            try
            {
                using (var application = System.Diagnostics.Process.GetProcessById((int)process))
                    return application.ProcessName + ".exe";
            }
            catch (ArgumentException) { return ""; }
            catch (InvalidOperationException) { return ""; }
            catch (System.ComponentModel.Win32Exception) { return ""; }
        }

        private bool ValidateComposeIntent(out bool nativeText)
        {
            nativeText = false;
            uint process;
            if (GetWindowThreadProcessId(targetFocus, out process) == 0) return false;
            bool canOpen = false, nativeIntent = false;
            bool valid = ValidateTarget(element =>
                canOpen = IsComposeTextIntent(element, process, targetFocus, out nativeIntent));
            nativeText = valid && nativeIntent;
            return valid && canOpen;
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
            bool allowed = SameNativeFocus() && ReadEditable(out current, readGeometry) &&
                elementId.SequenceEqual(current) && SameNativeFocus() && Volatile.Read(ref focusVersion) == version;
#if NEO_FIELD_DIAGNOSTICS
            RuntimeDiagnostics.Count(RuntimeDiagnostics.Counter.FocusChecks);
            if (!allowed) RuntimeDiagnostics.Count(RuntimeDiagnostics.Counter.FocusRejected);
#endif
            return allowed;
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

        private void CheckFocus(bool timerTick = false)
        {
            if (settingsOpen || composing) return;
            GuiThreadInfo info;
            if (hook != IntPtr.Zero && ReadFocus(out info))
            {
                int version = Volatile.Read(ref focusVersion);
                // Only English mode in a stable, verified field with no popup uses the slower UIA fallback.
                // Focus events, input and changed native focus continue to take the immediate path.
                if (timerTick && !chinese && !popup.Visible && targetWindow == info.hwndActive && targetFocus == info.hwndFocus &&
                    version == lastCheckedFocusVersion &&
                    unchecked((uint)(Environment.TickCount - lastFocusCheckTick)) < IdleFocusPollMilliseconds)
                    return;

                var caret = CandidatePopup.NativeCaret(info);
                if (ValidateTarget(caret.IsEmpty ? (Action<AutomationElement>)RememberFieldBounds : null))
                {
                    lastCheckedFocusVersion = version;
                    lastFocusCheckTick = Environment.TickCount;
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
            if (followSession && hook == IntPtr.Zero) Arm(false, timerTick);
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
#if NEO_FIELD_DIAGNOSTICS
            RuntimeDiagnostics.Count(RuntimeDiagnostics.Counter.HookCallbacks);
#endif
            var key = (Keys)Marshal.ReadInt32(data);
            if (!down) dismissalPresses.Remove(key);
            if (key == Keys.Q && qPressed)
            {
                if (!down)
                {
                    qPressed = false;
                    if (qEpoch == epoch && qFocusVersion == Volatile.Read(ref focusVersion) && SameNativeFocus() &&
                        !IsDown(Keys.ShiftKey) && !IsDown(Keys.ControlKey) && !IsDown(Keys.Menu) &&
                        !IsDown(Keys.LWin) && !IsDown(Keys.RWin))
                    {
                        int openingEpoch = epoch;
                        Post(delegate
                        {
                            bool nativeText;
                            if (epoch == openingEpoch && chinese && ValidateComposeIntent(out nativeText))
                                OpenCompose("", query, bindSubmission: nativeText);
                        });
                    }
                }
                return new IntPtr(1);
            }
            if (!SameNativeFocus())
            {
                QueueFocusCheck();
#if NEO_RUNTIME_DIAGNOSTICS
                if (Marshal.ReadIntPtr(data, 16) == new IntPtr(RuntimeDiagnosticCookie)) return new IntPtr(1);
#endif
                return CallNextHookEx(hook, code, message, data);
            }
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
            if (!down || !chinese || IsModifierKey(key))
                return CallNextHookEx(hook, code, message, data);

            var preferences = session.Preferences;
            if (kind == WmKeyDown && CanStartComposeWithQ(key, !modified && !shiftDown, chinese,
                composeIntent && lastCheckedFocusVersion == Volatile.Read(ref focusVersion), preferences) &&
                !IsDown(Keys.Q))
            {
                qPressed = true;
                qEpoch = epoch;
                qFocusVersion = lastCheckedFocusVersion;
                return new IntPtr(1);
            }
            DismissalPress press;
            dismissalPresses.TryGetValue(key, out press);
            if (press != null && press.Dismissed) return new IntPtr(1);
            bool handled = kind == WmKeyDown && !modified && !shiftDown &&
                (HandledKey(key, query.Length > 0, candidates.Count > 0, preferences, queuedStrokes > 0) ||
                 queuedKeys > 0 && (IsHostDigit(key) || key == Keys.Back || key == Keys.Escape));
            char punctuation = kind == WmKeyDown && !modified && !handled ?
                ReadPunctuation(key, Marshal.ReadInt32(data, 4), shiftDown) : '\0';
            if (!handled && punctuation == '\0')
            {
                bool digit = !modified && !shiftDown && IsHostDigit(key);
                if (queuedKeys == 0) afterHostDigit = digit;
                if (query.Length > 0 || lastCommit.Length > 0 || queuedKeys > 0)
                    Post(delegate {
                        if (currentEpoch != epoch || hook == IntPtr.Zero) return;
                        ClearComposition();
                        afterHostDigit = digit;
                    });
                return CallNextHookEx(hook, code, message, data);
            }

            bool newPress = handled && press == null && (key == Keys.Back || key == Keys.Escape ||
                key == preferences.KeyFor(InputAction.Erase) || key == preferences.KeyFor(InputAction.Cancel));
            if (newPress) dismissalPresses[key] = press = new DismissalPress();
            bool stroke = handled && preferences.StrokeFor(key) != '\0';
            queuedKeys++;
            if (stroke) queuedStrokes++;
#if NEO_FIELD_DIAGNOSTICS
            long started = RuntimeDiagnostics.MeasureStart();
#endif
            if (!Post(delegate
            {
                if (currentEpoch != epoch || hook == IntPtr.Zero)
                {
                    if (composing && currentEpoch == composeSourceEpoch)
                    {
                        compose.AcceptQueuedStroke(stroke ? preferences.StrokeFor(key) : '\0');
                        return;
                    }
#if NEO_FIELD_DIAGNOSTICS
                    RuntimeDiagnostics.InputAnomaly(RuntimeDiagnostics.Counter.StaleActions);
#endif
                    return;
                }
                queuedKeys--;
                if (stroke) queuedStrokes--;
                ApplyQueuedKey(key, punctuation, press);
#if NEO_FIELD_DIAGNOSTICS
                RuntimeDiagnostics.InputFinished(started);
#endif
            }))
            {
#if NEO_FIELD_DIAGNOSTICS
                RuntimeDiagnostics.InputAnomaly(RuntimeDiagnostics.Counter.QueueFailures);
#endif
                queuedKeys--;
                if (stroke) queuedStrokes--;
                if (newPress) dismissalPresses.Remove(key);
                return CallNextHookEx(hook, code, message, data);
            }
#if NEO_RUNTIME_DIAGNOSTICS
            if (Marshal.ReadIntPtr(data, 16) == new IntPtr(RuntimeDiagnosticCookie)) RuntimeDiagnosticHandled++;
#endif
            return new IntPtr(1);
        }

        internal static bool CanStartComposeWithQ(Keys key, bool unmodified, bool chinese, bool verifiedText, NeoPreferences preferences)
        {
            return key == Keys.Q && unmodified && chinese && verifiedText && preferences.UsesComposeQuickKey;
        }

        private static bool IsDown(Keys key) { return GetAsyncKeyState((int)key) < 0; }

        private static bool IsModifierKey(Keys key)
        {
            return key == Keys.ShiftKey || key == Keys.ControlKey || key == Keys.Menu ||
                key >= Keys.LShiftKey && key <= Keys.RMenu || key == Keys.LWin || key == Keys.RWin;
        }

        private char ReadPunctuation(Keys key, int scan, bool shifted)
        {
            if (!(key >= Keys.OemSemicolon && key <= Keys.Oemtilde ||
                  key >= Keys.OemOpenBrackets && key <= Keys.OemBackslash ||
                  key == Keys.Decimal || key == Keys.Divide || shifted && IsDigit(key))) return '\0';

            uint process;
            uint thread = GetWindowThreadProcessId(targetFocus, out process);
            if (thread == 0) return '\0';
            punctuationKeyState[(int)Keys.ShiftKey] = shifted ? (byte)0x80 : (byte)0;
            punctuationKeyState[(int)Keys.NumLock] = 1;
            // Read the host layout without changing its dead-key state (Windows 10 1607+).
            int count = ToUnicodeEx((uint)key, (uint)scan, punctuationKeyState, punctuationBuffer,
                punctuationBuffer.Length, 4, GetKeyboardLayout(thread));
            char value = punctuationBuffer[0];
            return count == 1 && (char.IsPunctuation(value) || value == '<' || value == '>') ? value : '\0';
        }

        internal static char TranslatePunctuation(char value, bool enabled, bool numeric)
        {
            if (!enabled || numeric && value == '.') return value;
            switch (value)
            {
                case '.': return '。';
                case ',': return '，';
                case '?': return '？';
                case '!': return '！';
                case ':': return '：';
                case ';': return '；';
                case '(': return '（';
                case ')': return '）';
                case '[': return '「';
                case ']': return '」';
                case '{': return '『';
                case '}': return '』';
                case '\\': return '、';
                case '<': return '《';
                case '>': return '》';
                default: return value;
            }
        }

        private static bool DismissesPrediction(Keys key, NeoPreferences preferences)
        {
            return key == Keys.Back || key == Keys.Escape ||
                key == preferences.KeyFor(InputAction.Erase) || key == preferences.KeyFor(InputAction.Cancel);
        }

        internal static bool HandledKey(Keys key, bool composing, bool hasCandidates, NeoPreferences preferences,
            bool strokePending = false)
        {
            if (preferences.StrokeFor(key) != '\0') return true;
            if (strokePending && IsDigit(key)) return true;
            if (!composing && !hasCandidates && !strokePending) return false;
            if (!composing && hasCandidates && DismissesPrediction(key, preferences)) return true;
            if (key == preferences.KeyFor(InputAction.Cancel)) return true;
            if (key == preferences.KeyFor(InputAction.Erase)) return composing || strokePending;
            return (hasCandidates || strokePending) && (IsDigit(key) || preferences.Commits(key) ||
                preferences.PageDirection(key) != 0 || key == Keys.Up || key == Keys.Down);
        }

        private static bool IsDigit(Keys key) { return key >= Keys.D0 && key <= Keys.D9; }

        private static bool IsHostDigit(Keys key)
        {
            return IsDigit(key) || key >= Keys.NumPad0 && key <= Keys.NumPad9;
        }

        private void ApplyQueuedKey(Keys key, char punctuation, DismissalPress press)
        {
            if (!chinese || press != null && press.Dismissed) return;
            var preferences = session.Preferences;
            bool prediction = query.Length == 0 && candidates.Count > 0;
            bool dismissPrediction = prediction && punctuation == '\0' && DismissesPrediction(key, preferences);
            if (punctuation == '\0' && !dismissPrediction && candidates.Count > 0 &&
                preferences.StrokeFor(key) == '\0' && (IsDigit(key) || preferences.Commits(key)))
            {
                // Commit performs the fresh editable-element and native-focus checks before sending.
                ApplyKey(key);
                return;
            }
            if (!ValidateTarget()) { CheckFocus(); return; }
            char firstStroke = preferences.StrokeFor(key);
            bool nativeText;
            if (composePreferred && query.Length == 0 && firstStroke != '\0' &&
                (compose == null || !compose.HasRetainedDraft) &&
                ValidateComposeIntent(out nativeText) && nativeText)
            {
                OpenCompose("", firstStroke.ToString(), bindSubmission: true);
                return;
            }
            bool numeric = query.Length == 0 && afterHostDigit;
            afterHostDigit = false;
            if (punctuation != '\0')
            {
                ClearComposition();
                char value = key == Keys.Decimal ? punctuation :
                    TranslatePunctuation(punctuation, preferences.ChinesePunctuation, numeric);
                SendText(value.ToString());
                return;
            }
            if (dismissPrediction || key == preferences.KeyFor(InputAction.Cancel) && query.Length > 0)
            {
                if (press != null) press.Dismissed = true;
                ClearComposition();
                return;
            }
            if (HandledKey(key, query.Length > 0, candidates.Count > 0, preferences))
            {
                ApplyKey(key);
                // A held erase can remove more strokes, but it stops at the composition boundary.
                if (press != null && key == preferences.KeyFor(InputAction.Erase) && query.Length == 0)
                    press.Dismissed = true;
                return;
            }

            // A queued key can reach Idle after an earlier action removed the candidates.
            if (IsDown(Keys.ShiftKey) || IsDown(Keys.ControlKey) || IsDown(Keys.Menu) ||
                IsDown(Keys.LWin) || IsDown(Keys.RWin) || !SameNativeFocus()) return;
            var events = new[] {
                new Input {type = 1, value = new InputValue {key = new KeyboardInput {vk = (ushort)key}}},
                new Input {type = 1, value = new InputValue {key = new KeyboardInput {vk = (ushort)key, flags = 2}}}
            };
#if NEO_FIELD_DIAGNOSTICS
            if (IsDigit(key)) RuntimeDiagnostics.Count(RuntimeDiagnostics.Counter.EmptyDigitFallbacks);
#endif
            if (SendInput((uint)events.Length, events, Marshal.SizeOf(typeof(Input))) != events.Length)
            {
#if NEO_FIELD_DIAGNOSTICS
                RuntimeDiagnostics.InputAnomaly(RuntimeDiagnostics.Counter.SendFailures);
#endif
                Stop();
            }
            else afterHostDigit = IsHostDigit(key);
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
                Commit(popup.IndexForDigit(digit));
            }
            else if (session.Preferences.Commits(key)) Commit(selected);
            else if (key == session.Preferences.KeyFor(InputAction.Erase) && query.Length > 0) { query = query.Substring(0, query.Length - 1); Search(); }
            else if (session.Preferences.PageDirection(key) != 0) MovePage(session.Preferences.PageDirection(key));
            else if (key == Keys.Up || key == Keys.Down)
            {
                selected = Math.Max(0, Math.Min(candidates.Count - 1, selected + (key == Keys.Up ? -1 : 1)));
                Render();
            }
        }

        private void Search()
        {
#if NEO_FIELD_DIAGNOSTICS
            long started = query.Length == 0 ? 0 : RuntimeDiagnostics.MeasureStart();
#endif
            candidates = query.Length == 0 ? new List<string>() : session.ContextualStrokeCandidates(query, lastCommit, predictions);
#if NEO_FIELD_DIAGNOSTICS
            RuntimeDiagnostics.SearchFinished(started);
#endif
            selected = 0;
            Render();
        }

        private void ClearComposition()
        {
            query = lastCommit = "";
            predictions = Array.Empty<string>();
            committedTerms.Clear();
            Search();
        }

        private void MovePage(int direction)
        {
            if (hook == IntPtr.Zero) return;
            int next = popup.AdjacentPage(direction);
            if (next < 0) return;
            selected = next;
            Render();
        }

        private void Commit(int index)
        {
            if (hook == IntPtr.Zero || index < 0 || index >= candidates.Count) return;
            if (!ValidateTarget()) { CheckFocus(); return; }
            string word = candidates[index];
            afterHostDigit = false;
            if (!SendText(word, userSelected: true)) return;
            if (query == "p")
            {
                ClearComposition();
                return;
            }
            session.LearnCommit(lastCommit, word);
            lastCommit = HongKongVocabulary.ContextTail(lastCommit + word);
            query = "";
            if (session.UsesCommitContext && lastCommit.Length != 0)
            {
                if (committedTerms.Count == 6) committedTerms.RemoveAt(0);
                committedTerms.Add(word.Length > 32 ? lastCommit : word);
                predictions = session.CommitSuggestions(lastCommit, committedTerms.ToArray());
            }
            else
            {
                if (lastCommit.Length == 0) committedTerms.Clear();
                predictions = session.Suggestions(lastCommit);
            }
            candidates = predictions.ToList();
            selected = 0;
            Render();
        }

        internal static bool CanKeepFailedSelection(uint inserted, bool userSelected, Func<bool> stillVerified)
        {
            return inserted == 0 && userSelected && stillVerified();
        }

        private bool SendText(string word, bool userSelected = false)
        {
            var events = UnicodeEvents(word);
            if (!SameNativeFocus())
            {
#if NEO_FIELD_DIAGNOSTICS
                RuntimeDiagnostics.Count(RuntimeDiagnostics.Counter.FocusRejected);
#endif
                Stop();
                return false;
            }
            uint inserted = SendInput((uint)events.Length, events, Marshal.SizeOf(typeof(Input)));
            if (inserted != events.Length)
            {
#if NEO_FIELD_DIAGNOSTICS
                RuntimeDiagnostics.InputAnomaly(RuntimeDiagnostics.Counter.SendFailures);
#endif
                if (CanKeepFailedSelection(inserted, userSelected, () => ValidateTarget() && SameNativeFocus()))
                {
                    OpenCompose(word);
                    return false;
                }
                Stop();
                tray.ShowBalloonTip(2200, "Neo", "文字提交未完整完成，請檢查目標欄位。", ToolTipIcon.Warning);
                return false;
            }
#if NEO_RUNTIME_DIAGNOSTICS
            RuntimeDiagnosticSubmissions++;
            RuntimeDiagnosticLastCommit = word;
#endif
#if NEO_FIELD_DIAGNOSTICS
            RuntimeDiagnostics.Count(RuntimeDiagnostics.Counter.Commits);
#endif
            return true;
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
            var anchor = CandidatePopup.NativeCaret(info);
            if (anchor.IsEmpty) anchor = fieldBounds;
            popup.ShortcutHints = session.Preferences.PageHint;
            var languageKey = session.Preferences.KeyFor(InputAction.Language);
            if (languageKey != Keys.None) popup.ShortcutHints += "  ·  " + NeoPreferences.KeyLabel(languageKey) + " 中／英";
            popup.Display(query, candidates, selected,
                popup.WorkArea(info.hwndFocus, anchor), anchor,
                chinese, session.PrecisionDark, session.CandidateFontSize);
        }

        private void ReleaseTarget()
        {
            rejectedFocusPoll = default(RejectedFocusPoll);
            ++epoch;
            queuedKeys = queuedStrokes = 0;
            dismissalPresses.Clear();
            afterHostDigit = false;
            if (hook != IntPtr.Zero)
            {
                UnhookWindowsHookEx(hook);
                hook = IntPtr.Zero;
#if NEO_FIELD_DIAGNOSTICS
                RuntimeDiagnostics.Count(RuntimeDiagnostics.Counter.HookDetaches);
#endif
            }
            popup.Hide();
            popup.ResetPosition();
            shift.Reset();
            elementId = null;
            composePreferred = composeIntent = qPressed = false;
            lastCheckedFocusVersion = unchecked(Volatile.Read(ref focusVersion) - 1);
            fieldBounds = Rectangle.Empty;
            targetWindow = targetFocus = IntPtr.Zero;
            committedTerms.Clear();
            query = lastCommit = "";
            predictions = Array.Empty<string>();
            candidates.Clear();
            selected = 0;
        }

        private void Stop()
        {
            followSession = false;
            triedRejectedFocusSubscription = false;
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

        internal void TestComposeLifecycle(int expectedProcess)
        {
            var foreground = GetForegroundWindow();
            uint process;
            if (GetWindowThreadProcessId(foreground, out process) == 0 || process != expectedProcess)
                throw new InvalidOperationException("Synthetic host lost foreground before Compose test.");
            ComposeCommand();
            if (!composing || hook != IntPtr.Zero || GetForegroundWindow() != compose.Handle)
                throw new InvalidOperationException("Compose did not take local focus with the Direct hook detached.");
            compose.EndSession();
            if (composing || compose.Visible || GetForegroundWindow() != foreground)
                throw new InvalidOperationException("Windows did not restore the synthetic host after Compose was hidden.");
        }

        internal string TestArmAndType(int expectedProcess, out long uiaMicroseconds)
        {
            uiaMicroseconds = 0;
            Stop();
            GuiThreadInfo info;
            if (!ReadFocus(out info)) return "No foreground GUI thread and focused HWND available.";
            uint process;
            GetWindowThreadProcessId(info.hwndFocus, out process);
            if (process != expectedProcess) return "The fixture process was not the native focus owner.";
            int[] ignored;
            long started = System.Diagnostics.Stopwatch.GetTimestamp();
            var result = ReadEditableResult(out ignored, GetFocusedElement);
            uiaMicroseconds = (long)((System.Diagnostics.Stopwatch.GetTimestamp() - started) *
                (1000000.0 / System.Diagnostics.Stopwatch.Frequency));
            if (result != EditableResult.Allowed) return "UIA fixture result: " + result;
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
            if (composeShortcutId != 0) UnregisterHotKey(Handle, composeShortcutId);
            if (compose != null) compose.Dispose();
            DestroyHandle();
#if NEO_FIELD_DIAGNOSTICS
            if (diagnostics != null) diagnostics.Dispose();
#endif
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
        [DllImport("user32.dll")] internal static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern IntPtr GetKeyboardLayout(uint thread);
        [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern int ToUnicodeEx(uint key, uint scan, byte[] state, [Out] char[] text, int capacity,
            uint flags, IntPtr layout);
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
        private string language;
        private readonly Font keyFont = new Font("Segoe UI", 9, FontStyle.Bold);
        private readonly Font codeFont = new Font("Segoe UI", 10, FontStyle.Bold);
        private readonly Font interfaceFont = new Font("Microsoft JhengHei UI", 9);
        private NeoPalette palette;
        private int layoutDpi;
        internal bool EmbeddedComposition { get; set; }
        internal string ShortcutHints { get; set; }
        private readonly Action<int> select, move;
        private readonly Action openSettings;
        private Rectangle codeBounds, hintBounds, previousBounds, nextBounds, gearBounds, rowBounds;
        private string codeText = "", hintText = "";
        private const int PreviousPart = 10, NextPart = 11, SettingsPart = 12;
        private int hotPart = -1, pressedPart = -1;

        private Font candidateFont;
        private Rectangle workArea;
        private Point dragOrigin, windowOrigin, dragScreenPoint;
        private Rectangle cachedMonitor, cachedWork, cachedUsableWork;
#if NEO_FIELD_DIAGNOSTICS
        internal int WorkCacheEntries { get { return cachedUsableWork.IsEmpty ? 0 : 1; } }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            RuntimeDiagnostics.Count(Visible ? RuntimeDiagnostics.Counter.PopupShows : RuntimeDiagnostics.Counter.PopupHides);
        }

        protected override void OnLocationChanged(EventArgs e)
        {
            base.OnLocationChanged(e);
            RuntimeDiagnostics.Count(RuntimeDiagnostics.Counter.PopupMoves);
        }
#endif
        private int workCheckedAt;
        private Point? manualPosition;
        private bool dragging;

        internal CandidatePopup(Action<int> select, Action<int> move, Action openSettings)
        {
            this.select = select;
            this.move = move;
            this.openSettings = openSettings;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Opaque, true);
            StartPosition = FormStartPosition.Manual;
            Font = interfaceFont;
            ShortcutHints = "Space 翻頁  ·  Shift 中／英";
            AccessibleName = "Neo 候選";
        }

        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams
        {
            get { var parameters = base.CreateParams; parameters.ExStyle |= 0x08000000 | 0x80; return parameters; }
        }
        protected override void WndProc(ref Message m)
        {
            if (TopLevel && m.Msg == 0x0021) { m.Result = new IntPtr(3); return; }
            if (m.Msg == 0x0046 && m.LParam != IntPtr.Zero)
            {
                const int FlagsOffset = 2 * 8 + 4 * 4;
                int offset = IntPtr.Size == 8 ? FlagsOffset : 2 * 4 + 4 * 4;
                int flags = Marshal.ReadInt32(m.LParam, offset);
                if ((flags & 0x0001) == 0) Marshal.WriteInt32(m.LParam, offset, flags | 0x0100);
            }
            base.WndProc(ref m);
            if (m.Msg == 0x02e0 && candidateFont != null && workArea.Width > 0)
                LayoutCandidates(workArea);
        }

        private sealed class CandidatePage
        {
            internal int Start, End, Rows, Width;
            internal readonly List<Rectangle> Cells = new List<Rectangle>(StrokeDictionary.PageSize);
        }

        private IList<string> words = Array.Empty<string>();
        private readonly List<CandidatePage> pages = new List<CandidatePage>();
        private int activePage, selectedIndex, fontSize, testDpi;
        private Size measuredArea;
        private bool layoutDirty;
        private string query = "";
        internal int FirstVisible { get { return pages.Count == 0 ? 0 : pages[activePage].Start; } }

        internal int IndexForDigit(int digit)
        {
            if (pages.Count == 0 || digit < 0 || digit > 9) return -1;
            var page = pages[activePage];
            int index = page.Start + (digit + 9) % 10;
            return index < page.End ? index : -1;
        }

        internal int AdjacentPage(int direction)
        {
            if (pages.Count == 0) return -1;
            if (direction < 0) return activePage > 0 ? pages[activePage - 1].Start : -1;
            return pages[activePage].End < words.Count ? pages[activePage].End : -1;
        }

        internal void Display(string strokes, IList<string> choices, int selected, Rectangle work, Rectangle anchor,
            bool chinese, bool dark, int size)
        {
            if (!ReferenceEquals(words, choices))
            {
                words = choices;
                ResetPages();
            }
            if (fontSize != size)
            {
                fontSize = size;
                ResetPages();
            }
            query = strokes;
            layoutDirty = true;
            selectedIndex = Math.Max(0, Math.Min(selected, words.Count - 1));
            string mode = chinese ? "中" : "英";
            if (language != mode) { language = mode; Invalidate(); }
            var nextPalette = NeoPalette.Current(dark);
            if (!ReferenceEquals(nextPalette, palette))
            {
                palette = nextPalette;
                BackColor = palette.Surface;
                ForeColor = palette.Text;
                Invalidate();
            }
            Reposition(work, anchor);
            if (!Visible) Show();
        }

        private int Dip(int value) { return (value * layoutDpi + 48) / 96; }

        private void ResetPages()
        {
            pages.Clear();
            activePage = 0;
        }

        private CandidatePage MeasurePage(Graphics graphics, int start, int maxWidth, int maxRows, int itemHeight)
        {
            var page = new CandidatePage {Start = start, End = start, Rows = 1};
            int gap = Dip(4), x = 0, y = 0;
            const TextFormatFlags flags = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix;
            for (int i = start; i < words.Count && page.Cells.Count < StrokeDictionary.PageSize; i++)
            {
                int textWidth = TextRenderer.MeasureText(graphics, words[i], candidateFont, Size.Empty, flags).Width;
                int width = Math.Min(maxWidth, Math.Max(Dip(49), textWidth + Dip(32)));
                if (x > 0 && x + width > maxWidth)
                {
                    if (page.Rows == maxRows) break;
                    x = 0;
                    y += itemHeight + gap;
                    page.Rows++;
                }
                page.Cells.Add(new Rectangle(x, y, width, itemHeight));
                page.End = i + 1;
                page.Width = Math.Max(page.Width, x + width);
                x += width + gap;
            }
            return page;
        }

        private void LayoutCandidates(Rectangle work)
        {
            using (var graphics = CreateGraphics())
            {
                int actualDpi = (int)Math.Round(graphics.DpiX);
                int dpi = testDpi > 0 ? testDpi : actualDpi;
                bool dpiChanged = layoutDpi != dpi;
                layoutDpi = dpi;
                Font oldFont = null;
                if (candidateFont == null || dpiChanged || measuredFontSize != fontSize)
                {
                    oldFont = candidateFont;
                    candidateFont = new Font(interfaceFont.FontFamily, fontSize * dpi / (float)actualDpi);
                    measuredFontSize = fontSize;
                    ResetPages();
                }
                if (measuredArea != work.Size)
                {
                    measuredArea = work.Size;
                    ResetPages();
                }

                int pad = Math.Min(Dip(8), Math.Max(0, (work.Width - 1) / 2));
                int gap = Dip(4), header = Dip(35);
                int maxWidth = Math.Max(1, Math.Min(work.Width, Dip(950)) - 2 * pad);
                int itemHeight = Math.Max(Dip(34), candidateFont.Height + Dip(8));
                int maxRows = work.Height - header - 2 * pad >= 2 * itemHeight + gap ? 2 : 1;
                if (pages.Count == 0) pages.Add(MeasurePage(graphics, 0, maxWidth, maxRows, itemHeight));
                while (selectedIndex < pages[activePage].Start) activePage--;
                while (selectedIndex >= pages[activePage].End && pages[activePage].End < words.Count)
                {
                    int end = pages[activePage].End;
                    activePage++;
                    if (pages.Count <= activePage) pages.Add(MeasurePage(graphics, end, maxWidth, maxRows, itemHeight));
                }
                var page = pages[activePage];
                int width = EmbeddedComposition ? Math.Min(work.Width, Dip(950)) :
                    Math.Min(work.Width, Math.Max(Dip(328), page.Width + 2 * pad));
                int rowHeight = itemHeight * page.Rows + (page.Rows - 1) * gap;
                var size = new Size(width, Math.Min(work.Height, header + rowHeight + 2 * pad));
                if (ClientSize != size || TopLevel && (Region == null || dpiChanged))
                {
                    ClientSize = size;
                    if (TopLevel) NeoPaint.ClipCorners(this, Dip(NeoPaint.Radius.Window));
                }
                string code = query.Length > 0 ? (query.Length > 12 ? "…" + query.Substring(query.Length - 12) : query).ToUpperInvariant()
                    : words.Count > 0 ? "聯想" : "";
                codeText = code;
                int tools = EmbeddedComposition ? 2 : 3;
                int toolWidth = Math.Max(1, Math.Min(Dip(29), (width - 2 * pad) / tools));
                int toolsLeft = width - pad - tools * toolWidth;
                int labelLeft = Math.Min(Dip(46), Math.Max(0, toolsLeft));
                int labelWidth = Math.Min(Math.Max(0, toolsLeft - labelLeft), Math.Min(Dip(134),
                    Math.Max(Dip(34), TextRenderer.MeasureText(code, codeFont).Width + Dip(4))));
                int headerHeight = Math.Min(Dip(29), Height);
                codeBounds = new Rectangle(labelLeft, Dip(2), labelWidth, headerHeight);
                int hintLeft = Math.Min(toolsLeft, codeBounds.Right + gap);
                string pageLabel = "第 " + (activePage + 1) + " 頁";
                string hint = pageLabel + "  " + ShortcutHints;
                int hintWidth = Math.Max(0, toolsLeft - hintLeft);
                int separator = ShortcutHints.IndexOf('·');
                string shorter = separator < 0 ? hint : pageLabel + "  " + ShortcutHints.Substring(0, separator).TrimEnd();
                hintText = TextRenderer.MeasureText(hint, interfaceFont).Width <= hintWidth ? hint :
                    TextRenderer.MeasureText(shorter, interfaceFont).Width <= hintWidth ? shorter : pageLabel;
                AccessibleDescription = code + " · " + hint;
                hintBounds = new Rectangle(hintLeft, Dip(2), hintWidth, headerHeight);
                gearBounds = EmbeddedComposition ? Rectangle.Empty :
                    new Rectangle(width - pad - toolWidth, Dip(3), toolWidth, Math.Min(Dip(28), Height));
                previousBounds = new Rectangle(toolsLeft, Dip(3), toolWidth, Math.Min(Dip(28), Height));
                nextBounds = new Rectangle(toolsLeft + toolWidth, Dip(3), toolWidth, Math.Min(Dip(28), Height));
                rowBounds = new Rectangle(pad, Math.Min(Height, header), Math.Max(0, width - 2 * pad),
                    Math.Max(0, Height - header - pad));
                pressedPart = -1;
                hotPart = Visible ? HitPart(PointToClient(Cursor.Position)) : -1;
                Invalidate();
                if (oldFont != null) oldFont.Dispose();
            }
        }

        private int measuredFontSize;

        internal static readonly string[] MixedLayoutWords = {"人", "香港", "世界你好", "中文輸入法",
            "香港繁體中文", "候選詞語的長度", "圖書館", "香港中文大學校園", "字", "下一頁候選"};

        internal void CheckLayout(string capturePrefix)
        {
            foreach (bool dark in new[] {false, true})
            foreach (int dpi in new[] {96, 120, 144, 192})
            {
                testDpi = dpi;
                var work = new Rectangle(21, 17, 360 * dpi / 96, 245 * dpi / 96);
                int index = 0, count = 0;
                do
                {
                    Display("uio", MixedLayoutWords, index, work, Rectangle.Empty, true, dark, 15);
                    var page = pages[activePage];
                    Program.Require(page.Start == index && work.Contains(Bounds), "Mixed candidate page stays in work area");
                    Program.Require(!rowBounds.IntersectsWith(previousBounds) && !rowBounds.IntersectsWith(nextBounds)
                        && !rowBounds.IntersectsWith(gearBounds), "Toolbar remains outside candidate row");
                    for (int i = 0; i < page.Cells.Count; i++)
                    {
                        Program.Require(new Rectangle(Point.Empty, rowBounds.Size).Contains(page.Cells[i]) &&
                            IndexForDigit((i + 1) % 10) == index + i, "Measured mixed candidate and digit mapping");
                    }
                    if (page.Cells.Count < 10) Program.Require(IndexForDigit(0) == -1, "Unused slots are not selectable");
                    count++;
                    if (!string.IsNullOrEmpty(capturePrefix) && (dpi == 96 || dpi == 144))
                        NeoPaint.CapturePopup(this, capturePrefix + (dark ? "-dark" : "-light") + "-" + dpi + "-page" + count + ".png");
                    index = AdjacentPage(1);
                } while (index >= 0);
                Program.Require(count > 1 && pages[activePage].End == MixedLayoutWords.Length && AdjacentPage(-1) >= 0,
                    "Mixed candidates paginate without dropping any entry");
                int previous = AdjacentPage(-1);
                Display("uio", MixedLayoutWords, previous, work, Rectangle.Empty, true, dark, 15);
                Program.Require(FirstVisible == previous, "Previous page preserves the same boundaries");
            }
            testDpi = 0;
        }

        internal Rectangle WorkArea(IntPtr target, Rectangle anchor)
        {
            Screen screen = manualPosition.HasValue ? Screen.FromPoint(dragScreenPoint) :
                anchor.IsEmpty ? Screen.FromHandle(target) : Screen.FromRectangle(anchor);
            Rectangle monitor = screen.Bounds, work = screen.WorkingArea;
            int now = Environment.TickCount;
            if (cachedMonitor == monitor && cachedWork == work && unchecked(now - workCheckedAt) < 1000)
                return cachedUsableWork;
#if NEO_FIELD_DIAGNOSTICS
            if (WorkCacheEntries > 0) RuntimeDiagnostics.Count(RuntimeDiagnostics.Counter.WorkCacheEvictions);
#endif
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
            if (layoutDirty || measuredArea != work.Size)
            {
                layoutDirty = false;
                LayoutCandidates(workArea);
            }
            var nextLocation = EmbeddedComposition ? Point.Empty : Place(workArea, anchor, Size, manualPosition);
            if (Location != nextLocation) Location = nextLocation;
        }

        internal void ResetPosition()
        {
            dragging = false;
            Capture = false;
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
                point = new Point(anchor.Left, below);
                if (below + window.Height > work.Bottom)
                {
                    if (above >= work.Top) point.Y = above;
                    else if (anchor.Right + 6 + window.Width <= work.Right)
                        point = new Point(anchor.Right + 6, anchor.Top);
                    else if (anchor.Left - 6 - window.Width >= work.Left)
                        point = new Point(anchor.Left - 6 - window.Width, anchor.Top);
                }
            }
            if (manual.HasValue) point = manual.Value;
            return new Point(Math.Max(work.Left, Math.Min(point.X, work.Right - window.Width)),
                Math.Max(work.Top, Math.Min(point.Y, work.Bottom - window.Height)));
        }

        protected override AccessibleObject CreateAccessibilityInstance()
        {
            return new CandidateAccessibility(this);
        }

        private sealed class CandidateAccessibility : ControlAccessibleObject
        {
            private readonly CandidatePopup owner;

            internal CandidateAccessibility(CandidatePopup owner) : base(owner) { this.owner = owner; }

            public override AccessibleRole Role { get { return AccessibleRole.Grouping; } }

            public override int GetChildCount()
            {
                return TileCount + (owner.EmbeddedComposition ? 2 : 3);
            }

            private int TileCount { get { return owner.pages.Count == 0 ? 0 : owner.pages[owner.activePage].Cells.Count; } }

            public override AccessibleObject GetChild(int index)
            {
                if (index < 0 || index >= GetChildCount()) return null;
                int count = TileCount;
                if (index >= count)
                {
                    int part = PreviousPart + index - count;
                    return new CandidateAction(this, owner, part, -1,
                        part == PreviousPart ? "上一頁" : part == NextPart ? "下一頁" : "設定");
                }
                int wordIndex = owner.FirstVisible + index;
                return new CandidateAction(this, owner, index, wordIndex, ((index + 1) % 10) + " " + owner.words[wordIndex]);
            }
        }

        private sealed class CandidateAction : AccessibleObject
        {
            private readonly AccessibleObject parent;
            private readonly CandidatePopup owner;
            private readonly IList<string> source;
            private readonly int part, wordIndex;
            private readonly string name;

            internal CandidateAction(AccessibleObject parent, CandidatePopup owner, int part, int wordIndex, string name)
            {
                this.parent = parent;
                this.owner = owner;
                this.part = part;
                this.wordIndex = wordIndex;
                this.name = name;
                source = owner.words;
            }

            private bool IsCurrent
            {
                get
                {
                    if (!owner.Visible || !owner.IsHandleCreated) return false;
                    if (part >= PreviousPart) return part == SettingsPart || owner.AdjacentPage(part == PreviousPart ? -1 : 1) >= 0;
                    return ReferenceEquals(source, owner.words) && wordIndex == owner.FirstVisible + part &&
                        owner.IndexForDigit((part + 1) % 10) == wordIndex;
                }
            }

            public override string Name { get { return name; } }
            public override AccessibleRole Role { get { return AccessibleRole.PushButton; } }
            public override AccessibleObject Parent { get { return parent; } }
            public override string DefaultAction { get { return "按下"; } }
            public override AccessibleStates State
            {
                get { return !IsCurrent ? AccessibleStates.Unavailable :
                    wordIndex >= 0 && wordIndex == owner.selectedIndex ? AccessibleStates.Selected : AccessibleStates.None; }
            }
            public override Rectangle Bounds
            {
                get
                {
                    if (!IsCurrent) return Rectangle.Empty;
                    var bounds = part == PreviousPart ? owner.previousBounds : part == NextPart ? owner.nextBounds :
                        part == SettingsPart ? owner.gearBounds : owner.TileBounds(part);
                    return owner.RectangleToScreen(bounds);
                }
            }
            public override void DoDefaultAction()
            {
                if (!owner.IsHandleCreated || owner.IsDisposed) return;
                owner.BeginInvoke((MethodInvoker)delegate { if (IsCurrent) owner.InvokePart(part); });
            }
        }

        private Rectangle TileBounds(int part)
        {
            Rectangle bounds = pages[activePage].Cells[part];
            bounds.Offset(rowBounds.Location);
            return Rectangle.Intersect(bounds, rowBounds);
        }

        private int HitPart(Point point)
        {
            if (previousBounds.Contains(point) && AdjacentPage(-1) >= 0) return PreviousPart;
            if (nextBounds.Contains(point) && AdjacentPage(1) >= 0) return NextPart;
            if (gearBounds.Contains(point)) return SettingsPart;
            if (pages.Count > 0 && rowBounds.Contains(point))
                for (int i = 0; i < pages[activePage].Cells.Count; i++)
                    if (TileBounds(i).Contains(point)) return i;
            return -1;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            pressedPart = HitPart(e.Location);
            dragging = TopLevel && e.Y < rowBounds.Top && e.X < previousBounds.Left;
            if (dragging)
            {
                dragOrigin = Cursor.Position;
                windowOrigin = Location;
            }
            Capture = dragging || pressedPart >= 0;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int part = HitPart(e.Location);
            if (part != hotPart) { hotPart = part; Invalidate(); }
            Cursor = TopLevel && e.Y < rowBounds.Top && e.X < previousBounds.Left ? Cursors.SizeAll : Cursors.Default;
            if (!dragging) return;
            var cursor = Cursor.Position;
            if (!manualPosition.HasValue && cursor == dragOrigin) return;
            manualPosition = new Point(windowOrigin.X + cursor.X - dragOrigin.X, windowOrigin.Y + cursor.Y - dragOrigin.Y);
            dragScreenPoint = cursor;
            Reposition(WorkArea(IntPtr.Zero, Rectangle.Empty), Rectangle.Empty);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            hotPart = -1;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            if (!Capture) { dragging = false; pressedPart = -1; }
            base.OnMouseCaptureChanged(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button != MouseButtons.Left) return;
            int part = pressedPart;
            Capture = false;
            if (part < 0 || part != HitPart(e.Location)) return;
            InvokePart(part);
        }

        private void InvokePart(int part)
        {
            if (part == PreviousPart) move(-1);
            else if (part == NextPart) move(1);
            else if (part == SettingsPart) openSettings();
            else select(FirstVisible + part);
        }

        private const TextFormatFlags Line = TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding |
            TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis |
            TextFormatFlags.PreserveGraphicsClipping;

        protected override void OnPaint(PaintEventArgs e)
        {
#if NEO_FIELD_DIAGNOSTICS
            RuntimeDiagnostics.Count(RuntimeDiagnostics.Counter.PopupPaints);
#endif
            var g = e.Graphics;
            g.Clear(TopLevel || Parent == null ? BackColor : Parent.BackColor);
            if (palette == null || layoutDpi == 0 || pages.Count == 0) return;
            NeoPaint.Card(g, ClientRectangle, Dip(NeoPaint.Radius.Window), palette.Surface, palette.Border);
            var badge = new Rectangle(Dip(8), Dip(7), Dip(28), Dip(21));
            NeoPaint.Card(g, badge, Dip(NeoPaint.Radius.Badge), palette.Base, palette.Divider);
            TextRenderer.DrawText(g, language ?? "", keyFont, badge, palette.Accent, Line | TextFormatFlags.HorizontalCenter);
            if (!codeBounds.IsEmpty) TextRenderer.DrawText(g, codeText, codeFont, codeBounds, palette.Text, Line);
            if (!hintBounds.IsEmpty) TextRenderer.DrawText(g, hintText, interfaceFont, hintBounds, palette.Muted, Line);

            PaintArrow(g, previousBounds, PreviousPart, true, AdjacentPage(-1) >= 0);
            PaintArrow(g, nextBounds, NextPart, false, AdjacentPage(1) >= 0);
            if (!gearBounds.IsEmpty)
            {
                if (hotPart == SettingsPart) NeoPaint.Card(g, Rectangle.Inflate(gearBounds, -1, -1),
                    Dip(NeoPaint.Radius.Candidate), palette.Base, palette.Border);
                var state = g.Save();
                int iconSize = Math.Min(Dip(16), Math.Min(gearBounds.Width, gearBounds.Height));
                g.TranslateTransform(gearBounds.Left + (gearBounds.Width - iconSize) / 2f,
                    gearBounds.Top + (gearBounds.Height - iconSize) / 2f);
                g.ScaleTransform(iconSize / 16f, iconSize / 16f);
                using (var pen = new Pen(palette.Text, 1.45f))
                    NeoButton.DrawIcon(g, pen, "settings");
                g.Restore(state);
            }

            var page = pages[activePage];
            for (int i = 0; i < page.Cells.Count; i++)
            {
                var bounds = TileBounds(i);
                bool selected = page.Start + i == selectedIndex;
                if (selected || i == hotPart)
                    NeoPaint.Card(g, Rectangle.Inflate(bounds, -1, -1), Dip(NeoPaint.Radius.Candidate),
                        selected ? palette.Selection : palette.Base, selected ? Color.Empty : palette.Border);
                int inset = Math.Min(Dip(7), bounds.Width), digitWidth = Math.Min(Dip(15), bounds.Width - inset);
                int textLeft = bounds.Left + inset + digitWidth;
                if (digitWidth > 0) TextRenderer.DrawText(g, ((i + 1) % 10).ToString(), keyFont,
                    new Rectangle(bounds.Left + inset, bounds.Top, digitWidth, bounds.Height),
                    selected ? palette.OnSelection : palette.Muted, Line);
                int textWidth = bounds.Right - textLeft - Dip(4);
                if (textWidth > 0) TextRenderer.DrawText(g, words[page.Start + i], candidateFont,
                    new Rectangle(textLeft, bounds.Top, textWidth, bounds.Height),
                    selected ? palette.OnSelection : palette.Text, Line | TextFormatFlags.HorizontalCenter);
            }
            base.OnPaint(e);
        }

        private void PaintArrow(Graphics g, Rectangle bounds, int part, bool previous, bool enabled)
        {
            NeoPaint.Card(g, Rectangle.Inflate(bounds, -1, -1), Dip(NeoPaint.Radius.Candidate),
                enabled && hotPart == part ? palette.Selection : palette.Base,
                enabled ? palette.Border : palette.Divider);
            NeoPaint.Arrow(g, bounds, previous, enabled && hotPart == part ? palette.OnSelection :
                enabled ? palette.Text : palette.Muted);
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
