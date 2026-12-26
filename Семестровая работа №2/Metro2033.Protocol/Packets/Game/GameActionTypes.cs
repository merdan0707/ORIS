namespace Metro2033.Protocol.Packets.Game;

/// <summary>
/// Полный справочник команд игрового протокола и контрактов их payload.
/// Строки без пометки JSON передаются как обычная UTF-8 строка; пустой payload = Array.Empty.
/// </summary>
public static class GameActionTypes
{
    // Фаза 1: события 
    /// <summary>UTF-8 ресурс - выбор налога («Налогообложение»).</summary>
    public const string ChooseTaxResource = "choose-tax-resource";
    /// <summary>JSON { StationId, DefenseMode: army|hero } - защита от общей угрозы.</summary>
    public const string ChooseThreatDefense = "choose-threat-defense";
    /// <summary>UTF-8: grenade | pass - окно W2 общей угрозы.</summary>
    public const string ResolveThreatModifierWindow = "resolve-threat-modifier-window";
    /// <summary>JSON { Resource?, OpponentPlayerId?, StationId?, Choice?, CardId?, DiscardCardId? }.</summary>
    public const string ChooseThreatReward = "choose-threat-reward";
    /// <summary>Пустой payload - пропуск награды, когда выбирать не из чего.</summary>
    public const string SkipThreatReward = "skip-threat-reward";
    /// <summary>JSON { StationId, Resource } - производство станции Полиса.</summary>
    public const string ChoosePolisResource = "choose-polis-resource";
    /// <summary>JSON int StationId - захват по закону «Колонизация».</summary>
    public const string Colonize = "colonize";
    /// <summary>Пустой payload.</summary>
    public const string SkipColonization = "skip-colonization";
    /// <summary>UTF-8 CardId или "skip" - выбор закона Конфедерацией 1905.</summary>
    public const string ChooseLawCard = "choose-law-card";
    /// <summary>JSON bool - голос «за»/«против» всеми голосами.</summary>
    public const string VoteLaw = "vote-law";
    
    // Фаза 2: мобилизация
    /// <summary>JSON int - итоговая сила армии 1..8 (содержание + найм одним решением).</summary>
    public const string Mobilize = "mobilize";

    // Фаза 3: действия армии
    /// <summary>UTF-8: Pigs | Mushrooms | Ammo.</summary>
    public const string GatherResource = "gather-resource";
    /// <summary>Пустой payload - пас армии.</summary>
    public const string EndArmyPhase = "end-army-phase";

    // Фаза 4: движение и действия героя 
    /// <summary>JSON int[] - маршрут из числовых StationId (каждый шаг - соседняя станция).</summary>
    public const string MoveHero = "move-hero";
    /// <summary>JSON { CardId, DiscardCardId? } - покупка с рынка Ганзы.</summary>
    public const string BuyEquipment = "buy-equipment";
    /// <summary>Пустой payload - обновление рынка за 1 патрон (раз в раунд, до покупок).</summary>
    public const string RefreshMarket = "refresh-market";
    /// <summary>Пустой payload - завершить действие покупки.</summary>
    public const string FinishEquipmentPurchase = "finish-equipment-purchase";
    /// <summary>Пустой payload - взять 2 карты заданий (1 патрон + 1 гриб).</summary>
    public const string DrawQuests = "draw-quests";
    /// <summary>UTF-8 CardId - оставить одну из двух карт задания.</summary>
    public const string ChooseQuest = "choose-quest";
    /// <summary>JSON { CardId, TargetPlayerId?, TargetStationId? } - свойство задания.</summary>
    public const string UseMissionAbility = "use-mission-ability";
    /// <summary>JSON { From, To, Amount } - обмен ресурсов на Ганзе.</summary>
    public const string ExchangeResources = "exchange-resources";
    /// <summary>Пустой payload - разведка верхней карты угроз.</summary>
    public const string Scout = "scout";
    /// <summary>UTF-8: Pigs | Mushrooms | Ammo - способность Саши.</summary>
    public const string SashaProduce = "sasha-produce";
    /// <summary>Пустой payload - взрывчатка на станции противника (−2 армии).</summary>
    public const string UseExplosive = "use-explosive";
    /// <summary>Пустой payload - пас героя.</summary>
    public const string EndHeroTurn = "end-hero-turn";
    
    // Бой 
    /// <summary>JSON { StationId, Mode: army|hero, Defense, PaymentResource, UseGrenade? }.</summary>
    public const string AttackStation = "attack-station";
    /// <summary>JSON { TargetPlayerId, PaymentResource }.</summary>
    public const string AttackHero = "attack-hero";
    /// <summary>Пустой payload - захватить станцию после победы.</summary>
    public const string CaptureStation = "capture-station";
    /// <summary>Пустой payload - отказаться от захвата.</summary>
    public const string DeclineStationCapture = "decline-station-capture";
    /// <summary>UTF-8: keep|bottom (СВД), CardId|skip (Артём).</summary>
    public const string ResolveThreatChoice = "resolve-threat-choice";
    /// <summary>UTF-8: army | hero - чем защищать станцию.</summary>
    public const string ChooseBattleDefense = "choose-battle-defense";
    /// <summary>UTF-8: grenade | pass - окно W2 боя между игроками.</summary>
    public const string ResolveCombatModifierWindow = "resolve-combat-modifier-window";
    /// <summary>Пустой payload - взрывчатка в окне W2.</summary>
    public const string UseCombatExplosive = "use-combat-explosive";
    /// <summary>UTF-8 CardId - выбор боевой карты из трёх.</summary>
    public const string SelectBattleCard = "select-battle-card";
    /// <summary>UTF-8 CardId - снаряжение после боя (сброс/передача).</summary>
    public const string ChooseBattleEquipment = "choose-battle-equipment";
    /// <summary>Пустой payload - отказ от необязательного эффекта снаряжения.</summary>
    public const string SkipBattleEquipment = "skip-battle-equipment";

    // Конец раунда 
    /// <summary>UTF-8 CardId - выбор снаряжения при переходе на 2-й этап.</summary>
    public const string ChooseStageEquipment = "choose-stage-equipment";
}