using Metro2033.Game.Models;

namespace Metro2033.Game.Services;

public sealed class MissionCatalogService
{
    public const int ExpectedMissionCardCount = 18;

    public bool IsValid(
        IReadOnlyDictionary<string, MissionCardDefinition> definitions)
    {
        ArgumentNullException.ThrowIfNull(definitions);

        if (definitions.Count != ExpectedMissionCardCount)
            return false;

        foreach (var entry in definitions)
        {
            MissionCardDefinition card = entry.Value;

            if (card is null ||
                string.IsNullOrWhiteSpace(entry.Key) ||
                string.IsNullOrWhiteSpace(card.CardId) ||
                entry.Key != card.CardId ||
                string.IsNullOrWhiteSpace(card.ConditionDescription) ||
                string.IsNullOrWhiteSpace(card.AbilityDescription))
            {
                return false;
            }
        }

        return true;
    }
}