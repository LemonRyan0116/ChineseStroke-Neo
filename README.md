![ChineseStroke Neo — 每一筆，皆精準。](docs/media/release/hero.svg)

[**下載 Windows 免安裝版**](https://github.com/LemonRyan0116/ChineseStroke-Neo/releases/tag/v0.7.0-beta.1) · [圖文入門](docs/QUICK-START.md) · [English](README.en.md)

ChineseStroke Neo 是免費、開源的 Windows 筆畫輸入法，優先照顧香港繁體中文和粵語。解壓即可使用，輸入全程離線。

**現行公開測試版為 v0.7.0-beta.1。** Windows x64 下載資產包含離線 V3、Transformer 及相應 Runtime。 [新版公告](docs/releases/v0.7.0-beta.1.zh-HK.md)

## 一分鐘輸入第一個字

1. 在 Releases 展開 **Assets**，下載檔名有 `Windows` 的 Neo ZIP。
2. 右鍵選 **解壓縮全部**，開啟解壓後的資料夾，雙擊 `Neo.exe`。
3. 開啟記事簿，確認 Neo 處於中文模式。在空白欄按 `O`、`J`、`1`，輸入「人」。

![新版 Neo 原生候選窗。輸入 O、J 後，「人」排在第一位。](docs/assets/tutorial/candidate.png)

[從下載開始，逐步跟圖操作 →](docs/QUICK-START.md)

## 五筆成字，離線聯想

![Neo 預設筆畫及快捷鍵圖。U 橫、I 豎、O 撇、J 點捺、K 折。](docs/assets/tutorial/keyboard.svg)

- **香港繁體及粵語優先**　輸入常用字、詞及粵語字。設定內可用字詞反查筆順。
- **離線語言引擎**　統計模型提供接詞。本版加入 CPU 上的 INT8 Transformer 輔助排序，並保留統計回退。
- **免安裝**　整個解壓資料夾可搬到另一個本機位置或 USB。執行時使用 Windows 的 .NET Framework，毋須另裝 Python 或使用 GPU。

## Smart Compose

記事簿、一般瀏覽器文字欄或 Word 能直接打字時，照常用 Neo 輸入。在 WhatsApp Desktop 或 Steam 的可貼上文字欄，看不到 Neo 候選窗時，可手動開啟 Smart Compose 試用。按 `Ctrl+Alt+K`，或右鍵點 Neo 系統匣圖示並選 **Smart Compose**。組字後按 **複製並收起**，點回目標欄，再按 `Ctrl+V`。`Q` 單鍵開窗在真人驗收仍未成功。 [Smart Compose 圖文步驟](docs/QUICK-START.md#smart-compose)

## 相容性

Browser、Word 和 ChatGPT 有歷史直接輸入回報。WhatsApp Desktop、Steam 及 League 客戶端以手動 Compose 為待覆驗路徑。League 對局中文輸入仍未解決。各程式的 Direct、手動 Compose、自動開窗與原欄提交狀態見[相容性一覽](docs/PORTABLE-COMPATIBILITY.md)。

## 常見問題

**要下載哪個 ZIP？** 選 Releases 的 Windows ZIP。開發者才需要 GitHub 的 Source code ZIP。

**看不到 Neo？** 點 Windows 系統匣的「顯示隱藏圖示」箭嘴。在 Neo 選單可開設定、暫停或退出。

**系統提示發行者不明？** 目前資產未有數碼簽署。先從本專案 Releases 下載並對照該版本的 SHA-256。組織管理的裝置以當地政策為準。 [逐步核對 SHA-256](docs/QUICK-START.md#核對下載)

**拔出 USB 前要做甚麼？** 從 Neo 系統匣選單退出，再使用 Windows 安全移除硬件。

## 開發與授權

[原生建置與測試](docs/BUILD.md) · [新版變更](docs/releases/v0.7.0-beta.1.zh-HK.md) · [第三方資料及署名](native/THIRD_PARTY_NOTICES.md) · [CNS11643](native/CNS11643-NOTICES.md)

Neo 原創程式碼採用 [MIT License](LICENSE)。字庫、語料及 Runtime 依個別條款。鳴謝 CNS11643、HKCanCor、粵典 words.hk、OpenCC、Rime Stroke，以及提供早期筆畫輸入參考的 [Alex T9 筆劃輸入法](https://t9input.blogspot.com/2019/06/windows-t9.html)。
