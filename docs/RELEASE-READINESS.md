## 繁體中文

ChineseStroke Neo v0.6.0-beta.1 是香港繁體及粵語優先的 Windows 免安裝公開測試版。解壓完整 ZIP 後雙擊 Neo.exe，在一般文字欄按 O、J、1 輸入「人」。提供離線組字、反查、接詞及 Graphite & Jade 深淺色介面。

字庫改用數位發展部 CNS11643 全字庫 2026-08-05 版，詞碼已重建。三組離線留出集共 53,512 個漢字次都有字碼，部分罕字及替代碼與舊版不同。已用實體鍵盤在獨立 Win32 治具驗證普通文字提交及密碼欄拒絕。

**NEO-PERF-002 為 P0／Open**，真實長時間使用曾出現 Private Bytes 增長。WhatsApp Desktop 未支援，Steam 待驗證。這個 EXE 的 About 仍顯示「Beta · 本機驗收」，實際渠道以 GitHub Pre-release 為準。

## English

ChineseStroke Neo v0.6.0-beta.1 is a portable, offline Windows public beta for Hong Kong Traditional Chinese and Cantonese. Extract the Windows ZIP, double-click Neo.exe, then press O, J, 1 in an ordinary text field to enter 人. It includes reverse lookup, phrase suggestions, and the Graphite & Jade light and dark interface.

The dictionary and phrase codes use the official CNS11643 snapshot dated August 5, 2026. All 53,512 Han occurrences across the three holdouts have codes. Some rare characters and alternate codes differ from the previous version. An isolated Win32 fixture verified normal text submission and password-field rejection using a physical keyboard.

**NEO-PERF-002 stays P0/Open** for observed sustained private-memory growth. WhatsApp Desktop is unsupported, and Steam is unverified. The executable's About screen still displays a local-review label. This GitHub pre-release is the actual public channel.

The full Windows ZIP includes the verified Neo.exe, corresponding source, pinned data, attribution, licenses, SHA-256 and offline rebuild instructions.

# 離線重建 / Offline rebuild

From the extracted Source folder, run the following on Windows with Python 3.11+ and the .NET Framework C# compiler.

```powershell
python native/language_data.py build --cns Inputs/CNS --inputs Inputs/training --hkcancor Inputs/hkcancor/data/utf8 --output Inputs/model.tsv --check
python native/build.py --cns Inputs/CNS --model Inputs/model.tsv --output-dir ../Rebuilt
```

BUILD.json identifies the source and pinned model. SHA256SUMS.txt verifies the released executable. A new compiler invocation may produce different PE bytes. See Licenses, Source/native/CNS11643-NOTICES.md and Source/native/language/sources.json for dataset attribution and terms.
