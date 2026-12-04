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

        private sealed class Candidate : IComparable<Candidate>
        {
            internal string Word;
            internal int Order;
            internal int Seen;
            internal int CommonRank;
            internal HongKongVocabulary.Form Form;
            internal bool Extended;
            internal int ContextRank;
            internal int Tier;
            internal int Remaining;
            internal int CorpusFrequency;

            public int CompareTo(Candidate other)
            {
                int result = Tier.CompareTo(other.Tier);
                if (result == 0) result = ContextRank.CompareTo(other.ContextRank);
                if (result == 0) result = other.Seen.CompareTo(Seen);
                if (result == 0) result = ((int)Form).CompareTo((int)other.Form);
                if (result == 0) result = other.CorpusFrequency.CompareTo(CorpusFrequency);
                if (result == 0) result = CommonRank.CompareTo(other.CommonRank);
                if (result == 0) result = Remaining.CompareTo(other.Remaining);
                if (result == 0) result = Order.CompareTo(other.Order);
                return result;
            }
        }

        internal List<string> Candidates(string query, IDictionary<string, int> counts, string[] context = null,
            bool exactOnly = false, IDictionary<string, int> corpus = null)
        {
            if (query.Length == 0) return new List<string>();
            int wildcard = query.IndexOf('l');
            int keyLength = Math.Min(2, wildcard < 0 ? query.Length : wildcard);
            List<Entry> group;
            if (!prefixes.TryGetValue(query.Substring(0, keyLength), out group)) return new List<string>();

            // Full prefix buckets and the single wildcard match nearly all entries in the bucket.
            // A personal table can repeat a word many times, so cap capacity by distinct words.
            int capacity = !exactOnly && (query.Length == keyLength || query == "l") ? Math.Min(group.Count, reverse.Count) : 0;
            var found = new Dictionary<string, Candidate>(capacity, StringComparer.Ordinal);
            for (int order = 0; order < group.Count; order++)
            {
                var entry = group[order];
                if (entry.Code.Length < query.Length || (entry.Code == "p" && query != "p")) continue;
                // The selected bucket already matches the fixed prefix before the first wildcard.
                int index = keyLength;
                while (index < query.Length && (query[index] == entry.Code[index] || query[index] == 'l')) index++;
                if (index != query.Length) continue;

                bool exact = query.Length == entry.Code.Length;
                if (exactOnly && !exact) continue;
                Candidate candidate;
                int remaining = entry.Code.Length - query.Length;
                if (found.TryGetValue(entry.Word, out candidate))
                {
                    if (candidate.Remaining <= remaining) continue;
                }
                else
                {
                    var ranking = HongKongVocabulary.GetRanking(entry.Word);
                    candidate = new Candidate {Word = entry.Word, CommonRank = ranking.Rank,
                        Form = ranking.Form, Extended = ranking.Extended};
                    if (counts != null) counts.TryGetValue(entry.Word, out candidate.Seen);
                    if (corpus != null) corpus.TryGetValue(entry.Word, out candidate.CorpusFrequency);
                    int contextIndex = context == null ? -1 : Array.IndexOf(context, entry.Word);
                    candidate.ContextRank = contextIndex < 0 ? int.MaxValue : contextIndex;
                    found.Add(entry.Word, candidate);
                }
                candidate.Order = order;
                candidate.Remaining = remaining;
            }
            var sorted = new Candidate[found.Count];
            found.Values.CopyTo(sorted, 0);
            foreach (var candidate in sorted)
            {
                candidate.Tier = HongKongVocabulary.MatchTier(candidate.Word, candidate.Remaining == 0, candidate.Remaining, query.Length,
                    candidate.CommonRank != int.MaxValue && !candidate.Extended || candidate.Seen > 0 ||
                    candidate.ContextRank != int.MaxValue || candidate.CorpusFrequency >= 3, candidate.Extended, candidate.Form);
            }
            Array.Sort(sorted);
            var words = new List<string>(sorted.Length);
            foreach (var candidate in sorted) words.Add(candidate.Word);
            return words;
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
            var authored = new HashSet<string>(phrases, StringComparer.Ordinal);
            result.AddRange(HongKongVocabulary.ModelPhrases.Where(entry => !authored.Contains(entry.Word)));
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
