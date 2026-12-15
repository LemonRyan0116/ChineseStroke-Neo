using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Media;
using System.Windows.Forms;

namespace T9StrokeNeo
{
    internal sealed class NeoHotkeyCapture : TextBox
    {
        internal Func<Keys, bool> CaptureKey;

        internal bool AcceptKey(Keys key)
        {
            return CaptureKey != null && CaptureKey(key);
        }

        protected override bool ProcessCmdKey(ref Message message, Keys keyData)
        {
            return AcceptKey(keyData) || base.ProcessCmdKey(ref message, keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (AcceptKey(e.KeyData)) e.SuppressKeyPress = true;
            else base.OnKeyDown(e);
        }
    }

    internal sealed partial class NeoSession
    {
        internal bool TryChangeShortcuts(Keys direct, Keys compose, Func<Keys, Keys, bool> bindShortcuts)
        {
            if (!NeoPreferences.IsHotkey(direct) || direct == compose ||
                compose != Keys.None && !NeoPreferences.IsHotkey(compose) ||
                bindShortcuts != null && !bindShortcuts(direct, compose)) return false;
            preferences.Hotkey = direct;
            preferences.ComposeHotkey = compose;
            return true;
        }

        internal void OpenSettings() { OpenSettings(null); }

        internal void OpenSettings(string previewFile, Func<Keys, Keys, bool> bindShortcuts = null)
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
                Func<Keys, Keys, bool> setShortcuts = (direct, compose) => TryChangeShortcuts(direct, compose, bindShortcuts);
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

                bool updating = false, readyToRender = false;
                string error = null;
                var shortcutNotice = new Label {AutoSize = true};
                var bindingFields = new System.Collections.Generic.List<Action>();
                var about = CreateAboutPage(dialog, titleFont, captionFont);
                var learning = new Label {AutoSize = true, MaximumSize = new Size(520, 0)};
                var storage = new NeoChoice("儲存模式", "僅本次", "手動儲存", "自動儲存");
                var theme = new NeoChoice("介面主題", "Light · 淺色", "Dark · 深色", "System · 跟隨 Windows");
                var size = new NeoChoice("候選字級", "標準", "大", "特大");
                var automatic = ToggleSetting("啟動後自動跟隨可輸入欄位");
                var follow = ToggleSetting("手動啟用後跟隨文字欄");
                var complete = ToggleSetting("只顯示完整筆畫碼");
                var punctuation = ToggleSetting("中文標點");
                var composeQuick = ToggleSetting("Neo 中文模式 · 按 Q 開啟 Smart Compose");
                var composeApps = new TextBox {Width = 230, MaxLength = 512, AccessibleName = "優先組字的程式",
                    Margin = new Padding(4), BorderStyle = BorderStyle.None};
                var startupSound = SoundSwitch("啟動時播放");
                var exitSound = SoundSwitch("退出時播放");
                var volume = new NeoSlider {Minimum = 0, Maximum = 100, TickFrequency = 25, SmallChange = 5, LargeChange = 10,
                    Width = 255, Height = 36, AutoSize = false, AccessibleName = "音效音量"};
                var volumeLabel = new Label {AutoSize = true, Margin = new Padding(4, 6, 0, 0)};
                var summary = new Label {AutoSize = true, MaximumSize = new Size(500, 0)};
                var previewPane = new NeoPreviewCard {Height = 180, Width = 500, Margin = new Padding(0, 8, 0, 0),
                    AccessibleName = "候選窗即時預覽"};
                var candidate = new CandidatePopup(delegate { }, delegate { }, delegate { }) {
                    TopMost = false, TopLevel = false, TabStop = false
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
                    candidate.ShortcutHints = preferences.PageHint;
                    var language = preferences.KeyFor(InputAction.Language);
                    if (language != Keys.None) candidate.ShortcutHints += "  ·  " + NeoPreferences.KeyLabel(language) + " 中／英";
                    candidate.Display("oj", words, 0,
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
                    automatic.Checked = preferences.AutoActivate;
                    follow.Checked = preferences.FollowFocus;
                    follow.Enabled = !automatic.Checked;
                    complete.Checked = preferences.CompleteCodesOnly;
                    punctuation.Checked = preferences.ChinesePunctuation;
                    composeQuick.Checked = preferences.ComposeQuickKey;
                    composeApps.Text = preferences.ComposeApplications;
                    startupSound.Checked = preferences.StartupSound;
                    exitSound.Checked = preferences.ExitSound;
                    volume.Value = preferences.Volume;
                    volumeLabel.Text = preferences.Volume + "%";
                    foreach (var refresh in bindingFields) refresh();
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
                    preferences.AutoActivate = automatic.Checked;
                    preferences.FollowFocus = follow.Checked;
                    preferences.CompleteCodesOnly = complete.Checked;
                    preferences.ChinesePunctuation = punctuation.Checked;
                    preferences.ComposeQuickKey = composeQuick.Checked;
                    preferences.ComposeApplications = NeoPreferences.NormalizeComposeApplications(composeApps.Text);
                    preferences.StartupSound = startupSound.Checked;
                    preferences.ExitSound = exitSound.Checked;
                    preferences.Volume = volume.Value;
                    error = null;
                    syncControls();
                    if (EffectiveStorage == StorageMode.Automatic) saveChanges();
                };
                foreach (var choice in new[] {theme, size, storage})
                    choice.SelectedIndexChanged += delegate { changed(); };
                foreach (var box in new[] {automatic, follow, complete, punctuation, composeQuick, startupSound, exitSound})
                    box.CheckedChanged += delegate { changed(); };
                composeApps.Validated += delegate
                {
                    if (composeApps.Text != preferences.ComposeApplications) changed();
                };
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
                    if ((snapshot.Hotkey != preferences.Hotkey || snapshot.ComposeHotkey != preferences.ComposeHotkey) &&
                        !setShortcuts(snapshot.Hotkey, snapshot.ComposeHotkey))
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

                Action bindingChanged = delegate
                {
                    error = null;
                    shortcutNotice.Text = "";
                    syncControls();
                    if (EffectiveStorage == StorageMode.Automatic) saveChanges();
                };

                Func<string, InputAction?, bool, NeoFieldRow> makeBindingRow = (title, action, compose) =>
                {
                    var field = new NeoHotkeyCapture {ReadOnly = true, Width = 175, AccessibleName = title,
                        Cursor = Cursors.Hand, ShortcutsEnabled = false};
                    bool capturing = false;
                    Action refresh = delegate
                    {
                        if (!capturing)
                            field.Text = action.HasValue ? preferences.BindingLabel(action.Value) :
                                compose ? preferences.ComposeHotkeyLabel : preferences.HotkeyLabel;
                    };
                    Action cancel = delegate
                    {
                        capturing = false;
                        shortcutNotice.Text = "";
                        refresh();
                    };
                    Action begin = delegate
                    {
                        if (!field.Focus()) return;
                        capturing = true;
                        field.Text = "按鍵 · Esc 取消";
                        shortcutNotice.Text = action == InputAction.Language ? "單按 Shift 或 Ctrl。" :
                            action.HasValue ? "按一個實體鍵。" : "按至少兩個修飾鍵加字母或數字。";
                    };
                    field.Click += delegate { begin(); };
                    field.LostFocus += delegate { if (capturing) cancel(); };
                    field.CaptureKey = binding =>
                    {
                        Keys key = binding & Keys.KeyCode;
                        if (!capturing)
                        {
                            if (key != Keys.Enter && key != Keys.Space) return false;
                            begin();
                            return true;
                        }
                        if (key == Keys.Escape) { cancel(); return true; }
                        bool language = action == InputAction.Language;
                        if (!language && (key == Keys.ShiftKey || key == Keys.ControlKey || key == Keys.Menu)) return true;
                        if (action.HasValue ? preferences.TrySetKey(action.Value, language ? key : binding) :
                            setShortcuts(compose ? preferences.Hotkey : binding, compose ? binding : preferences.ComposeHotkey))
                        {
                            cancel();
                            bindingChanged();
                        }
                        else
                        {
                            field.Text = "衝突或無效 · 重試";
                            shortcutNotice.Text = "此鍵已使用或無法設定。Esc 取消。";
                        }
                        return true;
                    };
                    bindingFields.Add(refresh);
                    var reset = CreateButton("還原", delegate
                    {
                        if (action.HasValue ? preferences.ResetKey(action.Value) :
                            setShortcuts(compose ? preferences.Hotkey : NeoPreferences.DefaultHotkey,
                                compose ? NeoPreferences.DefaultComposeHotkey : preferences.ComposeHotkey))
                            bindingChanged();
                        else
                        {
                            field.Text = "還原失敗 · 鍵位已使用";
                            shortcutNotice.Text = "預設鍵已被佔用。可先改開相衝的鍵，或還原全部。";
                        }
                    }, "reset");
                    reset.AccessibleName = "還原" + title;
                    return LabeledSetting(title, new NeoEditFrame(field), reset);
                };

                Func<string, InputAction?, NeoFieldRow> bindingRow = (title, action) => makeBindingRow(title, action, false);
                pages[0].Controls.Add(summary);
                pages[0].Controls.Add(CreateButton("調整外觀", delegate { selected = 3; selectPage(); }));
                pages[0].Controls.Add(new Label {Text = "每一筆，皆精準。", AutoSize = true, Margin = new Padding(3, 18, 3, 6)});
                pages[1].Controls.AddRange(new Control[] {automatic, follow, complete, punctuation});
                pages[2].Controls.Add(new Label {Text = "香港繁體中文", AutoSize = true});
                PopulateDictionarySettings(dialog, pages[2]);
                pages[3].Controls.AddRange(new Control[] {Section("主題與字級"),
                    LabeledSetting("介面主題", theme), LabeledSetting("候選字級", size),
                    Section("候選窗預覽 · OJ"), previewPane});
                pages[4].Controls.AddRange(new Control[] {
                    CreateButton("還原全部鍵位", delegate
                    {
                        if (!setShortcuts(NeoPreferences.DefaultHotkey, NeoPreferences.DefaultComposeHotkey))
                        {
                            shortcutNotice.Text = "預設全域快捷鍵已被佔用，原有鍵位已保留。";
                            return;
                        }
                        preferences.ResetInputKeys();
                        bindingChanged();
                    }, "reset"),
                    new Label {Text = "點選鍵位或按 Enter 開始擷取，Esc 取消。", AutoSize = true},
                    shortcutNotice, Section("筆畫鍵位"),
                    bindingRow("橫  一", InputAction.Horizontal), bindingRow("豎  丨", InputAction.Vertical),
                    bindingRow("撇  丿", InputAction.Left), bindingRow("點／捺  丶", InputAction.Dot),
                    bindingRow("折  乛", InputAction.Turn), bindingRow("萬用筆畫", InputAction.Wildcard),
                    bindingRow("標點符號", InputAction.Punctuation), Section("候選操作"),
                    bindingRow("上一頁", InputAction.Previous), bindingRow("下一頁", InputAction.Next),
                    bindingRow("提交選中字詞", InputAction.Commit), bindingRow("取消輸入／收起候選", InputAction.Cancel),
                    bindingRow("刪除筆畫", InputAction.Erase),
                    new Label {Text = "1–9／0 數字選字 · ↑／↓ 移動選取", AutoSize = true},
                    Section("語言及全域快捷鍵"), bindingRow("切換中文／英文", InputAction.Language),
                    CreateButton("停用單鍵中英切換", delegate { preferences.DisableLanguageTap(); bindingChanged(); }),
                    bindingRow("暫停／恢復輸入", null),
                    makeBindingRow("Smart Compose", null, true), composeQuick,
                    LabeledSetting("優先組字的程式", new NeoEditFrame(composeApps)),
                    new Label {Text = "輸入程式檔名（例如 example.exe），以逗號分隔。\n在已確認的文字欄按筆畫鍵直接開啟組字。", AutoSize = true},
                    CreateButton("停用 Smart Compose 快捷鍵", delegate
                    {
                        if (setShortcuts(preferences.Hotkey, Keys.None)) bindingChanged();
                    })});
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
                pages[7].Controls.Add(about);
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
                                if (row != null) row.Fit(availableWidth, compact || selected == 4, scale);
                                else if (control == about)
                                {
                                    about.MaximumSize = new Size(availableWidth, 0);
                                    about.MinimumSize = new Size(availableWidth, 0);
                                }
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
                        if (Environment.GetEnvironmentVariable("T9_NEO_TEST_FRAME_TRANSITIONS") == "1")
                            File.WriteAllText(previewFile + ".transitions.txt", dialog.TestFrameTransitions());
                        int scroll;
                        if (int.TryParse(Environment.GetEnvironmentVariable("T9_NEO_TEST_SETTINGS_SCROLL"), out scroll))
                            pageHosts[selected].ScrollTo(scroll);
                        NeoPaint.CapturePopup(dialog, previewFile);
                        var origin = dialog.PointToScreen(Point.Empty);
                        File.WriteAllText(previewFile + ".frame.txt", string.Format(
                            "Window {0}x{1}; client {2}x{3}; offset {4},{5}; corner clipped {6}; center inside {7}",
                            dialog.Width, dialog.Height, dialog.ClientSize.Width, dialog.ClientSize.Height,
                            origin.X - dialog.Left, origin.Y - dialog.Top, dialog.Region != null && !dialog.Region.IsVisible(0, 0),
                            dialog.Region != null && dialog.Region.IsVisible(dialog.Width / 2, dialog.Height / 2)));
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

        private TableLayoutPanel CreateAboutPage(Form dialog, Font titleFont, Font captionFont)
        {
            const string project = "https://github.com/LemonRyan0116/ChineseStroke-Neo";
            var card = new TableLayoutPanel {AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 1, Margin = new Padding(0), Padding = new Padding(0, 6, 0, 6)};
            card.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            var logo = new NeoLogo {Size = new Size(144, 72), Anchor = AnchorStyles.None, Margin = new Padding(0, 6, 0, 8)};
            card.Controls.Add(logo);
            Action<string, Font, int> text = (value, face, bottom) =>
                card.Controls.Add(new Label {Text = value, Font = face, Anchor = AnchorStyles.None, AutoSize = true,
                    TextAlign = ContentAlignment.MiddleCenter, Margin = new Padding(0, 0, 0, bottom)});
            text("ChineseStroke Neo", titleFont, 9);
            text("Precision in Every Stroke.", captionFont, 4);
            text("每一筆，皆精準。", font, 9);
            text("v" + Application.ProductVersion, captionFont, 8);
            text("Git " + Program.BuildCheckpoint(), font, 5);
            text(LanguageStatus, font, 14);

            var features = new NeoSettingRow {ColumnCount = 3, Dock = DockStyle.Fill, AutoSize = true,
                Padding = new Padding(0, 10, 0, 14), Margin = new Padding(0, 0, 0, 10)};
            foreach (string feature in new[] {"Portable\n免安裝", "Offline\n離線運作", "Open Source\n開放原始碼"})
            {
                features.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / 3));
                features.Controls.Add(new Label {Text = feature, Font = captionFont, TextAlign = ContentAlignment.MiddleCenter,
                    Anchor = AnchorStyles.None, AutoSize = true, Margin = new Padding(2, 0, 2, 0)});
            }
            card.Controls.Add(features);
            var info = new NeoSettingRow {ColumnCount = 2, Dock = DockStyle.Fill, AutoSize = true,
                Padding = new Padding(0, 0, 0, 14), Margin = new Padding(0, 0, 0, 10)};
            info.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            info.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
#if NEO_CNS
            const string dictionaryName = "CNS11643 全字庫", dictionaryLicense = "政府資料開放授權條款第 1 版";
#else
            const string dictionaryName = "Rime Stroke 字碼", dictionaryLicense = "上游 LGPL-3.0";
#endif
            foreach (var pair in new[] {"開發者", "LemonRyan", "Neo 原創程式", "MIT License", dictionaryName, dictionaryLicense, "HKCanCor", "CC BY 4.0", "粵典公開頻率", "公有領域", "OpenCC", "Apache-2.0", "視覺設計", "Graphite & Jade",
                "版本渠道", "Portable Beta"})
                info.Controls.Add(new Label {Text = pair, UseMnemonic = false, AutoSize = true, Margin = new Padding(4, 3, 4, 6),
                    Anchor = info.Controls.Count % 2 == 0 ? AnchorStyles.Left : AnchorStyles.Right});
            card.Controls.Add(info);
            var links = new FlowLayoutPanel {AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(0), WrapContents = true};
            links.Controls.Add(CreateButton("GitHub", delegate { OpenProjectLink(dialog, project); }));
            links.Controls.Add(CreateButton("回報問題", delegate { OpenProjectLink(dialog, project + "/issues"); }));
            links.Controls.Add(CreateButton("程式授權", delegate { ShowNotices(dialog, true); }));
            links.Controls.Add(CreateButton("字庫來源與第三方授權", delegate { ShowNotices(dialog); }));
            card.Controls.Add(links);
            return card;
        }

        private static void OpenProjectLink(Form owner, string url)
        {
            try
            {
                using (var link = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) {UseShellExecute = true})) { }
            }
            catch (System.ComponentModel.Win32Exception)
            {
                MessageBox.Show(owner, url, "無法開啟瀏覽器", MessageBoxButtons.OK, MessageBoxIcon.Information);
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
                else if (child is NeoLogo) child.ForeColor = palette.Accent;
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
