namespace Metro2033.Game.Models.State;

/// <summary>Публичный выбор игрока, какой станцией и чем он защищается от общей угрозы раунда.</summary>
public sealed class ThreatDefenseSelection
{
    public int PlayerId { get; set; }

    public int StationId { get; set; }

    /// <summary>Допустимые значения: army или hero.</summary>
    public string DefenseMode { get; set; } = "army";

    /// <summary>Суммарный одноразовый модификатор силы в W2 текущей общей угрозы.</summary>
    public int CombatStrengthModifier { get; set; }

    /// <summary>Завершил ли игрок своё окно W2.</summary>
    public bool ModifierWindowCompleted { get; set; }
}
