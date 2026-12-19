using GroupSwitch.Business.Dtos;
using System.Globalization;
using System.Text.Json;

namespace GroupSwitch.Business.Services
{
    // Vérifie la réponse de l'IA. C'est une donnée NON FIABLE : on contrôle les champs, les types et les valeurs
    // avant de l'utiliser. Lance une JsonException si la réponse n'est pas acceptable.
    public static class AnalysisParser
    {
        private const int MaxItems = 10;
        private const int MaxLength = 500;

        // jours acceptés dans la réponse de l'IA
        public static readonly Dictionary<string, DayOfWeek> Days = new(StringComparer.OrdinalIgnoreCase)
        {
            ["lundi"] = DayOfWeek.Monday,
            ["mardi"] = DayOfWeek.Tuesday,
            ["mercredi"] = DayOfWeek.Wednesday,
            ["jeudi"] = DayOfWeek.Thursday,
            ["vendredi"] = DayOfWeek.Friday,
            ["samedi"] = DayOfWeek.Saturday,
            ["dimanche"] = DayOfWeek.Sunday
        };

        private static readonly JsonSerializerOptions options = new() { PropertyNameCaseInsensitive = true };

        public static RequestAnalysisDTO Parse(string json)
        {
            // un champ du mauvais type lance déjà une JsonException ici
            var answer = JsonSerializer.Deserialize<RequestAnalysisDTO>(json, options);

            // un champ absent du JSON reste à null
            if (answer is null || string.IsNullOrWhiteSpace(answer.Summary))
                throw new JsonException("Le résumé est absent");

            if (answer.Constraints is null || answer.Preferences is null)
                throw new JsonException("Les contraintes ou les préférences sont absentes");

            var constraints = Clean(answer.Constraints);
            var preferences = Clean(answer.Preferences);

            // réponse contradictoire : la même chose ne peut pas être impérative ET une préférence
            if (constraints.Intersect(preferences, StringComparer.OrdinalIgnoreCase).Any())
                throw new JsonException("Un élément est à la fois une contrainte et une préférence");

            return new RequestAnalysisDTO(
                Cut(answer.Summary),
                constraints,
                preferences,
                CleanActivities(answer.Activities),
                CleanSlots(answer.AvoidSlots),
                Clean(answer.PointsToCheck),
                Clean(answer.MissingInformation));
        }

        private static List<ActivityCriterionDTO> CleanActivities(List<ActivityCriterionDTO>? activities)
        {
            return (activities ?? new List<ActivityCriterionDTO>())
                .Where(a => a is not null && !string.IsNullOrWhiteSpace(a.Name))
                .Select(a => new ActivityCriterionDTO(Cut(a.Name), a.Mandatory))
                .DistinctBy(a => a.Name.ToLower())
                .Take(MaxItems)
                .ToList();
        }

        private static List<AvoidSlotDTO> CleanSlots(List<AvoidSlotDTO>? slots)
        {
            var result = (slots ?? new List<AvoidSlotDTO>()).Take(MaxItems).ToList();

            foreach (var slot in result)
            {
                if (slot is null || slot.Day is null || !Days.ContainsKey(slot.Day))
                    throw new JsonException("Jour inconnu");

                if (ParseHour(slot.From) >= ParseHour(slot.To))
                    throw new JsonException("L'heure de début doit être avant l'heure de fin");
            }

            return result;
        }

        // "08:30" => TimeOnly
        public static TimeOnly ParseHour(string? hour)
        {
            if (!TimeOnly.TryParseExact(hour, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var time))
                throw new JsonException($"Heure invalide : {hour}");
            return time;
        }

        // normalisation : pas de valeurs vides, pas de doublons, taille limitée
        private static List<string> Clean(List<string>? values)
        {
            return (values ?? new List<string>())
                .Where(v => !string.IsNullOrWhiteSpace(v))
                .Select(v => Cut(v))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Take(MaxItems)
                .ToList();
        }

        private static string Cut(string value)
        {
            value = value.Trim();
            return value.Length <= MaxLength ? value : value.Substring(0, MaxLength);
        }
    }
}
