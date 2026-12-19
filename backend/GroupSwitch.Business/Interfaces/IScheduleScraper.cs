using GroupSwitch.Business.Scraping;

namespace GroupSwitch.Business.Interfaces
{
    // Récupération des horaires. Derrière une interface : les règles métier ne savent pas d'où viennent
    // les séances, et les tests peuvent utiliser un faux scraper sans Internet
    public interface IScheduleScraper
    {
        public Task<List<ScrapedSession>> Scrape(string promotion);
    }
}
