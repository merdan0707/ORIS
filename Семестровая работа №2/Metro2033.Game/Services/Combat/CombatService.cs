using Metro2033.Game.Enums;
using Metro2033.Game.Models;

namespace Metro2033.Game.Services;

public sealed class CombatService
{
    public CombatResult Resolve(
        CombatType combatType,
        int attackerBaseStrength,
        int defenderBaseStrength,
        int attackerBonus = 0,
        int defenderBonus = 0,
        bool attackerWinsOnDraw = false,
        bool defenderWinsOnDraw = false)
    {
        if (!Enum.IsDefined(combatType))
        {
            throw new ArgumentOutOfRangeException(nameof(combatType));
        }

        if (attackerBaseStrength < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(attackerBaseStrength));
        }

        if (defenderBaseStrength < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(defenderBaseStrength));
        }

        bool isPlayerCombat = combatType is
            CombatType.ArmyVsArmy or
            CombatType.HeroVsHero or
            CombatType.ArmyVsHero;

        if (!isPlayerCombat && (attackerBonus != 0 || defenderBonus != 0))
        {
            throw new ArgumentException(
                "В бою с угрозами бонусы от боевых карт не учитываются.");
        }

        int attackerStrength = checked(attackerBaseStrength + attackerBonus);
        int defenderStrength = checked(defenderBaseStrength + defenderBonus);

        CombatOutcome outcome;

        if (attackerStrength > defenderStrength)
        {
            outcome = CombatOutcome.AttackerWins;
        }
        else if (defenderStrength > attackerStrength)
        {
            outcome = CombatOutcome.DefenderWins;
        }
        else if (attackerWinsOnDraw && !defenderWinsOnDraw)
        {
            outcome = CombatOutcome.AttackerWins;
        }
        else if (defenderWinsOnDraw && !attackerWinsOnDraw)
        {
            outcome = CombatOutcome.DefenderWins;
        }
        else
        {
            outcome = CombatOutcome.Draw;
        }

        return new CombatResult
        {
            CombatType = combatType,

            AttackerBaseStrength = attackerBaseStrength,
            DefenderBaseStrength = defenderBaseStrength,

            AttackerBonus = attackerBonus,
            DefenderBonus = defenderBonus,

            AttackerStrength = attackerStrength,
            DefenderStrength = defenderStrength,

            Outcome = outcome
        };
    }
}