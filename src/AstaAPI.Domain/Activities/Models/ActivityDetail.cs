namespace AstaAPI.Domain.Activities.Models
{
    /// <summary>
    /// Detalhe concreto de uma atividade. Kind: "site", "food", "place", "app"...
    /// </summary>
    public sealed record ActivityDetail(string Kind, string Value);
}
