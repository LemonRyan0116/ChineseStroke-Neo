# v0.7.0-beta.1 第三方元件與來源核對

本版由專案負責人批准上架，包含完整 V3 及 INT8 Transformer。下表如實保留各項來源、授權及未完成的權利核對。Neo 的 MIT 授權適用於原創程式碼。

公開基準是 tag `v0.6.0-beta.1`／`2c5c115`，當時 EXE 由 `f474704` 建置。已核對本機封存 ZIP 與公開 SHA-256 一致。GitHub ZIP 包含 `Source/`、固定 CNS 快照、授權及離線重建命令。新舊 Git 差異已直接比較。 [公開資產](https://github.com/LemonRyan0116/ChineseStroke-Neo/releases/expanded_assets/v0.6.0-beta.1)

| 資產 | 來源、條款及發布條件 |
| --- | --- |
| Neo 原創 Runtime／品牌 | `5872d21`，原創程式 MIT，保留 LICENSE。Graphite & Jade、CN Monogram 和圖示沿用 Neo 既有資產。確認美術資產適用的公開使用聲明。PNG 由 Neo 視窗擷取。ZIP 無字體檔，Windows 從本機提供字體。 |
| CNS11643 | 2026-08-05 固定字庫，台灣數位發展部資料集 5961，政府資料開放授權 1.0。沿用 v0.6.0 的原 ZIP、來源、版權聲明。新增規則使用官方部件和有限替代筆順。 [官方資料](https://data.gov.tw/dataset/5961) |
| Conway 替代筆順 | 固定 `9cc6aab87b41a7ffe81734520f2ae01a0fc898dc`。上游資料有 CC BY 4.0／CC0；需完成檔案、作者及轉換對照，尤其新增短碼、組合碼和學習排序輸入。衍生資源的完整上游署名仍在覆核。 |
| Rime Stroke | 固定 `1e8fff9b9494ddec23b0cbc526bcfd8171a6fd48`、LGPL-3.0 資料出處，沿用署名與歷史疑點。候選版使用 CNS 建置；舊 HTML 仍帶有 Rime 資料，須繼續按原授權與來源條件處理。公開 tag 和獨立來源 ZIP 排除該研究原型。 [上游資料與告示](../../native/THIRD_PARTY_NOTICES.md) |
| 既有詞頻、詞庫 | HKCanCor `39aeadf9`（CC BY 4.0）、words.hk 公開頻率（公有領域）、OpenCC `ver.1.1.9`（Apache-2.0）。沿用 v0.6.0 的固定來源和第三方聲明。字形和排序衍生方式見原告示。 [CNS 及語料告示](../../native/CNS11643-NOTICES.md) |
| V3 統計、補字、筆畫詞項、詞頻排名 | 用現有 `corpus-manifest-v2.json`、`corpus-manifest-v3.json`、`sources-lock.json` 確認資料來源。包括 CC-CEDICT、Wikimedia、資料一線通、Tatoeba、Gutenberg 等。未完成對統計表、內嵌詞表的逐項署名、改編與 BY-SA 義務分析。這些資源已有部分嵌在 EXE，單刪 V3 檔案無法解決。 [V3 告示](../../native/LanguageV3-NOTICES.md) |
| Transformer 訓練資料 | 原始語料未放入候選 ZIP。須按固定語料修訂、Tatoeba 個別例外、維基條目例外、供應者條款及 Gutenberg 司法管轄範圍核對每項適用情形。 [DATA.GOV.HK](https://data.gov.hk/en/terms-and-conditions) · [Wikimedia](https://foundation.wikimedia.org/wiki/Policy:Terms_of_Use) · [Tatoeba](https://tatoeba.org/en/terms_of_use) |
| Transformer 產物 | `Neo.Transformer.onnx` 及嵌入 EXE 的字表取自同一凍結 checkpoint。INT8 SHA-256 為 `9a0591fa982d2810b2883729f74cc80ac70222d1969c85e83eff5fe0a412f1d1`。產物公開授權、語料條款對輸出適用性及署名仍未核准。 |
| ONNX Runtime／橋接層 | ONNX Runtime 1.24.4 Windows x64，MIT。隨包保留 LICENSE、ThirdPartyNotices、版本及 Privacy。Neo 橋接原始碼為 `native/transformer_bridge.cpp`；需將固定的 ORT 下載檔和橋接編譯環境確認為可發布重建輸入。 [上游授權](https://github.com/microsoft/onnxruntime/blob/v1.24.4/LICENSE) |
| Windows VC++ DLL | `msvcp140*.dll`、`vcruntime140*.dll`。固定副本仍需核對是否來自可再分發的 REDIST 路徑或套件、核實精確檔案版本與授權條件。 [Microsoft 再分發條款入口](https://learn.microsoft.com/en-us/cpp/windows/redistributing-visual-cpp-files) |
| 編譯與封裝 | 使用本機 Python 3.11、Windows .NET Framework C# compiler 及 Windows 封裝工具。工具本身沒有進入 ZIP。Transformer 側車沿用既有二進位，沒有重訓。 |

完整版 ZIP 保留混合引擎及現有授權聲明。仍待補齊衍生資料及 VC++ 來源憑證。

重建使用獨立來源 ZIP 與 Portable ZIP 的固定輸入。GitHub 自動生成的 Source code ZIP 收錄公開 tag 的原始碼。
