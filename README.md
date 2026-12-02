# T9 Stroke Neo

香港繁體及粵語筆畫輸入工具，適用於 Windows 11。雙擊啟動，離線組字。0.5.5 驗收版可在支援的外部文字欄選字。

## 怎樣用

雙擊 `T9-Stroke-Neo-0.5.5-portable.exe` 後，Neo 在系統匣待命。點進可輸入的文字欄即可開始。輸入 `O J 1` 可試打「人」。設定可關閉自動啟用。

| 按鍵 | 功能 |
|---|---|
| `U I O J K` | 橫、豎、撇、點／捺、折 |
| `L`／`P` | 萬用筆畫／標點 |
| `1–9`／`0`，或 `Enter` | 選字／提交高亮項 |
| `Space`，或 `-`／`=` | 翻頁 |
| 單按 `Shift` | 切換中英文 |
| `Esc` | 取消組字、收起候選窗 |
| `Ctrl+Alt+J` | 暫停／恢復直接輸入 |

從系統匣或候選窗齒輪打開設定，可選淺色或深色主題、調整字級及提交鍵，亦可筆畫反查或載入個人字表。候選窗在開始組字時出現，提交後有聯想才會繼續顯示。拖動「中」可在本欄暫時移動候選窗。

選字及接字記憶預設只在當次執行期間使用。勾選儲存設定後，主題和鍵位會寫入 EXE 所在資料夾。可用 `--read-only` 禁止寫入，或用 `--no-learning` 停用學習；只有以 `--portable-write` 啟動才會寫入選字記憶。

## 建置與測試

在 Windows 上使用 Python 3 和 .NET Framework C# 編譯器。

```powershell
python native/build.py --download
Start-Process .\T9-Stroke-Neo-0.5.5-portable.exe -ArgumentList @('--self-test', 'neo-test.txt') -Wait
```

建置腳本核對上游字庫的 Git blob SHA。已有相同版本的碼表時，可用本機路徑取代 `--download`。外部文字欄相容性按應用程式測試。需註冊的 Windows TSF 模式另有開發安排。

[便攜架構與驗收](docs/PORTABLE.md) · [排序與聯想評估](docs/RANKING.md) · [TSF 開發安排](native/TSF.md)

## 授權

Neo 自行撰寫的程式、文件及設計資產以 [MIT License](LICENSE) 提供，可修改、再發佈及商用，須保留版權與授權聲明。Rime Stroke 字碼及其衍生資料沿用各自上游條款，詳見[第三方來源及授權](native/THIRD_PARTY_NOTICES.md)。Alex 的 T9 筆劃及 Yong 提供操作參考。
