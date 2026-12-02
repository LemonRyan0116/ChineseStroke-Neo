using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Windows.Forms;

[assembly: AssemblyTitle("T9 Stroke Neo")]
[assembly: AssemblyProduct("T9 Stroke Neo")]
[assembly: AssemblyVersion("0.5.5.0")]
[assembly: AssemblyFileVersion("0.5.5.0")]

namespace T9StrokeNeo
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            if (args.Length == 2 && args[0] == "--test-portable-host")
                return PortableSmoke.Host(args[1]);
            if (args.Length == 2 && args[0] == "--test-portable-direct")
                return PortableSmoke.Run(args[1]);
            if (args.Length == 3 && args[0] == "--rank-audit")
                return RankAudit.Run(args[1], args[2]);
            if (args.Length >= 2 && args[0] == "--self-test")
                return SelfTest(args[1], args.Length == 3 ? args[2] : null);

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            if (args.Any(arg => arg != "--read-only" && arg != "--portable-write" && arg != "--no-learning") ||
                (args.Contains("--read-only") && args.Contains("--portable-write")))
            {
                MessageBox.Show("用法：Neo.exe [--read-only | --portable-write] [--no-learning]", "T9 Stroke Neo");
                return 2;
            }
            try
            {
                using (var session = new NeoSession(args.Contains("--portable-write"), !args.Contains("--no-learning"),
                    preferencesReadOnly: args.Contains("--read-only")))
                using (var context = new ApplicationContext())
                using (var portable = new PortableInput(session, context.ExitThread))
                {
                    portable.StartAutomatic();
                    Application.Run(context);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "T9 Stroke Neo", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return 1;
            }
            return 0;
        }

        private static int SelfTest(string report, string personalPath)
        {
            try
            {
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                var entries = StrokeDictionary.LoadBuiltIn();
                var dictionary = new StrokeDictionary(entries);
                var results = new List<string>();
                foreach (string word in new[] {"呀", "今", "晚", "屌", "龍", "龘", "𨋢", "喺", "冇", "今晚"})
                {
                    var codes = dictionary.Codes(word);
                    Require(codes.Count > 0, "Missing " + word);
                    foreach (string code in codes)
                    {
                        var matches = dictionary.Candidates(code, null);
                        Require(matches.IndexOf(word) >= 0 && matches.IndexOf(word) < 10, "Not first-page " + word);
                    }
                    results.Add(word + " " + string.Join(" / ", codes));
                }
                Require(dictionary.WordCount > 90000, "Incomplete resource");
                Require(dictionary.Candidates("ol", null).Contains("人"), "Wildcard");
                Require(dictionary.Candidates("p", null)[9] == "：", "Punctuation order");
                var controls = new NeoPreferences();
                Require(PortableInput.HandledKey(Keys.J, false, false, controls) && !PortableInput.HandledKey(Keys.A, true, true, controls) &&
                    !PortableInput.HandledKey(Keys.Tab, true, true, controls) && !PortableInput.HandledKey(Keys.D1, false, false, controls) &&
                    PortableInput.HandledKey(Keys.D1, true, true, controls), "Portable key allow-list");
                Require(controls.PageDirection(Keys.Space) == 1 && !controls.Commits(Keys.Space) && controls.Commits(Keys.Enter) &&
                    !PortableInput.HandledKey(Keys.Space, false, false, controls), "Space pages only when there are candidates");
                var shift = new ShiftTap();
                shift.Observe(Keys.LShiftKey, true, false);
                shift.Observe(Keys.A, true, false);
                Require(!shift.Observe(Keys.LShiftKey, false, false), "Shift+A does not change mode");
                shift.Observe(Keys.RShiftKey, true, false);
                Require(shift.Observe(Keys.RShiftKey, false, false), "Shift tap changes mode");
                var work = new Rectangle(0, 0, 1200, 700);
                var popupSize = new Size(420, 42);
                Require(CandidatePopup.Place(work, new Rectangle(200, 15, 700, 36), popupSize, null) == new Point(200, 57) &&
                    CandidatePopup.Place(work, new Rectangle(600, 653, 10, 25), popupSize, null) == new Point(600, 605) &&
                    CandidatePopup.Place(work, Rectangle.Empty, popupSize, new Point(990, -40)) == new Point(780, 0),
                    "Candidate positioning below, above, and dragged on screen");
                var unicode = PortableInput.UnicodeEvents("喺𨋢");
                Require(unicode.Length == 6 && unicode[0].value.key.scan == '喺' && unicode[0].value.key.flags == 4 &&
                    unicode[1].value.key.flags == 6 && char.IsHighSurrogate((char)unicode[2].value.key.scan) &&
                    char.IsLowSurrogate((char)unicode[4].value.key.scan), "Unicode transport and supplementary plane");
                Require(System.Runtime.InteropServices.Marshal.SizeOf(typeof(PortableInput.Input)) == (IntPtr.Size == 8 ? 40 : 28),
                    "Win32 INPUT ABI");
                var matching = dictionary.Candidates("uiukuu", null);
                Require(matching[0] == "掃" && !matching.Contains("𘥢") && !matching.Contains("𘭠"), "HK candidate preference");
                Require(dictionary.Candidates("uiukuu", null, exactOnly: true).Contains("扫"), "Exact-only and variant availability");
                Require(dictionary.Codes("按鈕").Count > 1 && dictionary.Codes("揾到").Count > 0, "HK phrase variants");
                Require(dictionary.Candidates("uiukuu", null).Take(5).Contains("掃描"), "HK phrase prefix");
                Require(dictionary.Candidates("kiojjouiu", null).First() == "隱", "Screenshot prefix puts 隱 first");
                Require(dictionary.Codes("藏").Any(code => dictionary.Candidates(code, null).Take(10).Contains("藏")),
                    "藏 is available on the first page");
                foreach (string word in new[] {"選", "飯", "遲", "買", "搜", "鍵", "準", "瞓", "餸"})
                {
                    var code = dictionary.Codes(word).First();
                    var page = dictionary.Candidates(code, null).Take(10).ToArray();
                    Require(page.Contains(word), "Cold ranking for " + word);
                    results.Add(word + " " + code.ToUpperInvariant() + " = " + string.Join(" ", page));
                    var partial = code.Substring(0, code.Length - 2);
                    var partialPage = dictionary.Candidates(partial, null).Take(10).ToArray();
                    Require(partialPage.Contains(word), "Cold prefix ranking for " + word + ": " + string.Join(" ", partialPage));
                }
                var coldFixture = new StrokeDictionary(new[] {new Entry("𡉜", "ui"), new Entry("時", "uiuu"), new Entry("餸", "uiuuu")});
                Require(coldFixture.Candidates("ui", null).SequenceEqual(new[] {"餸", "時", "𡉜"}) &&
                    coldFixture.Candidates("ui", null, exactOnly: true).SequenceEqual(new[] {"𡉜"}),
                    "Common partial matches ahead of rare exact hits with exact-only still available");
                Require(HongKongVocabulary.Suggest("已經按")[0] == "鈕", "HK association");
                Require(HongKongVocabulary.Suggest("今晚")[0] == "有", "Longest context");
                string tail = HongKongVocabulary.ContextTail(HongKongVocabulary.ContextTail("我很") + "好");
                Require(tail == "很好" && HongKongVocabulary.Suggest(tail).First() == "呀" &&
                    HongKongVocabulary.Suggest("夜晚。").Length == 0, "Cantonese continuation across commits and punctuation break");
                Require(dictionary.Candidates("o", null, HongKongVocabulary.Suggest("按")).IndexOf("鈕") <
                    dictionary.Candidates("o", null).IndexOf("鈕"), "Contextual search promotion");
                results.Add("UIUKUU = " + string.Join(" ", matching.Take(10)));
                var learned = new Dictionary<string, int> {{"入", 2}};
                Require(dictionary.Candidates("oj", learned)[0] == "入", "Learning");
                using (var sample = new StringReader("[data]\nu 丁\nu 𨋢\np https://example.invalid\np $GO(x,y)"))
                    Require(StrokeDictionary.ReadPersonal(sample).Count == 2, "Import filtering");
                if (personalPath != null)
                {
                    using (var reader = new StreamReader(personalPath, new UTF8Encoding(false, true)))
                    {
                        var personal = StrokeDictionary.ReadPersonal(reader);
                        Require(personal.Count > 10000, "Personal table read");
                        results.Add("Personal mappings accepted: " + personal.Count);
                    }
                }
                CheckHistory();
                CheckPortableStorage();
                CheckPreferences();
                int[] expiredTarget;
                Require(!PortableInput.TryReadEditable(out expiredTarget, delegate
                {
                    throw new System.Windows.Automation.ElementNotAvailableException();
                }) && expiredTarget == null, "A removed Windows text field is rejected without throwing");
                using (var session = new NeoSession(false, false))
                using (var adapter = new PortableInput(session, delegate { }))
                {
                    Require(Application.OpenForms.Count == 0, "Portable startup does not construct an application form");
                    Require(session.ReverseRows("龘").Any(row => row.Length > 45), "Reverse lookup long code");
                    Require(session.ReverseRows("圖標和按").Count() == 4, "Reverse lookup decomposes unlisted phrase");
                    string settingsPreview = Environment.GetEnvironmentVariable("T9_NEO_TEST_SETTINGS_PREVIEW");
                    if (!string.IsNullOrEmpty(settingsPreview)) session.OpenSettings(settingsPreview);
                }
                results.Add("Built-in entries: " + entries.Count + ", unique items: " + dictionary.WordCount);
                results.Add("PASS");
                File.WriteAllLines(report, results, new UTF8Encoding(false));
                return 0;
            }
            catch (Exception ex)
            {
                File.WriteAllText(report, ex.ToString(), new UTF8Encoding(false));
                return 1;
            }
        }

        internal static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }

        private static void CheckHistory()
        {
            string path = Path.Combine(Path.GetTempPath(), "t9-neo-test-" + Guid.NewGuid().ToString("N") + ".tsv");
            try
            {
                var history = TypingHistory.Load(path);
                Require(history.Enabled, "Default learning");
                history.Record("今晚", "打機");
                history.Record("今晚", "食飯");
                history.Record("今晚", "打機");
                history.Record("晚。", "去");
                history.Save(path);
                history = TypingHistory.Load(path);
                Require(history.Counts["打機"] == 2, "Persisted counts");
                Require(history.Suggest("今晚", new[] {"有"})[0] == "打機", "Persisted two-character association");
                Require(history.Suggest("夜晚", new string[0])[0] == "打機", "Single-character association");
                Require(!history.Suggest("今晚", new string[0]).Contains("去"), "Punctuation breaks context");
                history.Enabled = false;
                history.Save(path);
                history = TypingHistory.Load(path);
                Require(!history.Enabled && !history.Record("今晚", "去") && history.Suggest("今晚", new[] {"有"})[0] == "有", "Persisted opt-out");
                history.Clear();
                history.Save(path);
                history = TypingHistory.Load(path);
                Require(history.Counts.Count == 0, "Persisted reset");
            }
            finally { if (File.Exists(path)) File.Delete(path); }
        }

        private static void CheckPreferences()
        {
            string path = Path.Combine(Path.GetTempPath(), "neo-preferences-" + Guid.NewGuid().ToString("N") + ".txt");
            try
            {
                Require(!NeoPreferences.Load(path).FollowFocus && !File.Exists(path), "Preference defaults do not write");
                new NeoPreferences {Theme = 0, CandidateSize = 2, FollowFocus = true, TapShift = false,
                    SpacePages = false, TabCommits = true, AutoActivate = false}.Save(path);
                var preferences = NeoPreferences.Load(path);
                Require(preferences.Theme == 0 && preferences.CandidateSize == 2 && preferences.FollowFocus &&
                    !preferences.TapShift && !preferences.SpacePages && preferences.TabCommits && !preferences.AutoActivate &&
                    preferences.Commits(Keys.Space) && preferences.Commits(Keys.Tab),
                    "Theme, size and focus preferences round trip");
                preferences.Theme = 1;
                preferences.Save(path);
                Require(NeoPreferences.Load(path).Theme == 1, "Existing preferences replaced atomically");
            }
            finally { if (File.Exists(path)) File.Delete(path); }
        }

        private static void CheckPortableStorage()
        {
            string directory = Path.Combine(Path.GetTempPath(), "neo-storage-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            string history = Path.Combine(directory, "typing-history.tsv");
            try
            {
                using (var session = new NeoSession(false, true, directory))
                {
                    for (int i = 0; i < 12; i++) session.LearnCommit("今晚", "打機");
                    Require(session.Suggestions("今晚").First() == "打機" &&
                        Directory.GetFileSystemEntries(directory).Length == 0, "Session learns without storing");
                }
                using (var writable = new NeoSession(true, true, directory))
                {
                    for (int i = 0; i < 10; i++) writable.LearnCommit("今晚", "打機");
                    Require(File.Exists(history), "Explicit portable storage");
                }
                using (var disabled = new NeoSession(false, false, directory))
                    Require(disabled.Suggestions("今晚").First() == "有", "No-learning ignores persisted preferences");
                File.Delete(history);
                Directory.CreateDirectory(history);
                using (var unavailable = new NeoSession(true, true, directory))
                {
                    for (int i = 0; i < 20; i++) unavailable.LearnCommit("今晚", "打機");
                    Require(unavailable.StorageStatus.Contains("本次改用唯讀") &&
                        unavailable.Suggestions("今晚").First() == "打機" &&
                        Directory.GetFileSystemEntries(directory).Length == 1, "Write error falls back to memory");
                }
            }
            finally
            {
                if (File.Exists(history)) File.Delete(history);
                if (Directory.Exists(history)) Directory.Delete(history);
                Directory.Delete(directory);
            }
        }
    }

    internal sealed class NeoSession : IDisposable
    {
        private static readonly Dictionary<char, string> Glyphs = new Dictionary<char, string> {
            {'u', "一"}, {'i', "丨"}, {'o', "丿"}, {'j', "丶"}, {'k', "乛"}, {'l', "＊"}, {'p', "標點"}
        };
        private readonly TypingHistory history;
        private string historyPath;
        private int pendingHistory;
        private readonly List<Entry> builtIn;
        private readonly StrokeDictionary builtInDictionary;
        private StrokeDictionary dictionary;
        private Color controlFill, controlBorder, controlHover, controlIcon;
        private Color background, foreground, candidateSurface;
        private readonly Font font = new Font("Microsoft JhengHei UI", 10);
        private readonly Font sectionFont;
        internal Icon Icon { get; private set; }

        private readonly bool disableLearning;
        private string historyStatus;
        private readonly NeoPreferences preferences;
        private readonly string preferencesPath;
        private readonly bool preferencesReadOnly;

        internal NeoSession(bool persist = false, bool learning = true, string portableDirectory = null,
            bool preferencesReadOnly = false)
        {
            builtIn = StrokeDictionary.LoadBuiltIn();
            dictionary = builtInDictionary = new StrokeDictionary(builtIn);
            using (var icon = Assembly.GetExecutingAssembly().GetManifestResourceStream("NeoIcon"))
                Icon = new Icon(icon);
            sectionFont = new Font(font, FontStyle.Bold);
            string portableHistory = Path.Combine(portableDirectory ?? AppDomain.CurrentDomain.BaseDirectory, "typing-history.tsv");
            preferencesPath = Path.Combine(Path.GetDirectoryName(portableHistory), "neo-preferences.txt");
            this.preferencesReadOnly = preferencesReadOnly;
            try { preferences = NeoPreferences.Load(preferencesPath); }
            catch (IOException) { preferences = new NeoPreferences(); }
            catch (UnauthorizedAccessException) { preferences = new NeoPreferences(); }
            catch (DecoderFallbackException) { preferences = new NeoPreferences(); }
            historyPath = persist && learning ? portableHistory : null;
            disableLearning = !learning;
            bool historyUnavailable = false;
            try { history = TypingHistory.Load(learning ? portableHistory : null); }
            catch (Exception ex)
            {
                if (!(ex is IOException || ex is UnauthorizedAccessException || ex is DecoderFallbackException)) throw;
                history = new TypingHistory();
                historyPath = null;
                historyUnavailable = true;
            }
            if (disableLearning) history.Enabled = false;
            historyStatus = historyUnavailable ? "個人字頻讀取失敗 · 工作階段模式" :
                disableLearning ? "唯讀 · 已停用學習" :
                historyPath == null ? "唯讀 · 只在工作階段學習" : "便攜儲存 · 使用程式資料夾";
        }

        internal string StorageStatus { get { return historyStatus; } }
        internal bool FollowFocus { get { return preferences.FollowFocus; } }
        internal NeoPreferences Preferences { get { return preferences; } }
        internal bool PrecisionDark { get { return preferences.Theme == 1; } }
        internal int CandidateFontSize { get { return 12 + preferences.CandidateSize * 3; } }

        internal void OpenSettings() { OpenSettings(null); }

        internal void OpenSettings(string preview)
        {
            ApplyTheme();
            using (var dialog = new Form {Text = "T9 Stroke Neo · 設定", StartPosition = FormStartPosition.CenterScreen,
                FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false,
                ClientSize = new Size(594, 480), Font = font, AutoScaleMode = AutoScaleMode.Dpi,
                ShowInTaskbar = true, BackColor = background, ForeColor = foreground, Icon = Icon})
            {
                var layout = new TableLayoutPanel {Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4,
                    Padding = new Padding(18)};
                layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
                layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                var panel = SettingsPanel();
                var tools = SettingsPanel();
                var body = new Panel {Dock = DockStyle.Fill, BackColor = candidateSurface};
                body.Controls.Add(tools);
                body.Controls.Add(panel);
                tools.Hide();
                var nav = Row();
                nav.Margin = new Padding(0, 0, 0, 8);
                nav.Controls.Add(CreateButton("輸入與外觀", delegate { tools.Hide(); panel.Show(); }, "settings"));
                nav.Controls.Add(CreateButton("字庫與反查", delegate { panel.Hide(); tools.Show(); }, "search"));
                layout.Controls.Add(Section("T9 Stroke Neo 設定"), 0, 0);
                layout.Controls.Add(nav, 0, 1);
                layout.Controls.Add(body, 0, 2);
                var lightTheme = new RadioButton {Text = "淺色", AutoSize = true, Checked = !PrecisionDark};
                var darkTheme = new RadioButton {Text = "深色", AutoSize = true, Checked = PrecisionDark};
                var themeChoices = Row();
                themeChoices.Controls.Add(lightTheme);
                themeChoices.Controls.Add(darkTheme);
                var fontChoice = new NeoChoice("候選字級", 132, preferences.CandidateSize, "標準字級", "大字級", "特大字級");
                var follow = new CheckBox {Text = "啟用後跟隨已驗證的文字欄", AutoSize = true, Checked = FollowFocus};
                var tapShift = new CheckBox {Text = "單按 Shift 切換中英文", AutoSize = true, Checked = preferences.TapShift};
                var automatic = new CheckBox {Text = "啟動後自動跟隨可輸入的文字欄", AutoSize = true, Checked = preferences.AutoActivate};
                follow.Text = "手動啟用後跟隨文字欄";
                follow.Visible = !automatic.Checked;
                automatic.CheckedChanged += delegate { follow.Visible = !automatic.Checked; };
                var spaceChoice = new NeoChoice("Space 功能", 175, preferences.SpacePages ? 0 : 1, "翻到下一頁", "提交選中字詞");
                var commitChoice = new NeoChoice("提交選中字詞", 132, preferences.TabCommits ? 1 : 0, "Enter", "Tab");
                var remember = new CheckBox {Text = "儲存這些設定到 Neo 資料夾", AutoSize = true, Enabled = !preferencesReadOnly};
                var accept = new NeoButton(null) {Text = "套用", DialogResult = DialogResult.OK, AutoSize = true};
                var cancel = new NeoButton(null) {Text = "取消", DialogResult = DialogResult.Cancel, AutoSize = true};
                var actions = Row();
                actions.Margin = new Padding(0, 9, 0, 0);
                actions.Controls.Add(remember);
                actions.Controls.Add(accept);
                actions.Controls.Add(cancel);
                panel.Controls.Add(Section("啟動與操作"));
                panel.Controls.Add(automatic);
                panel.Controls.Add(follow);
                panel.Controls.Add(tapShift);
                panel.Controls.Add(SettingsPair("Space 鍵", spaceChoice, "提交鍵", commitChoice));
                panel.Controls.Add(new Label {Text = "Esc 收起候選窗 · Ctrl+Alt+J 暫停／恢復直接輸入", AutoSize = true});
                panel.Controls.Add(Section("候選窗"));
                panel.Controls.Add(SettingsPair("主題", themeChoices, "字級", fontChoice));
                var complete = new CheckBox {Text = "只顯示完整筆畫碼", AutoSize = true, Checked = preferences.CompleteCodesOnly};
                panel.Controls.Add(complete);
                PopulateDictionarySettings(dialog, tools);
                layout.Controls.Add(actions, 0, 3);
                dialog.Controls.Add(layout);
                dialog.AcceptButton = accept;
                dialog.CancelButton = cancel;
                StyleButtons(dialog);
                if (preview != null)
                {
                    dialog.Opacity = 0;
                    dialog.Show();
                    using (var bitmap = new Bitmap(dialog.Width, dialog.Height))
                    {
                        dialog.DrawToBitmap(bitmap, new Rectangle(0, 0, dialog.Width, dialog.Height));
                        bitmap.Save(preview, System.Drawing.Imaging.ImageFormat.Png);
                    }
                    return;
                }
                if (dialog.ShowDialog() != DialogResult.OK) return;
                preferences.Theme = darkTheme.Checked ? 1 : 0;
                preferences.CandidateSize = fontChoice.SelectedIndex;
                preferences.FollowFocus = follow.Checked;
                preferences.TapShift = tapShift.Checked;
                preferences.SpacePages = spaceChoice.SelectedIndex == 0;
                preferences.TabCommits = commitChoice.SelectedIndex == 1;
                preferences.AutoActivate = automatic.Checked;
                preferences.CompleteCodesOnly = complete.Checked;
                if (!remember.Checked) return;
                try { preferences.Save(preferencesPath); }
                catch (IOException) { MessageBox.Show("未能寫入設定。今次仍已套用。", "T9 Stroke Neo"); }
                catch (UnauthorizedAccessException) { MessageBox.Show("未能寫入設定。今次仍已套用。", "T9 Stroke Neo"); }
            }
        }

        private static FlowLayoutPanel SettingsPanel()
        {
            return new FlowLayoutPanel {Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown,
                WrapContents = false, Padding = new Padding(14, 3, 14, 10), AutoScroll = true};
        }

        private static FlowLayoutPanel SettingsPair(string first, Control firstChoice, string second, Control secondChoice)
        {
            var row = Row();
            row.Controls.Add(new Label {Text = first, AutoSize = true, Margin = new Padding(3, 7, 3, 3)});
            row.Controls.Add(firstChoice);
            row.Controls.Add(new Label {Text = second, AutoSize = true, Margin = new Padding(9, 7, 3, 3)});
            row.Controls.Add(secondChoice);
            return row;
        }

        private void PopulateDictionarySettings(Form dialog, FlowLayoutPanel panel)
        {
            var input = new TextBox {Width = 240, MaxLength = 64, AccessibleName = "筆畫反查字詞",
                BackColor = background, ForeColor = foreground};
            var result = new TextBox {ReadOnly = true, Multiline = true, ScrollBars = ScrollBars.Vertical,
                Width = 480, Height = 82, AccessibleName = "筆畫反查結果", BackColor = background, ForeColor = foreground};
            Action search = delegate
            {
                string text = input.Text.Trim();
                result.Lines = ReverseRows(text).ToArray();
                if (result.TextLength == 0) result.Text = text.Length == 0 ? "請輸入要查的字詞。" : "目前字庫未收錄這個字詞。";
            };
            input.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.KeyCode != Keys.Enter) return;
                e.SuppressKeyPress = true;
                search();
            };
            var searchRow = Row();
            searchRow.Controls.Add(input);
            searchRow.Controls.Add(CreateButton("查字", search, "search"));
            var note = new Label {Text = DictionaryCount(), AutoSize = true};
            var dataRow = Row();
            dataRow.Controls.Add(CreateButton("載入字表", delegate { note.Text = ImportTable(dialog) ?? note.Text; }, "file"));
            var remove = CreateButton("卸載個人字表", delegate {
                UnloadPersonalTable();
                note.Text = DictionaryCount();
            });
            dataRow.Controls.Add(remove);
            dataRow.Controls.Add(CreateButton("字庫授權", delegate { ShowNotices(dialog); }));
            var learner = new CheckBox {Text = "記住選字及接字", Checked = history.Enabled, Enabled = !disableLearning, AutoSize = true};
            learner.CheckedChanged += delegate { history.Enabled = learner.Checked; SaveHistory(); };
            panel.Controls.Add(Section("筆畫反查"));
            panel.Controls.Add(searchRow);
            panel.Controls.Add(result);
            panel.Controls.Add(Section("本機字庫與學習"));
            panel.Controls.Add(dataRow);
            panel.Controls.Add(learner);
            panel.Controls.Add(CreateButton("清除學習記錄", delegate
            {
                if (MessageBox.Show(dialog, "清除選字及接字記錄？", "T9 Stroke Neo", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
                history.Clear(); SaveHistory();
                note.Text = "已清除選字及接字記錄";
            }, "reset"));
            panel.Controls.Add(note);
        }

        internal List<string> PortableCandidates(string strokes, string previous)
        {
            return dictionary.Candidates(strokes, history.Enabled ? history.Counts : null, Suggestions(previous), preferences.CompleteCodesOnly);
        }

        internal string[] Suggestions(string previous)
        {
            return history.Suggest(previous, HongKongVocabulary.Suggest(previous))
                .Where(word => dictionary.Codes(word).Count > 0).ToArray();
        }

        internal void LearnCommit(string previous, string word)
        {
            if (history.Record(previous, word) && historyPath != null && ++pendingHistory >= 10)
                SaveHistory();
        }

        private static FlowLayoutPanel Row()
        {
            return new FlowLayoutPanel {AutoSize = true, Dock = DockStyle.Top, WrapContents = false, Margin = new Padding(0)};
        }
        private Label Section(string text)
        {
            return new Label {Text = text, AutoSize = true, Font = sectionFont, Margin = new Padding(3, 12, 3, 3)};
        }
        private static void SetButton(Button button, string text, Action action)
        {
            button.Text = text;
            button.AutoSize = true;
            button.Padding = new Padding(3, 0, 3, 0);
            button.Click += delegate { action(); };
        }
        private static Button CreateButton(string label, Action action, string icon = null)
        {
            var button = new NeoButton(icon);
            SetButton(button, label, action);
            return button;
        }

        private static string ShowStrokes(string code) { return string.Concat(code.Select(key => Glyphs[key])); }

        private void ApplyTheme()
        {
            bool dark = PrecisionDark;
            bool contrast = SystemInformation.HighContrast;
            background = contrast ? SystemColors.Control : dark ? Color.FromArgb(23, 37, 41) : Color.FromArgb(243, 238, 230);
            foreground = contrast ? SystemColors.ControlText : dark ? Color.FromArgb(239, 242, 240) : Color.FromArgb(40, 55, 62);
            candidateSurface = contrast ? SystemColors.Window : dark ? Color.FromArgb(35, 48, 53) : Color.FromArgb(207, 224, 221);
            controlFill = contrast ? SystemColors.Control : dark ? Color.FromArgb(58, 76, 89) : Color.FromArgb(249, 247, 237);
            controlBorder = contrast ? SystemColors.ControlDark : dark ? Color.FromArgb(119, 146, 151) : Color.FromArgb(174, 193, 184);
            controlHover = contrast ? SystemColors.ControlLight : dark ? Color.FromArgb(74, 98, 109) : Color.FromArgb(218, 234, 224);
            controlIcon = contrast ? SystemColors.ControlText : dark ? Color.FromArgb(159, 221, 218) : Color.FromArgb(35, 101, 100);
        }

        private void StyleButtons(Control root)
        {
            foreach (Control child in root.Controls)
            {
                var button = child as NeoButton;
                if (button != null) button.Palette(controlFill, controlBorder, controlHover, foreground, controlIcon);
                else StyleButtons(child);
            }
        }

        private void SaveHistory()
        {
            if (historyPath == null) return;
            try { history.Save(historyPath); pendingHistory = 0; }
            catch (IOException) { DowngradeStorage(); }
            catch (UnauthorizedAccessException) { DowngradeStorage(); }
        }

        private void DowngradeStorage()
        {
            historyPath = null;
            pendingHistory = 0;
            historyStatus = "儲存不可用 · 本次改用唯讀";
        }

        internal IEnumerable<string> ReverseRows(string text)
        {
            var codes = dictionary.Codes(text);
            if (codes.Count > 0) return codes.Select(code => ShowStrokes(code) + "  " + code.ToUpperInvariant());
            return HongKongVocabulary.Elements(text).Take(8).SelectMany(word =>
                dictionary.Codes(word).Take(1).Select(code => word + "  " + ShowStrokes(code) + "  " + code.ToUpperInvariant()));
        }

        private string DictionaryCount() { return string.Format("{0:N0} 個字詞", dictionary.WordCount); }

        private void UnloadPersonalTable() { dictionary = builtInDictionary; }

        private string ImportTable(IWin32Window owner)
        {
            using (var picker = new OpenFileDialog {Filter = "Yong 字表 (*.txt)|*.txt", CheckFileExists = true, RestoreDirectory = true})
            {
                if (picker.ShowDialog(owner) != DialogResult.OK) return null;
                try
                {
                    if (new FileInfo(picker.FileName).Length > 8 * 1024 * 1024) throw new InvalidDataException("檔案超過 8 MB。");
                    List<Entry> personal;
                    using (var reader = new StreamReader(picker.FileName, new UTF8Encoding(false, true)))
                        personal = StrokeDictionary.ReadPersonal(reader);
                    dictionary = new StrokeDictionary(personal.Concat(builtIn));
                    return string.Format("已載入 {0:N0} 筆個人資料。", personal.Count);
                }
                catch (IOException ex) { return "載入失敗。" + ex.Message; }
                catch (InvalidDataException ex) { return "載入失敗。" + ex.Message; }
                catch (UnauthorizedAccessException ex) { return "載入失敗。" + ex.Message; }
                catch (DecoderFallbackException ex) { return "載入失敗。" + ex.Message; }
            }
        }

        private void ShowNotices(IWin32Window owner)
        {
            using (var dialog = new Form {Text = "字庫來源與授權", Width = 700, Height = 545, StartPosition = FormStartPosition.CenterParent})
            {
                var text = new TextBox {Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Font = font};
                using (var notices = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("StrokeNotices")))
                using (var license = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("StrokeLicense")))
                    text.Text = (notices.ReadToEnd() + "\n\n" + license.ReadToEnd()).Replace("\r\n", "\n").Replace("\n", Environment.NewLine);
                dialog.Controls.Add(text);
                dialog.ShowDialog(owner);
            }
        }

        public void Dispose()
        {
            if (pendingHistory > 0) SaveHistory();
            Icon.Dispose();
            sectionFont.Dispose();
            font.Dispose();
        }
    }
}
