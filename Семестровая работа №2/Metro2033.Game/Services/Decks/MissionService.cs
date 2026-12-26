using Metro2033.Game.Enums;
using Metro2033.Game.Models;

namespace Metro2033.Game.Services.Decks;

public sealed class MissionService
{
    private readonly MissionDeckService _deckService;

    public MissionService(MissionDeckService deckService)
    {
        _deckService = deckService ?? throw new ArgumentNullException(nameof(deckService));
    }

    public bool TryCreateMissionDraft(GameState gameState, int playerId)
    {
        ArgumentNullException.ThrowIfNull(gameState);
        if (gameState.IsFinished || gameState.CurrentPhase != GamePhase.HeroActions) return false;

        PlayerGameState? player = gameState.Players.FirstOrDefault(p => p.PlayerId == playerId);
        if (player is null || player.Hero.ActionUsed || player.Missions.PendingCardIds.Count != 0) return false;

        Station? station = gameState.Stations.FirstOrDefault(s => s.StationId == player.Hero.CurrentStationId);
        if (station is null || !station.IsInPlay || !CanTradeHere(player, station) ||
            player.Ammo < 1 || player.Mushrooms < 1)
            return false;

        if (!_deckService.TryDrawCards(gameState.MissionDeck, 2, out List<string> cards)) return false;

        player.Ammo--;
        player.Mushrooms--;
        player.Missions.PendingCardIds.AddRange(cards);
        return true;
    }

    public bool TryChooseMission(
        GameState gameState, int playerId, string selectedCardId,
        IReadOnlyDictionary<string, MissionCardDefinition> missionDefinitions)
    {
        ArgumentNullException.ThrowIfNull(gameState);
        ArgumentNullException.ThrowIfNull(missionDefinitions);
        ArgumentException.ThrowIfNullOrWhiteSpace(selectedCardId);
        if (gameState.IsFinished || gameState.CurrentPhase != GamePhase.HeroActions) return false;

        PlayerGameState? player = gameState.Players.FirstOrDefault(p => p.PlayerId == playerId);
        if (player is null || player.Hero.ActionUsed ||
            player.Missions.PendingCardIds.Count is < 1 or > 2 ||
            !player.Missions.PendingCardIds.Contains(selectedCardId))
            return false;

        if (!missionDefinitions.TryGetValue(selectedCardId, out MissionCardDefinition? selected) ||
            string.IsNullOrWhiteSpace(selected.ConditionDescription))
            return false;

        string? discarded = player.Missions.PendingCardIds.FirstOrDefault(id => id != selectedCardId);
        player.Missions.ActiveMissionCardIds.Add(selectedCardId);
        if (discarded is not null) _deckService.Discard(gameState.MissionDeck, discarded);
        player.Missions.PendingCardIds.Clear();
        player.Hero.ActionUsed = true;
        return true;
    }

    public bool TryCompleteMission(
        GameState gameState, int playerId, string cardId,
        IReadOnlyDictionary<string, MissionCardDefinition> missionDefinitions, bool conditionSatisfied)
    {
        ArgumentNullException.ThrowIfNull(gameState);
        ArgumentNullException.ThrowIfNull(missionDefinitions);
        ArgumentException.ThrowIfNullOrWhiteSpace(cardId);
        if (gameState.IsFinished || !conditionSatisfied) return false;

        PlayerGameState? player = gameState.Players.FirstOrDefault(p => p.PlayerId == playerId);
        if (player is null ||
            !player.Missions.ActiveMissionCardIds.Contains(cardId) ||
            player.Missions.CompletedMissionCardIds.Contains(cardId))
            return false;

        if (!missionDefinitions.TryGetValue(cardId, out MissionCardDefinition? mission) ||
            string.IsNullOrWhiteSpace(mission.ConditionDescription))
            return false;

        // запрет двух заданий с одинаковым условием действует ДЛЯ ИГРОКА,
        // а не глобально: другой игрок вправе выполнить своё задание с тем же условием.
        foreach (string completedCardId in player.Missions.CompletedMissionCardIds)
        {
            if (!missionDefinitions.TryGetValue(completedCardId, out MissionCardDefinition? completed))
                continue;
            if (string.Equals(mission.ConditionDescription, completed.ConditionDescription,
                    StringComparison.OrdinalIgnoreCase))
                return false;
        }

        player.Missions.ActiveMissionCardIds.Remove(cardId);
        player.Missions.CompletedMissionCardIds.Add(cardId);
        VictoryService.SynchronizePlayerScores(gameState);
        return true;
    }

    public int TryCompleteByBaseCardId(
        GameState gameState, int playerId, string baseCardId,
        IReadOnlyDictionary<string, MissionCardDefinition> missionDefinitions)
    {
        ArgumentNullException.ThrowIfNull(gameState);
        ArgumentException.ThrowIfNullOrWhiteSpace(baseCardId);
        ArgumentNullException.ThrowIfNull(missionDefinitions);

        PlayerGameState? player = gameState.Players.FirstOrDefault(p => p.PlayerId == playerId);
        if (player is null) return 0;

        int completed = 0;
        foreach (string cardId in player.Missions.ActiveMissionCardIds.ToArray())
        {
            if (!missionDefinitions.TryGetValue(cardId, out MissionCardDefinition? mission) ||
                !string.Equals(mission.BaseCardId, baseCardId, StringComparison.Ordinal))
                continue;
            if (TryCompleteMission(gameState, playerId, cardId, missionDefinitions, conditionSatisfied: true))
                completed++;
        }
        return completed;
    }

    public bool TryUseCompletedMissionAbility(GameState gameState, int playerId, string cardId)
    {
        ArgumentNullException.ThrowIfNull(gameState);
        ArgumentException.ThrowIfNullOrWhiteSpace(cardId);
        if (gameState.IsFinished) return false;

        PlayerGameState? player = gameState.Players.FirstOrDefault(p => p.PlayerId == playerId);
        if (player is null || !player.Missions.CompletedMissionCardIds.Contains(cardId) || player.Ammo < 1)
            return false;

        if (player.Missions.LastAbilityUsedRoundByCardId.TryGetValue(cardId, out int lastUsedRound) &&
            lastUsedRound == gameState.RoundNumber)
            return false;

        player.Ammo--;
        player.Missions.LastAbilityUsedRoundByCardId[cardId] = gameState.RoundNumber;
        return true;
    }

    public bool TryDiscardMissionForAbility(GameState gameState, int playerId, string cardId)
    {
        ArgumentNullException.ThrowIfNull(gameState);
        ArgumentException.ThrowIfNullOrWhiteSpace(cardId);
        if (gameState.IsFinished) return false;

        PlayerGameState? player = gameState.Players.FirstOrDefault(p => p.PlayerId == playerId);
        if (player is null || !player.Missions.ActiveMissionCardIds.Contains(cardId)) return false;

        player.Missions.ActiveMissionCardIds.Remove(cardId);
        _deckService.Discard(gameState.MissionDeck, cardId);
        return true;
    }

    /// <summary>Ганза; для Хана ещё и станция своей фракции.</summary>
    internal static bool CanTradeHere(PlayerGameState player, Station station) =>
        station.Type == StationType.Hansa ||
        player.Hero.HeroId == "khan" &&
        (station.FactionId == player.FactionId ||
         player.EquipmentCardIds.Any(id => id.StartsWith("draisine_", StringComparison.Ordinal)));
}