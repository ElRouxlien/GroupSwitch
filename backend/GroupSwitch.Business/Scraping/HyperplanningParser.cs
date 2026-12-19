using System.Globalization;
using System.Text.Json;

namespace GroupSwitch.Business.Scraping
{
    // Transforme les réponses JSON d'Hyperplanning en séances.
    // Séparé du navigateur : on peut le tester avec un fichier JSON enregistré.
    public static class HyperplanningParser
    {
        // la grille commence à 8h et est découpée en quarts d'heure : 56 par jour (de 8h à 22h)
        private const int SlotsPerDay = 56;
        private const int FirstHour = 8;
        private const int MinutesPerSlot = 15;

        // valeurs du champ G dans listeC
        private const int SubjectType = 0;
        private const int TeacherType = 1;
        private const int RoomType = 3;
        private const int GroupType = 14;

        // le nom de la fonction demandée par la page (chaque réponse le contient)
        public static string GetFunctionName(string json)
        {
            using var document = JsonDocument.Parse(json);
            return document.RootElement.GetProperty("nom").GetString() ?? "";
        }

        // lundi de la semaine 1, dans la réponse "FonctionParametres"
        public static DateTime ParseFirstMonday(string json)
        {
            using var document = JsonDocument.Parse(json);

            var value = FindProperty(document.RootElement, "PremierLundi")
                ?? throw new FormatException("PremierLundi est absent");

            return DateTime.ParseExact(value.GetProperty("V").GetString()!, "dd/MM/yyyy", CultureInfo.InvariantCulture);
        }

        // séances d'une semaine, dans la réponse "FonctionEmploiDuTemps"
        // Les cours annulés sont dans une autre liste (ListeAnnulationsCours) : on ne les prend pas, ils n'ont pas lieu
        public static List<ScrapedSession> ParseWeek(string json, DateTime firstMonday)
        {
            using var document = JsonDocument.Parse(json);

            return document.RootElement
                .GetProperty("donneesSec")
                .GetProperty("donnees")
                .GetProperty("ListeCours")
                .EnumerateArray()
                .Select(course => ParseCourse(course, firstMonday))
                .ToList();
        }

        private static ScrapedSession ParseCourse(JsonElement course, DateTime firstMonday)
        {
            int week = course.GetProperty("G").GetInt32();
            int position = course.GetProperty("p").GetInt32(); // place dans la semaine : jour * 56 + quart d'heure
            int duration = course.GetProperty("d").GetInt32(); // en quarts d'heure

            // données externes => on les vérifie avant de les utiliser
            if (week < 1 || week > 60 || position < 0 || position >= 7 * SlotsPerDay || duration < 1 || duration > SlotsPerDay)
                throw new FormatException("Place ou durée de cours invalide");

            var subject = GetLabels(course, SubjectType).FirstOrDefault();
            if (string.IsNullOrWhiteSpace(subject))
                throw new FormatException("Cours sans matière");

            var start = firstMonday.Date
                .AddDays((week - 1) * 7 + position / SlotsPerDay)
                .AddHours(FirstHour)
                .AddMinutes(position % SlotsPerDay * MinutesPerSlot);

            return new ScrapedSession(
                subject,
                GetLabels(course, GroupType),
                string.Join(", ", GetLabels(course, TeacherType)),
                string.Join(", ", GetLabels(course, RoomType)),
                start,
                start.AddMinutes(duration * MinutesPerSlot));
        }

        // Les textes d'un type donné. "C" est un objet s'il y a une valeur, et un tableau s'il peut y en avoir plusieurs
        private static List<string> GetLabels(JsonElement course, int type)
        {
            var labels = new List<string>();

            foreach (var content in course.GetProperty("listeC").EnumerateArray())
            {
                if (content.GetProperty("G").GetInt32() != type) continue;

                var value = content.GetProperty("C");
                var items = value.ValueKind == JsonValueKind.Array ? value.EnumerateArray().ToList() : new List<JsonElement> { value };

                foreach (var item in items)
                {
                    if (item.TryGetProperty("L", out var label) && !string.IsNullOrWhiteSpace(label.GetString()))
                        labels.Add(label.GetString()!.Trim());
                }
            }

            return labels;
        }

        // cherche une propriété à n'importe quelle profondeur (recherche récursive)
        private static JsonElement? FindProperty(JsonElement element, string name)
        {
            if (element.ValueKind == JsonValueKind.Object)
            {
                foreach (var property in element.EnumerateObject())
                {
                    if (property.Name == name) return property.Value;

                    var found = FindProperty(property.Value, name);
                    if (found is not null) return found;
                }
            }
            else if (element.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in element.EnumerateArray())
                {
                    var found = FindProperty(item, name);
                    if (found is not null) return found;
                }
            }

            return null;
        }
    }
}
