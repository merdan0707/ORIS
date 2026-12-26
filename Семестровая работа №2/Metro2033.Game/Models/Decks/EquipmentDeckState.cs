namespace Metro2033.Game.Models;

public sealed class EquipmentDeckState
{
    // Первый элемент — верхняя карта колоды
    public List<string> DrawPile { get; set; } = new();

    // Первый элемент — верхняя карта сброса
    public List<string> DiscardPile { get; set; } = new();
}