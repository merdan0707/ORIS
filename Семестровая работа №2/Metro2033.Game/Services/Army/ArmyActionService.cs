using Metro2033.Game.Enums;
using Metro2033.Game.Models;

namespace Metro2033.Game.Services;

public sealed class ArmyActionService
{
    public bool TryGatherResources(
        GameState gameState,
        PlayerGameState player,
        ResourceType resource)
    {
        ArgumentNullException.ThrowIfNull(gameState);
        ArgumentNullException.ThrowIfNull(player);

        if (player.ArmyActionUsed)
            return false;

        if (!Enum.IsDefined(resource))
            return false;

        if (new ResourceSupplyService().TryAdd(gameState, player, resource, 1) == 0)
            return false;

        player.ArmyActionUsed = true;

        return true;
    }
}