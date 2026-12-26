namespace Metro2033.Game.Models;

/// <summary>Рынок Ганзы. Ограничения обновления/покупки хранятся per-player в PlayerGameState.</summary>
public sealed class EquipmentMarketState
{
    public bool IsInitialized { get; set; }
    public List<string> CardIds { get; set; } = new();
}