# 第一次用 ChineseStroke Neo

本頁適用於 v0.7.0-beta.1 的 Windows x64 公開測試版。

## 下載

![下載路線圖。Releases → Assets → Windows ZIP。此為步驟圖。](assets/tutorial/download.svg)

1. 開啟 [GitHub Releases](https://github.com/LemonRyan0116/ChineseStroke-Neo/releases/tag/v0.7.0-beta.1)。
2. 找到頁首的 **ChineseStroke Neo** 公開 Portable Beta。
3. 向下找到 **Assets**，收合時點一下展開。
4. 按檔名有 **Windows** 的 ZIP 下載。本版檔名為 `ChineseStroke-Neo-v0.7.0-beta.1-Windows-x64-Portable.zip`。

GitHub 會列出 **Source code (zip)**。這是開發者用的原始碼包。

## 解壓縮及啟動

![解壓路線圖。ZIP → 解壓縮全部 → 開啟新資料夾 → Neo.exe。](assets/tutorial/extract.svg)

1. 按 `Win+E`，開啟「下載」資料夾。
2. 右鍵點 ZIP，選 **解壓縮全部**。
3. 開啟解壓後的資料夾。
4. 雙擊 `Neo.exe`。保留完整資料夾，新版的語言模型及 Runtime 都在同一套檔案內。
5. 到右下角系統匣找 Neo。需要時，按「顯示隱藏圖示」箭嘴。

Neo 免安裝。在有相應 Windows .NET Framework 的機器上，使用時毋須 Python 或開發工具。

![Neo 中文模式的系統匣圖示。](assets/tutorial/tray.png)

### 核對下載

如 Windows 顯示發行者不明，這是因為檔案沒有數碼簽署。先確認來源是本專案的 Releases，再下載相同版本的 `SHA256SUMS.txt`。在下載資料夾開啟 PowerShell，輸入下列命令，將檔名換成你下載的 ZIP。

```powershell
Get-FileHash -Algorithm SHA256 -LiteralPath '.\ChineseStroke-Neo-v0.7.0-beta.1-Windows-x64-Portable.zip'
```

比較整串 Hash 和 `SHA256SUMS.txt` 中同名檔案的值。任何一字不同便停止。裝置仍然封鎖執行時，遵從 Windows 和機構政策。 [Microsoft SmartScreen](https://learn.microsoft.com/en-us/windows/security/operating-system-security/virus-and-threat-protection/microsoft-defender-smartscreen/)

## 輸入「人」

1. 開啟記事簿，把游標放在空白編輯欄。
2. 在 Neo 系統匣選單確認中文模式。需要時輕按一次 `Shift` 切換。
3. 依次按 `O`、`J`。
4. 看候選窗的第 1 項。
5. 按 `1` 輸入「人」。

![新版實際候選窗。O、J 的第 1 項是「人」。](assets/tutorial/candidate.png)

## 鍵盤圖

![Neo 預設鍵位。五筆、萬用鍵、標點、選字、翻頁及 Compose。](assets/tutorial/keyboard.svg)

`U` 橫、`I` 豎、`O` 撇、`J` 點／捺、`K` 折。用 `L` 作萬用筆畫，`P` 開標點候選。候選第十位按 `0`。上一頁用 `−` 或 `PgUp`，下一頁用 `Space`、`=` 或 `PgDn`。有候選時可用 `Enter` 選首項。`Backspace` 刪除上一筆，`Esc` 取消。同一鍵位可在設定更改。

## Smart Compose

**甚麼時候用？** 在記事簿、Word 或瀏覽器的一般文字欄，見到 Neo 候選窗就照常輸入。如果在 WhatsApp Desktop 或 Steam 的草稿／搜尋欄見不到候選，並且該欄接受貼上，可以手動開 Smart Compose。League 客戶端可在能貼上的欄位試用；對局中文輸入仍未解決。

**怎樣開？** 用 `Ctrl+Alt+K`，或右鍵點系統匣的 Neo 圖示，選 **Smart Compose**。單按 `Q` 在真人驗收仍未能開窗。

![新版實際 Smart Compose。草稿出現在中央，底部有取消和複製並收起。](assets/tutorial/compose.png)

1. 在原程式點一下想貼上文字的欄位。
2. 按 `Ctrl+Alt+K`。也可右鍵點 Neo 系統匣圖示，選 **Smart Compose**。
3. 用五筆和數字鍵組字。
4. 按 **複製並收起** 或 `Ctrl+Enter`。若想放棄，按 **取消**。有未選筆畫時，`Esc` 先清除筆畫。
5. 點回原程式的目標欄，確認游標位置，再按 `Ctrl+V`。使用本頁的手動開窗流程時，由你決定何時貼上。

[WhatsApp、Steam、League 客戶端與對局的分別](PORTABLE-COMPATIBILITY.md)

## 設定、暫停和退出

1. 右鍵點 Neo 系統匣圖示，選 **設定**。
2. 在 **外觀** 選深色或淺色。
3. 在 **快速鍵** 查看或更改鍵位，然後儲存。
4. 要暫停，從系統匣選單選暫停。用完選 **退出**。
5. 如從 USB 執行，退出 Neo 後使用 Windows 的安全移除功能。

![新版設定畫面。左側可切換外觀和快捷鍵頁面。](assets/tutorial/settings.png)

個人學習預設只在當前工作階段生效。若自行啟用持久儲存，資料會寫到 Neo 所在資料夾。唯讀媒體可用 `Neo.exe --read-only`。
