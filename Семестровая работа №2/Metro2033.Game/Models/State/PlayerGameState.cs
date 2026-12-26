namespace Metro2033.Game.Models;

public sealed class PlayerGameState
{
    public int PlayerId { get; set; }
    public string Nickname { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;

    public bool IsConnected { get; set; } = true;
    public string FactionId { get; set; } = string.Empty;
    public string FactionName { get; set; } = string.Empty;
    public string FactionAbility { get; set; } = string.Empty;
    public int VictoryPoints { get; set; } = 3;
    public int VictoryPointTarget { get; set; } = 10;
    public int PolisStationsControlled { get; set; }
    public int ArmyStrength { get; set; } = 2;
    public int Pigs { get; set; } = 2;
    public int Mushrooms { get; set; } = 2;
    public int Ammo { get; set; } = 2;
    public bool ArmyActionUsed { get; set; }
    public bool MobilizationCompleted { get; set; }
    public bool ThreatDefenseCompleted { get; set; }
    public bool HasQuestThisRound { get; set; }

    /// <summary>обновление рынка — один раз за раунд НА ИГРОКА, а не на всех.</summary>
    public bool MarketRefreshedThisRound { get; set; }

    // Одноразовые модификаторы заданий потребляются ближайшим подходящим боем.
    public int PendingArmyCombatModifier { get; set; }
    public int PendingHeroCombatModifier { get; set; }

    // Свойство задания снимает требование соседства до конца раунда.
    public bool ArmyCanAttackAnyStationThisRound { get; set; }

    public HeroState Hero { get; set; } = new();
    public ScoutState Scout { get; set; } = new();
    public List<string> EquipmentCardIds { get; set; } = new();
    public bool FactionBonusesApplied { get; set; }
    public bool FactionEquipmentBonusesApplied { get; set; }
    public PlayerMissionState Missions { get; set; } = new();
}