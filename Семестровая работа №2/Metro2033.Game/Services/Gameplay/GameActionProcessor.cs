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

/// <summary>
/// Единая точка проверки и применения команд игроков на сервере.
/// Клиент только отправляет намерение; вся валидация и все последствия — здесь.
/// Строки команд совпадают с контрактом Metro2033.Protocol.Packets.Game.GameActionTypes
/// (соответствие проверяется автотестом сервера).
/// </summary>
public sealed partial class GameActionProcessor
{
    private readonly LoadedGameContent _content;
    private readonly MapService _map = new();
    private readonly ArmyActionService _armyActions = new();
    private readonly StationControlService _stationControl = new();
    private readonly HeroMovementService _heroMovement;
    private readonly VictoryService _victory = new();
    private readonly ThreatDeckService _threatDeck = new();
    private readonly StationProductionService _production = new();
    private readonly ScoutService _scout;
    private readonly MissionDeckService _missionDeck = new();
    private readonly MissionService _missions;
    private readonly EquipmentDeckService _equipmentDeck = new();
    private readonly EquipmentMarketService _market;
    private readonly EquipmentDraftService _equipmentDrafts;
    private readonly GameStageService _gameStage;
    private readonly GameRoundService _roundService = new();
    private readonly BattleCardService _battleDealer = new();
    private readonly BattleCardSelectionService _battleSelection = new();
    private readonly BattleCardCombatService _battleCombat = new(new CombatService(), new BattleCardBonusService());
    private readonly HeroEquipmentService _heroEquipment = new();
    private readonly HeroWoundService _heroWounds = new();

    public GameActionProcessor(LoadedGameContent content)
    {
        _content = content ?? throw new ArgumentNullException(nameof(content));
        _heroMovement = new HeroMovementService(_map);
        _scout = new ScoutService(_threatDeck);
        _missions = new MissionService(_missionDeck);
        _market = new EquipmentMarketService(_equipmentDeck, _heroEquipment);
        _equipmentDrafts = new EquipmentDraftService(_equipmentDeck, _heroEquipment);
        _gameStage = new GameStageService(_equipmentDrafts);
    }

    public bool TryProcess(GameState state, int playerId, string action, byte[] payload, out string message)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentException.ThrowIfNullOrWhiteSpace(action);
        ArgumentNullException.ThrowIfNull(payload);
        message = "Команда не выполнена.";

        if (state.IsFinished) return Fail("Партия уже завершена.", out message);
        if (state.IsPaused)
            return Fail("Партия приостановлена: дождитесь восстановления соединения всех игроков.", out message);
        if (!Enum.IsDefined(state.CurrentPhase))
            return Fail("Текущее состояние партии содержит неизвестную игровую фазу.", out message);

        // Обязательные решения блокируют всё остальное: иначе фаза уйдёт вперёд,
        // а клиент потеряет доступ к команде, которой сервер ещё ждёт.
        if (state.PendingStationCapture is not null &&
            action is not "capture-station" and not "decline-station-capture")
            return Fail("Сначала решите, захватывать ли станцию после победы.", out message);

        if (state.PendingThreatChoice is not null && action != "resolve-threat-choice")
            return Fail("Сначала завершите выбор карты угрозы.", out message);

        if (state.PendingBattle is not null && action is not "select-battle-card" and not "choose-battle-defense"
                and not "choose-battle-equipment" and not "skip-battle-equipment" and not "use-mission-ability"
                and not "resolve-combat-modifier-window" and not "use-combat-explosive")
            return Fail("Сначала завершите текущий бой.", out message);

        PlayerGameState? player = state.Players.FirstOrDefault(x => x.PlayerId == playerId);
        if (player is null) return Fail("Игрок не найден в партии.", out message);

        if (state.PendingThreatRewards.Count > 0 && action is not "choose-threat-reward" and not "skip-threat-reward")
            return Fail("Сначала выберите награду за победу над угрозой.", out message);

        if (state.IsRoundThreatPending &&
            action is not "choose-threat-defense" and not "resolve-threat-modifier-window"
                and not "use-mission-ability")
            return Fail("Сначала объявите защиту от текущей угрозы.", out message);

        if (state.PendingPolisStationIds.Any(id => !state.PolisProductionChoices.ContainsKey(id)) &&
            action != "choose-polis-resource")
            return Fail("Сначала выберите ресурс для каждой станции Полиса.", out message);

        if (state.PendingBattle is null && player.Hero.IsBuyingEquipment &&
            action is not "buy-equipment" and not "refresh-market" and not "finish-equipment-purchase")
            return Fail("Сначала завершите покупку снаряжения на рынке.", out message);

        try
        {
            return action switch
            {
                "mobilize" => TryMobilize(state, player, payload, out message),
                "gather-resource" => TryGather(state, player, payload, out message),
                "end-army-phase" => TryEndArmyTurn(state, player, out message),
                "move-hero" => TryMoveHero(state, player, payload, out message),
                "buy-equipment" => TryBuyEquipment(state, player, payload, out message),
                "refresh-market" => TryRefreshEquipmentMarket(state, player, out message),
                "finish-equipment-purchase" => TryFinishEquipmentPurchase(state, player, out message),
                "draw-quests" => TryDrawQuests(state, player, out message),
                "choose-quest" => TryChooseQuest(state, player, payload, out message),
                "use-mission-ability" => TryUseMissionAbility(state, player, payload, out message),
                "exchange-resources" => TryExchange(state, player, payload, out message),
                "scout" => TryScout(state, player, out message),
                "sasha-produce" => TrySashaProduce(state, player, payload, out message),
                "use-explosive" => TryUseExplosive(state, player, out message),
                "choose-tax-resource" => TryChooseTaxResource(state, player, payload, out message),
                "choose-threat-defense" => TryChooseThreatDefense(state, player, payload, out message),
                "resolve-threat-modifier-window" => TryResolveThreatModifierWindow(state, player, payload, out message),
                "choose-threat-reward" => TryChooseThreatReward(state, player, payload, out message),
                "skip-threat-reward" => TrySkipThreatReward(state, player, out message),
                "choose-polis-resource" => TryChoosePolisResource(state, player, payload, out message),
                "colonize" => TryColonize(state, player, payload, out message),
                "skip-colonization" => TrySkipColonization(state, player, out message),
                "attack-station" => TryAttackStation(state, player, payload, out message),
                "capture-station" => TryResolveStationCapture(state, player, accept: true, out message),
                "decline-station-capture" => TryResolveStationCapture(state, player, accept: false, out message),
                "resolve-threat-choice" => TryResolveThreatChoice(state, player, payload, out message),
                "attack-hero" => TryAttackHero(state, player, payload, out message),
                "end-hero-turn" => TryEndHeroTurn(state, player, out message),
                "vote-law" => TryVoteLaw(state, player, payload, out message),
                "choose-law-card" => TryChooseLawCard(state, player, payload, out message),
                "choose-stage-equipment" => TryChooseStageEquipment(state, player, payload, out message),
                "choose-battle-defense" => TryChooseBattleDefense(state, player, payload, out message),
                "resolve-combat-modifier-window" => TryResolveCombatModifierWindow(state, player, payload, out message),
                "use-combat-explosive" => TryUseCombatExplosive(state, player, out message),
                "select-battle-card" => TrySelectBattleCard(state, player, payload, out message),
                "choose-battle-equipment" => TryChooseBattleEquipment(state, player, payload, out message),
                "skip-battle-equipment" => TrySkipBattleEquipment(state, player, out message),
                _ => Fail("Неизвестный тип игрового действия.", out message)
            };
        }
        catch (JsonException)
        {
            return Fail("Некорректные данные команды.", out message);
        }
        catch (InvalidOperationException exception)
        {
            return Fail(exception.Message, out message);
        }
    }

    // ─────────────────────────── Служебное ───────────────────────────
    private bool IsOwnFactionStation(PlayerGameState player, Station station)
    {
        if (station.FactionId == player.FactionId) return true;
        // «Мотовоз» делает станцию своей для соседства, Флага и запрета атаки героя.
        bool hasDraisine = player.EquipmentCardIds.Any(id =>
            _content.Equipment.TryGetValue(id, out EquipmentCardDefinition? c) && c.BaseCardId == "draisine");
        return hasDraisine && player.Hero.CurrentStationId == station.StationId;
    }
    
    private static string ResourceName(ResourceType type) => type switch
    {
        ResourceType.Pigs => "свиньи",
        ResourceType.Mushrooms => "грибы",
        ResourceType.Ammo => "патроны",
        _ => type.ToString()
    };

    private static bool IsCurrentTurn(GameState state, PlayerGameState player) =>
        state.CurrentPlayerId == player.PlayerId;

    private static IEnumerable<int> GetPlayersInTurnOrder(GameState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        PlayerGameState[] ordered = state.Players.OrderBy(p => p.PlayerId).ToArray();
        if (ordered.Length == 0) throw new InvalidOperationException("В партии нет игроков.");
        if (ordered.Select(p => p.PlayerId).Distinct().Count() != ordered.Length)
            throw new InvalidOperationException("В партии обнаружены повторяющиеся идентификаторы игроков.");
        int firstIndex = Array.FindIndex(ordered, p => p.PlayerId == state.FirstPlayerId);
        if (firstIndex < 0) throw new InvalidOperationException("Первый игрок не найден среди участников партии.");
        return Enumerable.Range(0, ordered.Length)
            .Select(offset => ordered[(firstIndex + offset) % ordered.Length].PlayerId);
    }

    private void AdvanceTurn(GameState state, GamePhase phase)
    {
        int[] turnOrder = GetPlayersInTurnOrder(state).ToArray();
        int current = state.CurrentPlayerId is int id ? Array.IndexOf(turnOrder, id) : -1;
        if (current < 0) throw new InvalidOperationException("Текущий игрок отсутствует в порядке хода.");

        for (int offset = 1; offset < turnOrder.Length; offset++)
        {
            int nextPlayerId = turnOrder[(current + offset) % turnOrder.Length];
            PlayerGameState next = state.Players.First(p => p.PlayerId == nextPlayerId);
            bool done = phase switch
            {
                GamePhase.Mobilization => next.MobilizationCompleted,
                GamePhase.ArmyActions => next.ArmyActionUsed,
                GamePhase.HeroActions => next.Hero.ActionUsed,
                _ => true
            };
            if (!done)
            {
                state.CurrentPlayerId = next.PlayerId;
                return;
            }
        }

        switch (phase)
        {
            case GamePhase.Mobilization:
                state.CurrentPhase = GamePhase.ArmyActions;
                state.CurrentPlayerId = state.FirstPlayerId;
                return;

            case GamePhase.ArmyActions:
                _roundService.EnterHeroActions(state);
                if (state.Players.First(p => p.PlayerId == state.FirstPlayerId).Hero.ActionUsed)
                    AdvanceTurn(state, GamePhase.HeroActions);
                return;

            case GamePhase.HeroActions:
                _roundService.FinishHeroActions(state);
                _victory.CheckWinner(state); // при победителе остальные шаги не выполняются
                return;
        }
    }

    private static bool Fail(string text, out string message)
    {
        message = text;
        return false;
    }

    private static ResourceType ParseResource(string text) => text.ToLowerInvariant() switch
    {
        "pig" or "pigs" => ResourceType.Pigs,
        "mushroom" or "mushrooms" => ResourceType.Mushrooms,
        "ammo" => ResourceType.Ammo,
        _ => throw new InvalidOperationException("Неизвестный тип ресурса.")
    };

    private static int GetResource(PlayerGameState player, ResourceType type) => type switch
    {
        ResourceType.Pigs => player.Pigs,
        ResourceType.Mushrooms => player.Mushrooms,
        ResourceType.Ammo => player.Ammo,
        _ => 0
    };

    private static int ChangeResource(GameState state, PlayerGameState player, ResourceType type, int amount)
    {
        if (amount > 0) return new ResourceSupplyService().TryAdd(state, player, type, amount);
        int removed = Math.Min(GetResource(player, type), Math.Abs(amount));
        switch (type)
        {
            case ResourceType.Pigs: player.Pigs -= removed; break;
            case ResourceType.Mushrooms: player.Mushrooms -= removed; break;
            case ResourceType.Ammo: player.Ammo -= removed; break;
            default: throw new ArgumentOutOfRangeException(nameof(type));
        }

        return -removed;
    }
}