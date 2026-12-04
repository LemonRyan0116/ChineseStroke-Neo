# ChineseStroke Neo

![ChineseStroke Neo，Precision in Every Stroke，Windows、0.6.0-beta.1 本機候選及 Portable](docs/media/release/hero.svg)

香港繁體中文及粵語的 Windows 免安裝筆畫輸入工具。離線組字、十個候選可翻頁，支援筆畫反查、常用詞及接詞聯想。介面採用 Graphite & Jade，可切換深淺色及自訂鍵位。

[English](README.en.md) · [現有公開版 v0.5.5](https://github.com/LemonRyan0116/ChineseStroke-Neo/releases/tag/v0.5.5)

**現有公開版本為 v0.5.5。** 解壓後開啟 `T9-Stroke-Neo-0.5.5-portable.exe`。

**v0.6.0-beta.1 為本機驗收候選。** 下方實測畫面及可調鍵位來自該版本。候選版程式名為 `Neo.exe`，尚無公開下載。

## 一分鐘試打

![橫 U、豎 I、撇 O、點或捺 J、折 K](docs/media/release/five-strokes.svg)

1. 開啟已下載的公開版，點選一般可輸入的文字欄。如 Neo 仍在待命，按 `Ctrl+Alt+J` 啟用。
2. 依次按 **O → J → 1** 輸入「人」。可再試「十」`U I`、「口」`I K U`、「日」`I K U U`、「有」`U O O K U U`，再按畫面上的候選編號。
3. 點候選窗齒輪，打開「語言與字庫」的筆畫反查。可查「喺」、「攞」或「𨋢」。

![實際 WinForms 候選窗，OJ 的第一個候選為人](docs/media/release/runtime-candidate.png)

| 預設按鍵 | 動作 |
|---|---|
| `U I O J K` | 橫、豎、撇、點／捺、折 |
| `L`／`P` | 萬用一筆／標點 |
| 上排 `1–9`／`0` | 按候選編號選字 |
| `↑`／`↓`、`Enter` | 移動選取、提交 |
| `-`／`Page Up` | 上一頁 |
| `Space`／`=`／`Page Down` | 下一頁 |
| `Esc`／`Backspace` | 取消組字／刪除一筆 |
| 單按 `Shift` | 切換中英文 |
| `Ctrl+Alt+J` | 暫停／恢復直接輸入 |

![實際設定視窗與 Graphite & Jade 快速鍵頁](docs/media/release/runtime-settings.png)

## 相容性與已知問題

以下是本機候選版的驗收及已知限制。

| 宿主 | 狀態 |
|---|---|
| 標準 Win32 文字欄與密碼欄 | 專用宿主通過普通文字提交、密碼欄拒絕 |
| 瀏覽器、ChatGPT、Microsoft Word | 曾有使用者成功回報，最新版本待逐項重驗 |
| WhatsApp Desktop | 仍未支援。本機只核對安裝版本及程式入口 |
| Steam Desktop | 安裝已確認，搜尋欄、聊天與 Overlay 尚無驗證結果 |

**NEO-PERF-002 為 P0／Open。** 長時間 RAM 增幅仍待對照。混合 DPI、不同工作列配置及原生應用相容性有待實機覆驗。

## 私隱與資料儲存

組字、個人字頻和聯想在本機處理。以下為本機候選版的儲存行為。普通可寫模式下，產品設定在改動時自動儲存，學習預設只在記憶體。只有明確以 `--portable-write` 啟動才允許持久化學習資料。`--read-only`／`--session-only` 禁止寫入，`--no-learning` 停用學習且跳過歷史檔。資料保存在程式資料夾。

## 建置與授權

建置公開版請從 [v0.5.5 原始碼](https://github.com/LemonRyan0116/ChineseStroke-Neo/tree/v0.5.5) 開始。Windows 建置需要 Python 3 和 .NET Framework C# 編譯器。當前 main 的字庫輸入及建置入口見 [native/build.py](native/build.py)。

Neo 原創程式碼採用 [MIT](LICENSE)。字碼有獨立的上游條款，詳見 [第三方資料](native/THIRD_PARTY_NOTICES.md)。本機 Beta 語言模型另使用 HKCanCor（CC BY 4.0）、OpenCC（Apache-2.0）及粵典 words.hk 公有領域頻率。鳴謝 Rime Stroke、上述語言資料作者及提供早期筆畫輸入參考的 [Alex T9 筆劃輸入法](https://t9input.blogspot.com/2019/06/windows-t9.html)。
