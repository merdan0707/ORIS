using Metro2033.Game.Models;

namespace Metro2033.Game.Services;

public sealed class FactionDefinitionService
{
    public bool AreValid(
        IReadOnlyDictionary<string, FactionDefinition> factionDefinitions)
    {
        ArgumentNullException.ThrowIfNull(factionDefinitions);

        if (factionDefinitions.Count != 6)
            return false;

        foreach (var entry in factionDefinitions)
        {
            FactionDefinition faction = entry.Value;

            if (string.IsNullOrWhiteSpace(entry.Key) ||
                faction is null ||
                string.IsNullOrWhiteSpace(faction.FactionId) ||
                entry.Key != faction.FactionId ||
                string.IsNullOrWhiteSpace(faction.Name) ||
                faction.HomeStationIds is null ||
                faction.HomeStationIds.Count != 3 ||
                faction.HomeStationIds.Distinct().Count() != 3 ||
                faction.StartingArmyBonus < 0 ||
                faction.StartingResources is null ||
                faction.StartingEquipmentCardIds is null ||
                faction.StartingMissionCardIds is null)
            {
                return false;
            }

            if (faction.StartingResources.Any(
                    resource => !Enum.IsDefined(resource.Key) || resource.Value < 0))
            {
                return false;
            }

            if (faction.StartingEquipmentCardIds.Any(string.IsNullOrWhiteSpace) ||
                faction.StartingMissionCardIds.Any(string.IsNullOrWhiteSpace))
            {
                return false;
            }
        }

        return true;
    }
}