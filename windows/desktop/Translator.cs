using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;

namespace Edu3D
{
    // One embedded subset of OWLCMS' translations is available before the Java service starts.
    internal static class Translator
    {
        public static readonly Dictionary<string, string> Captions = new Dictionary<string, string>();
        public static string Locale { get; private set; }

        public static void Load(string locale)
        {
            Captions.Clear();
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("captions.tsv"))
            using (var reader = new StreamReader(stream, Encoding.UTF8))
            {
                var columns = reader.ReadLine().Split('\t');
                var requested = locale.Replace('-', '_');
                int region = Array.IndexOf(columns, requested);
                int language = Array.IndexOf(columns, requested.Split('_')[0]);
                Locale = region > 0 ? columns[region] : language > 0 ? columns[language] : "en";
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    var cells = line.Split('\t');
                    if (cells.Length != columns.Length) throw new InvalidDataException(cells[0]);
                    string text = cells[1];
                    if (language > 0 && cells[language].Length > 0) text = cells[language];
                    if (region > 0 && cells[region].Length > 0) text = cells[region];
                    Captions.Add(cells[0], text.Replace("\\u0020", " "));
                }
            }
        }

        public static string Translate(string key)
        {
            return Captions[key];
        }
    }
}
