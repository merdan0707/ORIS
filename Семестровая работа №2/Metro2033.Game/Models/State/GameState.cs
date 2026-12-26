using Metro2033.Game.Enums;
using Metro2033.Game.Models.Map;
using Metro2033.Game.Models.State;

namespace Metro2033.Game.Models;

public sealed class GameState
{
    public int GameId { get; set; }
    public int RoundNumber { get; set; } = 1;
    public int RoundTrackIndex { get; set; }
    public int? CurrentPlayerId { get; set; }
    public string? ActiveLawId { get; set; }
    public string? PendingLawId { get; set; }
    public List<string> PendingLawCardIds { get; set; } = new();
    public int? PendingLawChooserPlayerId { get; set; }
    public Dictionary<int, bool> LawVotes { get; set; } = new();
    public List<int> PendingTaxationPlayerIds { get; set; } = new();
    public List<int> PendingColonizationPlayerIds { get; set; } = new();
    public List<string> LawDrawPile { get; set; } = new();
    public List<string> LawDiscardPile { get; set; } = new();
    public string? LastEventMessage { get; set; }
    public string? LastCombatMessage { get; set; }
    public bool RoundThreatResolved { get; set; }
    public GamePhase CurrentPhase { get; set; } = GamePhase.Events;
    public GameStage CurrentStage { get; set; } = GameStage.First;
    public int FirstPlayerId { get; set; }
    public List<PlayerGameState> Players { get; set; } = new();
    public List<Station> Stations { get; set; } = new();
    public List<StationConnection> Connections { get; set; } = new();
    public bool IsFinished { get; set; }
    public bool IsPaused { get; set; }
    public List<int> DisconnectedPlayerIds { get; set; } = new();
    public int? WinnerPlayerId { get; set; }

    /// <summary>
    /// Фаза «конец раунда» двухшаговая: сначала проверка победы и передача жетона,
    /// затем (при переходе на 2-й этап) выбор снаряжения. Флаг защищает от повторной
    /// передачи жетона после того, как все игроки выбрали карты.
    /// </summary>
    public bool RoundEndAdvanced { get; set; }

    public ThreatDeckState ThreatDeck { get; set; } = new();
    public ThreatDeckState SecondStageThreatDeck { get; set; } = new();
    public EquipmentDeckState EquipmentDeck { get; set; } = new();
    public EquipmentMarketState EquipmentMarket { get; set; } = new();
    public List<EquipmentDraft> PendingEquipmentDrafts { get; set; } = new();
    public PendingBattleState? PendingBattle { get; set; }
    public PendingStationCaptureState? PendingStationCapture { get; set; }
    public PendingThreatChoiceState? PendingThreatChoice { get; set; }
    public string? PendingThreatCardId { get; set; }
    public bool IsRoundThreatPending { get; set; }
    public List<int> PendingPolisStationIds { get; set; } = new();
    public Dictionary<int, ResourceType> PolisProductionChoices { get; set; } = new();
    public List<int> ThreatTargetPlayerIds { get; set; } = new();
    public Dictionary<int, ThreatDefenseSelection> ThreatDefenseSelections { get; set; } = new();
    public int? ThreatModifierChooserPlayerId { get; set; }
    public List<PendingThreatRewardState> PendingThreatRewards { get; set; } = new();
    public string? PendingThreatRewardContinuation { get; set; }
    public int? PendingThreatRewardResumePlayerId { get; set; }
    public GamePhase? PendingThreatRewardResumePhase { get; set; }
    public int? PendingThreatRewardTargetStationId { get; set; }
    public MissionDeckState MissionDeck { get; set; } = new();
}