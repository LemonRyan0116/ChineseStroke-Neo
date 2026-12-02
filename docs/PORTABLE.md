# Neo 0.5.1 · 便攜底座驗證

## 0.5.4 驗收版

- 移除舊試打工作台及其視窗初始化。日常啟動使用只在系統匣待命的訊息迴圈，設定及候選窗按需顯示。
- 設定明確標示淺色及深色主題。內建測試檢查啟動時沒有開啟應用程式視窗、長筆畫碼反查及字詞拆字反查。

## 0.5.3 開發進度

- 雙擊啟動後只顯示系統匣圖示。自動待命模式每次驗證目前文字欄，合格後才啟用該欄的輸入處理。可在設定停用自動待命，或按 Ctrl+Alt+J 暫停／恢復。
- 系統匣及候選窗齒輪打開同一設定視窗。候選窗在輸入時出現。Esc 收起，提交後有聯想才繼續顯示。
- 港式候選排序及可重現的語料實驗見 [RANKING.md](RANKING.md)。

## 0.5.2 開發進度

- 使用者已確認 0.5.1 能在 Edge 輸入，地址欄的候選窗出現在左下角。0.5.2 保留既有提交方式，定位優先採用原生插入點，無原生位置時使用同一已驗證欄位的 UI Automation 邊界。可拖動「中／英」至本欄適合的位置。
- 預設單按 Shift 切中英、Space 翻頁、Enter 或數字選字。設定可改 Space 提交、Tab 提交及停用 Shift。工作台預設隱藏，候選窗齒輪直接開啟同色設定。
- 無歷史紀錄時，短碼搜尋優先呈現常用繁體字及粵語字。完整碼仍可找出罕用字。聯想最多沿用兩個 Neo 已提交的字，切欄時清除。字頻與接字仍依個人記錄設定處理。
- 驗收順序是乾淨字庫的候選排序、Shift 組合鍵和選字，再到 Edge 網址列、網頁文字欄及 Notepad 的定位、拖動及切欄。Windows 註冊、合併及發行沿用專案開發指引。
- 已通過內建自測，包括九個完整碼／短兩筆的冷啟動查字案例、候選窗定位運算及 Shift 按鍵狀態。外部測試欄這次未取得前景焦點，Edge 與 Notepad 仍待實測。

## 基準與拆分

本機 0.5 基準是 `a6d6328`。公開 `main` 最新查證為 `94245f6`，為 GitHub 獨立提交的來源預覽。開發在 `dev/0.5.1-portable`。原版 yong.exe 未執行或修改。0.5 的 `Composer.ProcessCmdKey` 只在 Neo 文字框獲得焦點時調用。候選提交由 `output.SelectedText` 寫入同一文字框。0.5.1 沿用原有字庫、排序及字頻，另加便攜介面。

| 方案 | 運作與取捨 |
|---|---|
| RegisterHotKey | 只負責快捷鍵啟用及停用。不能用來擷取一般單鍵序列而同時保證其他程式的正常鍵盤輸入。 |
| WH_KEYBOARD_LL | 只在明確啟用一個可驗證文字欄期間安裝。Win32 焦點和 UIA 識別共同限制送出位置。鉤子不做字庫查找或 UIA 跨程序查詢。其他按鍵、修飾鍵、注入事件照常傳遞。插入前會再驗證目標。 |
| SendInput Unicode | 以 UTF-16 鍵事件提交，涵蓋補充平面。無剪貼簿依賴。插入受 UIPI 和宿主處理方式限制。焦點驗證與插入是不同的 Windows 呼叫，不能承諾原子性。 |
| UI Automation＋GetGUIThreadInfo | UIA 只查可編輯狀態、密碼標記與欄位識別。只有原生 caret 可用時按 caret 定位，其餘定位在工作區左下。宿主未提供足夠 UIA 屬性就拒絕啟用。 |
| 無啟動候選窗 | WS_EX_NOACTIVATE 與 WM_MOUSEACTIVATE 配合，選字點擊以保留原本文字焦點為目標，須實測。 |
| TSF／IMM | TSF 可取得系統組字、上下文和原生整合，需要註冊文字服務。IMM 是相容舊式 IME 的路徑。兩者延後至獨立驗證階段。 |

[Microsoft · RegisterHotKey](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-registerhotkey) · [Microsoft · LowLevelKeyboardProc](https://learn.microsoft.com/en-us/windows/win32/winmsg/lowlevelkeyboardproc) · [Microsoft · SendInput](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-sendinput) · [Microsoft · Window styles](https://learn.microsoft.com/en-us/windows/win32/winmsg/extended-window-styles)

## 功能對照

「文件」為產品或原作者的公開聲明。「靜態」為本機檔案或原始碼查核。「待驗」為缺少實機證據。

| 項目 | Alex 1.0 | Yong 最新正式線 | ChineseStrokeIME | Neo 0.5 | Neo 0.5.1 的驗收 |
|---|---|---|---|---|---|
| 輸入路徑 | 外掛及 IME 資料夾。靜態含 Hook／SendInput／剪貼簿 imports | 正式發布線有更新，外掛與內置須另行版本驗證 | 文件描述免安裝及 SendInput | 靜態限自身文字框 | 可撤銷的文字欄啟用。程式碼已建置，宿主待驗 |
| USB／唯讀 | 免安裝有原作者文件。寫入時間和目標未確認 | 免安裝及實際寫入須依具體版本追蹤 | 文件描述免安裝，唯讀待驗 | 程式可攜，個人化寫 AppData | 預設唯讀，工作階段學習。實體 USB、不同磁碟代號待驗 |
| 字庫／推薦 | 靜態有 T9、聯想檔與 auto_move=1 | 候選排序或字庫依個別碼表設定 | 文件描述用戶字庫及智能聯想 | 已核對 102,533 個上游漢字與粵語排序 | 沿用排序與資料，不新增發行來源 |
| UI／學習 | 常駐操作有文件 | 不同皮膚、版本待驗 | 文件有縮小工具列、多螢幕 | 單行候選及反查可測 | 暫用實驗候選窗，三個產品方向待選 |
| 安全／相容／效能 | 只作本地靜態鑑識，無動態結論 | 待驗 | 文件警告防毒相容風險，實測待驗 | 內部輸入流程通過自測 | 外部宿主、密碼欄、資源回收、延遲待實機驗證 |

`dumpbin /imports yong.exe` 查到 SetWindowsHookExW、UnhookWindowsHookEx、SendInput、keybd_event 及多個剪貼簿 API。它只證明二進制引用，不能確定外掛執行時的路徑、鉤子種類或哪條檔案操作曾觸發 USB 警告。本機 `.yong` 有 `cj_user.txt`、`pinyin.usr`、設定及備份。由現有檔案推斷 USB 警告原因仍無充分證據。要驗證可於批准的隔離 Windows 及測試 USB 用 Process Monitor 追蹤 File System／Registry，測啟動、選字和退出三個時段。

[Alex 作者頁](https://t9input.blogspot.com/2019/06/windows-t9.html) · [Yong 發布線](https://yong.dgod.net/read.php?fid=2&tid=1) · [ChineseStrokeIME](https://github.com/Yamazaki427858/ChineseStrokeIME_Releases) · [Process Monitor](https://learn.microsoft.com/en-us/sysinternals/downloads/procmon)

## 本地資料與測試

| 啟動 | 資料規則 |
|---|---|
| 雙擊 | 只讀既有同資料夾詞頻，新增學習留在記憶體。勾選齒輪內的儲存選項才會寫入介面偏好。 |
| `--read-only` | 可讀取既有同資料夾詞頻和偏好。學習與設定變更限當次執行。 |
| `--no-learning` | 不讀舊個人頻率、不學習。 |
| `--portable-write` | 用同一程式資料夾的 TSV。寫入失敗後本次停寫並保留 RAM 功能。既有 0.5 AppData 記錄須由使用者自行決定是否搬移。 |

自測產物只可在獲准的測試機上執行。程式碼自測寫入顯式指定的測試報告，部分測試另用暫存資料，不能用這個診斷程序判斷正式啟動的零寫入。使用既有 Windows .NET Framework 4.x WinForms 和 UI Automation。終端使用者毋須 VS、Python 或 Node。仍要驗證乾淨 Windows、USB、唯讀媒體和 Microsoft Defender。

本機驗證 Visual Studio Community 18.12.1 完成安裝。x64 MSVC 以 Windows SDK 10.0.26100.0 成功編譯及執行含 `msctf.h` 的 Debug 和 Release 探針。x86 編譯器亦已定位。CMake 為 4.3.1-msvc1，MSBuild 為 18.12.3。Neo 的 Debug/Release 自測均通過，包含原有排序、補充平面 Unicode 編碼、外部按鍵白名單、工作階段零資料寫入、儲存失敗時的 RAM 退化及停用學習。對照測試載入原版詞表的 123,534 筆只讀資料，程式只輸出數量。

在互動式 Windows 重現外部測試，可將本次建置的 EXE 由桌面互動終端執行：

```powershell
Start-Process .\T9-Stroke-Neo-0.5.1-settings.exe -ArgumentList @('--test-portable-direct', 'portable-report.txt') -Wait
Get-Content portable-report.txt
```

此測試只能對它自己啟動的 Win32 文字欄提交固定測試字，拒絕其他前景程序。另以實體鍵盤驗證快捷鍵和候選操作。UIA 外部程序回應、不能取得安全屬性的輸入欄、快速切窗、hook 逾時與 Unicode 的宿主差異，都是下一輪的主要實測風險。

### 相容性驗收

| 優先級 | 驗收場景 | 結果 |
|---|---|---|
| P0 | 分離的 Win32 文字欄，應收到「人」且密碼欄拒絕啟用 | 開發環境未能讓測試子程序取得前景焦點，未驗證 |
| P0 | 記事本、Windows Search、Chrome 地址列／搜尋、Chrome/Edge/Firefox 的 input、textarea、contenteditable | 待互動式 Windows 測試 |
| P0 | 實體鍵盤、滑鼠選字、切窗、停用、異常退出、其他鍵照常傳遞 | 純程式碼按鍵規則自測。真實鍵盤／焦點待驗 |
| P0 | USB、不同磁碟代號、唯讀、儲存拒絕、離線、寫入與網路追蹤 | 儲存狀態與退化測試另見自測，實體及 OS 活動待驗 |
| P1 | Word、Excel、PowerPoint、Discord、VS Code、Steam Chat | 待驗 |
| P2 | 遊戲正常聊天、視窗／無邊框／全螢幕 | 待驗。只用標準 API 和遊戲允許的方式 |

驗收樣本：`OJ1 → 人`、`UIUKUU → 掃`、反查 `𨋢`、快速換欄與轉入密碼欄。以連續 50 次實體鍵盤事件量度按鍵到候選繪製的 P95，目標 30ms；以五次乾淨啟動量度冷啟動，目標 1 秒。另測 100/125/150/200% DPI、高對比、只讀與正常／異常退出。程式碼自測並不代表已達效能或安全目標。

## 設計與工具

Figma 原有檔新增三個可編輯候選及引導提案：Native Fluent、Precision Minimal、Mobile Familiar。對照 Apple 筆畫鍵位及 Raycast 的快捷鍵入口。正式設計系統在提案確認後再展開。初步 tokens 取 4/8/12/16px 間距、候選正文與數字分層、狀態文字及選中提示可獨立辨識。三案的明暗、高對比和 DPI 須另外驗收。

實際工具包括：Figma MCP 建立可編輯稿；GitHub MCP 確認公開 HEAD；Visual Studio Community 的 MSVC、dumpbin、CMake、MSBuild；本機 Git、Python、Node。Microsoft WinApp CLI 的 `winapp-setup` 和 `winapp-ui-automation` 參考檔已在 Audit 資料夾，CLI 未安裝。Context7 按依賴需求使用，Playwright 可準備瀏覽器輸入頁，但不代表實體鍵盤與 Windows IME 測試。Windows 原生 UI 通道目前不可用。

[Apple · 中文筆畫輸入](https://support.apple.com/guide/chinese-input-method/stroke-traditional-cim4f7c4c6a9/mac) · [Microsoft · WinApp CLI](https://github.com/microsoft/WinAppCli) · [Raycast · Quicklinks and shortcuts](https://manual.raycast.com/)

## 發行與簽署

原始碼公開不等於原版 Yong、Alex 資料、字型或字庫已有轉載許可。固定 Rime Stroke Git blob、保留通知、分開檢查衍生字庫來源。Neo 原創程式碼採用 MIT License。思源黑體及 Noto CJK 可逐檔核對 OFL 後考慮。Windows 系統字型只在已裝環境引用。HKSCS 字表的 Unicode 收錄和字碼品質皆要用實際資料測。

SignPath Foundation 是免費申請路線。先選 OSI 授權、持續維護公開原始碼、確定所有權和第三方授權、啟用雙重認證、建立提交／審查／簽署責任及首頁的 Code Signing Policy，再使用受信任的 GitHub Actions 建置提交申請。由基金會審批，完成核准的 artifact configuration 才處理成品簽署。申請資格及可用方案以官方條款為準。未申請、未簽署。

後續用鎖定版本的 CI 建置、SBOM、SHA‑256、artifact attestations 和官方發布頁追蹤成品。Authenticode 是簽署身份，GitHub attestations 是建置來源。惡意程式偵測、啟發式誤報、SmartScreen 信譽、Smart App Control 執行政策分別驗證。保留安全設定。需申報誤報時，應先審查紀錄並取得提交樣本的同意。

[SignPath 條款](https://signpath.org/terms) · [GitHub 整合](https://docs.signpath.io/trusted-build-systems/github) · [GitHub Attestations](https://docs.github.com/en/actions/security-for-github-actions/using-artifact-attestations/using-artifact-attestations-to-establish-provenance-for-builds) · [Microsoft 簽署選項](https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/code-signing-options) · [Microsoft 樣本提交](https://www.microsoft.com/en-us/wdsi/filesubmission)
