namespace Metro2033.Game.Models;

public sealed class HeroState
{
    public string HeroId { get; set; } = string.Empty;
    public string HeroName { get; set; } = string.Empty;
    public string AbilityDescription { get; set; } = string.Empty;
    public int Strength { get; set; } = 2;
    public int CurrentStationId { get; set; }
    public int Speed { get; set; } = 3;
    public bool HasMoved { get; set; }
    public bool ActionUsed { get; set; }
    public bool IsBuyingEquipment { get; set; }
    public bool SkipNextHeroActions { get; set; }
    public bool IsSkippingHeroActions { get; set; }
    public bool IsWounded { get; set; }
}
