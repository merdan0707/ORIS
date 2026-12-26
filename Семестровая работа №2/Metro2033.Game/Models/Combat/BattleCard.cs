using Metro2033.Game.Enums;

namespace Metro2033.Game.Models;

public sealed class BattleCard
{
    public string CardId { get; set; } = string.Empty;

    public BattleCardType Type { get; set; }

    public int Bonus { get; set; }

    public int? BonusAgainstAttack { get; set; }

    public int? BonusAgainstDefense { get; set; }
}