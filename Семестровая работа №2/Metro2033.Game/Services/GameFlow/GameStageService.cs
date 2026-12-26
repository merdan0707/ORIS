using Metro2033.Game.Enums;
using Metro2033.Game.Models;

namespace Metro2033.Game.Services;

public sealed class GameStageService
{
    public const int SecondStageVictoryPointThreshold = 6;
    
    private readonly EquipmentDraftService _equipmentDraftService;

    public GameStageService(
        EquipmentDraftService equipmentDraftService)
    {
        ArgumentNullException.ThrowIfNull(equipmentDraftService);

        _equipmentDraftService = equipmentDraftService;
    }

    public bool TryAdvanceToSecondStage(GameState gameState)
    {
        ArgumentNullException.ThrowIfNull(gameState);

        if (gameState.IsFinished ||
            gameState.CurrentPhase != GamePhase.RoundEnd ||
            gameState.CurrentStage != GameStage.First)
        {
            return false;
        }

        bool hasReachedThreshold = gameState.Players.Any(
            player => player.VictoryPoints >= SecondStageVictoryPointThreshold);

        if (!hasReachedThreshold)
            return false;
        
        if (gameState.SecondStageThreatDeck.DrawPile.Count +
            gameState.SecondStageThreatDeck.DiscardPile.Count == 0)
        {
            return false;
        }

        // Переход этапа не должен зависеть от возможности выдать бонусное
        // снаряжение: при нехватке карт соответствующий выбор просто не создаётся.
        _equipmentDraftService.TryCreateDrafts(gameState);

        // По принятому решению Н-15 разведанные карты первого этапа уходят
        // вместе с его колодой в коробку, а колода второго этапа перемешивается
        // непосредственно при переходе.
        gameState.ThreatDeck.DrawPile.Clear();
        gameState.ThreatDeck.DiscardPile.Clear();

        foreach (PlayerGameState player in gameState.Players)
        {
            player.Scout.ThreatCardId = null;
            player.Scout.ScoutedRound = 0;
        }

        List<string> secondStageCards = gameState.SecondStageThreatDeck.DrawPile
            .Concat(gameState.SecondStageThreatDeck.DiscardPile)
            .ToList();

        gameState.SecondStageThreatDeck.DrawPile.Clear();
        gameState.SecondStageThreatDeck.DiscardPile.Clear();

        for (int i = secondStageCards.Count - 1; i > 0; i--)
        {
            int j = Random.Shared.Next(i + 1);
            (secondStageCards[i], secondStageCards[j]) =
                (secondStageCards[j], secondStageCards[i]);
        }

        gameState.SecondStageThreatDeck.DrawPile.AddRange(secondStageCards);
        gameState.ThreatDeck = gameState.SecondStageThreatDeck;
        gameState.CurrentStage = GameStage.Second;

        return true;
    }
}