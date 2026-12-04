# 第三方資料

儲存庫根目錄的 MIT License 適用於 Neo 原創部分。Rime Stroke 碼表和從中轉換的資料，包括本機 HTML 原型所用的部分字碼，依資料來源條款處理。

內置字碼以 [Rime Stroke 2.0 碼表](https://github.com/rime/rime-stroke/blob/master/stroke.dict.yaml) 為基礎。此版本固定上游 Git blob 為 `5a4a49a825d40d85709b197caade546f192a5bde`，[固定來源](https://api.github.com/repos/rime/rime-stroke/git/blobs/5a4a49a825d40d85709b197caade546f192a5bde)。

上游署名四季的風、雪齋、Kunki Chou、宋天。原表記載 CNS11643 全字庫、北大中文論壇及擴充資料等來源。Neo 將鍵位 h／s／p／n／z 映射為 u／i／o／j／k，按 Unicode 區段擷取漢字單字有效碼、去除相同字碼配對並壓縮成內置資料。另有自行整理的港式詞和排序規則。Neo 未加入 Alex 或 Yong 的整份碼表、二進位檔或圖示。

Rime Stroke 專案附 GNU LGPL v3 文本，其援引的 GNU GPL v3 可於 <https://www.gnu.org/licenses/gpl-3.0.html> 查看。授權文本副本同時嵌入程式。分發前應按實際資料血統覆核個別來源條款。本檔隨本地原型及可重建腳本提供。

Neo Language Data v1 的固定檔案及雜湊見 [來源清單](language/sources.json)。下列第三方資料製成唯讀統計與字形標記，原始語料留在模型建置環境。

- **Hong Kong Cantonese Corpus**，Kang Kwong Luke 及 May L.Y. Wong，*The Hong Kong Cantonese Corpus: Design and Uses*（2015）。依 CC BY 4.0 使用。Neo 以固定 1990 年代口語逐詞標註文檔的一部分衍生字頻、短詞及接續詞次數，並裁剪至模型上限。[原始來源及版本](https://github.com/fcbond/hkcancor/tree/39aeadf920e0b5ca93d0ad7792c59e740e7bdd65) · [授權條款](https://creativecommons.org/licenses/by/4.0/)
- **粵典 words.hk** 的公開語料庫字頻及詞表頻率，來源標為公有領域。Neo 將兩表取樣為書面頻率與短詞訊號。 [來源及條款](https://words.hk/faiman/analysis/)
- **OpenCC**，BYVoid 及貢獻者，`ver.1.1.9`，Apache-2.0。Neo 由 `STCharacters`、`TSCharacters`、`HKVariants` 轉製簡體專用及香港字形排序標記，保留原始筆畫候選。 [資料](https://github.com/BYVoid/OpenCC/tree/ver.1.1.9/data/dictionary) · [授權](https://github.com/BYVoid/OpenCC/blob/ver.1.1.9/LICENSE)
