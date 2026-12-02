# T9 Stroke Neo

Windows 11 免安裝筆畫輸入工具，支援繁體中文、粵語常用字同接字聯想。解壓即用，離線組字。

[下載 0.5.5 Windows 免安裝版](https://github.com/LemonRyan0116/ChineseStroke-Neo/releases/download/v0.5.5/T9-Stroke-Neo-0.5.5-Windows.zip) · [版本更新](https://github.com/LemonRyan0116/ChineseStroke-Neo/releases/tag/v0.5.5) · [查看 0.5.5 原始碼](https://github.com/LemonRyan0116/ChineseStroke-Neo/tree/v0.5.5)

## 試打一分鐘

1. 解壓 ZIP，雙擊 `T9-Stroke-Neo-0.5.5-portable.exe`。Neo 會喺系統匣待命。
2. 點入支援嘅文字欄，依次按 `O J 1` 試打「人」。想打「冇」，按 `U O I K` 再揀候選。
3. 遇到唔識拆嘅字，到系統匣或候選窗齒輪打開設定，用「筆畫反查」查「喺」、「攞」或「𨋢」。

## 預設快捷鍵

| 按鍵 | 功能 |
|---|---|
| `U I O J K` | 橫、豎、撇、點／捺、折 |
| `L`／`P` | 代替一筆／標點 |
| 上排 `1–9`／`0` | 按候選編號選字 |
| `↑`／`↓`、`Enter` | 移動選擇、輸入目前候選 |
| `Space` 或 `-`／`=` | 翻頁 |
| 單按 `Shift` | 切換中英文 |
| `Esc` | 取消組字、收起候選窗 |
| `Ctrl+Alt+J` | 暫停／恢復直接輸入 |

設定可調整深淺色、字級同選字鍵，亦可載入個人字表。選字及接字記憶預設只在當次執行期間使用。以 `--portable-write` 啟動可寫入記憶，以 `--no-learning` 啟動可停用學習。

## 建置與測試

在 Windows 使用 Python 3 同 .NET Framework C# 編譯器。從 [v0.5.5 原始碼](https://github.com/LemonRyan0116/ChineseStroke-Neo/tree/v0.5.5) 執行：

```powershell
python native/build.py --download
Start-Process .\T9-Stroke-Neo-0.5.5-portable.exe -ArgumentList @('--self-test', 'neo-test.txt') -Wait
```

[便攜架構與驗收](https://github.com/LemonRyan0116/ChineseStroke-Neo/blob/v0.5.5/docs/PORTABLE.md) · [排序與聯想評估](https://github.com/LemonRyan0116/ChineseStroke-Neo/blob/v0.5.5/docs/RANKING.md) · [TSF 開發安排](https://github.com/LemonRyan0116/ChineseStroke-Neo/blob/v0.5.5/native/TSF.md)

## 授權

Neo 原創程式碼採用 [MIT License](LICENSE)。字庫授權見 [第三方資料](native/THIRD_PARTY_NOTICES.md)。

## 參考資料與靈感來源

- [Alex 的 T9 筆劃輸入法](https://t9input.blogspot.com/2019/06/windows-t9.html) 提供早期筆畫輸入操作嘅參考。
- [Rime Stroke](https://github.com/rime/rime-stroke) 提供 Neo 使用嘅上游筆畫碼表。
