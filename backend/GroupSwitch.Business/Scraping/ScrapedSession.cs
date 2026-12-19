namespace GroupSwitch.Business.Scraping
{
    // Modèle interne stable d'une séance : le reste de l'application ne connaît pas le format d'Hyperplanning.
    // Groups est vide si la séance concerne toute la promotion
    public record ScrapedSession(string Subject, List<string> Groups, string Teacher, string Room, DateTime Start, DateTime End);

    // Hyperplanning ne répond pas, ou sa structure a changé
    public class ScheduleUnavailableException : Exception
    {
        public ScheduleUnavailableException(string message, Exception? inner = null) : base(message, inner) { }
    }
}
