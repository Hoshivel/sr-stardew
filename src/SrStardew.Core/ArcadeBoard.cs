using System;
using System.Collections.Generic;
using System.Linq;

namespace SrStardew.Core;

public enum Rune
{
    Flame = 0,
    Frost = 1,
    Wall = 2,
    Vine = 3,
    Rift = 4,
}

public enum Direction
{
    North = 0,
    East = 1,
    South = 2,
    West = 3,
}

public enum Tile
{
    Floor = 0,
    Grass = 1,
    Water = 2,
    Ice = 3,
    Wall = 4,
    Vine = 5,
    BurningVine = 6,
    Fire = 7,
    Steam = 8,
    Chasm = 9,
}

public enum Reaction
{
    WildfireSpread = 0,
    VineBurnDetonation = 1,
    FrostFreezeShatter = 2,
    SteamCloud = 3,
    RiftChasmKill = 4,
    RiftWallSlam = 5,
}

public enum GameMode
{
    Puzzle = 0,
    Endless = 1,
}

public enum GameStatus
{
    Playing = 0,
    Won = 1,
    Lost = 2,
    Draft = 3,
}

public enum Relic
{
    WildfireBoost = 0,
    PermafrostShatter = 1,
    SwiftAction = 2,
    DeepKnockback = 3,
    LuckyStar = 4,
    BonusShard = 5,
}

public enum DailyLuckTier
{
    Unlucky = 0,
    Neutral = 1,
    Lucky = 2,
    VeryLucky = 3,
}

public sealed class Enemy
{
    public int Id { get; set; }
    public string Name { get; set; } = "Enemy";
    public int X { get; set; }
    public int Y { get; set; }
    public int Hp { get; set; }
    public int MaxHp { get; set; }
    public bool Frozen { get; set; }
    public int FrostStacks { get; set; }
    public bool VineBound { get; set; }
    public bool Burning { get; set; }
    public bool Stunned { get; set; }

    public bool IsAlive => Hp > 0;

    public Enemy Clone() => new()
    {
        Id = Id,
        Name = Name,
        X = X,
        Y = Y,
        Hp = Hp,
        MaxHp = MaxHp,
        Frozen = Frozen,
        FrostStacks = FrostStacks,
        VineBound = VineBound,
        Burning = Burning,
        Stunned = Stunned,
    };
}

public sealed record ReactionEvent(
    Reaction Reaction,
    int X,
    int Y,
    string Detail,
    int Damage,
    int BonusScore);

public sealed record MoveResult(
    bool Accepted,
    string Message,
    IReadOnlyList<ReactionEvent> Reactions,
    int ScoreGained,
    int EnemiesDefeated,
    GameStatus Status);

public sealed record PuzzleInfo(
    int Index,
    string Id,
    string NameKey,
    int ParMoves,
    int MaxMoves,
    Reaction TargetReaction,
    IReadOnlyList<Rune> StartingHand);

/// <summary>
/// Standalone, deterministic 6x6 elemental chain board ("Shattered Astrolabe").
/// Contains zero game-engine dependencies and is shared between unit tests and the SMAPI mod.
/// </summary>
public sealed class ArcadeBoard
{
    public const int Size = 6;
    public const int PuzzleCount = 6;
    public const int BaseEndlessActionPoints = 4;
    public const int BaseKnockbackDistance = 2;
    public const int FrostFreezeThreshold = 2;
    public const double MinDailyLuck = -0.1;
    public const double MaxDailyLuck = 0.1;

    private static readonly (int Dx, int Dy)[] CardinalDirs =
    {
        (0, -1), // North
        (1, 0),  // East
        (0, 1),  // South
        (-1, 0), // West
    };

    private static readonly Rune[] AllRunes =
    {
        Rune.Flame,
        Rune.Frost,
        Rune.Wall,
        Rune.Vine,
        Rune.Rift,
    };

    private static readonly Relic[] AllRelics =
    {
        Relic.WildfireBoost,
        Relic.PermafrostShatter,
        Relic.SwiftAction,
        Relic.DeepKnockback,
        Relic.LuckyStar,
        Relic.BonusShard,
    };

    private static readonly PuzzleInfo[] PuzzleCatalog =
    {
        new(0, "wildfire", "puzzle.0.name", ParMoves: 1, MaxMoves: 2, Reaction.WildfireSpread, new[] { Rune.Flame }),
        new(1, "vine_detonate", "puzzle.1.name", ParMoves: 2, MaxMoves: 3, Reaction.VineBurnDetonation, new[] { Rune.Vine, Rune.Flame }),
        new(2, "frost_shatter", "puzzle.2.name", ParMoves: 2, MaxMoves: 3, Reaction.FrostFreezeShatter, new[] { Rune.Frost }),
        new(3, "steam_cloud", "puzzle.3.name", ParMoves: 1, MaxMoves: 2, Reaction.SteamCloud, new[] { Rune.Flame }),
        new(4, "rift_chasm", "puzzle.4.name", ParMoves: 1, MaxMoves: 2, Reaction.RiftChasmKill, new[] { Rune.Rift }),
        new(5, "rift_wall_slam", "puzzle.5.name", ParMoves: 2, MaxMoves: 3, Reaction.RiftWallSlam, new[] { Rune.Wall, Rune.Rift }),
    };

    private readonly Tile[,] _tiles = new Tile[Size, Size];
    private readonly List<Enemy> _enemies = new();
    private readonly List<ReactionEvent> _eventLog = new();
    private readonly Dictionary<Reaction, int> _reactionCounts = new();
    private readonly Dictionary<Relic, int> _relics = new();
    private readonly List<Relic> _draftChoices = new();
    private readonly int[] _puzzleStars = new int[PuzzleCount];

    private Random _rng = new(1);
    private int _nextEnemyId = 1;

    public GameMode Mode { get; private set; } = GameMode.Puzzle;
    public GameStatus Status { get; private set; } = GameStatus.Playing;
    public Rune SelectedRune { get; set; } = Rune.Flame;
    public Direction CurrentDirection { get; set; } = Direction.East;

    public int CurrentPuzzleIndex { get; private set; }
    public int MovesUsed { get; private set; }
    public int PuzzleParMoves { get; private set; }
    public int PuzzleMaxMoves { get; private set; }

    public int BaseSeed { get; private set; } = 1;
    public int EffectiveSeed { get; private set; } = 1;
    public double DailyLuck { get; private set; }

    public int Wave { get; private set; } = 1;
    public int ActionPoints { get; private set; }
    public int MaxActionPoints { get; private set; } = BaseEndlessActionPoints;
    public int Score { get; private set; }
    public int Combo { get; private set; }
    public int MaxCombo { get; private set; }
    public int BonusShards { get; private set; }
    public int ScoreMultiplierPercent { get; private set; }
    public int LastStarsEarned { get; private set; }

    public IReadOnlyList<Enemy> Enemies => _enemies;
    public IReadOnlyList<ReactionEvent> EventLog => _eventLog;
    public IReadOnlyList<Relic> DraftChoices => _draftChoices;
    public IReadOnlyDictionary<Reaction, int> ReactionsTriggered => _reactionCounts;
    public IReadOnlyDictionary<Relic, int> ActiveRelics => _relics;
    public IReadOnlyList<int> PuzzleStars => _puzzleStars;

    public int TotalReactionsTriggered => _reactionCounts.Values.Sum();
    public int AliveEnemyCount => _enemies.Count(e => e.IsAlive);

    public int WildfireBoostStacks => GetRelicCount(Relic.WildfireBoost);
    public int PermafrostStacks => GetRelicCount(Relic.PermafrostShatter);
    public int SwiftActionStacks => GetRelicCount(Relic.SwiftAction);
    public int DeepKnockbackStacks => GetRelicCount(Relic.DeepKnockback);
    public int LuckyStarStacks => GetRelicCount(Relic.LuckyStar);

    public PuzzleInfo CurrentPuzzleInfo => PuzzleCatalog[CurrentPuzzleIndex];

    public ArcadeBoard()
    {
        LoadPuzzle(0);
    }

    public static IReadOnlyList<PuzzleInfo> GetPuzzleCatalog() => PuzzleCatalog;

    public static PuzzleInfo GetPuzzleInfo(int index)
    {
        if (index < 0 || index >= PuzzleCount)
        {
            throw new ArgumentOutOfRangeException(nameof(index), index, $"Puzzle index must be between 0 and {PuzzleCount - 1}.");
        }

        return PuzzleCatalog[index];
    }

    public static double ClampDailyLuck(double dailyLuck)
    {
        if (double.IsNaN(dailyLuck) || double.IsInfinity(dailyLuck))
        {
            return 0.0;
        }

        return Math.Clamp(dailyLuck, MinDailyLuck, MaxDailyLuck);
    }

    public static DailyLuckTier GetDailyLuckTier(double dailyLuck)
    {
        double clamped = ClampDailyLuck(dailyLuck);
        if (clamped <= -0.02)
        {
            return DailyLuckTier.Unlucky;
        }

        if (clamped < 0.02)
        {
            return DailyLuckTier.Neutral;
        }

        if (clamped < 0.07)
        {
            return DailyLuckTier.Lucky;
        }

        return DailyLuckTier.VeryLucky;
    }

    public static int ComputeDailyLuckSeedOffset(double dailyLuck)
    {
        double clamped = ClampDailyLuck(dailyLuck);
        int basisPoints = (int)Math.Round(clamped * 1000.0);
        return unchecked((basisPoints + 101) * 7919);
    }

    public static int ComputeEffectiveSeed(int baseSeed, double dailyLuck)
    {
        return unchecked(baseSeed * 397 ^ ComputeDailyLuckSeedOffset(dailyLuck));
    }

    public static int ComputeDailyLuckBonusScore(double dailyLuck)
    {
        return GetDailyLuckTier(dailyLuck) switch
        {
            DailyLuckTier.Lucky => 5,
            DailyLuckTier.VeryLucky => 10,
            _ => 0,
        };
    }

    public static bool IsInBounds(int x, int y) => x >= 0 && x < Size && y >= 0 && y < Size;

    public static (int Dx, int Dy) GetDirectionVector(Direction direction)
    {
        if (!Enum.IsDefined(typeof(Direction), direction))
        {
            throw new ArgumentOutOfRangeException(nameof(direction), direction, "Unknown direction.");
        }

        return CardinalDirs[(int)direction];
    }

    public Tile GetTile(int x, int y)
    {
        if (x < 0 || x >= Size)
        {
            throw new ArgumentOutOfRangeException(nameof(x), x, "X coordinate is outside the 6x6 board.");
        }

        if (y < 0 || y >= Size)
        {
            throw new ArgumentOutOfRangeException(nameof(y), y, "Y coordinate is outside the 6x6 board.");
        }

        return _tiles[x, y];
    }

    public Enemy? GetEnemyAt(int x, int y)
    {
        for (int i = 0; i < _enemies.Count; i++)
        {
            Enemy e = _enemies[i];
            if (e.IsAlive && e.X == x && e.Y == y)
            {
                return e;
            }
        }

        return null;
    }

    public int GetReactionCount(Reaction reaction) =>
        _reactionCounts.TryGetValue(reaction, out int count) ? count : 0;

    public int GetRelicCount(Relic relic) =>
        _relics.TryGetValue(relic, out int count) ? count : 0;

    public IReadOnlyList<Rune> GetAvailableRunes()
    {
        if (Mode == GameMode.Endless)
        {
            return AllRunes;
        }

        return PuzzleCatalog[CurrentPuzzleIndex].StartingHand;
    }

    public void RotateDirection(int delta = 1)
    {
        int next = (((int)CurrentDirection + delta) % 4 + 4) % 4;
        CurrentDirection = (Direction)next;
    }

    /// <summary>
    /// Loads one of the six handcrafted 1-2 move puzzles. Daily luck never alters puzzle layouts
    /// so every puzzle remains strictly solvable under all conditions.
    /// </summary>
    public void LoadPuzzle(int puzzleIndex)
    {
        if (puzzleIndex < 0 || puzzleIndex >= PuzzleCount)
        {
            throw new ArgumentOutOfRangeException(nameof(puzzleIndex), puzzleIndex, $"Puzzle index must be between 0 and {PuzzleCount - 1}.");
        }

        ClearBoardState();
        Mode = GameMode.Puzzle;
        CurrentPuzzleIndex = puzzleIndex;
        Status = GameStatus.Playing;
        MovesUsed = 0;
        LastStarsEarned = 0;
        Wave = 1;
        Score = 0;
        Combo = 0;
        MaxCombo = 0;
        BonusShards = 0;
        ScoreMultiplierPercent = 0;
        MaxActionPoints = PuzzleCatalog[puzzleIndex].MaxMoves;
        ActionPoints = MaxActionPoints;
        PuzzleParMoves = PuzzleCatalog[puzzleIndex].ParMoves;
        PuzzleMaxMoves = PuzzleCatalog[puzzleIndex].MaxMoves;
        SelectedRune = PuzzleCatalog[puzzleIndex].StartingHand[0];
        CurrentDirection = Direction.East;

        switch (puzzleIndex)
        {
            case 0: // WildfireSpread (1 move): Flame at (1,2) spreads across grass to defeat enemy at (4,3).
                SetTile(1, 2, Tile.Grass);
                SetTile(2, 2, Tile.Grass);
                SetTile(3, 2, Tile.Grass);
                SetTile(3, 3, Tile.Grass);
                SetTile(4, 3, Tile.Grass);
                AddEnemy("Bramble Slime", 4, 3, 3);
                break;

            case 1: // VineBurnDetonation (2 moves): Vine at (2,2) binds cluster, Flame at (2,2) detonates AoE.
                AddEnemy("Ash Imp", 2, 2, 5);
                AddEnemy("Cinder Moth", 3, 2, 4);
                AddEnemy("Root Sprite", 2, 3, 4);
                break;

            case 2: // FrostFreezeShatter (2 moves): Frost at (2,2) freezes (and turns water to ice), second Frost shatters.
                SetTile(1, 2, Tile.Water);
                SetTile(3, 2, Tile.Water);
                AddEnemy("Ember Golem", 2, 2, 6);
                break;

            case 3: // SteamCloud (1 move): Flame at (2,2) vaporizes connected water/ice into damaging steam cloud.
                SetTile(1, 2, Tile.Ice);
                SetTile(2, 2, Tile.Water);
                SetTile(3, 2, Tile.Water);
                SetTile(2, 3, Tile.Water);
                SetTile(3, 3, Tile.Water);
                AddEnemy("Tide Wisp", 2, 2, 3);
                AddEnemy("Reed Crab", 3, 2, 2);
                break;

            case 4: // RiftChasmKill (1 move): Rift East at (2,2) knocks high-HP brute into chasm at (4,2).
                SetTile(4, 2, Tile.Chasm);
                SetTile(5, 2, Tile.Chasm);
                AddEnemy("Stone Brute", 2, 2, 8);
                break;

            case 5: // RiftWallSlam (2 moves): Wall at (4,2), then Rift East at (2,2) slams enemy into wall.
                AddEnemy("Iron Hound", 2, 2, 4);
                break;
        }
    }

    public void ResetCurrent()
    {
        if (Mode == GameMode.Puzzle)
        {
            LoadPuzzle(CurrentPuzzleIndex);
        }
        else
        {
            StartEndless(BaseSeed, DailyLuck);
        }
    }

    /// <summary>
    /// Starts a deterministic Endless Saloon Arcade run seeded by <paramref name="baseSeed"/> and Stardew <paramref name="dailyLuck"/>.
    /// </summary>
    public void StartEndless(int baseSeed, double dailyLuck = 0.0)
    {
        ClearBoardState();
        Mode = GameMode.Endless;
        BaseSeed = baseSeed;
        DailyLuck = ClampDailyLuck(dailyLuck);
        EffectiveSeed = ComputeEffectiveSeed(baseSeed, DailyLuck);
        _rng = new Random(EffectiveSeed);

        Wave = 1;
        Score = 0;
        Combo = 0;
        MaxCombo = 0;
        BonusShards = 0;
        ScoreMultiplierPercent = 0;
        LastStarsEarned = 0;
        MaxActionPoints = BaseEndlessActionPoints;
        ActionPoints = MaxActionPoints;
        MovesUsed = 0;
        SelectedRune = Rune.Flame;
        CurrentDirection = Direction.East;
        Status = GameStatus.Playing;

        GenerateEndlessWave(Wave);
    }

    /// <summary>
    /// Applies a rune at <paramref name="x"/>, <paramref name="y"/> using the currently selected direction.
    /// </summary>
    public MoveResult ApplyRune(Rune rune, int x, int y) => ApplyRune(rune, x, y, CurrentDirection);

    /// <summary>
    /// Applies a rune at <paramref name="x"/>, <paramref name="y"/> with an explicit direction for <see cref="Rune.Rift"/>.
    /// </summary>
    public MoveResult ApplyRune(Rune rune, int x, int y, Direction direction)
    {
        if (Status != GameStatus.Playing)
        {
            return Rejected($"Cannot cast while game status is {Status}.");
        }

        if (!Enum.IsDefined(typeof(Rune), rune))
        {
            return Rejected($"Unknown rune value: {rune}.");
        }

        if (rune == Rune.Rift && !Enum.IsDefined(typeof(Direction), direction))
        {
            return Rejected($"Unknown direction value: {direction}.");
        }

        if (!IsInBounds(x, y))
        {
            return Rejected("Target tile is out of bounds.");
        }

        if (Mode == GameMode.Puzzle && !PuzzleCatalog[CurrentPuzzleIndex].StartingHand.Contains(rune))
        {
            return Rejected($"Rune {rune} is not available in this puzzle.");
        }

        if (ActionPoints <= 0)
        {
            return Rejected("No action points remaining.");
        }

        // Validate target tile before consuming a move or AP.
        Tile targetTile = _tiles[x, y];
        if (rune == Rune.Wall)
        {
            if (targetTile == Tile.Wall || targetTile == Tile.Chasm || GetEnemyAt(x, y) != null)
            {
                return Rejected("Cannot raise a wall on an occupied wall, chasm, or enemy tile.");
            }
        }
        else if (rune == Rune.Rift)
        {
            if (GetEnemyAt(x, y) == null)
            {
                return Rejected("Rift requires an enemy on the target tile.");
            }
        }

        SelectedRune = rune;
        if (Enum.IsDefined(typeof(Direction), direction))
        {
            CurrentDirection = direction;
        }

        MovesUsed++;
        ActionPoints--;

        int aliveBefore = AliveEnemyCount;
        var moveReactions = new List<ReactionEvent>();

        switch (rune)
        {
            case Rune.Flame:
                ResolveFlame(x, y, moveReactions);
                break;
            case Rune.Frost:
                ResolveFrost(x, y, moveReactions);
                break;
            case Rune.Wall:
                _tiles[x, y] = Tile.Wall;
                break;
            case Rune.Vine:
                ResolveVine(x, y, moveReactions);
                break;
            case Rune.Rift:
                ResolveRift(x, y, direction, moveReactions);
                break;
        }

        int defeated = Math.Max(0, aliveBefore - AliveEnemyCount);

        // Update combo and score counters.
        int moveScore = 0;
        if (moveReactions.Count > 0)
        {
            Combo += moveReactions.Count;
            if (Combo > MaxCombo)
            {
                MaxCombo = Combo;
            }

            foreach (ReactionEvent ev in moveReactions)
            {
                moveScore += ev.BonusScore;
                _eventLog.Add(ev);
                _reactionCounts[ev.Reaction] = GetReactionCount(ev.Reaction) + 1;
            }
        }
        else
        {
            Combo = 0;
        }

        moveScore += defeated * 25;
        int scaledScore = ApplyScoreMultiplier(moveScore);
        Score += scaledScore;

        // Evaluate win, wave clear, or defeat transitions.
        if (AliveEnemyCount == 0)
        {
            if (Mode == GameMode.Puzzle)
            {
                Status = GameStatus.Won;
                LastStarsEarned = ComputePuzzleStars(MovesUsed, PuzzleParMoves);
                if (LastStarsEarned > _puzzleStars[CurrentPuzzleIndex])
                {
                    _puzzleStars[CurrentPuzzleIndex] = LastStarsEarned;
                }
            }
            else
            {
                int waveBonus = 50 * Wave + ComputeDailyLuckBonusScore(DailyLuck);
                Score += ApplyScoreMultiplier(waveBonus);
                BonusShards += 1;

                // Daily luck gently increases bonus shard drop chance without unbalancing base play.
                double shardChance = Math.Clamp(0.35 + DailyLuck * 3.0, 0.05, 0.65);
                if (_rng.NextDouble() < shardChance)
                {
                    BonusShards += 1;
                }

                PrepareRelicDraft();
                Status = GameStatus.Draft;
            }
        }
        else if (ActionPoints <= 0)
        {
            Status = GameStatus.Lost;
        }

        string message = moveReactions.Count > 0
            ? string.Join(", ", moveReactions.Select(r => r.Reaction.ToString()))
            : $"{rune} applied at ({x},{y})";

        return new MoveResult(true, message, moveReactions, scaledScore, defeated, Status);
    }

    /// <summary>
    /// Selects one of the three offered relics during the Endless Draft phase and starts the next wave.
    /// </summary>
    public bool PickRelic(int choiceIndex)
    {
        if (Mode != GameMode.Endless || Status != GameStatus.Draft)
        {
            return false;
        }

        if (choiceIndex < 0 || choiceIndex >= _draftChoices.Count)
        {
            return false;
        }

        Relic chosen = _draftChoices[choiceIndex];
        _relics[chosen] = GetRelicCount(chosen) + 1;

        switch (chosen)
        {
            case Relic.SwiftAction:
                MaxActionPoints = BaseEndlessActionPoints + SwiftActionStacks;
                break;
            case Relic.LuckyStar:
                ScoreMultiplierPercent += 15;
                BonusShards += 2;
                break;
            case Relic.BonusShard:
                Score += ApplyScoreMultiplier(100);
                BonusShards += 3;
                break;
        }

        _draftChoices.Clear();
        Wave++;
        MaxActionPoints = BaseEndlessActionPoints + SwiftActionStacks;
        ActionPoints = MaxActionPoints;
        MovesUsed = 0;
        Status = GameStatus.Playing;
        GenerateEndlessWave(Wave);
        return true;
    }

    public static int ComputePuzzleStars(int movesUsed, int parMoves)
    {
        if (movesUsed <= parMoves)
        {
            return 3;
        }

        if (movesUsed <= parMoves + 1)
        {
            return 2;
        }

        return 1;
    }

    public void SetPuzzleStars(int puzzleIndex, int stars)
    {
        if (puzzleIndex < 0 || puzzleIndex >= PuzzleCount)
        {
            return;
        }

        int clamped = Math.Clamp(stars, 0, 3);
        if (clamped > _puzzleStars[puzzleIndex])
        {
            _puzzleStars[puzzleIndex] = clamped;
        }
    }

    private void ClearBoardState()
    {
        for (int y = 0; y < Size; y++)
        {
            for (int x = 0; x < Size; x++)
            {
                _tiles[x, y] = Tile.Floor;
            }
        }

        _enemies.Clear();
        _eventLog.Clear();
        _reactionCounts.Clear();
        _relics.Clear();
        _draftChoices.Clear();
        _nextEnemyId = 1;
    }

    private void SetTile(int x, int y, Tile tile)
    {
        if (IsInBounds(x, y))
        {
            _tiles[x, y] = tile;
        }
    }

    private Enemy AddEnemy(string name, int x, int y, int hp)
    {
        var enemy = new Enemy
        {
            Id = _nextEnemyId++,
            Name = name,
            X = x,
            Y = y,
            Hp = hp,
            MaxHp = hp,
        };
        _enemies.Add(enemy);
        return enemy;
    }

    private MoveResult Rejected(string message) =>
        new(false, message, Array.Empty<ReactionEvent>(), 0, 0, Status);

    private int ApplyScoreMultiplier(int baseScore)
    {
        if (baseScore <= 0)
        {
            return 0;
        }

        return (int)Math.Round(baseScore * (100.0 + ScoreMultiplierPercent) / 100.0);
    }

    private void ResolveFlame(int x, int y, List<ReactionEvent> reactions)
    {
        Tile tile = _tiles[x, y];
        Enemy? target = GetEnemyAt(x, y);

        // Flame meeting Water or Ice vaporizes connected tiles into a SteamCloud.
        if (tile == Tile.Water || tile == Tile.Ice)
        {
            TriggerSteamCloud(x, y, new[] { Tile.Water, Tile.Ice }, 3 + WildfireBoostStacks, reactions);
            return;
        }

        // Flame hitting a Vine tile or a VineBound enemy triggers VineBurnDetonation once and consumes it into Fire.
        if (tile == Tile.Vine || tile == Tile.BurningVine || (target != null && target.VineBound))
        {
            TriggerVineBurnDetonation(x, y, reactions);
            return;
        }

        // Flame hitting Grass triggers BFS WildfireSpread across connected Grass/Vine tiles.
        if (tile == Tile.Grass)
        {
            TriggerWildfireSpread(x, y, reactions);
            return;
        }

        // Standard Flame impact on Floor/Fire/Steam/Chasm.
        if (tile == Tile.Floor)
        {
            _tiles[x, y] = Tile.Fire;
        }

        if (target != null)
        {
            if (target.Frozen)
            {
                target.Frozen = false;
                target.FrostStacks = 0;
                _tiles[x, y] = Tile.Steam;
                int dmg = DealDamage(target, 3 + WildfireBoostStacks);
                reactions.Add(new ReactionEvent(
                    Reaction.SteamCloud,
                    x,
                    y,
                    "Flame melted a frozen foe into steam.",
                    dmg,
                    40));
            }
            else
            {
                target.Burning = true;
                DealDamage(target, 2 + WildfireBoostStacks);
            }
        }
    }

    private void TriggerVineBurnDetonation(int x, int y, List<ReactionEvent> reactions)
    {
        int detonateDmg = 4 + WildfireBoostStacks * 2;
        // Downgrade to plain Fire so subsequent Flame casts cannot re-farm VineBurnDetonation.
        _tiles[x, y] = Tile.Fire;
        int totalDmg = 0;

        for (int i = 0; i < _enemies.Count; i++)
        {
            Enemy e = _enemies[i];
            if (!e.IsAlive)
            {
                continue;
            }

            if (Math.Abs(e.X - x) <= 1 && Math.Abs(e.Y - y) <= 1)
            {
                e.VineBound = false;
                e.Burning = true;
                e.Frozen = false;
                e.FrostStacks = 0;
                totalDmg += DealDamage(e, detonateDmg);
            }
        }

        reactions.Add(new ReactionEvent(
            Reaction.VineBurnDetonation,
            x,
            y,
            $"Vine burst dealt {detonateDmg} AoE damage.",
            totalDmg,
            55));

        // If neighboring Grass is attached, continue spreading wildfire outward.
        for (int d = 0; d < CardinalDirs.Length; d++)
        {
            int nx = x + CardinalDirs[d].Dx;
            int ny = y + CardinalDirs[d].Dy;
            if (IsInBounds(nx, ny) && _tiles[nx, ny] == Tile.Grass)
            {
                TriggerWildfireSpread(nx, ny, reactions);
            }
        }
    }

    private void TriggerWildfireSpread(int startX, int startY, List<ReactionEvent> reactions)
    {
        var queue = new Queue<(int X, int Y)>();
        var visited = new HashSet<(int X, int Y)>();
        queue.Enqueue((startX, startY));
        visited.Add((startX, startY));

        int burnedTiles = 0;
        int totalDamage = 0;
        int spreadDamage = 3 + WildfireBoostStacks * 2;
        const int maxTiles = 16;

        while (queue.Count > 0 && burnedTiles < maxTiles)
        {
            (int cx, int cy) = queue.Dequeue();
            Tile t = _tiles[cx, cy];
            if (t != Tile.Grass && t != Tile.Vine)
            {
                continue;
            }

            _tiles[cx, cy] = t == Tile.Vine ? Tile.BurningVine : Tile.Fire;
            burnedTiles++;

            Enemy? e = GetEnemyAt(cx, cy);
            if (e != null)
            {
                e.Burning = true;
                e.Frozen = false;
                e.FrostStacks = 0;
                if (e.VineBound)
                {
                    e.VineBound = false;
                }

                totalDamage += DealDamage(e, spreadDamage);
            }

            for (int d = 0; d < CardinalDirs.Length; d++)
            {
                int nx = cx + CardinalDirs[d].Dx;
                int ny = cy + CardinalDirs[d].Dy;
                if (!IsInBounds(nx, ny) || visited.Contains((nx, ny)))
                {
                    continue;
                }

                Tile nt = _tiles[nx, ny];
                if (nt == Tile.Grass || nt == Tile.Vine)
                {
                    visited.Add((nx, ny));
                    queue.Enqueue((nx, ny));
                }
            }
        }

        if (burnedTiles > 0)
        {
            reactions.Add(new ReactionEvent(
                Reaction.WildfireSpread,
                startX,
                startY,
                $"Wildfire ignited {burnedTiles} tile(s).",
                totalDamage,
                30 + burnedTiles * 8));
        }
    }

    private void ResolveFrost(int x, int y, List<ReactionEvent> reactions)
    {
        Tile tile = _tiles[x, y];

        // Frost hitting Fire creates a SteamCloud reaction.
        if (tile == Tile.Fire || tile == Tile.BurningVine)
        {
            TriggerSteamCloud(x, y, new[] { Tile.Fire, Tile.BurningVine }, 3 + PermafrostStacks, reactions);
            return;
        }

        // Freeze target and orthogonally adjacent Water tiles into Ice.
        FreezeWaterAt(x, y);
        for (int d = 0; d < CardinalDirs.Length; d++)
        {
            FreezeWaterAt(x + CardinalDirs[d].Dx, y + CardinalDirs[d].Dy);
        }

        Enemy? target = GetEnemyAt(x, y);
        if (target == null)
        {
            return;
        }

        if (target.Frozen)
        {
            int shatterDamage = 1 + 4 + PermafrostStacks * 2;
            target.Frozen = false;
            target.FrostStacks = 0;
            int dealt = DealDamage(target, shatterDamage);
            reactions.Add(new ReactionEvent(
                Reaction.FrostFreezeShatter,
                x,
                y,
                $"Shattered frozen target for {shatterDamage} damage.",
                dealt,
                50));
            return;
        }

        target.Burning = false;
        target.FrostStacks += 2;
        DealDamage(target, 1);

        if (target.IsAlive && target.FrostStacks >= FrostFreezeThreshold)
        {
            // Applying Freeze primes the target; FrostFreezeShatter only fires when shattering an already-Frozen target.
            target.Frozen = true;
            Score += ApplyScoreMultiplier(10);
        }
    }

    private void FreezeWaterAt(int x, int y)
    {
        if (IsInBounds(x, y) && _tiles[x, y] == Tile.Water)
        {
            _tiles[x, y] = Tile.Ice;
        }
    }

    private void TriggerSteamCloud(int startX, int startY, Tile[] matchTiles, int steamDamage, List<ReactionEvent> reactions)
    {
        var queue = new Queue<(int X, int Y)>();
        var visited = new HashSet<(int X, int Y)>();
        queue.Enqueue((startX, startY));
        visited.Add((startX, startY));

        int converted = 0;
        int totalDamage = 0;
        const int maxSteamTiles = 6;

        while (queue.Count > 0 && converted < maxSteamTiles)
        {
            (int cx, int cy) = queue.Dequeue();
            if (!matchTiles.Contains(_tiles[cx, cy]))
            {
                continue;
            }

            _tiles[cx, cy] = Tile.Steam;
            converted++;

            Enemy? e = GetEnemyAt(cx, cy);
            if (e != null)
            {
                e.Burning = false;
                totalDamage += DealDamage(e, steamDamage);
            }

            for (int d = 0; d < CardinalDirs.Length; d++)
            {
                int nx = cx + CardinalDirs[d].Dx;
                int ny = cy + CardinalDirs[d].Dy;
                if (!IsInBounds(nx, ny) || visited.Contains((nx, ny)))
                {
                    continue;
                }

                if (matchTiles.Contains(_tiles[nx, ny]))
                {
                    visited.Add((nx, ny));
                    queue.Enqueue((nx, ny));
                }
            }
        }

        if (converted > 0)
        {
            reactions.Add(new ReactionEvent(
                Reaction.SteamCloud,
                startX,
                startY,
                $"Steam engulfed {converted} tile(s).",
                totalDamage,
                35 + converted * 6));
        }
    }

    private void ResolveVine(int x, int y, List<ReactionEvent> reactions)
    {
        var affected = new List<(int X, int Y)> { (x, y) };
        for (int d = 0; d < CardinalDirs.Length; d++)
        {
            int nx = x + CardinalDirs[d].Dx;
            int ny = y + CardinalDirs[d].Dy;
            if (IsInBounds(nx, ny))
            {
                affected.Add((nx, ny));
            }
        }

        bool castOntoFire = _tiles[x, y] == Tile.Fire || _tiles[x, y] == Tile.BurningVine;
        foreach ((int ax, int ay) in affected)
        {
            Tile t = _tiles[ax, ay];
            if (t == Tile.Floor || t == Tile.Grass || t == Tile.Steam)
            {
                _tiles[ax, ay] = Tile.Vine;
            }

            Enemy? e = GetEnemyAt(ax, ay);
            if (e != null)
            {
                e.VineBound = true;
                DealDamage(e, 1);
            }
        }

        // Growing vines directly onto Fire or BurningVine immediately detonates at the cast point.
        if (castOntoFire)
        {
            TriggerVineBurnDetonation(x, y, reactions);
        }
    }

    private void ResolveRift(int x, int y, Direction direction, List<ReactionEvent> reactions)
    {
        Enemy? enemy = GetEnemyAt(x, y);
        if (enemy == null)
        {
            return;
        }

        (int dx, int dy) = GetDirectionVector(direction);
        int pushDistance = BaseKnockbackDistance + DeepKnockbackStacks;

        for (int step = 0; step < pushDistance; step++)
        {
            int nx = enemy.X + dx;
            int ny = enemy.Y + dy;

            // Pushing into the board edge triggers a RiftWallSlam.
            if (!IsInBounds(nx, ny))
            {
                int slamDamage = 1 + 3 + DeepKnockbackStacks;
                enemy.Stunned = true;
                int dealt = DealDamage(enemy, slamDamage);
                reactions.Add(new ReactionEvent(
                    Reaction.RiftWallSlam,
                    enemy.X,
                    enemy.Y,
                    $"Slammed into board edge for {slamDamage} damage.",
                    dealt,
                    45));
                return;
            }

            Tile nextTile = _tiles[nx, ny];

            // Pushing into a Chasm triggers an instant RiftChasmKill.
            if (nextTile == Tile.Chasm)
            {
                int overkill = enemy.Hp;
                enemy.X = nx;
                enemy.Y = ny;
                enemy.Hp = 0;
                reactions.Add(new ReactionEvent(
                    Reaction.RiftChasmKill,
                    nx,
                    ny,
                    "Hurled into the chasm for an instant kill.",
                    overkill,
                    70));
                return;
            }

            // Pushing into a Wall triggers a RiftWallSlam.
            if (nextTile == Tile.Wall)
            {
                int slamDamage = 1 + 3 + DeepKnockbackStacks;
                enemy.Stunned = true;
                int dealt = DealDamage(enemy, slamDamage);
                reactions.Add(new ReactionEvent(
                    Reaction.RiftWallSlam,
                    enemy.X,
                    enemy.Y,
                    $"Slammed into wall at ({nx},{ny}) for {slamDamage} damage.",
                    dealt,
                    45));
                return;
            }

            // Pushing into another alive enemy slams both.
            Enemy? blocker = GetEnemyAt(nx, ny);
            if (blocker != null)
            {
                int slamDamage = 1 + 3 + DeepKnockbackStacks;
                enemy.Stunned = true;
                blocker.Stunned = true;
                int dealt = DealDamage(enemy, slamDamage) + DealDamage(blocker, 2);
                reactions.Add(new ReactionEvent(
                    Reaction.RiftWallSlam,
                    nx,
                    ny,
                    $"Collided with {blocker.Name} for {dealt} total damage.",
                    dealt,
                    50));
                return;
            }

            enemy.X = nx;
            enemy.Y = ny;
        }

        // Standard knockback impact if no obstacle stopped the target.
        DealDamage(enemy, 1);
    }

    private static int DealDamage(Enemy enemy, int amount)
    {
        if (!enemy.IsAlive || amount <= 0)
        {
            return 0;
        }

        int actual = Math.Min(enemy.Hp, amount);
        enemy.Hp -= actual;
        return actual;
    }

    private void GenerateEndlessWave(int wave)
    {
        for (int y = 0; y < Size; y++)
        {
            for (int x = 0; x < Size; x++)
            {
                _tiles[x, y] = Tile.Floor;
            }
        }

        _enemies.Clear();

        // Seed terrain features deterministically while keeping ample maneuverable floor tiles.
        PlaceRandomTiles(Tile.Grass, 5 + _rng.Next(0, 3));
        PlaceRandomTiles(Tile.Water, 3 + _rng.Next(0, 2));
        PlaceRandomTiles(Tile.Wall, 2 + _rng.Next(0, 2));
        PlaceRandomTiles(Tile.Chasm, 1 + _rng.Next(0, 2));

        int enemyCount = Math.Min(2 + wave / 2, 6);
        string[] names = { "Bramble Slime", "Ash Imp", "Tide Wisp", "Iron Hound", "Cinder Moth", "Stone Brute" };

        int spawned = 0;
        int guard = 0;
        while (spawned < enemyCount && guard < 120)
        {
            guard++;
            int x = _rng.Next(0, Size);
            int y = _rng.Next(0, Size);
            Tile t = _tiles[x, y];
            if (t == Tile.Wall || t == Tile.Chasm || GetEnemyAt(x, y) != null)
            {
                continue;
            }

            int hp = 3 + wave + (spawned % 2);
            AddEnemy(names[(wave + spawned) % names.Length], x, y, hp);
            spawned++;
        }

        // Fallback scan guarantees wave never starts empty.
        for (int y = 0; y < Size && spawned < enemyCount; y++)
        {
            for (int x = 0; x < Size && spawned < enemyCount; x++)
            {
                if (_tiles[x, y] != Tile.Wall && _tiles[x, y] != Tile.Chasm && GetEnemyAt(x, y) == null)
                {
                    AddEnemy(names[(wave + spawned) % names.Length], x, y, 3 + wave);
                    spawned++;
                }
            }
        }
    }

    private void PlaceRandomTiles(Tile tile, int count)
    {
        int placed = 0;
        int guard = 0;
        while (placed < count && guard < 80)
        {
            guard++;
            int x = _rng.Next(0, Size);
            int y = _rng.Next(0, Size);
            if (_tiles[x, y] == Tile.Floor)
            {
                _tiles[x, y] = tile;
                placed++;
            }
        }
    }

    private void PrepareRelicDraft()
    {
        _draftChoices.Clear();
        var pool = new List<Relic>(AllRelics);

        // Gently boost weight of LuckyStar / BonusShard on positive daily luck days.
        double luckBias = Math.Clamp(DailyLuck * 4.0, -0.3, 0.5);

        while (_draftChoices.Count < 3 && pool.Count > 0)
        {
            double totalWeight = 0.0;
            var weights = new double[pool.Count];
            for (int i = 0; i < pool.Count; i++)
            {
                bool isRareUtility = pool[i] == Relic.LuckyStar || pool[i] == Relic.BonusShard;
                double w = isRareUtility ? Math.Max(0.25, 1.0 + luckBias) : 1.0;
                weights[i] = w;
                totalWeight += w;
            }

            double roll = _rng.NextDouble() * totalWeight;
            int pickIndex = 0;
            double acc = 0.0;
            for (int i = 0; i < pool.Count; i++)
            {
                acc += weights[i];
                if (roll <= acc)
                {
                    pickIndex = i;
                    break;
                }
            }

            _draftChoices.Add(pool[pickIndex]);
            pool.RemoveAt(pickIndex);
        }
    }
}
