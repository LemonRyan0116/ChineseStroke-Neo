using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;

namespace T9StrokeNeo
{
    internal sealed class Entry
    {
        internal readonly string Word;
        internal readonly string Code;
        internal Entry(string word, string code) { Word = word; Code = code; }
    }

    internal sealed class StrokeDictionary
    {
        internal const int MaximumCodeLength = 64;
        internal const int PageSize = 10;

        private readonly Dictionary<string, List<Entry>> prefixes = new Dictionary<string, List<Entry>>();
        private readonly Dictionary<string, List<string>> reverse = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        private static readonly Regex StrokeCode = new Regex("^(?:[uiojk]{1,64}|p)$");
        private static readonly Regex PersonalWord = new Regex(@"^(?:[\u3400-\u9fff\uf900-\ufaff\p{P}]|[\ud840-\ud88f][\udc00-\udfff]){1,32}$");
        private static readonly string[] Marks = {"，", "。", "、", "？", "！", "「", "」", "（", "）", "：", "；", "…"};

        internal StrokeDictionary(IEnumerable<Entry> entries)
        {
            foreach (var entry in entries)
            {
                AddPrefix("", entry);
                AddPrefix(entry.Code.Substring(0, 1), entry);
                if (entry.Code.Length > 1) AddPrefix(entry.Code.Substring(0, 2), entry);

                List<string> codes;
                if (!reverse.TryGetValue(entry.Word, out codes))
                    reverse[entry.Word] = codes = new List<string>();
                if (!codes.Contains(entry.Code)) codes.Add(entry.Code);
            }
        }

        private void AddPrefix(string key, Entry entry)
        {
            List<Entry> group;
            if (!prefixes.TryGetValue(key, out group)) prefixes[key] = group = new List<Entry>();
            group.Add(entry);
        }

        internal int WordCount { get { return reverse.Count; } }

        internal IList<string> Codes(string word)
        {
            List<string> result;
            return reverse.TryGetValue(word.Trim(), out result) ? (IList<string>)result : new string[0];
        }

        private sealed class Candidate
        {
            internal string Word;
            internal int Order;
            internal int Seen;
            internal int CommonRank;
            internal int ContextRank;
            internal int Tier;
            internal int Remaining;
            internal int CorpusFrequency;
        }

        internal List<string> Candidates(string query, IDictionary<string, int> counts, string[] context = null,
            bool exactOnly = false, IDictionary<string, int> corpus = null)
        {
            if (query.Length == 0) return new List<string>();
            int wildcard = query.IndexOf('l');
            int keyLength = Math.Min(2, wildcard < 0 ? query.Length : wildcard);
            List<Entry> group;
            if (!prefixes.TryGetValue(query.Substring(0, keyLength), out group)) return new List<string>();

            var found = new Dictionary<string, Candidate>(StringComparer.Ordinal);
            for (int order = 0; order < group.Count; order++)
            {
                var entry = group[order];
                if (entry.Code.Length < query.Length || (entry.Code == "p" && query != "p")) continue;
                int index = 0;
                while (index < query.Length && (query[index] == entry.Code[index] || query[index] == 'l')) index++;
                if (index != query.Length) continue;

                bool exact = query.Length == entry.Code.Length;
                if (exactOnly && !exact) continue;
                Candidate previous;
                int remaining = entry.Code.Length - query.Length;
                if (found.TryGetValue(entry.Word, out previous) && previous.Remaining <= remaining) continue;
                int seen = 0;
                if (counts != null) counts.TryGetValue(entry.Word, out seen);
                int frequency = 0;
                if (corpus != null) corpus.TryGetValue(entry.Word, out frequency);
                int position = context == null ? -1 : Array.IndexOf(context, entry.Word);
                int contextRank = position < 0 ? int.MaxValue : position;
                found[entry.Word] = new Candidate {
                    Word = entry.Word, Order = order, Seen = seen,
                    CommonRank = HongKongVocabulary.Rank(entry.Word), ContextRank = contextRank,
                    Remaining = remaining,
                    CorpusFrequency = frequency,
                    Tier = HongKongVocabulary.MatchTier(entry.Word, exact, remaining, query.Length, seen, contextRank, frequency >= 3)
                };
            }
            return found.Values.OrderBy(row => row.Tier).ThenBy(row => row.ContextRank).ThenByDescending(row => row.Seen)
                .ThenByDescending(row => row.CorpusFrequency)
                .ThenBy(row => row.CommonRank).ThenBy(row => row.Remaining).ThenBy(row => row.Order).Select(row => row.Word).ToList();
        }

        internal static List<Entry> LoadBuiltIn()
        {
            var result = new List<Entry>();
            foreach (var mark in Marks) result.Add(new Entry(mark, "p"));
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("StrokeDictionary"))
            using (var gzip = new GZipStream(stream, CompressionMode.Decompress))
            using (var reader = new StreamReader(gzip, new UTF8Encoding(false, true)))
            {
                for (string line; (line = reader.ReadLine()) != null;)
                {
                    int tab = line.IndexOf('\t');
                    result.Add(new Entry(line.Substring(0, tab), line.Substring(tab + 1)));
                }
            }
            var phrases = HongKongVocabulary.Words.Distinct(StringComparer.Ordinal).ToList();
            var phraseCodes = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            var phraseCharacters = new HashSet<string>(phrases.SelectMany(HongKongVocabulary.Elements));
            foreach (var entry in result)
            {
                if (!phraseCharacters.Contains(entry.Word)) continue;
                List<string> codes;
                if (!phraseCodes.TryGetValue(entry.Word, out codes)) phraseCodes[entry.Word] = codes = new List<string>();
                if (codes.Count < 4) codes.Add(entry.Code);
            }
            foreach (var phrase in phrases)
            {
                var glyphs = HongKongVocabulary.Elements(phrase).ToArray();
                if (!glyphs.All(phraseCodes.ContainsKey)) continue;
                IEnumerable<string> combinations = new[] {""};
                foreach (string glyph in glyphs)
                    combinations = combinations.SelectMany(prefix => phraseCodes[glyph].Select(code => prefix + code)).ToList();
                foreach (string code in combinations.Distinct(StringComparer.Ordinal))
                    if (code.Length <= MaximumCodeLength) result.Add(new Entry(phrase, code));
            }
            return result;
        }

        internal static List<Entry> ReadPersonal(TextReader reader)
        {
            var result = new List<Entry>();
            bool data = false;
            for (string line; (line = reader.ReadLine()) != null;)
            {
                if (!data)
                {
                    data = line.Trim().Equals("[data]", StringComparison.OrdinalIgnoreCase);
                    continue;
                }
                var fields = line.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
                if (fields.Length != 2 || !StrokeCode.IsMatch(fields[0]) || !PersonalWord.IsMatch(fields[1])) continue;
                result.Add(new Entry(fields[1], fields[0]));
            }
            if (result.Count == 0) throw new InvalidDataException("找不到 UTF-8 的 Yong 筆畫字碼資料。");
            return result;
        }
    }
}
