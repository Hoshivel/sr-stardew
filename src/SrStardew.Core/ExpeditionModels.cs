using System;
using System.Collections.Generic;

namespace SrStardew.Core;

/// <summary>
/// Five canonical Shattered Realms heroes available for the 3-of-5 Expedition squad draft.
/// </summary>
public enum HeroId
{
    Baitang = 0, // 白棠 — Frost / Purity
    Chiyan = 1,  // 赤炎 — Flame / Striker
    Shadow = 2,  // 暗影 — Shadow / Erosion
    Qingluo = 3, // 青蘿 — Vine / Venom Ranger
    Cinder = 4,  // 灰燼 — Ash / Phoenix Vanguard
}

/// <summary>
/// Six Stardew-crossover enemy archetypes plus the Act Boss.
/// </summary>
public enum EnemyArchetype
{
    ShadowBrute = 0,
    FrostSlime = 1,
    BriarCrow = 2,
    MagmaSprite = 3,
    VoidSerpent = 4,
    StarColossus = 5,
}

public enum CardElement
{
    Frost = 0,
    Flame = 1,
    Shadow = 2,
    Vine = 3,
    Rift = 4,
    Neutral = 5,
}

public enum CardTargetType
{
    Enemy = 0,
    Tile = 1,
    Ally = 2,
    Self = 3,
}

/// <summary>
/// Twenty-four upgradeable tactical cards (4 signature cards per hero + 4 universal tactical cards).
/// </summary>
public enum CardId
{
    // Baitang (白棠)
    BaitangIceLance = 0,
    BaitangFrostRing = 1,
    BaitangSnowVeil = 2,
    BaitangShatterSpike = 3,

    // Chiyan (赤炎)
    ChiyanBlazeSlash = 4,
    ChiyanEmberArc = 5,
    ChiyanCinderNova = 6,
    ChiyanSunforgedGuard = 7,

    // Shadow (暗影)
    ShadowPhantomCut = 8,
    ShadowBlinkStep = 9,
    ShadowErosionMark = 10,
    ShadowReapExecute = 11,

    // Qingluo (青蘿)
    QingluoBriarShot = 12,
    QingluoTangleSnare = 13,
    QingluoVenomBurst = 14,
    QingluoHighlandAim = 15,

    // Cinder (灰燼)
    CinderAshLance = 16,
    CinderPyreBulwark = 17,
    CinderPhoenixDive = 18,
    CinderKindleSoul = 19,

    // Universal Tactical Cards
    TacticRiftPush = 20,
    TacticStoneBastion = 21,
    TacticStarSurge = 22,
    TacticTidalWave = 23,
}

public enum ConstellationNodeType
{
    Battle = 0,
    Elite = 1,
    RestUpgrade = 2,
    TreasureRelic = 3,
    Boss = 4,
}

public enum ExpeditionPhase
{
    SquadSelect = 0,
    MapNavigation = 1,
    Combat = 2,
    Reward = 3,
    RestSite = 4,
    Victory = 5,
    Defeat = 6,
}

public enum EnemyIntentType
{
    Strike = 0,
    Chill = 1,
    VenomSnare = 2,
    EmberBlast = 3,
    VoidDive = 4,
    ColossusNova = 5,
    Fortify = 6,
}

public sealed record HeroProfile(
    HeroId Id,
    string NameKey,
    string TitleKey,
    string UltNameKey,
    string UltDescKey,
    int MaxHp,
    int MoveRange,
    CardElement PrimaryElement,
    bool StartsWithPhoenixRebirth);

public sealed record CardDefinition(
    CardId Id,
    HeroId? Owner,
    CardElement Element,
    CardTargetType TargetType,
    int Cost,
    int UpgradedCost,
    int Range,
    int BasePower,
    int UpgradedPower,
    int IconIndex,
    string NameKey,
    string DescKey);

public sealed class CardInstance
{
    public int InstanceId { get; set; }
    public CardId CardId { get; set; }
    public bool Upgraded { get; set; }

    public CardDefinition Definition => ExpeditionCatalog.GetCard(CardId);
    public int EffectiveCost => Upgraded ? Definition.UpgradedCost : Definition.Cost;
    public int EffectivePower => Upgraded ? Definition.UpgradedPower : Definition.BasePower;

    public CardInstance Clone() => new()
    {
        InstanceId = InstanceId,
        CardId = CardId,
        Upgraded = Upgraded,
    };
}

/// <summary>
/// Full tactical status bundle shared by Expedition heroes and enemies.
/// Frost triggers Frozen at 3 stacks; Frozen units skip their turn and can be Shattered.
/// </summary>
public sealed class StatusBundle
{
    public const int FreezeThreshold = 3;

    public int Burn { get; set; }
    public int Frost { get; set; }
    public bool Frozen { get; set; }
    public int Poison { get; set; }
    public int Root { get; set; }
    public int Vulnerable { get; set; }
    public bool PhoenixRebirth { get; set; }
    public bool Stunned { get; set; }
    public int Shield { get; set; }

    public bool AddFrost(int stacks)
    {
        if (stacks <= 0)
        {
            return false;
        }

        if (Frozen)
        {
            return false;
        }

        Frost += stacks;
        if (Frost >= FreezeThreshold)
        {
            Frost = 0;
            Frozen = true;
            return true;
        }

        return false;
    }

    public int CleanseNegativeStatuses()
    {
        int removed = 0;
        if (Burn > 0) { Burn = 0; removed++; }
        if (Frost > 0) { Frost = 0; removed++; }
        if (Frozen) { Frozen = false; removed++; }
        if (Poison > 0) { Poison = 0; removed++; }
        if (Root > 0) { Root = 0; removed++; }
        if (Vulnerable > 0) { Vulnerable = 0; removed++; }
        if (Stunned) { Stunned = false; removed++; }
        return removed;
    }

    public void ClearCombatTemporary(bool keepPhoenix)
    {
        Burn = 0;
        Frost = 0;
        Frozen = false;
        Poison = 0;
        Root = 0;
        Vulnerable = 0;
        Stunned = false;
        Shield = 0;
        if (!keepPhoenix)
        {
            PhoenixRebirth = false;
        }
    }

    public StatusBundle Clone() => new()
    {
        Burn = Burn,
        Frost = Frost,
        Frozen = Frozen,
        Poison = Poison,
        Root = Root,
        Vulnerable = Vulnerable,
        PhoenixRebirth = PhoenixRebirth,
        Stunned = Stunned,
        Shield = Shield,
    };
}

public sealed class ExpeditionHero
{
    public HeroId Id { get; set; }
    public int X { get; set; }
    public int Y { get; set; }
    public int Hp { get; set; }
    public int MaxHp { get; set; }
    public int MoveRange { get; set; }
    public int MoveRemaining { get; set; }
    public int UltCharge { get; set; } // 0..100
    public int BonusAttackDamage { get; set; }
    public bool PhoenixTriggeredThisCombat { get; set; }
    public StatusBundle Status { get; set; } = new();

    public bool IsAlive => Hp > 0;
    public bool IsUltReady => IsAlive && UltCharge >= 100;

    public void AddUlt(int delta)
    {
        if (!IsAlive || delta <= 0)
        {
            return;
        }

        UltCharge = Math.Clamp(UltCharge + delta, 0, 100);
    }
}

public sealed class ExpeditionEnemy
{
    public int Id { get; set; }
    public EnemyArchetype Archetype { get; set; }
    public string NameKey { get; set; } = "enemy.0.name";
    public int X { get; set; }
    public int Y { get; set; }
    public int Hp { get; set; }
    public int MaxHp { get; set; }
    public int AttackPower { get; set; }
    public int MoveRange { get; set; }
    public bool IsBoss { get; set; }
    public int BossPhase { get; set; } = 1;
    public EnemyIntentType NextIntent { get; set; } = EnemyIntentType.Strike;
    public StatusBundle Status { get; set; } = new();

    public bool IsAlive => Hp > 0;
}

public sealed record ConstellationNode(
    int Id,
    int Layer,
    ConstellationNodeType NodeType,
    string NameKey,
    int VisualXPercent,
    int VisualYPercent,
    IReadOnlyList<int> NextNodeIds);

public enum ExpeditionReason
{
    Ok = 0,
    WrongPhase = 1,
    InvalidHero = 2,
    HeroDead = 3,
    HeroImmobilized = 4,
    OutOfBounds = 5,
    TileBlocked = 6,
    InsufficientMove = 7,
    InvalidCard = 8,
    InsufficientEnergy = 9,
    OutOfRange = 10,
    InvalidTarget = 11,
    UltNotReady = 12,
    InvalidNode = 13,
    SquadSizeInvalid = 14,
}

public sealed record ExpeditionActionResult(
    bool Accepted,
    ExpeditionReason Reason,
    string Message,
    int DamageDealt,
    bool HighGroundTriggered,
    bool ShatterTriggered,
    bool PhoenixRebirthTriggered,
    IReadOnlyList<Reaction> ReactionsTriggered,
    ExpeditionPhase Phase);

/// <summary>
/// Immutable catalog of the 5 SR Heroes, 24 Upgradeable Cards, 12 Relics, and 10-Node World Tree Constellation.
/// </summary>
public static class ExpeditionCatalog
{
    public const int HeroCount = 5;
    public const int SquadSize = 3;
    public const int CardCount = 24;
    public const int RelicCount = 12;
    public const int ConstellationNodeCount = 10;

    private static readonly HeroProfile[] HeroProfiles =
    {
        new(HeroId.Baitang, "hero.0.name", "hero.0.title", "hero.0.ult_name", "hero.0.ult_desc", 22, 2, CardElement.Frost, false),
        new(HeroId.Chiyan,  "hero.1.name", "hero.1.title", "hero.1.ult_name", "hero.1.ult_desc", 24, 2, CardElement.Flame, false),
        new(HeroId.Shadow,  "hero.2.name", "hero.2.title", "hero.2.ult_name", "hero.2.ult_desc", 20, 3, CardElement.Shadow, false),
        new(HeroId.Qingluo, "hero.3.name", "hero.3.title", "hero.3.ult_name", "hero.3.ult_desc", 21, 2, CardElement.Vine, false),
        new(HeroId.Cinder,  "hero.4.name", "hero.4.title", "hero.4.ult_name", "hero.4.ult_desc", 26, 2, CardElement.Flame, true),
    };

    private static readonly CardDefinition[] Cards =
    {
        // Baitang (0..3)
        new(CardId.BaitangIceLance,     HeroId.Baitang, CardElement.Frost,  CardTargetType.Enemy, 1, 1, 3, 4, 6, 1, "card.0.name",  "card.0.desc"),
        new(CardId.BaitangFrostRing,    HeroId.Baitang, CardElement.Frost,  CardTargetType.Tile,  2, 2, 2, 3, 5, 1, "card.1.name",  "card.1.desc"),
        new(CardId.BaitangSnowVeil,     HeroId.Baitang, CardElement.Frost,  CardTargetType.Ally,  1, 1, 3, 5, 8, 6, "card.2.name",  "card.2.desc"),
        new(CardId.BaitangShatterSpike, HeroId.Baitang, CardElement.Frost,  CardTargetType.Enemy, 1, 1, 3, 4, 6, 1, "card.3.name",  "card.3.desc"),

        // Chiyan (4..7)
        new(CardId.ChiyanBlazeSlash,     HeroId.Chiyan, CardElement.Flame, CardTargetType.Enemy, 1, 1, 1, 5, 8, 0, "card.4.name",  "card.4.desc"),
        new(CardId.ChiyanEmberArc,       HeroId.Chiyan, CardElement.Flame, CardTargetType.Tile,  1, 1, 3, 4, 6, 2, "card.5.name",  "card.5.desc"),
        new(CardId.ChiyanCinderNova,     HeroId.Chiyan, CardElement.Flame, CardTargetType.Tile,  2, 2, 2, 5, 7, 2, "card.6.name",  "card.6.desc"),
        new(CardId.ChiyanSunforgedGuard, HeroId.Chiyan, CardElement.Flame, CardTargetType.Self,  1, 1, 0, 6, 9, 6, "card.7.name",  "card.7.desc"),

        // Shadow (8..11)
        new(CardId.ShadowPhantomCut,  HeroId.Shadow, CardElement.Shadow, CardTargetType.Enemy, 1, 1, 1, 6, 9,  3, "card.8.name",  "card.8.desc"),
        new(CardId.ShadowBlinkStep,   HeroId.Shadow, CardElement.Shadow, CardTargetType.Tile,  1, 0, 3, 3, 5,  5, "card.9.name",  "card.9.desc"),
        new(CardId.ShadowErosionMark, HeroId.Shadow, CardElement.Shadow, CardTargetType.Enemy, 1, 1, 3, 3, 5,  3, "card.10.name", "card.10.desc"),
        new(CardId.ShadowReapExecute, HeroId.Shadow, CardElement.Shadow, CardTargetType.Enemy, 2, 2, 2, 7, 10, 3, "card.11.name", "card.11.desc"),

        // Qingluo (12..15)
        new(CardId.QingluoBriarShot,   HeroId.Qingluo, CardElement.Vine, CardTargetType.Enemy, 1, 1, 4, 4, 6, 4, "card.12.name", "card.12.desc"),
        new(CardId.QingluoTangleSnare, HeroId.Qingluo, CardElement.Vine, CardTargetType.Tile,  1, 1, 3, 3, 4, 4, "card.13.name", "card.13.desc"),
        new(CardId.QingluoVenomBurst,  HeroId.Qingluo, CardElement.Vine, CardTargetType.Enemy, 2, 2, 3, 4, 6, 4, "card.14.name", "card.14.desc"),
        new(CardId.QingluoHighlandAim, HeroId.Qingluo, CardElement.Vine, CardTargetType.Self,  1, 0, 0, 4, 6, 0, "card.15.name", "card.15.desc"),

        // Cinder (16..19)
        new(CardId.CinderAshLance,    HeroId.Cinder, CardElement.Flame, CardTargetType.Enemy, 1, 1, 2, 5, 7, 7, "card.16.name", "card.16.desc"),
        new(CardId.CinderPyreBulwark, HeroId.Cinder, CardElement.Flame, CardTargetType.Ally,  1, 1, 2, 6, 9, 6, "card.17.name", "card.17.desc"),
        new(CardId.CinderPhoenixDive, HeroId.Cinder, CardElement.Flame, CardTargetType.Tile,  2, 2, 3, 5, 8, 7, "card.18.name", "card.18.desc"),
        new(CardId.CinderKindleSoul,  HeroId.Cinder, CardElement.Flame, CardTargetType.Self,  1, 1, 0, 3, 5, 7, "card.19.name", "card.19.desc"),

        // Universal Tactical (20..23)
        new(CardId.TacticRiftPush,     null, CardElement.Rift,    CardTargetType.Enemy, 1, 1, 3, 3, 5, 5, "card.20.name", "card.20.desc"),
        new(CardId.TacticStoneBastion, null, CardElement.Neutral, CardTargetType.Tile,  1, 1, 3, 3, 5, 6, "card.21.name", "card.21.desc"),
        new(CardId.TacticStarSurge,    null, CardElement.Neutral, CardTargetType.Self,  0, 0, 0, 1, 2, 7, "card.22.name", "card.22.desc"),
        new(CardId.TacticTidalWave,    null, CardElement.Frost,   CardTargetType.Tile,  1, 1, 3, 3, 5, 1, "card.23.name", "card.23.desc"),
    };

    private static readonly ConstellationNode[] Constellation =
    {
        new(0, 0, ConstellationNodeType.Battle,        "node.0.name", 50, 90, new[] { 1, 2 }),
        new(1, 1, ConstellationNodeType.Battle,        "node.1.name", 26, 74, new[] { 3, 4 }),
        new(2, 1, ConstellationNodeType.Battle,        "node.2.name", 74, 74, new[] { 4, 5 }),
        new(3, 2, ConstellationNodeType.RestUpgrade,   "node.3.name", 18, 56, new[] { 6 }),
        new(4, 2, ConstellationNodeType.Elite,         "node.4.name", 50, 56, new[] { 6, 7 }),
        new(5, 2, ConstellationNodeType.TreasureRelic, "node.5.name", 82, 56, new[] { 7 }),
        new(6, 3, ConstellationNodeType.Battle,        "node.6.name", 32, 38, new[] { 8 }),
        new(7, 3, ConstellationNodeType.Elite,         "node.7.name", 68, 38, new[] { 8 }),
        new(8, 4, ConstellationNodeType.RestUpgrade,   "node.8.name", 50, 24, new[] { 9 }),
        new(9, 5, ConstellationNodeType.Boss,          "node.9.name", 50, 8,  Array.Empty<int>()),
    };

    public static IReadOnlyList<HeroProfile> GetAllHeroes() => Array.AsReadOnly(HeroProfiles);
    public static IReadOnlyList<CardDefinition> GetAllCards() => Array.AsReadOnly(Cards);
    public static IReadOnlyList<ConstellationNode> GetConstellation() => Array.AsReadOnly(Constellation);

    public static HeroProfile GetHero(HeroId id)
    {
        int idx = (int)id;
        if (idx < 0 || idx >= HeroProfiles.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(id), id, "Unknown hero id.");
        }

        return HeroProfiles[idx];
    }

    public static CardDefinition GetCard(CardId id)
    {
        int idx = (int)id;
        if (idx < 0 || idx >= Cards.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(id), id, "Unknown card id.");
        }

        return Cards[idx];
    }

    public static ConstellationNode GetNode(int nodeId)
    {
        if (nodeId < 0 || nodeId >= Constellation.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(nodeId), nodeId, "Constellation node id out of range.");
        }

        return Constellation[nodeId];
    }

    public static IReadOnlyList<CardId> GetStarterCardsForHero(HeroId hero)
    {
        return hero switch
        {
            HeroId.Baitang => new[] { CardId.BaitangIceLance, CardId.BaitangSnowVeil, CardId.BaitangShatterSpike },
            HeroId.Chiyan  => new[] { CardId.ChiyanBlazeSlash, CardId.ChiyanEmberArc, CardId.ChiyanSunforgedGuard },
            HeroId.Shadow  => new[] { CardId.ShadowPhantomCut, CardId.ShadowBlinkStep, CardId.ShadowErosionMark },
            HeroId.Qingluo => new[] { CardId.QingluoBriarShot, CardId.QingluoTangleSnare, CardId.QingluoHighlandAim },
            HeroId.Cinder  => new[] { CardId.CinderAshLance, CardId.CinderPyreBulwark, CardId.CinderKindleSoul },
            _ => Array.Empty<CardId>(),
        };
    }
}
