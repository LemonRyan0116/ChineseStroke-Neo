# Windows 內置輸入法開發安排

內置模式可用 Windows Text Services Framework（TSF）實作。預計先支援 Windows 11 x64 和香港繁體中文語言設定。免安裝版可繼續獨立運行。TSF 測試版需要單獨註冊及移除。

| 里程碑 | 驗收 |
|---|---|
| 在測試 Windows 建置原生 x64 COM 文字服務及測試主程式 | 使用 MSVC C++ 和 Windows SDK。確認 DLL 可載入及正常卸載，並以測試 COM 類別把註冊與移除限制在測試環境。 |
| 接入 Neo 的筆畫碼與選字規則 | 用固定的字庫版本驗證 U／I／O／J／K、候選排序及 UJ／UIUKUU 的回歸案例。 |
| 建立 TSF 鍵盤事件與組字 | 透過焦點文件的 edit session 建立與結束組字。驗證未提交時可以退格、取消及切換欄位。候選窗跟隨插入點。 |
| 驗證跨程式 | 先測記事本的組字、選字和取消，再測 Word 及瀏覽器。檢查密碼欄、不同架構和移除後的輸入法清單。 |

本機目前可編譯 C# 桌面版，並已偵測到 Visual Studio Community 的 MSVC 元件及 Windows SDK include。TSF 服務、C++ 端到端建置及安裝／移除流程仍待開發或驗證。環境版本見 [STATUS.md](../docs/STATUS.md)。

[Microsoft TSF 註冊說明](https://learn.microsoft.com/en-us/windows/win32/tsf/text-service-registration) · [Microsoft TSF IME 範例](https://github.com/microsoft/Windows-classic-samples/tree/main/Samples/IME)
