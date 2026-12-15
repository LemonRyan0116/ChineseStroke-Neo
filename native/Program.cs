using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Windows.Forms;

[assembly: AssemblyTitle("ChineseStroke Neo")]
[assembly: AssemblyProduct("ChineseStroke Neo")]
[assembly: AssemblyVersion("0.7.0.0")]
[assembly: AssemblyFileVersion("0.7.0.1")]
[assembly: AssemblyInformationalVersion("0.7.0-beta.1")]

namespace T9StrokeNeo
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
#if NEO_FIELD_DIAGNOSTICS
            if (args.Length == 1 && args[0] == "--diag-smoke")
                return RuntimeDiagnostics.Smoke();
#endif
            if (args.Length == 2 && args[0] == "--test-portable-host")
                return PortableSmoke.Host(args[1]);
            if (args.Length == 2 && args[0] == "--test-portable-direct")
                return PortableSmoke.Run(args[1]);
            if (args.Length == 3 && args[0] == "--stroke-trace")
                return StrokeRankTrace.Run(args[1], args[2]);
            if (args.Length == 3 && args[0] == "--rank-audit")
                return RankAudit.Run(args[1], args[2]);
            if (args.Length >= 2 && args[0] == "--self-test")
                return SelfTest(args[1], args.Length == 3 ? args[2] : null);

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            bool sessionOnly = args.Contains("--read-only") || args.Contains("--session-only");
            bool persistLearning = args.Contains("--portable-write");
            if (args.Any(arg => arg != "--read-only" && arg != "--session-only" && arg != "--portable-write" && arg != "--no-learning" && arg != "--legacy-language" && arg != "--statistical-language") ||
                (sessionOnly && persistLearning))
            {
                MessageBox.Show("用法：Neo.exe [--read-only | --session-only | --portable-write] [--no-learning] [--statistical-language | --legacy-language]", "ChineseStroke Neo");
                return 2;
            }
            try
            {
                using (var session = new NeoSession(persistLearning, !args.Contains("--no-learning"), preferencesReadOnly: sessionOnly))
                using (var context = new ApplicationContext())
                using (var portable = new PortableInput(session, context.ExitThread))
                {
                    if (!args.Contains("--legacy-language"))
                    {
                        session.EnableLanguageV3(background: true);
                        if (!args.Contains("--statistical-language")) session.EnableTransformer(background: true);
                    }
                    session.PlayLifecycleSound(true);
#if NEO_FIELD_DIAGNOSTICS
                    if (!sessionOnly) portable.StartDiagnostics();
#endif
                    portable.StartAutomatic();
                    Application.Run(context);
                    session.PlayLifecycleSound(false);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "ChineseStroke Neo", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return 1;
            }
            return 0;
        }

        internal static string BuildCheckpoint()
        {
            using (var stream = typeof(Program).Assembly.GetManifestResourceStream("BuildCommit"))
            {
                if (stream == null) return "unversioned";
                using (var reader = new StreamReader(stream, Encoding.ASCII)) return reader.ReadToEnd();
            }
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
#if NEO_CNS
                Require(entries.Where(entry => entry.Code != "p" && HongKongVocabulary.Elements(entry.Word).Count() == 1)
                    .Select(entry => entry.Word).Distinct(StringComparer.Ordinal).Count() == 76281,
                    "Incomplete official CNS resource");
                foreach (var sample in new[] {
                    new Entry("懂", "jjiuiiouikuuiuu"), new Entry("懂", "jjiuiuiouikuuiuu"),
                    new Entry("忄", "jji"), new Entry("甚", "uiiuuuojk"), new Entry("突", "jjkojuojj"),
                    new Entry("氵", "jju"), new Entry("了", "ki"), new Entry("之", "jkj"),
                    new Entry("學", "oiuuojojkuujkkiu"), new Entry("情", "jjiuuiuikuu"),
                    new Entry("海", "jjuoukkjuj"), new Entry("湛", "jjuuiiuuuojk"),
                    new Entry("穿", "jjkojukio"), new Entry("孩", "kiujukooj"), new Entry("泛", "jjuojkj"),
                    new Entry("覺", "oiuuojojkuujkikuuuok"), new Entry("掃", "uiukuujkiki")
                })
                    Require(dictionary.Candidates(sample.Code, null).Contains(sample.Word) &&
                        dictionary.Candidates(sample.Code, null, exactOnly: true).Contains(sample.Word),
                        "Missing compatibility mapping in default or exact search: " + sample.Word + " " + sample.Code);
                Require(dictionary.Candidates("uikiuu", null, exactOnly: true).Contains("再") &&
                    dictionary.Candidates("uikiuu", null, exactOnly: true).Contains("再") &&
                    dictionary.Candidates("ikuuij", null).Take(5).Contains("吓"),
                    "Canonical 再 and Hong Kong 吓 remain available by complete strokes");
                Require(dictionary.Codes("喺").First() == "ikuoiuojoujioj" &&
                    dictionary.Codes("𨋢").First() == "uikuuuijujou", "Official Cantonese and supplementary glyph codes");
#else
                Require(dictionary.WordCount > 90000, "Incomplete resource");
#endif
                var adaptive = new StrokeDictionary(new[] {
                    new Entry("甲", "uuuiiiiio"),
                    new Entry("乙", "uuuiiiii", mobile: true),
                    new Entry("丙", "uuuiiioj", mobile: true),
                });
                Require(adaptive.Candidates("uuuiiiii", null).SequenceEqual(new[] {"甲", "乙"}) &&
                    adaptive.Candidates("uuuiiiii", null, exactOnly: true).SequenceEqual(new[] {"乙"}),
                    "Mobile code preserves the regular lead and is valid in complete-code mode");
                Require(adaptive.Candidates("uuuiiiio", null).Contains("甲") &&
                    !adaptive.Candidates("uuuiiiio", null, exactOnly: true).Contains("甲") &&
                    adaptive.Candidates("uuuliiii", null).SequenceEqual(new[] {"甲"}),
                    "Single-edit fallback is separate from complete codes and wildcard matching");
                var predictionFixture = new StrokeDictionary(new[] {
                    new Entry("甲", "uio"), new Entry("乙", "ui"), new Entry("丙", "uiou"), new Entry("丁", "uioi"),
                    new Entry("戊", "uioo"), new Entry("己", "uioj"), new Entry("庚", "uiok"), new Entry("辛", "oj"),
                    new Entry("壬", "uiojj"), new Entry("癸", "uiojk")
                });
                var withPredictions = new List<string> {"甲", "乙", "丙", "丁", "戊", "己", "庚", "辛", "壬", "癸"};
                predictionFixture.PromotePredictions("ui", withPredictions, new[] {"一", "二", "三", "四", "五", "壬", "辛"});
                Require(withPredictions.IndexOf("壬") == 2 && withPredictions.IndexOf("辛") == 8 &&
                    withPredictions[0] == "甲" && withPredictions[1] == "乙" && withPredictions.Count == 10,
                    "Earlier exact results are preserved, matching rank-six prediction rises, and a nonmatch stays unpromoted");
                Require(dictionary.Candidates("ol", null).Contains("人"), "Wildcard");
                var marks = dictionary.Candidates("p", null);
                Require(marks[9] == "：" && marks.Skip(12).SequenceEqual(
                    new[] {"『", "』", "《", "》", "〈", "〉", "“", "”", "‘", "’", "……", "——"}), "P menu order and Hong Kong typography");
                const string ascii = ".,?!:;()[]{}\\<>";
                const string wide = "。，？！：；（）「」『』、《》";
                Require(ascii.Select(value => PortableInput.TranslatePunctuation(value, true, false)).SequenceEqual(wide) &&
                    ascii.Select(value => PortableInput.TranslatePunctuation(value, false, false)).SequenceEqual(ascii) &&
                    PortableInput.TranslatePunctuation('.', true, true) == '.' &&
                    PortableInput.TranslatePunctuation('?', true, true) == '？' &&
                    PortableInput.TranslatePunctuation('/', true, false) == '/', "Chinese, halfwidth and numeric punctuation");
                var controls = new NeoPreferences();
                int verifiedChecks = 0;
                Func<bool> verified = () => { verifiedChecks++; return true; };
                Require(PortableInput.CanKeepFailedSelection(0, true, verified) &&
                    !PortableInput.CanKeepFailedSelection(1, true, verified) &&
                    !PortableInput.CanKeepFailedSelection(0, false, verified) &&
                    !PortableInput.CanKeepFailedSelection(0, true, () => false) && verifiedChecks == 1,
                    "Only a selected word with zero insertion and freshly verified focus can enter Compose");
                Require(PortableInput.HandledKey(Keys.J, false, false, controls) && !PortableInput.HandledKey(Keys.A, true, true, controls) &&
                    !PortableInput.HandledKey(Keys.Tab, true, true, controls) && !PortableInput.HandledKey(Keys.D1, false, false, controls) &&
                    PortableInput.HandledKey(Keys.D1, true, true, controls), "Portable key allow-list");
                Require(PortableInput.HandledKey(Keys.D1, false, false, controls, strokePending: true) &&
                    !PortableInput.HandledKey(Keys.A, false, false, controls, strokePending: true),
                    "Queue digit behind an unprocessed stroke without capturing ordinary letters");
                Require(controls.PageDirection(Keys.Space) == 1 && !controls.Commits(Keys.Space) && controls.Commits(Keys.Enter) &&
                    !PortableInput.HandledKey(Keys.Space, false, false, controls), "Space pages only when there are candidates");
                Require(PortableInput.HandledKey(Keys.Back, false, true, controls) &&
                    PortableInput.HandledKey(Keys.Escape, false, true, controls) &&
                    !PortableInput.HandledKey(Keys.Back, false, false, controls) &&
                    !PortableInput.HandledKey(Keys.Escape, false, false, controls) &&
                    PortableInput.HandledKey(Keys.Back, true, false, controls) &&
                    PortableInput.HandledKey(Keys.Back, false, false, controls, strokePending: true),
                    "Backspace and Esc are scoped to prediction or composition");
                var custom = controls.Copy();
                Require(custom.TrySetKey(InputAction.Punctuation, Keys.B) &&
                    custom.TrySetKey(InputAction.Cancel, Keys.F3) && custom.TrySetKey(InputAction.Erase, Keys.F4) &&
                    custom.TrySetKey(InputAction.Commit, Keys.Escape) &&
                    custom.TrySetKey(InputAction.Next, Keys.OemMinus) == false &&
                    custom.StrokeFor(Keys.B) == 'p' && custom.StrokeFor(Keys.P) == '\0' &&
                    PortableInput.HandledKey(Keys.F3, false, true, custom) &&
                    PortableInput.HandledKey(Keys.F4, false, true, custom) &&
                    PortableInput.HandledKey(Keys.Back, false, true, custom),
                    "Custom P, commit, cancel, erase and page-key priority");
                var shift = new ShiftTap();
                shift.Observe(Keys.LShiftKey, true, false);
                shift.Observe(Keys.A, true, false);
                Require(!shift.Observe(Keys.LShiftKey, false, false), "Shift+A does not change mode");
                shift.Observe(Keys.RShiftKey, true, false);
                Require(shift.Observe(Keys.RShiftKey, false, false), "Shift tap changes mode");
                var activeWindow = new IntPtr(101);
                var focusWindow = new IntPtr(102);
                int then = int.MaxValue - 180;
                var denied = new PortableInput.RejectedFocusPoll(activeWindow, focusWindow, 8, 9, 10, then);
                Require(denied.ShouldWait(activeWindow, focusWindow, 8, 9, 10, unchecked(then + 181)) &&
                    !denied.ShouldWait(activeWindow, focusWindow, 8, 9, 10, unchecked(then + PortableInput.IdleFocusPollMilliseconds)),
                    "Stable denial retries are bounded across TickCount wrap");
                Require(!default(PortableInput.RejectedFocusPoll).ShouldWait(activeWindow, focusWindow, 8, 9, 10, then) &&
                    !denied.ShouldWait(new IntPtr(103), focusWindow, 8, 9, 10, then) &&
                    !denied.ShouldWait(activeWindow, new IntPtr(103), 8, 9, 10, then) &&
                    !denied.ShouldWait(activeWindow, focusWindow, 7, 9, 10, then) &&
                    !denied.ShouldWait(activeWindow, focusWindow, 8, 8, 10, then) &&
                    !denied.ShouldWait(activeWindow, focusWindow, 8, 9, 11, then),
                    "Native host changes and UIA focus events invalidate a denial");
                Require(PortableInput.IsStableEditableRejection(PortableInput.EditableResult.PasswordUnknown) &&
                    PortableInput.IsStableEditableRejection(PortableInput.EditableResult.ReadOnlyOrUnknown) &&
                    PortableInput.IsStableEditableRejection(PortableInput.EditableResult.PatternUnavailable) &&
                    !PortableInput.IsStableEditableRejection(PortableInput.EditableResult.Password) &&
                    !PortableInput.IsStableEditableRejection(PortableInput.EditableResult.FocusUnavailable) &&
                    !PortableInput.IsStableEditableRejection(PortableInput.EditableResult.Allowed),
                    "Only measured stable rejection reasons defer timer retries");
                var work = new Rectangle(0, 0, 1200, 700);
                var popupSize = new Size(420, 42);
                Require(CandidatePopup.Place(work, new Rectangle(200, 15, 700, 36), popupSize, null) == new Point(200, 57) &&
                    CandidatePopup.Place(work, new Rectangle(600, 653, 10, 25), popupSize, null) == new Point(600, 605) &&
                    CandidatePopup.Place(work, Rectangle.Empty, popupSize, new Point(990, -40)) == new Point(780, 0),
                    "Candidate positioning below, above, and dragged on screen");
                var tallField = new Rectangle(20, 20, 700, 665);
                var tallPopup = new Size(420, 88);
                var side = new Rectangle(CandidatePopup.Place(work, tallField, tallPopup, null), tallPopup);
                Require(work.Contains(side) && !side.IntersectsWith(tallField),
                    "Candidate positioning beside an editor when neither vertical slot fits");
                foreach (int dpi in new[] {96, 120, 144, 192})
                {
                    var monitor = new Rectangle(-1920, -180, 1920, 1080);
                    var scaled = new Size(420 * dpi / 96, 90 * dpi / 96);
                    int bar = 48 * dpi / 96;
                    for (uint edge = 0; edge < 4; edge++)
                    {
                        var usable = CandidatePopup.ReserveAutoHideEdge(monitor, monitor, edge, bar);
                        Require((edge == 0 ? usable.Left - monitor.Left : edge == 1 ? usable.Top - monitor.Top :
                            edge == 2 ? monitor.Right - usable.Right : monitor.Bottom - usable.Bottom) == bar,
                            "Auto-hide appbar edge reservation");
                        foreach (var corner in new[] {monitor.Location, new Point(monitor.Right - 1, monitor.Top),
                            new Point(monitor.Left, monitor.Bottom - 1), new Point(monitor.Right - 1, monitor.Bottom - 1)})
                        {
                            var anchor = new Rectangle(corner, new Size(1, bar));
                            var placed = CandidatePopup.Place(usable, anchor, scaled, null);
                            Require(usable.Contains(new Rectangle(placed, scaled)), "Candidate bounds across monitor edges and scale");
                        }
                        Require(CandidatePopup.ReserveAutoHideEdge(usable, monitor, edge, bar) == usable,
                            "A reserved work-area edge does not shrink twice");
                    }
                }
                var unicode = PortableInput.UnicodeEvents("喺𨋢");
                Require(unicode.Length == 6 && unicode[0].value.key.scan == '喺' && unicode[0].value.key.flags == 4 &&
                    unicode[1].value.key.flags == 6 && char.IsHighSurrogate((char)unicode[2].value.key.scan) &&
                    char.IsLowSurrogate((char)unicode[4].value.key.scan), "Unicode transport and supplementary plane");
                Require(System.Runtime.InteropServices.Marshal.SizeOf(typeof(PortableInput.Input)) == (IntPtr.Size == 8 ? 40 : 28),
                    "Win32 INPUT ABI");
                var practicalCodes = dictionary.Codes("擬");
#if NEO_CNS
                Require(practicalCodes.First() == "ukuukouuojkjkiuoj", "Official code for 擬");
#else
                Require(practicalCodes.Count == 3, "Three Rime source codes for 擬");
#endif
                Require(practicalCodes.All(code =>
                    dictionary.Candidates(code.Substring(0, 9), null).First() == "擬" &&
                    dictionary.Candidates(code, null, exactOnly: true).Contains("擬")),
                    "Practical mid-frequency glyph keeps all source codes and leads rare partial matches");
#if NEO_CNS
                foreach (var mobile in new[] {new Entry("以", "kjoj"), new Entry("求", "uiujojj"),
                    new Entry("有", "uoikuu"), new Entry("冇", "uoik"), new Entry("球", "uuiuuiujojj")})
                {
                    Require(dictionary.Candidates(mobile.Code, null).First() == mobile.Word &&
                        dictionary.Candidates(mobile.Code, null, exactOnly: true).Contains(mobile.Word),
                        "Mobile stroke compatibility: " + mobile.Word + " " + mobile.Code);
                    results.Add(mobile.Word + " " + mobile.Code.ToUpperInvariant() + " = Top-1, exact match");
                }
                var matching = dictionary.Candidates("ukukuu", null);
                Require(matching[0] == "掃" && !matching.Contains("𘥢") && !matching.Contains("𘭠"), "HK candidate preference for CNS codes");
                Require(dictionary.Candidates("ukukuu", null, exactOnly: true).Contains("扫"), "Exact-only and variant availability");
                Require(dictionary.Codes("按鈕").Count >= 1 && dictionary.Codes("揾到").Count > 0, "HK phrases encoded from official strokes");
                Require(matching.Take(5).Contains("掃描"), "HK phrase prefix");
                Require(dictionary.Candidates("kkiojjouiu", null).First() == "隱", "Official prefix puts 隱 first");
#else
                var matching = dictionary.Candidates("uiukuu", null);
                Require(matching[0] == "掃" && !matching.Contains("𘥢") && !matching.Contains("𘭠"), "HK candidate preference");
                Require(dictionary.Candidates("uiukuu", null, exactOnly: true).Contains("扫"), "Exact-only and variant availability");
                Require(dictionary.Codes("按鈕").Count > 1 && dictionary.Codes("揾到").Count > 0, "HK phrase variants");
                Require(dictionary.Candidates("uiukuu", null).Take(5).Contains("掃描"), "HK phrase prefix");
                Require(dictionary.Candidates("kiojjouiu", null).First() == "隱", "Screenshot prefix puts 隱 first");
#endif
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
                Require(coldFixture.Candidates("ui", null).Take(2).OrderBy(word => word, StringComparer.Ordinal)
                    .SequenceEqual(new[] {"時", "餸"}) &&
                    coldFixture.Candidates("ui", null, exactOnly: true).SequenceEqual(new[] {"𡉜"}),
                    "Common partial matches ahead of rare exact hits with exact-only still available");
                var forms = new StrokeDictionary(new[] {new Entry("简", "ui"), new Entry("簡", "ui"),
                    new Entry("台", "ui"), new Entry("佢", "ui")});
                Require(forms.Candidates("ui", null).Last() == "简" && forms.Candidates("ui", null, exactOnly: true).Count == 4 &&
                    HongKongVocabulary.GetRanking("台").Form != HongKongVocabulary.Form.SimplifiedOnly &&
                    HongKongVocabulary.GetRanking("佢").Form != HongKongVocabulary.Form.SimplifiedOnly,
                    "Simplified-only forms rank below traditional/shared/Cantonese forms and remain reachable");
                Require(dictionary.Codes("英雄聯盟").Any(code => dictionary.Candidates(code, null).Contains("英雄聯盟")),
                    "Offline model phrase has a valid stroke mapping");
                var alternateCodes = new StrokeDictionary(new[] {
                    new Entry("𡉜", "uiu"), new Entry("𡉴", "ui"), new Entry("𡉜", "uj"), new Entry("𡉴", "uk")
                });
                Require(alternateCodes.Candidates("u", null).SequenceEqual(new[] {"𡉴", "𡉜"}),
                    "Shorter codes replace the original match, with entry order deciding equal scores");
                Require(HongKongVocabulary.Suggest("已經按")[0] == "鈕", "HK association");
                Require(HongKongVocabulary.Suggest("今晚")[0] == "有", "Longest context");
                string tail = HongKongVocabulary.ContextTail(HongKongVocabulary.ContextTail("我很") + "好");
                Require(tail == "很好" && HongKongVocabulary.Suggest(tail).First() == "呀" &&
                    HongKongVocabulary.Suggest("夜晚。").Length == 0, "Cantonese continuation across commits and punctuation break");
                Require(dictionary.Candidates("o", null, HongKongVocabulary.Suggest("按")).IndexOf("鈕") <
                    dictionary.Candidates("o", null).IndexOf("鈕"), "Contextual search promotion");
#if NEO_CNS
                results.Add("UKUKUU = " + string.Join(" ", matching.Take(10)));
#else
                results.Add("UIUKUU = " + string.Join(" ", matching.Take(10)));
#endif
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
                string directory = Path.GetDirectoryName(Path.GetFullPath(report));
                CheckHistory(directory);
                CheckPortableStorage(directory);
                CheckPreferences(directory);
                int[] expiredTarget;
                Require(PortableInput.ReadEditableResult(out expiredTarget, delegate
                {
                    throw new System.Windows.Automation.ElementNotAvailableException();
                }) == PortableInput.EditableResult.FocusUnavailable && expiredTarget == null,
                    "A removed Windows text field is rejected without throwing");
                int previewTheme;
                string settingsPreview = Environment.GetEnvironmentVariable("T9_NEO_TEST_SETTINGS_PREVIEW");
                using (var session = new NeoSession(false, false, Path.GetDirectoryName(Path.GetFullPath(report)), preferencesReadOnly: true))
                using (var adapter = new PortableInput(session, delegate { }))
                {
                    Require(Application.OpenForms.Count == 0, "Portable startup does not construct an application form");
                    session.EnableLanguageV3(background: false);
                    session.EnableTransformer(background: false);
                    foreach (string previous in new[] {"我", "香港", "今晚", "今天", "我們"})
                        session.CommitSuggestions(previous, new[] {previous});
                    results.Add("Build " + BuildCheckpoint());
                    results.Add(session.LanguageStatus);
                    SmartCompose.SelfTest(session, results);
                    bool nativeText;
                    Require(PortableInput.IsComposeTextIntent(true, true, true, 0, 1, out nativeText) && !nativeText &&
                        PortableInput.IsComposeTextIntent(true, true, true, 1, 1, out nativeText) && nativeText &&
                        !PortableInput.IsComposeTextIntent(true, true, true, 2, 1, out nativeText) &&
                        !PortableInput.IsComposeTextIntent(true, true, false, 0, 1, out nativeText) &&
                        !PortableInput.IsComposeTextIntent(false, true, true, 0, 1, out nativeText) &&
                        !PortableInput.IsComposeTextIntent(true, false, true, 0, 1, out nativeText),
                        "Compose entry distinguishes virtual text, native text and unknown focus");
                    var entryPreferences = new NeoPreferences();
                    Require(PortableInput.CanStartComposeWithQ(Keys.Q, true, true, true, entryPreferences) &&
                        !PortableInput.CanStartComposeWithQ(Keys.Q, false, true, true, entryPreferences) &&
                        !PortableInput.CanStartComposeWithQ(Keys.Q, true, false, true, entryPreferences) &&
                        !PortableInput.CanStartComposeWithQ(Keys.Q, true, true, false, entryPreferences),
                        "Q requires an unmodified Chinese key and a verified focused text control");
                    Require(entryPreferences.TrySetKey(InputAction.Horizontal, Keys.Q) &&
                        !PortableInput.CanStartComposeWithQ(Keys.Q, true, true, true, entryPreferences),
                        "Custom Q binding takes priority over Compose entry");
                    entryPreferences.ComposeApplications = NeoPreferences.NormalizeComposeApplications(
                        " fixture.exe, FIXTURE.EXE, D:\\invalid.exe, , another.exe");
                    Require(entryPreferences.ComposeApplications == "fixture.exe, another.exe" &&
                        entryPreferences.PrefersCompose("FIXTURE.EXE") && !entryPreferences.PrefersCompose("default.exe"),
                        "Adaptive Compose is bound to explicit application preferences");
                    results.Add("PASS: Q entry policy, custom bindings and adaptive per-application preferences.");
                    using (var preview = new CandidatePopup(delegate { }, delegate { }, delegate { }))
                    {
                        preview.Opacity = 0;
                        preview.CheckLayout(Environment.GetEnvironmentVariable("T9_NEO_TEST_MIXED_CANDIDATES"));
                    }
                    results.Add("PASS: Candidate tile and arrow bounds at 96/120/144/192 DPI in both themes.");
                    Require(session.ReverseRows("龘").Any(row => row.Length > 45), "Reverse lookup long code");
                    Require(session.ReverseRows("圖標和按").Count() == 4, "Reverse lookup decomposes unlisted phrase");
                    if (!string.IsNullOrEmpty(settingsPreview))
                    {
                        if (int.TryParse(Environment.GetEnvironmentVariable("T9_NEO_TEST_THEME"), out previewTheme) &&
                            previewTheme >= 0 && previewTheme <= 2) session.Preferences.Theme = previewTheme;
                        session.OpenSettings(settingsPreview);
                        string candidatePrefix = Environment.GetEnvironmentVariable("T9_NEO_TEST_CANDIDATES");
                        if (!string.IsNullOrEmpty(candidatePrefix)) CaptureCandidates(session, candidatePrefix);
                        string trayPreview = Environment.GetEnvironmentVariable("T9_NEO_TEST_TRAY");
                        if (!string.IsNullOrEmpty(trayPreview)) adapter.CaptureTray(trayPreview);
                    }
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

        private static void CaptureCandidates(NeoSession session, string prefix)
        {
            var words = session.PortableCandidates("oj", "");
            using (var popup = new CandidatePopup(delegate { }, delegate { }, delegate { }))
            {
                popup.Opacity = 0;
                foreach (int width in new[] {1100, 650})
                {
                    popup.Display("oj", words, 0,
                        new Rectangle(0, 0, width, 400), new Rectangle(40, 40, 1, 21), true,
                        session.PrecisionDark, session.CandidateFontSize);
                    Application.DoEvents();
                    NeoPaint.CapturePopup(popup, prefix + (width > 800 ? "-wide.png" : "-narrow.png"));
                }
            }
        }

        internal static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }

        private static void CheckHistory(string directory)
        {
            string path = Path.Combine(directory, "t9-neo-test-" + Guid.NewGuid().ToString("N") + ".tsv");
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

                history.Enabled = true;
                for (int i = 0; i < 10; i++) history.Record("今晚", "打機");
                for (int i = 0; i < TypingHistory.MaximumWords + 100; i++)
                {
                    string word = ((char)(0x4e00 + i)).ToString();
                    if (word != "打") history.Record(i < 100 ? "今晚" : word + "字", word);
                }
                Require(history.Counts.Count <= TypingHistory.MaximumWords, "Learning word budget");
                Require(history.Counts["打機"] == 10 && history.Suggest("今晚", new string[0])[0] == "打機",
                    "Frequent learning survives eviction");
                history.Save(path);
                var rows = File.ReadAllLines(path).Skip(2).Select(line => line.Split('\t')).ToArray();
                var contexts = rows.Where(row => row[0].Length > 0).GroupBy(row => row[0]).ToArray();
                Require(contexts.Length <= TypingHistory.MaximumContexts &&
                    contexts.All(group => group.Count() <= TypingHistory.MaximumFollowers), "Learning context and pair budgets");
                history = TypingHistory.Load(path);
                Require(history.Counts["打機"] == 10 && history.Suggest("今晚", new string[0])[0] == "打機",
                    "Bounded learning round-trip");

                // Accept older history files whose item counts exceed the new runtime limits.
                File.WriteAllLines(path, new[] {"T9-Neo-history-1", "on", "\t打機\t10"}.Concat(
                    Enumerable.Range(0, TypingHistory.MaximumWords + 100).SelectMany(i =>
                    {
                        string word = ((char)(0x4e00 + i)).ToString();
                        return new[] {"\t" + word + "\t1", word + "字\t打機\t1", "字\t" + word + "\t1"};
                    })));
                history = TypingHistory.Load(path);
                Require(history.Counts.Count <= TypingHistory.MaximumWords && history.Counts["打機"] == 10,
                    "Legacy learning file uses bounded import");
            }
            finally { if (File.Exists(path)) File.Delete(path); }
        }

        private static void CheckPreferences(string directory)
        {
            string path = Path.Combine(directory, "neo-preferences-" + Guid.NewGuid().ToString("N") + ".txt");
            try
            {
                var defaults = NeoPreferences.Load(path);
                Require(defaults.StartupSound && defaults.ExitSound && defaults.ChinesePunctuation && !defaults.FollowFocus &&
                    defaults.Hotkey == NeoPreferences.DefaultHotkey && !File.Exists(path), "Product defaults do not write on load");
                new NeoPreferences {Theme = 0, CandidateSize = 2, FollowFocus = true, TapShift = false,
                    SpacePages = false, TabCommits = true, AutoActivate = false}.Save(path);
                var preferences = NeoPreferences.Load(path);
                Require(preferences.Theme == 0 && preferences.CandidateSize == 2 && preferences.FollowFocus &&
                    !preferences.TapShift && !preferences.SpacePages && preferences.TabCommits && !preferences.AutoActivate &&
                    preferences.Commits(Keys.Space) && preferences.Commits(Keys.Tab),
                    "Theme, size and focus preferences round trip");
                Require(preferences.ChinesePunctuation, "Chinese punctuation defaults on");
                File.WriteAllLines(path, File.ReadAllLines(path).Take(16));
                Require(NeoPreferences.Load(path).ChinesePunctuation, "Existing settings default to Chinese punctuation");
                preferences.ChinesePunctuation = false;
                preferences.Theme = 2;
                preferences.Hotkey = Keys.Control | Keys.Shift | Keys.K;
                preferences.StartupSound = false;
                preferences.ExitSound = false;
                preferences.Volume = 14;
                preferences.Storage = StorageMode.Automatic;
                preferences.Save(path);
                Require(preferences.Matches(NeoPreferences.Load(path)) && preferences.HotkeyLabel == "Ctrl+Shift+K",
                    "System theme, shortcut, explicit sound-off and storage round trip");
                var lines = File.ReadAllLines(path);
                lines[10] = ((int)Keys.K).ToString();
                File.WriteAllLines(path, lines);
                Require(NeoPreferences.Load(path).Hotkey == (Keys.Control | Keys.Alt | Keys.K),
                    "Legacy base-key bindings retain Ctrl+Alt");
                var original = preferences.Copy();
                Require(!preferences.TrySetKey(InputAction.Horizontal, Keys.I) &&
                    !preferences.TrySetKey(InputAction.Commit, Keys.D1) &&
                    !preferences.TrySetKey(InputAction.Commit, Keys.PageUp) &&
                    preferences.TrySetKey(InputAction.Horizontal, Keys.A) &&
                    preferences.TrySetKey(InputAction.Erase, Keys.F10) &&
                    preferences.TrySetKey(InputAction.Language, Keys.ControlKey) &&
                    original.KeyFor(InputAction.Horizontal) == Keys.U && preferences.StrokeFor(Keys.A) == 'u',
                    "Keymap rejects collisions and fixed numeric selection, while copies retain their bindings");
                preferences.Save(path);
                Require(preferences.Matches(NeoPreferences.Load(path)), "Custom input bindings survive storage");
                Require(preferences.ResetKey(InputAction.Erase) && preferences.KeyFor(InputAction.Erase) == Keys.Back,
                    "Per-action restore uses the product default");
                preferences.ResetInputKeys();
                Require(preferences.KeyFor(InputAction.Horizontal) == Keys.U && preferences.KeyFor(InputAction.Language) == Keys.ShiftKey &&
                    preferences.KeyFor(InputAction.Commit) == Keys.Enter && preferences.PageDirection(Keys.Space) == 1,
                    "All input bindings restore together");
            }
            finally { if (File.Exists(path)) File.Delete(path); }
        }

        private static void CheckPortableStorage(string outputDirectory)
        {
            string directory = Path.Combine(outputDirectory, "neo-storage-" + Guid.NewGuid().ToString("N"));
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
                string path = Path.Combine(directory, "neo-preferences.txt");
                using (var settings = new NeoSession(false, true, directory))
                {
                    settings.Preferences.Theme = 0;
                    Require(settings.EffectiveStorage == StorageMode.Automatic && settings.PersistPreferences() == null &&
                        NeoPreferences.Load(path).Theme == 0, "Writable settings default to automatic storage");
                    settings.Preferences.Storage = StorageMode.SessionOnly;
                    settings.Preferences.Theme = 2;
                    Require(settings.PersistPreferences() != null && NeoPreferences.Load(path).Theme == 0,
                        "Session-only leaves existing settings untouched");
                    settings.Preferences.Storage = StorageMode.Manual;
                    Require(NeoPreferences.Load(path).Theme == 0, "Manual draft does not write");
                    settings.Preferences.Theme = 0;
                    Require(settings.PersistPreferences() == null && File.Exists(path), "Explicit save");
                    var binding = Keys.Control | Keys.Shift | Keys.D7;
                    var defaultDirect = NeoPreferences.DefaultHotkey;
                    var defaultCompose = NeoPreferences.DefaultComposeHotkey;
                    Require(!settings.TryChangeShortcuts(binding, defaultCompose, (direct, compose) => false) &&
                        settings.Preferences.Hotkey == defaultDirect &&
                        settings.Preferences.ComposeHotkey == defaultCompose &&
                        !settings.TryChangeShortcuts(Keys.D7, defaultCompose, null) &&
                        !settings.TryChangeShortcuts(binding, binding, null) &&
                        settings.TryChangeShortcuts(defaultDirect, binding, (direct, compose) => compose == binding) &&
                        settings.Preferences.ComposeHotkey == binding,
                        "Failed registration keeps both bindings; bare keys and duplicate hotkeys are rejected");
                    Require(settings.PersistPreferences() == null && NeoPreferences.Load(path).ComposeHotkey == binding,
                        "Compose shortcut persisted with existing settings");
                    Require(settings.TryChangeShortcuts(defaultDirect, Keys.None, null) &&
                        settings.PersistPreferences() == null && NeoPreferences.Load(path).ComposeHotkey == Keys.None,
                        "Compose shortcut can be disabled independently");
                    Require(settings.TryChangeShortcuts(defaultDirect, defaultCompose, null), "Restore default shortcuts");
                    settings.Preferences.Storage = StorageMode.Automatic;
                    Require(settings.PersistPreferences() == null && NeoPreferences.Load(path).Storage == StorageMode.Automatic,
                        "Automatic mode persisted");
                }
                using (var readOnly = new NeoSession(false, false, directory, preferencesReadOnly: true))
                {
                    readOnly.Preferences.Theme = 1;
                    Require(readOnly.PersistPreferences() != null && NeoPreferences.Load(path).Theme == 0,
                        "Read-only overrides persisted automatic mode");
                }
                File.Delete(path);
                Directory.CreateDirectory(path);
                using (var denied = new NeoSession(false, false, directory))
                {
                    denied.Preferences.Storage = StorageMode.Manual;
                    denied.Preferences.Theme = 2;
                    Require(denied.PersistPreferences() != null && denied.Preferences.Theme == 2, "Write error retains live settings");
                }
                Directory.Delete(path);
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
                string settingsPath = Path.Combine(directory, "neo-preferences.txt");
                if (File.Exists(settingsPath)) File.Delete(settingsPath);
                if (Directory.Exists(settingsPath)) Directory.Delete(settingsPath);
                Directory.Delete(directory);
            }
        }
    }

    internal sealed partial class NeoSession : IDisposable
    {
        private static readonly Dictionary<char, string> Glyphs = new Dictionary<char, string> {
            {'u', "一"}, {'i', "丨"}, {'o', "丿"}, {'j', "丶"}, {'k', "乛"}, {'l', "＊"}, {'p', "標點"}
        };
        private readonly TypingHistory history;
        private readonly string historyPath;
        private bool historyWritable;
        private NeoPreferences savedPreferences;
        private bool preferenceFileExists;
        private int pendingHistory;
        private readonly List<Entry> builtIn;
        private readonly StrokeDictionary builtInDictionary;
        private StrokeDictionary dictionary;
        private readonly Font font = new Font("Microsoft JhengHei UI", 10);
        private readonly Font sectionFont;
        internal Icon Icon { get; private set; }

        private readonly bool disableLearning;
        private string historyStatus;
        private NeoPreferences preferences;
        private bool systemDark;
        private readonly string preferencesPath;
        private readonly bool preferencesReadOnly;

        internal NeoSession(bool persist = false, bool learning = true, string portableDirectory = null,
            bool preferencesReadOnly = false)
            : this(persist, learning, portableDirectory, preferencesReadOnly, false) { }

        private readonly bool fixtureIndependentHistory;

        internal NeoSession(bool persist, bool learning, string portableDirectory, bool preferencesReadOnly,
            bool fixtureIndependentHistory)
        {
            this.fixtureIndependentHistory = fixtureIndependentHistory;
            builtIn = StrokeDictionary.LoadBuiltIn();
            dictionary = builtInDictionary = new StrokeDictionary(builtIn);
            Icon = NeoPalette.LoadIcon("NeoIcon");
            sectionFont = new Font(font, FontStyle.Bold);
            string portableHistory = Path.Combine(portableDirectory ?? AppDomain.CurrentDomain.BaseDirectory, "typing-history.tsv");
            preferencesPath = Path.Combine(Path.GetDirectoryName(portableHistory), "neo-preferences.txt");
            this.preferencesReadOnly = preferencesReadOnly;
            try
            {
                preferences = NeoPreferences.Load(preferencesPath);
                preferenceFileExists = File.Exists(preferencesPath);
                if (preferenceFileExists && (File.GetAttributes(preferencesPath) & FileAttributes.ReadOnly) != 0)
                    this.preferencesReadOnly = true;
            }
            catch (IOException) { preferences = new NeoPreferences(); }
            catch (UnauthorizedAccessException) { preferences = new NeoPreferences(); }
            catch (DecoderFallbackException) { preferences = new NeoPreferences(); }
            historyPath = portableHistory;
            historyWritable = persist && learning && (fixtureIndependentHistory || !this.preferencesReadOnly);
            savedPreferences = preferences.Copy();
            systemDark = NeoPalette.IsDark(2);
            Microsoft.Win32.SystemEvents.UserPreferenceChanged += OnSystemPreferenceChanged;
            disableLearning = !learning;
            bool historyUnavailable = false;
            try { history = TypingHistory.Load(learning ? portableHistory : null); }
            catch (Exception ex)
            {
                if (!(ex is IOException || ex is UnauthorizedAccessException || ex is DecoderFallbackException)) throw;
                history = new TypingHistory();
                historyWritable = false;
                historyUnavailable = true;
            }
            if (disableLearning) history.Enabled = false;
            historyStatus = historyUnavailable ? "個人字頻讀取失敗 · 工作階段模式" :
                disableLearning ? "唯讀 · 已停用學習" :
                !historyWritable ? "只在工作階段學習" : "可寫入個人字頻 · 使用程式資料夾";
        }

#if NEO_FIELD_DIAGNOSTICS
        internal string DiagnosticSettingsMode { get { return EffectiveStorage.ToString(); } }
        internal string DiagnosticLearningMode
        {
            get { return !history.Enabled ? "Off" : !HistoryCanWrite ? "SessionOnly" :
                AutomaticHistory ? "PersistentAutomatic" : "PersistentManual"; }
        }
        internal int DiagnosticLearnedWords { get { return history.Counts.Count; } }
        internal int DiagnosticContexts { get { return history.ContextCount; } }
        internal int DiagnosticContextPairs { get { return history.PairCount; } }
        internal long DiagnosticLearningEvictions { get { return history.Evictions; } }
#endif
        internal string StorageStatus { get { return historyStatus; } }
        internal bool FollowFocus { get { return preferences.FollowFocus; } }
        internal NeoPreferences Preferences { get { return preferences; } }
        internal bool PrecisionDark { get { return preferences.Theme == 2 ? systemDark : preferences.Theme == 1; } }
        internal int CandidateFontSize { get { return 15 + preferences.CandidateSize * 3; } }

        private void OnSystemPreferenceChanged(object sender, Microsoft.Win32.UserPreferenceChangedEventArgs e)
        {
            if (e.Category == Microsoft.Win32.UserPreferenceCategory.General ||
                e.Category == Microsoft.Win32.UserPreferenceCategory.Color ||
                e.Category == Microsoft.Win32.UserPreferenceCategory.VisualStyle)
                systemDark = NeoPalette.IsDark(2);
        }

        internal StorageMode EffectiveStorage
        {
            get { return preferencesReadOnly ? StorageMode.SessionOnly : preferences.Storage ?? StorageMode.Automatic; }
        }

        private bool HistoryCanWrite
        {
            get { return historyWritable && (fixtureIndependentHistory || EffectiveStorage != StorageMode.SessionOnly); }
        }

        internal string PersistPreferences()
        {
            if (EffectiveStorage == StorageMode.SessionOnly) return "目前只在工作階段套用。";
            try
            {
                if (!preferenceFileExists || !preferences.Matches(savedPreferences))
                {
                    preferences.Save(preferencesPath);
                    savedPreferences = preferences.Copy();
                    preferenceFileExists = true;
                }
                if (HistoryCanWrite && pendingHistory > 0) WriteHistory();
                return null;
            }
            catch (IOException) { return "儲存失敗 · 請檢查 Neo 資料夾後重試"; }
            catch (UnauthorizedAccessException) { return "儲存失敗 · Neo 資料夾拒絕寫入"; }
        }

        private void PopulateDictionarySettings(Form dialog, FlowLayoutPanel panel)
        {
            var input = new TextBox {Width = 240, MaxLength = 64, AccessibleName = "筆畫反查字詞",
                BackColor = SystemColors.Window, ForeColor = SystemColors.WindowText};
            var result = new NeoLookupResult {ReadOnly = true, Multiline = true,
                Width = 480, Height = 82, AccessibleName = "筆畫反查結果", BackColor = SystemColors.Window, ForeColor = SystemColors.WindowText};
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
            searchRow.Controls.Add(new NeoEditFrame(input));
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
            var learner = new NeoCheckBox {Text = "記住選字及接字", Checked = history.Enabled, Enabled = !disableLearning, AutoSize = true};
            learner.CheckedChanged += delegate { history.Enabled = learner.Checked; MarkHistoryChanged(); };
            panel.Controls.Add(Section("筆畫反查"));
            panel.Controls.Add(searchRow);
            panel.Controls.Add(new NeoEditFrame(result));
            panel.Controls.Add(Section("本機字庫與學習"));
            panel.Controls.Add(dataRow);
            panel.Controls.Add(learner);
            panel.Controls.Add(CreateButton("清除學習記錄", delegate
            {
                if (MessageBox.Show(dialog, "清除選字及接字記錄？", "ChineseStroke Neo", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
                history.Clear(); MarkHistoryChanged();
                note.Text = "已清除選字及接字記錄";
            }, "reset"));
            panel.Controls.Add(note);
        }

        private V3StrokePhrases v3StrokePhrases;
        private ColdPredictions coldPredictions;
        private volatile NativeLanguageV3 languageV3;
        private readonly object transformerLifetime = new object();
        private volatile NativeTransformer transformer;
        private bool transformerClosed, transformerStarted;
        private volatile string transformerStatus = "未啟用";
        private volatile string v3Status = "未啟用";

        internal string LanguageStatus
        {
            get
            {
                var neural = transformer;
                string status = neural == null ? transformerStatus : neural.IsAvailable ?
                    "已載入，成功推理 " + neural.InferenceCalls + " 次" : "推理失敗，已回退";
                return "V3 " + v3Status + " · Transformer " + status;
            }
        }
        internal bool IsTransformerLoaded { get { return transformer != null && transformer.IsAvailable; } }

        internal void EnableTransformer(bool background)
        {
            if (!LanguageV3Configured) { transformerStatus = "缺少 V3 模型，採用統計回退"; return; }
            lock (transformerLifetime)
            {
                if (transformerStarted || transformerClosed) return;
                transformerStarted = true;
                transformerStatus = "載入中";
            }
            if (background) System.Threading.ThreadPool.QueueUserWorkItem(_ => LoadTransformer());
            else LoadTransformer();
        }

        private void LoadTransformer()
        {
            string status;
            var loaded = NativeTransformer.TryLoad(out status);
            lock (transformerLifetime)
            {
                if (!transformerClosed)
                {
                    transformerStatus = status;
                    transformer = loaded;
                }
                else if (loaded != null) loaded.Dispose();
            }
        }
        private bool LanguageV3Configured { get; set; }
        internal bool UsesCommitContext { get { return LanguageV3Configured || coldPredictions != null; } }

        internal void EnableLanguageV3(bool background)
        {
            if (UsesCommitContext) return;
            coldPredictions = ColdPredictions.Load();
            var resource = Assembly.GetExecutingAssembly().GetManifestResourceStream("LanguageV3Hash");
            if (resource == null) { v3Status = "建置沒有模型指紋"; return; }
            string expected;
            using (var reader = new StreamReader(resource, Encoding.ASCII)) expected = reader.ReadToEnd();
            string path = Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location), "Neo.Language.v3.bin");
            if (!File.Exists(path)) { v3Status = "找不到模型檔案"; return; }
            LanguageV3Configured = true;
            v3Status = "載入中";
            if (background) System.Threading.ThreadPool.QueueUserWorkItem(_ => LoadLanguageV3(path, expected));
            else LoadLanguageV3(path, expected);
        }

        private void LoadLanguageV3(string path, string expected)
        {
            try
            {
                var model = NativeLanguageV3.Load(path, expected);
                v3StrokePhrases = V3StrokePhrases.Load();
                languageV3 = model;
                v3Status = "已載入";
            }
            catch (IOException) { v3Status = "模型無法讀取"; }
            catch (UnauthorizedAccessException) { v3Status = "模型無法存取"; }
            catch (InvalidDataException) { v3Status = "模型格式或指紋不符"; }
        }

        private bool CanOfferLanguageV3(string word)
        {
            if (word.Length == 0 || word.Length > 16) return false;
            foreach (string glyph in HongKongVocabulary.Elements(word))
                if (dictionary.Codes(glyph).Count == 0 ||
                    HongKongVocabulary.GetRanking(glyph).Form == HongKongVocabulary.Form.SimplifiedOnly)
                    return false;
            return true;
        }

        internal string[] CommitSuggestions(string previous, string[] context)
        {
            var offers = StatisticalCommitSuggestions(previous, context);
            var model = languageV3;
            var neural = transformer;
            if (offers.Length < 2 || neural == null || !neural.IsAvailable || model == null ||
                context.Length == 0 ||
                history.Suggest(previous, Array.Empty<string>()).Length != 0)
                return offers;
            return neural.Rerank(offers, context, model.ProtectsCantonese(context));
        }

        private string[] StatisticalCommitSuggestions(string previous, string[] context)
        {
            if (coldPredictions != null && context.Length == 1 && context[0] == previous)
            {
                var completions = coldPredictions.Lookup(previous).Where(CanOfferLanguageV3).Take(10).ToArray();
                var legacyCold = HongKongVocabulary.Suggest(previous).Where(CanOfferCommittedTerm);
                if (completions.Length > 0 || HongKongVocabulary.Elements(previous).Count() == 1)
                {
                    var cold = history.Suggest(previous, completions.Concat(legacyCold).Distinct(StringComparer.Ordinal).ToArray())
                        .Where(CanOfferCommittedTerm).Take(10).ToArray();
                    return cold.Length > 0 ? cold : GroundedContinuations(previous, context, languageV3);
                }
            }
            var model = languageV3;
            if (context.Length == 0) return Suggestions(previous);
            if (model == null)
            {
                var pending = Suggestions(previous);
                return pending.Length > 0 ? pending : GroundedContinuations(previous, context, null);
            }
            var legacy = HongKongVocabulary.Suggest(previous).Where(word => dictionary.Codes(word).Count > 0).ToArray();
            if (model.ProtectsCantonese(context))
            {
                var protectedOffers = history.Suggest(previous, legacy).Where(CanOfferCommittedTerm).ToArray();
                return protectedOffers.Length > 0 ? protectedOffers : GroundedContinuations(previous, context, model);
            }
            var proposed = model.Predict(0, context, previous, 20).Where(CanOfferLanguageV3).Take(10).ToArray();
            var phrases = model.Predict(1, context, previous, 20).Where(CanOfferLanguageV3).Take(10).ToArray();
            var combined = new List<string>(20);
            for (int i = 0; i < Math.Max(proposed.Length, phrases.Length) && combined.Count < 10; i++)
            {
                if (i < proposed.Length && !combined.Contains(proposed[i])) combined.Add(proposed[i]);
                if (i < phrases.Length && combined.Count < 10 && !combined.Contains(phrases[i])) combined.Add(phrases[i]);
            }
            var defaults = legacy.Take(3).Concat(combined).Concat(legacy).Distinct(StringComparer.Ordinal).ToArray();
            var offers = history.Suggest(previous, defaults)
                .Where(word => combined.Contains(word) || CanOfferCommittedTerm(word)).Take(20).ToArray();
            return offers.Length > 0 ? offers : GroundedContinuations(previous, context, model);
        }

        private string[] GroundedContinuations(string previous, string[] context, NativeLanguageV3 model)
        {
            var result = new List<string>(10);
            if (coldPredictions != null && previous.Length > 0)
            {
                int first = System.Globalization.StringInfo.GetNextTextElement(previous).Length;
                result.AddRange(coldPredictions.Lookup(previous).Where(CanOfferLanguageV3).Take(10));
                if (result.Count == 0 && first < previous.Length)
                    result.AddRange(coldPredictions.Lookup(previous.Substring(first)).Where(CanOfferLanguageV3).Take(10));
            }
            if (result.Count == 0 && model != null)
                result.AddRange(model.ObservedCharacters(context, previous).Where(CanOfferLanguageV3).Take(10));
            return result.ToArray();
        }

        private bool CanOfferCommittedTerm(string word)
        {
            return dictionary.Codes(word).Count > 0 || CanOfferLanguageV3(word);
        }

        internal bool IsLanguageV3Loaded { get { return languageV3 != null; } }

        internal List<string> PortableCandidates(string strokes, string previous)
        {
            return StrokeCandidates(strokes, previous, preferences.CompleteCodesOnly);
        }

        internal List<string> ContextualStrokeCandidates(string strokes, string previous, string[] predictions)
        {
            var matches = PortableCandidates(strokes, previous);
            dictionary.PromotePredictions(strokes, matches, predictions);
            return matches;
        }

        internal List<string> StrokeCandidates(string strokes, string previous, bool exact)
        {
            var candidates = dictionary.Candidates(strokes, history.Enabled ? history.Counts : null, Suggestions(previous), exact);
            if (languageV3 != null && v3StrokePhrases != null)
                v3StrokePhrases.AddMatches(strokes, candidates, exact);
            return candidates;
        }

        internal string[] Suggestions(string previous)
        {
            return history.Suggest(previous, HongKongVocabulary.Suggest(previous))
                .Where(word => dictionary.Codes(word).Count > 0).ToArray();
        }

        internal void LearnCommit(string previous, string word)
        {
            if (history.Record(previous, word) && HistoryCanWrite && ++pendingHistory >= 10 &&
                AutomaticHistory)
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

        internal static string ShowStrokes(string code) { return string.Concat(code.Select(key => Glyphs[key])); }

        private bool AutomaticHistory { get { return fixtureIndependentHistory || EffectiveStorage == StorageMode.Automatic; } }

        private void MarkHistoryChanged()
        {
            if (!HistoryCanWrite) return;
            pendingHistory++;
            if (AutomaticHistory) SaveHistory();
        }

        private void WriteHistory()
        {
            history.Save(historyPath);
            pendingHistory = 0;
        }

        private void SaveHistory()
        {
            try { WriteHistory(); }
            catch (IOException) { DowngradeStorage(); }
            catch (UnauthorizedAccessException) { DowngradeStorage(); }
        }

        private void DowngradeStorage()
        {
            historyWritable = false;
            pendingHistory = 0;
            historyStatus = "個人字頻儲存不可用 · 本次改用唯讀";
        }

        internal void PlayLifecycleSound(bool startup)
        {
            if (startup ? preferences.StartupSound : preferences.ExitSound)
                NeoSound.Play(startup, preferences.Volume);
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

        private void ShowNotices(IWin32Window owner, bool product = false)
        {
            using (var dialog = new Form {Text = product ? "ChineseStroke Neo · 程式授權" : "字庫來源與授權", Width = 700, Height = 545, StartPosition = FormStartPosition.CenterParent})
            {
                var text = new TextBox {Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Font = font};
                var assembly = Assembly.GetExecutingAssembly();
                using (var license = new StreamReader(assembly.GetManifestResourceStream(product ? "NeoLicense" : "StrokeLicense")))
                    text.Text = license.ReadToEnd();
                if (!product)
                    using (var notices = new StreamReader(assembly.GetManifestResourceStream("StrokeNotices")))
                        text.Text = notices.ReadToEnd() + "\n\n" + text.Text;
                text.Text = text.Text.Replace("\r\n", "\n").Replace("\n", Environment.NewLine);
                dialog.Controls.Add(text);
                dialog.ShowDialog(owner);
            }
        }

        public void Dispose()
        {
            lock (transformerLifetime)
            {
                transformerClosed = true;
                if (transformer != null) transformer.Dispose();
                transformer = null;
            }
            Microsoft.Win32.SystemEvents.UserPreferenceChanged -= OnSystemPreferenceChanged;
            if (HistoryCanWrite && pendingHistory > 0 && AutomaticHistory) SaveHistory();
            Icon.Dispose();
            sectionFont.Dispose();
            font.Dispose();
        }
    }
}
