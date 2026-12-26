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
    private bool TryAttackStation(GameState state, PlayerGameState player, byte[] payload, out string message) =>
        TryAttackStationCore(state, player, payload, out message, selectedThreatCardId: null, skipThreatPreview: false);

    private bool TryAttackStationCore(
        GameState state, PlayerGameState player, byte[] payload, out string message,
        string? selectedThreatCardId, bool skipThreatPreview)
    {
        AttackRequest request = JsonSerializer.Deserialize<AttackRequest>(payload) ?? new();
        Station? target = state.Stations.FirstOrDefault(x => x.StationId == request.StationId);
        if (target is null || !target.IsInPlay || target.Type is StationType.Hansa or StationType.Abandoned ||
            target.OwnerPlayerId == player.PlayerId)
            return Fail("Эту станцию нельзя атаковать.", out message);

        bool armyAttack = state.CurrentPhase == GamePhase.ArmyActions && IsCurrentTurn(state, player) &&
                          !player.ArmyActionUsed && request.Mode == "army";
        bool heroAttack = state.CurrentPhase == GamePhase.HeroActions && IsCurrentTurn(state, player) &&
                          !player.Hero.ActionUsed && request.Mode == "hero" &&
                          player.Hero.CurrentStationId == target.StationId;
        if (!armyAttack && !heroAttack)
            return Fail("Для атаки выберите допустимую цель и подходящий тип атаки.", out message);
        if (armyAttack && !_map.CanArmyAttackStation(state, player.PlayerId, target.StationId))
            return Fail("Армия не может пройти к этой станции (соседство и туннели Ганзы).", out message);

        if (request.UseGrenade && target.OwnerPlayerId.HasValue)
            return Fail("Гранату в бою с игроком объявляют в окне W2.", out message);
        if (request.UseGrenade && !player.EquipmentCardIds.Any(id =>
                _content.Equipment.TryGetValue(id, out EquipmentCardDefinition? c) && c.BaseCardId == "grenade"))
            return Fail("У вас нет карты «Граната».", out message);

        // Все проверки — до списания ресурсов и одноразовых карт.
        ResourceType? pactPayment = null;
        if (target.OwnerPlayerId.HasValue && state.ActiveLawId == "non_aggression")
        {
            if (!Enum.TryParse(request.PaymentResource, true, out ResourceType payment) ||
                !Enum.IsDefined(payment) || GetResource(player, payment) < 1)
                return Fail("«Пакт о ненападении» требует 1 ресурс выбранного типа перед атакой.", out message);
            pactPayment = payment;
        }

        int defenderStrength;
        bool defenderIsThreat = target.OwnerPlayerId is null;
        ThreatCardDefinition? threat = null;
        PlayerGameState? defender = null;

        if (defenderIsThreat)
        {
            if (target.Type == StationType.Polis)
            {
                defenderStrength = player.FactionId == "arbat" ? 6 : 7;   // «Сговор» сюда не влияет
            }
            else
            {
                IReadOnlyDictionary<string, ThreatCardDefinition> catalog = state.CurrentStage == GameStage.First
                    ? _content.FirstStageThreats : _content.SecondStageThreats;

                if (selectedThreatCardId is not null)
                {
                    if (!catalog.TryGetValue(selectedThreatCardId, out threat))
                        return Fail("Выбранная карта угрозы больше недоступна.", out message);
                }
                else
                {
                    if (heroAttack && !skipThreatPreview && TryBeginThreatChoice(state, player, target, request, out message))
                        return true;
                    if (!TryDrawThreatForAttack(state, player, target, catalog, out threat) || threat is null)
                        return Fail("Колода угроз пуста: нападение на нейтральную станцию недоступно.", out message);
                }
                defenderStrength = GetThreatStrength(state, target, threat);
            }
        }
        else
        {
            defender = state.Players.FirstOrDefault(x => x.PlayerId == target.OwnerPlayerId);
            if (defender is null) return Fail("Владелец станции не найден.", out message);
            defenderStrength = GetArmyStrength(state, defender);
        }

        if (pactPayment.HasValue) ChangeResource(state, player, pactPayment.Value, -1);

        bool usedGrenade = request.UseGrenade && defenderIsThreat && TryConsumeGrenade(state, player);
        int attackerStrength = (armyAttack
                ? GetArmyStrength(state, player)
                : threat is null ? GetHeroStrength(player) : GetHeroStrength(player, threat.Type))
            + (usedGrenade ? 3 : 0);

        if (defender is not null)
        {
            bool defenderCanChooseHero = defender.Hero.CurrentStationId == target.StationId;
            string defenderMode = defenderCanChooseHero && request.Defense == "hero" ? "hero" : "army";
            CombatType combatType = armyAttack
                ? defenderMode == "hero" ? CombatType.ArmyVsHero : CombatType.ArmyVsArmy
                : defenderMode == "hero" ? CombatType.HeroVsHero : CombatType.ArmyVsHero;

            state.PendingBattle = new PendingBattleState
            {
                AttackerPlayerId = player.PlayerId,
                DefenderPlayerId = defender.PlayerId,
                TargetStationId = target.StationId,
                AttackerMode = armyAttack ? "army" : "hero",
                DefenderMode = defenderMode,
                DefenderMustChooseMode = defenderCanChooseHero,
                CombatModifierChooserPlayerId = defenderCanChooseHero ? null : player.PlayerId,
                CombatType = combatType,
                AttackerBaseStrength = attackerStrength,
                DefenderBaseStrength = defenderMode == "hero" ? GetHeroStrength(defender) : GetArmyStrength(state, defender),
                Deal = _battleDealer.Deal(BuildBattleCards())
            };
            message = defenderCanChooseHero
                ? "Начался бой. Защитник выбирает армию или героя, затем оба выбирают боевую карту."
                : "Начался бой. Открыто окно модификаторов, затем выбор боевых карт.";
            return true;
        }

        bool attackerWinsOnDraw = armyAttack && player.FactionId == "reich" || heroAttack && player.FactionId == "bauman";
        int comparison = attackerStrength.CompareTo(defenderStrength);
        bool won = comparison > 0 || comparison == 0 && attackerWinsOnDraw;
        bool lost = comparison < 0;

        if (won)
        {
            if (threat is not null) ApplyThreatReward(state, player, threat);
            if (state.PendingThreatRewards.Count > 0 && threat is not null)
                state.PendingThreatRewardTargetStationId = target.StationId;
            else
                BeginStationCaptureDecision(state, player, target, armyAttack ? "army" : "hero", wasNeutral: true);
            message = state.PendingThreatRewards.Count > 0
                ? "Бой выигран. Сначала выберите награду, затем решите вопрос о захвате."
                : "Бой выигран. Захватить станцию?";
        }
        else if (lost)
        {
            if (armyAttack) player.ArmyStrength = Math.Max(1, player.ArmyStrength - 1);
            else Wound(state, player);
            message = "Бой проигран. Применено последствие поражения.";
        }
        else
        {
            message = "Бой завершился ничьей.";
        }

        state.LastCombatMessage =
            $"Бой за станцию {target.Name}: атакующий {attackerStrength}, защита {defenderStrength}; " +
            (won ? "победа атакующего." : lost ? "поражение атакующего." : "ничья.");

        if (threat is not null) state.ThreatDeck.DiscardPile.Insert(0, threat.CardId);
        ClearMissionCombatModifier(player, armyAttack ? "army" : "hero");

        if (state.PendingThreatRewards.Count > 0)
        {
            state.PendingThreatRewardContinuation = "attack";
            state.PendingThreatRewardResumePlayerId = player.PlayerId;
            state.PendingThreatRewardResumePhase = armyAttack ? GamePhase.ArmyActions : GamePhase.HeroActions;
            state.CurrentPlayerId = state.PendingThreatRewards[0].PlayerId;
            return true;
        }

        if (state.PendingStationCapture is null)
        {
            if (armyAttack)
            {
                player.ArmyActionUsed = true;
                AdvanceTurn(state, GamePhase.ArmyActions);
            }
            else
            {
                player.Hero.ActionUsed = true;
            }
        }
        return true;
    }

    private bool TryAttackHero(GameState state, PlayerGameState player, byte[] payload, out string message)
    {
        AttackHeroRequest request = JsonSerializer.Deserialize<AttackHeroRequest>(payload) ?? new();
        PlayerGameState? target = state.Players.FirstOrDefault(x => x.PlayerId == request.TargetPlayerId);
        if (target is null || target.PlayerId == player.PlayerId)
            return Fail("Выберите другого игрока в качестве цели.", out message);

        Station? station = state.Stations.FirstOrDefault(x => x.StationId == target.Hero.CurrentStationId);
        if (station is null || !station.IsInPlay)
            return Fail("Станция героя выведена из игры: туннели завалены.", out message);
        if (station.Type == StationType.Hansa)
            return Fail("Героя нельзя атаковать на станции Ганзы.", out message);
        if (IsOwnFactionStation(target, station))
            return Fail("Героя нельзя атаковать на станции его фракции.", out message);

        bool armyAttack = state.CurrentPhase == GamePhase.ArmyActions && IsCurrentTurn(state, player) && !player.ArmyActionUsed;
        bool heroAttack = state.CurrentPhase == GamePhase.HeroActions && IsCurrentTurn(state, player) &&
                          !player.Hero.ActionUsed && player.Hero.CurrentStationId == station.StationId;
        if (!armyAttack && !heroAttack)
            return Fail("Сейчас нельзя атаковать этого героя.", out message);

        // Армия бьёт героя и через нейтральные Полис/Ганзу — тем же обходом, что и станцию.
        if (armyAttack && !_map.CanArmyAttackHero(state, player.PlayerId, station.StationId))
            return Fail("Герой вне досягаемости вашей армии.", out message);

        if (state.ActiveLawId == "non_aggression")
        {
            if (!Enum.TryParse(request.PaymentResource, true, out ResourceType payment) ||
                !Enum.IsDefined(payment) || GetResource(player, payment) < 1)
                return Fail("«Пакт о ненападении» требует 1 ресурс перед атакой.", out message);
            ChangeResource(state, player, payment, -1);
        }

        state.PendingBattle = new PendingBattleState
        {
            AttackerPlayerId = player.PlayerId,
            DefenderPlayerId = target.PlayerId,
            TargetStationId = station.StationId,
            IsHeroTarget = true,
            AttackerMode = armyAttack ? "army" : "hero",
            DefenderMode = "hero",
            DefenderMustChooseMode = false,
            CombatModifierChooserPlayerId = player.PlayerId,
            CombatType = armyAttack ? CombatType.ArmyVsHero : CombatType.HeroVsHero,
            AttackerBaseStrength = armyAttack ? GetArmyStrength(state, player) : GetHeroStrength(player),
            DefenderBaseStrength = GetHeroStrength(target),
            Deal = _battleDealer.Deal(BuildBattleCards())
        };
        message = "Начался бой против героя. Открыто окно модификаторов.";
        return true;
    }

    private List<BattleCard> BuildBattleCards() => _content.Catalog.CombatCards.Select(card => new BattleCard
    {
        CardId = card.Id,
        Type = Enum.Parse<BattleCardType>(card.Type, true),
        Bonus = card.Bonus,
        BonusAgainstAttack = card.BonusVsType == "attack" ? card.BonusVs : null,
        BonusAgainstDefense = card.BonusVsType == "defense" ? card.BonusVs : null
    }).ToList();
    
    private bool TryChooseBattleDefense(GameState state, PlayerGameState player, byte[] payload, out string message)
    {
        PendingBattleState? battle = state.PendingBattle;
        if (battle is null || battle.DefenderPlayerId != player.PlayerId || !battle.DefenderMustChooseMode)
            return Fail("Выбор способа защиты сейчас недоступен.", out message);

        string mode = Encoding.UTF8.GetString(payload);
        if (mode is not "army" and not "hero") return Fail("Выберите армию или героя.", out message);
        if (mode == "hero" && player.Hero.CurrentStationId != battle.TargetStationId)
            return Fail("Герой не находится на атакованной станции.", out message);

        battle.DefenderMode = mode;
        battle.DefenderBaseStrength = mode == "hero" ? GetHeroStrength(player) : GetArmyStrength(state, player);
        battle.CombatType = battle.AttackerMode == "army"
            ? mode == "hero" ? CombatType.ArmyVsHero : CombatType.ArmyVsArmy
            : mode == "hero" ? CombatType.HeroVsHero : CombatType.ArmyVsHero;
        battle.DefenderMustChooseMode = false;
        battle.CombatModifierChooserPlayerId = battle.AttackerPlayerId;
        message = "Способ защиты выбран. Окно модификаторов: сначала атакующий, затем защитник.";
        return true;
    }

    private bool TryResolveCombatModifierWindow(GameState state, PlayerGameState player, byte[] payload, out string message)
    {
        PendingBattleState? battle = state.PendingBattle;
        if (battle is null || battle.CombatModifierChooserPlayerId != player.PlayerId ||
            battle.DefenderMustChooseMode || battle.Deal.AttackerSelectedCardId is not null ||
            battle.Deal.DefenderSelectedCardId is not null ||
            battle.AttackerPlayerId != player.PlayerId && battle.DefenderPlayerId != player.PlayerId)
            return Fail("Сейчас вы не объявляете модификаторы боя.", out message);

        string choice = Encoding.UTF8.GetString(payload);
        if (choice == "grenade")
        {
            if (!TryConsumeGrenade(state, player))
                return Fail("У вас нет доступной карты «Граната».", out message);
            if (battle.AttackerPlayerId == player.PlayerId)
                battle.AttackerBaseStrength = checked(battle.AttackerBaseStrength + 3);
            else
                battle.DefenderBaseStrength = checked(battle.DefenderBaseStrength + 3);
            message = "Граната применена: +3 к силе вашей стороны.";
        }
        else if (choice == "pass")
        {
            message = "Вы завершили объявление модификаторов.";
        }
        else
        {
            return Fail("Неизвестный выбор окна модификаторов.", out message);
        }

        battle.CombatModifierChooserPlayerId = battle.CombatModifierChooserPlayerId == battle.AttackerPlayerId
            ? battle.DefenderPlayerId
            : null;
        message += battle.CombatModifierChooserPlayerId is null
            ? " Оба участника готовы — выбирайте боевые карты."
            : " Теперь окно открыто для защитника.";
        return true;
    }

    private bool TryUseCombatExplosive(GameState state, PlayerGameState player, out string message)
    {
        PendingBattleState? battle = state.PendingBattle;
        if (battle is null || battle.CombatModifierChooserPlayerId != player.PlayerId ||
            battle.DefenderMustChooseMode || battle.Deal.AttackerSelectedCardId is not null ||
            battle.Deal.DefenderSelectedCardId is not null || battle.PendingEquipmentChoiceKind is not null)
            return Fail("Взрывчатку применяют в своём окне W2 до выбора боевых карт.", out message);

        PlayerGameState? target;
        string targetMode;
        if (battle.AttackerPlayerId == player.PlayerId)
        {
            target = state.Players.FirstOrDefault(x => x.PlayerId == battle.DefenderPlayerId);
            targetMode = battle.DefenderMode;
        }
        else
        {
            target = state.Players.FirstOrDefault(x => x.PlayerId == battle.AttackerPlayerId);
            targetMode = battle.AttackerMode;
        }
        if (target is null || targetMode != "army")
            return Fail("Взрывчатка действует только против армии соперника в этом бою.", out message);

        Station? heroStation = state.Stations.FirstOrDefault(x => x.StationId == player.Hero.CurrentStationId);
        if (heroStation?.OwnerPlayerId != target.PlayerId)
            return Fail("Ваш герой должен находиться на станции этого соперника.", out message);

        string? explosiveId = player.EquipmentCardIds.FirstOrDefault(id =>
            _content.Equipment.TryGetValue(id, out EquipmentCardDefinition? c) && c.BaseCardId == "explosive");
        if (explosiveId is null) return Fail("У вас нет карты «Взрывчатка».", out message);

        int previousArmy = target.ArmyStrength;
        int previousAttackerBase = battle.AttackerBaseStrength;
        int previousDefenderBase = battle.DefenderBaseStrength;

        target.ArmyStrength = Math.Max(1, target.ArmyStrength - 2);
        int reduction = previousArmy - target.ArmyStrength;
        if (reduction > 0)
        {
            if (battle.AttackerPlayerId == target.PlayerId)
                battle.AttackerBaseStrength = Math.Max(1, battle.AttackerBaseStrength - reduction);
            else
                battle.DefenderBaseStrength = Math.Max(1, battle.DefenderBaseStrength - reduction);
        }

        if (!_heroEquipment.TryRemoveEquipment(state, player, explosiveId))
        {
            target.ArmyStrength = previousArmy;
            battle.AttackerBaseStrength = previousAttackerBase;
            battle.DefenderBaseStrength = previousDefenderBase;
            return Fail("Не удалось сбросить карту «Взрывчатка».", out message);
        }

        message = $"Взрывчатка применена: армия игрока {target.Nickname} ослаблена на {reduction}.";
        return true;
    }

    private bool TrySelectBattleCard(GameState state, PlayerGameState player, byte[] payload, out string message)
    {
        PendingBattleState? battle = state.PendingBattle;
        if (battle is null || battle.DefenderMustChooseMode || battle.CombatModifierChooserPlayerId is not null ||
            battle.PendingEquipmentChoiceKind is not null)
            return Fail("Сначала завершите окно модификаторов и другие обязательные решения боя.", out message);

        string cardId = Encoding.UTF8.GetString(payload);
        BattleSide side;
        if (battle.AttackerPlayerId == player.PlayerId) side = BattleSide.Attacker;
        else if (battle.DefenderPlayerId == player.PlayerId) side = BattleSide.Defender;
        else return Fail("Вы не участвуете в этом бою.", out message);

        if (!_battleSelection.TrySelectCard(battle.Deal, side, cardId))
            return Fail("Эта боевая карта недоступна для выбора.", out message);

        if (battle.Deal.AttackerSelectedCardId is null || battle.Deal.DefenderSelectedCardId is null)
        {
            message = "Ваша карта выбрана. Ожидаем второго участника боя.";
            return true;
        }

        if (!_battleSelection.TryRevealCards(battle.Deal, out BattleCardSelectionResult? selection) || selection is null)
            return Fail("Не удалось вскрыть боевые карты.", out message);

        PlayerGameState attacker = state.Players.Single(x => x.PlayerId == battle.AttackerPlayerId);
        PlayerGameState defender = state.Players.Single(x => x.PlayerId == battle.DefenderPlayerId);

        bool attackerTie = battle.AttackerMode == "army" && attacker.FactionId == "reich" ||
                           battle.AttackerMode == "hero" && attacker.FactionId == "bauman";
        bool defenderTie = battle.DefenderMode == "army" && defender.FactionId == "bandits" ||
                           battle.DefenderMode == "hero" && defender.FactionId == "bauman";

        CombatResult result = _battleCombat.Resolve(battle.CombatType,
            battle.AttackerBaseStrength, battle.DefenderBaseStrength, selection, attackerTie, defenderTie);
        Station target = state.Stations.Single(x => x.StationId == battle.TargetStationId);

        if (battle.IsHeroTarget)
        {
            if (result.Outcome == CombatOutcome.AttackerWins)
            {
                TryCompleteMission(state, attacker, "bounty_hunter");
                Wound(state, defender);
                if (defender.EquipmentCardIds.Count > 0)
                {
                    SetBattleEquipmentChoice(battle,
                        battle.AttackerMode == "hero" ? "transfer-opponent" : "discard-opponent",
                        attacker.PlayerId, defender.PlayerId, isOptional: true);
                    message = battle.AttackerMode == "hero"
                        ? "Победа. Выберите снаряжение побеждённого героя, которое забираете."
                        : "Победа. Выберите снаряжение побеждённого героя для сброса.";
                }
                else message = "Атакующий победил героя. Снаряжения у защитника нет.";
            }
            else if (result.Outcome == CombatOutcome.DefenderWins)
            {
                TryCompleteMission(state, defender, "bounty_hunter");
                if (battle.AttackerMode == "army")
                {
                    attacker.ArmyStrength = Math.Max(1, attacker.ArmyStrength - 1);
                    message = "Защитник победил. Армия атакующего ослаблена на 1.";
                }
                else
                {
                    Wound(state, attacker);
                    if (attacker.EquipmentCardIds.Count > 0)
                    {
                        SetBattleEquipmentChoice(battle, "transfer-opponent", defender.PlayerId, attacker.PlayerId, isOptional: true);
                        message = "Защитник победил. Выберите снаряжение атакующего героя, которое забираете.";
                    }
                    else message = "Защитник победил. Снаряжения у атакующего нет.";
                }
            }
            else message = "Бой героев завершился ничьей.";
        }
        else if (result.Outcome == CombatOutcome.AttackerWins)
        {
            // герой, защищавший станцию, не ранится при её потере.
            BeginStationCaptureDecision(state, attacker, target, battle.AttackerMode, wasNeutral: false);
            message = "Атакующий выиграл бой. Захватить станцию?";
        }
        else if (result.Outcome == CombatOutcome.DefenderWins)
        {
            if (battle.AttackerMode == "army")
            {
                attacker.ArmyStrength = Math.Max(1, attacker.ArmyStrength - 1);
                message = "Защитник выиграл. Армия атакующего ослаблена на 1.";
            }
            else
            {
                Wound(state, attacker);
                if (attacker.EquipmentCardIds.Count > 0)
                {
                    SetBattleEquipmentChoice(battle, "discard-opponent", defender.PlayerId, attacker.PlayerId);
                    message = "Защитник выиграл. Выберите снаряжение атакующего героя для сброса.";
                }
                else message = "Защитник выиграл. Снаряжения у атакующего нет.";
            }
        }
        else message = "Бой завершился ничьей.";

        string outcomeText = result.Outcome switch
        {
            CombatOutcome.AttackerWins => "победа атакующего",
            CombatOutcome.DefenderWins => "победа защитника",
            _ => "ничья"
        };
        string attackerCardName = CombatCardName(selection.AttackerCard.CardId);
        string defenderCardName = CombatCardName(selection.DefenderCard.CardId);
        state.LastCombatMessage =
            $"Бой: атакующий {result.AttackerStrength} (база {result.AttackerBaseStrength}, бонус {result.AttackerBonus}, «{attackerCardName}»), " +
            $"защитник {result.DefenderStrength} (база {result.DefenderBaseStrength}, бонус {result.DefenderBonus}, «{defenderCardName}»); {outcomeText}.";

        if (battle.PendingEquipmentChoiceKind is null)
        {
            if (state.PendingStationCapture is null)
            {
                FinalizeBattleTurn(state, battle, attacker);
            }
            else
            {
                ClearMissionCombatModifier(attacker, battle.AttackerMode);
                ClearMissionCombatModifier(defender, battle.DefenderMode);
                state.PendingBattle = null;
            }
        }
        return true;
    }

    private bool TryChooseBattleEquipment(GameState state, PlayerGameState player, byte[] payload, out string message)
    {
        PendingBattleState? battle = state.PendingBattle;
        if (battle is null || battle.PendingEquipmentChoiceKind is null ||
            battle.PendingEquipmentChooserPlayerId != player.PlayerId)
            return Fail("Сейчас вы не выбираете снаряжение после боя.", out message);

        string selectedCardId = Encoding.UTF8.GetString(payload);
        PlayerGameState? owner = state.Players.FirstOrDefault(x => x.PlayerId == battle.PendingEquipmentOwnerPlayerId);
        if (owner is null || !owner.EquipmentCardIds.Contains(selectedCardId))
            return Fail("Выбранная карта не принадлежит указанному герою.", out message);

        switch (battle.PendingEquipmentChoiceKind)
        {
            case "discard-opponent":
                if (!_heroEquipment.TryRemoveEquipment(state, owner, selectedCardId))
                    return Fail("Не удалось сбросить выбранное снаряжение.", out message);
                message = "Снаряжение соперника сброшено.";
                break;

            case "transfer-opponent":
            {
                int limit = EquipmentLimit(state, player);
                if (player.EquipmentCardIds.Count < limit)
                {
                    if (!_heroEquipment.TryTransferEquipment(state, owner, player, selectedCardId))
                        return Fail("Не удалось передать выбранное снаряжение.", out message);
                    message = "Снаряжение передано победителю.";
                }
                else
                {
                    battle.PendingEquipmentChoiceKind = "discard-own";
                    battle.PendingTransferCardId = selectedCardId;
                    battle.PendingEquipmentOwnerPlayerId = player.PlayerId;
                    message = "Лимит снаряжения: выберите свою карту для сброса.";
                    return true;
                }
                break;
            }

            case "discard-own":
            {
                PlayerGameState loser = state.Players.Single(x => x.PlayerId ==
                    (battle.AttackerPlayerId == player.PlayerId ? battle.DefenderPlayerId : battle.AttackerPlayerId));
                string transferCardId = battle.PendingTransferCardId
                    ?? throw new InvalidOperationException("Не найдена карта для передачи.");
                if (!_heroEquipment.TryTransferEquipment(state, loser, player, transferCardId, selectedCardId))
                    return Fail("Не удалось завершить передачу снаряжения.", out message);
                message = "Снаряжение передано, лишняя карта победителя сброшена.";
                break;
            }

            default:
                return Fail("Неизвестный тип выбора снаряжения.", out message);
        }

        ClearBattleEquipmentChoice(battle);
        FinalizeBattleTurn(state, battle, state.Players.Single(x => x.PlayerId == battle.AttackerPlayerId));
        return true;
    }

    private bool TrySkipBattleEquipment(GameState state, PlayerGameState player, out string message)
    {
        PendingBattleState? battle = state.PendingBattle;
        if (battle is null || battle.PendingEquipmentChoiceKind is null ||
            battle.PendingEquipmentChooserPlayerId != player.PlayerId || !battle.PendingEquipmentChoiceOptional)
            return Fail("Этот выбор снаряжения обязателен или сейчас недоступен.", out message);

        ClearBattleEquipmentChoice(battle);
        FinalizeBattleTurn(state, battle, state.Players.Single(x => x.PlayerId == battle.AttackerPlayerId));
        message = "Игрок отказался от дополнительного эффекта снаряжения.";
        return true;
    }

    private static void SetBattleEquipmentChoice(
        PendingBattleState battle, string kind, int chooserPlayerId, int ownerPlayerId, bool isOptional = false)
    {
        battle.PendingEquipmentChoiceKind = kind;
        battle.PendingEquipmentChoiceOptional = isOptional;
        battle.PendingEquipmentChooserPlayerId = chooserPlayerId;
        battle.PendingEquipmentOwnerPlayerId = ownerPlayerId;
    }

    private static void ClearBattleEquipmentChoice(PendingBattleState battle)
    {
        battle.PendingEquipmentChoiceKind = null;
        battle.PendingEquipmentChoiceOptional = false;
        battle.PendingEquipmentChooserPlayerId = null;
        battle.PendingEquipmentOwnerPlayerId = null;
        battle.PendingTransferCardId = null;
    }

    private void FinalizeBattleTurn(GameState state, PendingBattleState battle, PlayerGameState attacker)
    {
        ClearMissionCombatModifier(attacker, battle.AttackerMode);
        PlayerGameState? defender = state.Players.FirstOrDefault(x => x.PlayerId == battle.DefenderPlayerId);
        if (defender is not null) ClearMissionCombatModifier(defender, battle.DefenderMode);

        if (battle.AttackerMode == "army")
        {
            attacker.ArmyActionUsed = true;
            state.CurrentPlayerId = attacker.PlayerId;
            state.PendingBattle = null;
            AdvanceTurn(state, GamePhase.ArmyActions);
        }
        else
        {
            attacker.Hero.ActionUsed = true;
            state.PendingBattle = null;
        }
    }

    private static void ClearMissionCombatModifier(PlayerGameState player, string mode)
    {
        if (mode == "army") player.PendingArmyCombatModifier = 0;
        else if (mode == "hero") player.PendingHeroCombatModifier = 0;
    }
    
    private int GetArmyStrength(GameState state, PlayerGameState player)
    {
        int strength = Math.Max(1, player.ArmyStrength + player.PendingArmyCombatModifier);
        bool hasFlag = player.EquipmentCardIds.Any(id =>
            _content.Equipment.TryGetValue(id, out EquipmentCardDefinition? c) && c.BaseCardId == "flag");
        Station? heroStation = state.Stations.FirstOrDefault(s => s.StationId == player.Hero.CurrentStationId);
        return strength + (hasFlag && heroStation is not null && IsOwnFactionStation(player, heroStation) ? 1 : 0);
    }

    private int GetHeroStrength(PlayerGameState player, ThreatType? threatType = null)
    {
        int strength = Math.Max(0, player.Hero.Strength + player.PendingHeroCombatModifier);
        foreach (string id in player.EquipmentCardIds)
        {
            if (!_content.Equipment.TryGetValue(id, out EquipmentCardDefinition? card)) continue;
            strength += card.Strength;
            if (threatType.HasValue && card.BonusVsThreatType is not null &&
                string.Equals(card.BonusVsThreatType, threatType.Value.ToString(), StringComparison.OrdinalIgnoreCase))
                strength += card.StrengthVsType - card.Strength;   // «либо +2 против типа», не сумма
        }
        return Math.Max(0, strength);
    }

    private bool TryConsumeGrenade(GameState state, PlayerGameState player)
    {
        string? grenadeId = player.EquipmentCardIds.FirstOrDefault(id =>
            _content.Equipment.TryGetValue(id, out EquipmentCardDefinition? c) && c.BaseCardId == "grenade");
        return grenadeId is not null && _heroEquipment.TryRemoveEquipment(state, player, grenadeId);
    }

    private int EquipmentLimit(GameState state, PlayerGameState player) =>
        (state.CurrentStage == GameStage.First ? 2 : 3) + (player.Hero.HeroId == "melnik" ? 1 : 0);

    private string CombatCardName(string cardId) =>
        _content.Catalog.CombatCards.FirstOrDefault(c => c.Id == cardId)?.Name ?? cardId;
    
    /// <summary>раненый уходит на свою домашнюю станцию, иначе на любую свою, иначе остаётся.</summary>
    private void Wound(GameState state, PlayerGameState player)
    {
        int destination = state.Stations.FirstOrDefault(s =>
                              s.IsHomeStation && s.FactionId == player.FactionId &&
                              s.OwnerPlayerId == player.PlayerId && s.IsInPlay)?.StationId
                          ?? state.Stations.FirstOrDefault(s => s.OwnerPlayerId == player.PlayerId && s.IsInPlay)?.StationId
                          ?? -1;
        _heroWounds.TryWoundHero(state, player.PlayerId, destination);
        player.Hero.IsBuyingEquipment = false;
    }
}