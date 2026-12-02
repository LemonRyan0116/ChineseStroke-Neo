# 第三方資料

儲存庫根目錄的 MIT License 適用於 Neo 原創部分。Rime Stroke 碼表和從中轉換的資料，包括本機 HTML 原型所用的部分字碼，依資料來源條款處理。

內置字碼以 [Rime Stroke 2.0 碼表](https://github.com/rime/rime-stroke/blob/master/stroke.dict.yaml) 為基礎。此版本固定上游 Git blob 為 `5a4a49a825d40d85709b197caade546f192a5bde`，[固定來源](https://api.github.com/repos/rime/rime-stroke/git/blobs/5a4a49a825d40d85709b197caade546f192a5bde)。

上游署名四季的風、雪齋、Kunki Chou、宋天。原表記載 CNS11643 全字庫、北大中文論壇及擴充資料等來源。Neo 將鍵位 h／s／p／n／z 映射為 u／i／o／j／k，按 Unicode 區段擷取漢字單字有效碼、去除相同字碼配對並壓縮成內置資料。另有自行整理的港式詞和排序規則。Neo 未加入 Alex 或 Yong 的整份碼表、二進位檔或圖示。

Rime Stroke 專案附 GNU LGPL v3 文本，其援引的 GNU GPL v3 可於 <https://www.gnu.org/licenses/gpl-3.0.html> 查看。授權文本副本同時嵌入程式。分發前應按實際資料血統覆核個別來源條款。本檔隨本地原型及可重建腳本提供。
