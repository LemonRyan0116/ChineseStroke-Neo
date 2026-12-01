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
[assembly: AssemblyVersion("0.5.0.0")]
[assembly: AssemblyFileVersion("0.5.0.0")]

namespace T9StrokeNeo
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            if (args.Length >= 2 && args[0] == "--self-test")
                return SelfTest(args[1], args.Length == 3 ? args[2] : null);

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            try { Application.Run(new Composer()); }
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
                var matching = dictionary.Candidates("uiukuu", null);
                Require(matching[0] == "掃" && !matching.Contains("𘥢") && !matching.Contains("𘭠"), "HK candidate preference");
                Require(dictionary.Candidates("uiukuu", null, exactOnly: true).Contains("扫"), "Exact-only and variant availability");
                Require(dictionary.Codes("按鈕").Count > 1 && dictionary.Codes("揾到").Count > 0, "HK phrase variants");
                Require(dictionary.Candidates("uiukuu", null).Take(5).Contains("掃描"), "HK phrase prefix");
                Require(HongKongVocabulary.Suggest("已經按")[0] == "鈕", "HK association");
                Require(HongKongVocabulary.Suggest("今晚")[0] == "有", "Longest context");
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
                using (var window = new Composer(false) {ShowInTaskbar = false, Opacity = 0})
                {
                    window.Show();
                    Application.DoEvents();
                    window.CheckInteractions();
                    string preview = Environment.GetEnvironmentVariable("T9_NEO_TEST_PREVIEW");
                    if (!string.IsNullOrEmpty(preview)) window.SaveTestPreview(preview);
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
    }

    internal sealed class Composer : Form
    {
        private static readonly string[] KeyLabels = {"U 橫", "I 豎", "O 撇", "J 點／捺", "K 折", "L 萬用", "P 標點"};
        private static readonly Dictionary<char, string> Glyphs = new Dictionary<char, string> {
            {'u', "一"}, {'i', "丨"}, {'o', "丿"}, {'j', "丶"}, {'k', "乛"}, {'l', "＊"}, {'p', "標點"}
        };
        private readonly TextBox output = new TextBox(), lookup = new TextBox();
        private readonly Label composition = new Label(), status = new Label(), pageLabel = new Label(), countLabel = new Label();
        private readonly ComboBox theme = new ComboBox(), size = new ComboBox();
        private readonly TableLayoutPanel candidateBar = new TableLayoutPanel();
        private readonly FlowLayoutPanel reverseBar = new FlowLayoutPanel();
        private readonly ToolTip candidateHint = new ToolTip();
        private readonly Button mode = new NeoButton(null), prev = new Button(), next = new Button(), unload = new NeoButton(null);
        private readonly CheckBox learn = new CheckBox(), exact = new CheckBox();
        private readonly CandidateButton[] candidateButtons = new CandidateButton[StrokeDictionary.PageSize];
        private readonly TypingHistory history;
        private readonly string historyPath;
        private int pendingHistory;
        private readonly List<Entry> builtIn;
        private readonly StrokeDictionary builtInDictionary;
        private StrokeDictionary dictionary;
        private string query = "";
        private List<string> candidates = new List<string>();
        private int page, active;
        private bool chinese = true;
        private Font candidateFont;
        private readonly TableLayoutPanel candidatePanel = new TableLayoutPanel();
        private readonly FlowLayoutPanel sidebar = new FlowLayoutPanel();
        private Color controlFill, controlBorder, controlHover, controlIcon;
        private Color candidateSurface, candidateText, activeSurface, activeText, accent;

        internal Composer(bool persist = true)
        {
            builtIn = StrokeDictionary.LoadBuiltIn();
            dictionary = builtInDictionary = new StrokeDictionary(builtIn);
            Text = "T9 Stroke Neo 0.5";
            using (var icon = Assembly.GetExecutingAssembly().GetManifestResourceStream("NeoIcon"))
                Icon = new Icon(icon);
            historyPath = persist ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "T9 Stroke Neo", "typing-history.tsv") : null;
            bool historyUnavailable = false;
            try { history = TypingHistory.Load(historyPath); }
            catch (Exception ex)
            {
                if (!(ex is IOException || ex is UnauthorizedAccessException || ex is DecoderFallbackException)) throw;
                history = new TypingHistory();
                historyPath = null;
                historyUnavailable = true;
            }
            Font = new Font("Microsoft JhengHei UI", 10);
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(1120, 650);
            MinimumSize = new Size(950, 570);
            StartPosition = FormStartPosition.CenterScreen;

            var layout = new TableLayoutPanel {Dock = DockStyle.Fill, Padding = new Padding(18), ColumnCount = 2, RowCount = 2};
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 68));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 32));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            Controls.Add(layout);

            var heading = Row();
            heading.Controls.Add(new Label {Text = "T9 Stroke Neo", AutoSize = true, Font = new Font(Font.FontFamily, 21, FontStyle.Bold)});
            heading.Controls.Add(new Label {Text = "香港繁體筆畫", AutoSize = true, Margin = new Padding(12, 12, 14, 0)});
            theme.AccessibleName = "外觀";
            Populate(theme, "暖霧", "藍灰");
            size.AccessibleName = "候選字級";
            Populate(size, "標準字級", "大字級", "特大字級");
            heading.Controls.Add(theme);
            heading.Controls.Add(size);
            layout.Controls.Add(heading, 0, 0);
            layout.SetColumnSpan(heading, 2);

            var left = new TableLayoutPanel {ColumnCount = 1, RowCount = 6, Dock = DockStyle.Fill, Margin = new Padding(0, 10, 12, 0)};
            left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            left.RowStyles.Add(new RowStyle(SizeType.Absolute, 74));
            left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            left.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.Controls.Add(left, 0, 1);
            var display = Row();
            SetButton(mode, "中", delegate { ToggleMode(); });
            composition.AutoSize = true;
            display.Controls.Add(mode);
            display.Controls.Add(CreateButton("標點", delegate { AddStroke('p'); output.Focus(); }, "mark"));
            display.Controls.Add(CreateButton("查字", delegate { lookup.Focus(); lookup.SelectAll(); }, "search"));
            Button pin = null;
            pin = CreateButton("置頂", delegate { TopMost = !TopMost; pin.Text = TopMost ? "已置頂" : "置頂"; }, "pin");
            display.Controls.Add(pin);
            left.Controls.Add(display, 0, 0);

            candidatePanel.ColumnCount = 2;
            candidatePanel.RowCount = 2;
            candidatePanel.Dock = DockStyle.Fill;
            candidatePanel.Padding = new Padding(8, 5, 6, 5);
            candidatePanel.Margin = new Padding(3, 5, 3, 3);
            candidatePanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            candidatePanel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 62));
            candidatePanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 22));
            candidatePanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            composition.Margin = new Padding(5, 3, 3, 1);
            candidatePanel.Controls.Add(composition, 0, 0);
            candidatePanel.SetColumnSpan(composition, 2);
            candidateBar.Dock = DockStyle.Fill;
            candidateBar.Margin = new Padding(0);
            candidateBar.ColumnCount = candidateButtons.Length;
            candidateBar.RowCount = 1;
            candidateBar.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            candidateBar.GrowStyle = TableLayoutPanelGrowStyle.FixedSize;
            for (int i = 0; i < candidateButtons.Length; i++)
            {
                int slot = i;
                candidateBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 1));
                var choice = new CandidateButton(candidateHint);
                choice.Click += delegate { SelectCandidate(page * StrokeDictionary.PageSize + slot); };
                candidateButtons[i] = choice;
                candidateBar.Controls.Add(choice, i, 0);
            }
            var navigation = Row();
            SetButton(prev, "‹", delegate { MovePage(-1); output.Focus(); });
            SetButton(next, "›", delegate { MovePage(1); output.Focus(); });
            prev.AccessibleName = "上一頁";
            next.AccessibleName = "下一頁";
            foreach (var arrow in new[] {prev, next})
            {
                arrow.AutoSize = false;
                arrow.Size = new Size(27, 26);
                arrow.Margin = new Padding(1);
            }
            navigation.Controls.Add(prev); navigation.Controls.Add(next);
            candidatePanel.Controls.Add(candidateBar, 0, 1);
            candidatePanel.Controls.Add(navigation, 1, 1);
            left.Controls.Add(candidatePanel, 0, 1);
            var pager = Row();
            pageLabel.AutoSize = true;
            pageLabel.Margin = new Padding(5, 6, 10, 0);
            pager.Controls.Add(pageLabel);
            exact.Text = "只顯示完整碼";
            exact.AutoSize = true;
            exact.CheckedChanged += delegate { Search(); output.Focus(); };
            pager.Controls.Add(exact);
            left.Controls.Add(pager, 0, 2);

            output.Multiline = true;
            output.AcceptsReturn = true;
            output.ScrollBars = ScrollBars.Vertical;
            output.AccessibleName = "文字區";
            output.Font = new Font(Font.FontFamily, 14);
            output.Dock = DockStyle.Fill;
            output.TextChanged += delegate { if (query.Length > 0 || candidates.Count > 0) Reset(); };
            output.Margin = new Padding(3, 10, 3, 10);
            left.Controls.Add(output, 0, 3);
            var actions = Row();
            actions.Controls.Add(CreateButton("複製文字", CopyOutput, "copy"));
            actions.Controls.Add(CreateButton("清空", delegate { output.Clear(); Reset(); status.Text = "已清空"; output.Focus(); }, "clear"));
            left.Controls.Add(actions, 0, 4);
            status.AutoSize = true;
            status.Text = historyUnavailable ? "選字記憶暫時只在本次開啟期間有效。" : "在文字區按 O J 1 試打「人」。";
            left.Controls.Add(status, 0, 5);

            sidebar.Dock = DockStyle.Fill;
            sidebar.FlowDirection = FlowDirection.TopDown;
            sidebar.WrapContents = false;
            sidebar.AutoScroll = true;
            sidebar.Padding = new Padding(12, 8, 0, 0);
            layout.Controls.Add(sidebar, 1, 1);
            sidebar.Controls.Add(Section("筆畫鍵"));
            var keys = new TableLayoutPanel {Width = 252, Height = 105, ColumnCount = 3, RowCount = 3};
            for (int i = 0; i < 3; i++)
            {
                keys.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / 3));
                keys.RowStyles.Add(new RowStyle(SizeType.Percent, 100f / 3));
            }
            foreach (string label in KeyLabels)
            {
                char code = char.ToLowerInvariant(label[0]);
                keys.Controls.Add(CreateButton(label, delegate { AddStroke(code); output.Focus(); }));
            }
            sidebar.Controls.Add(keys);
            sidebar.Controls.Add(new Label {AutoSize = true, Text = "1–9／0 選字  ·  空白鍵提交\n↑／↓ 選候選  ·  −／= 翻頁\nEsc 取消  ·  Ctrl＋空白鍵切換"});
            sidebar.Controls.Add(Section("筆畫反查"));
            var search = Row();
            lookup.Width = 156;
            lookup.MaxLength = 64;
            lookup.AccessibleName = "反查字詞";
            lookup.KeyDown += delegate(object sender, KeyEventArgs e) {
                if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; ShowReverse(); }
            };
            search.Controls.Add(lookup);
            search.Controls.Add(CreateButton("查", ShowReverse));
            sidebar.Controls.Add(search);
            reverseBar.Width = 252;
            reverseBar.Height = 78;
            reverseBar.AutoScroll = true;
            sidebar.Controls.Add(reverseBar);
            sidebar.Controls.Add(Section("個人化"));
            countLabel.AutoSize = true;
            sidebar.Controls.Add(countLabel);
            learn.Text = "記住選字及接字";
            learn.AutoSize = true;
            learn.Checked = history.Enabled;
            learn.CheckedChanged += delegate { history.Enabled = learn.Checked; RefreshSuggestions(); SaveHistory(); };
            sidebar.Controls.Add(learn);
            sidebar.Controls.Add(CreateButton("清除學習記錄", delegate { history.Clear(); RefreshSuggestions(); SaveHistory(); status.Text = "已清除選字和接字記憶"; }, "reset"));
            var dataButtons = Row();
            dataButtons.Controls.Add(CreateButton("載入字表", ImportTable, "file"));
            SetButton(unload, "卸載", delegate { SetDictionary(builtInDictionary); unload.Enabled = false; });
            unload.Enabled = false;
            dataButtons.Controls.Add(unload);
            dataButtons.Controls.Add(CreateButton("來源", ShowNotices));
            sidebar.Controls.Add(dataButtons);

            theme.SelectedIndexChanged += delegate { ApplyTheme(); };
            size.SelectedIndexChanged += delegate { UpdateCandidateFont(); };
            UpdateCandidateFont();
            ApplyTheme();
            SetDictionary(dictionary);
            Shown += delegate { output.Focus(); };
            FormClosing += delegate { if (pendingHistory > 0) SaveHistory(); };
        }

        private static FlowLayoutPanel Row()
        {
            return new FlowLayoutPanel {AutoSize = true, Dock = DockStyle.Top, WrapContents = false, Margin = new Padding(0)};
        }
        private Label Section(string text)
        {
            return new Label {Text = text, AutoSize = true, Font = new Font(Font, FontStyle.Bold), Margin = new Padding(3, 12, 3, 3)};
        }
        private static void Populate(ComboBox selector, params string[] labels)
        {
            selector.DropDownStyle = ComboBoxStyle.DropDownList;
            selector.Width = 115;
            selector.Items.AddRange(labels);
            selector.SelectedIndex = 0;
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

        private void UpdateCandidateFont()
        {
            var previous = candidateFont;
            candidateFont = new Font(Font.FontFamily, new[] {12, 15, 18}[size.SelectedIndex], FontStyle.Regular);
            foreach (var choice in candidateButtons) choice.Font = candidateFont;
            if (previous != null) previous.Dispose();
            Render();
        }

        private void ApplyTheme()
        {
            bool dark = theme.SelectedIndex == 1;
            bool contrast = SystemInformation.HighContrast;
            Color background = contrast ? SystemColors.Control : dark ? Color.FromArgb(42, 53, 65) : Color.FromArgb(243, 238, 230);
            Color foreground = contrast ? SystemColors.ControlText : dark ? Color.FromArgb(239, 242, 240) : Color.FromArgb(40, 55, 62);
            Color panel = contrast ? SystemColors.Window : dark ? Color.FromArgb(53, 67, 81) : Color.FromArgb(253, 249, 241);
            BackColor = background;
            ForeColor = foreground;
            sidebar.BackColor = contrast ? SystemColors.Control : dark ? Color.FromArgb(49, 62, 75) : Color.FromArgb(231, 236, 232);
            foreach (var field in new[] {output, lookup}) { field.BackColor = panel; field.ForeColor = foreground; }
            foreach (var selector in new[] {theme, size}) { selector.BackColor = panel; selector.ForeColor = foreground; }
            candidateSurface = contrast ? SystemColors.Window : dark ? Color.FromArgb(47, 76, 91) : Color.FromArgb(207, 224, 221);
            candidateText = contrast ? SystemColors.WindowText : dark ? Color.FromArgb(242, 245, 241) : Color.FromArgb(33, 60, 63);
            activeSurface = contrast ? SystemColors.Highlight : dark ? Color.FromArgb(97, 82, 70) : Color.FromArgb(250, 222, 189);
            activeText = contrast ? SystemColors.HighlightText : dark ? Color.FromArgb(255, 239, 218) : Color.FromArgb(77, 47, 30);
            accent = contrast ? SystemColors.HighlightText : dark ? Color.FromArgb(246, 187, 127) : Color.FromArgb(165, 84, 55);
            controlFill = contrast ? SystemColors.Control : dark ? Color.FromArgb(58, 76, 89) : Color.FromArgb(249, 247, 237);
            controlBorder = contrast ? SystemColors.ControlDark : dark ? Color.FromArgb(119, 146, 151) : Color.FromArgb(174, 193, 184);
            controlHover = contrast ? SystemColors.ControlLight : dark ? Color.FromArgb(74, 98, 109) : Color.FromArgb(218, 234, 224);
            controlIcon = contrast ? SystemColors.ControlText : dark ? Color.FromArgb(159, 221, 218) : Color.FromArgb(35, 101, 100);
            StyleButtons(this);
            candidatePanel.BackColor = candidateSurface;
            candidateBar.BackColor = candidateSurface;
            composition.ForeColor = candidateText;
            foreach (var arrow in new[] {prev, next})
            {
                arrow.FlatStyle = FlatStyle.Flat;
                arrow.FlatAppearance.BorderSize = 0;
                arrow.BackColor = candidateSurface;
                arrow.ForeColor = candidateText;
            }
            Render();
        }

        private void StyleButtons(Control root)
        {
            foreach (Control child in root.Controls)
            {
                var button = child as NeoButton;
                if (button != null) button.Palette(controlFill, controlBorder, controlHover, ForeColor, controlIcon);
                else StyleButtons(child);
            }
        }

        private void Render()
        {
            composition.Text = query.Length == 0 ? (candidates.Count == 0 ? "等待筆畫" : "聯想") :
                query.Length > 20 ? query.Length + " 筆 · " + query.ToUpperInvariant() : ShowStrokes(query) + "  " + query.ToUpperInvariant();
            int start = page * StrokeDictionary.PageSize;
            int pages = (candidates.Count + StrokeDictionary.PageSize - 1) / StrokeDictionary.PageSize;
            candidateBar.SuspendLayout();
            for (int i = 0; i < candidateButtons.Length; i++)
            {
                var button = candidateButtons[i];
                int index = start + i;
                bool enabled = index < candidates.Count;
                button.Visible = enabled;
                var column = candidateBar.ColumnStyles[i];
                column.SizeType = enabled ? SizeType.Percent : SizeType.Absolute;
                if (!enabled) { column.Width = 0; continue; }
                Color ink = index == active ? activeText : candidateText;
                button.Display(((i + 1) % StrokeDictionary.PageSize).ToString(), candidates[index], index == active,
                    ink, Color.FromArgb((ink.R * 4 + candidateSurface.R) / 5,
                    (ink.G * 4 + candidateSurface.G) / 5, (ink.B * 4 + candidateSurface.B) / 5),
                    accent, candidateSurface, activeSurface);
                column.Width = button.DesiredWidth();
            }
            candidateBar.ResumeLayout();
            pageLabel.Text = pages == 0 ? (query.Length == 0 ? "候選字會在這裏顯示" : "沒有符合的字詞") :
                string.Format("第 {0}／{1} 頁 · {2:N0} 項", page + 1, pages, candidates.Count);
            prev.Enabled = page > 0;
            next.Enabled = page + 1 < pages;
            mode.Text = chinese ? "中" : "英";
        }

        private string PreviousText()
        {
            int end = output.SelectionStart;
            return output.Text.Substring(Math.Max(0, end - 4), Math.Min(4, end));
        }

        private string[] Context()
        {
            string previous = PreviousText();
            return history.Suggest(previous, HongKongVocabulary.Suggest(previous))
                .Where(word => dictionary.Codes(word).Count > 0).ToArray();
        }

        private void RefreshSuggestions()
        {
            if (query.Length == 0 && candidates.Count > 0) candidates = Context().ToList();
            Search();
        }

        private void SaveHistory()
        {
            try { history.Save(historyPath); pendingHistory = 0; }
            catch (IOException) { status.Text = "未能寫入本機選字記憶。"; }
            catch (UnauthorizedAccessException) { status.Text = "未能寫入本機選字記憶。"; }
        }

        private void Search()
        {
            if (query.Length > 0) candidates = dictionary.Candidates(query, history.Enabled ? history.Counts : null, Context(), exact.Checked);
            page = active = 0;
            Render();
        }
        private void Reset()
        {
            query = "";
            candidates.Clear();
            Search();
        }
        private void AddStroke(char key)
        {
            chinese = true;
            if (key == 'p' || query == "p") query = "";
            if (query.Length < StrokeDictionary.MaximumCodeLength) query += key;
            Search();
        }
        private void ToggleMode() { chinese = !chinese; Reset(); output.Focus(); }
        private void MovePage(int delta)
        {
            int last = Math.Max(0, (candidates.Count - 1) / StrokeDictionary.PageSize);
            page = Math.Max(0, Math.Min(page + delta, last));
            active = page * StrokeDictionary.PageSize;
            Render();
        }
        private void SelectCandidate(int index)
        {
            if (index >= candidates.Count) return;
            string word = candidates[index];
            string previous = PreviousText();
            output.SelectedText = word;
            bool save = history.Record(previous, word) && ++pendingHistory >= 10;
            query = "";
            candidates.Clear();
            candidates.AddRange(Context());
            Search();
            status.Text = "已輸入 " + word;
            if (save) SaveHistory();
            output.Focus();
        }

        protected override bool ProcessCmdKey(ref Message message, Keys keys)
        {
            if (!output.Focused || !HandleCompositionKey(keys)) return base.ProcessCmdKey(ref message, keys);
            return true;
        }

        private bool HandleCompositionKey(Keys keys)
        {
            if (keys == (Keys.Control | Keys.Space)) { ToggleMode(); return true; }
            if (!chinese || (keys & Keys.Modifiers) != Keys.None) return false;
            char character = char.ToLowerInvariant((char)(int)keys);
            if (keys >= Keys.A && keys <= Keys.Z && Glyphs.ContainsKey(character)) { AddStroke(character); return true; }
            if (query.Length == 0 && candidates.Count == 0) return false;
            if (keys >= Keys.D0 && keys <= Keys.D9)
            {
                int digit = keys - Keys.D0;
                SelectCandidate(page * StrokeDictionary.PageSize + (digit + 9) % 10);
                return true;
            }
            switch (keys)
            {
                case Keys.Space:
                case Keys.Enter: SelectCandidate(active); return true;
                case Keys.Escape: Reset(); return true;
                case Keys.Back:
                    if (query.Length == 0) return false;
                    query = query.Substring(0, query.Length - 1);
                    candidates.Clear();
                    Search();
                    return true;
                case Keys.OemMinus:
                case Keys.PageUp: MovePage(-1); return true;
                case Keys.Oemplus:
                case Keys.PageDown: MovePage(1); return true;
                case Keys.Up:
                case Keys.Down:
                    if (candidates.Count == 0) return true;
                    active = Math.Max(0, Math.Min(candidates.Count - 1, active + (keys == Keys.Down ? 1 : -1)));
                    page = active / StrokeDictionary.PageSize;
                    Render();
                    return true;
                default: return false;
            }
        }

        private void SetDictionary(StrokeDictionary nextDictionary)
        {
            dictionary = nextDictionary;
            countLabel.Text = string.Format("{0:N0} 個字詞", dictionary.WordCount);
            Reset();
            if (lookup.TextLength > 0) ShowReverse();
        }

        private void ShowReverse()
        {
            while (reverseBar.Controls.Count > 0) reverseBar.Controls[0].Dispose();
            string text = lookup.Text.Trim();
            var codes = dictionary.Codes(text);
            if (codes.Count == 0)
            {
                string[] glyphs = HongKongVocabulary.Elements(text).ToArray();
                if (glyphs.Length > 1)
                {
                    foreach (string glyph in glyphs.Take(8))
                    {
                        var glyphCodes = dictionary.Codes(glyph);
                        if (glyphCodes.Count > 0) AddReverseCode(glyph, glyphCodes[0], glyph + " " + glyphCodes[0].ToUpperInvariant());
                    }
                    if (reverseBar.Controls.Count > 0) return;
                }
                reverseBar.Controls.Add(new Label {AutoSize = true, Text = text.Length == 0 ? "請輸入要查的字詞。" : "目前字庫未收錄這個字詞。"});
                return;
            }
            foreach (string code in codes) AddReverseCode(text, code, code.ToUpperInvariant());
        }

        private void AddReverseCode(string text, string code, string label)
        {
            var choice = CreateButton(label, delegate {
                chinese = true; query = code; Search();
                int index = candidates.IndexOf(text);
                if (index >= 0) { active = index; page = index / StrokeDictionary.PageSize; Render(); }
                output.Focus();
            });
            choice.AccessibleDescription = ShowStrokes(code) + "。按下試打。";
            choice.MaximumSize = new Size(229, 0);
            reverseBar.Controls.Add(choice);
            ((NeoButton)choice).Palette(controlFill, controlBorder, controlHover, ForeColor, controlIcon);
        }

        private void ImportTable()
        {
            using (var picker = new OpenFileDialog {Filter = "Yong 字表 (*.txt)|*.txt", CheckFileExists = true, RestoreDirectory = true})
            {
                if (picker.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    if (new FileInfo(picker.FileName).Length > 8 * 1024 * 1024) throw new InvalidDataException("檔案超過 8 MB。");
                    List<Entry> personal;
                    using (var reader = new StreamReader(picker.FileName, new UTF8Encoding(false, true)))
                        personal = StrokeDictionary.ReadPersonal(reader);
                    SetDictionary(new StrokeDictionary(personal.Concat(builtIn)));
                    unload.Enabled = true;
                    status.Text = string.Format("已載入 {0:N0} 筆個人資料。", personal.Count);
                }
                catch (Exception ex) { status.Text = "載入失敗。" + ex.Message; }
            }
        }

        private void CopyOutput()
        {
            if (output.TextLength == 0) { status.Text = "文字區是空的。"; return; }
            try { Clipboard.SetText(output.Text); status.Text = "已複製文字"; }
            catch (System.Runtime.InteropServices.ExternalException) { output.SelectAll(); output.Focus(); status.Text = "請按 Ctrl＋C 複製。"; }
        }

        private void ShowNotices()
        {
            using (var dialog = new Form {Text = "字庫來源與授權", Width = 700, Height = 545, StartPosition = FormStartPosition.CenterParent})
            {
                var text = new TextBox {Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Font = Font};
                using (var notices = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("StrokeNotices")))
                using (var license = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("StrokeLicense")))
                    text.Text = (notices.ReadToEnd() + "\n\n" + license.ReadToEnd()).Replace("\r\n", "\n").Replace("\n", Environment.NewLine);
                dialog.Controls.Add(text);
                dialog.ShowDialog(this);
            }
        }

        internal void CheckInteractions()
        {
            HandleCompositionKey(Keys.O);
            HandleCompositionKey(Keys.J);
            HandleCompositionKey(Keys.D1);
            Program.Require(output.Text == "人", "Numeric input workflow");
            HandleCompositionKey(Keys.P);
            HandleCompositionKey(Keys.Oemplus);
            HandleCompositionKey(Keys.D1);
            Program.Require(output.Text == "人；", "Paging workflow");
            lookup.Text = "龘";
            ShowReverse();
            Program.Require(reverseBar.Controls.Count > 0, "Reverse lookup controls");
            var codeButton = (Button)reverseBar.Controls[0];
            Program.Require(codeButton.Text.Length >= 45, "Reverse lookup long code");
            codeButton.PerformClick();
            Program.Require(query.Length >= 45 && candidates[active] == "龘", "Clickable reverse lookup");
            HandleCompositionKey(Keys.Space);
            Program.Require(output.Text.EndsWith("龘", StringComparison.Ordinal), "Long code commits");
            output.Text = "今晚";
            output.SelectionStart = output.TextLength;
            Program.Require(Context().SequenceEqual(new[] {"有", "冇", "去", "見"}), "Caret context");
            lookup.Text = "圖標和按";
            ShowReverse();
            Program.Require(reverseBar.Controls.Count == 4, "Reverse lookup decomposes unlisted phrase");
            theme.SelectedIndex = 1;
            size.SelectedIndex = 2;
            Program.Require(output.Width > 400 && output.Height > 220 && candidatePanel.Height < output.Height &&
                next.Parent.Parent == candidatePanel, "Compact candidate layout and editor height");
            query = "uj";
            Search();
            PerformLayout();
            Program.Require(candidateButtons.All(button => button.Visible) &&
                candidateButtons.Select(button => button.Top).Distinct().Count() == 1, "Ten candidates in a single row");
        }

        internal void SaveTestPreview(string path)
        {
            theme.SelectedIndex = 0;
            size.SelectedIndex = 0;
            output.Text = "今晚有冇時間？\r\n我啱啱搵到個按鈕。";
            output.SelectionStart = output.TextLength;
            lookup.Text = "按鈕";
            ShowReverse();
            query = "uj";
            Search();
            PerformLayout();
            ApplyTheme();
            using (var bitmap = new Bitmap(Width, Height))
            {
                DrawToBitmap(bitmap, new Rectangle(0, 0, Width, Height));
                bitmap.Save(path, System.Drawing.Imaging.ImageFormat.Png);
            }
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing)
            {
                if (candidateFont != null) candidateFont.Dispose();
                candidateHint.Dispose();
            }
        }
    }
}
