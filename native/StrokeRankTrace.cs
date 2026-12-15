using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace T9StrokeNeo
{
    // Explicit offline fixture input only. Normal search supplies no trace writer.
    internal static class StrokeRankTrace
    {
        internal static int Run(string fixture, string output)
        {
            var dictionary = new StrokeDictionary(StrokeDictionary.LoadBuiltIn());
            using (var report = new StreamWriter(output, false, new UTF8Encoding(false)))
            {
                report.WriteLine("query\ttarget\tprevious\texact_only\tfinal_rank\tvisible\tword\tcode\tsource\tmatch\tremaining\ttier\tlegacy_rank\tcorpus_signal\tcontext_order\tpersonal_count\tform\tscore\tbucket_order\ttarget_codes");
                foreach (var line in File.ReadLines(fixture, Encoding.UTF8).Skip(1))
                {
                    var fields = line.Split('\t');
                    string target = fields[0], query = fields[1], previous = fields[2];
                    bool exact = fields[3] == "1";
                    var history = new Dictionary<string, int>(StringComparer.Ordinal);
                    if (fields.Length > 4 && fields[4].Length > 0) history.Add(fields[4], 3);
                    string prefix = string.Join("\t", query, target, previous, exact ? "1" : "0");
                    string codes = string.Join(" ", dictionary.Codes(target));
                    var context = HongKongVocabulary.Suggest(previous);
                    var found = dictionary.Candidates(query, history, context, exact, trace: score =>
                        report.WriteLine(prefix + "\t" + score + "\t" + codes));
                    if (found.Count == 0)
                        report.WriteLine(prefix + "\t0\t0" + new string('\t', 14) + "\t" + codes);
                }
            }
            return 0;
        }
    }
}
