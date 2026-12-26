namespace Metro2033.Game.Services;

/// <summary>
/// Настраиваемые решения.
/// </summary>
public static class RuleOptions
{
    public const int MinPlayers = 2;
    public const int MaxPlayers = 6;

    /// <summary>
    /// «туннель Ганзы» — перегон кольцевой линии между двумя станциями Ганзы.
    /// Вход на Ганзу и выход с неё не считаются: иначе канонический пример правил
    /// (Марксистская → Павелецкая через Таганскую и Павелецкую) был бы запрещён,
    /// а пример «на Серпуховскую нельзя» при этом сохраняется.
    /// </summary>
    public const int MaxHansaRingTunnelsPerArmyRoute = 1;

    /// <summary>
    /// Н-26: правила прямо разрешают атаку с Чеховской на Площадь Революции через
    /// нейтральные станции Полиса, но в исходной схеме перегона нет. Добавляем его.
    /// </summary>
    public const bool AddChekhovskayaBorovitskayaTunnel = true;
}