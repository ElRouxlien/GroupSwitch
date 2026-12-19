using System.Text;

namespace GroupSwitch.Business.Services
{
    // Lecture et écriture du format CSV : séparateur ; et valeurs entre guillemets si nécessaire
    public static class Csv
    {
        public const char Separator = ';';

        // Découpe une ligne en valeurs. Renvoie null si un guillemet n'est pas fermé.
        public static List<string>? ReadLine(string line)
        {
            var values = new List<string>();
            var current = new StringBuilder();
            bool inQuotes = false;

            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];

                if (c == '"')
                {
                    // "" à l'intérieur des guillemets = un vrai guillemet
                    if (inQuotes && i + 1 < line.Length && line[i + 1] == '"')
                    {
                        current.Append('"');
                        i++;
                    }
                    else
                    {
                        inQuotes = !inQuotes;
                    }
                }
                else if (c == Separator && !inQuotes)
                {
                    values.Add(current.ToString().Trim());
                    current.Clear();
                }
                else
                {
                    current.Append(c);
                }
            }

            if (inQuotes) return null;

            values.Add(current.ToString().Trim());
            return values;
        }

        public static string WriteLine(params string[] values)
        {
            return string.Join(Separator, values.Select(v => Escape(v))) + "\r\n";
        }

        private static string Escape(string value)
        {
            // Excel interprète comme une formule une valeur qui commence par un de ces caractères
            // => on met une apostrophe devant pour qu'elle reste du texte
            if (value.Length > 0 && "=+-@\t\r\n".Contains(value[0]))
                value = "'" + value;

            if (value.Contains(Separator) || value.Contains('"') || value.Contains('\n') || value.Contains('\r'))
                return "\"" + value.Replace("\"", "\"\"") + "\"";

            return value;
        }
    }
}
