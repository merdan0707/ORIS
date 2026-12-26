using Metro2033.Game.Enums;
using Metro2033.Game.Models;

namespace Metro2033.Game.Services;

/// <summary>Единственная точка сверки очков и определения победителя.</summary>
public sealed class VictoryService
{
    public PlayerGameState? CheckWinner(GameState gameState)
    {
        ArgumentNullException.ThrowIfNull(gameState);

        // Завершённое состояние терминально независимо от текущей фазы.
        // Это также защищает восстановленные/повторно проверяемые состояния.
        if (gameState.IsFinished)
        {
            if (gameState.WinnerPlayerId is not int finishedWinnerId)
                throw new InvalidOperationException(
                    "Завершённая партия не содержит идентификатор победителя.");

            PlayerGameState? finishedWinner = gameState.Players.FirstOrDefault(
                player => player.PlayerId == finishedWinnerId);

            return finishedWinner ?? throw new InvalidOperationException(
                "Победитель завершённой партии отсутствует среди игроков.");
        }

        // Победа проверяется только первым действием фазы конца раунда.
        // В середине раунда набор очков не должен прерывать текущие действия.
        if (gameState.CurrentPhase != GamePhase.RoundEnd)
            return null;

        PlayerGameState[] orderedPlayers = gameState.Players
            .OrderBy(player => player.PlayerId)
            .ToArray();

        if (orderedPlayers.Length is < 2 or > 6)
            throw new InvalidOperationException(
                "Для проверки победы в партии должно быть от двух до шести игроков.");

        if (orderedPlayers.Select(player => player.PlayerId).Distinct().Count() != orderedPlayers.Length)
            throw new InvalidOperationException("В партии обнаружены повторяющиеся идентификаторы игроков.");

        int firstPlayerIndex = Array.FindIndex(
            orderedPlayers,
            player => player.PlayerId == gameState.FirstPlayerId);

        if (firstPlayerIndex < 0)
            throw new InvalidOperationException("Первый игрок не найден.");

        SynchronizePlayerScores(gameState);

        // Обход от первого игрока по часовой стрелке разрешает все ничьи,
        // в том числе когда игроки достигли разных условий победы.
        for (int i = 0; i < orderedPlayers.Length; i++)
        {
            int index = (firstPlayerIndex + i) % orderedPlayers.Length;
            PlayerGameState player = orderedPlayers[index];

            bool hasEnoughPoints = player.VictoryPoints >= player.VictoryPointTarget;
            bool controlsAllPolisStations = player.PolisStationsControlled == 4;

            if (!hasEnoughPoints && !controlsAllPolisStations)
                continue;

            gameState.IsFinished = true;
            gameState.WinnerPlayerId = player.PlayerId;
            return player;
        }

        gameState.WinnerPlayerId = null;
        return null;
    }

    /// <summary>
    /// Восстанавливает счёт из первичных игровых данных: принадлежащих станций
    /// и выполненных заданий. Это защищает от повторного начисления и устаревших
    /// сохранённых счётчиков после загрузки состояния партии.
    /// </summary>
    public static void SynchronizePlayerScores(GameState gameState)
    {
        ArgumentNullException.ThrowIfNull(gameState);

        foreach (PlayerGameState player in gameState.Players)
        {
            int stationPoints = gameState.Stations.Count(
                station => station.OwnerPlayerId == player.PlayerId);

            int completedMissionPoints = player.Missions.CompletedMissionCardIds
                .Distinct(StringComparer.Ordinal)
                .Count();

            player.VictoryPoints = stationPoints + completedMissionPoints;
            player.VictoryPointTarget = string.Equals(
                player.FactionId,
                "redline",
                StringComparison.Ordinal) ? 4 : 5; // test

            player.PolisStationsControlled = gameState.Stations.Count(
                station => station.Type == StationType.Polis &&
                           station.OwnerPlayerId == player.PlayerId);
        }
    }
}
