using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace T9StrokeNeo
{
    // One immutable buffer. Tables and vocabularies remain encoded until a query uses them.
    internal sealed class NativeLanguageV3
    {
        private const int MaxBytes = 64 * 1024 * 1024;
        private const int VocabularyOffsets = 96;
        private const int Limit = 256;
        private const int Yue = 7;
        private readonly byte[] data;
        private readonly int tokens, strings, evidence, evidenceCount, sharedTotal;
        private readonly int[] totals = new int[8];
        private readonly double[] priors = new double[8];
        private readonly Table[] tables = new Table[30];
        private readonly double share, temperature, guard;

        private struct Slice
        {
            internal int Offset, Length;
            internal Slice(int offset, int length) { Offset = offset; Length = length; }
        }

        private struct Table
        {
            internal int Rows, Index, Values;
            internal Slice Base;
        }

        internal static NativeLanguageV3 Load(string path, string expectedHash = null)
        {
            using (var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                if (file.Length < VocabularyOffsets || file.Length > MaxBytes)
                    throw new InvalidDataException("Language v3 size out of bounds.");
                using (var reader = new BinaryReader(file))
                {
                    var bytes = reader.ReadBytes((int)file.Length);
                    if (bytes.Length != file.Length) throw new EndOfStreamException();
                    if (expectedHash != null)
                        using (var digest = SHA256.Create())
                            if (!string.Equals(BitConverter.ToString(digest.ComputeHash(bytes)).Replace("-", ""),
                                expectedHash, StringComparison.OrdinalIgnoreCase))
                                throw new InvalidDataException("Language v3 hash mismatch.");
                    return new NativeLanguageV3(bytes);
                }
            }
        }

        private NativeLanguageV3(byte[] bytes)
        {
            data = bytes;
            if (At(0) != 0x33564c4e) throw new InvalidDataException("Invalid language model magic.");
            tokens = At(4);
            share = BitConverter.ToDouble(data, 8);
            temperature = BitConverter.ToDouble(data, 16);
            guard = BitConverter.ToDouble(data, 24);
            for (int i = 0; i < 8; i++) priors[i] = Math.Log(BitConverter.ToDouble(data, 32 + 8 * i));
            strings = Advance(VocabularyOffsets, tokens + 1, 4);
            int header = Advance(strings, At(strings - 4), 1);
            evidenceCount = At(header);
            sharedTotal = At(header + 4);
            for (int i = 0; i < 8; i++) totals[i] = At(header + 8 + 4 * i);
            evidence = Advance(header, 10, 4);
            int cursor = Advance(evidence, evidenceCount, 40);
            for (int i = 0; i < tables.Length; i++)
            {
                int rows = At(cursor), baseCount = At(cursor + 4), valueCount = At(cursor + 8);
                int baseStart = Advance(cursor, 3, 4);
                int index = Advance(baseStart, baseCount, 4);
                int values = Advance(index, rows + 1, 12);
                tables[i] = new Table {Rows = rows, Base = new Slice(baseStart, baseCount), Index = index, Values = values};
                cursor = Advance(values, valueCount, 4);
            }
            if (cursor != data.Length) throw new InvalidDataException("Trailing data in language model.");
        }

        private int Advance(int offset, int count, int width)
        {
            if (offset < 0 || count < 0 || offset > data.Length || count > (data.Length - offset) / width)
                throw new InvalidDataException("Invalid language table boundary.");
            return offset + count * width;
        }

        private int At(int offset) { return BitConverter.ToInt32(data, offset); }

        private int WordId(string word)
        {
            if (word.Length == 0) return 0;
            byte[] needle = Encoding.UTF8.GetBytes(word);
            int first = 1, last = tokens;
            while (first <= last)
            {
                int mid = (first + last) / 2;
                int start = At(VocabularyOffsets + (mid - 1) * 4);
                int length = At(VocabularyOffsets + mid * 4) - start;
                int comparison = 0;
                for (int i = 0; i < Math.Min(length, needle.Length) && comparison == 0; i++)
                    comparison = data[strings + start + i] - needle[i];
                if (comparison == 0) comparison = length.CompareTo(needle.Length);
                if (comparison == 0) return mid;
                if (comparison < 0) first = mid + 1;
                else last = mid - 1;
            }
            return -1;
        }

        private string Decode(int id)
        {
            int offset = At(VocabularyOffsets + (id - 1) * 4);
            return Encoding.UTF8.GetString(data, strings + offset, At(VocabularyOffsets + id * 4) - offset);
        }

        private Slice Lookup(Table table, int first, int last)
        {
            if (first < 0 || last <= 0) return default(Slice);
            int low = 0, high = table.Rows - 1;
            while (low <= high)
            {
                int mid = (low + high) / 2, row = table.Index + mid * 12;
                int compare = At(row).CompareTo(first);
                if (compare == 0) compare = At(row + 4).CompareTo(last);
                if (compare == 0)
                {
                    int start = At(row + 8);
                    return new Slice(table.Values + 4 * start, At(row + 20) - start);
                }
                if (compare < 0) low = mid + 1;
                else high = mid - 1;
            }
            return default(Slice);
        }

        private int[] Materialize(Slice row, int limit)
        {
            var result = new int[Math.Min(row.Length, limit)];
            for (int i = 0; i < result.Length; i++) result[i] = At(row.Offset + i * 4);
            return result;
        }

        private void Add(Dictionary<int, double> scores, Slice row, double weight, int floor)
        {
            for (int i = 0; i < row.Length; i++) Add(scores, At(row.Offset + i * 4), weight / (floor + i + 1));
        }

        private static void Add(Dictionary<int, double> scores, int id, double value)
        {
            double prior;
            scores.TryGetValue(id, out prior);
            scores[id] = prior + value;
        }

        private static void Add(Dictionary<int, double> scores, int[] row, double weight, int floor)
        {
            for (int i = 0; i < row.Length; i++) Add(scores, row[i], weight / (floor + i + 1));
        }

        private static int[] Ranked(Dictionary<int, double> scores, int limit)
        {
            return scores.OrderByDescending(row => row.Value).ThenBy(row => row.Key).Take(limit)
                .Select(row => row.Key).ToArray();
        }

        private int[] Routes(Table table, int first, int last, int length, int cap)
        {
            if (length == 0) return Materialize(table.Base, cap);
            var scores = new Dictionary<int, double>();
            if (length > 1) Add(scores, Lookup(table, first, last), 1, 24);
            Add(scores, Lookup(table, 0, last), 0.8, 24);
            Add(scores, table.Base, 0.25, 24);
            return Ranked(scores, cap);
        }

        private int[] Extend(params Slice[] slices)
        {
            var seen = new HashSet<int>();
            var result = new List<int>();
            foreach (var slice in slices)
                for (int i = 0; i < slice.Length; i++)
                {
                    int id = At(slice.Offset + 4 * i);
                    if (seen.Add(id)) result.Add(id);
                    if (result.Count == Limit) return result.ToArray();
                }
            return result.ToArray();
        }

        private int[] Legacy(int mode, int first, int last, int length, string tail, string lastGlyph)
        {
            var table = tables[27 + mode];
            var ranked = Extend(Lookup(table, length > 1 ? first : 0, last), Lookup(table, 0, last), table.Base);
            if (mode == 0) return ranked;
            var scores = new Dictionary<int, double>();
            var tails = tables[29];
            Add(scores, ranked, 1, 30);
            Add(scores, Extend(Lookup(tails, 0, WordId(tail)), Lookup(tails, 0, WordId(lastGlyph))), 1, 30);
            Add(scores, table.Base, 0.25, 30);
            return Ranked(scores, Limit);
        }

        private int Evidence(int id)
        {
            int low = 0, high = evidenceCount - 1;
            while (low <= high)
            {
                int mid = (low + high) / 2, row = evidence + 40 * mid, term = At(row);
                if (term == id) return row;
                if (term < id) low = mid + 1;
                else high = mid - 1;
            }
            return -1;
        }

        private double[] DomainEvidence(int[] history)
        {
            var scores = new double[8];
            foreach (int id in history)
            {
                int row = Evidence(id);
                if (row < 0 || At(row + 4) < 2) continue;
                double prior = (At(row + 4) + 1.0) / (sharedTotal + evidenceCount);
                for (int i = 0; i < scores.Length; i++)
                {
                    double scoped = (At(row + 8 + i * 4) + 3200 * prior) / (totals[i] + 3200);
                    scores[i] += Math.Max(-3, Math.Min(3, Math.Log(scoped / prior)));
                }
            }
            return scores;
        }

        internal bool ProtectsCantonese(string[] history)
        {
            int[] ids = history.Skip(Math.Max(0, history.Length - 6)).Select(WordId).ToArray();
            return ids.Length > 0 && DomainEvidence(ids)[Yue] > 0;
        }

        // Empty-list recovery uses observed contexts only, excluding global unigram priors.
        internal string[] ObservedCharacters(string[] history, string text)
        {
            var offsets = StringInfo.ParseCombiningCharacters(text);
            if (offsets.Length == 0) return Array.Empty<string>();
            int start = offsets[offsets.Length - 1];
            int last = WordId(text.Substring(start));
            int first = offsets.Length > 1
                ? WordId(text.Substring(offsets[offsets.Length - 2], start - offsets[offsets.Length - 2])) : 0;
            var scopes = ProtectsCantonese(history) ? new[] {tables[27], tables[3 * (Yue + 1)], tables[0]}
                                                   : new[] {tables[0]};
            var observed = new List<Slice>(scopes.Length * 2);
            foreach (var table in scopes)
            {
                if (first > 0) observed.Add(Lookup(table, first, last));
                observed.Add(Lookup(table, 0, last));
            }
            return Extend(observed.ToArray()).Select(Decode).ToArray();
        }

        internal string[] Predict(int mode, string[] context, string text, int limit)
        {
            if (mode < 0 || mode > 2 || limit < 1 || limit > Limit) throw new ArgumentOutOfRangeException();
            var history = context.Skip(Math.Max(0, context.Length - 6)).ToArray();
            var wordIds = history.Select(WordId).ToArray();
            int[] offsets = StringInfo.ParseCombiningCharacters(text);
            string lastGlyph = offsets.Length == 0 ? "" : text.Substring(offsets[offsets.Length - 1]);
            string glyphs = offsets.Length < 2 ? lastGlyph : text.Substring(offsets[offsets.Length - 2]);
            int length = mode == 0 ? offsets.Length : wordIds.Length;
            int last = length == 0 ? 0 : mode == 0 ? WordId(lastGlyph) : wordIds[wordIds.Length - 1];
            int first = length < 2 ? 0 : mode == 0 ? WordId(glyphs.Substring(0, glyphs.Length - lastGlyph.Length))
                                                      : wordIds[wordIds.Length - 2];
            string tail = mode == 0 || history.Length == 0 ? glyphs :
                LastGlyphs(string.Concat(history.Skip(Math.Max(0, history.Length - 2))), 2);
            if (mode != 0) lastGlyph = LastGlyphs(tail, 1);
            var signals = DomainEvidence(wordIds);
            double normalization = Math.Max(1, Math.Sqrt(wordIds.Length));
            int[] result;
            if (mode != 2 && wordIds.Length > 0 && signals[Yue] / normalization >= guard)
                result = Legacy(mode, first, last, length, tail, lastGlyph);
            else
            {
                var pooled = Routes(tables[mode], first, last, length, Limit);
                if (wordIds.Length == 0) result = pooled;
                else
                {
                    for (int i = 0; i < 8; i++) signals[i] = priors[i] + signals[i] / (temperature * normalization);
                    var experts = Enumerable.Range(0, 8).OrderByDescending(i => signals[i]).ThenBy(i => i).Take(2).ToArray();
                    double mass = experts.Sum(i => Math.Exp(signals[i]));
                    var scores = new Dictionary<int, double>();
                    Add(scores, pooled, share, 24);
                    foreach (int i in experts)
                        Add(scores, Routes(tables[3 * (i + 1) + mode], first, last, length, 96),
                            (1 - share) * (Math.Exp(signals[i]) / mass), 24);
                    result = Ranked(scores, limit);
                }
            }
            return result.Take(limit).Select(Decode).ToArray();
        }

        private static string LastGlyphs(string text, int count)
        {
            var offsets = StringInfo.ParseCombiningCharacters(text);
            return offsets.Length > count ? text.Substring(offsets[offsets.Length - count]) : text;
        }
    }
}
