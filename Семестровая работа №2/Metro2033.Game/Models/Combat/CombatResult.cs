using Metro2033.Game.Enums;

namespace Metro2033.Game.Models;

public sealed class CombatResult
{
    public CombatType CombatType { get; set; }

    public int AttackerBaseStrength { get; set; }
    public int DefenderBaseStrength { get; set; }

    public int AttackerBonus { get; set; }
    public int DefenderBonus { get; set; }

    public int AttackerStrength { get; set; }
    public int DefenderStrength { get; set; }

    public CombatOutcome Outcome { get; set; }
}