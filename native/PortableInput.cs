using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Automation;
using System.Windows.Forms;

namespace T9StrokeNeo
{
    // The global shortcut is idle by default. A verified target is required for every hook.
    internal sealed class PortableInput : NativeWindow, IDisposable
    {
        private const int Shortcut = 1, WmHotkey = 0x0312, WmKeyDown = 0x0100, WmKeyUp = 0x0101;
        private const int WmSysKeyDown = 0x0104, WmSysKeyUp = 0x0105;
        private const int WhKeyboardLl = 13, LlkhfInjected = 0x10;
        private const uint ModAlt = 1, ModControl = 2, ModNoRepeat = 0x4000;
        private const string StrokeKeys = "uiojklp";
        private readonly NeoSession session;
        private readonly Control dispatcher = new Control();
        private readonly NotifyIcon tray;
        private readonly ContextMenuStrip menu;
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
        private bool hotkey, watchingFocus, disposed, followSession, settingsOpen;
        private bool chinese = true;
        private volatile int focusPending;

        internal PortableInput(NeoSession session, Action exit)
        {
            this.session = session;
            dispatcher.CreateControl();
            callback = OnKey;
            focusChanged = OnFocusChanged;
            popup = new CandidatePopup(Commit, MovePage, OpenSettings);
            menu = new ContextMenuStrip();
            menu.Items.Add("啟用／暫停輸入", null, delegate { Toggle(); });
            menu.Items.Add("設定", null, delegate { OpenSettings(); });
            menu.Items.Add("退出", null, delegate { exit(); });
            tray = new NotifyIcon {Icon = session.Icon, ContextMenuStrip = menu, Visible = true};
            tray.DoubleClick += delegate { OpenSettings(); };
            CreateHandle(new CreateParams());
            hotkey = RegisterHotKey(Handle, Shortcut, ModControl | ModAlt | ModNoRepeat, (uint)Keys.J);
            tray.Text = hotkey ? "Neo · 按 Ctrl+Alt+J 啟用所選文字欄" : "Neo · 直接輸入快捷鍵不可用";
            timer.Tick += delegate { CheckFocus(); };
        }

        protected override void WndProc(ref Message message)
        {
            if (message.Msg == WmHotkey && message.WParam.ToInt32() == Shortcut)
            {
                Toggle();
                return;
            }
            base.WndProc(ref message);
        }

        internal void StartAutomatic()
        {
            if (hotkey && session.Preferences.AutoActivate)
            {
                followSession = true;
                tray.Text = "Neo · 待命（Ctrl+Alt+J 暫停）";
                timer.Start();
            }
        }

        private void Toggle()
        {
            if (settingsOpen || !hotkey) return;
            if (hook != IntPtr.Zero || followSession) { Stop(); return; }
            if (session.Preferences.AutoActivate || session.FollowFocus) StartFollowing();
            else Arm();
        }

        private void StartFollowing()
        {
            followSession = true;
            tray.Text = "Neo · 待命（Ctrl+Alt+J 暫停）";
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
                    tray.ShowBalloonTip(2200, "Neo", "先點選可驗證的文字欄，再按 Ctrl+Alt+J。", ToolTipIcon.Info);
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
                    tray.Text = followSession ? "Neo · 跟隨文字欄（Ctrl+Alt+J 停用）" : "Neo · 直接輸入已啟用（Ctrl+Alt+J 停用）";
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
                try { session.OpenSettings(); }
                finally
                {
                    settingsOpen = false;
                    if (!disposed && hotkey)
                    {
                        if (resumeFollowing || (!wasAuto && session.Preferences.AutoActivate)) StartFollowing();
                        else if (resumeField) Arm(false);
                    }
                }
            });
        }

        private static bool ReadFocus(out GuiThreadInfo info)
        {
            info = new GuiThreadInfo {size = Marshal.SizeOf(typeof(GuiThreadInfo))};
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
            int[] current;
            return SameNativeFocus() && ReadEditable(out current, readGeometry) &&
                elementId.SequenceEqual(current) && SameNativeFocus();
        }

        private void OnFocusChanged(object sender, AutomationFocusChangedEventArgs args)
        {
            focusPending = 1;
            int currentEpoch = epoch;
            Post(delegate { if (currentEpoch == epoch) CheckFocus(); });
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
                        popup.Reposition(Screen.FromHandle(info.hwndFocus).WorkingArea, caret.IsEmpty ? fieldBounds : caret);
                    focusPending = 0;
                    return;
                }
            }
            if (hook != IntPtr.Zero)
            {
                if (!followSession) { Stop(); return; }
                ReleaseTarget();
                tray.Text = "Neo · 跟隨模式等待可用欄位";
            }
            if (followSession && hook == IntPtr.Zero) Arm(false);
            focusPending = 0;
        }

        private void Post(MethodInvoker operation)
        {
            try { if (dispatcher.IsHandleCreated) dispatcher.BeginInvoke(operation); }
            catch (InvalidOperationException) { }
        }

        private IntPtr OnKey(int code, IntPtr message, IntPtr data)
        {
            int kind = message.ToInt32();
            bool down = kind == WmKeyDown || kind == WmSysKeyDown;
            if (code < 0 || (!down && kind != WmKeyUp && kind != WmSysKeyUp) || hook == IntPtr.Zero)
                return CallNextHookEx(hook, code, message, data);
            if ((Marshal.ReadInt32(data, 8) & LlkhfInjected) != 0)
                return CallNextHookEx(hook, code, message, data);
            if (!SameNativeFocus())
            {
                Post(CheckFocus);
                return CallNextHookEx(hook, code, message, data);
            }
            if (focusPending != 0)
            {
                shift.Reset();
                return CallNextHookEx(hook, code, message, data);
            }
            var key = (Keys)Marshal.ReadInt32(data);
            bool modified = IsDown(Keys.ControlKey) || IsDown(Keys.Menu) || IsDown(Keys.LWin) || IsDown(Keys.RWin);
            int currentEpoch = epoch;
            if (session.Preferences.TapShift && shift.Observe(key, down, modified))
            {
                Post(delegate {
                    if (currentEpoch != epoch || hook == IntPtr.Zero || !ValidateTarget()) return;
                    chinese = !chinese;
                    ClearComposition();
                });
            }
            if (kind != WmKeyDown || modified || IsDown(Keys.ShiftKey) || !chinese)
                return CallNextHookEx(hook, code, message, data);
            if (!HandledKey(key, query.Length > 0, candidates.Count > 0, session.Preferences))
            {
                if (key == Keys.Tab || key == Keys.Back || key == Keys.Return ||
                    (key >= Keys.A && key <= Keys.Z)) Post(ClearComposition);
                return CallNextHookEx(hook, code, message, data);
            }
            Post(delegate {
                if (currentEpoch != epoch || hook == IntPtr.Zero) return;
                if (!ValidateTarget()) { CheckFocus(); return; }
                ApplyKey(key);
            });
            return new IntPtr(1);
        }

        private static bool IsDown(Keys key) { return GetAsyncKeyState((int)key) < 0; }
        private static bool IsStroke(Keys key) { return key >= Keys.A && key <= Keys.Z && StrokeKeys.Contains(char.ToLowerInvariant((char)key)); }

        internal static bool HandledKey(Keys key, bool composing, bool hasCandidates, NeoPreferences preferences)
        {
            if (IsStroke(key)) return true;
            if (!composing && !hasCandidates) return false;
            if (key == Keys.Escape) return true;
            if (key == Keys.Back) return composing;
            return hasCandidates && (key >= Keys.D0 && key <= Keys.D9 || preferences.Commits(key) ||
                preferences.PageDirection(key) != 0 || key == Keys.Up || key == Keys.Down);
        }

        private void ApplyKey(Keys key)
        {
            if (IsStroke(key))
            {
                char stroke = char.ToLowerInvariant((char)key);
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
            else if (key == Keys.Escape) ClearComposition();
            else if (key == Keys.Back && query.Length > 0) { query = query.Substring(0, query.Length - 1); Search(); }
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
            page = Math.Max(0, Math.Min(page + direction, (candidates.Count - 1) / StrokeDictionary.PageSize));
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
            if (!ReadFocus(out info))
            {
                if (!followSession) { Stop(); return; }
                ReleaseTarget();
                tray.Text = "Neo · 跟隨模式等待可用欄位";
                return;
            }
            int start = page * StrokeDictionary.PageSize;
            var anchor = CandidatePopup.NativeCaret(info);
            popup.Display(query, candidates.Skip(start).Take(StrokeDictionary.PageSize).ToArray(),
                start, selected, page > 0, start + StrokeDictionary.PageSize < candidates.Count,
                Screen.FromHandle(info.hwndFocus).WorkingArea, anchor.IsEmpty ? fieldBounds : anchor,
                chinese, session.PrecisionDark, session.CandidateFontSize);
        }

        private void ReleaseTarget()
        {
            ++epoch;
            focusPending = 0;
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
            tray.Text = hotkey ? "Neo · 按 Ctrl+Alt+J 啟用所選文字欄" : "Neo · 直接輸入快捷鍵不可用";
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
            if (hotkey) UnregisterHotKey(Handle, Shortcut);
            DestroyHandle();
            tray.Visible = false;
            tray.Dispose();
            menu.Dispose();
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
        private readonly Label label = new Label {AutoSize = true};
        private readonly FlowLayoutPanel row = new FlowLayoutPanel {AutoSize = true, WrapContents = false};
        private readonly Action<int> select, move;
        private readonly NeoButton gear = new NeoButton("settings") {Text = "", AccessibleName = "設定", AutoSize = false, TabStop = false,
            Size = new Size(32, 29)};
        private Color selectedFill, selectedInk;
        private Font candidateFont;
        private Rectangle workArea;
        private Point dragOrigin, windowOrigin;
        private Point? manualPosition;
        private bool dragging;

        internal CandidatePopup(Action<int> select, Action<int> move, Action openSettings)
        {
            this.select = select;
            this.move = move;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Font = new Font("Microsoft JhengHei UI", 10);
            BackColor = Color.FromArgb(230, 240, 237);
            ForeColor = Color.FromArgb(32, 54, 60);
            var panel = new FlowLayoutPanel {
                AutoSize = true, WrapContents = false, Padding = new Padding(6), Dock = DockStyle.Fill
            };
            label.Margin = new Padding(3, 8, 8, 0);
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
                workArea = Screen.FromPoint(cursor).WorkingArea;
                Location = Place(workArea, Rectangle.Empty, Size, manualPosition);
            };
            label.MouseUp += delegate { label.Capture = false; };
            label.MouseCaptureChanged += delegate { if (!label.Capture) dragging = false; };
            gear.Click += delegate { openSettings(); };
            panel.Controls.Add(label);
            panel.Controls.Add(row);
            panel.Controls.Add(gear);
            Controls.Add(panel);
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
            label.Text = !chinese ? "英" : query.Length > 0 ? "中   " +
                (query.Length > 16 ? "…" + query.Substring(query.Length - 16) : query).ToUpperInvariant()
                : words.Length > 0 ? "中   聯想" : "中";
            bool contrast = SystemInformation.HighContrast;
            BackColor = contrast ? SystemColors.Window : dark ? Color.FromArgb(35, 48, 53) : Color.FromArgb(235, 243, 240);
            ForeColor = contrast ? SystemColors.WindowText : dark ? Color.FromArgb(235, 244, 242) : Color.FromArgb(32, 54, 60);
            selectedFill = contrast ? SystemColors.Highlight : Color.FromArgb(169, 221, 207);
            selectedInk = contrast ? SystemColors.HighlightText : Color.FromArgb(22, 56, 49);
            gear.Palette(BackColor, ForeColor, selectedFill, ForeColor, ForeColor);
            row.SuspendLayout();
            while (row.Controls.Count > 0) row.Controls[0].Dispose();
            if (candidateFont == null || candidateFont.Size != fontSize)
            {
                if (candidateFont != null) candidateFont.Dispose();
                candidateFont = new Font(Font.FontFamily, fontSize);
            }
            for (int i = 0; i < words.Length; i++)
            {
                int index = start + i;
                string text = ((i + 1) % StrokeDictionary.PageSize) + " " + words[i];
                AddButton(text, delegate { select(index); }, index == selected);
            }
            if (previous) AddButton("‹", delegate { move(-1); }, false);
            if (next) AddButton("›", delegate { move(1); }, false);
            row.ResumeLayout();
            PerformLayout();
            Reposition(work, anchor);
            if (!Visible) Show();
        }

        internal void Reposition(Rectangle work, Rectangle anchor)
        {
            if (!manualPosition.HasValue) workArea = work;
            var nextLocation = Place(workArea, anchor, GetPreferredSize(Size.Empty), manualPosition);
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

        private void AddButton(string labelText, Action action, bool active)
        {
            var button = new Button {Text = labelText, AutoSize = true, TabStop = false,
                AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = new Padding(2), FlatStyle = FlatStyle.Flat};
            button.FlatAppearance.BorderSize = 0;
            button.Font = candidateFont;
            button.BackColor = active ? selectedFill : BackColor;
            button.ForeColor = active ? selectedInk : ForeColor;
            button.Click += delegate { action(); };
            row.Controls.Add(button);
        }

        [DllImport("user32.dll")] private static extern bool ClientToScreen(IntPtr hwnd, ref Point point);

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing && candidateFont != null) candidateFont.Dispose();
        }
    }
}
