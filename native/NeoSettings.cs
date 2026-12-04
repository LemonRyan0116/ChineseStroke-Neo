using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Media;
using System.Reflection;
using System.Windows.Forms;

namespace T9StrokeNeo
{
    internal sealed partial class NeoSession
    {
        internal void OpenSettings() { OpenSettings(null); }

        internal void OpenSettings(string previewFile, Func<Keys, bool> bindHotkey = null)
        {
            var opening = preferences.Copy();
            var desktop = Screen.FromPoint(Cursor.Position).WorkingArea;
            Size available;
            using (var desktopGraphics = Graphics.FromHwnd(IntPtr.Zero))
                available = new Size((int)(desktop.Width * 96f / desktopGraphics.DpiX),
                    (int)(desktop.Height * 96f / desktopGraphics.DpiY));
            using (var titleFont = new Font(font.FontFamily, 18, FontStyle.Bold))
            using (var captionFont = new Font(font.FontFamily, 11, FontStyle.Bold))
            using (var dialog = new NeoSettingsWindow {Text = "ChineseStroke Neo · 設定", StartPosition = FormStartPosition.CenterScreen,
                ClientSize = new Size(Math.Max(1, Math.Min(1080, available.Width - 48)),
                    Math.Max(1, Math.Min(760, available.Height - 64))), MaximizeBox = false, MinimizeBox = false,
                MinimumSize = new Size(Math.Min(580, available.Width), Math.Min(450, available.Height)),
                Font = font, AutoScaleDimensions = new Size(96, 96), AutoScaleMode = AutoScaleMode.Dpi, Icon = Icon})
            {
                var layout = new TableLayoutPanel {Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 3, Margin = new Padding(0)};
                layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 216));
                layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
                layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
                layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
                layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                var caption = new TableLayoutPanel {Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1,
                    Margin = new Padding(0, 0, 0, 1), Padding = new Padding(12, 0, 8, 0)};
                caption.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 38));
                caption.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
                caption.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 38));
                var logo = new NeoLogo {Size = new Size(31, 26), Anchor = AnchorStyles.Left, Margin = new Padding(0)};
                var captionText = new Label {Text = dialog.Text, Font = captionFont, Dock = DockStyle.Fill,
                    TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true, Margin = new Padding(0)};
                var captionClose = new NeoButton("close") {Bare = true, AccessibleName = "關閉設定",
                    AutoSize = false, Dock = DockStyle.Fill, Margin = new Padding(0, 4, 0, 4)};
                captionClose.Click += delegate { dialog.Close(); };
                caption.Controls.Add(logo, 0, 0);
                caption.Controls.Add(captionText, 1, 0);
                caption.Controls.Add(captionClose, 2, 0);
                caption.MouseDown += dialog.DragCaption;
                captionText.MouseDown += dialog.DragCaption;
                logo.MouseDown += dialog.DragCaption;
                var nav = new FlowLayoutPanel {Dock = DockStyle.Fill, AutoScroll = false, FlowDirection = FlowDirection.TopDown,
                    WrapContents = false, Padding = new Padding(11, 20, 10, 12), Margin = new Padding(0, 0, 1, 0)};
                var navHeading = new Label {Text = "產品設定", AutoSize = true, Margin = new Padding(13, 0, 3, 10)};
                nav.Controls.Add(navHeading);
                var body = new Panel {Dock = DockStyle.Fill, Margin = new Padding(0)};
                var footer = new NeoSettingRow {Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 4,
                    Padding = new Padding(20, 12, 20, 12), Margin = new Padding(0, 1, 0, 0)};
                footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
                for (int i = 0; i < 3; i++) footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
                var status = new Label {AutoSize = true, AccessibleName = "儲存狀態",
                    Anchor = AnchorStyles.Left, Margin = new Padding(2, 0, 4, 0)};
                var save = new NeoButton(null) {Text = "儲存設定", Primary = true};
                var restore = new NeoButton("reset") {Text = "還原變更"};
                footer.Controls.Add(status, 0, 0);
                footer.Controls.Add(CreateButton("關閉", dialog.Close), 1, 0);
                footer.Controls.Add(restore, 2, 0);
                footer.Controls.Add(save, 3, 0);
                layout.Controls.Add(caption, 0, 0); layout.SetColumnSpan(caption, 2);
                layout.Controls.Add(nav, 0, 1);
                layout.Controls.Add(body, 1, 1);
                layout.Controls.Add(footer, 0, 2); layout.SetColumnSpan(footer, 2);
                dialog.Controls.Add(layout);
                string[] titles = {"一般", "輸入與候選", "語言與字庫", "外觀與預覽", "快速鍵", "音效", "私隱與儲存", "關於"};
                string[] icons = {"settings", "keyboard", "book", "display", "keyboard", "sound", "lock", "info"};
                var pages = new FlowLayoutPanel[titles.Length];
                var pageHosts = new NeoPageViewport[titles.Length];
                var navigation = new NeoButton[titles.Length];
                var headings = new Label[titles.Length];
                int selected = 0;
                NeoPalette palette = null;
                Action showPreview = delegate { };
                Action sizeRows = delegate { };
                Action selectPage = delegate
                {
                    for (int i = 0; i < pages.Length; i++)
                    {
                        pageHosts[i].Visible = i == selected;
                        navigation[i].CurrentPage = i == selected;
                        navigation[i].AccessibleDescription = i == selected ? "目前頁面" : "";
                        palette.Style(navigation[i]);
                    }
                    sizeRows();
                    showPreview();
                };
                for (int i = 0; i < pages.Length; i++)
                {
                    int index = i;
                    pages[i] = new FlowLayoutPanel {FlowDirection = FlowDirection.TopDown,
                        WrapContents = false, Padding = new Padding(32, 19, 30, 18)};
                    headings[i] = new Label {Text = titles[i], Font = titleFont, AutoSize = true};
                    pages[i].Controls.Add(headings[i]);
                    pageHosts[i] = new NeoPageViewport(pages[i]) {Dock = DockStyle.Fill, Visible = false};
                    body.Controls.Add(pageHosts[i]);
                    navigation[i] = new NeoButton(icons[i]) {Text = titles[i], Navigation = true, AutoSize = false,
                        Size = new Size(192, 42), Margin = new Padding(0, 0, 0, 8)};
                    navigation[i].Click += delegate { selected = index; selectPage(); };
                    nav.Controls.Add(navigation[i]);
                }

                bool updating = false, capturing = false, readyToRender = false;
                string error = null;
                var shortcutNotice = new Label {AutoSize = true};
                var hotkey = new TextBox {ReadOnly = true, Width = 200, AccessibleName = "輸入快捷鍵"};
                var hotkeyFrame = new NeoEditFrame(hotkey);
                var capture = new NeoButton(null) {Text = "變更快捷鍵"};
                var learning = new Label {AutoSize = true, MaximumSize = new Size(520, 0)};
                var storage = new NeoChoice("儲存模式", "僅本次", "手動儲存", "自動儲存");
                var theme = new NeoChoice("介面主題", "Light · 淺色", "Dark · 深色", "System · 跟隨 Windows");
                var size = new NeoChoice("候選字級", "標準", "大", "特大");
                var space = new NeoChoice("Space 功能", "翻到下一頁", "提交選中字詞");
                var submit = new NeoChoice("提交鍵", "Enter", "Tab");
                var automatic = ToggleSetting("啟動後自動跟隨可輸入欄位");
                var follow = ToggleSetting("手動啟用後跟隨文字欄");
                var complete = ToggleSetting("只顯示完整筆畫碼");
                var shift = ToggleSetting("單按 Shift 切換中英文");
                var startupSound = SoundSwitch("啟動時播放");
                var exitSound = SoundSwitch("退出時播放");
                var volume = new NeoSlider {Minimum = 0, Maximum = 100, TickFrequency = 25, SmallChange = 5, LargeChange = 10,
                    Width = 255, Height = 36, AutoSize = false, AccessibleName = "音效音量"};
                var volumeLabel = new Label {AutoSize = true, Margin = new Padding(4, 6, 0, 0)};
                var summary = new Label {AutoSize = true, MaximumSize = new Size(500, 0)};
                var previewPane = new NeoPreviewCard {Height = 180, Width = 500, Margin = new Padding(0, 8, 0, 0),
                    AccessibleName = "候選窗即時預覽"};
                var candidate = new CandidatePopup(delegate { }, delegate { }, delegate { }) {
                    TopMost = false, TopLevel = false, TabStop = false, CompactPreview = true
                };
                previewPane.Controls.Add(candidate);
                Action applyPalette = delegate
                {
                    var current = NeoPalette.Current(PrecisionDark);
                    if (ReferenceEquals(palette, current)) return;
                    palette = current;
                    dialog.BackColor = palette.Base;
                    dialog.ForeColor = palette.Text;
                    layout.BackColor = palette.Divider;
                    caption.BackColor = palette.Surface;
                    logo.ForeColor = palette.Accent;
                    body.BackColor = palette.Base;
                    nav.BackColor = palette.Sidebar;
                    navHeading.ForeColor = palette.Muted;
                    footer.BackColor = palette.Surface;
                    status.ForeColor = palette.Accent;
                    foreach (var page in pages) page.BackColor = palette.Base;
                    foreach (var host in pageHosts) host.Style(palette);
                    RecolorSettings(dialog, palette);
                    selectPage();
                };
                showPreview = delegate
                {
                    if (!readyToRender || selected != 3 || !previewPane.Visible) return;
                    int width = PageContentWidth(body, pages[selected]);
                    previewPane.Width = width;
                    var words = PortableCandidates("oj", "");
                    candidate.PageCount = Math.Max(1, (words.Count + 9) / 10);
                    candidate.ShortcutHints = preferences.SpacePages ? "Space 翻頁" : "PgUp / PgDn 翻頁";
                    if (preferences.TapShift) candidate.ShortcutHints += "  ·  Shift 中／英";
                    candidate.Display("oj", words.Take(10).ToArray(), 0, 0, false, words.Count > 10,
                        new Rectangle(8, 8, Math.Max(1, width - 16), 170), new Rectangle(8, 8, 1, 1),
                        true, PrecisionDark, CandidateFontSize);
                    previewPane.Height = candidate.Bottom + 10;
                    pageHosts[selected].Fit();
                };
                Action refreshStatus = delegate
                {
                    var mode = EffectiveStorage;
                    bool dirty = !preferenceFileExists || !preferences.Matches(savedPreferences) ||
                        HistoryCanWrite && pendingHistory > 0;
                    status.Text = error ?? (preferencesReadOnly ? "唯讀 · 僅本次" :
                        mode == StorageMode.SessionOnly ? "僅本次" : dirty ? "尚未儲存" : "已儲存");
                    save.Enabled = mode != StorageMode.SessionOnly && (dirty || error != null);
                    restore.Enabled = !preferences.Matches(mode == StorageMode.Manual ? savedPreferences : opening);
                    restore.Text = mode == StorageMode.Automatic ? "還原本次" : "還原變更";
                    learning.Text = StorageStatus + (HistoryCanWrite ? "" : " · 個人字頻檔不會寫入");
                    summary.Text = "主題 " + theme.SelectedText + "    字級 " + size.SelectedText + "\n" +
                        "暫停／恢復 " + preferences.HotkeyLabel + "    儲存 " + storage.SelectedText;
                };
                Action syncControls = delegate
                {
                    updating = true;
                    theme.SelectedIndex = preferences.Theme;
                    size.SelectedIndex = preferences.CandidateSize;
                    storage.SelectedIndex = (int)EffectiveStorage;
                    storage.Enabled = !preferencesReadOnly;
                    space.SelectedIndex = preferences.SpacePages ? 0 : 1;
                    submit.SelectedIndex = preferences.TabCommits ? 1 : 0;
                    automatic.Checked = preferences.AutoActivate;
                    follow.Checked = preferences.FollowFocus;
                    follow.Enabled = !automatic.Checked;
                    complete.Checked = preferences.CompleteCodesOnly;
                    shift.Checked = preferences.TapShift;
                    startupSound.Checked = preferences.StartupSound;
                    exitSound.Checked = preferences.ExitSound;
                    volume.Value = preferences.Volume;
                    volumeLabel.Text = preferences.Volume + "%";
                    hotkey.Text = preferences.HotkeyLabel;
                    updating = false;
                    applyPalette();
                    refreshStatus();
                    showPreview();
                };
                Action saveChanges = delegate
                {
                    error = PersistPreferences();
                    refreshStatus();
                };
                Action changed = delegate
                {
                    if (updating) return;
                    preferences.Theme = theme.SelectedIndex;
                    preferences.CandidateSize = size.SelectedIndex;
                    if ((int)EffectiveStorage != storage.SelectedIndex && !preferencesReadOnly)
                        preferences.Storage = (StorageMode)storage.SelectedIndex;
                    preferences.SpacePages = space.SelectedIndex == 0;
                    preferences.TabCommits = submit.SelectedIndex == 1;
                    preferences.AutoActivate = automatic.Checked;
                    preferences.FollowFocus = follow.Checked;
                    preferences.CompleteCodesOnly = complete.Checked;
                    preferences.TapShift = shift.Checked;
                    preferences.StartupSound = startupSound.Checked;
                    preferences.ExitSound = exitSound.Checked;
                    preferences.Volume = volume.Value;
                    error = null;
                    syncControls();
                    if (EffectiveStorage == StorageMode.Automatic) saveChanges();
                };
                foreach (var choice in new[] {theme, size, space, submit, storage})
                    choice.SelectedIndexChanged += delegate { changed(); };
                foreach (var box in new[] {automatic, follow, complete, shift, startupSound, exitSound})
                    box.CheckedChanged += delegate { changed(); };
                volume.ValueChanged += delegate { volumeLabel.Text = volume.Value + "%"; };
                volume.MouseUp += delegate { if (volume.Value != preferences.Volume) changed(); };
                volume.KeyUp += delegate { if (volume.Value != preferences.Volume) changed(); };
                volume.LostFocus += delegate { if (volume.Value != preferences.Volume) changed(); };
                save.Click += delegate { saveChanges(); };
                restore.Click += delegate
                {
                    var mode = EffectiveStorage;
                    if (mode == StorageMode.Automatic && MessageBox.Show(dialog,
                        "還原到開啟設定時的值，並寫入 Neo 資料夾？", dialog.Text, MessageBoxButtons.YesNo,
                        MessageBoxIcon.Question) != DialogResult.Yes) return;
                    var snapshot = (mode == StorageMode.Manual ? savedPreferences : opening).Copy();
                    if (snapshot.Hotkey != preferences.Hotkey && bindHotkey != null && !bindHotkey(snapshot.Hotkey))
                    {
                        error = "原有快捷鍵目前無法註冊";
                        refreshStatus();
                        return;
                    }
                    snapshot.Storage = mode == StorageMode.Automatic ? StorageMode.Automatic :
                        mode == StorageMode.SessionOnly ? preferences.Storage : snapshot.Storage;
                    preferences = snapshot;
                    error = null;
                    syncControls();
                    if (mode == StorageMode.Automatic) saveChanges();
                };

                Action<Keys> setHotkey = key =>
                {
                    if (bindHotkey != null && !bindHotkey(key))
                    {
                        shortcutNotice.Text = "此快捷鍵目前被佔用或無法註冊，請再試。";
                        return;
                    }
                    preferences.Hotkey = key;
                    capturing = false;
                    shortcutNotice.Text = "";
                    syncControls();
                    if (EffectiveStorage == StorageMode.Automatic) saveChanges();
                };
                capture.Click += delegate
                {
                    hotkey.Focus();
                    capturing = true;
                    hotkey.Text = "按 Ctrl+Alt 加英文字母或數字";
                    shortcutNotice.Text = "Esc 取消";
                };
                hotkey.PreviewKeyDown += delegate(object sender, PreviewKeyDownEventArgs e)
                {
                    if (capturing && e.KeyCode == Keys.Escape) e.IsInputKey = true;
                };
                hotkey.KeyDown += delegate(object sender, KeyEventArgs e)
                {
                    if (!capturing || e.KeyCode == Keys.Tab) return;
                    e.SuppressKeyPress = true;
                    if (e.KeyCode == Keys.Escape)
                    {
                        capturing = false;
                        shortcutNotice.Text = "";
                        hotkey.Text = preferences.HotkeyLabel;
                    }
                    else if (e.Modifiers == (Keys.Control | Keys.Alt) && NeoPreferences.IsHotkey(e.KeyCode))
                        setHotkey(e.KeyCode);
                };
                hotkey.LostFocus += delegate
                {
                    if (!capturing) return;
                    capturing = false;
                    shortcutNotice.Text = "";
                    hotkey.Text = preferences.HotkeyLabel;
                };

                pages[0].Controls.Add(summary);
                pages[0].Controls.Add(CreateButton("調整外觀", delegate { selected = 3; selectPage(); }));
                pages[0].Controls.Add(new Label {Text = "每一筆，皆精準。", AutoSize = true, Margin = new Padding(3, 18, 3, 6)});
                pages[1].Controls.AddRange(new Control[] {automatic, follow, complete,
                    LabeledSetting("Space 鍵", space), LabeledSetting("提交鍵", submit),
                    new Label {Text = "每頁最多十個候選字詞 · 1–9／0 選字 · Esc 收起", AutoSize = true}});
                pages[2].Controls.Add(new Label {Text = "香港繁體中文", AutoSize = true});
                PopulateDictionarySettings(dialog, pages[2]);
                pages[2].Controls.Add(shift);
                pages[3].Controls.AddRange(new Control[] {Section("主題與字級"),
                    LabeledSetting("介面主題", theme), LabeledSetting("候選字級", size),
                    Section("候選窗預覽 · OJ"), previewPane});
                pages[4].Controls.AddRange(new Control[] {LabeledSetting("暫停／恢復輸入", hotkeyFrame), capture,
                    CreateButton("還原預設快捷鍵", delegate { setHotkey(NeoPreferences.DefaultHotkey); }, "reset"),
                    shortcutNotice, new Label {Text = "Shift 切換中／英 · Space 依輸入設定翻頁或提交", AutoSize = true}});
                var level = LabeledSetting("音效音量", volume, volumeLabel);
                pages[5].Controls.AddRange(new Control[] {Section("事件音效"),
                    LabeledSetting("啟動音效", startupSound, CreateButton("試聽啟動音效", delegate { NeoSound.Play(true, volume.Value); })),
                    LabeledSetting("退出音效", exitSound, CreateButton("試聽退出音效", delegate { NeoSound.Play(false, volume.Value); })),
                    Section("音量"), level});
                pages[6].Controls.AddRange(new Control[] {LabeledSetting("儲存模式", storage), learning,
                    new Label {Text = "資料留在 Neo 程式資料夾。僅本次模式不寫入資料；個人字頻寫入須以 --portable-write 啟動。",
                        AutoSize = true, MaximumSize = new Size(420, 0)},
                    new Label {Text = "僅本次模式保留磁碟上最後一次儲存的設定供下次啟動載入。",
                        AutoSize = true, MaximumSize = new Size(420, 0)}});
                pages[7].Controls.AddRange(new Control[] {
                    new Label {Text = "ChineseStroke Neo " + Assembly.GetExecutingAssembly().GetName().Version.ToString(3), AutoSize = true},
                    new Label {Text = "Precision in Every Stroke.／每一筆，皆精準。", AutoSize = true},
                    CreateButton("程式授權", delegate { ShowNotices(dialog, true); }),
                    CreateButton("字庫來源與授權", delegate { ShowNotices(dialog); })});
                foreach (var host in pageHosts) host.TrackFocus(host.Content);
                float scale = 1f;
                bool layingOutRows = false;
                sizeRows = delegate
                {
                    if (!readyToRender || layingOutRows || body.ClientSize.Width <= 0) return;
                    layingOutRows = true;
                    try
                    {
                        bool compact = layout.ClientSize.Width < 790 * scale || body.ClientSize.Height < 400 * scale;
                        float navWidth = (compact ? 166 : 216) * scale;
                        if (layout.ColumnStyles[0].Width != navWidth)
                        {
                            layout.ColumnStyles[0].Width = navWidth;
                            layout.PerformLayout();
                        }

                        nav.SuspendLayout();
                        try
                        {
                            int rowWidth = Math.Max(1, (int)navWidth - 1 - nav.Padding.Horizontal);
                            int height = Math.Max((int)(27 * scale), Math.Min((int)(42 * scale),
                                (nav.ClientSize.Height - nav.Padding.Vertical - navHeading.Height - navHeading.Margin.Vertical)
                                    / navigation.Length - (int)(2 * scale)));
                            foreach (var button in navigation)
                            {
                                button.Size = new Size(rowWidth, height);
                                button.Margin = new Padding(0, 0, 0, (int)((compact ? 2 : 7) * scale));
                            }
                        }
                        finally { nav.ResumeLayout(); }

                        var page = pages[selected];
                        page.SuspendLayout();
                        try
                        {
                            page.Padding = compact ? new Padding((int)(18 * scale), (int)(12 * scale),
                                (int)(18 * scale), (int)(10 * scale)) :
                                new Padding((int)(32 * scale), (int)(19 * scale), (int)(30 * scale), (int)(18 * scale));
                            int width = PageContentWidth(body, page);
                            foreach (Control control in page.Controls)
                            {
                                int availableWidth = Math.Max(1, width - control.Margin.Horizontal);
                                if (control == headings[selected])
                                control.Margin = new Padding(0, 0, 0, (int)((compact ? 8 : 20) * scale));
                            else if (control is Label && control.Font == sectionFont)
                                control.Margin = new Padding(3, (int)((compact ? 4 : 12) * scale), 3, 3);
                            else if (control == previewPane)
                                control.Margin = new Padding(0, (int)((compact ? 4 : 8) * scale), 0, 0);
                            var row = control as NeoFieldRow;
                                var group = control as FlowLayoutPanel;
                                var edit = control as NeoEditFrame;
                                if (row != null) row.Fit(availableWidth, compact, scale);
                                else if (group != null)
                                {
                                    group.WrapContents = true;
                                    group.MaximumSize = new Size(availableWidth, 0);
                                    foreach (var frame in group.Controls.OfType<NeoEditFrame>())
                                        frame.Width = Math.Min(frame.PreferredFieldWidth, availableWidth - frame.Margin.Horizontal);
                                }
                                else if (edit != null) edit.Width = Math.Min(edit.PreferredFieldWidth, availableWidth);
                                else if (control is NeoCheckBox || control is Label)
                                    control.MaximumSize = new Size(availableWidth, 0);
                            }
                        }
                        finally { page.ResumeLayout(); }
                        pageHosts[selected].Fit();
                    }
                    finally { layingOutRows = false; }
                };
                Action resize = delegate { if (!layingOutRows) { sizeRows(); showPreview(); } };
                bool resizePending = false;
                dialog.ClientSizeChanged += delegate
                {
                    if (!readyToRender || resizePending) return;
                    resizePending = true;
                    dialog.BeginInvoke(new MethodInvoker(delegate
                    {
                        resizePending = false;
                        if (!dialog.IsDisposed) resize();
                    }));
                };
                dialog.Shown += delegate
                {
                    using (var graphics = dialog.CreateGraphics()) scale = graphics.DpiX / 96f;
                    readyToRender = true;
                    resize();
                };
                dialog.FormClosing += delegate(object sender, FormClosingEventArgs e)
                {
                    if (previewFile != null || EffectiveStorage == StorageMode.SessionOnly ||
                        error == null && !(HistoryCanWrite && pendingHistory > 0) &&
                        (preferences.Matches(savedPreferences) || preferences.Matches(opening))) return;
                    e.Cancel = MessageBox.Show(dialog, "關閉後未儲存的設定只會在這次執行期間保留。仍要關閉？",
                        dialog.Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes;
                };
                Microsoft.Win32.UserPreferenceChangedEventHandler themeChanged = delegate
                {
                    try { if (dialog.IsHandleCreated) dialog.BeginInvoke(new MethodInvoker(delegate { applyPalette(); showPreview(); })); }
                    catch (InvalidOperationException) { }
                };
                Microsoft.Win32.SystemEvents.UserPreferenceChanged += themeChanged;
                try
                {
                    if (previewFile != null)
                    {
                        string page = Environment.GetEnvironmentVariable("T9_NEO_TEST_SETTINGS_PAGE");
                        int index;
                        selected = int.TryParse(page, out index) && index >= 0 && index < pages.Length ? index : 3;
                        dialog.Opacity = 0;
                        syncControls();
                        dialog.Show();
                        readyToRender = true;
                        sizeRows();
                        showPreview();
                        Application.DoEvents();
                        NeoPaint.CaptureClient(dialog, previewFile);
                    }
                    else
                    {
                        syncControls();
                        dialog.ShowDialog();
                    }
                }
                finally { Microsoft.Win32.SystemEvents.UserPreferenceChanged -= themeChanged; }
            }
        }

        private static CheckBox ToggleSetting(string label)
        {
            return new NeoCheckBox {Text = label, AutoSize = true, FlatStyle = FlatStyle.Flat,
                Margin = new Padding(3, 6, 3, 8)};
        }

        private static NeoCheckBox SoundSwitch(string label)
        {
            return new NeoCheckBox {Text = label, AccessibleName = label, IsSwitch = true, AutoSize = false,
                Size = new Size(58, 34), Margin = new Padding(0, 0, 14, 0)};
        }

        private static int PageContentWidth(Control body, Control page)
        {
            return Math.Max(1, body.ClientSize.Width - page.Padding.Horizontal - SystemInformation.VerticalScrollBarWidth);
        }

        private static NeoFieldRow LabeledSetting(string label, Control field, Control trailing = null)
        {
            return new NeoFieldRow(label, field, trailing);
        }

        private static void RecolorSettings(Control root, NeoPalette palette)
        {
            foreach (Control child in root.Controls)
            {
                var button = child as NeoButton;
                var choice = child as NeoChoice;
                if (button != null)
                {
                    palette.Style(button);
                    if (choice != null) choice.StyleMenu(palette);
                }
                else if (child is NeoCheckBox) ((NeoCheckBox)child).Colors = palette;
                else if (child is NeoSlider) ((NeoSlider)child).Colors = palette;
                else if (child is TextBox)
                {
                    child.BackColor = palette.Surface;
                    child.ForeColor = palette.Text;
                }
                else if (!(child is CandidatePopup))
                {
                    var setting = child as NeoSettingRow;
                    var preview = child as NeoPreviewCard;
                    var frame = child as NeoEditFrame;
                    if (frame != null) frame.Colors = palette;
                    if (setting != null) setting.Colors = palette;
                    if (preview != null) preview.Colors = palette;
                    RecolorSettings(child, palette);
                }
                child.Invalidate();
            }
        }
    }

    internal static class NeoSound
    {
        internal static void Play(bool rising, int volume)
        {
            if (volume == 0) return;
            const int rate = 16000, frames = 1600;
            using (var wave = new MemoryStream(44 + 2 * frames))
            using (var writer = new BinaryWriter(wave))
            {
                writer.Write(new[] {'R', 'I', 'F', 'F'});
                writer.Write(36 + 2 * frames);
                writer.Write(new[] {'W', 'A', 'V', 'E', 'f', 'm', 't', ' '});
                writer.Write(16); writer.Write((short)1); writer.Write((short)1);
                writer.Write(rate); writer.Write(rate * 2); writer.Write((short)2); writer.Write((short)16);
                writer.Write(new[] {'d', 'a', 't', 'a'});
                writer.Write(frames * 2);
                double phase = 0;
                for (int i = 0; i < frames; i++)
                {
                    double fraction = (double)i / frames;
                    phase += 2 * Math.PI * (rising ? 520 + 260 * fraction : 780 - 260 * fraction) / rate;
                    writer.Write((short)(Math.Sin(phase) * Math.Sin(Math.PI * fraction) * volume * 85));
                }
                wave.Position = 0;
                try { using (var player = new SoundPlayer(wave)) player.PlaySync(); }
                catch (InvalidOperationException) { }
            }
        }
    }
}
