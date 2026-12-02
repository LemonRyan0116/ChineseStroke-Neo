using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace T9StrokeNeo
{
    // A research command. Corpus text and counts are read locally and never loaded in normal use.
    internal static class RankAudit
    {
        private sealed class Sample
        {
            internal readonly Dictionary<string, int> Characters = new Dictionary<string, int>(StringComparer.Ordinal);
            internal readonly Dictionary<string, Dictionary<string, int>> Continuations =
                new Dictionary<string, Dictionary<string, int>>(StringComparer.Ordinal);

            internal void Add(string previous, string word)
            {
                Increment(Characters, word);
                if (previous.Length == 0) return;
                Dictionary<string, int> followers;
                if (!Continuations.TryGetValue(previous, out followers))
                    Continuations.Add(previous, followers = new Dictionary<string, int>(StringComparer.Ordinal));
                Increment(followers, word);
            }

            private static void Increment(Dictionary<string, int> counts, string word)
            {
                int count;
                counts.TryGetValue(word, out count);
                counts[word] = count + 1;
            }
        }

        internal static int Run(string directory, string report)
        {
            try
            {
                var dictionary = new StrokeDictionary(StrokeDictionary.LoadBuiltIn());
                string[] files = Directory.GetFiles(directory, "FC-*").OrderBy(Path.GetFileName, StringComparer.Ordinal).ToArray();
                if (files.Length < 5) throw new InvalidDataException("Expected HKCanCor data/utf8 files.");
                var train = new Sample();
                var test = new Sample();
                for (int i = 0; i < files.Length; i++)
                    ReadFile(files[i], i % 5 == 0 ? test : train, dictionary);

                var results = new List<string> {
                    string.Format("{0} documents | {1} train characters | {2} held-out characters", files.Length,
                        train.Characters.Values.Sum(), test.Characters.Values.Sum()),
                    "KIOJJOUIU: " + string.Join(" ", dictionary.Candidates("kiojjouiu", null).Take(10))
                };
                var cases = test.Characters.OrderByDescending(row => row.Value)
                    .ThenBy(row => row.Key, StringComparer.Ordinal).Take(240).ToArray();
                foreach (int missing in new[] {0, 2})
                {
                    int total = 0, currentTop1 = 0, modelTop1 = 0, currentTop10 = 0, modelTop10 = 0, tested = 0;
                    foreach (var item in cases)
                    {
                        string code = dictionary.Codes(item.Key)[0];
                        if (code.Length <= missing) continue;
                        string query = code.Substring(0, code.Length - missing);
                        var current = dictionary.Candidates(query, null).Take(10).ToArray();
                        var model = dictionary.Candidates(query, null, corpus: train.Characters).Take(10).ToArray();
                        tested++;
                        total += item.Value;
                        if (current.FirstOrDefault() == item.Key) currentTop1 += item.Value;
                        if (model.FirstOrDefault() == item.Key) modelTop1 += item.Value;
                        if (current.Contains(item.Key)) currentTop10 += item.Value;
                        if (model.Contains(item.Key)) modelTop10 += item.Value;
                    }
                    results.Add(string.Format("Missing {0} strokes | {1} types | {2} weighted cases | Top 1 {3:P1} -> {4:P1} | Top 10 {5:P1} -> {6:P1}",
                        missing, tested, total, (double)currentTop1 / total, (double)modelTop1 / total,
                        (double)currentTop10 / total, (double)modelTop10 / total));
                }
                int pairs = 0, baseHits = 0, trainedHits = 0;
                foreach (var row in test.Continuations)
                {
                    var baseline = HongKongVocabulary.Suggest(row.Key).Take(5).ToArray();
                    Dictionary<string, int> options;
                    var predicted = train.Continuations.TryGetValue(row.Key, out options)
                        ? options.OrderByDescending(pair => pair.Value).ThenBy(pair => pair.Key, StringComparer.Ordinal)
                            .Select(pair => pair.Key).Concat(baseline).Distinct().Take(5).ToArray()
                        : baseline;
                    foreach (var follower in row.Value)
                    {
                        pairs += follower.Value;
                        if (baseline.Contains(follower.Key)) baseHits += follower.Value;
                        if (predicted.Contains(follower.Key)) trainedHits += follower.Value;
                    }
                }
                results.Add(string.Format("Next character | {0} transitions | Top 5 {1:P1} -> {2:P1}",
                    pairs, (double)baseHits / pairs, (double)trainedHits / pairs));
                File.WriteAllLines(report, results, new UTF8Encoding(false));
                return 0;
            }
            catch (Exception ex)
            {
                File.WriteAllText(report, ex.ToString(), new UTF8Encoding(false));
                return 1;
            }
        }

        private static void ReadFile(string path, Sample sample, StrokeDictionary dictionary)
        {
            bool inTokens = false;
            string previous = "";
            foreach (string line in File.ReadLines(path, Encoding.UTF8))
            {
                string token = line.Trim();
                if (token == "<sent_tag>") { inTokens = true; previous = ""; continue; }
                if (token == "</sent_tag>") { inTokens = false; continue; }
                if (!inTokens) continue;
                int separator = token.IndexOf('/');
                if (separator <= 0) { previous = ""; continue; }
                foreach (string word in HongKongVocabulary.Elements(token.Substring(0, separator)))
                {
                    var codes = dictionary.Codes(word);
                    if (codes.Count == 0 || codes[0] == "p") { previous = ""; continue; }
                    sample.Add(previous, word);
                    previous = word;
                }
            }
        }
    }
}
