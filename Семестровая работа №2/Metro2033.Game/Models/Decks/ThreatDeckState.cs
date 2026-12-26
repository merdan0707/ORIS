namespace Metro2033.Game.Models;

public sealed class ThreatDeckState
{
    // Первый элемент списка — верхняя карта колоды
    public List<string> DrawPile { get; set; } = new();

    // Первый элемент списка — верхняя карта сброса
    public List<string> DiscardPile { get; set; } = new();
}