using Metro2033.Game.Models;

namespace Metro2033.Game.Services;

public sealed class EquipmentCatalogService
{
    public const int ExpectedEquipmentCardCount = 18;

    public bool IsValid(
        IReadOnlyDictionary<string, EquipmentCardDefinition> definitions)
    {
        ArgumentNullException.ThrowIfNull(definitions);

        if (definitions.Count != ExpectedEquipmentCardCount)
            return false;

        foreach (var entry in definitions)
        {
            EquipmentCardDefinition card = entry.Value;

            if (card is null ||
                string.IsNullOrWhiteSpace(entry.Key) ||
                string.IsNullOrWhiteSpace(card.CardId) ||
                entry.Key != card.CardId ||
                string.IsNullOrWhiteSpace(card.Name) ||
                string.IsNullOrWhiteSpace(card.PropertyDescription))
            {
                return false;
            }
        }

        return true;
    }
}