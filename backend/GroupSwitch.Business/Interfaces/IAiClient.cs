namespace GroupSwitch.Business.Interfaces
{
    // Communication avec le service d'IA. Derrière une interface : on peut changer de fournisseur
    // (ou mettre une fausse réponse) sans toucher aux règles métier
    public interface IAiClient
    {
        public Task<string> Ask(string instructions, string text);
    }
}
