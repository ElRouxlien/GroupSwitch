using GroupSwitch.Business.Interfaces;
using Microsoft.Extensions.Configuration;
using System.Net.Http.Json;
using System.Text.Json;

namespace GroupSwitch.Business.Services
{
    // Client typé (mode 4 du cours) : l'adresse, la clé et le timeout du HttpClient sont configurés dans la DI.
    // Format "chat/completions" : compris par Ollama (modèle local) et par la plupart des fournisseurs d'IA.
    public class AiClient : IAiClient
    {
        private readonly HttpClient httpClient;
        private readonly IConfiguration configuration;

        public AiClient(HttpClient _httpClient, IConfiguration _configuration)
        {
            httpClient = _httpClient;
            configuration = _configuration;
        }

        public async Task<string> Ask(string instructions, string text)
        {
            var response = await httpClient.PostAsJsonAsync("chat/completions", new
            {
                model = configuration["Ai:Model"],
                temperature = 0, // réponse la plus stable possible
                response_format = new { type = "json_object" },
                messages = new[]
                {
                    new { role = "system", content = instructions },
                    new { role = "user", content = text }
                }
            });

            response.EnsureSuccessStatusCode(); // HttpRequestException si le code n'est pas 2xx

            var answer = await response.Content.ReadFromJsonAsync<AiResponse>();

            return answer?.Choices?.FirstOrDefault()?.Message?.Content
                ?? throw new JsonException("Réponse vide");
        }

        // uniquement les champs de la réponse dont on a besoin
        private record AiResponse(List<AiChoice>? Choices);
        private record AiChoice(AiMessage? Message);
        private record AiMessage(string? Content);
    }
}
