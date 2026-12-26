using System.Reflection;
using System.Text;
using System.Text.Json;
using Metro2033.Game.Data;
using Metro2033.Game.Enums;
using Metro2033.Game.Models;
using Metro2033.Game.Models.State;
using Metro2033.Game.Serialization;
using Metro2033.Game.Services;
using Metro2033.Game.Services.Gameplay;
using Metro2033.Protocol.Packets.Game;

namespace Metro2033.Server.SelfTest;

/// <summary>
/// Автономная проверка движка: четыре бота играют партию через тот же
/// GameActionProcessor, что и сетевой сервер, до победы. Никакого UI и сокетов.
/// Драйвер повторяет логику ClientHandler: после успешной команды в фазе
/// «конец раунда» вызывает CompleteRoundIfReady.
/// </summary>
public sealed class BotGameRunner
{
    private const int MaxSteps = 40_000;
    private const int MaxRounds = 400;
    private const string UnknownCommandMessage = "Неизвестный тип игрового действия.";

    private readonly LoadedGameContent _content;
    private readonly GameActionProcessor _processor;
    private readonly MapService _map = new();
    private readonly ResourceSupplyService _supply = new();
    private readonly Random _random;
    private readonly bool _verbose;

    private readonly HashSet<string> _usedCommands = new(StringComparer.Ordinal);
    private readonly HashSet<string> _seenLaws = new(StringComparer.Ordinal);
    private readonly List<string> _log = new();
    private int _steps;

    private BotGameRunner(LoadedGameContent content, int seed, bool verbose)
    {
        _content = content;
        _processor = new GameActionProcessor(content);
        _random = new Random(seed);
        _verbose = verbose;
    }

    // ───────────────────────── публичные точки входа ─────────────────────────

    /// <summary>Проверяет, что каждая константа протокола распознаётся движком.</summary>
    public static bool VerifyCommandVocabulary(LoadedGameContent content)
    {
        var initializer = new GameInitializer(content, new Random(1));
        GameState probe = initializer.Create(1, BuildSetup(content, new Random(1)));
        int playerId = probe.FirstPlayerId;
        var processor = new GameActionProcessor(content);

        string[] commands = typeof(GameActionTypes)
            .GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(field => field.IsLiteral && field.FieldType == typeof(string))
            .Select(field => (string)field.GetRawConstantValue()!)
            .OrderBy(value => value, StringComparer.Ordinal)
            .ToArray();

        var unknown = new List<string>();
        foreach (string command in commands)
        {
            GameState clone = Clone(probe);
            processor.TryProcess(clone, playerId, command, Array.Empty<byte>(), out string message);
            if (message == UnknownCommandMessage) unknown.Add(command);
        }

        Console.WriteLine($"Команд в протоколе: {commands.Length}. Распознано движком: {commands.Length - unknown.Count}.");
        if (unknown.Count == 0)
        {
            Console.WriteLine("Словарь команд протокола и движка совпадает.");
            return true;
        }
        Console.Error.WriteLine("Не распознаны: " + string.Join(", ", unknown));
        return false;
    }

    /// <summary>Одна партия до победы. Возвращает код выхода процесса.</summary>
    public static int Run(int seed, bool verbose)
    {
        LoadedGameContent content = new GameContentLoader().Load();
        var runner = new BotGameRunner(content, seed, verbose);
        try
        {
            return runner.Play(seed);
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine();
            Console.Error.WriteLine("ПАРТИЯ НЕ ЗАВЕРШЕНА: " + exception.Message);
            Console.Error.WriteLine("Последние шаги:");
            foreach (string line in runner._log.TakeLast(25)) Console.Error.WriteLine("  " + line);
            return 1;
        }
    }

    /// <summary>Серия партий с разными seed — проверка устойчивости.</summary>
    public static int RunSeries(int count, bool verbose)
    {
        LoadedGameContent content = new GameContentLoader().Load();
        if (!VerifyCommandVocabulary(content)) return 1;

        int wins = 0, failures = 0;
        var reasons = new Dictionary<string, int>(StringComparer.Ordinal);
        for (int seed = 1; seed <= count; seed++)
        {
            var runner = new BotGameRunner(content, seed, verbose);
            try
            {
                int code = runner.Play(seed, quiet: true);
                if (code == 0)
                {
                    wins++;
                    string reason = runner._victoryReason ?? "?";
                    reasons[reason] = reasons.GetValueOrDefault(reason) + 1;
                }
                else failures++;
            }
            catch (Exception exception)
            {
                failures++;
                Console.Error.WriteLine($"seed {seed}: {exception.Message}");
                foreach (string line in runner._log.TakeLast(10)) Console.Error.WriteLine("  " + line);
            }
        }

        Console.WriteLine();
        Console.WriteLine($"Серия из {count} партий: завершено победой — {wins}, сбоев — {failures}.");
        foreach ((string reason, int amount) in reasons.OrderByDescending(pair => pair.Value))
            Console.WriteLine($"  {reason}: {amount}");
        return failures == 0 ? 0 : 1;
    }

    private string? _victoryReason;

    // ───────────────────────── игровой цикл ─────────────────────────

    private int Play(int seed, bool quiet = false)
    {
        var initializer = new GameInitializer(_content, new Random(seed));
        GameState state = initializer.Create(1, BuildSetup(_content, _random));

        if (!quiet)
        {
            Console.WriteLine($"Партия #{state.GameId}, seed {seed}. Состав:");
            foreach (PlayerGameState player in state.Players)
            {
                Station home = Station(state, player.Hero.CurrentStationId);
                Console.WriteLine($"  {player.PlayerId}. {player.Nickname} — {player.FactionName}, " +
                                  $"герой {player.Hero.HeroName}, старт «{home.Name}», армия {player.ArmyStrength}");
            }
            int active = state.Stations.Count(station => station.IsInPlay);
            Console.WriteLine($"Станций в игре: {active} из {state.Stations.Count} (территории невыбранных фракций выключены).");
            Console.WriteLine();
        }

        int lastReportedRound = 0;
        while (!state.IsFinished)
        {
            if (++_steps > MaxSteps)
                throw new InvalidOperationException($"превышен лимит шагов ({MaxSteps}) — вероятен зацикл.");
            if (state.RoundNumber > MaxRounds)
                throw new InvalidOperationException($"партия не завершилась за {MaxRounds} раундов.");
            if (state.IsPaused)
                throw new InvalidOperationException("партия оказалась на паузе в автономном режиме.");

            if (state.ActiveLawId is not null) _seenLaws.Add(state.ActiveLawId);

            if (state.RoundNumber != lastReportedRound)
            {
                lastReportedRound = state.RoundNumber;
                if (!quiet)
                {
                    string scores = string.Join(" | ", state.Players
                        .OrderBy(p => p.PlayerId)
                        .Select(p => $"{p.Nickname}: {p.VictoryPoints} ОП, армия {p.ArmyStrength}"));
                    Console.WriteLine($"Раунд {state.RoundNumber} (деление {state.RoundTrackIndex}, " +
                                      $"этап {(int)state.CurrentStage}) — {scores}");
                }
            }

            // Конец раунда без драфта продвигает сам драйвер — как это делает сервер.
            if (state.CurrentPhase == GamePhase.RoundEnd && state.PendingEquipmentDrafts.Count == 0)
            {
                int roundBefore = state.RoundNumber;
                GamePhase phaseBefore = state.CurrentPhase;
                _processor.CompleteRoundIfReady(state);
                if (!state.IsFinished && state.RoundNumber == roundBefore && state.CurrentPhase == phaseBefore)
                    throw new InvalidOperationException("фаза «конец раунда» не продвинулась.");
                continue;
            }

            if (!TryDecide(state, out int playerId, out string command, out byte[] payload))
                throw new InvalidOperationException(
                    $"тупик: фаза {state.CurrentPhase}, ход {state.CurrentPlayerId?.ToString() ?? "—"}, решений нет.");

            // Фаза и раунд фиксируются ДО применения: команда часто сама переводит фазу
            int actionRound = state.RoundNumber;
            GamePhase actionPhase = state.CurrentPhase;
            bool accepted = _processor.TryProcess(state, playerId, command, payload, out string message);
            _log.Add($"[{_steps}] R{actionRound} {actionPhase} игрок {playerId} → {command}: {message}");
            if (_verbose && !quiet) Console.WriteLine("  " + _log[^1]);

            if (!accepted)
                throw new InvalidOperationException($"команда «{command}» отклонена: {message}");

            _usedCommands.Add(command);

            if (state.CurrentPhase == GamePhase.RoundEnd && !state.IsFinished)
                _processor.CompleteRoundIfReady(state);
        }

        Report(state, quiet);
        return 0;
    }

    private void Report(GameState state, bool quiet)
    {
        PlayerGameState winner = state.Players.First(p => p.PlayerId == state.WinnerPlayerId);
        bool byPolis = winner.PolisStationsControlled == 4;
        _victoryReason = byPolis ? "контроль 4 станций Полиса" : "очки победы";

        if (quiet)
        {
            Console.WriteLine($"seed-партия завершена: раунд {state.RoundNumber}, победитель {winner.Nickname} " +
                              $"({winner.FactionName}), {_victoryReason}, шагов {_steps}.");
            return;
        }

        Console.WriteLine();
        Console.WriteLine("================ ИТОГ ПАРТИИ ================");
        Console.WriteLine($"Победитель: {winner.Nickname} — {winner.FactionName} ({winner.Email})");
        Console.WriteLine($"Основание победы: {_victoryReason}");
        Console.WriteLine($"ОП: {winner.VictoryPoints} из {winner.VictoryPointTarget}; станций Полиса: {winner.PolisStationsControlled}");
        Console.WriteLine($"Раундов: {state.RoundNumber}; этапов пройдено: {(int)state.CurrentStage}; команд обработано: {_steps}");
        Console.WriteLine();
        Console.WriteLine("Финальное состояние игроков:");
        foreach (PlayerGameState player in state.Players.OrderBy(p => p.PlayerId))
        {
            int stations = state.Stations.Count(s => s.OwnerPlayerId == player.PlayerId);
            Console.WriteLine($"  {player.Nickname}: ОП {player.VictoryPoints}, станций {stations}, " +
                              $"армия {player.ArmyStrength}, заданий выполнено {player.Missions.CompletedMissionCardIds.Count}, " +
                              $"снаряжение {player.EquipmentCardIds.Count}, ресурсы {player.Pigs}/{player.Mushrooms}/{player.Ammo}");
        }
        Console.WriteLine();
        Console.WriteLine($"Законы, побывавшие в силе ({_seenLaws.Count}): {string.Join(", ", _seenLaws.OrderBy(x => x))}");
        Console.WriteLine($"Команд использовано ({_usedCommands.Count}): {string.Join(", ", _usedCommands.OrderBy(x => x))}");
        Console.WriteLine("ПАРТИЯ ДОИГРАНА ДО ПОБЕДЫ.");
    }

    // ───────────────────────── выбор команды ─────────────────────────

    private bool TryDecide(GameState state, out int playerId, out string command, out byte[] payload)
    {
        playerId = 0;
        command = string.Empty;
        payload = Array.Empty<byte>();

        // 1. Захват станции после победы.
        if (state.PendingStationCapture is { } capture)
        {
            playerId = capture.AttackerPlayerId;
            PlayerGameState player = Player(state, playerId);
            Station target = Station(state, capture.TargetStationId);
            bool canPay = player.Mushrooms >= 1
                          && (target.OwnerPlayerId is not null || player.Pigs >= 1)
                          && (state.ActiveLawId != "expansion_limit" || player.Ammo >= 1);
            command = canPay ? GameActionTypes.CaptureStation : GameActionTypes.DeclineStationCapture;
            return true;
        }

        // 2. Просмотр карт угроз (СВД / Артём).
        if (state.PendingThreatChoice is { } threatChoice)
        {
            playerId = threatChoice.PlayerId;
            command = GameActionTypes.ResolveThreatChoice;
            var catalog = ThreatCatalog(state);
            if (threatChoice.ChoiceKind == "svd")
            {
                string card = threatChoice.CandidateCardIds[0];
                int strength = catalog.TryGetValue(card, out ThreatCardDefinition? threat) ? threat.Strength : 99;
                payload = Text(HeroStrength(Player(state, playerId)) >= strength ? "keep" : "bottom");
            }
            else
            {
                payload = Text(threatChoice.CandidateCardIds
                    .OrderBy(id => catalog.TryGetValue(id, out ThreatCardDefinition? threat) ? threat.Strength : 99)
                    .First());
            }
            return true;
        }

        // 3. Бой между игроками.
        if (state.PendingBattle is { } battle)
        {
            if (battle.DefenderMustChooseMode)
            {
                playerId = battle.DefenderPlayerId;
                PlayerGameState defender = Player(state, playerId);
                bool heroThere = defender.Hero.CurrentStationId == battle.TargetStationId;
                command = GameActionTypes.ChooseBattleDefense;
                payload = Text(heroThere && HeroStrength(defender) > ArmyStrength(state, defender) ? "hero" : "army");
                return true;
            }
            if (battle.CombatModifierChooserPlayerId is int chooser)
            {
                playerId = chooser;
                PlayerGameState player = Player(state, chooser);
                bool isAttacker = battle.AttackerPlayerId == chooser;
                int mine = isAttacker ? battle.AttackerBaseStrength : battle.DefenderBaseStrength;
                int theirs = isAttacker ? battle.DefenderBaseStrength : battle.AttackerBaseStrength;
                command = GameActionTypes.ResolveCombatModifierWindow;
                payload = Text(HasEquipment(player, "grenade") && mine <= theirs ? "grenade" : "pass");
                return true;
            }
            if (battle.PendingEquipmentChoiceKind is not null)
            {
                playerId = battle.PendingEquipmentChooserPlayerId!.Value;
                PlayerGameState owner = Player(state, battle.PendingEquipmentOwnerPlayerId!.Value);
                if (owner.EquipmentCardIds.Count == 0 && battle.PendingEquipmentChoiceOptional)
                {
                    command = GameActionTypes.SkipBattleEquipment;
                    return true;
                }
                command = GameActionTypes.ChooseBattleEquipment;
                payload = Text(owner.EquipmentCardIds[0]);
                return true;
            }

            bool attackerTurn = battle.Deal.AttackerSelectedCardId is null;
            playerId = attackerTurn ? battle.AttackerPlayerId : battle.DefenderPlayerId;
            List<BattleCard> hand = attackerTurn ? battle.Deal.AttackerHand : battle.Deal.DefenderHand;
            command = GameActionTypes.SelectBattleCard;
            payload = Text(hand.OrderByDescending(card => card.Bonus).First().CardId);
            return true;
        }

        // 4. Награды за угрозу.
        if (state.PendingThreatRewards.Count > 0)
            return TryThreatReward(state, out playerId, out command, out payload);

        // 5. Общая угроза раунда.
        if (state.IsRoundThreatPending)
        {
            if (state.PendingThreatCardId is null)
            {
                playerId = state.ThreatTargetPlayerIds.First(id => !state.ThreatDefenseSelections.ContainsKey(id));
                PlayerGameState player = Player(state, playerId);
                var i = playerId;
                Station pick = state.Stations
                    .Where(s => s.OwnerPlayerId == i && s.IsInPlay)
                    .OrderBy(s => s.Type == StationType.Polis ? 1 : 0)
                    .ThenBy(s => HasTransfer(state, s) ? 1 : 0)
                    .ThenBy(s => s.StationId)
                    .First();
                bool heroThere = player.Hero.CurrentStationId == pick.StationId;
                string mode = heroThere && HeroStrength(player) > ArmyStrength(state, player) ? "hero" : "army";
                command = GameActionTypes.ChooseThreatDefense;
                payload = Json(new { StationId = pick.StationId, DefenseMode = mode });
                return true;
            }

            playerId = state.ThreatModifierChooserPlayerId
                       ?? throw new InvalidOperationException("окно W2 общей угрозы без участника.");
            PlayerGameState defender = Player(state, playerId);
            ThreatDefenseSelection selection = state.ThreatDefenseSelections[playerId];
            var catalog = ThreatCatalog(state);
            int threatStrength = catalog.TryGetValue(state.PendingThreatCardId, out ThreatCardDefinition? threat)
                ? ThreatStrength(state, Station(state, selection.StationId), threat)
                : 99;
            int defense = (selection.DefenseMode == "hero" ? HeroStrength(defender) : ArmyStrength(state, defender))
                          + selection.CombatStrengthModifier;
            command = GameActionTypes.ResolveThreatModifierWindow;
            payload = Text(HasEquipment(defender, "grenade") && defense <= threatStrength ? "grenade" : "pass");
            return true;
        }

        // 6. Производство станций Полиса.
        int pendingPolis = state.PendingPolisStationIds.FirstOrDefault(id => !state.PolisProductionChoices.ContainsKey(id));
        if (pendingPolis != 0)
        {
            Station station = Station(state, pendingPolis);
            playerId = station.OwnerPlayerId!.Value;
            ResourceType[] available = CellResources(state);
            ResourceType resource = BestResource(state, Player(state, playerId), available);
            if (available.Length > 0 && !available.Contains(resource)) resource = available[0];
            command = GameActionTypes.ChoosePolisResource;
            payload = Json(new { StationId = pendingPolis, Resource = resource.ToString() });
            return true;
        }

        // 7. Налог.
        if (state.PendingTaxationPlayerIds.Count > 0)
        {
            playerId = state.PendingTaxationPlayerIds[0];
            command = GameActionTypes.ChooseTaxResource;
            payload = Text(BestResource(state, Player(state, playerId)).ToString());
            return true;
        }

        // 8. Колонизация.
        if (state.PendingColonizationPlayerIds.Count > 0)
        {
            playerId = state.PendingColonizationPlayerIds[0];
            PlayerGameState player = Player(state, playerId);
            Station? target = state.Stations
                .Where(s => s.IsInPlay && s.OwnerPlayerId is null && s.Type is not StationType.Hansa and not StationType.Abandoned)
                .OrderByDescending(s => s.Type == StationType.Polis)
                .ThenBy(s => s.StationId)
                .FirstOrDefault();
            if (target is not null && player.Pigs >= 2 && player.Mushrooms >= 2 && player.Ammo >= 2)
            {
                command = GameActionTypes.Colonize;
                payload = Json(target.StationId);
                return true;
            }
            command = GameActionTypes.SkipColonization;
            return true;
        }

        // 9. Законы: выбор Конфедерацией и голосование.
        if (state.PendingLawChooserPlayerId is int lawChooser && state.PendingLawCardIds.Count == 2)
        {
            playerId = lawChooser;
            command = GameActionTypes.ChooseLawCard;
            payload = Text(_random.Next(4) == 0 ? "skip" : state.PendingLawCardIds[0]);
            return true;
        }
        if (state.PendingLawId is not null)
        {
            int voter = TurnOrder(state).FirstOrDefault(id => !state.LawVotes.ContainsKey(id));
            if (voter != 0)
            {
                playerId = voter;
                command = GameActionTypes.VoteLaw;
                bool yes = state.PendingLawId != "black_collusion" || _random.Next(2) == 0;
                payload = Json(yes);
                return true;
            }
        }

        // 10. Драфт снаряжения при переходе на 2-й этап.
        if (state.PendingEquipmentDrafts.Count > 0)
        {
            EquipmentDraft draft = state.PendingEquipmentDrafts[0];
            playerId = draft.PlayerId;
            command = GameActionTypes.ChooseStageEquipment;
            payload = Text(draft.CardIds[0]);
            return true;
        }

        return state.CurrentPhase switch
        {
            GamePhase.Mobilization => TryMobilization(state, out playerId, out command, out payload),
            GamePhase.ArmyActions => TryArmyPhase(state, out playerId, out command, out payload),
            GamePhase.HeroActions => TryHeroPhase(state, out playerId, out command, out payload),
            GamePhase.Events => throw new InvalidOperationException(
                "фаза событий без ожидающих решений: движок не продвинул события."),
            _ => false
        };
    }

    private bool TryThreatReward(GameState state, out int playerId, out string command, out byte[] payload)
    {
        PendingThreatRewardState reward = state.PendingThreatRewards[0];
        playerId = reward.PlayerId;
        PlayerGameState player = Player(state, playerId);
        command = GameActionTypes.ChooseThreatReward;
        payload = Array.Empty<byte>();

        switch (reward.RewardType)
        {
            case "gain_resource":
                payload = Json(new { Resource = BestResource(state, player).ToString() });
                return true;

            case "opponent_loses_resource":
            {
                var i = playerId;
                PlayerGameState? opponent = state.Players
                    .Where(p => p.PlayerId != i && p.Pigs + p.Mushrooms + p.Ammo > 0)
                    .OrderByDescending(p => p.Pigs + p.Mushrooms + p.Ammo)
                    .FirstOrDefault();
                if (opponent is null) { command = GameActionTypes.SkipThreatReward; return true; }
                string resource = opponent.Pigs >= opponent.Mushrooms && opponent.Pigs >= opponent.Ammo
                    ? nameof(ResourceType.Pigs)
                    : opponent.Mushrooms >= opponent.Ammo ? nameof(ResourceType.Mushrooms) : nameof(ResourceType.Ammo);
                payload = Json(new { OpponentPlayerId = opponent.PlayerId, Resource = resource });
                return true;
            }

            case "opponent_loses_station":
            {
                var i = playerId;
                Station? station = state.Stations.FirstOrDefault(s =>
                    s.IsInPlay && s.OwnerPlayerId.HasValue && s.OwnerPlayerId != i &&
                    s.Type is not StationType.Hansa and not StationType.Abandoned);
                if (station is null) { command = GameActionTypes.SkipThreatReward; return true; }
                payload = Json(new { StationId = station.StationId });
                return true;
            }

            case "free_equipment_or_quest":
            {
                if (state.MissionDeck.DrawPile.Count + state.MissionDeck.DiscardPile.Count > 0)
                {
                    payload = Json(new { Choice = "quest" });
                    return true;
                }
                if (state.EquipmentMarket.CardIds.Count > 0)
                {
                    string card = state.EquipmentMarket.CardIds[0];
                    if (player.EquipmentCardIds.Count < EquipmentLimit(state, player))
                        payload = Json(new { Choice = "equipment", CardId = card });
                    else
                        payload = Json(new { Choice = "equipment", CardId = card, DiscardCardId = player.EquipmentCardIds[0] });
                    return true;
                }
                command = GameActionTypes.SkipThreatReward;
                return true;
            }

            default:
                command = GameActionTypes.SkipThreatReward;
                return true;
        }
    }

    private bool TryMobilization(GameState state, out int playerId, out string command, out byte[] payload)
    {
        playerId = state.CurrentPlayerId ?? throw new InvalidOperationException("мобилизация без текущего игрока.");
        PlayerGameState player = Player(state, playerId);
        int original = player.ArmyStrength;
        bool conversion = state.ActiveLawId == "conversion";
        int ceiling = player.Pigs >= 8 ? 7 : 6;

        int chosen = 1;
        for (int desired = ceiling; desired >= 1; desired--)
        {
            int upkeep = Math.Max(0, Math.Min(original, desired) - 5);
            int recruits = Math.Max(0, desired - original);
            int mushrooms = conversion ? recruits : 0;
            if (player.Pigs < upkeep + recruits || player.Ammo < recruits || player.Mushrooms < mushrooms) continue;

            // При найме оставляем запас на захват станции.
            if (desired > original && (player.Pigs - upkeep - recruits < 1 || player.Mushrooms - mushrooms < 1)) continue;
            chosen = desired;
            break;
        }

        command = GameActionTypes.Mobilize;
        payload = Json(chosen);
        return true;
    }

    private bool TryArmyPhase(GameState state, out int playerId, out string command, out byte[] payload)
    {
        playerId = state.CurrentPlayerId ?? throw new InvalidOperationException("фаза армии без текущего игрока.");
        PlayerGameState player = Player(state, playerId);
        command = GameActionTypes.EndArmyPhase;
        payload = Array.Empty<byte>();

        int myArmy = ArmyStrength(state, player);
        Station? best = null;
        int bestScore = 0;

        foreach (int stationId in _map.GetArmyStationTargets(state, playerId))
        {
            Station target = Station(state, stationId);
            int score;
            if (target.OwnerPlayerId is null)
            {
                if (target.Type == StationType.Polis)
                {
                    int required = player.FactionId == "arbat" ? 6 : 7;
                    var i = playerId;
                    int owned = state.Stations.Count(s => s.Type == StationType.Polis && s.OwnerPlayerId == i);
                    score = myArmy >= required ? 100 + owned * 200 : 0;
                }
                else
                {
                    score = myArmy >= 6 ? 70 : myArmy >= 5 ? 45 : 0;
                }
            }
            else
            {
                PlayerGameState owner = Player(state, target.OwnerPlayerId.Value);
                int defense = ArmyStrength(state, owner);
                if (owner.Hero.CurrentStationId == target.StationId)
                    defense = Math.Max(defense, HeroStrength(owner));
                score = myArmy > defense ? 85 : myArmy == defense && player.FactionId == "reich" ? 75 : 0;
            }

            if (score > bestScore && CanPayPact(state, player, target))
            {
                bestScore = score;
                best = target;
            }
        }

        if (best is not null)
        {
            command = GameActionTypes.AttackStation;
            payload = Json(new
            {
                StationId = best.StationId,
                Mode = "army",
                Defense = "army",
                PaymentResource = RichestResource(player).ToString(),
                UseGrenade = false
            });
            return true;
        }

        foreach (ResourceType resource in new[] { ResourceType.Pigs, ResourceType.Ammo, ResourceType.Mushrooms }
                     .OrderBy(resource => Holding(player, resource)))
        {
            if (_supply.GetAvailable(state, resource) > 0)
            {
                command = GameActionTypes.GatherResource;
                payload = Text(resource.ToString());
                return true;
            }
        }
        return true;   // резерв пуст — пас армии
    }

    private bool TryHeroPhase(GameState state, out int playerId, out string command, out byte[] payload)
    {
        playerId = state.CurrentPlayerId ?? throw new InvalidOperationException("фаза героя без текущего игрока.");
        PlayerGameState player = Player(state, playerId);
        HeroState hero = player.Hero;
        command = GameActionTypes.EndHeroTurn;
        payload = Array.Empty<byte>();

        if (player.Hero.IsBuyingEquipment)
        {
            command = GameActionTypes.FinishEquipmentPurchase;
            return true;
        }
        if (player.Missions.PendingCardIds.Count > 0)
        {
            command = GameActionTypes.ChooseQuest;
            payload = Text(player.Missions.PendingCardIds
                .OrderBy(id => QuestPriority(_content.Missions.TryGetValue(id, out MissionCardDefinition? mission)
                    ? mission.BaseCardId : string.Empty))
                .First());
            return true;
        }
        if (hero.ActionUsed) return true;   // пас / завершение хода

        Station here = Station(state, hero.CurrentStationId);

        // Движение (один раз за ход).
        if (!hero.HasMoved)
        {
            if (hero.HeroId == "hunter" && hero.IsWounded)
            {
                Station? recovery = state.Stations.FirstOrDefault(s =>
                    s.IsInPlay && s.FactionId == player.FactionId && s.StationId != hero.CurrentStationId);
                if (recovery is not null)
                {
                    command = GameActionTypes.MoveHero;
                    payload = Json(new[] { recovery.StationId });
                    return true;
                }
            }

            if (!CanTradeHere(player, here))
            {
                Dictionary<int, List<int>> reachable = _map.GetHeroDestinations(state, playerId, EffectiveSpeed(player));
                List<int>? toHansa = _map.GetPathToNearestHansa(state, hero.CurrentStationId);
                if (toHansa is not null)
                {
                    for (int i = toHansa.Count - 1; i >= 0; i--)
                    {
                        if (!reachable.TryGetValue(toHansa[i], out List<int>? path)) continue;
                        command = GameActionTypes.MoveHero;
                        payload = Json(path.ToArray());
                        return true;
                    }
                }
            }
        }

        // Действие героя.
        if (CanTradeHere(player, here))
        {
            int pigSurcharge = state.ActiveLawId == "inflation" ? 1 : 0;
            bool canPayCard = player.Ammo >= 1 && player.Mushrooms >= 1 && player.Pigs >= pigSurcharge;

            if (!player.HasQuestThisRound && canPayCard &&
                state.MissionDeck.DrawPile.Count + state.MissionDeck.DiscardPile.Count > 0)
            {
                command = GameActionTypes.DrawQuests;
                return true;
            }
            if (canPayCard && state.EquipmentMarket.CardIds.Count > 0)
            {
                string card = state.EquipmentMarket.CardIds[0];
                string? discard = player.EquipmentCardIds.Count >= EquipmentLimit(state, player)
                    ? player.EquipmentCardIds[0]
                    : null;
                command = GameActionTypes.BuyEquipment;
                payload = Json(new { CardId = card, DiscardCardId = discard });
                return true;
            }
            if (TryPlanExchange(state, player, out ResourceType from, out ResourceType to, out int amount))
            {
                command = GameActionTypes.ExchangeResources;
                payload = Json(new { From = from.ToString(), To = to.ToString(), Amount = amount });
                return true;
            }
            if (hero.HeroId == "sasha")
            {
                command = GameActionTypes.SashaProduce;
                payload = Text(BestResource(state, player).ToString());
                return true;
            }
            return true;
        }

        if (here.OwnerPlayerId is int ownerId && ownerId != playerId)
        {
            PlayerGameState owner = Player(state, ownerId);
            if (HasEquipment(player, "explosive"))
            {
                command = GameActionTypes.UseExplosive;
                return true;
            }
            if (HeroStrength(player) > ArmyStrength(state, owner) && CanPayPact(state, player, here))
            {
                command = GameActionTypes.AttackStation;
                payload = Json(new
                {
                    StationId = here.StationId,
                    Mode = "hero",
                    Defense = "army",
                    PaymentResource = RichestResource(player).ToString(),
                    UseGrenade = false
                });
                return true;
            }
            return true;
        }

        if (here.OwnerPlayerId is null && here.Type is not StationType.Hansa and not StationType.Abandoned)
        {
            int defense = here.Type == StationType.Polis ? (player.FactionId == "arbat" ? 6 : 7) : 5;
            if (HeroStrength(player) >= defense)
            {
                command = GameActionTypes.AttackStation;
                payload = Json(new
                {
                    StationId = here.StationId,
                    Mode = "hero",
                    Defense = "army",
                    PaymentResource = RichestResource(player).ToString(),
                    UseGrenade = false
                });
                return true;
            }
            if (!player.Scout.IsAvailable)
            {
                command = GameActionTypes.Scout;
                return true;
            }
            return true;
        }

        var j = playerId;
        PlayerGameState? enemyHere = state.Players.FirstOrDefault(other =>
            other.PlayerId != j && other.Hero.CurrentStationId == here.StationId);
        if (enemyHere is not null && here.Type != StationType.Hansa &&
            !IsOwnFactionStation(enemyHere, here) &&
            HeroStrength(player) >= HeroStrength(enemyHere) && CanPayPact(state, player, here))
        {
            command = GameActionTypes.AttackHero;
            payload = Json(new { TargetPlayerId = enemyHere.PlayerId, PaymentResource = RichestResource(player).ToString() });
            return true;
        }
        return true;
    }

    // ───────────────────────── вспомогательное ─────────────────────────

    private static (int PlayerId, string Nickname, string Email, string FactionId, string HeroId, string HomeStationSourceId)[]
        BuildSetup(LoadedGameContent content, Random random)
    {
        string[] factions = ["arbat", "bandits", "bauman", "c1905", "redline", "reich"];
        string[] heroes = ["artyom", "khan", "melnik", "sasha", "anna", "hunter"];
        Shuffle(factions, random);
        Shuffle(heroes, random);

        return Enumerable.Range(0, 4).Select(i =>
        {
            FactionDefinition faction = content.Factions[factions[i]];
            int homeId = faction.HomeStationIds[random.Next(faction.HomeStationIds.Count)];
            string sourceId = content.Stations.First(s => s.StationId == homeId).SourceId;
            return (i + 1, $"Бот-{i + 1}", $"bot{i + 1}@metro.ru", factions[i], heroes[i], sourceId);
        }).ToArray();
    }

    private static void Shuffle<T>(IList<T> items, Random random)
    {
        for (int i = items.Count - 1; i > 0; i--)
        {
            int j = random.Next(i + 1);
            (items[i], items[j]) = (items[j], items[i]);
        }
    }

    private static GameState Clone(GameState state) => GameStateSerializer.Deserialize(GameStateSerializer.Serialize(state));
    private static byte[] Text(string value) => Encoding.UTF8.GetBytes(value);
    private static byte[] Json<T>(T value) => JsonSerializer.SerializeToUtf8Bytes(value);

    private static PlayerGameState Player(GameState state, int playerId) =>
        state.Players.First(p => p.PlayerId == playerId);

    private static Station Station(GameState state, int stationId) =>
        state.Stations.First(s => s.StationId == stationId);

    private static int[] TurnOrder(GameState state)
    {
        PlayerGameState[] ordered = state.Players.OrderBy(p => p.PlayerId).ToArray();
        int first = Array.FindIndex(ordered, p => p.PlayerId == state.FirstPlayerId);
        return Enumerable.Range(0, ordered.Length).Select(i => ordered[(first + i) % ordered.Length].PlayerId).ToArray();
    }

    private IReadOnlyDictionary<string, ThreatCardDefinition> ThreatCatalog(GameState state) =>
        state.CurrentStage == GameStage.First ? _content.FirstStageThreats : _content.SecondStageThreats;

    private ResourceType[] CellResources(GameState state) =>
        _content.Catalog.RoundTrack.Cycle.First(cell => cell.Index == state.RoundTrackIndex)
            .Resources.Select(GameContentLoader.ParseResource).Where(r => r.HasValue).Select(r => r!.Value)
            .Distinct().ToArray();

    private static bool HasTransfer(GameState state, Station station) =>
        state.Connections.Any(c => c.Type == StationConnectionType.Transition &&
                                   (c.FromStationId == station.StationId || c.ToStationId == station.StationId));

    private static int ThreatStrength(GameState state, Station station, ThreatCardDefinition threat)
    {
        int strength = threat.Strength;
        if (threat.BonusStrength.HasValue && threat.BonusIfStationHasTransfer == HasTransfer(state, station))
            strength = threat.BonusStrength.Value;
        if (state.ActiveLawId == "black_collusion") strength++;
        return strength;
    }

    private bool HasEquipment(PlayerGameState player, string baseCardId) =>
        player.EquipmentCardIds.Any(id => _content.Equipment.TryGetValue(id, out EquipmentCardDefinition? card) &&
                                          card.BaseCardId == baseCardId);

    private bool IsOwnFactionStation(PlayerGameState player, Station station) =>
        station.FactionId == player.FactionId ||
        HasEquipment(player, "draisine") && player.Hero.CurrentStationId == station.StationId;

    private bool CanTradeHere(PlayerGameState player, Station station) =>
        station.Type == StationType.Hansa || player.Hero.HeroId == "khan" && IsOwnFactionStation(player, station);

    private int ArmyStrength(GameState state, PlayerGameState player)
    {
        int strength = Math.Max(1, player.ArmyStrength + player.PendingArmyCombatModifier);
        Station heroStation = Station(state, player.Hero.CurrentStationId);
        return strength + (HasEquipment(player, "flag") && IsOwnFactionStation(player, heroStation) ? 1 : 0);
    }

    private int HeroStrength(PlayerGameState player)
    {
        int strength = Math.Max(0, player.Hero.Strength + player.PendingHeroCombatModifier);
        foreach (string id in player.EquipmentCardIds)
            if (_content.Equipment.TryGetValue(id, out EquipmentCardDefinition? card))
                strength += card.Strength;
        return Math.Max(0, strength);
    }

    private int EffectiveSpeed(PlayerGameState player)
    {
        int speed = player.Hero.Speed;
        foreach (string id in player.EquipmentCardIds)
            if (_content.Equipment.TryGetValue(id, out EquipmentCardDefinition? card))
                speed += card.Speed;
        return Math.Max(0, speed);
    }

    private static int EquipmentLimit(GameState state, PlayerGameState player) =>
        (state.CurrentStage == GameStage.First ? 2 : 3) + (player.Hero.HeroId == "melnik" ? 1 : 0);

    private static int Holding(PlayerGameState player, ResourceType resource) => resource switch
    {
        ResourceType.Pigs => player.Pigs,
        ResourceType.Mushrooms => player.Mushrooms,
        _ => player.Ammo
    };

    private static ResourceType RichestResource(PlayerGameState player) =>
        new[] { ResourceType.Pigs, ResourceType.Mushrooms, ResourceType.Ammo }
            .OrderByDescending(resource => Holding(player, resource)).First();

    private ResourceType BestResource(GameState state, PlayerGameState player, ResourceType[]? allowed = null)
    {
        IEnumerable<ResourceType> candidates = allowed is { Length: > 0 }
            ? allowed
            : new[] { ResourceType.Pigs, ResourceType.Mushrooms, ResourceType.Ammo };
        return candidates
            .Where(resource => _supply.GetAvailable(state, resource) > 0)
            .OrderBy(resource => Holding(player, resource))
            .FirstOrDefault(ResourceType.Pigs);
    }

    private bool CanPayPact(GameState state, PlayerGameState player, Station target) =>
        state.ActiveLawId != "non_aggression" || target.OwnerPlayerId is null ||
        target.OwnerPlayerId == player.PlayerId ||
        player.Pigs + player.Mushrooms + player.Ammo >= 1;

    private bool TryPlanExchange(GameState state, PlayerGameState player,
        out ResourceType from, out ResourceType to, out int amount)
    {
        ResourceType[] all = [ResourceType.Pigs, ResourceType.Mushrooms, ResourceType.Ammo];
        from = all.OrderByDescending(resource => Holding(player, resource)).First();
        to = all.OrderBy(resource => Holding(player, resource)).First();
        amount = 0;
        if (from == to || Holding(player, from) < 2) return false;
        int available = _supply.GetAvailable(state, to);
        if (available < 1) return false;
        amount = Math.Min(Holding(player, from) / 2, available);
        return amount > 0;
    }
    
    /// <summary>Бот берёт задание, которое его собственная стратегия способна выполнить.</summary>
    private static int QuestPriority(string baseCardId) => baseCardId switch
    {
        "expansion" => 0,      // бот постоянно захватывает нейтральные станции армией
        "best_defense" => 1,   // и чужие станции армией
        "new_order" => 2,
        "pig_trader" or "pig_master" => 3,
        "arms_dealer" or "arsenal_guard" => 4,
        "recon_in_force" => 5,
        "lone_wolf" => 6,
        _ => 7
    };
}