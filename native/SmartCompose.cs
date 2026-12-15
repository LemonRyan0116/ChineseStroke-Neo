using System;
using System.Collections.Generic;
using System.Drawing;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace T9StrokeNeo
{
    internal sealed class SmartCompose : Form
    {
        private const string ExcludeClipboardHistory = "ExcludeClipboardContentFromMonitorProcessing";
        private readonly NeoSession session;
        private readonly List<string> segments = new List<string>();
        private readonly TextBox result = new TextBox { ReadOnly = true, ShortcutsEnabled = false,
            Dock = DockStyle.Top, Multiline = true, WordWrap = true, BorderStyle = BorderStyle.FixedSingle,
            ScrollBars = ScrollBars.None, AccessibleName = "組字草稿" };
        private readonly Panel candidateHost = new Panel { Dock = DockStyle.Top };
        private readonly Label status = new Label { AutoSize = true, Dock = DockStyle.Top };
        private readonly CandidatePopup popup;
        private readonly Font draftFont;
        private readonly Button copy, clear, cancel, insert;
        private Func<string, bool> submit;
        private readonly Timer submitTimer = new Timer {Interval = 45};
        private MethodInvoker completeSubmission;
        private string retainedDraft = "";
        private Rectangle currentWorkArea;
        private string previous = "";
        private string[] predictions = Array.Empty<string>();
        private string query = "";
        private List<string> candidates = new List<string>();
        private int selected;
        private bool ending;
        internal event Action Finished;

        internal SmartCompose(NeoSession session)
        {
            this.session = session;
            Text = "Neo · Smart Compose";
            FormBorderStyle = FormBorderStyle.FixedToolWindow;
            ShowInTaskbar = false;
            Icon = session.Icon;
            ImeMode = ImeMode.Disable;
            KeyPreview = true;
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(600, 244);
            StartPosition = FormStartPosition.Manual;

            submitTimer.Tick += delegate
            {
                submitTimer.Stop();
                var finish = completeSubmission;
                completeSubmission = null;
                if (finish != null) finish();
            };

            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4,
                Padding = new Padding(16, 12, 16, 12) };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            for (int i = 0; i < layout.RowCount; i++) layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            Controls.Add(layout);
            draftFont = new Font("Microsoft JhengHei UI", 16);
            result.Font = draftFont;
            result.Margin = new Padding(0, 0, 0, 12);
            candidateHost.Margin = new Padding(0, 0, 0, 8);
            status.Margin = new Padding(0, 2, 0, 10);
            layout.Controls.Add(result, 0, 0);
            layout.Controls.Add(candidateHost, 0, 1);
            layout.Controls.Add(status, 0, 2);

            popup = new CandidatePopup(Commit, MovePage, delegate { })
            {
                TopLevel = false, TopMost = false, EmbeddedComposition = true
            };
            candidateHost.Controls.Add(popup);
            copy = MakeButton("複製並收起", ConfirmCopy);
            insert = MakeButton("插入原欄", Confirm);
            insert.Visible = false;
            clear = MakeButton("清除", ClearComposition);
            cancel = MakeButton("取消", EndSession);
            layout.Controls.Add(Row(insert, copy, clear, cancel), 0, 3);
            UpdateResult();
            Search();
        }

        internal void Open(Rectangle workArea, string draft, string strokes = "", Func<string, bool> submit = null)
        {
            currentWorkArea = workArea;
            this.submit = retainedDraft.Length == 0 ? submit : null;
            insert.Visible = this.submit != null;
            if (insert is NeoButton) ((NeoButton)insert).Primary = true;
            if (copy is NeoButton) ((NeoButton)copy).Primary = this.submit == null;
            ClearComposition();
            bool recovering = retainedDraft.Length != 0;
            if (recovering)
            {
                draft = strokes = "";
                segments.Add(retainedDraft);
                retainedDraft = "";
            }
            if (draft.Length > 0) segments.Add(draft);
            if (segments.Count > 0)
            {
                UpdateResult();
                RefreshPredictions();
                Search();
            }
            if (strokes.Length != 0) { query = strokes; Search(); }
            ApplyTheme();
            var preferences = session.Preferences;
            popup.ShortcutHints = preferences.PageHint + "  ·  1–0 選字";
            int dpi;
            using (var graphics = CreateGraphics()) dpi = (int)Math.Round(graphics.DpiX);
            ClientSize = new Size(Math.Max(1, Math.Min(600 * dpi / 96, workArea.Width - (Width - ClientSize.Width))), ClientSize.Height);
            RenderCandidates();
            UpdateHint();
            Location = new Point(workArea.Left + Math.Max(0, (workArea.Width - Width) / 2),
                workArea.Top + Math.Max(0, (workArea.Height - Height) / 3));
            Show();
            Activate();
            result.Focus();
            if (PortableInput.GetForegroundWindow() != Handle)
            {
                if (recovering) retainedDraft = result.Text;
                EndSession();
            }
            else if (recovering)
                status.Text = "請先檢查原欄是否已收到文字，再決定是否複製草稿。";
        }

        private void ApplyTheme()
        {
            if (SystemInformation.HighContrast) return;
            var palette = NeoPalette.Current(session.PrecisionDark);
            BackColor = palette.Base;
            ForeColor = palette.Text;
            result.BackColor = palette.Surface;
            result.ForeColor = palette.Text;
            status.ForeColor = palette.Muted;
            foreach (var button in new[] {insert, copy, clear, cancel}.OfType<NeoButton>()) button.Style(palette);
            SetFrameColor(20, session.PrecisionDark ? 1 : 0);
            SetFrameColor(35, ColorTranslator.ToWin32(palette.Base));
            SetFrameColor(36, ColorTranslator.ToWin32(palette.Text));
            SetFrameColor(34, ColorTranslator.ToWin32(palette.Border));
        }

        private void SetFrameColor(int attribute, int color)
        {
            DwmSetWindowAttribute(Handle, attribute, ref color, sizeof(int));
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);

        protected override void Dispose(bool disposing)
        {
            if (disposing) submitTimer.Dispose();
            base.Dispose(disposing);
            if (disposing) draftFont.Dispose();
        }

        internal void Confirm()
        {
            if (submit == null) { ConfirmCopy(); return; }
            if (PortableInput.GetForegroundWindow() != Handle || !insert.Enabled) return;
            string draft = result.Text;
            var attempt = submit;
            submit = null;
            ending = true;
            Hide();
            // Deactivation can return before the other thread has restored its focused Edit.
            // Schedule one validation and insertion after the native focus handoff.
            completeSubmission = delegate { FinishSubmission(draft, attempt); };
            submitTimer.Start();
        }

        private void FinishSubmission(string draft, Func<string, bool> attempt)
        {
            bool confirmed = false;
            try
            {
                confirmed = attempt(draft);
            }
            finally
            {
                if (!confirmed) retainedDraft = draft;
                insert.Visible = false;
                ClearComposition();
                ending = false;
                if (Finished != null) Finished();
            }
        }

        internal bool HasRetainedDraft { get { return retainedDraft.Length != 0; } }

        private void ConfirmCopy()
        {
            if (PortableInput.GetForegroundWindow() == Handle &&
                TryCopy(data => Clipboard.SetDataObject(data, true, 3, 30))) EndSession();
        }

        internal void EndSession()
        {
            if (!Visible || ending) return;
            ending = true;
            try
            {
                submit = null;
                insert.Visible = false;
                ClearComposition();
                Hide();
            }
            finally { ending = false; }
            if (Finished != null) Finished();
        }

        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);
            EndSession();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                EndSession();
            }
            base.OnFormClosing(e);
        }

        protected override bool ProcessCmdKey(ref Message message, Keys key)
        {
            var button = ActiveControl as Button;
            if (button != null && button.Enabled && (key == Keys.Enter ||
                key == Keys.Space && session.Preferences.KeyFor(InputAction.Next) != Keys.Space))
            {
                button.PerformClick();
                return true;
            }
            return HandleKey(key) || base.ProcessCmdKey(ref message, key);
        }

        internal void AcceptQueuedStroke(char stroke)
        {
            if (stroke == '\0' || !Visible || PortableInput.GetForegroundWindow() != Handle) return;
            AddStroke(stroke);
        }

        private void AddStroke(char stroke)
        {
            if (stroke == 'p' || query == "p") query = "";
            if (query.Length < StrokeDictionary.MaximumCodeLength) query += stroke;
            Search();
        }

        private bool HandleKey(Keys key)
        {
            var preferences = session.Preferences;
            if (key == (Keys.Control | Keys.Enter)) { Confirm(); return true; }
            var digitKey = key & Keys.KeyCode;
            if ((key & Keys.Modifiers) == Keys.Control && digitKey >= Keys.D0 && digitKey <= Keys.D9)
            {
                int index = candidates.Count == 0 ? -1 : popup.IndexForDigit(digitKey - Keys.D0);
                if (index >= 0)
                {
                    Commit(index);
                    Confirm();
                }
                return true;
            }
            char stroke = preferences.StrokeFor(key);
            if (stroke != '\0') AddStroke(stroke);
            else if (key == preferences.KeyFor(InputAction.Cancel))
            {
                if (query.Length == 0) EndSession();
                else { query = ""; Search(); }
            }
            else if (key == preferences.KeyFor(InputAction.Erase) && (query.Length > 0 || segments.Count > 0))
            {
                if (query.Length > 0) query = query.Substring(0, query.Length - 1);
                else
                {
                    segments.RemoveAt(segments.Count - 1);
                    RefreshPredictions();
                    UpdateResult();
                }
                Search();
            }
            else if (candidates.Count == 0) return false;
            else if (key >= Keys.D0 && key <= Keys.D9) Commit(popup.IndexForDigit(key - Keys.D0));
            else if (preferences.Commits(key)) Commit(selected);
            else if (preferences.PageDirection(key) != 0) MovePage(preferences.PageDirection(key));
            else if (key == Keys.Up || key == Keys.Down)
            {
                selected = Math.Max(0, Math.Min(candidates.Count - 1, selected + (key == Keys.Up ? -1 : 1)));
                RenderCandidates();
            }
            else return false;
            return true;
        }

        private void RefreshPredictions()
        {
            string[] context = segments.AsEnumerable().Reverse()
                .TakeWhile(word => HongKongVocabulary.ContextTail(word).Length != 0).Take(6).Reverse().ToArray();
            previous = HongKongVocabulary.ContextTail(string.Concat(context));
            predictions = previous.Length == 0 ? Array.Empty<string>() :
                session.UsesCommitContext ? session.CommitSuggestions(previous, context) : session.Suggestions(previous);
        }

        private void Search()
        {
            candidates = query.Length == 0 ? predictions.ToList() :
                session.ContextualStrokeCandidates(query, previous, predictions);
            selected = 0;
            UpdateHint();
            RenderCandidates();
        }

        private void UpdateHint()
        {
            status.Text = query.Length != 0
                ? candidates.Count == 0 ? "沒有符合的候選 · " +
                    NeoPreferences.KeyLabel(session.Preferences.KeyFor(InputAction.Erase)) + " 刪除筆畫" :
                    "按數字選字 · " + NeoPreferences.KeyLabel(session.Preferences.KeyFor(InputAction.Cancel)) + " 清除筆畫"
                :
                segments.Count == 0 ? "輸入筆畫開始組字" :
                submit != null ? "Ctrl+Enter 插入原欄" : "Ctrl+Enter 複製 · 返回原欄後貼上";
        }

        private void RenderCandidates()
        {
            if (string.IsNullOrEmpty(popup.ShortcutHints)) popup.ShortcutHints = session.Preferences.PageHint;
            int width = Math.Max(1, ClientSize.Width - Controls[0].Padding.Horizontal);
            var bounds = new Rectangle(0, 0, width, Math.Max(220, Font.Height * 12));
            bool showCandidates = query.Length != 0 || candidates.Count != 0;
            candidateHost.Visible = showCandidates;
            if (showCandidates)
            {
                popup.Display(query, candidates, selected, bounds, Rectangle.Empty, true,
                    session.PrecisionDark, session.CandidateFontSize);
                candidateHost.Height = popup.Height;
            }
            else candidateHost.Height = 0;
            int lineHeight = result.Font.Height + 2;
            int draftHeight = TextRenderer.MeasureText(result.Text.Length == 0 ? "字" : result.Text,
                result.Font, new Size(Math.Max(1, width - 18), int.MaxValue),
                TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl | TextFormatFlags.NoPrefix).Height;
            result.Height = Math.Max(lineHeight * 2, Math.Min(lineHeight * 5, draftHeight + 12));
            result.ScrollBars = draftHeight + 12 > result.Height ? ScrollBars.Vertical : ScrollBars.None;
            result.SelectionStart = result.TextLength;
            result.ScrollToCaret();
            int height = candidateHost.Height + result.Height + status.PreferredHeight + copy.PreferredSize.Height +
                Controls[0].Padding.Vertical + result.Margin.Vertical + (showCandidates ? candidateHost.Margin.Vertical : 0) + status.Margin.Vertical + 12;
            if (ClientSize.Height != height) ClientSize = new Size(ClientSize.Width, height);
            clear.Enabled = query.Length > 0 || segments.Count > 0;
            copy.Enabled = insert.Enabled = query.Length == 0 && segments.Count > 0;
            if (Visible && !currentWorkArea.IsEmpty && Bottom > currentWorkArea.Bottom)
                Top = Math.Max(currentWorkArea.Top, currentWorkArea.Bottom - Height);
        }

        private void MovePage(int direction)
        {
            int next = popup.AdjacentPage(direction);
            if (next < 0) return;
            selected = next;
            RenderCandidates();
        }

        private void Commit(int index)
        {
            if (index < 0 || index >= candidates.Count) return;
            segments.Add(candidates[index]);
            RefreshPredictions();
            query = "";
            UpdateResult();
            Search();
        }

        private void ClearComposition()
        {
            segments.Clear();
            previous = "";
            predictions = Array.Empty<string>();
            query = "";
            UpdateResult();
            Search();
        }

        private void UpdateResult()
        {
            result.Text = string.Concat(segments);
            result.SelectionStart = result.TextLength;
        }

        private bool TryCopy(Action<DataObject> writeClipboard)
        {
            if (query.Length > 0)
            {
                status.Text = "請先選字，或用取消鍵清除待選筆畫。";
                return false;
            }
            if (result.TextLength == 0) return false;
            var data = new DataObject();
            data.SetData(DataFormats.UnicodeText, false, result.Text);
            using (var marker = new MemoryStream(new byte[4], writable: false))
            {
                data.SetData(ExcludeClipboardHistory, false, marker);
                try
                {
                    writeClipboard(data);
                    return true;
                }
                catch (ExternalException)
                {
                    status.Text = "剪貼簿暫時無法使用，請再按一次「複製並收起」。";
                    return false;
                }
            }
        }

        private Button MakeButton(string label, Action action)
        {
            Button button = SystemInformation.HighContrast ? new Button() : new NeoButton(null);
            button.Text = label;
            button.AutoSize = true;
            button.Click += delegate { action(); };
            return button;
        }

        private static FlowLayoutPanel Row(params Control[] controls)
        {
            var row = new FlowLayoutPanel {AutoSize = true, Dock = DockStyle.Top, WrapContents = false, Margin = new Padding(0)};
            row.Controls.AddRange(controls);
            return row;
        }

        internal static void SelfTest(NeoSession session, List<string> report)
        {
            var clock = Stopwatch.StartNew();
            using (var form = new SmartCompose(session))
            {
                var message = new Message();
                int writes = 0;
                Program.Require(!form.TryCopy(data => writes++), "Empty Smart Compose copy");
                Program.Require(!PortableInput.HandledKey(Keys.Q, false, false, session.Preferences) &&
                    !PortableInput.HandledKey(Keys.Q, true, true, session.Preferences), "Q is not a Direct shortcut");
                foreach (var step in new[] {new[] {"uoikuu", "有"}, new[] {"uoik", "冇"}, new[] {"p", "？"}})
                {
                    var cachedPredictions = form.predictions;
                    foreach (char stroke in step[0])
                    {
                        var key = session.Preferences.KeyFor((InputAction)"uiojklp".IndexOf(stroke));
                        Program.Require(form.ProcessCmdKey(ref message, key), "Smart Compose stroke " + stroke);
                    }
                    Program.Require(ReferenceEquals(form.predictions, cachedPredictions), "Stroke search reuses the same prediction snapshot");
                    int index = form.candidates.IndexOf(step[1]);
                    Program.Require(index >= 0, "Smart Compose candidate " + step[1]);
                    int next = form.popup.AdjacentPage(1);
                    if (next >= 0)
                    {
                        form.MovePage(1);
                        Program.Require(form.popup.FirstVisible == next, "Next candidate page");
                        form.MovePage(-1);
                        Program.Require(form.popup.FirstVisible == 0, "Previous candidate page");
                    }
                    while ((next = form.popup.AdjacentPage(1)) >= 0 && index >= next) form.MovePage(1);
                    var digit = Keys.D0 + ((index - form.popup.FirstVisible + 1) % StrokeDictionary.PageSize);
                    var selection = step[1] == "？" ? Keys.Control | digit : digit;
                    Program.Require(form.ProcessCmdKey(ref message, selection) && form.query.Length == 0, "Smart Compose selection");
                    if (step[1] == "有")
                        Program.Require(form.candidates.SequenceEqual(session.CommitSuggestions("有", new[] {"有"})),
                            "Smart Compose uses the shared commit suggestion result");
                }
                Program.Require(form.result.Text == "有冇？" && form.candidates.Count == 0, "Smart Compose draft and punctuation boundary");
                form.ProcessCmdKey(ref message, session.Preferences.KeyFor(InputAction.Horizontal));
                Program.Require(!form.TryCopy(data => writes++), "Smart Compose will not drop pending strokes on copy");
                form.ProcessCmdKey(ref message, Keys.Escape);
                Program.Require(form.query.Length == 0 && form.result.Text == "有冇？", "Escape cancels pending strokes only");
                Program.Require(!form.TryCopy(data => { throw new ExternalException(); }) && form.result.Text == "有冇？",
                    "Clipboard failure keeps the draft");
                Program.Require(form.TryCopy(data =>
                {
                    writes++;
                    Program.Require((string)data.GetData(DataFormats.UnicodeText, false) == "有冇？",
                        "Smart Compose Unicode clipboard payload");
                    Program.Require(data.GetData(ExcludeClipboardHistory, false) is MemoryStream, "Clipboard history exclusion");
                }) && writes == 1, "Smart Compose explicit copy only");
                form.ClearComposition();
                Program.Require(form.predictions.Length == 0 && form.previous.Length == 0, "Compose clear invalidates prediction context");
                Program.Require(form.result.TextLength == 0 && !form.copy.Enabled, "Clear Smart Compose");
            }
            report.Add("PASS: Smart Compose strokes, paging, selection, shared suggestions, cancel, Unicode copy payload and clipboard failure.");
            report.Add("Smart Compose form and synthetic draft (ms): " + clock.ElapsedMilliseconds +
                "; shared Transformer loaded: " + session.IsTransformerLoaded);
        }
    }
}
