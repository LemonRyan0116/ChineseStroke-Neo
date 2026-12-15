using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;

namespace T9StrokeNeo
{
    internal sealed class ColdPredictions
    {
        private readonly Dictionary<string, string[]> rows = new Dictionary<string, string[]>(StringComparer.Ordinal);

        internal static ColdPredictions Load()
        {
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("ColdPredictions"))
            {
                if (stream == null) return null;
                if (stream.Length > 256 * 1024) throw new InvalidDataException("Cold prediction resource is too large.");
                var result = new ColdPredictions();
                using (var input = new StreamReader(stream, new UTF8Encoding(false, true)))
                    for (string line; (line = input.ReadLine()) != null;)
                    {
                        var fields = line.Split('\t');
                        if (fields.Length < 2 || fields.Length > 13 || result.rows.Count == 4096)
                            throw new InvalidDataException("Invalid cold prediction row.");
                        var suffixes = new string[fields.Length - 1];
                        Array.Copy(fields, 1, suffixes, 0, suffixes.Length);
                        result.rows.Add(fields[0], suffixes);
                    }
                return result;
            }
        }

        internal string[] Lookup(string prefix)
        {
            string[] suffixes;
            return rows.TryGetValue(prefix, out suffixes) ? suffixes : Array.Empty<string>();
        }
    }
}
