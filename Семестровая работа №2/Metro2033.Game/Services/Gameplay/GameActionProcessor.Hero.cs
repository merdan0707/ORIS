using System.Text;
using System.Text.Json;
using Metro2033.Game.Data;
using Metro2033.Game.Enums;
using Metro2033.Game.Models;
using Metro2033.Game.Models.Content;
using Metro2033.Game.Models.State;
using Metro2033.Game.Services.Decks;
using Metro2033.Game.Services.Heroes;

namespace Metro2033.Game.Services.Gameplay;

public sealed partial class GameActionProcessor
{
    private bool TryMoveHero(GameState state, PlayerGameState player, byte[] payload, out string message)
    {
        if (state.CurrentPhase != GamePhase.HeroActions || !IsCurrentTurn(state, player))
            return Fail("Сейчас не ваша очередь героя.", out message);

        int[] path = JsonSerializer.Deserialize<int[]>(payload) ?? Array.Empty<int>();

        // Хантер после ранения перемещается на любую станцию своей фракции и не пропускает ход.
        if (player.Hero.HeroId == "hunter" && player.Hero.IsWounded)
        {
            if (player.Hero.ActionUsed || player.Hero.HasMoved || path.Length != 1)
                return Fail("Хантер может восстановиться одним перемещением до действия героя.", out message);
            Station? recovery = state.Stations.FirstOrDefault(s =>
                s.StationId == path[0] && s.IsInPlay && s.FactionId == player.FactionId);
            if (recovery is null)
                return Fail("Хантер может восстановиться только на станции своей фракции.", out message);

            player.Hero.CurrentStationId = recovery.StationId;
            player.Hero.HasMoved = true;
            player.Hero.IsWounded = false;
            player.Hero.SkipNextHeroActions = false;
            player.Hero.IsSkippingHeroActions = false;
            message = "Хантер восстановился и переместился на станцию своей фракции.";
            return true;
        }

        int equipmentSpeed = player.EquipmentCardIds
            .Where(_content.Equipment.ContainsKey)
            .Sum(id => _content.Equipment[id].Speed);
        int originalSpeed = player.Hero.Speed;
        player.Hero.Speed = Math.Max(0, originalSpeed + equipmentSpeed);   // Н-33: скорость не ниже 0
        bool moved = _heroMovement.TryMoveHero(state, player.PlayerId, path);
        player.Hero.Speed = originalSpeed;

        message = moved ? "Герой перемещён." : "Недопустимый маршрут или движение уже использовано.";
        return moved;
    }

    private bool TryBuyEquipment(GameState state, PlayerGameState player, byte[] payload, out string message)
    {
        if (state.CurrentPhase != GamePhase.HeroActions || !IsCurrentTurn(state, player) || player.Hero.ActionUsed)
            return Fail("Сейчас нельзя покупать снаряжение.", out message);

        PurchaseRequest request = JsonSerializer.Deserialize<PurchaseRequest>(payload) ?? new();
        if (state.ActiveLawId == "inflation" && player.Pigs < 1)
            return Fail("Закон «Инфляция» требует дополнительную свинью за каждую карту.", out message);
        if (!_market.TryBuyEquipment(state, player, request.CardId, request.DiscardCardId))
            return Fail("Покупка недоступна: проверьте станцию, рынок, ресурсы и лимит снаряжения.", out message);

        if (state.ActiveLawId == "inflation") player.Pigs--;
        _market.TryRefillMarket(state);
        player.Hero.IsBuyingEquipment = true;
        message = "Карта куплена. Можно купить ещё карты или завершить покупку.";
        return true;
    }

    private bool TryRefreshEquipmentMarket(GameState state, PlayerGameState player, out string message)
    {
        if (state.CurrentPhase != GamePhase.HeroActions || !IsCurrentTurn(state, player) ||
            player.Hero.ActionUsed || !_market.TryRefreshMarket(state, player))
            return Fail("Рынок нельзя обновить: раз в раунд, до покупок, на станции Ганзы, за 1 патрон.", out message);

        player.Hero.IsBuyingEquipment = true;
        message = "Рынок обновлён. Можно купить снаряжение или завершить действие.";
        return true;
    }

    private bool TryFinishEquipmentPurchase(GameState state, PlayerGameState player, out string message)
    {
        if (state.CurrentPhase != GamePhase.HeroActions || !IsCurrentTurn(state, player) || !player.Hero.IsBuyingEquipment)
            return Fail("Сейчас нет незавершённой покупки снаряжения.", out message);
        if (!_market.TryRefillMarket(state))
            return Fail("Не удалось пополнить рынок.", out message);

        player.Hero.IsBuyingEquipment = false;
        player.Hero.ActionUsed = true;
        AdvanceTurn(state, GamePhase.HeroActions);
        message = "Покупка снаряжения завершена. Действие героя использовано.";
        return true;
    }

    private bool TryDrawQuests(GameState state, PlayerGameState player, out string message)
    {
        if (state.CurrentPhase != GamePhase.HeroActions || !IsCurrentTurn(state, player) || player.HasQuestThisRound)
            return Fail("Задание в этом раунде уже получено или сейчас не ваша очередь.", out message);
        if (state.ActiveLawId == "inflation" && player.Pigs < 1)
            return Fail("Закон «Инфляция» требует дополнительную свинью.", out message);
        if (!_missions.TryCreateMissionDraft(state, player.PlayerId))
            return Fail("Получить задание можно на станции Ганзы при наличии ресурсов.", out message);

        if (state.ActiveLawId == "inflation") player.Pigs--;
        message = "Выберите одну из двух карт задания.";
        return true;
    }

    private bool TryChooseQuest(GameState state, PlayerGameState player, byte[] payload, out string message)
    {
        if (state.CurrentPhase != GamePhase.HeroActions || !IsCurrentTurn(state, player) || player.HasQuestThisRound)
            return Fail("Сейчас нельзя выбирать задание.", out message);

        string selectedId = Encoding.UTF8.GetString(payload);
        if (!_missions.TryChooseMission(state, player.PlayerId, selectedId, _content.Missions))
            return Fail("Выберите одну из выложенных карт задания.", out message);

        player.HasQuestThisRound = true;
        message = "Задание получено. Завершите ход героя.";
        return true;
    }
    
    private bool TryExchange(GameState state, PlayerGameState player, byte[] payload, out string message)
    {
        if (state.CurrentPhase != GamePhase.HeroActions || !IsCurrentTurn(state, player) || player.Hero.ActionUsed)
            return Fail("Сейчас нельзя обменивать ресурсы.", out message);

        ExchangeRequest request = JsonSerializer.Deserialize<ExchangeRequest>(payload) ?? new();
        if (!Enum.TryParse(request.From, true, out ResourceType from) || !Enum.IsDefined(from) ||
            !Enum.TryParse(request.To, true, out ResourceType to) || !Enum.IsDefined(to) ||
            from == to || request.Amount <= 0)
            return Fail("Некорректные параметры обмена.", out message);

        Station? station = state.Stations.FirstOrDefault(x => x.StationId == player.Hero.CurrentStationId);
        bool canTrade = station is not null && station.IsInPlay &&
                        (station.Type == StationType.Hansa ||
                         player.Hero.HeroId == "khan" && IsOwnFactionStation(player, station));
        if (!canTrade)
            return Fail("Обмен доступен на станции Ганзы (для Хана — и на станции своей фракции).", out message);
        if (GetResource(player, from) < request.Amount)
            return Fail("Недостаточно ресурсов для обмена.", out message);
        if (new ResourceSupplyService().GetAvailable(state, to) < request.Amount)
            return Fail("В общем резерве недостаточно жетонов выбранного ресурса.", out message);

        ChangeResource(state, player, from, -request.Amount);
        ChangeResource(state, player, to, request.Amount);
        TryCompleteResourceMissions(state, player);
        player.Hero.ActionUsed = true;
        message = "Обмен выполнен. Завершите ход героя.";
        return true;
    }

    private bool TryScout(GameState state, PlayerGameState player, out string message)
    {
        if (state.CurrentPhase != GamePhase.HeroActions || !IsCurrentTurn(state, player) ||
            !_scout.TryScout(state, player.PlayerId))
            return Fail("Разведка доступна на нейтральной станции (не Ганза и не заброшенная).", out message);

        message = "Разведка проведена. Карта угрозы будет доступна в следующем раунде.";
        return true;
    }

    private bool TrySashaProduce(GameState state, PlayerGameState player, byte[] payload, out string message)
    {
        if (state.CurrentPhase != GamePhase.HeroActions || !IsCurrentTurn(state, player) ||
            player.Hero.ActionUsed || player.Hero.HeroId != "sasha")
            return Fail("Это действие доступно только Саше в её ход.", out message);

        Station? station = state.Stations.FirstOrDefault(x => x.StationId == player.Hero.CurrentStationId);
        if (station is null || !station.IsInPlay ||
            station.Type != StationType.Hansa && !IsOwnFactionStation(player, station))
            return Fail("Саша производит ресурс на станции Ганзы или своей фракции.", out message);

        string resourceText = Encoding.UTF8.GetString(payload);
        if (!Enum.TryParse(resourceText, true, out ResourceType resource) || !Enum.IsDefined(resource))
            return Fail("Выберите корректный ресурс.", out message);

        int received = ChangeResource(state, player, resource, 1);
        if (received > 0) TryCompleteResourceMissions(state, player);
        player.Hero.ActionUsed = true;
        message = received > 0
            ? $"Саша произвела 1 ресурс: {ResourceName(resource)}."
            : "В резерве нет жетонов выбранного ресурса; действие потрачено.";
        return true;
    }

    private bool TryUseExplosive(GameState state, PlayerGameState player, out string message)
    {
        if (state.CurrentPhase != GamePhase.HeroActions || !IsCurrentTurn(state, player) || player.Hero.ActionUsed)
            return Fail("Сейчас нельзя использовать взрывчатку.", out message);

        Station? station = state.Stations.FirstOrDefault(x => x.StationId == player.Hero.CurrentStationId);
        PlayerGameState? owner = station?.OwnerPlayerId is int ownerId
            ? state.Players.FirstOrDefault(x => x.PlayerId == ownerId)
            : null;
        string? explosiveId = player.EquipmentCardIds.FirstOrDefault(id =>
            _content.Equipment.TryGetValue(id, out EquipmentCardDefinition? card) && card.BaseCardId == "explosive");

        if (station is null || owner is null || owner.PlayerId == player.PlayerId || explosiveId is null)
            return Fail("Взрывчатка применяется на станции противника при наличии этой карты.", out message);

        owner.ArmyStrength = Math.Max(1, owner.ArmyStrength - 2);
        _heroEquipment.TryRemoveEquipment(state, player, explosiveId);
        player.Hero.ActionUsed = true;
        message = "Взрывчатка использована. Сила армии противника уменьшена на 2.";
        return true;
    }

    private bool TryEndHeroTurn(GameState state, PlayerGameState player, out string message)
    {
        if (state.CurrentPhase != GamePhase.HeroActions || !IsCurrentTurn(state, player))
            return Fail("Сейчас не ваша очередь героя.", out message);

        player.Hero.ActionUsed = true;
        AdvanceTurn(state, GamePhase.HeroActions);
        message = "Ход героя завершён.";
        return true;
    }
}