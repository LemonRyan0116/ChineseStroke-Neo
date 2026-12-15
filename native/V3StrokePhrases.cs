using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;

namespace T9StrokeNeo
{
    internal sealed class V3StrokePhrases
    {
        private struct Row
        {
            internal Entry Entry;
            internal int Rank;
        }

        private readonly Row[] rows;

        internal static V3StrokePhrases Load()
        {
            var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("LanguageV3Phrases");
            return stream == null ? null : new V3StrokePhrases(stream);
        }

        private V3StrokePhrases(Stream stream)
        {
            var entries = new List<Row>();
            using (stream)
            using (var reader = new StreamReader(stream, new UTF8Encoding(false, true)))
                for (string line; (line = reader.ReadLine()) != null;)
                {
                    if (entries.Count == 4096) throw new InvalidDataException("Phrase table exceeded its budget.");
                    var fields = line.Split('\t');
                    entries.Add(new Row {Entry = new Entry(fields[0], fields[1]), Rank = int.Parse(fields[2], CultureInfo.InvariantCulture)});
                }
            rows = entries.ToArray();
        }

        internal void AddMatches(string strokes, List<string> candidates, bool exact)
        {
            if (strokes.Length < 4 || strokes.IndexOf('l') >= 0) return;
            int lo = 0, hi = rows.Length;
            while (lo < hi)
            {
                int mid = (lo + hi) / 2;
                if (string.CompareOrdinal(rows[mid].Entry.Code, strokes) < 0) lo = mid + 1;
                else hi = mid;
            }
            var matches = new List<Row>();
            for (int i = lo; i < rows.Length && i - lo < 160; i++)
            {
                var row = rows[i];
                if (!row.Entry.Code.StartsWith(strokes, StringComparison.Ordinal)) break;
                int remaining = row.Entry.Code.Length - strokes.Length;
                if (remaining <= (exact ? 0 : 12)) matches.Add(row);
            }
            int position = exact ? candidates.Count : Math.Min(7, candidates.Count);
            int limit = exact ? 8 : 3;
            foreach (var row in matches.OrderBy(row => row.Entry.Code.Length != strokes.Length).ThenBy(row => row.Rank))
            {
                if (candidates.Contains(row.Entry.Word)) continue;
                candidates.Insert(position++, row.Entry.Word);
                if (--limit == 0) break;
            }
        }
    }
}
