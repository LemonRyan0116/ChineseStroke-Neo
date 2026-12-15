# ChineseStroke Neo 第三方資料

數位發展部，CNS11643中文標準交換碼全字庫網站，https://www.cns11643.gov.tw。
Ministry of Digital Affairs, CNS11643 Chinese Standard Interchange Code Official Website.
Dataset 5961, 2026-08-05 snapshot, government open data license version 1.0.
Neo uses the official stroke sequences, Unicode mappings and CNS component IDs. The project applies its own bounded input compatibility rules to generate alternate stroke and phrase codes.
Neo 以官方筆順、Unicode 對照及部件編號建置。常見替代筆順由 Neo 的有限部件規則產生，詞語保留主碼並可加一個組合碼。
[政府資料開放授權條款第 1 版](https://data.gov.tw/license) · [官方資料集](https://data.gov.tw/dataset/5961)
NEO-LANG-002 使用 `neo-language-v1` 格式，固定檔案及雜湊見 [來源清單](language/sources.json)。下列第三方資料製成唯讀統計與字形標記，原始語料留在模型建置環境。

- **Hong Kong Cantonese Corpus**，Kang Kwong Luke 及 May L.Y. Wong，*The Hong Kong Cantonese Corpus: Design and Uses*（2015）。依 CC BY 4.0 使用。Neo 以固定 1990 年代口語逐詞標註文檔的一部分衍生字頻、短詞及接續詞次數，並裁剪至模型上限。[原始來源及版本](https://github.com/fcbond/hkcancor/tree/39aeadf920e0b5ca93d0ad7792c59e740e7bdd65) · [資料授權](https://github.com/fcbond/hkcancor/blob/39aeadf920e0b5ca93d0ad7792c59e740e7bdd65/data/LICENSE)
- **粵典 words.hk** 的公開語料庫字頻及詞表頻率，來源標為公有領域。Neo 將兩表取樣為書面頻率與短詞訊號。 [來源及條款](https://words.hk/faiman/analysis/)
- **OpenCC**，BYVoid 及貢獻者，`ver.1.1.9`，Apache-2.0。Neo 由 `STCharacters`、`TSCharacters`、`HKVariants` 轉製簡體專用及香港字形排序標記，保留原始筆畫候選。 [資料](https://github.com/BYVoid/OpenCC/tree/ver.1.1.9/data/dictionary) · [授權](https://github.com/BYVoid/OpenCC/blob/ver.1.1.9/LICENSE)

Cifu、Rime Cantonese、CanCLID 和 Shiberu 為研究參考；UD Cantonese-HK 為留出評估。上述資料均未嵌入本版模型。
