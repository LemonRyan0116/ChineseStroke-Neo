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
        internal readonly bool Mobile;
        internal readonly bool CanonicalAlias;
        internal Entry(string word, string code, bool mobile = false, bool canonicalAlias = false)
        {
            Word = word;
            Code = code;
            Mobile = mobile;
            CanonicalAlias = canonicalAlias;
        }
    }

    internal sealed class StrokeDictionary
    {
        internal const int MaximumCodeLength = 64;
        internal const int PageSize = 10;

        private readonly Dictionary<string, List<Entry>> prefixes = new Dictionary<string, List<Entry>>();
        private readonly Dictionary<string, List<Entry>> mobilePrefixes = new Dictionary<string, List<Entry>>();
        private readonly Dictionary<string, List<string>> reverse = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        private static readonly Regex StrokeCode = new Regex("^(?:[uiojk]{1,64}|p)$");
        private static readonly Regex PersonalWord = new Regex(@"^(?:[\u3400-\u9fff\uf900-\ufaff\p{P}]|[\ud840-\ud88f][\udc00-\udfff]){1,32}$");
        private static readonly string[] Marks = {"，", "。", "、", "？", "！", "「", "」", "（", "）", "：", "；", "…",
            "『", "』", "《", "》", "〈", "〉", "“", "”", "‘", "’", "……", "——"};

        internal StrokeDictionary(IEnumerable<Entry> entries)
        {
            foreach (var entry in entries)
            {
                if (entry.Mobile)
                {
                    AddPrefix(mobilePrefixes, entry.Code.Substring(0, 3), entry);
                }
                else
                {
                    AddPrefix(prefixes, "", entry);
                    AddPrefix(prefixes, entry.Code.Substring(0, 1), entry);
                    if (entry.Code.Length > 1) AddPrefix(prefixes, entry.Code.Substring(0, 2), entry);
                }

                List<string> codes;
                if (!reverse.TryGetValue(entry.Word, out codes))
                    reverse[entry.Word] = codes = new List<string>();
                if (!codes.Contains(entry.Code)) codes.Add(entry.Code);
            }
        }

        private static void AddPrefix(Dictionary<string, List<Entry>> index, string key, Entry entry)
        {
            List<Entry> group;
            if (!index.TryGetValue(key, out group)) index[key] = group = new List<Entry>();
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
            internal int Frequency, Score;
            internal bool Mobile, CanonicalAlias;

            public int CompareTo(Candidate other)
            {
                int result = Tier.CompareTo(other.Tier);
                if (result == 0) result = ContextRank.CompareTo(other.ContextRank);
                if (result == 0) result = other.Seen.CompareTo(Seen);
                if (result == 0) result = ((int)Form).CompareTo((int)other.Form);
                if (result == 0) result = other.CorpusFrequency.CompareTo(CorpusFrequency);
                if (result == 0) result = CommonRank.CompareTo(other.CommonRank);
                if (result == 0) result = Remaining.CompareTo(other.Remaining);
                if (result == 0) result = Mobile.CompareTo(other.Mobile);
                if (result == 0) result = Order.CompareTo(other.Order);
                return result;
            }
        }

        internal List<string> Candidates(string query, IDictionary<string, int> counts, string[] context = null,
            bool exactOnly = false, IDictionary<string, int> corpus = null, Action<string> trace = null)
        {
            if (query.Length == 0) return new List<string>();
            int wildcard = query.IndexOf('l');
            int keyLength = Math.Min(2, wildcard < 0 ? query.Length : wildcard);
            List<Entry> group;
            prefixes.TryGetValue(query.Substring(0, keyLength), out group);

            // Full prefix buckets and the single wildcard match nearly all entries in the bucket.
            // A personal table can repeat a word many times, so cap capacity by distinct words.
            int capacity = group != null && !exactOnly && (query.Length == keyLength || query == "l")
                ? Math.Min(group.Count, reverse.Count) : 0;
            var found = new Dictionary<string, Candidate>(capacity, StringComparer.Ordinal);
            if (group != null) FindMatches(group, query, keyLength, exactOnly, counts, context, corpus, found);
            List<Entry> mobile = null;
            if (mobilePrefixes.Count != 0 && wildcard < 0 && query.Length >= 3)
            {
                string anchor = query.Substring(0, 3);
                mobilePrefixes.TryGetValue(anchor, out mobile);
                if (mobile != null)
                    FindMatches(mobile, query, 3, exactOnly, counts, context, corpus, found);
                if (found.Count == 0 && !exactOnly && query.Length >= 8 && query.Length <= 32)
                {
                    var nearby = new List<Nearby>(6);
                    FindNearMatches(group, query, anchor, nearby);
                    FindNearMatches(mobile, query, anchor, nearby);
                    if (trace != null)
                        for (int index = 0; index < nearby.Count; index++)
                        {
                            var option = nearby[index];
                            trace(string.Join("\t", index + 1, 1, option.Word, option.Code, option.Source, "fuzzy",
                                "", "", "", "", "", "", "", option.Priority, ""));
                        }
                    return nearby.Select(match => match.Word).ToList();
                }
            }

            var sorted = new Candidate[found.Count];
            found.Values.CopyTo(sorted, 0);
            bool statistical = HongKongVocabulary.FrequencyWeight != 0 &&
                query.Length >= 3 && wildcard < 0 && query != "p";
            foreach (var candidate in sorted)
            {
                candidate.Tier = HongKongVocabulary.MatchTier(candidate.Word, candidate.Remaining == 0, candidate.Remaining, query.Length,
                    candidate.CommonRank != int.MaxValue && !candidate.Extended || candidate.Seen > 0 ||
                    candidate.ContextRank != int.MaxValue || candidate.CorpusFrequency >= 3, candidate.Extended, candidate.Form);
                if (candidate.Mobile && candidate.Remaining != 0) candidate.Tier += 2;
                // A canonical relationship gives stronger evidence for a complete code than for an incomplete one.
                if (candidate.CanonicalAlias && candidate.Remaining != 0) candidate.Tier++;
                if (statistical)
                {
                    int contextBoost = candidate.ContextRank == int.MaxValue ? 0 :
                        Math.Max(0, HongKongVocabulary.ContextWeight - 3 * candidate.ContextRank);
                    int match = candidate.Remaining == 0 ? HongKongVocabulary.ExactWeight :
                        -4 * Math.Min(18, candidate.Remaining);
                    bool phrase = candidate.Word.Length > 1 && !(candidate.Word.Length == 2 &&
                        char.IsSurrogatePair(candidate.Word, 0));
                    candidate.Score = candidate.Frequency + match + contextBoost + 6 * Math.Min(4, candidate.Seen)
                        - (candidate.Form == HongKongVocabulary.Form.SimplifiedOnly ? 150 : 0)
                        - (phrase ? 18 : 0) - 4 * candidate.Tier;
                }
            }
            Array.Sort(sorted);
            var words = new List<string>(sorted.Length);
            int firstRegular = sorted.Length > 0 && sorted[0].Mobile &&
                (sorted[0].Remaining != 0 || sorted[0].Frequency < 48)
                ? Array.FindIndex(sorted, candidate => !candidate.Mobile) : -1;
            if (firstRegular >= 0) words.Add(sorted[firstRegular].Word);
            int mobileCount = 0;
            for (int index = 0; index < sorted.Length; index++)
            {
                var candidate = sorted[index];
                if (index != firstRegular && (!candidate.Mobile || candidate.Remaining == 0 || mobileCount++ < 6)) words.Add(candidate.Word);
            }
            if (statistical && words.Count > 1)
                PromoteSupportedMatches(sorted, words, firstRegular >= 0 ? sorted[firstRegular] : sorted[0], query.Length);
            if (trace != null)
                foreach (var candidate in sorted)
                {
                    int rank = words.IndexOf(candidate.Word) + 1;
                    var entry = (candidate.Mobile ? mobile : group)[candidate.Order];
                    string code = entry.Code;
                    trace(string.Join("\t", rank, rank > 0 && rank <= PageSize ? 1 : 0, candidate.Word, code,
                        entry.CanonicalAlias ? "unicode-canonical-alias" : Source(candidate.Word, code, candidate.Mobile), candidate.Remaining == 0 ? "exact" : "prefix",
                        candidate.Remaining, candidate.Tier, candidate.CommonRank, statistical ? candidate.Frequency : candidate.CorpusFrequency,
                        candidate.ContextRank, candidate.Seen, candidate.Form, statistical ? candidate.Score.ToString() : "lexicographic", candidate.Order));
                }
            return words;
        }

        private static void PromoteSupportedMatches(Candidate[] sorted, List<string> words, Candidate lead, int strokes)
        {
            Candidate best = lead;
            Candidate mobilePrefix = null;
            foreach (var candidate in sorted)
            {
                if (candidate.Frequency >= 48 && candidate.Score > best.Score &&
                    (lead.Frequency < 32 || (candidate.Remaining == 0 && lead.Remaining > 0) ||
                        (strokes >= 6 && candidate.Mobile && candidate.Frequency >= 96 &&
                            candidate.Frequency >= lead.Frequency + 32) ||
                        (strokes >= 5 && candidate.Mobile && candidate.Remaining <= 2 && lead.Remaining >= 6 &&
                            candidate.Frequency >= 64 && candidate.Frequency > lead.Frequency)))
                    best = candidate;

                if ((strokes >= 4 || candidate.Remaining == 1) && candidate.Mobile && candidate.Remaining > 0 && candidate.Remaining <= 4 &&
                    candidate.Frequency >= 64 && candidate.Score >= 38 &&
                    (mobilePrefix == null || candidate.Score > mobilePrefix.Score))
                    mobilePrefix = candidate;
            }
            int margin = lead.Frequency <= 8 ? 4 : best.Mobile && strokes >= 6 ? 12 : 24;
            if (best.Score >= lead.Score + margin)
                MoveForward(words, best.Word, 0);
            if (mobilePrefix != null && words.Count > 3)
                MoveForward(words, mobilePrefix.Word, 3);
        }

        internal void PromotePredictions(string query, List<string> words, string[] predictions)
        {
            if (predictions.Length == 0 || query.Length < 2 || query == "p" || words.Count < 3) return;
            int window = Math.Min(40, words.Count);
            int promoted = 0;
            foreach (var prediction in predictions.Take(10))
            {
                int rank = words.IndexOf(prediction, 1, window - 1);
                if (rank < 4) continue;
                var codes = Codes(prediction);
                int remaining = int.MaxValue;
                foreach (var code in codes)
                    if (Matches(code, query)) remaining = Math.Min(remaining, code.Length - query.Length);
                if (remaining == int.MaxValue) continue;
                bool exact = remaining == 0;
                if (rank >= 30 && remaining > 1) continue;
                int destination = Math.Max(1, rank - (remaining <= 1 ? 12 : 7));
                if (!exact)
                    for (int i = destination; i < rank; i++)
                        if (Codes(words[i]).Any(code => code.Length == query.Length && Matches(code, query))) destination = i + 1;
                if (destination == rank) continue;
                MoveForward(words, prediction, destination);
                if (++promoted == 2) break;
            }
        }

        private static bool Matches(string code, string query)
        {
            if (code.Length < query.Length || code == "p") return false;
            for (int i = 0; i < query.Length; i++)
                if (query[i] != 'l' && query[i] != code[i]) return false;
            return true;
        }

        private static void MoveForward(List<string> words, string word, int rank)
        {
            int index = words.IndexOf(word);
            if (index <= rank) return;
            words.RemoveAt(index);
            words.Insert(rank, word);
        }

        private string Source(string word, string code, bool mobile)
        {
            if (mobile) return "Conway";
            return reverse[word][0] == code ? "primary-or-phrase" : "component-or-phrase-alias";
        }

        private struct Nearby
        {
            internal int Priority;
            internal string Code, Source;
            internal string Word;
        }

        private void FindNearMatches(List<Entry> group, string query, string anchor, List<Nearby> matches)
        {
            // Both indexes are immutable for a session. Never traverse an oversized bucket.
            if (group == null || group.Count > 12000) return;
            foreach (var entry in group)
            {
                // Keep the fuzzy results to single glyphs and preserve three entered strokes.
                if (entry.CanonicalAlias || entry.Code.Length < 3 || Math.Abs(entry.Code.Length - query.Length) > 1 ||
                    !entry.Code.StartsWith(anchor, StringComparison.Ordinal) ||
                    (entry.Word.Length != 1 && !(entry.Word.Length == 2 && char.IsSurrogatePair(entry.Word, 0))))
                    continue;

                int cost = SingleEditCost(query, entry.Code);
                if (cost == 0) continue;
                var rank = HongKongVocabulary.GetRanking(entry.Word);
                if (rank.Form == HongKongVocabulary.Form.SimplifiedOnly) continue;
                int priority = cost * 3 + (rank.Rank < int.MaxValue ? 0 : 1);
                int index = 0;
                while (index < matches.Count && matches[index].Word != entry.Word) index++;
                if (index < matches.Count)
                {
                    if (matches[index].Priority <= priority) continue;
                    matches.RemoveAt(index);
                }
                int insertion = 0;
                while (insertion < matches.Count && matches[insertion].Priority <= priority) insertion++;
                if (insertion >= 6) continue;
                if (matches.Count == 6) matches.RemoveAt(5);
                matches.Insert(insertion, new Nearby {Priority = priority, Word = entry.Word, Code = entry.Code, Source = Source(entry.Word, entry.Code, entry.Mobile)});
            }
        }

        private static int SingleEditCost(string query, string code)
        {
            int index = 3;
            int limit = Math.Min(query.Length, code.Length);
            while (index < limit && query[index] == code[index]) index++;
            if (query.Length == code.Length)
            {
                if (index == query.Length) return 0;
                char entered = query[index], expected = code[index];
                if (((entered == 'i' && expected == 'k') || (entered == 'k' && expected == 'i')) &&
                    string.CompareOrdinal(query, index + 1, code, index + 1, query.Length - index - 1) == 0)
                    return 1;
                return index + 1 < query.Length && entered == code[index + 1] && expected == query[index + 1] &&
                    string.CompareOrdinal(query, index + 2, code, index + 2, query.Length - index - 2) == 0 ? 1 : 0;
            }
            string longer = query.Length > code.Length ? query : code;
            string shorter = query.Length > code.Length ? code : query;
            return string.CompareOrdinal(longer, index + 1, shorter, index, shorter.Length - index) == 0 ? 2 : 0;
        }

        private static void FindMatches(List<Entry> group, string query, int keyLength, bool exactOnly,
            IDictionary<string, int> counts, string[] context, IDictionary<string, int> corpus,
            Dictionary<string, Candidate> found)
        {
            for (int order = 0; order < group.Count; order++)
            {
                var entry = group[order];
                if (entry.Code.Length < query.Length || (entry.Code == "p" && query != "p")) continue;
                // The selected bucket already matches the fixed prefix before the first wildcard.
                int index = keyLength;
                while (index < query.Length && (query[index] == entry.Code[index] || query[index] == 'l')) index++;
                if (index != query.Length) continue;

                // Three-key matches stay precise: carry only the final stroke of a short mobile code.
                if (entry.Mobile && query.Length == 3 && entry.Code.Length > 4) continue;
                bool exact = query.Length == entry.Code.Length;
                if (exactOnly && !exact) continue;
                Candidate candidate;
                int remaining = entry.Code.Length - query.Length;
                if (found.TryGetValue(entry.Word, out candidate))
                {
                    if (candidate.Remaining < remaining ||
                        candidate.Remaining == remaining && (!candidate.Mobile || entry.Mobile)) continue;
                }
                else
                {
                    var ranking = HongKongVocabulary.GetRanking(entry.Word);
                    candidate = new Candidate {Word = entry.Word, CommonRank = ranking.Rank,
                        Form = ranking.Form, Extended = ranking.Extended, Frequency = ranking.Frequency};
                    if (counts != null) counts.TryGetValue(entry.Word, out candidate.Seen);
                    if (corpus != null) corpus.TryGetValue(entry.Word, out candidate.CorpusFrequency);
                    int contextIndex = context == null ? -1 : Array.IndexOf(context, entry.Word);
                    candidate.ContextRank = contextIndex < 0 ? int.MaxValue : contextIndex;
                    found.Add(entry.Word, candidate);
                }
                candidate.Order = order;
                candidate.Remaining = remaining;
                candidate.Mobile = entry.Mobile;
                candidate.CanonicalAlias = entry.CanonicalAlias;
            }
        }

        internal static List<Entry> LoadBuiltIn()
        {
            var result = new List<Entry>();
            foreach (var mark in Marks) result.Add(new Entry(mark, "p"));
            ReadStrokeEntries("StrokeDictionary", result);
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
#if NEO_CNS
            AddCompatibilityEntries(result);
            if (Assembly.GetExecutingAssembly().GetManifestResourceInfo("MobileStrokes") != null)
                ReadStrokeEntries("MobileStrokes", result, mobile: true);
            AddCanonicalAliases(result);
#endif
            return result;
        }

        private static void ReadStrokeEntries(string resource, List<Entry> result, bool mobile = false)
        {
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resource))
            using (var gzip = new GZipStream(stream, CompressionMode.Decompress))
            using (var reader = new StreamReader(gzip, new UTF8Encoding(false, true)))
            {
                for (string line; (line = reader.ReadLine()) != null;)
                {
                    int tab = line.IndexOf('\t');
                    result.Add(new Entry(line.Substring(0, tab), line.Substring(tab + 1), mobile));
                }
            }
        }

#if NEO_CNS
        private static void AddCanonicalAliases(List<Entry> entries)
        {
            var aliases = new List<Entry>();
            foreach (var entry in entries)
            {
                int scalar;
                if (entry.Word.Length == 1) scalar = entry.Word[0];
                else if (entry.Word.Length == 2 && char.IsSurrogatePair(entry.Word, 0))
                    scalar = char.ConvertToUtf32(entry.Word, 0);
                else continue;
                if (!(scalar >= 0xf900 && scalar <= 0xfaff || scalar >= 0x2f800 && scalar <= 0x2fa1f)) continue;
                string canonical = entry.Word.Normalize(NormalizationForm.FormC);
                if (canonical != entry.Word)
                    aliases.Add(new Entry(canonical, entry.Code, entry.Mobile, canonicalAlias: true));
            }
            // Only share codes with canonical characters already supported by the installed dictionary.
            var canonicalWords = new HashSet<string>(aliases.Select(alias => alias.Word), StringComparer.Ordinal);
            canonicalWords.IntersectWith(entries.Select(entry => entry.Word));
            entries.AddRange(aliases.Where(alias => canonicalWords.Contains(alias.Word)));
        }

        private static void AddCompatibilityEntries(List<Entry> entries)
        {
            var aliases = new List<Entry>();
            ReadStrokeEntries("StrokeCompatibility", aliases);
            var preferred = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var alias in aliases)
                if (!preferred.ContainsKey(alias.Word)) preferred.Add(alias.Word, alias.Code);

            var phrases = HongKongVocabulary.Words.Concat(HongKongVocabulary.ModelPhrases.Select(entry => entry.Word))
                .Distinct(StringComparer.Ordinal).ToArray();
            var needed = new HashSet<string>(phrases, StringComparer.Ordinal);
            needed.UnionWith(phrases.SelectMany(HongKongVocabulary.Elements));
            var primary = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var entry in entries)
                if (needed.Contains(entry.Word) && !primary.ContainsKey(entry.Word)) primary.Add(entry.Word, entry.Code);
            foreach (var phrase in phrases)
            {
                string canonical;
                if (!primary.TryGetValue(phrase, out canonical)) continue;
                var code = new StringBuilder();
                foreach (var glyph in HongKongVocabulary.Elements(phrase))
                {
                    string part;
                    if (!preferred.TryGetValue(glyph, out part)) part = primary[glyph];
                    code.Append(part);
                }
                var alternate = code.ToString();
                if (alternate != canonical && alternate.Length <= MaximumCodeLength)
                    aliases.Add(new Entry(phrase, alternate));
            }
            entries.AddRange(aliases);
        }
#endif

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
