# T9 Stroke Neo

[下載 0.5.5 Windows 免安裝版](https://github.com/LemonRyan0116/ChineseStroke-Neo/releases/tag/v0.5.5)

## Windows 免安裝版 0.5

0.5 加入 Neo 自己的筆畫圖示，適用於 EXE、視窗標題和工作列。每頁十個候選保持同一行，數字與字詞分開顯示。較長字詞在窄窗可把滑鼠移到候選上看全稱。

Windows 內置輸入法的開發安排見 [TSF.md](native/TSF.md)。0.5 為可攜式桌面程式，在獨立的文字區組字。內置組字尚未實作或註冊。

### 從原始碼建置

在 Windows 上使用 Python 3 和 Windows 的 .NET Framework C# 編譯器。

```powershell
python native/build.py --download
```

建置會下載指定版本的上游字庫並核對 Git blob SHA。已有該版本，可將 `--download` 改為本機字庫路徑。完成後產生 `T9-Stroke-Neo-0.5.exe`。

Neo 原創程式碼採用 [MIT License](LICENSE)。字庫授權見 [第三方資料](native/THIRD_PARTY_NOTICES.md)。

## Windows 免安裝版 0.4

雙擊 `T9-Stroke-Neo-0.4.exe` 開啟。新版預設使用「暖霧」配色，也可切換「藍灰」。橫排候選仍顯示組字、選字數字和翻頁，工具列和文字操作改用有文字標籤的圖標按鈕。

- 「記住選字及接字」預設開啟。在 Neo 選字時，記錄所選漢字／詞及其前面的一至兩個漢字的出現次數。標點與換行會切斷接字。學到的聯想排在內建聯想前面。
- 資料只在本機 `%LOCALAPPDATA%\T9 Stroke Neo\typing-history.tsv` 儲存。取消勾選會停用記錄及個人化排序。「清除學習記錄」會清空已學到的選字與接字資料。
- Alex 的 v1 使用 Yong 引擎，Yong 的免安裝外掛模式能向部分前景應用程式提交文字，部分視窗可按 `class.txt` 走剪貼簿。其內置路徑則提供 IMM／TSF 模組，需另行註冊。這版 Neo 在自己的文字區組字，提交到其他程式仍需手動複製貼上。

## Windows 免安裝版 0.3

雙擊 `T9-Stroke-Neo-0.3.exe` 開啟。新版候選窗上方顯示組字，下方橫排數字和候選字，並將翻頁放在右側。在主程式可調字級、換深淺色和切換置頂。

- 預設提升港式常用字、短詞、輸入上下文和本次開啟期間的選字記憶。優先表是人工整理，並無聲稱使用真實用戶頻率。短碼會把常見字及詞排在部分生僻完整碼前。想按字碼核對可以勾「只顯示完整碼」。
- 內置 102,533 個上游漢字及百多個手選粵語和日常詞。上游同時包含非漢字資料，這版依 Unicode 區段移除非漢字資料列。全部入選的罕用漢字仍可按碼反查。
- 「按」後顯示「鈕、掣、鍵」等聯想，打筆畫會收窄；「今晚」後可聯想「有、冇、去、見」。反查找不到整個詞時會列出最多八個單字的筆畫碼。
- Windows 正式的跨程式組字需要註冊 Text Services Framework 文字服務及語言配置。0.3 為獨立離線工具，可用複製／貼上，Windows 未註冊新輸入法。 [Microsoft TSF 註冊說明](https://learn.microsoft.com/en-us/windows/win32/tsf/text-service-registration)

## Windows 免安裝版 0.2

在 Windows 11 雙擊 `T9-Stroke-Neo.exe` 開啟。程式用 Windows 內置的 .NET Framework，字庫已放進 EXE，執行時不需安裝器、管理員權限或網絡。程式有自己的文字區，輸入後可手動複製到其他應用程式。

- 內置 Rime Stroke 筆畫資料涵蓋 110,123 個不同漢字，另附標點和少量試用詞。完整匹配優先，其次是本次開啟期間記住的選字次數、常用字優先表和來源順序。
- 在「筆畫反查」輸入字，再點一組字碼即可帶入候選。按空白鍵提交高亮項。例如「呀」可用 `IKUUKKO` 或 `IKUUKIO`，「今」可用 `OJUK` 或 `OJJK`。
- 可選深淺色、三種候選字級、載入／卸載個人 Yong 表。內置資料和個人檔案在本機讀取，關閉程式便清除本次選字記憶和個人表。來源可在程式內查看。

此版本是原生 Windows 試打工具。系統輸入法註冊、直接對局聊天組字及不同屏幕的 DPI 表現仍待驗證。這個本機開發 build 未作程式簽署。字庫來源及固定版本見 [THIRD_PARTY_NOTICES.md](native/THIRD_PARTY_NOTICES.md)。以 Python 執行 `native/build.py` 並傳入固定版本的上游碼表可重建。For developers，傳入 `--self-test <報告路徑>` 可在 EXE 執行內置驗證。

## HTML 0.1 試打版

以下是本機開發歷史的操作記錄。公開原始碼預覽只包含目前的 Windows 桌面版。

這個免安裝原型用來試打、比較候選選字方式和測試港式字碼。直接雙擊開啟 `T9-Stroke-Neo.html`，瀏覽器會從本機載入單一檔案，文字留在頁面。輸入完可按「複製文字」再手動貼到其他程式的文字欄。筆畫組字限於頁面的文字區。連線只用於你主動點開來源連結時開啟相應網頁。

## 試打一分鐘

1. 在文字區按 `O J 1` 輸入「人」。
2. 按 `U O I K` 找「冇」。把「喺」、「攞」或「𨋢」貼到反查欄可看試用筆畫碼。
3. 按 `L` 替代一筆。出候選後按上排 `1–9 / 0` 選字，或用方向鍵及空白鍵。`- / =` 翻頁，`Esc` 取消。`P` 顯示標點。右側按鈕亦能輸入筆畫。
4. 「個人字表」可選你自己的 `Yong_Alex_v1/mb/T9.txt`。程式從 UTF-8 的 `[data]` 段只讀字碼與漢字／標點列。隨包的程式、巨集和網址不會載入。個人表在記憶體與試用字碼併用，可隨時卸載。排序是本原型的規則。
5. 「記住選字次數」預設關閉，開啟後只儲存選字次數。可在頁面清除。瀏覽器對本機檔案儲存的支援不同。

試用詞條把單字筆畫串接，屬原型規格。示範聯想使用少量人工設定。候選頁長、空白鍵提交和左右翻頁是試打台作出的操作選擇，與原版的精確行為仍須逐項比對。

## Windows 與英雄聯盟

| 測試 | 方法及結果紀錄 |
|---|---|
| 瀏覽器試打 | 比較鍵盤、可見提示、深淺色、特大候選字，並測補充平面字的顯示與複製。 |
| 已有 Windows IME | 正常切換已有的系統中文輸入法，在桌面編輯器、聯盟大廳聊天及私人自訂對局聊天欄分別手動試打。每處記錄能否顯示候選、提交中文、使用退格及維持焦點。 |
| 免安裝手動貼上 | 只在聊天欄原生接受貼上時測試。用試打台複製後自行貼上。記錄「可貼上」「無反應」或「字形缺失」，大廳和對局分別記錄。 |
| Weasel／Yong 實測 | 待確認測試環境及安裝／執行同意後，才在正式來源取得的版本上重跑桌面測試。遊戲只用原生聊天欄，沿用遊戲與 Vanguard 的正常設定。 |

Weasel 舊有議題報告過進入對局後打不到中文，現行版本的相容性待測。試打台本身並未安裝 Windows 輸入服務。遊戲實測不需全域鍵盤監聽、自動發送、修改遊戲或變更 Vanguard。 [Weasel #285](https://github.com/rime/weasel/issues/285) · [Riot 第三方應用程式說明](https://support-leagueoflegends.riotgames.com/hc/en-us/articles/225266848-Third-Party-Applications) · [Microsoft IME](https://learn.microsoft.com/en-us/windows/apps/develop/input/input-method-editor)

## 字碼及來源

原型介面與程式為本項目新作，小量港式字碼參考 Rime Stroke 2.0 碼表，將 h／s／p／n／z 映射為 u／i／o／j／k。部分來源有多組異碼，本版每個示範字暫選一組。Rime Stroke 專案附 LGPL-3.0 授權，碼表記載 CNS11643、北大中文論壇與擴充資料等來源。分發前應按實際來源及字庫版本覆核。Alex、thhui18 和 Yong 是操作參考和歷史致謝。本原型檔案沒有附帶 Alex／Yong 的程式、原始整份碼表、皮膚、安裝器或任何個人資料。朋友如有自己的原版，可自行在本機載入其個人字表。 [Rime Stroke 碼表](https://github.com/rime/rime-stroke/blob/master/stroke.dict.yaml) · [Rime Stroke 授權](https://github.com/rime/rime-stroke/blob/master/LICENSE) · [Alex 說明](https://t9input.blogspot.com/2019/06/windows-t9.html)

## 開發驗證

`node test-prototype.cjs` 使用內建 Node 工具執行互動邏輯測試。另可將個人 Yong 表路徑用作參數，驗證本機讀取，測試只輸出統計。可用獨立的 Windows 測試環境驗證鍵盤、剪貼簿、候選視覺以及實際遊戲聊天支援。
