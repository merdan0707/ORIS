using Metro2033.Game.Enums;
using Metro2033.Game.Models;

namespace Metro2033.Game.Services;

/// <summary>Tracks the shared physical supply without duplicating it in serialized game state.</summary>
public sealed class ResourceSupplyService
{
    public const int InitialSupplyPerResource = 35;

    public int GetAvailable(GameState state, ResourceType resource)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (!Enum.IsDefined(resource))
            throw new ArgumentOutOfRangeException(nameof(resource));

        int held = state.Players.Sum(player => GetAmount(player, resource));
        return Math.Max(0, InitialSupplyPerResource - held);
    }

    /// <summary>Adds as many units as physically remain in the common supply.</summary>
    public int TryAdd(GameState state, PlayerGameState player, ResourceType resource, int requestedAmount)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(player);
        if (!Enum.IsDefined(resource))
            throw new ArgumentOutOfRangeException(nameof(resource));
        if (requestedAmount < 0)
            throw new ArgumentOutOfRangeException(nameof(requestedAmount));
        if (!state.Players.Any(item => item.PlayerId == player.PlayerId))
            throw new InvalidOperationException("Игрок не принадлежит этой партии.");

        int granted = Math.Min(requestedAmount, GetAvailable(state, resource));
        SetAmount(player, resource, checked(GetAmount(player, resource) + granted));
        return granted;
    }

    private static int GetAmount(PlayerGameState player, ResourceType resource) => resource switch
    {
        ResourceType.Pigs => player.Pigs,
        ResourceType.Mushrooms => player.Mushrooms,
        ResourceType.Ammo => player.Ammo,
        _ => throw new ArgumentOutOfRangeException(nameof(resource))
    };

    private static void SetAmount(PlayerGameState player, ResourceType resource, int value)
    {
        switch (resource)
        {
            case ResourceType.Pigs: player.Pigs = value; break;
            case ResourceType.Mushrooms: player.Mushrooms = value; break;
            case ResourceType.Ammo: player.Ammo = value; break;
            default: throw new ArgumentOutOfRangeException(nameof(resource));
        }
    }
}
