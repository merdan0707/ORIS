using Metro2033.Game.Models;

namespace Metro2033.Game.Services;

public sealed class ThreatCatalogService
{
    public const int ExpectedThreatCardCount = 18;

    public bool IsValid(
        IReadOnlyDictionary<string, ThreatCardDefinition> definitions)
    {
        ArgumentNullException.ThrowIfNull(definitions);

        if (definitions.Count != ExpectedThreatCardCount)
            return false;

        foreach (var entry in definitions)
        {
            ThreatCardDefinition card = entry.Value;

            if (card is null ||
                string.IsNullOrWhiteSpace(entry.Key) ||
                string.IsNullOrWhiteSpace(card.CardId) ||
                entry.Key != card.CardId ||
                string.IsNullOrWhiteSpace(card.Name) ||
                !Enum.IsDefined(card.Type) ||
                card.Strength <= 0 ||
                string.IsNullOrWhiteSpace(card.RewardDescription))
            {
                return false;
            }
        }

        return true;
    }
    
    
    public bool IsValidPair(
        IReadOnlyDictionary<string, ThreatCardDefinition> firstStageDefinitions,
        IReadOnlyDictionary<string, ThreatCardDefinition> secondStageDefinitions)
    {
        ArgumentNullException.ThrowIfNull(firstStageDefinitions);
        ArgumentNullException.ThrowIfNull(secondStageDefinitions);

        return IsValid(firstStageDefinitions) &&
               IsValid(secondStageDefinitions);
    }

}