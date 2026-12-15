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


## NEO-COMPAT-001 架構研究

可讓 Portable 與註冊的 Native TSF 共享 Phase C 資源、候選排序和 session 行為。現有 `StrokeDictionary`、`TypingHistory`、`HongKongVocabulary` 可形成核心邊界。`NeoSession` 的 PortableCandidates、Suggestions、LearnCommit 可定義合約，但目前 session 同時擁有 WinForms 設定及儲存。先把設定及儲存轉成明確的宿主輸入，再用既有 rank replay 比對兩個入口，避免另寫排序。每個輸入工作階段各自持有組字、前文和學習狀態。

| 方案 | 技術評估 |
|---|---|
| 小型原生 TSF DLL ＋ 可選本機核心行程 | 用受 OS 保護的本機 IPC 呼叫現有受控核心，可保留 C# 實作。首要風險為鍵盤同步回覆延遲、IPC 可用性和行程生命週期。以受限的同一使用者 IPC、具上限的同步時間、文件世代及每一 context 的 session 做原型。遇到超時、服務不可用或焦點變更就取消。 |
| 原生 TSF DLL ＋ 原生核心函式庫 | 移除 IPC，但需要證明 Phase C 行為與資料一致，並處理不同架構的載入與記憶體。現階段保留為比較選項。 |

TSF 透過 `ITfKeystrokeMgr` 的 key sink 處理按鍵，在已確認的同一 `ITfContext` 透過 edit session 執行組字、選字及提交，並用 `ITfContextView::GetTextExt` 取得插入區域。延後的 edit session 執行前再次核對 context 與世代。密碼、PIN、私人或無法安全核實的 Input Scope 關閉組字、學習和候選。IPC 或日誌不得傳輸宿主現有文字。以 TSF profile 啟用與否避免兩個前端同時接管按鍵，保留 Portable 的獨立免安裝入口。

驗收前提包括普通權限與離線、x86／x64 宿主、UWP／WinUI、註冊與完整移除、桌面與輸入 profile 切換、拒絕編輯工作階段及密碼欄。先在核准的隔離環境以 Microsoft 範例測試 edit session，量度冷啟動、按鍵至候選／提交和 RAM，通過 Phase C 回放後再測實際宿主。本輪未實作或註冊 TSF。

Weasel 以 Windows TSF 前端接 librime，顯示前端與核心分層的可行性；PIME 也將 Windows 文字服務和輸入模組分開。僅採架構參考。若日後移用任何程式碼，須先核實對應檔案的授權及再分發條件。 [Weasel TSF](https://github.com/rime/weasel/tree/master/WeaselTSF) · [librime](https://github.com/rime/librime) · [PIME](https://github.com/EasyIME/PIME) · [Windows IME 要求](https://learn.microsoft.com/en-us/windows/apps/develop/input/input-method-editor-requirements) · [TSF 註冊](https://learn.microsoft.com/en-us/windows/win32/tsf/text-service-registration) · [RequestEditSession](https://learn.microsoft.com/en-us/windows/win32/api/msctf/nf-msctf-itfcontext-requesteditsession) · [GetTextExt](https://learn.microsoft.com/en-us/windows/win32/api/msctf/nf-msctf-itfcontextview-gettextext) · [InputScope](https://learn.microsoft.com/en-us/windows/win32/api/inputscope/ne-inputscope-inputscope)
