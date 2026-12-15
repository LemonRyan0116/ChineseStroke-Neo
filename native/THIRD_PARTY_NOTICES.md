# 第三方資料

儲存庫根目錄的 MIT License 適用於 Neo 原創部分。Rime Stroke 碼表和從中轉換的資料，包括本機 HTML 原型所用的部分字碼，依資料來源條款處理。

內置字碼以 [Rime Stroke 2.0 碼表](https://github.com/rime/rime-stroke/blob/1e8fff9b9494ddec23b0cbc526bcfd8171a6fd48/stroke.dict.yaml) 為基礎。此版本固定上游 Git blob 為 `5a4a49a825d40d85709b197caade546f192a5bde`，[固定來源](https://api.github.com/repos/rime/rime-stroke/git/blobs/5a4a49a825d40d85709b197caade546f192a5bde)。

固定上游 commit 為 `1e8fff9b9494ddec23b0cbc526bcfd8171a6fd48`。[原始 AUTHORS](https://github.com/rime/rime-stroke/blob/1e8fff9b9494ddec23b0cbc526bcfd8171a6fd48/AUTHORS) 署名四季的風、雪齋、Kunki Chou、宋天。原表亦鳴謝北大中文論壇附碼表整理者孙海峰、徐孟罗、唐捺之、谢振斌；主碼表來自 CNS11643 全字庫，至 Ext J 的擴充由宋天提供。Neo 將鍵位 h／s／p／n／z 映射為 u／i／o／j／k，按 Unicode 區段擷取漢字單字有效碼、去除相同字碼配對並壓縮成內置資料。另有自行整理的港式詞和排序規則。Neo 未加入 Alex 或 Yong 的整份碼表、二進位檔或圖示。

上游標示 GNU LGPL v3。完整 [LGPL v3](Rime-Stroke-LICENSE.txt) 和 [GPL v3](GPL-3.0.txt) 隨程式及本機驗收包提供。Neo 將壓縮表作為資源嵌入 `Neo.exe`，相應來源包含固定原 YAML、轉換命令和可重建應用程式源碼。[發行審查與重建](../docs/RELEASE-READINESS.md) 記錄歷史子來源授權的公開分發 blocker。

NEO-LANG-002 使用 `neo-language-v1` 格式，固定檔案及雜湊見 [來源清單](language/sources.json)。下列第三方資料製成唯讀統計與字形標記，原始語料留在模型建置環境。

- **Hong Kong Cantonese Corpus**，Kang Kwong Luke 及 May L.Y. Wong，*The Hong Kong Cantonese Corpus: Design and Uses*（2015）。依 CC BY 4.0 使用。Neo 以固定 1990 年代口語逐詞標註文檔的一部分衍生字頻、短詞及接續詞次數，並裁剪至模型上限。[原始來源及版本](https://github.com/fcbond/hkcancor/tree/39aeadf920e0b5ca93d0ad7792c59e740e7bdd65) · [資料授權](https://github.com/fcbond/hkcancor/blob/39aeadf920e0b5ca93d0ad7792c59e740e7bdd65/data/LICENSE)
- **粵典 words.hk** 的公開語料庫字頻及詞表頻率，來源標為公有領域。Neo 將兩表取樣為書面頻率與短詞訊號。 [來源及條款](https://words.hk/faiman/analysis/)
- **OpenCC**，BYVoid 及貢獻者，`ver.1.1.9`，Apache-2.0。Neo 由 `STCharacters`、`TSCharacters`、`HKVariants` 轉製簡體專用及香港字形排序標記，保留原始筆畫候選。 [資料](https://github.com/BYVoid/OpenCC/tree/ver.1.1.9/data/dictionary) · [授權](https://github.com/BYVoid/OpenCC/blob/ver.1.1.9/LICENSE)

Cifu、Rime Cantonese、CanCLID 和 Shiberu 為研究參考；UD Cantonese-HK 為留出評估。上述資料均未嵌入本版模型。
