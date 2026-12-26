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
    private bool TryMobilize(GameState state, PlayerGameState player, byte[] payload, out string message)
    {
        if (!IsCurrentTurn(state, player) || state.CurrentPhase != GamePhase.Mobilization || player.MobilizationCompleted)
            return Fail("Сейчас не ваша очередь мобилизации.", out message);

        int desired = JsonSerializer.Deserialize<int>(payload);
        if (desired is < 1 or > 8) return Fail("Сила армии должна быть от 1 до 8.", out message);

        int original = player.ArmyStrength;
        // Содержание считается на силу ДО найма; при роспуске — на итоговую силу.
        int upkeepStrength = Math.Min(original, desired);
        int upkeep = Math.Max(0, upkeepStrength - 5);
        int recruits = Math.Max(0, desired - original);
        int conversionCost = state.ActiveLawId == "conversion" ? recruits : 0;

        if (player.Pigs < upkeep + recruits || player.Ammo < recruits || player.Mushrooms < conversionCost)
            return Fail("Недостаточно ресурсов для выбранной силы армии.", out message);

        player.Pigs -= upkeep;
        player.ArmyStrength = upkeepStrength;
        for (int i = 0; i < recruits; i++)
        {
            player.Pigs--;
            player.Ammo--;
            if (conversionCost > 0) player.Mushrooms--;
            player.ArmyStrength++;
        }

        player.MobilizationCompleted = true;
        AdvanceTurn(state, GamePhase.Mobilization);
        message = $"Мобилизация завершена. Сила армии: {player.ArmyStrength}.";
        return true;
    }

    private bool TryGather(GameState state, PlayerGameState player, byte[] payload, out string message)
    {
        if (state.CurrentPhase != GamePhase.ArmyActions || !IsCurrentTurn(state, player) || player.ArmyActionUsed)
            return Fail("Сейчас нельзя выполнить действие армии.", out message);

        string resourceText = Encoding.UTF8.GetString(payload);
        if (!Enum.TryParse(resourceText, true, out ResourceType resource) ||
            !_armyActions.TryGatherResources(state, player, resource))
            return Fail("Не удалось получить выбранный ресурс.", out message);

        TryCompleteResourceMissions(state, player);
        AdvanceTurn(state, GamePhase.ArmyActions);
        message = $"Получен ресурс: {ResourceName(resource)}.";
        return true;
    }

    private bool TryEndArmyTurn(GameState state, PlayerGameState player, out string message)
    {
        if (state.CurrentPhase != GamePhase.ArmyActions || !IsCurrentTurn(state, player) || player.ArmyActionUsed)
            return Fail("Сейчас нельзя завершить ход армии.", out message);

        player.ArmyActionUsed = true;
        AdvanceTurn(state, GamePhase.ArmyActions);
        message = "Ход армии завершён.";
        return true;
    }
}