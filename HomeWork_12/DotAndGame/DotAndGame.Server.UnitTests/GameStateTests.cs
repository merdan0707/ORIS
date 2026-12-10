using DotAndGame.Shared;

namespace DotAndGame.Server.UnitTests;

[TestClass]
public class GameStateTests
{
    [TestMethod]
    public void AddPlayer_FirstPlayerReceivesRedColor()
    {
        var gameState = new GameState();

        Player player = gameState.AddPlayer("Alex");

        Assert.AreEqual("#E74C3C", player.Color);
    }

    [TestMethod]
    public void AddPlayer_TwoPlayersReceiveDifferentColors()
    {
        var gameState = new GameState();

        Player first = gameState.AddPlayer("Alex");
        Player second = gameState.AddPlayer("Maria");

        Assert.AreNotEqual(first.Color, second.Color);
    }

    [TestMethod]
    public void AddPoint_PointKeepsPlayersColor()
    {
        var gameState = new GameState();

        Player player = gameState.AddPlayer("Alex");

        GamePoint point = gameState.AddPoint(player.Id, 0.25f, 0.40f);

        Assert.AreEqual(player.Color, point.Color);
    }

    [TestMethod]
    public void AddPoint_PointBelongsToCorrectPlayer()
    {
        var gameState = new GameState();

        Player player = gameState.AddPlayer("Alex");

        GamePoint point = gameState.AddPoint(player.Id, 0.25f, 0.40f);

        Assert.AreEqual(player.Id, point.PlayerId);
    }
    
    [TestMethod]
    public void RemovePlayer_PointsRemainAfterPlayerDisconnects()
    {
        var gameState = new GameState();

        Player first = gameState.AddPlayer("Alex");
        gameState.AddPlayer("Maria");

        gameState.AddPoint(first.Id, 0.25f, 0.40f);

        gameState.RemovePlayer(first.Id);

        GameMessage snapshot = gameState.CreateSnapshot();

        Assert.HasCount(1, snapshot.Players!);
        Assert.HasCount(1, snapshot.Points!);
    }
    
    [TestMethod]
    public void RemovePlayer_PointsRemainWhileOtherPlayersAreConnected()
    {
        var gameState = new GameState();

        Player first = gameState.AddPlayer("Alex");
        Player second = gameState.AddPlayer("Maria");

        gameState.AddPoint(first.Id, 0.25f, 0.40f);
        gameState.AddPoint(second.Id, 0.65f, 0.20f);

        gameState.RemovePlayer(first.Id);

        GameMessage snapshot = gameState.CreateSnapshot();

        Assert.HasCount(1, snapshot.Players!);
        Assert.HasCount(2, snapshot.Points!);
    }
    
    [TestMethod]
    public void RemovePlayer_LastPlayerDisconnects_PointsAreCleared()
    {
        var gameState = new GameState();

        Player player = gameState.AddPlayer("Alex");

        gameState.AddPoint(player.Id, 0.25f, 0.40f);

        gameState.RemovePlayer(player.Id);

        GameMessage snapshot = gameState.CreateSnapshot();

        Assert.IsEmpty(snapshot.Players!);
        Assert.IsEmpty(snapshot.Points!);
    }
    
    [TestMethod]
    public void AddPlayer_AfterSessionReset_NewSessionIsEmpty()
    {
        var gameState = new GameState();

        Player first = gameState.AddPlayer("Alex");
        gameState.AddPoint(first.Id, 0.25f, 0.40f);

        gameState.RemovePlayer(first.Id);

        Player next = gameState.AddPlayer("Ivan");

        GameMessage snapshot = gameState.CreateSnapshot();

        Assert.AreEqual("#E74C3C", next.Color);
        Assert.HasCount(1, snapshot.Players!);
        Assert.IsEmpty(snapshot.Points!);
    }
}