# Neo Language v3 本機驗收資料來源

本資料包由 NEO-LANG-005B Dataset v3 的凍結統計 checkpoint 與 NEO-LANG-005 的有界粵語統計表轉碼。新增筆畫詞項以 v3 已觀察頻率排序，字形及五鍵碼取原生 CNS 主碼。資料包用於本機驗收。公開再分發須逐一核對快照、改編、適用署名、相同方式分享及第三方內容例外。

| 來源 | 本次使用及權利記錄 |
|---|---|
| HKCanCor | Luke 與 Wong 的香港粵語語料，固定版本 `39aeadf9`，CC BY 4.0 |
| Rime Cantonese／CanCLID | Rime `259f0e48`、上游 `4cb67a486312` 主詞表，CC BY 4.0，ODbL maps 在研究清單外 |
| MDBG CC-CEDICT | MDBG、CC-CEDICT 貢獻者及 Paul Andrew Denisowski，固定繁體詞形，CC BY-SA 4.0 |
| Wikimedia | 固定中文及粵語百科／教科書修訂，CC BY-SA 4.0 與適用例外。中文維基新聞依版本及頁面使用 CC BY |
| DATA.GOV.HK | 香港特別行政區政府新聞處，指定可查的資料集及快照，適用資料一線通條款與供應者聲明 |
| 臺灣行政院、聯合國 | 臺灣 6420 政府資料開放授權 1.0；聯合國平行語料 v1 的官方公版記錄 |
| Tatoeba／Project Gutenberg | 固定句子 ID 與提供者，Tatoeba 預設 CC BY 2.0 FR，個別例外待逐條審查。舊版文學以原著及電子版本署名，公版判斷按司法管轄區 |
| 粵典、OpenCC、CNS、Conway | 公有領域頻率；Apache-2.0 字形轉換；CNS 政府資料開放授權 1.0；Conway CC BY 4.0／CC0，沿用原告示 |

來源版本、文章修訂及雜湊見同包的 `corpus-manifest-v2.json`、`corpus-manifest-v3.json` 和 `sources-lock.json`。神經模型及原始語料留在研發工作區。

[DATA.GOV.HK 條款](https://data.gov.hk/en/terms-and-conditions) · [Wikimedia 使用條款](https://foundation.wikimedia.org/wiki/Policy:Terms_of_Use#7._Licensing_of_Content) · [CC-CEDICT](https://www.mdbg.net/chinese/dictionary?page=cc-cedict) · [Tatoeba 條款](https://tatoeba.org/en/terms_of_use)
