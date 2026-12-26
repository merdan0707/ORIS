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
    private void ResolveRoundThreat(GameState state)
    {
        if (state.ThreatDeck.DrawPile.Count == 0 && state.ThreatDeck.DiscardPile.Count == 0)
        {
            state.LastEventMessage = "Колода угроз и сброс пусты: событие угрозы пропущено.";
            return;
        }
        state.PendingThreatCardId = null;
        state.IsRoundThreatPending = true;
        state.ThreatDefenseSelections.Clear();
        state.ThreatTargetPlayerIds = GetPlayersInTurnOrder(state).ToList();
        state.CurrentPlayerId = state.ThreatTargetPlayerIds.FirstOrDefault();
        state.LastEventMessage = "Угроза из туннелей: игроки по очереди объявляют станцию и способ защиты.";
    }

    private bool TryChooseThreatDefense(GameState state, PlayerGameState player, byte[] payload, out string message)
    {
        if (state.CurrentPhase != GamePhase.Events || !state.IsRoundThreatPending ||
            state.ThreatDefenseSelections.ContainsKey(player.PlayerId))
            return Fail("Сейчас нельзя объявить защиту от угрозы.", out message);

        int[] expectedOrder = GetPlayersInTurnOrder(state).ToArray();
        if (!state.ThreatTargetPlayerIds.SequenceEqual(expectedOrder))
            return Fail("Очередь общей угрозы повреждена.", out message);

        int expectedPlayerId = state.ThreatTargetPlayerIds.FirstOrDefault(id => !state.ThreatDefenseSelections.ContainsKey(id));
        if (expectedPlayerId == 0 || expectedPlayerId != player.PlayerId || state.CurrentPlayerId != player.PlayerId)
            return Fail("Объявления защиты выполняются последовательно, начиная с первого игрока.", out message);

        ThreatDefenseRequest request = JsonSerializer.Deserialize<ThreatDefenseRequest>(payload) ?? new();
        Station? station = state.Stations.FirstOrDefault(x =>
            x.StationId == request.StationId && x.OwnerPlayerId == player.PlayerId && x.IsInPlay);
        if (station is null) return Fail("Выберите станцию, которой вы владеете.", out message);

        string mode = (request.DefenseMode ?? string.Empty).Trim().ToLowerInvariant();
        if (mode is not "army" and not "hero") return Fail("Способ защиты: army или hero.", out message);
        if (mode == "hero" && player.Hero.CurrentStationId != station.StationId)
            return Fail("Героем можно защищать только станцию, на которой он стоит.", out message);

        state.ThreatDefenseSelections[player.PlayerId] = new ThreatDefenseSelection
        {
            PlayerId = player.PlayerId,
            StationId = station.StationId,
            DefenseMode = mode
        };

        int nextPlayerId = state.ThreatTargetPlayerIds.FirstOrDefault(id => !state.ThreatDefenseSelections.ContainsKey(id));
        if (nextPlayerId != 0)
        {
            state.CurrentPlayerId = nextPlayerId;
            message = "Защита объявлена. Ожидается следующий игрок.";
            return true;
        }

        BeginThreatModifierWindows(state);
        message = "Все игроки объявили защиту. Открыта карта угрозы и окно W2.";
        return true;
    }

    private void BeginThreatModifierWindows(GameState state)
    {
        IReadOnlyDictionary<string, ThreatCardDefinition> catalog = state.CurrentStage == GameStage.First
            ? _content.FirstStageThreats : _content.SecondStageThreats;

        if (!_threatDeck.TryDrawTop(state.ThreatDeck, out string? cardId) || cardId is null || !catalog.ContainsKey(cardId))
        {
            state.IsRoundThreatPending = false;
            state.PendingThreatCardId = null;
            state.ThreatModifierChooserPlayerId = null;
            state.ThreatTargetPlayerIds.Clear();
            state.ThreatDefenseSelections.Clear();
            state.LastEventMessage = "Колода угроз пуста: событие угрозы пропущено.";
            ContinueRoundEvents(state);
            return;
        }

        state.PendingThreatCardId = cardId;
        int first = state.ThreatTargetPlayerIds.FirstOrDefault();
        state.ThreatModifierChooserPlayerId = first == 0 ? null : first;
        if (state.ThreatModifierChooserPlayerId is int chooser)
        {
            state.CurrentPlayerId = chooser;
            state.LastEventMessage = $"Открыта угроза «{catalog[cardId].Name}». Игроки по очереди объявляют модификаторы W2.";
        }
        else
        {
            ResolvePendingRoundThreat(state);
        }
    }

    private bool TryResolveThreatModifierWindow(GameState state, PlayerGameState player, byte[] payload, out string message)
    {
        if (state.CurrentPhase != GamePhase.Events || !state.IsRoundThreatPending ||
            state.PendingThreatCardId is null || state.ThreatModifierChooserPlayerId != player.PlayerId ||
            state.CurrentPlayerId != player.PlayerId ||
            !state.ThreatDefenseSelections.TryGetValue(player.PlayerId, out ThreatDefenseSelection? selection) ||
            selection.ModifierWindowCompleted)
            return Fail("Сейчас не ваше окно W2 против общей угрозы.", out message);

        string choice = Encoding.UTF8.GetString(payload);
        if (choice == "grenade")
        {
            if (!TryConsumeGrenade(state, player))
                return Fail("У вас нет доступной карты «Граната».", out message);
            selection.CombatStrengthModifier = checked(selection.CombatStrengthModifier + 3);
            message = "Граната применена: +3 к силе вашей защиты. Окно W2 остаётся открытым.";
            return true;
        }
        if (choice != "pass") return Fail("Неизвестный выбор окна модификаторов угрозы.", out message);

        selection.ModifierWindowCompleted = true;
        int nextPlayerId = state.ThreatTargetPlayerIds.FirstOrDefault(id =>
            state.ThreatDefenseSelections.TryGetValue(id, out ThreatDefenseSelection? item) && !item.ModifierWindowCompleted);
        state.ThreatModifierChooserPlayerId = nextPlayerId == 0 ? null : nextPlayerId;

        if (state.ThreatModifierChooserPlayerId is int next)
        {
            state.CurrentPlayerId = next;
            message = "Окно W2 завершено. Теперь ход следующего игрока.";
        }
        else
        {
            ResolvePendingRoundThreat(state);
            message = "Все окна W2 завершены; общая угроза разрешена.";
        }
        return true;
    }

    private void ResolvePendingRoundThreat(GameState state)
    {
        if (!state.IsRoundThreatPending) return;

        int[] expected = GetPlayersInTurnOrder(state).ToArray();
        if (!state.ThreatTargetPlayerIds.SequenceEqual(expected) ||
            expected.Any(id => !state.ThreatDefenseSelections.ContainsKey(id)))
        {
            state.LastEventMessage = "Нельзя разрешить угрозу: объявления защиты не соответствуют очереди игроков.";
            return;
        }

        IReadOnlyDictionary<string, ThreatCardDefinition> catalog = state.CurrentStage == GameStage.First
            ? _content.FirstStageThreats : _content.SecondStageThreats;
        if (state.PendingThreatCardId is null ||
            !catalog.TryGetValue(state.PendingThreatCardId, out ThreatCardDefinition? threat))
        {
            state.LastEventMessage = "Нельзя разрешить угрозу: карта события не найдена.";
            return;
        }
        if (expected.Any(id => !state.ThreatDefenseSelections[id].ModifierWindowCompleted))
        {
            state.LastEventMessage = "Нельзя разрешить угрозу: не все игроки завершили окно W2.";
            return;
        }

        string cardId = state.PendingThreatCardId!;
        var combat = new CombatService();
        var report = new List<string>();

        foreach (int playerId in expected)
        {
            ThreatDefenseSelection selection = state.ThreatDefenseSelections[playerId];
            PlayerGameState defender = state.Players.First(x => x.PlayerId == playerId);
            Station? station = state.Stations.FirstOrDefault(x =>
                x.StationId == selection.StationId && x.OwnerPlayerId == playerId);
            if (station is null) continue;

            bool heroDefense = selection.DefenseMode == "hero";
            int defenseStrength = (heroDefense ? GetHeroStrength(defender, threat.Type) : GetArmyStrength(state, defender))
                                  + selection.CombatStrengthModifier;
            int threatStrength = GetThreatStrength(state, station, threat);
            bool winsTie = defender.FactionId == "bandits" && !heroDefense ||
                           defender.FactionId == "bauman" && heroDefense;

            CombatResult result = combat.Resolve(
                heroDefense ? CombatType.HeroVsThreat : CombatType.ArmyVsThreat,
                defenseStrength, threatStrength, attackerWinsOnDraw: winsTie);

            if (result.Outcome == CombatOutcome.AttackerWins)
            {
                ApplyThreatReward(state, defender, threat);
                report.Add($"{defender.Nickname}: отбил угрозу");
            }
            else if (result.Outcome == CombatOutcome.DefenderWins)
            {
                _stationControl.TryLoseStation(state, defender.PlayerId, station.StationId);
                report.Add($"{defender.Nickname}: потерял {station.Name}");
            }
            else
            {
                report.Add($"{defender.Nickname}: ничья");
            }

            ClearMissionCombatModifier(defender, selection.DefenseMode);
        }

        state.ThreatDeck.DiscardPile.Insert(0, cardId);
        state.PendingThreatCardId = null;
        state.ThreatModifierChooserPlayerId = null;
        state.IsRoundThreatPending = false;
        state.ThreatTargetPlayerIds.Clear();
        state.ThreatDefenseSelections.Clear();
        state.LastEventMessage = $"Угроза «{threat.Name}»: {string.Join("; ", report)}.";

        if (state.PendingThreatRewards.Count > 0)
        {
            state.PendingThreatRewardContinuation = "round-event";
            state.PendingThreatRewardResumePlayerId = null;
            state.PendingThreatRewardResumePhase = null;
            state.CurrentPlayerId = state.PendingThreatRewards[0].PlayerId;
            return;
        }
        ContinueRoundEvents(state);
    }
    
    private void ApplyThreatReward(GameState state, PlayerGameState player, ThreatCardDefinition threat)
    {
        using JsonDocument document = JsonDocument.Parse(threat.RewardDescription);
        JsonElement reward = document.RootElement;
        string type = reward.GetProperty("type").GetString() ?? string.Empty;
        int amount = reward.TryGetProperty("amount", out JsonElement value) ? value.GetInt32() : 1;

        switch (type)
        {
            case "gain_resource":
            case "opponent_loses_resource":
            case "free_equipment_or_quest":
            case "opponent_loses_station":
                state.PendingThreatRewards.Add(new PendingThreatRewardState
                {
                    PlayerId = player.PlayerId,
                    RewardType = type,
                    Amount = amount
                });
                break;
            case "army_plus_1_free":
                player.ArmyStrength = Math.Min(8, player.ArmyStrength + amount);
                break;
        }
    }

    private bool TryChooseThreatReward(GameState state, PlayerGameState player, byte[] payload, out string message)
    {
        PendingThreatRewardState? pending = state.PendingThreatRewards.FirstOrDefault();
        if (pending is null || pending.PlayerId != player.PlayerId || state.CurrentPlayerId != player.PlayerId)
            return Fail("Сейчас вы не выбираете награду за угрозу.", out message);

        ThreatRewardRequest request = JsonSerializer.Deserialize<ThreatRewardRequest>(payload) ?? new();
        switch (pending.RewardType)
        {
            case "gain_resource":
            {
                if (!Enum.TryParse(request.Resource, true, out ResourceType resource) || !Enum.IsDefined(resource))
                    return Fail("Выберите корректный ресурс.", out message);
                int received = ChangeResource(state, player, resource, pending.Amount);
                if (received > 0) TryCompleteResourceMissions(state, player);
                message = received == pending.Amount
                    ? $"Получено ресурсов: {received}."
                    : received > 0
                        ? $"Резерв исчерпан: получено {received} из {pending.Amount}."
                        : "В резерве нет жетонов выбранного ресурса.";
                break;
            }
            case "opponent_loses_resource":
            {
                PlayerGameState? opponent = state.Players.FirstOrDefault(x =>
                    x.PlayerId == request.OpponentPlayerId && x.PlayerId != player.PlayerId);
                if (opponent is null || !Enum.TryParse(request.Resource, true, out ResourceType lost) || !Enum.IsDefined(lost))
                    return Fail("Выберите соперника и ресурс для потери.", out message);
                int loss = Math.Min(pending.Amount, GetResource(opponent, lost));
                ChangeResource(state, opponent, lost, -loss);
                message = loss == 0 ? "У соперника нет этого ресурса." : $"Соперник потерял {loss} ресурса.";
                break;
            }
            case "free_equipment_or_quest":
                if (request.Choice == "equipment")
                {
                    if (!state.EquipmentMarket.CardIds.Contains(request.CardId))
                        return Fail("Выберите карту из текущего рынка снаряжения.", out message);
                    if (!_heroEquipment.TryAddEquipment(state, player, request.CardId, request.DiscardCardId))
                        return Fail("Не удалось получить карту: проверьте лимит и карту для сброса.", out message);
                    state.EquipmentMarket.CardIds.Remove(request.CardId);
                    _market.TryRefillMarket(state);
                    message = "Бесплатное снаряжение получено с рынка.";
                }
                else if (request.Choice == "quest")
                {
                    if (!_missionDeck.TryDrawCards(state.MissionDeck, 1, out List<string> quests) || quests.Count == 0)
                        return Fail("Колода заданий пуста.", out message);
                    player.Missions.ActiveMissionCardIds.AddRange(quests);
                    message = "Получено бесплатное задание.";
                }
                else return Fail("Выберите бесплатное снаряжение или задание.", out message);
                break;
            case "opponent_loses_station":
            {
                Station? station = state.Stations.FirstOrDefault(x =>
                    x.StationId == request.StationId && x.IsInPlay && x.OwnerPlayerId.HasValue &&
                    x.OwnerPlayerId != player.PlayerId && x.Type is not StationType.Hansa and not StationType.Abandoned);
                PlayerGameState? opponent = station is null
                    ? null : state.Players.FirstOrDefault(x => x.PlayerId == station.OwnerPlayerId);
                if (opponent is null || station is null)
                    return Fail("Выберите станцию другого игрока.", out message);
                _stationControl.TryLoseStation(state, opponent.PlayerId, station.StationId);
                message = $"Соперник потерял станцию {station.Name}.";
                break;
            }
            default:
                return Fail("Неизвестный тип награды.", out message);
        }

        state.PendingThreatRewards.RemoveAt(0);
        if (state.PendingThreatRewards.Count > 0)
        {
            state.CurrentPlayerId = state.PendingThreatRewards[0].PlayerId;
            return true;
        }
        ResumeAfterThreatRewards(state);
        return true;
    }

    private bool TrySkipThreatReward(GameState state, PlayerGameState player, out string message)
    {
        PendingThreatRewardState? pending = state.PendingThreatRewards.FirstOrDefault();
        if (pending is null || pending.PlayerId != player.PlayerId || state.CurrentPlayerId != player.PlayerId)
            return Fail("Сейчас вы не можете пропустить награду.", out message);

        bool noLegalTarget = pending.RewardType switch
        {
            "opponent_loses_station" => !state.Stations.Any(s =>
                s.IsInPlay && s.OwnerPlayerId.HasValue && s.OwnerPlayerId != player.PlayerId &&
                s.Type is not StationType.Hansa and not StationType.Abandoned),
            "free_equipment_or_quest" => state.EquipmentMarket.CardIds.Count == 0 &&
                state.MissionDeck.DrawPile.Count == 0 && state.MissionDeck.DiscardPile.Count == 0,
            "opponent_loses_resource" => state.Players.Where(x => x.PlayerId != player.PlayerId)
                .All(x => x.Pigs + x.Mushrooms + x.Ammo == 0),
            _ => false
        };
        if (!noLegalTarget) return Fail("Для этой награды ещё есть доступный вариант выбора.", out message);

        state.PendingThreatRewards.RemoveAt(0);
        if (state.PendingThreatRewards.Count > 0)
        {
            state.CurrentPlayerId = state.PendingThreatRewards[0].PlayerId;
            message = "Награда пропущена: нет доступного варианта.";
            return true;
        }
        ResumeAfterThreatRewards(state);
        message = "Награда пропущена: нет доступного варианта.";
        return true;
    }

    private void ResumeAfterThreatRewards(GameState state)
    {
        string? continuation = state.PendingThreatRewardContinuation;
        int? resumePlayerId = state.PendingThreatRewardResumePlayerId;
        GamePhase? resumePhase = state.PendingThreatRewardResumePhase;

        state.PendingThreatRewardContinuation = null;
        state.PendingThreatRewardResumePlayerId = null;
        state.PendingThreatRewardResumePhase = null;

        if (continuation == "round-event")
        {
            ContinueRoundEvents(state);
            return;
        }
        if (continuation != "attack" || !resumePlayerId.HasValue || !resumePhase.HasValue) return;

        PlayerGameState? attacker = state.Players.FirstOrDefault(x => x.PlayerId == resumePlayerId.Value);
        if (attacker is not null && state.PendingThreatRewardTargetStationId.HasValue)
        {
            Station? target = state.Stations.FirstOrDefault(x =>
                x.StationId == state.PendingThreatRewardTargetStationId.Value);
            if (target is not null && target.OwnerPlayerId is null)
                BeginStationCaptureDecision(state, attacker, target,
                    resumePhase == GamePhase.ArmyActions ? "army" : "hero", wasNeutral: true);
        }

        state.PendingThreatRewardTargetStationId = null;
        state.CurrentPlayerId = resumePlayerId.Value;

        if (resumePhase == GamePhase.ArmyActions && state.PendingStationCapture is null && attacker is not null)
        {
            attacker.ArmyActionUsed = true;
            AdvanceTurn(state, GamePhase.ArmyActions);
        }
    }
    
    private int GetThreatStrength(GameState state, Station station, ThreatCardDefinition threat)
    {
        int strength = threat.Strength;
        bool hasTransfer = state.Connections.Any(c => c.Type == StationConnectionType.Transition &&
                                                      (c.FromStationId == station.StationId || c.ToStationId == station.StationId));
        if (threat.BonusStrength.HasValue && threat.BonusIfStationHasTransfer == hasTransfer)
            strength = threat.BonusStrength.Value;
        if (state.ActiveLawId == "black_collusion") strength++;
        return strength;
    }
    
    private bool TryDrawThreatForAttack(
        GameState state, PlayerGameState player, Station target,
        IReadOnlyDictionary<string, ThreatCardDefinition> catalog, out ThreatCardDefinition? selected)
    {
        selected = null;
        if (!_scout.TryDrawThreatForAttack(state, player.PlayerId, target.StationId, out string? cardId) || cardId is null)
        {
            if (!_threatDeck.TryDrawTop(state.ThreatDeck, out cardId) || cardId is null) return false;
        }
        return catalog.TryGetValue(cardId, out selected);
    }

    private bool TryBeginThreatChoice(
        GameState state, PlayerGameState player, Station target, AttackRequest request, out string message)
    {
        message = string.Empty;
        if (target.OwnerPlayerId.HasValue || target.Type == StationType.Polis) return false;

        // разведанная карта кладётся наверх ДО просмотра двух карт Артёмом.
        if (player.Hero.HeroId == "artyom" && player.Scout.IsAvailable &&
            player.Scout.ScoutedRound + 1 == state.RoundNumber)
        {
            _threatDeck.ReturnToTop(state.ThreatDeck, player.Scout.ThreatCardId!);
            player.Scout.ThreatCardId = null;
            player.Scout.ScoutedRound = 0;
        }

        bool hasSvd = player.EquipmentCardIds.Any(id =>
            _content.Equipment.TryGetValue(id, out EquipmentCardDefinition? c) && c.BaseCardId == "svd");
        if (hasSvd && _threatDeck.TryDrawTop(state.ThreatDeck, out string? peeked) && peeked is not null)
        {
            state.PendingThreatChoice = new PendingThreatChoiceState
            {
                PlayerId = player.PlayerId,
                StationId = target.StationId,
                AttackMode = request.Mode,
                PaymentResource = request.PaymentResource,
                ChoiceKind = "svd",
                CandidateCardIds = [peeked]
            };
            message = "СВД: оставьте верхнюю карту угрозы или отправьте её под низ колоды.";
            return true;
        }

        return player.Hero.HeroId == "artyom" && BeginArtyomThreatChoice(state, player, request, out message);
    }

    private bool BeginArtyomThreatChoice(
        GameState state, PlayerGameState player, AttackRequest request, out string message)
    {
        message = string.Empty;
        var cards = new List<string>(2);
        if (_threatDeck.TryDrawTop(state.ThreatDeck, out string? first) && first is not null) cards.Add(first);
        if (_threatDeck.TryDrawTop(state.ThreatDeck, out string? second) && second is not null) cards.Add(second);
        if (cards.Count == 0) return false;

        state.PendingThreatChoice = new PendingThreatChoiceState
        {
            PlayerId = player.PlayerId,
            StationId = request.StationId,
            AttackMode = request.Mode,
            PaymentResource = request.PaymentResource,
            ChoiceKind = "artyom",
            CandidateCardIds = cards
        };
        message = "Артём: выберите карту угрозы для боя. Вторая уйдёт под низ колоды.";
        return true;
    }

    private bool TryResolveThreatChoice(GameState state, PlayerGameState player, byte[] payload, out string message)
    {
        PendingThreatChoiceState? pending = state.PendingThreatChoice;
        if (pending is null || pending.PlayerId != player.PlayerId || state.CurrentPlayerId != player.PlayerId)
            return Fail("Сейчас вы не выбираете карту угрозы.", out message);

        string choice = Encoding.UTF8.GetString(payload);
        var request = new AttackRequest
        {
            StationId = pending.StationId,
            Mode = pending.AttackMode,
            PaymentResource = pending.PaymentResource
        };

        if (pending.ChoiceKind == "svd")
        {
            string peeked = pending.CandidateCardIds[0];
            if (choice == "bottom") _threatDeck.ReturnToBottom(state.ThreatDeck, peeked);
            else if (choice == "keep") _threatDeck.ReturnToTop(state.ThreatDeck, peeked);
            else return Fail("Выберите: оставить карту сверху или отправить под низ.", out message);

            state.PendingThreatChoice = null;
            if (player.Hero.HeroId == "artyom")
            {
                Station? target = state.Stations.FirstOrDefault(x => x.StationId == pending.StationId);
                if (target is not null && BeginArtyomThreatChoice(state, player, request, out message)) return true;
            }
            return TryAttackStationCore(state, player, JsonSerializer.SerializeToUtf8Bytes(request),
                out message, selectedThreatCardId: null, skipThreatPreview: true);
        }

        if (pending.ChoiceKind != "artyom") return Fail("Неизвестный тип выбора карты угрозы.", out message);

        if (choice == "skip")
        {
            for (int i = pending.CandidateCardIds.Count - 1; i >= 0; i--)
                _threatDeck.ReturnToTop(state.ThreatDeck, pending.CandidateCardIds[i]);
            state.PendingThreatChoice = null;
            return TryAttackStationCore(state, player, JsonSerializer.SerializeToUtf8Bytes(request),
                out message, selectedThreatCardId: null, skipThreatPreview: true);
        }

        if (!pending.CandidateCardIds.Contains(choice))
            return Fail("Выбранная карта не входит в предложенные варианты.", out message);

        foreach (string other in pending.CandidateCardIds.Where(id => id != choice))
            _threatDeck.ReturnToBottom(state.ThreatDeck, other);
        state.PendingThreatChoice = null;
        return TryAttackStationCore(state, player, JsonSerializer.SerializeToUtf8Bytes(request),
            out message, selectedThreatCardId: choice, skipThreatPreview: true);
    }
}