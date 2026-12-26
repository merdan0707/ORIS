using System.Text;
using System.Text.Json;
using Metro2033.Game.Data;
using Metro2033.Game.Enums;
using Metro2033.Game.Models;
using Metro2033.Game.Models.Content;
using Metro2033.Game.Services.Heroes;

namespace Metro2033.Game.Services.Gameplay;

public sealed partial class GameActionProcessor
{
    private string LawName(string? lawId) =>
        _content.Catalog.Laws.FirstOrDefault(l => l.Id == lawId)?.Name ?? lawId ?? "нет";
    
    private bool TryChooseTaxResource(GameState state, PlayerGameState player, byte[] payload, out string message)
    {
        if (state.CurrentPhase != GamePhase.Events ||
            state.PendingTaxationPlayerIds.FirstOrDefault() != player.PlayerId ||
            state.CurrentPlayerId != player.PlayerId)
            return Fail("Налоговый ресурс выбирается последовательно, начиная с первого игрока.", out message);

        string resourceText = Encoding.UTF8.GetString(payload);
        if (!Enum.TryParse(resourceText, true, out ResourceType resource) || !Enum.IsDefined(resource))
            return Fail("Выберите корректный ресурс.", out message);

        int received = ChangeResource(state, player, resource, 1);
        if (received > 0) TryCompleteResourceMissions(state, player);

        state.PendingTaxationPlayerIds.RemoveAt(0);
        if (state.PendingTaxationPlayerIds.Count == 0) ProduceRoundResourcesAndContinue(state);
        else state.CurrentPlayerId = state.PendingTaxationPlayerIds[0];

        message = received > 0 ? "Дополнительный ресурс получен." : "В резерве нет жетонов; налог пропущен.";
        return true;
    }
    
    private bool TryColonize(GameState state, PlayerGameState player, byte[] payload, out string message)
    {
        if (state.CurrentPhase != GamePhase.Events || state.ActiveLawId != "colonization" ||
            state.PendingColonizationPlayerIds.FirstOrDefault() != player.PlayerId ||
            state.CurrentPlayerId != player.PlayerId)
            return Fail("Сейчас вы не можете выполнить колонизацию.", out message);

        int stationId = JsonSerializer.Deserialize<int>(payload);
        Station? station = state.Stations.FirstOrDefault(x => x.StationId == stationId);
        const int ammoCost = 2;
        if (station is null || !station.IsInPlay || station.OwnerPlayerId.HasValue ||
            station.Type is StationType.Hansa or StationType.Abandoned ||
            player.Pigs < 2 || player.Mushrooms < 2 || player.Ammo < ammoCost)
            return Fail("Для колонизации нужны 2 свиньи, 2 гриба и 2 патрона и нейтральная станция в игре.", out message);

        if (!_stationControl.TryCaptureStation(state, player.PlayerId, stationId, chargeResources: false))
            return Fail("Не удалось захватить станцию.", out message);

        player.Pigs -= 2;
        player.Mushrooms -= 2;
        player.Ammo -= ammoCost;
        // колонизация не является атакой и не засчитывает «боевые» задания.
        state.PendingColonizationPlayerIds.RemoveAt(0);
        if (state.PendingColonizationPlayerIds.Count == 0) ProduceRoundResourcesAndContinue(state);
        else state.CurrentPlayerId = state.PendingColonizationPlayerIds[0];

        message = "Станция захвачена по закону «Колонизация».";
        return true;
    }

    private bool TrySkipColonization(GameState state, PlayerGameState player, out string message)
    {
        if (state.CurrentPhase != GamePhase.Events || state.ActiveLawId != "colonization" ||
            state.PendingColonizationPlayerIds.FirstOrDefault() != player.PlayerId ||
            state.CurrentPlayerId != player.PlayerId)
            return Fail("Сейчас нельзя пропустить колонизацию.", out message);

        state.PendingColonizationPlayerIds.RemoveAt(0);
        if (state.PendingColonizationPlayerIds.Count == 0) ProduceRoundResourcesAndContinue(state);
        else state.CurrentPlayerId = state.PendingColonizationPlayerIds[0];

        message = "Колонизация пропущена.";
        return true;
    }

    private bool TryChooseLawCard(GameState state, PlayerGameState player, byte[] payload, out string message)
    {
        if (state.CurrentPhase != GamePhase.Events || state.PendingLawChooserPlayerId != player.PlayerId ||
            state.CurrentPlayerId != player.PlayerId || state.PendingLawCardIds.Count != 2)
            return Fail("Сейчас нельзя выбирать закон.", out message);

        string choice = Encoding.UTF8.GetString(payload);

        // Свойство Конфедерации 1905 необязательно: «skip» возвращает обе карты
        // на верх колоды в исходном порядке и проводит обычное вскрытие верхней.
        if (choice == "skip")
        {
            for (int i = state.PendingLawCardIds.Count - 1; i >= 0; i--)
                state.LawDrawPile.Insert(0, state.PendingLawCardIds[i]);
            state.PendingLawCardIds.Clear();
            state.PendingLawChooserPlayerId = null;
            state.PendingLawId = state.LawDrawPile[0];
            state.LawDrawPile.RemoveAt(0);
            state.LawVotes.Clear();
            state.CurrentPlayerId = state.FirstPlayerId;
            message = "Конфедерация отказалась от просмотра. Открыта верхняя карта закона.";
            return true;
        }

        if (!state.PendingLawCardIds.Contains(choice))
            return Fail("Выберите одну из двух открытых карт закона.", out message);

        string otherId = state.PendingLawCardIds.First(id => id != choice);
        state.LawDrawPile.Add(otherId);
        state.PendingLawId = choice;
        state.PendingLawCardIds.Clear();
        state.PendingLawChooserPlayerId = null;
        state.LawVotes.Clear();
        state.CurrentPlayerId = state.FirstPlayerId;
        message = "Карта закона выбрана. Начинается голосование.";
        return true;
    }

    private bool TryVoteLaw(GameState state, PlayerGameState player, byte[] payload, out string message)
    {
        int[] turnOrder = GetPlayersInTurnOrder(state).ToArray();
        if (state.LawVotes.Keys.Any(voterId => !turnOrder.Contains(voterId)))
            return Fail("Состояние голосования содержит голоса неизвестных участников.", out message);

        int expectedVoterId = turnOrder.FirstOrDefault(id => !state.LawVotes.ContainsKey(id));
        if (state.CurrentPhase != GamePhase.Events || state.PendingLawId is null ||
            state.LawVotes.ContainsKey(player.PlayerId) ||
            expectedVoterId != player.PlayerId || state.CurrentPlayerId != player.PlayerId)
            return Fail("Голосование проводится последовательно, начиная с первого игрока.", out message);

        state.LawVotes[player.PlayerId] = JsonSerializer.Deserialize<bool>(payload);

        if (turnOrder.All(state.LawVotes.ContainsKey))
        {
            int yes = 0, no = 0;
            foreach (int voterId in turnOrder)
            {
                PlayerGameState voter = state.Players.First(x => x.PlayerId == voterId);
                int weight = state.Stations.Count(s => s.OwnerPlayerId == voter.PlayerId);
                if (voter.FactionId == "c1905") weight += 3;
                if (state.LawVotes[voter.PlayerId]) yes += weight; else no += weight;
            }

            if (yes > no)
            {
                if (state.ActiveLawId is not null) state.LawDrawPile.Add(state.ActiveLawId);
                state.ActiveLawId = state.PendingLawId;
                state.LastEventMessage = $"Принят закон: {LawName(state.ActiveLawId)} (за {yes}, против {no}).";
            }
            else
            {
                state.LawDrawPile.Add(state.PendingLawId);
                state.LastEventMessage = $"Закон отклонён (за {yes}, против {no}).";
            }

            state.PendingLawId = null;
            state.LawVotes.Clear();
            ContinueEvents(state);
        }
        else
        {
            state.CurrentPlayerId = turnOrder.First(id => !state.LawVotes.ContainsKey(id));
        }

        message = "Голос учтён.";
        return true;
    }
    
    private void ApplyRoundEvents(GameState state)
    {
        state.RoundThreatResolved = false;
        state.IsRoundThreatPending = false;
        state.PendingThreatCardId = null;
        state.ThreatModifierChooserPlayerId = null;
        state.ThreatTargetPlayerIds.Clear();
        state.ThreatDefenseSelections.Clear();
        state.PendingPolisStationIds.Clear();
        state.PolisProductionChoices.Clear();
        state.PendingTaxationPlayerIds.Clear();
        state.PendingColonizationPlayerIds.Clear();

        // Шаг 1.0: эффекты законов «в начале фазы событий» — до символов деления.
        if (state.ActiveLawId == "taxation")
        {
            state.PendingTaxationPlayerIds = GetPlayersInTurnOrder(state).ToList();
            state.CurrentPlayerId = state.PendingTaxationPlayerIds.FirstOrDefault();
            state.LastEventMessage = "Налогообложение: каждый игрок выбирает дополнительный ресурс.";
            return;
        }
        if (state.ActiveLawId == "colonization")
        {
            state.PendingColonizationPlayerIds = GetPlayersInTurnOrder(state).ToList();
            state.CurrentPlayerId = state.PendingColonizationPlayerIds.FirstOrDefault();
            state.LastEventMessage = "Колонизация: каждый игрок может захватить нейтральную станцию.";
            return;
        }
        ProduceRoundResourcesAndContinue(state);
    }

    private void ProduceRoundResourcesAndContinue(GameState state)
    {
        if (state.RoundTrackIndex == 0)
        {
            ResourceType[] startResources = _content.Catalog.RoundTrack.StartCell.Produce
                .Where(pair => pair.Value > 0).Select(pair => ParseResource(pair.Key)).Distinct().ToArray();
            int multiplier = _content.Catalog.RoundTrack.StartCell.Produce.Values.DefaultIfEmpty(0).Min();
            if (startResources.Length > 0 && multiplier > 0)
                _production.ProduceResources(state, startResources, multiplier: multiplier, homeStationsOnly: true);
            foreach (PlayerGameState player in state.Players) TryCompleteResourceMissions(state, player);
            ContinueRoundEvents(state);
            return;
        }

        RoundCellData? cell = _content.Catalog.RoundTrack.Cycle.FirstOrDefault(x => x.Index == state.RoundTrackIndex);
        if (cell is null)
        {
            ContinueRoundEvents(state);
            return;
        }

        ResourceType[] resources = cell.Resources.Select(ParseResource).Distinct().ToArray();
        int[] turnOrder = GetPlayersInTurnOrder(state).ToArray();
        Station[] polisStations = state.Stations
            .Where(s => s.Type == StationType.Polis && s.IsInPlay && s.OwnerPlayerId.HasValue)
            .OrderBy(s => Array.IndexOf(turnOrder, s.OwnerPlayerId!.Value))
            .ThenBy(s => s.StationId)
            .ToArray();

        if (resources.Length > 1 && polisStations.Length > 0)
        {
            state.PendingPolisStationIds = polisStations.Select(s => s.StationId).ToList();
            state.PolisProductionChoices.Clear();
            state.CurrentPlayerId = polisStations[0].OwnerPlayerId;
            state.LastEventMessage = "Владельцы станций Полиса выбирают ресурс производства.";
            return;
        }

        ApplyCurrentCellProduction(state, resources, new Dictionary<int, ResourceType>());
    }

    private bool TryChoosePolisResource(GameState state, PlayerGameState player, byte[] payload, out string message)
    {
        if (state.CurrentPhase != GamePhase.Events || state.PendingPolisStationIds.Count == 0)
            return Fail("Сейчас нет выбора производства Полиса.", out message);

        PolisProductionRequest request = JsonSerializer.Deserialize<PolisProductionRequest>(payload) ?? new();
        int expectedStationId = state.PendingPolisStationIds.FirstOrDefault(id => !state.PolisProductionChoices.ContainsKey(id));
        Station? station = state.Stations.FirstOrDefault(x =>
            x.StationId == expectedStationId && x.OwnerPlayerId == player.PlayerId);
        if (station is null || request.StationId != expectedStationId || state.CurrentPlayerId != player.PlayerId)
            return Fail("Выбор ресурсов станций Полиса выполняется по очереди владельцев.", out message);

        ResourceType[] available = _content.Catalog.RoundTrack.Cycle
            .First(cell => cell.Index == state.RoundTrackIndex).Resources.Select(ParseResource).Distinct().ToArray();
        if (!Enum.TryParse(request.Resource, true, out ResourceType selected) || !available.Contains(selected))
            return Fail("Выберите один из ресурсов текущего деления раунда.", out message);

        state.PolisProductionChoices[station.StationId] = selected;
        int nextStationId = state.PendingPolisStationIds.FirstOrDefault(id => !state.PolisProductionChoices.ContainsKey(id));
        if (nextStationId != 0)
        {
            state.CurrentPlayerId = state.Stations.First(x => x.StationId == nextStationId).OwnerPlayerId;
            message = "Ресурс выбран. Ожидается следующий выбор Полиса.";
            return true;
        }

        ApplyCurrentCellProduction(state, available, state.PolisProductionChoices);
        message = "Производство станций Полиса применено.";
        return true;
    }

    private void ApplyCurrentCellProduction(
        GameState state, IReadOnlyCollection<ResourceType> resources, IReadOnlyDictionary<int, ResourceType> polisChoices)
    {
        _production.ProduceResources(state, resources, polisChoices);
        foreach (PlayerGameState player in state.Players) TryCompleteResourceMissions(state, player);
        state.PendingPolisStationIds.Clear();
        state.PolisProductionChoices.Clear();
        ContinueRoundEvents(state);
    }

    private void ContinueRoundEvents(GameState state)
    {
        RoundCellData? cell = _content.Catalog.RoundTrack.Cycle.FirstOrDefault(x => x.Index == state.RoundTrackIndex);

        if (cell?.Threat == true && !state.RoundThreatResolved)
        {
            state.RoundThreatResolved = true;
            ResolveRoundThreat(state);
            if (state.IsRoundThreatPending) return;
        }

        if (cell?.Law == true && state.LawDrawPile.Count > 0)
        {
            PlayerGameState? c1905 = state.Players.FirstOrDefault(p => p.FactionId == "c1905");
            if (c1905 is not null && state.LawDrawPile.Count >= 2)
            {
                state.PendingLawCardIds = state.LawDrawPile.Take(2).ToList();
                state.LawDrawPile.RemoveRange(0, 2);
                state.PendingLawChooserPlayerId = c1905.PlayerId;
                state.CurrentPlayerId = c1905.PlayerId;
                state.CurrentPhase = GamePhase.Events;
                state.LastEventMessage = "Конфедерация 1905 выбирает закон для голосования (или отказывается).";
                return;
            }
            state.PendingLawId = state.LawDrawPile[0];
            state.LawDrawPile.RemoveAt(0);
            state.LawVotes.Clear();
            state.CurrentPlayerId = state.FirstPlayerId;
            state.CurrentPhase = GamePhase.Events;
            state.LastEventMessage = $"Голосование по закону «{LawName(state.PendingLawId)}».";
            return;
        }

        ContinueEvents(state);
    }

    private void ContinueEvents(GameState state)
    {
        state.CurrentPhase = GamePhase.Mobilization;
        state.CurrentPlayerId = state.FirstPlayerId;
    }
}