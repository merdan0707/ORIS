namespace Metro2033.Game.Models;

public sealed class EquipmentDraft
{
    public int PlayerId { get; set; }

    // Две карты, из которых игрок должен выбрать одну
    public List<string> CardIds { get; set; } = new();
}