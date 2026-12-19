using GroupSwitch.Business.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Playwright;
using System.Text.Json;

namespace GroupSwitch.Business.Scraping
{
    // Webscraping d'Hyperplanning avec Playwright : un vrai navigateur, sans fenêtre, piloté en C#.
    // Un simple HttpClient ne suffit pas, car la page construit tout en JavaScript.
    // On fait comme un utilisateur (choisir la promotion, cliquer sur chaque semaine)
    // et on lit les réponses JSON que la page reçoit, plus fiables que le HTML affiché.
    public class HyperplanningScraper : IScheduleScraper
    {
        private readonly IConfiguration configuration;

        public HyperplanningScraper(IConfiguration _configuration)
        {
            configuration = _configuration;
        }

        public async Task<List<ScrapedSession>> Scrape(string promotion)
        {
            try
            {
                return await ScrapePromotion(promotion);
            }
            catch (Exception ex) when (ex is PlaywrightException or TimeoutException)
            {
                throw new ScheduleUnavailableException("Hyperplanning ne répond pas ou sa page a changé", ex);
            }
            catch (Exception ex) when (ex is JsonException or FormatException or KeyNotFoundException or InvalidOperationException)
            {
                throw new ScheduleUnavailableException("Le format des données d'Hyperplanning a changé", ex);
            }
        }

        private async Task<List<ScrapedSession>> ScrapePromotion(string promotion)
        {
            using var playwright = await Playwright.CreateAsync();
            await using var browser = await playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions
            {
                Channel = configuration["Hyperplanning:Browser"] // msedge : déjà installé avec Windows
            });
            var page = await browser.NewPageAsync();

            // 1) ouvrir la page : elle demande ses paramètres, dont la date de la semaine 1
            var parameters = await page.RunAndWaitForResponseAsync(
                () => page.GotoAsync(configuration["Hyperplanning:Url"]!),
                response => IsFunction(response, "FonctionParametres"));
            var firstMonday = HyperplanningParser.ParseFirstMonday(await parameters.TextAsync());

            // 2) choisir la promotion dans la liste déroulante
            await page.GetByRole(AriaRole.Combobox).First.ClickAsync();
            await page.GetByRole(AriaRole.Option).First.WaitForAsync(); // la liste est chargée

            var option = page.GetByRole(AriaRole.Option, new PageGetByRoleOptions { Name = promotion, Exact = true });
            if (await option.CountAsync() == 0)
                throw new ArgumentException($"La promotion {promotion} n'existe pas dans Hyperplanning");

            // la semaine en cours s'affiche directement : on attend qu'elle soit là, mais on ne la lit pas encore
            await page.RunAndWaitForResponseAsync(
                () => option.First.ClickAsync(),
                response => IsFunction(response, "FonctionEmploiDuTemps"));

            // 3) cliquer sur chaque semaine qui contient des cours (aussi celle déjà affichée)
            // => chaque semaine est lue exactement une fois
            var sessions = new List<ScrapedSession>();
            var weeks = page.Locator("[role=option].calendrier-jour.avecContenu");
            await weeks.First.WaitForAsync();

            foreach (var week in await weeks.AllAsync())
            {
                var response = await page.RunAndWaitForResponseAsync(
                    () => week.ClickAsync(),
                    r => IsFunction(r, "FonctionEmploiDuTemps"));

                sessions.AddRange(HyperplanningParser.ParseWeek(await response.TextAsync(), firstMonday));
            }

            return sessions;
        }

        // toutes les requêtes de la page vont à la même adresse => c'est l'envoi qui dit quelle fonction est appelée
        private static bool IsFunction(IResponse response, string name)
        {
            return response.Url.Contains("/appelfonction/") && response.Request.PostData?.Contains(name) == true;
        }
    }
}
