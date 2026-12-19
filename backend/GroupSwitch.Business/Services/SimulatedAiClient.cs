using GroupSwitch.Business.Interfaces;
using System.Text.Json;

namespace GroupSwitch.Business.Services
{
    // Mode SIMULÉ (Ai:Simulated = true) : pour essayer l'interface sans service d'IA.
    // Ce n'est pas une IA, il cherche seulement quelques mots. Le résumé commence par [SIMULATION].
    public class SimulatedAiClient : IAiClient
    {
        public Task<string> Ask(string instructions, string text)
        {
            var lowerText = text.ToLower();
            bool mandatory = lowerText.Contains("absolument") || lowerText.Contains("impossible");

            string from = lowerText.Contains("après-midi") ? "12:00" : "08:00";
            string to = lowerText.Contains("matin") ? "12:00" : "18:00";

            var days = AnalysisParser.Days.Keys.Where(d => lowerText.Contains(d)).ToList();

            return Task.FromResult(JsonSerializer.Serialize(new
            {
                summary = $"[SIMULATION] Motif de {text.Length} caractères, {days.Count} jour(s) cité(s).",
                constraints = days.Where(d => mandatory).Select(d => $"Éviter le {d}"),
                preferences = days.Where(d => !mandatory).Select(d => $"Éviter le {d}"),
                activities = Array.Empty<object>(),
                avoidSlots = days.Select(day => new { day, from, to, mandatory }),
                pointsToCheck = new[] { "Analyse simulée : lire le motif complet" },
                missingInformation = Array.Empty<string>()
            }));
        }
    }
}
