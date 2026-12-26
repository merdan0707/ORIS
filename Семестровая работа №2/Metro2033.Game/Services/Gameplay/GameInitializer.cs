using Metro2033.Game.Data;
using Metro2033.Game.Enums;
using Metro2033.Game.Models;
using Metro2033.Game.Models.Map;

namespace Metro2033.Game.Services.Gameplay;

/// <summary>Создаёт полностью подготовленную партию.</summary>
public sealed class GameInitializer
{
    private readonly LoadedGameContent _content;
    private readonly Random _random;

    public GameInitializer(LoadedGameContent content, Random? random = null)
    {
        _content = content ?? throw new ArgumentNullException(nameof(content));
        _random = random ?? Random.Shared;
    }

    /// <summary>Совместимость со старым вызовом (без почты и выбора домашней станции).</summary>
    public GameState Create(
        int gameId,
        IReadOnlyCollection<(int PlayerId, string Nickname, string FactionId, string HeroId)> players)
        => Create(gameId, players
            .Select(p => (p.PlayerId, p.Nickname, string.Empty, p.FactionId, p.HeroId, string.Empty))
            .ToArray());

    public GameState Create(
        int gameId,
        IReadOnlyCollection<(int PlayerId, string Nickname, string Email, string FactionId, string HeroId, string HomeStationSourceId)> players)
    {
        ArgumentNullException.ThrowIfNull(players);
        if (gameId <= 0 || players.Count < RuleOptions.MinPlayers || players.Count > RuleOptions.MaxPlayers)
            throw new ArgumentException("Недопустимое число игроков.", nameof(players));
        if (players.Select(x => x.PlayerId).Distinct().Count() != players.Count ||
            players.Select(x => x.FactionId).Distinct(StringComparer.Ordinal).Count() != players.Count ||
            players.Select(x => x.HeroId).Distinct(StringComparer.Ordinal).Count() != players.Count)
            throw new ArgumentException("Игроки должны иметь уникальные ID, фракции и героев.", nameof(players));

        foreach (var player in players)
        {
            if (player.PlayerId <= 0 || string.IsNullOrWhiteSpace(player.Nickname) ||
                !_content.Factions.ContainsKey(player.FactionId) ||
                !_content.Catalog.Heroes.Any(h => h.Id == player.HeroId))
                throw new ArgumentException("В составе игроков есть некорректные данные.", nameof(players));
        }

        var state = new GameState
        {
            GameId = gameId,
            RoundNumber = 1,
            RoundTrackIndex = 0,
            CurrentPhase = GamePhase.Mobilization,   // события стартового деления уже применены ниже
            FirstPlayerId = players.First().PlayerId,
            CurrentPlayerId = players.First().PlayerId,
            Stations = _content.Stations.Select(CloneStation).ToList(),
            Connections = _content.Connections.Select(CloneConnection).ToList()
        };

        var equipmentDeck = new EquipmentDeckService(_random);
        var missionDeck = new MissionDeckService(_random);
        var threatDeck = new ThreatDeckService(_random);
        var market = new EquipmentMarketService(equipmentDeck, new HeroEquipmentService());

        if (!equipmentDeck.TryInitializeDeck(state, _content.Equipment, new EquipmentCatalogService()) ||
            !missionDeck.TryInitializeDeck(state, _content.Missions) ||
            !threatDeck.TryInitializeDeck(state, _content.FirstStageThreats, new ThreatCatalogService(), secondStage: false) ||
            !threatDeck.TryInitializeDeck(state.SecondStageThreatDeck, _content.SecondStageThreats, new ThreatCatalogService()))
            throw new InvalidOperationException("Не удалось подготовить игровые колоды.");

        state.LawDrawPile = _content.Catalog.Laws.Select(x => x.Id).ToList();
        Shuffle(state.LawDrawPile);

        foreach (var setup in players)
        {
            FactionDefinition faction = _content.Factions[setup.FactionId];
            var hero = _content.Catalog.Heroes.Single(x => x.Id == setup.HeroId);

            // фигурка ставится на ЛЮБУЮ домашнюю станцию фракции (выбор игрока).
            int startStationId = faction.HomeStationIds[0];
            if (!string.IsNullOrWhiteSpace(setup.HomeStationSourceId) &&
                _content.StationIds.TryGetValue(setup.HomeStationSourceId, out int chosen) &&
                faction.HomeStationIds.Contains(chosen))
                startStationId = chosen;

            var player = new PlayerGameState
            {
                PlayerId = setup.PlayerId,
                Nickname = setup.Nickname,
                Email = setup.Email,
                FactionId = faction.FactionId,
                FactionName = faction.Name,
                FactionAbility = _content.Catalog.Factions.Single(x => x.Id == faction.FactionId).Ability,
                VictoryPoints = 3,
                VictoryPointTarget = setup.FactionId == "redline" ? 4 : 5, //test
                ArmyStrength = 2 + faction.StartingArmyBonus,
                Ammo = 0,
                Pigs = 0,
                Mushrooms = 0,
                Hero = new HeroState
                {
                    HeroId = hero.Id,
                    HeroName = hero.Name,
                    AbilityDescription = hero.Ability,
                    Strength = hero.Strength,
                    Speed = hero.Speed,
                    CurrentStationId = startStationId
                }
            };

            foreach (var bonus in faction.StartingResources)
                AddResource(player, bonus.Key, bonus.Value);

            foreach (int homeStationId in faction.HomeStationIds)
            {
                Station home = state.Stations.Single(s => s.StationId == homeStationId);
                if (home.OwnerPlayerId.HasValue)
                    throw new InvalidOperationException("Домашняя станция уже принадлежит другому игроку.");
                home.OwnerPlayerId = player.PlayerId;
            }

            state.Players.Add(player);
        }

        // территории невыбранных фракций выключаются из игры.
        ZoneRules.ApplyToBoard(state);

        // Стартовое деление: каждая домашняя станция производит свой ресурс дважды.
        var startingProduction = new StationProductionService();
        foreach (var production in _content.Catalog.RoundTrack.StartCell.Produce)
        {
            ResourceType? resource = GameContentLoader.ParseResource(production.Key);
            if (resource is null || production.Value <= 0) continue;
            startingProduction.ProduceResources(state, new[] { resource.Value },
                multiplier: production.Value, homeStationsOnly: true);
        }

        // Стартовые карточные бонусы берутся из уже перемешанных колод.
        foreach (PlayerGameState player in state.Players)
        {
            FactionDefinition faction = _content.Factions[player.FactionId];
            if (faction.StartingEquipmentCardIds.Count > 0 &&
                equipmentDeck.TryDrawCards(state.EquipmentDeck, 1, out List<string> equipment))
                player.EquipmentCardIds.AddRange(equipment);
            if (faction.StartingMissionCardIds.Count > 0 &&
                missionDeck.TryDrawCards(state.MissionDeck, 1, out List<string> missions))
                player.Missions.ActiveMissionCardIds.AddRange(missions);
        }

        if (!market.TryInitializeMarket(state))
            throw new InvalidOperationException("Не удалось сформировать рынок Ганзы.");

        VictoryService.SynchronizePlayerScores(state);
        state.LastEventMessage = "Партия началась. Стартовое производство получено, рынок Ганзы открыт.";
        return state;
    }

    private void Shuffle<T>(IList<T> items)
    {
        for (int i = items.Count - 1; i > 0; i--)
        {
            int j = _random.Next(i + 1);
            (items[i], items[j]) = (items[j], items[i]);
        }
    }

    private static void AddResource(PlayerGameState player, ResourceType type, int amount)
    {
        switch (type)
        {
            case ResourceType.Pigs: player.Pigs += amount; break;
            case ResourceType.Mushrooms: player.Mushrooms += amount; break;
            case ResourceType.Ammo: player.Ammo += amount; break;
            default: throw new ArgumentOutOfRangeException(nameof(type));
        }
    }

    private static Station CloneStation(Station source) => new()
    {
        StationId = source.StationId,
        SourceId = source.SourceId,
        Name = source.Name,
        LineColor = source.LineColor,
        IsSimple = source.IsSimple,
        IsTerminal = source.IsTerminal,
        Type = source.Type,
        IsHomeStation = source.IsHomeStation,
        FactionId = source.FactionId,
        Zones = source.Zones.ToList(),
        IsInPlay = true,
        ProducedResource = source.ProducedResource
    };

    private static StationConnection CloneConnection(StationConnection source) => new()
    {
        FromStationId = source.FromStationId,
        ToStationId = source.ToStationId,
        Type = source.Type
    };
}