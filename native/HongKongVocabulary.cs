using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace T9StrokeNeo
{
    internal static class HongKongVocabulary
    {
        private const string Everyday = "一二三十人入八大中小你我他她今明昨晚早日月有冇龍呀係唔佢哋咗嘅喺嚟呢嘢啲㗎攞屌龘𨋢知好對嘩不多謝問廣東港香打機正字川水木口山土工是的了在來去上下一家";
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
        private static readonly Dictionary<string, int> Priorities = new Dictionary<string, int>(StringComparer.Ordinal);
        internal static readonly List<string> Words = new List<string>();
        private static readonly HashSet<string> Simplified = new HashSet<string>(
            Elements("扫钮键图标输选词广东龙门间电脑话说见听读写认让这边个实该来时还没过进帮发总觉长给体变动开关闭问问题处页显办学会书对样点么"), StringComparer.Ordinal);

        static HongKongVocabulary()
        {
            foreach (var glyph in Elements(Everyday)) AddPriority(glyph);
            foreach (string line in Phrases.Split(new[] {'\n'}, StringSplitOptions.RemoveEmptyEntries))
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
        }

        private static void AddPriority(string word)
        {
            if (!Priorities.ContainsKey(word)) Priorities.Add(word, Priorities.Count);
        }

        internal static IEnumerable<string> Elements(string value)
        {
            var enumerator = StringInfo.GetTextElementEnumerator(value);
            while (enumerator.MoveNext()) yield return enumerator.GetTextElement();
        }

        internal static string[] Suggest(string text)
        {
            if (string.IsNullOrEmpty(text)) return new string[0];
            string[] results;
            if (text.Length >= 2 && Followers.TryGetValue(text.Substring(text.Length - 2), out results)) return results;
            return Followers.TryGetValue(text.Substring(text.Length - 1), out results) ? results : new string[0];
        }

        internal static int Rank(string word)
        {
            int rank;
            return Priorities.TryGetValue(word, out rank) ? rank : int.MaxValue;
        }

        internal static int MatchTier(string word, bool exact, int queryLength, int seen, int context)
        {
            if (word.Length > 0 && char.IsPunctuation(word, 0)) return 0;
            bool familiar = Rank(word) != int.MaxValue || seen > 0 || context != int.MaxValue;
            if (exact && familiar) return 0;
            if (queryLength <= 6 && familiar && !exact) return 1;
            if (Simplified.Contains(word)) return exact ? 4 : 5;
            return exact ? 2 : 3;
        }
    }
}
