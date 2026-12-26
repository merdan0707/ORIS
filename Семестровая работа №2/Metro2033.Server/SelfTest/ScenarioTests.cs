using System.Text;
using System.Text.Json;
using Metro2033.Game.Data;
using Metro2033.Game.Enums;
using Metro2033.Game.Models;
using Metro2033.Game.Models.State;
using Metro2033.Game.Services;
using Metro2033.Game.Services.Decks;
using Metro2033.Game.Services.Gameplay;
using Metro2033.Protocol.Packets.Game;

namespace Metro2033.Server.SelfTest;

/// <summary>
/// Детерминированные сценарии на ветки правил, которые случайные боты почти не задевают.
/// Каждый сценарий строит состояние напрямую и проверяет исход.
/// </summary>
public static class ScenarioTests
{
    private static LoadedGameContent _content = null!;
    private static GameActionProcessor _processor = null!;

    public static int RunAll()
    {
        _content = new GameContentLoader().Load();
        _processor = new GameActionProcessor(_content);

        var cases = new (string Name, Func<GameState, string?> Check)[]
        {
            ("Победа по контролю всех 4 станций Полиса", PolisVictory),
            ("Красная линия побеждает при 9 очках", RedlineWinsAtNine),
            ("Одновременная победа: ближе к первому игроку", TieBreakClosestToFirst),
            ("Минимум 3 станции: бесплатный восстановительный захват", MinimumThreeStations),
            ("Герой против героя: передача снаряжения и ранение", HeroVsHeroTransfer),
            ("Герой защищает станцию и проигрывает: ранение + сброс", HeroDefendsStationAndLoses),
            ("СВД: просмотр верхней карты и отправка под низ", SvdPreviewBottom),
            ("Артём: выбор из двух карт угрозы", ArtyomChoosesThreat),
            ("Артём: отказ от просмотра", ArtyomSkip),
            ("Колонизация Полиса не засчитывает «Новый порядок»", ColonizationDoesNotCompleteNewOrder),
            ("Полис: выбор ресурса при двух символах деления", PolisResourceChoice),
            ("Запрет двух заданий с одинаковым условием у игрока", DuplicateMissionConditionBlocked),
            ("Свойство задания в окне W2 общей угрозы", MissionAbilityInThreatWindow),
            ("Разведка: карта применяется в следующем раунде", ScoutUsedNextRound),
            ("Обновление рынка — один раз за раунд на игрока", MarketRefreshOncePerRound),
            ("Мельник носит на одну карту больше", MelnikExtraSlot),
            ("Анна не тратит скорость на переходы", AnnaFreeTransitions),
            ("Хантер лечится перемещением и не пропускает ход", HunterRecoveryMove),
            ("Пакт о ненападении: без ресурса атака недоступна", PactBlocksAttackWithoutResource),
            ("Ограничение экспансии: захват стоит на 1 патрон дороже", ExpansionLimitCostsAmmo),
            ("Равенство голосов отклоняет закон", LawTieIsRejected),
            ("Конфедерация 1905: отказ от просмотра законов", ConfederationSkipsPeek),
        };

        int passed = 0, failed = 0;
        Console.WriteLine($"Сценариев: {cases.Length}");
        Console.WriteLine();
        foreach (var (name, check) in cases)
        {
            string? error;
            try { error = check(NewGame()); }
            catch (Exception exception) { error = $"{exception.GetType().Name}: {exception.Message}"; }

            if (error is null) { passed++; Console.WriteLine($"  ✔ {name}"); }
            else { failed++; Console.Error.WriteLine($"  ✘ {name}\n      {error}"); }
        }
        Console.WriteLine();
        Console.WriteLine($"Пройдено: {passed}, провалено: {failed}.");
        return failed == 0 ? 0 : 1;
    }

    // ───────────────────────── сценарии ─────────────────────────

    private static string? PolisVictory(GameState s)
    {
        foreach (Station polis in s.Stations.Where(x => x.Type == StationType.Polis))
            polis.OwnerPlayerId = 1;
        VictoryService.SynchronizePlayerScores(s);
        s.CurrentPhase = GamePhase.RoundEnd;
        s.RoundEndAdvanced = false;
        _processor.CompleteRoundIfReady(s);
        if (!s.IsFinished) return "партия не завершилась";
        return s.WinnerPlayerId == 1 ? null : $"победитель {s.WinnerPlayerId}, ожидался 1";
    }

    private static string? RedlineWinsAtNine(GameState s)
    {
        PlayerGameState red = s.Players.First(p => p.FactionId == "redline");
        foreach (Station extra in s.Stations
                     .Where(x => x.IsInPlay && x.OwnerPlayerId is null && x.Type == StationType.Regular).Take(6))
            extra.OwnerPlayerId = red.PlayerId;
        VictoryService.SynchronizePlayerScores(s);
        if (red.VictoryPoints != 9) return $"ОП={red.VictoryPoints}, ожидалось 9";
        s.CurrentPhase = GamePhase.RoundEnd;
        s.RoundEndAdvanced = false;
        _processor.CompleteRoundIfReady(s);
        return s.WinnerPlayerId == red.PlayerId ? null : $"победитель {s.WinnerPlayerId}, ожидался {red.PlayerId}";
    }

    private static string? TieBreakClosestToFirst(GameState s)
    {
        foreach (int playerId in new[] { 1, 3 })
        {
            PlayerGameState p = s.Players.First(x => x.PlayerId == playerId);
            int need = p.VictoryPointTarget - s.Stations.Count(x => x.OwnerPlayerId == playerId);
            foreach (Station extra in s.Stations
                         .Where(x => x.IsInPlay && x.OwnerPlayerId is null && x.Type == StationType.Regular).Take(need))
                extra.OwnerPlayerId = playerId;
        }
        VictoryService.SynchronizePlayerScores(s);
        s.FirstPlayerId = 3;
        s.CurrentPhase = GamePhase.RoundEnd;
        s.RoundEndAdvanced = false;
        _processor.CompleteRoundIfReady(s);
        return s.WinnerPlayerId == 3 ? null : $"победитель {s.WinnerPlayerId}, ожидался 3";
    }

    private static string? MinimumThreeStations(GameState s)
    {
        var control = new StationControlService();
        Station victim = s.Stations.First(x => x.OwnerPlayerId == 2);
        if (s.Stations.Count(x => x.OwnerPlayerId == 2) != 3) return "у игрока 2 не 3 станции на старте";
        control.TryLoseStation(s, 2, victim.StationId);
        int after = s.Stations.Count(x => x.OwnerPlayerId == 2);
        return after == 3 ? null : $"после потери осталось {after} станций, ожидалось 3";
    }

    private static string? HeroVsHeroTransfer(GameState s)
    {
        PlayerGameState attacker = s.Players.First(p => p.PlayerId == 1);
        PlayerGameState defender = s.Players.First(p => p.PlayerId == 2);
        Station arena = NeutralArena(s, defender.FactionId);
        attacker.Hero.CurrentStationId = arena.StationId;
        defender.Hero.CurrentStationId = arena.StationId;
        attacker.Hero.Strength = 9;
        defender.Hero.Strength = 1;
        string card = GiveEquipment(s, defender, "shotgun");
        EnterHeroTurn(s, attacker.PlayerId);

        if (!Act(s, attacker.PlayerId, GameActionTypes.AttackHero,
                Json(new { TargetPlayerId = defender.PlayerId, PaymentResource = "Ammo" }), out string msg))
            return $"атака героя отклонена: {msg}";
        if (!FinishBattle(s, out msg)) return $"бой не завершён: {msg}";
        if (!defender.Hero.IsWounded) return "проигравший герой не ранен";
        if (!attacker.EquipmentCardIds.Contains(card)) return "победитель не забрал снаряжение";
        return defender.EquipmentCardIds.Contains(card) ? "снаряжение осталось у побеждённого" : null;
    }

    private static string? HeroDefendsStationAndLoses(GameState s)
    {
        PlayerGameState attacker = s.Players.First(p => p.PlayerId == 1);
        PlayerGameState defender = s.Players.First(p => p.PlayerId == 2);
        Station target = s.Stations.First(x => x.OwnerPlayerId == defender.PlayerId);
        attacker.Hero.CurrentStationId = target.StationId;
        defender.Hero.CurrentStationId = target.StationId;
        attacker.Hero.Strength = 1;
        defender.Hero.Strength = 8;
        string card = GiveEquipment(s, attacker, "akm");
        EnterHeroTurn(s, attacker.PlayerId);

        if (!Act(s, attacker.PlayerId, GameActionTypes.AttackStation,
                Json(new { StationId = target.StationId, Mode = "hero", Defense = "hero", PaymentResource = "Ammo" }), out string msg))
            return $"атака отклонена: {msg}";
        if (s.PendingBattle is null) return "бой не создан";
        if (!Act(s, defender.PlayerId, GameActionTypes.ChooseBattleDefense, Text("hero"), out msg))
            return $"выбор защиты отклонён: {msg}";
        if (!FinishBattle(s, out msg)) return $"бой не завершён: {msg}";
        if (!attacker.Hero.IsWounded) return "атакующий герой не ранен";
        return attacker.EquipmentCardIds.Contains(card) ? "снаряжение атакующего не сброшено" : null;
    }

    private static string? SvdPreviewBottom(GameState s)
    {
        PlayerGameState p = s.Players.First(x => x.PlayerId == 1);
        p.EquipmentCardIds.Clear();
        GiveEquipment(s, p, "svd");
        Station target = NeutralArena(s, p.FactionId);
        p.Hero.CurrentStationId = target.StationId;
        EnterHeroTurn(s, p.PlayerId);
        string top = s.ThreatDeck.DrawPile[0];

        if (!Act(s, p.PlayerId, GameActionTypes.AttackStation,
                Json(new { StationId = target.StationId, Mode = "hero", Defense = "army", PaymentResource = "Ammo" }), out string msg))
            return $"атака отклонена: {msg}";
        if (s.PendingThreatChoice?.ChoiceKind != "svd") return "окно СВД не открылось";
        if (!Act(s, p.PlayerId, GameActionTypes.ResolveThreatChoice, Text("bottom"), out msg))
            return $"решение СВД отклонено: {msg}";
        return s.ThreatDeck.DrawPile[^1] == top ? null : "просмотренная карта не ушла под низ колоды";
    }

    private static string? ArtyomChoosesThreat(GameState s)
    {
        PlayerGameState p = s.Players.First(x => x.Hero.HeroId == "artyom");
        p.EquipmentCardIds.Clear();                 // стартовый бонус фракции мог дать СВД
        Station target = NeutralArena(s, p.FactionId);
        p.Hero.CurrentStationId = target.StationId;
        p.Hero.Strength = 20;
        EnterHeroTurn(s, p.PlayerId);
        string first = s.ThreatDeck.DrawPile[0], second = s.ThreatDeck.DrawPile[1];

        if (!Act(s, p.PlayerId, GameActionTypes.AttackStation,
                Json(new { StationId = target.StationId, Mode = "hero", Defense = "army", PaymentResource = "Ammo" }), out string msg))
            return $"атака отклонена: {msg}";
        if (s.PendingThreatChoice?.ChoiceKind != "artyom")
            return $"открылось окно «{s.PendingThreatChoice?.ChoiceKind ?? "нет"}», ожидалось artyom";
        if (s.PendingThreatChoice.CandidateCardIds.Count != 2) return "показано не две карты";
        if (!Act(s, p.PlayerId, GameActionTypes.ResolveThreatChoice, Text(second), out msg))
            return $"выбор карты отклонён: {msg}";
        if (s.ThreatDeck.DrawPile.Contains(second)) return "выбранная карта осталась в колоде";
        return s.ThreatDeck.DrawPile.Contains(first) ? null : "вторая карта не вернулась в колоду";
    }

    private static string? ArtyomSkip(GameState s)
    {
        PlayerGameState p = s.Players.First(x => x.Hero.HeroId == "artyom");
        p.EquipmentCardIds.Clear();
        Station target = NeutralArena(s, p.FactionId);
        p.Hero.CurrentStationId = target.StationId;
        p.Hero.Strength = 20;
        EnterHeroTurn(s, p.PlayerId);

        if (!Act(s, p.PlayerId, GameActionTypes.AttackStation,
                Json(new { StationId = target.StationId, Mode = "hero", Defense = "army", PaymentResource = "Ammo" }), out string msg))
            return $"атака отклонена: {msg}";
        if (s.PendingThreatChoice?.ChoiceKind != "artyom") return "окно Артёма не открылось";
        return Act(s, p.PlayerId, GameActionTypes.ResolveThreatChoice, Text("skip"), out msg)
            ? null
            : $"отказ отклонён: {msg}";
    }

    private static string? ColonizationDoesNotCompleteNewOrder(GameState s)
    {
        PlayerGameState p = s.Players.First(x => x.PlayerId == 1);
        GiveMission(s, p, "new_order");
        p.Pigs = 5; p.Mushrooms = 5; p.Ammo = 5;
        Station polis = s.Stations.First(x => x.Type == StationType.Polis && x.OwnerPlayerId is null);
        s.CurrentPhase = GamePhase.Events;
        s.ActiveLawId = "colonization";
        s.PendingColonizationPlayerIds = new List<int> { p.PlayerId };
        s.CurrentPlayerId = p.PlayerId;

        if (!Act(s, p.PlayerId, GameActionTypes.Colonize, Json(polis.StationId), out string msg))
            return $"колонизация отклонена: {msg}";
        if (polis.OwnerPlayerId != p.PlayerId) return "станция не захвачена";
        return p.Missions.CompletedMissionCardIds.Count == 0
            ? null
            : "«Новый порядок» засчитан колонизацией, хотя нужен захват после атаки";
    }

    private static string? PolisResourceChoice(GameState s)
    {
        PlayerGameState p = s.Players.First(x => x.PlayerId == 1);
        Station polis = s.Stations.First(x => x.Type == StationType.Polis);
        polis.OwnerPlayerId = p.PlayerId;
        s.RoundTrackIndex = 1;
        s.CurrentPhase = GamePhase.Events;
        s.CurrentPlayerId = p.PlayerId;
        s.PendingPolisStationIds = new List<int> { polis.StationId };
        s.PolisProductionChoices.Clear();

        if (!Act(s, p.PlayerId, GameActionTypes.ChoosePolisResource,
                Json(new { StationId = polis.StationId, Resource = "Mushrooms" }), out string msg))
            return $"выбор ресурса отклонён: {msg}";
        return s.PendingPolisStationIds.Count == 0 ? null : "выбор Полиса не завершён";
    }

    private static string? DuplicateMissionConditionBlocked(GameState s)
    {
        PlayerGameState p = s.Players.First(x => x.PlayerId == 1);
        string first = GiveMission(s, p, "pig_master");
        string second = GiveMission(s, p, "pig_trader");
        var missions = new MissionService(new MissionDeckService());
        p.Pigs = 5;
        if (!missions.TryCompleteMission(s, p.PlayerId, first, _content.Missions, true))
            return "первое задание не выполнено";
        return missions.TryCompleteMission(s, p.PlayerId, second, _content.Missions, true)
            ? "второе задание с тем же условием выполнено — запрет не сработал"
            : null;
    }

    private static string? MissionAbilityInThreatWindow(GameState s)
    {
        PlayerGameState p = s.Players.First(x => x.PlayerId == 1);
        string card = GiveMission(s, p, "expansion");
        s.CurrentPhase = GamePhase.Events;
        s.IsRoundThreatPending = true;
        s.PendingThreatCardId = s.ThreatDeck.DrawPile[0];
        s.ThreatTargetPlayerIds = s.Players.OrderBy(x => x.PlayerId).Select(x => x.PlayerId).ToList();
        s.ThreatDefenseSelections.Clear();
        foreach (PlayerGameState player in s.Players)
        {
            Station station = s.Stations.First(x => x.OwnerPlayerId == player.PlayerId);
            s.ThreatDefenseSelections[player.PlayerId] = new ThreatDefenseSelection
            {
                PlayerId = player.PlayerId,
                StationId = station.StationId,
                DefenseMode = "army"
            };
        }
        s.ThreatModifierChooserPlayerId = p.PlayerId;
        s.CurrentPlayerId = p.PlayerId;

        if (!Act(s, p.PlayerId, GameActionTypes.UseMissionAbility,
                Json(new { CardId = card, TargetPlayerId = p.PlayerId }), out string msg))
            return $"свойство в окне W2 отклонено: {msg}";
        int modifier = s.ThreatDefenseSelections[p.PlayerId].CombatStrengthModifier;
        return modifier == 1 ? null : $"модификатор = {modifier}, ожидался 1";
    }

    private static string? ScoutUsedNextRound(GameState s)
    {
        PlayerGameState p = s.Players.First(x => x.PlayerId == 1);
        p.EquipmentCardIds.Clear();
        Station neutral = NeutralArena(s, p.FactionId);
        p.Hero.CurrentStationId = neutral.StationId;
        EnterHeroTurn(s, p.PlayerId);
        string top = s.ThreatDeck.DrawPile[0];

        if (!Act(s, p.PlayerId, GameActionTypes.Scout, Array.Empty<byte>(), out string msg))
            return $"разведка отклонена: {msg}";
        if (p.Scout.ThreatCardId != top) return "разведана не верхняя карта";

        s.RoundNumber++;
        Station target = s.Stations.First(x => x.IsInPlay && x.OwnerPlayerId is null &&
                                              x.Type == StationType.Regular && !x.IsHomeStation &&
                                              x.StationId != neutral.StationId);
        p.Hero.CurrentStationId = target.StationId;
        p.Hero.Strength = 20;
        EnterHeroTurn(s, p.PlayerId);
        s.ThreatDeck.DrawPile.Insert(0, s.ThreatDeck.DrawPile[^1]);

        Act(s, p.PlayerId, GameActionTypes.AttackStation,
            Json(new { StationId = target.StationId, Mode = "hero", Defense = "army", PaymentResource = "Ammo" }), out _);
        if (p.Scout.IsAvailable) return "разведанная карта не израсходована";
        return s.ThreatDeck.DiscardPile.Contains(top) ? null : "в бою сыграла не разведанная карта";
    }

    private static string? MarketRefreshOncePerRound(GameState s)
    {
        PlayerGameState p = s.Players.First(x => x.PlayerId == 1);
        Station hansa = s.Stations.First(x => x.Type == StationType.Hansa && x.IsInPlay);
        p.Hero.CurrentStationId = hansa.StationId;
        p.Ammo = 5;
        EnterHeroTurn(s, p.PlayerId);
        if (!Act(s, p.PlayerId, GameActionTypes.RefreshMarket, Array.Empty<byte>(), out string msg))
            return $"первое обновление отклонено: {msg}";
        return Act(s, p.PlayerId, GameActionTypes.RefreshMarket, Array.Empty<byte>(), out _)
            ? "повторное обновление в том же раунде разрешено"
            : null;
    }

    private static string? MelnikExtraSlot(GameState s)
    {
        PlayerGameState melnik = s.Players.First(x => x.Hero.HeroId == "melnik");
        melnik.EquipmentCardIds.Clear();
        var equipment = new HeroEquipmentService();
        foreach (string baseId in new[] { "akm", "shotgun", "geiger" })
        {
            string id = _content.Equipment.Values.First(c => c.BaseCardId == baseId).CardId;
            if (!equipment.TryAddEquipment(s, melnik, id)) return $"третья карта не принята ({baseId})";
        }
        string fourth = _content.Equipment.Values.First(c => c.BaseCardId == "flag").CardId;
        return equipment.TryAddEquipment(s, melnik, fourth)
            ? "четвёртая карта принята на первом этапе — лимит не соблюдён"
            : null;
    }

    private static string? AnnaFreeTransitions(GameState s)
    {
        PlayerGameState anna = s.Players.First(x => x.Hero.HeroId == "anna");
        Station start = s.Stations.First(x => x.SourceId == "kievskaya_purple");
        Station middle = s.Stations.First(x => x.SourceId == "kievskaya_blue");
        Station end = s.Stations.First(x => x.SourceId == "hansa_kievskaya");
        foreach (Station st in new[] { start, middle, end }) st.IsInPlay = true;
        anna.Hero.CurrentStationId = start.StationId;
        anna.Hero.Speed = 1;
        EnterHeroTurn(s, anna.PlayerId);

        var movement = new HeroMovementService(new MapService());
        return movement.TryMoveHero(s, anna.PlayerId, new[] { middle.StationId, end.StationId })
            ? null
            : "Анна не прошла два перехода за 1 скорость";
    }

    private static string? HunterRecoveryMove(GameState s)
    {
        PlayerGameState hunter = s.Players.First(x => x.Hero.HeroId == "hunter");
        Station home = s.Stations.First(x => x.IsHomeStation && x.FactionId == hunter.FactionId);
        Station other = s.Stations.First(x => x.IsHomeStation && x.FactionId == hunter.FactionId &&
                                             x.StationId != home.StationId);
        hunter.Hero.CurrentStationId = home.StationId;
        hunter.Hero.IsWounded = true;
        EnterHeroTurn(s, hunter.PlayerId);
        if (hunter.Hero.ActionUsed) return "Хантер ошибочно пропускает ход";
        if (!Act(s, hunter.PlayerId, GameActionTypes.MoveHero, Json(new[] { other.StationId }), out string msg))
            return $"восстановительное перемещение отклонено: {msg}";
        return hunter.Hero.IsWounded ? "Хантер остался раненым" : null;
    }

    private static string? PactBlocksAttackWithoutResource(GameState s)
    {
        PlayerGameState attacker = s.Players.First(x => x.PlayerId == 1);
        PlayerGameState defender = s.Players.First(x => x.PlayerId == 2);
        Station target = s.Stations.First(x => x.OwnerPlayerId == defender.PlayerId);
        attacker.Hero.CurrentStationId = target.StationId;
        attacker.Pigs = 0; attacker.Mushrooms = 0; attacker.Ammo = 0;
        s.ActiveLawId = "non_aggression";
        EnterHeroTurn(s, attacker.PlayerId);

        return Act(s, attacker.PlayerId, GameActionTypes.AttackStation,
            Json(new { StationId = target.StationId, Mode = "hero", Defense = "army", PaymentResource = "Ammo" }), out _)
            ? "атака разрешена без оплаты пакта"
            : null;
    }

    private static string? ExpansionLimitCostsAmmo(GameState s)
    {
        PlayerGameState p = s.Players.First(x => x.PlayerId == 1);
        Station target = NeutralArena(s, p.FactionId);
        s.ActiveLawId = "expansion_limit";
        p.Pigs = 3; p.Mushrooms = 3; p.Ammo = 0;
        s.PendingStationCapture = new PendingStationCaptureState
        {
            AttackerPlayerId = p.PlayerId,
            TargetStationId = target.StationId,
            AttackMode = "army",
            WasNeutral = true
        };
        s.CurrentPhase = GamePhase.ArmyActions;
        s.CurrentPlayerId = p.PlayerId;

        if (Act(s, p.PlayerId, GameActionTypes.CaptureStation, Array.Empty<byte>(), out _))
            return "захват разрешён без патрона при «Ограничении экспансии»";
        p.Ammo = 1;
        if (!Act(s, p.PlayerId, GameActionTypes.CaptureStation, Array.Empty<byte>(), out string msg))
            return $"захват с патроном отклонён: {msg}";
        return p.Ammo == 0 ? null : "патрон не списан";
    }

    private static string? LawTieIsRejected(GameState s)
    {
        // Конфедерация 1905 (игрок 2) имеет +3 голоса. Выравниваем вес игрока 3
        // тремя дополнительными станциями: веса 3, 6, 6, 3 → 9 против 9.
        PlayerGameState third = s.Players.First(x => x.PlayerId == 3);
        foreach (Station extra in s.Stations
                     .Where(x => x.IsInPlay && x.OwnerPlayerId is null && x.Type == StationType.Regular).Take(3))
            extra.OwnerPlayerId = third.PlayerId;
        VictoryService.SynchronizePlayerScores(s);

        s.CurrentPhase = GamePhase.Events;
        s.PendingLawId = "inflation";
        s.ActiveLawId = null;
        s.LawVotes.Clear();
        s.FirstPlayerId = 1;

        foreach (PlayerGameState p in s.Players.OrderBy(x => x.PlayerId))
        {
            s.CurrentPlayerId = p.PlayerId;
            bool yes = p.PlayerId is 1 or 3;
            if (!Act(s, p.PlayerId, GameActionTypes.VoteLaw, Json(yes), out string msg))
                return $"голос игрока {p.PlayerId} отклонён: {msg}";
        }
        return s.ActiveLawId is null ? null : $"закон принят при равенстве голосов ({s.ActiveLawId})";
    }

    private static string? ConfederationSkipsPeek(GameState s)
    {
        PlayerGameState c1905 = s.Players.First(x => x.FactionId == "c1905");
        s.CurrentPhase = GamePhase.Events;
        s.PendingLawCardIds = s.LawDrawPile.Take(2).ToList();
        s.LawDrawPile.RemoveRange(0, 2);
        s.PendingLawChooserPlayerId = c1905.PlayerId;
        s.CurrentPlayerId = c1905.PlayerId;
        string expectedTop = s.PendingLawCardIds[0];

        if (!Act(s, c1905.PlayerId, GameActionTypes.ChooseLawCard, Text("skip"), out string msg))
            return $"отказ от просмотра отклонён: {msg}";
        return s.PendingLawId == expectedTop ? null : "после отказа вскрыта не верхняя карта";
    }

    // ───────────────────────── вспомогательное ─────────────────────────

    private static GameState NewGame()
    {
        string[] factions = ["redline", "c1905", "bauman", "reich"];
        string[] heroes = ["hunter", "anna", "artyom", "melnik"];
        var setup = Enumerable.Range(0, 4).Select(i => (
            PlayerId: i + 1,
            Nickname: $"Игрок{i + 1}",
            Email: $"p{i + 1}@metro.ru",
            FactionId: factions[i],
            HeroId: heroes[i],
            HomeStationSourceId: string.Empty)).ToArray();
        GameState state = new GameInitializer(_content, new Random(7)).Create(1, setup);
        foreach (PlayerGameState p in state.Players) { p.Pigs = 3; p.Mushrooms = 3; p.Ammo = 3; }
        return state;
    }

    /// <summary>Нейтральная станция в игре, не домашняя и не территории указанной фракции.</summary>
    private static Station NeutralArena(GameState s, string avoidFactionId) =>
        s.Stations.First(x => x.IsInPlay && x.OwnerPlayerId is null &&
                              x.Type == StationType.Regular && !x.IsHomeStation &&
                              x.FactionId != avoidFactionId);

    private static void EnterHeroTurn(GameState s, int playerId)
    {
        s.CurrentPhase = GamePhase.HeroActions;
        s.CurrentPlayerId = playerId;
        s.PendingBattle = null;
        s.PendingStationCapture = null;
        s.PendingThreatChoice = null;
        s.PendingThreatRewards.Clear();
        s.IsRoundThreatPending = false;
        PlayerGameState p = s.Players.First(x => x.PlayerId == playerId);
        p.Hero.ActionUsed = false;
        p.Hero.HasMoved = false;
        p.Hero.IsBuyingEquipment = false;
        p.Hero.IsSkippingHeroActions = false;
        p.MarketRefreshedThisRound = false;
    }

    private static string GiveEquipment(GameState s, PlayerGameState p, string baseCardId)
    {
        string id = _content.Equipment.Values
            .First(c => c.BaseCardId == baseCardId && !p.EquipmentCardIds.Contains(c.CardId)).CardId;
        p.EquipmentCardIds.Add(id);
        s.EquipmentDeck.DrawPile.Remove(id);
        return id;
    }

    private static string GiveMission(GameState s, PlayerGameState p, string baseCardId)
    {
        string id = _content.Missions.Values
            .First(c => c.BaseCardId == baseCardId &&
                        !p.Missions.ActiveMissionCardIds.Contains(c.CardId) &&
                        !p.Missions.CompletedMissionCardIds.Contains(c.CardId)).CardId;
        p.Missions.ActiveMissionCardIds.Add(id);
        s.MissionDeck.DrawPile.Remove(id);
        return id;
    }

    private static bool FinishBattle(GameState s, out string message)
    {
        message = string.Empty;
        for (int guard = 0; guard < 24 && s.PendingBattle is { } battle; guard++)
        {
            if (battle.DefenderMustChooseMode)
            {
                if (!Act(s, battle.DefenderPlayerId, GameActionTypes.ChooseBattleDefense, Text("army"), out message)) return false;
                continue;
            }
            if (battle.CombatModifierChooserPlayerId is int chooser)
            {
                if (!Act(s, chooser, GameActionTypes.ResolveCombatModifierWindow, Text("pass"), out message)) return false;
                continue;
            }
            if (battle.PendingEquipmentChoiceKind is not null)
            {
                int who = battle.PendingEquipmentChooserPlayerId!.Value;
                PlayerGameState owner = s.Players.First(x => x.PlayerId == battle.PendingEquipmentOwnerPlayerId!.Value);
                if (owner.EquipmentCardIds.Count == 0)
                {
                    if (!Act(s, who, GameActionTypes.SkipBattleEquipment, Array.Empty<byte>(), out message)) return false;
                }
                else if (!Act(s, who, GameActionTypes.ChooseBattleEquipment, Text(owner.EquipmentCardIds[0]), out message)) return false;
                continue;
            }
            bool attackerTurn = battle.Deal.AttackerSelectedCardId is null;
            int player = attackerTurn ? battle.AttackerPlayerId : battle.DefenderPlayerId;
            List<BattleCard> hand = attackerTurn ? battle.Deal.AttackerHand : battle.Deal.DefenderHand;
            if (hand.Count == 0) { message = "пустая рука боевого участника"; return false; }
            if (!Act(s, player, GameActionTypes.SelectBattleCard, Text(hand[0].CardId), out message)) return false;
        }
        return s.PendingBattle is null || s.PendingStationCapture is not null;
    }

    private static bool Act(GameState s, int playerId, string command, byte[] payload, out string message) =>
        _processor.TryProcess(s, playerId, command, payload, out message);

    private static byte[] Text(string value) => Encoding.UTF8.GetBytes(value);
    private static byte[] Json<T>(T value) => JsonSerializer.SerializeToUtf8Bytes(value);
}