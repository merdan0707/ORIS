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
    private bool TryUseMissionAbility(GameState state, PlayerGameState player, byte[] payload, out string message)
    {
        MissionAbilityRequest request = JsonSerializer.Deserialize<MissionAbilityRequest>(payload) ?? new();
        if (string.IsNullOrWhiteSpace(request.CardId) ||
            !_content.Missions.TryGetValue(request.CardId, out MissionCardDefinition? mission))
            return Fail("Задание не найдено.", out message);

        bool isCompleted = player.Missions.CompletedMissionCardIds.Contains(request.CardId);
        bool isActive = player.Missions.ActiveMissionCardIds.Contains(request.CardId);
        if (!isCompleted && !isActive)
            return Fail("Это задание не принадлежит вам или уже сброшено.", out message);

        PlayerGameState? targetPlayer = state.Players.FirstOrDefault(x => x.PlayerId == request.TargetPlayerId);
        Station? targetStation = state.Stations.FirstOrDefault(x => x.StationId == request.TargetStationId);
        string baseCardId = mission.BaseCardId;

        bool isArmyModifier = baseCardId is "best_defense" or "expansion" or "pig_trader" or "mushroom_supplier";
        bool isHeroModifier = baseCardId is "recon_in_force" or "lone_wolf" or "pig_master" or "honorary_farmer";
        bool requiresPlayerTarget = isArmyModifier || isHeroModifier;
        bool requiresStationTarget = baseCardId is "bounty_hunter" or "arsenal_guard";
        bool isRoundAttackPermission = baseCardId is "new_order" or "arms_dealer";

        if (!requiresPlayerTarget && !requiresStationTarget && !isRoundAttackPermission)
            return Fail("Для этого задания не определено свойство.", out message);
        if (state.PendingBattle is not null && !isArmyModifier && !isHeroModifier)
            return Fail("Во время боя можно применять только свойства, изменяющие силу его участников.", out message);
        if (requiresPlayerTarget && targetPlayer is null)
            return Fail("Выберите игрока, на которого будет направлено свойство задания.", out message);

        PendingBattleState? battle = state.PendingBattle;
        ThreatDefenseSelection? threatSelection = null;
        string? selectedMode = null;

        if (state.IsRoundThreatPending && state.PendingThreatCardId is null)
            return Fail("Сначала все игроки должны объявить станцию и способ защиты от угрозы.", out message);

        if (state.IsRoundThreatPending && state.PendingThreatCardId is not null)
        {
            if (state.ThreatModifierChooserPlayerId != player.PlayerId || state.CurrentPlayerId != player.PlayerId ||
                !state.ThreatDefenseSelections.TryGetValue(player.PlayerId, out threatSelection) ||
                threatSelection.ModifierWindowCompleted || request.TargetPlayerId != player.PlayerId)
                return Fail("Свойство задания можно применить только к своей защите в активном окне W2.", out message);
            if (!isArmyModifier && !isHeroModifier)
                return Fail("В окне W2 общей угрозы доступны только свойства, изменяющие боевую силу.", out message);
        }

        if (battle is not null && battle.CombatModifierChooserPlayerId != player.PlayerId)
            return Fail("Сейчас окно модификаторов открыто для другого участника боя.", out message);

        if (isArmyModifier || isHeroModifier)
        {
            if (threatSelection is not null &&
                (isArmyModifier && threatSelection.DefenseMode != "army" ||
                 isHeroModifier && threatSelection.DefenseMode != "hero"))
                return Fail("Свойство задания не подходит к выбранному способу защиты.", out message);

            if (battle is not null)
            {
                if (battle.DefenderMustChooseMode ||
                    battle.Deal.AttackerSelectedCardId is not null || battle.Deal.DefenderSelectedCardId is not null ||
                    battle.PendingEquipmentChoiceKind is not null ||
                    (battle.AttackerPlayerId != targetPlayer!.PlayerId && battle.DefenderPlayerId != targetPlayer.PlayerId))
                    return Fail("Свойство силы можно применить к участнику боя до выбора боевых карт.", out message);

                selectedMode = battle.AttackerPlayerId == targetPlayer!.PlayerId ? battle.AttackerMode : battle.DefenderMode;
                if (isArmyModifier && selectedMode != "army" || isHeroModifier && selectedMode != "hero")
                    return Fail("Выбранный участник использует другой тип силы в этом бою.", out message);
            }
        }

        if (requiresStationTarget &&
            (targetStation is null || !targetStation.IsInPlay ||
             targetStation.Type == StationType.Abandoned || state.PendingBattle is not null))
            return Fail("Выберите станцию в игре, кроме заброшенной; телепорт нельзя выполнять во время боя.", out message);

        // Оплата/сброс — только после полной проверки цели.
        if (isCompleted)
        {
            if (!_missions.TryUseCompletedMissionAbility(state, player.PlayerId, request.CardId))
                return Fail("Для свойства выполненного задания нужен 1 патрон; не чаще раза за раунд.", out message);
        }
        else if (!_missions.TryDiscardMissionForAbility(state, player.PlayerId, request.CardId))
        {
            return Fail("Не удалось сбросить невыполненное задание.", out message);
        }

        switch (baseCardId)
        {
            case "bounty_hunter":
            case "arsenal_guard":
                player.Hero.CurrentStationId = targetStation!.StationId;
                message = "Герой бесплатно перемещён на выбранную станцию.";
                break;

            case "best_defense":
            case "mushroom_supplier":
            case "expansion":
            case "pig_trader":
            case "recon_in_force":
            case "pig_master":
            case "lone_wolf":
            case "honorary_farmer":
            {
                int modifier = baseCardId is "expansion" or "pig_trader" or "recon_in_force" or "pig_master" ? 1 : -1;
                if (threatSelection is not null)
                {
                    threatSelection.CombatStrengthModifier = checked(threatSelection.CombatStrengthModifier + modifier);
                    message = $"Сила вашей защиты от общей угрозы изменена на {modifier:+#;-#;0}.";
                }
                else if (battle is not null)
                {
                    bool isAttacker = battle.AttackerPlayerId == targetPlayer!.PlayerId;
                    int minimum = selectedMode == "army" ? 1 : 0;
                    if (isAttacker) battle.AttackerBaseStrength = Math.Max(minimum, battle.AttackerBaseStrength + modifier);
                    else battle.DefenderBaseStrength = Math.Max(minimum, battle.DefenderBaseStrength + modifier);
                    message = $"Сила выбранного участника боя изменена на {modifier:+#;-#;0}.";
                }
                else if (isArmyModifier)
                {
                    targetPlayer!.PendingArmyCombatModifier += modifier;
                    message = $"Модификатор силы армии игрока {targetPlayer.Nickname} применится в ближайшем бою армии.";
                }
                else
                {
                    targetPlayer!.PendingHeroCombatModifier += modifier;
                    message = $"Модификатор силы героя игрока {targetPlayer.Nickname} применится в ближайшем бою героя.";
                }
                break;
            }

            case "new_order":
            case "arms_dealer":
                player.ArmyCanAttackAnyStationThisRound = true;
                message = "До конца раунда армия может атаковать любую допустимую станцию без проверки соседства.";
                break;

            default:
                return Fail("Для этого задания не определено свойство.", out message);
        }
        return true;
    }
    
    private void TryCompleteMission(GameState state, PlayerGameState player, params string[] baseCardIds)
    {
        foreach (string baseCardId in baseCardIds)
            _missions.TryCompleteByBaseCardId(state, player.PlayerId, baseCardId, _content.Missions);
    }

    private void TryCompleteResourceMissions(GameState state, PlayerGameState player)
    {
        if (player.Pigs >= 5) TryCompleteMission(state, player, "pig_master", "pig_trader");
        if (player.Mushrooms >= 5) TryCompleteMission(state, player, "honorary_farmer", "mushroom_supplier");
        if (player.Ammo >= 5) TryCompleteMission(state, player, "arsenal_guard", "arms_dealer");
    }
}