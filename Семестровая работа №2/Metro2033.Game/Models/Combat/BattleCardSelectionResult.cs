namespace Metro2033.Game.Models;

public sealed class BattleCardSelectionResult
{
    public BattleCard AttackerCard { get; set; } = new();

    public BattleCard DefenderCard { get; set; } = new();
}