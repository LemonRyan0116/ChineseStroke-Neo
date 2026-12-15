using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace T9StrokeNeo
{
    internal sealed class TypingHistory
    {
        internal const int MaximumWords = 4096;
        internal const int MaximumContexts = 2048;
        internal const int MaximumFollowers = 16;
        private static readonly Regex HanText = new Regex(@"^(?:[\u3400-\u9fff\uf900-\ufaff]|[\ud840-\ud88d][\udc00-\udfff]){1,32}$");
        private readonly Dictionary<string, Dictionary<string, int>> links =
            new Dictionary<string, Dictionary<string, int>>(StringComparer.Ordinal);
        internal readonly Dictionary<string, int> Counts = new Dictionary<string, int>(StringComparer.Ordinal);
        internal bool Enabled = true;
#if NEO_FIELD_DIAGNOSTICS
        internal int ContextCount { get { return links.Count; } }
        internal int PairCount { get { return links.Values.Sum(value => value.Count); } }
        internal long Evictions { get; private set; }
#endif

        private static string[] Contexts(string previous)
        {
            var glyphs = HongKongVocabulary.Elements(previous).Reverse().Take(2)
                .TakeWhile(glyph => HanText.IsMatch(glyph)).ToArray();
            if (glyphs.Length == 0) return new string[0];
            if (glyphs.Length == 1) return glyphs;
            return new[] {glyphs[1] + glyphs[0], glyphs[0]};
        }

        private Dictionary<string, int> Link(string context)
        {
            Dictionary<string, int> result;
            if (!links.TryGetValue(context, out result))
            {
                MakeRoom(links, MaximumContexts, row => row.Values.Max());
                links[context] = result = new Dictionary<string, int>(StringComparer.Ordinal);
            }
            return result;
        }

        private void MakeRoom<T>(Dictionary<string, T> map, int limit, Func<T, int> strength)
        {
            if (map.Count < limit) return;
            // Evict a batch of the least-used entries to amortize pruning under sustained novelty.
            var victims = map.OrderBy(row => strength(row.Value)).ThenBy(row => row.Key, StringComparer.Ordinal)
                .Take(limit / 8).Select(row => row.Key).ToArray();
            foreach (string victim in victims) map.Remove(victim);
#if NEO_FIELD_DIAGNOSTICS
            Evictions += victims.Length;
#endif
        }

        private void SetCount(Dictionary<string, int> map, int limit, string word, int count)
        {
            if (map.Count == limit && !map.ContainsKey(word)) MakeRoom(map, limit, value => value);
            map[word] = count;
        }

        private void Add(Dictionary<string, int> map, int limit, string word)
        {
            int seen;
            map.TryGetValue(word, out seen);
            SetCount(map, limit, word, Math.Min(999999, seen + 1));
        }

        internal bool Record(string previous, string word)
        {
            if (!Enabled || !HanText.IsMatch(word)) return false;
            Add(Counts, MaximumWords, word);
            foreach (string context in Contexts(previous)) Add(Link(context), MaximumFollowers, word);
            return true;
        }

        internal string[] Suggest(string previous, string[] defaults)
        {
            if (!Enabled) return defaults;
            var custom = new List<string>();
            foreach (string context in Contexts(previous))
            {
                Dictionary<string, int> entries;
                if (!links.TryGetValue(context, out entries)) continue;
                custom.AddRange(entries.OrderByDescending(row => row.Value)
                    .ThenBy(row => row.Key, StringComparer.Ordinal).Select(row => row.Key).Take(10));
            }
            return custom.Concat(defaults).Distinct(StringComparer.Ordinal).Take(20).ToArray();
        }

        internal void Clear() { Counts.Clear(); links.Clear(); }

        internal static TypingHistory Load(string path)
        {
            var history = new TypingHistory();
            if (path == null || !File.Exists(path)) return history;
            using (var stream = File.OpenRead(path))
            {
                if (stream.Length > 8 * 1024 * 1024) throw new InvalidDataException("選字記憶檔過大。");
                using (var reader = new StreamReader(stream, new UTF8Encoding(false, true)))
                {
                    if (reader.ReadLine() != "T9-Neo-history-1") throw new InvalidDataException("選字記憶格式不符。");
                    history.Enabled = reader.ReadLine() != "off";
                    for (string line; (line = reader.ReadLine()) != null;)
                    {
                        string[] fields = line.Split('\t');
                        int count;
                        if (fields.Length != 3 || !HanText.IsMatch(fields[1]) ||
                            !int.TryParse(fields[2], out count) || count < 1 || count > 999999) continue;
                        if (fields[0].Length == 0) history.SetCount(history.Counts, MaximumWords, fields[1], count);
                        else if (Contexts(fields[0]).Contains(fields[0]))
                            history.SetCount(history.Link(fields[0]), MaximumFollowers, fields[1], count);
                    }
                }
            }
            return history;
        }

        internal void Save(string path)
        {
            if (path == null) return;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string staged = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (var writer = new StreamWriter(staged, false, new UTF8Encoding(false)))
                {
                    writer.WriteLine("T9-Neo-history-1");
                    writer.WriteLine(Enabled ? "on" : "off");
                    foreach (var row in Counts) writer.WriteLine("\t{0}\t{1}", row.Key, row.Value);
                    foreach (var context in links)
                        foreach (var row in context.Value) writer.WriteLine("{0}\t{1}\t{2}", context.Key, row.Key, row.Value);
                }
                if (File.Exists(path)) File.Replace(staged, path, null);
                else File.Move(staged, path);
            }
            finally { if (File.Exists(staged)) File.Delete(staged); }
        }
    }
}
