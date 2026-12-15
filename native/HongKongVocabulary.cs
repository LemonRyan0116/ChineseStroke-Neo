using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Text;

namespace T9StrokeNeo
{
    internal static class HongKongVocabulary
    {
        private const string Everyday = "一二三十人入八大中小你我他她今明昨晚早日月有冇龍呀係唔佢哋咗嘅喺嚟呢嘢啲㗎攞屌𨋢知好對嘩不多謝問廣東港香打機正字川水木口山土工是的了在來去上下一家";
        // Project-authored seed for an empty typing history, ordered for everyday Hong Kong usage.
        private const string Common =
            "個得到想話看做很會要可那這都就而也同又只給過讓從向為用著所但因如最能還已經沒" +
            "吧嗎啊喂喎囉噉啱嗰咁嘥啩喊瞓餸餓飽杯碗碟粥麵飯菜肉魚蛋雞豬牛茶奶果糖鹽油" +
            "買賣錢貴平借還送收跟找走坐站行跑等帶拿放提抽拉搬裝開關停轉揀寫讀聽睇講說" +
            "門窗床房間屋樓梯廁浴洗手面頭腳眼耳鼻牙心身衣褲鞋袋衫帽雨冷熱風晴暖涼雪" +
            "巴車船路街巷城村區橋線亭園場店舖茶餐廳商場超市學校班書課室堂鐘考試作業" +
            "事數名姓叫先後前後左右內外遠近高低長短新舊清楚簡單容易難快慢急忙靜嘈" +
            "問答請確實認記忘改加減換選打開用關始完結束順序候其餘特別其實可能應該" +
            "今日今晚聽日尋日朝早晏晝黃昏夜時分休息假期星期年歲日期每次下次平時" +
            "父母爸媽哥姐弟妹公婆爺奶仔女男同學老師朋友客人醫生護士同事老闆職員" +
            "真假黑白紅藍青綠黃橙紫灰深淺薄厚圓方乾濕軟硬重輕甜酸苦辣鹹淡香臭" +
            "病痛藥醫院安全小心行李旅行活動遊戲畫圖影片相聲音電腦手機程式系統網絡訊息" +
            "表記錄資料設定搜尋查找輸入詞語文字語言廣東話繁體簡體常見頻率方案問題結果" +
            "幫忙答應繼續容易清楚原因方法事情需要開始準備完成處理決定選擇比較然後隱藏私隱躲避";
        private const string Phrases = @"
今 晚 日 朝 次 年
按 鈕 掣 鍵 住 照
撳 掣 鍵 鈕
圖 標 片 像 書
掃 描 地 走 把
輸 入 出 送
入 口 面 去 法
字 庫 詞 形 體 碼
筆 畫 順 劃
反 查 轉 應
候 選
空 白 間
標 點 準 簽 題
畫 面 圖 筆
介 面 紹
好 呀 啦 唔 似 多 耐 睇 聽 使
可 以 能 愛
唔 該 好 使 得 知 係 夠 會 明 想
有 冇 時 空 人 啲 用 得
冇 呀 錯 問 諗 人 時 所 得 辦
我 哋 想 係 唔 冇 有 知 覺 會 而
你 好 哋 想 有 係 唔 去 知 覺 而
佢 哋 話 唔 有 個
而 家 已
其 實 他 中
嗰 個 度 邊 啲
呢 個 度 排 啲 件
邊 度 個 位
乜 嘢 人
咩 事 嘢
咗 啦 呀
點 解 算 樣 擊
咁 樣 多 啱 早 耐 先
真 係 嘅 心
自 己 動 訂 然
再 講 見 試 一
仲 有 未 想 係
就 係 得 嚟
都 係 得 可以 唔
等 陣 等 我
搵 到 人 工
揾 到 人 工
唔該 晒 你
唔好 再 講
今晚 有 冇 去 見
有冇 時間 空
我哋 一齊 去
我很 好 想 喜歡
很好 呀 啦 睇 玩
我都 係 想 得 有
可唔 可以 可以先
唔使 客氣 急 擔心
辛苦 晒 你
尋 日 晚
聽日 見 去 返工
收 工 到 到啦
收工 未 食飯 去
等陣 見 再講
買 嘢 餸 飛
飲茶 先 啦
搞 掂 錯 笑
多謝 晒 你
早 晨 唞 上
你哋 幾時 去
晚 安 飯 上
食 飯 嘢 早餐 晚飯
飲 水 茶 嘢
返 工 學 屋企 去 嚟
屋 企 企人
香 港 味
港 鐵 人 島
觀 塘 察
小 巴 心 時 朋友
巴 士
地 鐵 圖 方
電 話 腦 郵 影
手 機 掣 指
時 間 候
見 到 面
聽 日 到 講 歌
睇 到 下 戲 片
講 嘢 過 緊
玩 家 遊戲
遊 戲 玩
打 機 字 開 電話
開 心 門 始 啟
關 閉 心 於
新 聞 版 功能
舊 版 字
改 善 變 動
設 定 計 置
切 換
選 字 擇 取
隱 藏 私 密
藏 身 起
私 隱 人
常 用 見
生 活 僻
同 意 學 事
一 齊 樣 陣 下
一齊 去 食 玩
多 謝 啲 少
完 成 全
問 題 人
方 法 便 向
謝 謝
";

        private static readonly Dictionary<string, string[]> Followers = new Dictionary<string, string[]>(StringComparer.Ordinal);
        private static readonly Dictionary<string, Ranking> Priorities = new Dictionary<string, Ranking>(StringComparer.Ordinal);
        internal static readonly List<string> Words = new List<string>();
        internal static readonly List<Entry> ModelPhrases = new List<Entry>();
        private static readonly string[] Empty = new string[0];

        internal static int FrequencyWeight { get; private set; }
        internal static int ExactWeight { get; private set; }
        internal static int ContextWeight { get; private set; }

        internal enum Form { Usual, HongKongAlternative, SimplifiedOnly }

        internal struct Ranking
        {
            internal int Rank;
            internal int Frequency;
            internal Form Form;
            internal bool Extended;
        }

        static HongKongVocabulary()
        {
            foreach (var glyph in Elements(Everyday)) AddPriority(glyph, core: true);
            foreach (var glyph in Elements(Common)) AddPriority(glyph);
            foreach (string line in Phrases.Split(new[] {'\r', '\n'}, StringSplitOptions.RemoveEmptyEntries))
            {
                var fields = line.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
                Followers.Add(fields[0], fields.Skip(1).ToArray());
                foreach (string follower in fields.Skip(1))
                {
                    string phrase = fields[0] + follower;
                    Words.Add(phrase);
                    foreach (var glyph in Elements(phrase)) AddPriority(glyph);
                    AddPriority(phrase);
                }
            }
            LoadModel();
            LoadStatistics();
        }

        private static void AddPriority(string word, bool core = false)
        {
            if (!Priorities.ContainsKey(word))
                Priorities.Add(word, new Ranking {Rank = (core ? 0 : 2048) + Priorities.Count});
        }

        private static void LoadModel()
        {
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("LanguageData"))
            using (var gzip = new GZipStream(stream, CompressionMode.Decompress))
            using (var reader = new StreamReader(gzip, new UTF8Encoding(false, true)))
            {
                if (reader.ReadLine() != "neo-language-v1") throw new InvalidDataException("Unexpected language model version.");
                int characterRank = 256;
                int phraseRank = 4096;
                for (string line; (line = reader.ReadLine()) != null;)
                {
                    var fields = line.Split('\t');
                    string word = fields[1];
                    var ranking = GetRanking(word);
                    switch (fields[0])
                    {
                        case "C":
                            // Keep the original frequent-character tier at 1,024 corpus characters.
                            ranking.Extended = ranking.Rank == int.MaxValue && characterRank >= 256 + 1024;
                            ranking.Rank = Math.Min(ranking.Rank, characterRank++);
                            break;
                        case "P":
                            ModelPhrases.Add(new Entry(word, fields[2]));
                            ranking.Rank = Math.Min(ranking.Rank, phraseRank++);
                            break;
                        case "S":
                            // 吓 is also the attested Hong Kong particle haa2/haa5 (Words.hk).
                            ranking.Form = word == "吓" ? Form.HongKongAlternative : Form.SimplifiedOnly;
                            break;
                        case "V":
                            ranking.Form = Form.HongKongAlternative;
                            break;
                        case "A":
                            string[] authored;
                            if (!Followers.TryGetValue(word, out authored)) authored = Empty;
                            Followers[word] = fields.Skip(2).Concat(authored).Distinct(StringComparer.Ordinal).Take(20).ToArray();
                            continue;
                        default:
                            throw new InvalidDataException("Unexpected language model row.");
                    }
                    Priorities[word] = ranking;
                }
            }

            // Fill unused slots after the specific two-character results, once at startup.
            foreach (string context in Followers.Keys.ToArray())
            {
                int firstLength = StringInfo.GetNextTextElement(context).Length;
                string[] fallback;
                if (firstLength < context.Length && Followers.TryGetValue(context.Substring(firstLength), out fallback))
                    Followers[context] = Followers[context].Concat(fallback).Distinct(StringComparer.Ordinal).Take(20).ToArray();
            }
        }

        private static void LoadStatistics()
        {
            var resource = Assembly.GetExecutingAssembly().GetManifestResourceStream("RankingData");
            if (resource == null) return;
            using (resource)
            using (var gzip = new GZipStream(resource, CompressionMode.Decompress))
            using (var reader = new StreamReader(gzip, new UTF8Encoding(false, true)))
            {
                var settings = reader.ReadLine().Split('\t');
                if (settings.Length != 4 || settings[0] != "neo-ranking-v1")
                    throw new InvalidDataException("Unexpected statistical ranking model version.");
                FrequencyWeight = int.Parse(settings[1], CultureInfo.InvariantCulture);
                ExactWeight = int.Parse(settings[2], CultureInfo.InvariantCulture);
                ContextWeight = int.Parse(settings[3], CultureInfo.InvariantCulture);
                for (string line; (line = reader.ReadLine()) != null;)
                {
                    var fields = line.Split('\t');
                    string key = fields[1];
                    if (fields[0] == "F")
                    {
                        var ranking = GetRanking(key);
                        ranking.Frequency = int.Parse(fields[2], CultureInfo.InvariantCulture);
                        Priorities[key] = ranking;
                    }
                    else if (fields[0] == "A")
                    {
                        string[] baseline;
                        if (!Followers.TryGetValue(key, out baseline)) baseline = Empty;
                        var additions = fields.Skip(2).Where(word => !baseline.Take(5).Contains(word)).ToArray();
                        Followers[key] = baseline.Take(5)
                            .Concat(additions.Where(word => Elements(word).Skip(1).Any()).Take(1))
                            .Concat(additions.Where(word => !Elements(word).Skip(1).Any()).Take(1))
                            .Concat(baseline).Concat(additions).Distinct(StringComparer.Ordinal).Take(20).ToArray();
                    }
                    else throw new InvalidDataException("Unexpected statistical ranking row.");
                }
            }
        }

        internal static IEnumerable<string> Elements(string value)
        {
            var enumerator = StringInfo.GetTextElementEnumerator(value);
            while (enumerator.MoveNext()) yield return enumerator.GetTextElement();
        }

        internal static string[] Suggest(string text)
        {
            if (string.IsNullOrEmpty(text)) return Empty;
            string[] results;
            string tail = ContextTail(text);
            if (tail.Length == 0) return Empty;
            if (Followers.TryGetValue(tail, out results)) return results;
            int firstLength = StringInfo.GetNextTextElement(tail).Length;
            return firstLength < tail.Length && Followers.TryGetValue(tail.Substring(firstLength), out results) ? results : Empty;
        }

        internal static string ContextTail(string text)
        {
            var elements = Elements(text).Reverse().TakeWhile(glyph => !char.IsPunctuation(glyph, 0) &&
                !char.IsWhiteSpace(glyph, 0)).Take(2).Reverse();
            return string.Concat(elements);
        }

        internal static Ranking GetRanking(string word)
        {
            Ranking ranking;
            return Priorities.TryGetValue(word, out ranking) ? ranking : new Ranking {Rank = int.MaxValue};
        }

        internal static int MatchTier(string word, bool exact, int remaining, int queryLength, bool familiar, bool extended, Form form)
        {
            if (word.Length > 0 && char.IsPunctuation(word, 0)) return 0;
            if (form == Form.SimplifiedOnly) return exact ? 7 : 8;
            if (exact && familiar) return 0;
            if (exact && form == Form.HongKongAlternative) return 1;
            if (exact)
            {
                bool extension = word.Length == 2 && char.IsSurrogatePair(word, 0) ||
                    word.Length == 1 && word[0] >= '\u3400' && word[0] <= '\u4dbf';
                return extension ? 5 : 2;
            }
            if (familiar && (queryLength <= 3 || remaining <= 4)) return 1;
            return familiar ? 3 : extended ? 4 : 6;
        }
    }
}
