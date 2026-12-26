using Metro2033.Game.Enums;
using Metro2033.Game.Models;

namespace Metro2033.Game.Services;

public sealed class BattleCardCombatService
{
    private readonly CombatService _combatService;
    private readonly BattleCardBonusService _bonusService;

    public BattleCardCombatService(
        CombatService combatService,
        BattleCardBonusService bonusService)
    {
        ArgumentNullException.ThrowIfNull(combatService);
        ArgumentNullException.ThrowIfNull(bonusService);

        _combatService = combatService;
        _bonusService = bonusService;
    }

    public CombatResult Resolve(
        CombatType combatType,
        int attackerBaseStrength,
        int defenderBaseStrength,
        BattleCardSelectionResult selection,
        bool attackerWinsOnDraw = false,
        bool defenderWinsOnDraw = false)
    {
        ArgumentNullException.ThrowIfNull(selection);

        if (combatType is not CombatType.ArmyVsArmy
            and not CombatType.HeroVsHero
            and not CombatType.ArmyVsHero)
        {
            throw new ArgumentException(
                "Боевые карты используются только в сражениях между игроками.",
                nameof(combatType));
        }

        int attackerBonus = _bonusService.GetBonus(
            selection.AttackerCard,
            selection.DefenderCard);

        int defenderBonus = _bonusService.GetBonus(
            selection.DefenderCard,
            selection.AttackerCard);

        return _combatService.Resolve(
            combatType,
            attackerBaseStrength,
            defenderBaseStrength,
            attackerBonus,
            defenderBonus,
            attackerWinsOnDraw,
            defenderWinsOnDraw);
    }
}