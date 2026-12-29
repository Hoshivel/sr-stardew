using System;
using System.Collections.Generic;
using System.Linq;
using SrStardew.Core;
using Xunit;

namespace SrStardew.Core.Tests;

public sealed class ArcadeBoardTests
{
    public static IEnumerable<object[]> AllPuzzleSolutions()
    {
        yield return new object[]
        {
            0,
            Reaction.WildfireSpread,
            1,
            new[] { (Rune.Flame, 1, 2, Direction.East) },
        };
        yield return new object[]
        {
            1,
            Reaction.VineBurnDetonation,
            2,
            new[]
            {
                (Rune.Vine, 2, 2, Direction.East),
                (Rune.Flame, 2, 2, Direction.East),
            },
        };
        yield return new object[]
        {
            2,
            Reaction.FrostFreezeShatter,
            2,
            new[]
            {
                (Rune.Frost, 2, 2, Direction.East),
                (Rune.Frost, 2, 2, Direction.East),
            },
        };
        yield return new object[]
        {
            3,
            Reaction.SteamCloud,
            1,
            new[] { (Rune.Flame, 2, 2, Direction.East) },
        };
        yield return new object[]
        {
            4,
            Reaction.RiftChasmKill,
            1,
            new[] { (Rune.Rift, 2, 2, Direction.East) },
        };
        yield return new object[]
        {
            5,
            Reaction.RiftWallSlam,
            2,
            new[]
            {
                (Rune.Wall, 4, 2, Direction.East),
                (Rune.Rift, 2, 2, Direction.East),
            },
        };
    }

    [Fact]
    public void PuzzleCatalog_CoversAllSixReactionsInOneOrTwoMoves()
    {
        IReadOnlyList<PuzzleInfo> catalog = ArcadeBoard.GetPuzzleCatalog();
        Assert.Equal(ArcadeBoard.PuzzleCount, catalog.Count);
        Assert.Equal(6, catalog.Count);

        var reactions = new HashSet<Reaction>(catalog.Select(p => p.TargetReaction));
        Assert.Equal(Enum.GetValues<Reaction>().Length, reactions.Count);

        foreach (PuzzleInfo puzzle in catalog)
        {
            Assert.InRange(puzzle.ParMoves, 1, 2);
            Assert.True(puzzle.MaxMoves >= puzzle.ParMoves);
            Assert.NotEmpty(puzzle.StartingHand);
        }
    }

    [Theory]
    [MemberData(nameof(AllPuzzleSolutions))]
    public void AllSixPuzzles_AreSolvableWithTargetReactionAndEarnThreeStars(
        int puzzleIndex,
        Reaction expectedReaction,
        int expectedMoves,
        (Rune Rune, int X, int Y, Direction Dir)[] steps)
    {
        var board = new ArcadeBoard();
        board.LoadPuzzle(puzzleIndex);

        MoveResult? last = null;
        foreach ((Rune rune, int x, int y, Direction dir) in steps)
        {
            last = board.ApplyRune(rune, x, y, dir);
            Assert.True(last.Accepted, $"Expected move {rune} at ({x},{y}) dir {dir} to be accepted on puzzle {puzzleIndex}: {last.Message}");
        }

        Assert.NotNull(last);
        Assert.Equal(GameStatus.Won, board.Status);
        Assert.Equal(expectedMoves, board.MovesUsed);
        Assert.Equal(0, board.AliveEnemyCount);
        Assert.True(board.GetReactionCount(expectedReaction) >= 1,
            $"Expected reaction {expectedReaction} on puzzle {puzzleIndex}.");
        Assert.Equal(3, board.LastStarsEarned);
        Assert.Equal(3, board.PuzzleStars[puzzleIndex]);
    }

    [Fact]
    public void Puzzle1_DirectFlameWithoutVine_DoesNotWinInOneMove()
    {
        var board = new ArcadeBoard();
        board.LoadPuzzle(1);
        MoveResult r = board.ApplyRune(Rune.Flame, 2, 2);
        Assert.True(r.Accepted);
        Assert.Equal(GameStatus.Playing, board.Status);
        Assert.Equal(3, board.AliveEnemyCount);
        Assert.Equal(0, board.GetReactionCount(Reaction.VineBurnDetonation));
    }

    [Fact]
    public void Puzzle5_RiftWithoutWall_DoesNotSlamOrKill()
    {
        var board = new ArcadeBoard();
        board.LoadPuzzle(5);
        MoveResult r = board.ApplyRune(Rune.Rift, 2, 2, Direction.East);
        Assert.True(r.Accepted);
        Assert.Equal(GameStatus.Playing, board.Status);
        Assert.Equal(1, board.AliveEnemyCount);
        Assert.Equal(0, board.GetReactionCount(Reaction.RiftWallSlam));
        Assert.Equal(4, board.Enemies[0].X);
    }

    [Fact]
    public void Puzzle2_FrostFreezesAdjacentWaterIntoIce()
    {
        var board = new ArcadeBoard();
        board.LoadPuzzle(2);
        Assert.Equal(Tile.Water, board.GetTile(1, 2));
        Assert.Equal(Tile.Water, board.GetTile(3, 2));

        MoveResult first = board.ApplyRune(Rune.Frost, 2, 2);
        Assert.True(first.Accepted);
        Assert.Equal(Tile.Ice, board.GetTile(1, 2));
        Assert.Equal(Tile.Ice, board.GetTile(3, 2));
        Assert.True(board.Enemies[0].Frozen);
        Assert.Equal(5, board.Enemies[0].Hp);

        MoveResult second = board.ApplyRune(Rune.Frost, 2, 2);
        Assert.True(second.Accepted);
        Assert.Equal(GameStatus.Won, board.Status);
        Assert.Equal(0, board.Enemies[0].Hp);
    }

    [Fact]
    public void Puzzle3_SteamCloudConvertsConnectedWaterAndIce()
    {
        var board = new ArcadeBoard();
        board.LoadPuzzle(3);

        MoveResult r = board.ApplyRune(Rune.Flame, 2, 2);
        Assert.True(r.Accepted);
        Assert.Equal(GameStatus.Won, board.Status);
        Assert.Equal(Tile.Steam, board.GetTile(2, 2));
        Assert.Equal(Tile.Steam, board.GetTile(3, 2));
        Assert.Equal(Tile.Steam, board.GetTile(1, 2));
        Assert.True(board.GetReactionCount(Reaction.SteamCloud) >= 1);
    }

    [Fact]
    public void ResetCurrent_RestoresInitialPuzzleState()
    {
        var board = new ArcadeBoard();
        board.LoadPuzzle(0);
        board.ApplyRune(Rune.Flame, 1, 2);
        Assert.Equal(GameStatus.Won, board.Status);

        board.ResetCurrent();
        Assert.Equal(GameStatus.Playing, board.Status);
        Assert.Equal(0, board.MovesUsed);
        Assert.Equal(Tile.Grass, board.GetTile(1, 2));
        Assert.Equal(Tile.Grass, board.GetTile(4, 3));
        Assert.Equal(1, board.AliveEnemyCount);
        Assert.Equal(3, board.Enemies[0].Hp);
        // Earned best star persists across resets.
        Assert.Equal(3, board.PuzzleStars[0]);
    }

    [Fact]
    public void InvalidMoves_AreRejectedSafelyWithoutSpendingActionPoints()
    {
        var board = new ArcadeBoard();
        board.LoadPuzzle(5);
        int apBefore = board.ActionPoints;

        Assert.False(board.ApplyRune(Rune.Wall, -1, 0).Accepted);
        Assert.False(board.ApplyRune(Rune.Wall, 6, 0).Accepted);
        Assert.False(board.ApplyRune(Rune.Wall, 2, 2).Accepted); // Occupied by enemy.
        Assert.False(board.ApplyRune(Rune.Rift, 0, 0).Accepted); // Empty tile.
        Assert.False(board.ApplyRune(Rune.Flame, 0, 0).Accepted); // Not in puzzle 5 hand.

        Assert.Equal(apBefore, board.ActionPoints);
        Assert.Equal(0, board.MovesUsed);
    }

    [Fact]
    public void DailyLuck_ClampsInvalidAndOutOfRangeValues()
    {
        Assert.Equal(0.0, ArcadeBoard.ClampDailyLuck(double.NaN));
        Assert.Equal(0.0, ArcadeBoard.ClampDailyLuck(double.PositiveInfinity));
        Assert.Equal(0.0, ArcadeBoard.ClampDailyLuck(double.NegativeInfinity));
        Assert.Equal(0.1, ArcadeBoard.ClampDailyLuck(1.0));
        Assert.Equal(-0.1, ArcadeBoard.ClampDailyLuck(-1.0));
        Assert.Equal(0.045, ArcadeBoard.ClampDailyLuck(0.045), 6);

        Assert.Equal(DailyLuckTier.Unlucky, ArcadeBoard.GetDailyLuckTier(-0.08));
        Assert.Equal(DailyLuckTier.Neutral, ArcadeBoard.GetDailyLuckTier(0.0));
        Assert.Equal(DailyLuckTier.Lucky, ArcadeBoard.GetDailyLuckTier(0.04));
        Assert.Equal(DailyLuckTier.VeryLucky, ArcadeBoard.GetDailyLuckTier(0.09));

        Assert.Equal(0, ArcadeBoard.ComputeDailyLuckBonusScore(-0.1));
        Assert.Equal(0, ArcadeBoard.ComputeDailyLuckBonusScore(0.0));
        Assert.Equal(5, ArcadeBoard.ComputeDailyLuckBonusScore(0.05));
        Assert.Equal(10, ArcadeBoard.ComputeDailyLuckBonusScore(0.1));
    }

    [Fact]
    public void EndlessMode_IsDeterministicForSeedAndDailyLuck()
    {
        var a = new ArcadeBoard();
        var b = new ArcadeBoard();
        var c = new ArcadeBoard();

        a.StartEndless(baseSeed: 4242, dailyLuck: 0.08);
        b.StartEndless(baseSeed: 4242, dailyLuck: 0.08);
        c.StartEndless(baseSeed: 4242, dailyLuck: -0.08);

        Assert.Equal(a.EffectiveSeed, b.EffectiveSeed);
        Assert.NotEqual(a.EffectiveSeed, c.EffectiveSeed);

        for (int y = 0; y < ArcadeBoard.Size; y++)
        {
            for (int x = 0; x < ArcadeBoard.Size; x++)
            {
                Assert.Equal(a.GetTile(x, y), b.GetTile(x, y));
            }
        }

        Assert.Equal(a.Enemies.Count, b.Enemies.Count);
        for (int i = 0; i < a.Enemies.Count; i++)
        {
            Assert.Equal(a.Enemies[i].X, b.Enemies[i].X);
            Assert.Equal(a.Enemies[i].Y, b.Enemies[i].Y);
            Assert.Equal(a.Enemies[i].Hp, b.Enemies[i].Hp);
        }
    }

    [Fact]
    public void EndlessMode_DefeatingWaveOpensRelicDraftAndAdvancesWave()
    {
        var board = new ArcadeBoard();
        board.StartEndless(baseSeed: 12345, dailyLuck: 0.06);

        Assert.Equal(GameMode.Endless, board.Mode);
        Assert.Equal(1, board.Wave);
        Assert.Equal(GameStatus.Playing, board.Status);

        // Use Frost/Flame combo or direct Flame on enemies; in case wave 1 has too many HP for 4 AP,
        // try several deterministic seeds to find one cleanly cleared within wave 1 AP.
        bool reachedDraft = false;
        for (int seed = 1; seed <= 100 && !reachedDraft; seed++)
        {
            board.StartEndless(seed, 0.05);
            // Push enemies toward walls/edges or blast clusters.
            var enemies = board.Enemies.ToList();
            foreach (Enemy e in enemies)
            {
                if (!e.IsAlive || board.Status != GameStatus.Playing)
                {
                    break;
                }

                // Rift toward the nearest board edge to deal wall-slam damage (4 dmg) with 1 AP.
                Direction edgeDir = e.X <= 2 ? Direction.West : Direction.East;
                board.ApplyRune(Rune.Rift, e.X, e.Y, edgeDir);
            }

            if (board.Status == GameStatus.Draft)
            {
                reachedDraft = true;
            }
        }

        Assert.True(reachedDraft, "Expected at least one deterministic Endless wave 1 to be clearable into Relic Draft.");
        Assert.Equal(3, board.DraftChoices.Count);
        Assert.Equal(3, board.DraftChoices.Distinct().Count());
        Assert.True(board.BonusShards >= 1);
        Assert.True(board.Score > 0);

        int scoreBeforePick = board.Score;
        Relic picked = board.DraftChoices[0];
        Assert.True(board.PickRelic(0));
        Assert.Equal(2, board.Wave);
        Assert.Equal(GameStatus.Playing, board.Status);
        Assert.Equal(1, board.GetRelicCount(picked));
        Assert.True(board.ActionPoints >= ArcadeBoard.BaseEndlessActionPoints);
        Assert.True(board.Score >= scoreBeforePick);
    }

    [Fact]
    public void EndlessMode_RunningOutOfActionPointsTransitionsToLost()
    {
        var board = new ArcadeBoard();
        board.StartEndless(baseSeed: 99, dailyLuck: 0.0);

        // Find a safe floor tile with no enemy and cast Vine/Frost repeatedly until AP hits zero.
        int emptyX = -1;
        int emptyY = -1;
        for (int y = 0; y < ArcadeBoard.Size && emptyX < 0; y++)
        {
            for (int x = 0; x < ArcadeBoard.Size; x++)
            {
                if (board.GetTile(x, y) == Tile.Floor && board.GetEnemyAt(x, y) == null)
                {
                    emptyX = x;
                    emptyY = y;
                    break;
                }
            }
        }

        Assert.True(emptyX >= 0);
        while (board.ActionPoints > 0 && board.Status == GameStatus.Playing)
        {
            MoveResult r = board.ApplyRune(Rune.Frost, emptyX, emptyY);
            Assert.True(r.Accepted);
        }

        Assert.Equal(GameStatus.Lost, board.Status);
        Assert.False(board.ApplyRune(Rune.Flame, emptyX, emptyY).Accepted);
    }

    [Fact]
    public void RiftEdgeSlamAndDirectionRotation_WorkCorrectly()
    {
        var board = new ArcadeBoard();
        board.LoadPuzzle(4);
        Assert.Equal(Direction.East, board.CurrentDirection);
        board.RotateDirection(1);
        Assert.Equal(Direction.South, board.CurrentDirection);
        board.RotateDirection(-2);
        Assert.Equal(Direction.North, board.CurrentDirection);

        // Pushing North from (2,2) slams into board edge at y=0 (2 steps reaches (2,0), wait 3 steps or move twice).
        MoveResult first = board.ApplyRune(Rune.Rift, 2, 2, Direction.North);
        Assert.True(first.Accepted);
        Assert.Equal(0, board.Enemies[0].Y);
        Assert.Equal(7, board.Enemies[0].Hp);

        MoveResult second = board.ApplyRune(Rune.Rift, 2, 0, Direction.North);
        Assert.True(second.Accepted);
        Assert.True(board.GetReactionCount(Reaction.RiftWallSlam) >= 1);
        Assert.True(board.Enemies[0].Stunned);
        Assert.Equal(3, board.Enemies[0].Hp);
    }

    [Fact]
    public void FrostOnFire_TriggersSteamCloud()
    {
        var board = new ArcadeBoard();
        board.StartEndless(baseSeed: 7, dailyLuck: 0.0);

        // Find a floor tile to place Fire, then extinguish it with Frost.
        int tx = -1;
        int ty = -1;
        for (int y = 0; y < ArcadeBoard.Size && tx < 0; y++)
        {
            for (int x = 0; x < ArcadeBoard.Size; x++)
            {
                if (board.GetTile(x, y) == Tile.Floor && board.GetEnemyAt(x, y) == null)
                {
                    tx = x;
                    ty = y;
                    break;
                }
            }
        }

        Assert.True(tx >= 0);
        Assert.True(board.ApplyRune(Rune.Flame, tx, ty).Accepted);
        Assert.Equal(Tile.Fire, board.GetTile(tx, ty));

        MoveResult frostResult = board.ApplyRune(Rune.Frost, tx, ty);
        Assert.True(frostResult.Accepted);
        Assert.Equal(Tile.Steam, board.GetTile(tx, ty));
        Assert.True(board.GetReactionCount(Reaction.SteamCloud) >= 1);
    }

    [Fact]
    public void InvalidEnumValues_AreRejectedWithoutMutatingState()
    {
        var board = new ArcadeBoard();
        board.StartEndless(baseSeed: 11, dailyLuck: 0.0);
        int apBefore = board.ActionPoints;
        int comboBefore = board.Combo;

        MoveResult badRune = board.ApplyRune((Rune)99, 2, 2);
        Assert.False(badRune.Accepted);
        Assert.Equal(0, board.MovesUsed);
        Assert.Equal(apBefore, board.ActionPoints);
        Assert.Equal(comboBefore, board.Combo);

        Enemy enemy = board.Enemies[0];
        MoveResult badDir = board.ApplyRune(Rune.Rift, enemy.X, enemy.Y, (Direction)99);
        Assert.False(badDir.Accepted);
        Assert.Equal(0, board.MovesUsed);
        Assert.Equal(apBefore, board.ActionPoints);
        Assert.Equal(comboBefore, board.Combo);

        Assert.Throws<ArgumentOutOfRangeException>("direction", () => ArcadeBoard.GetDirectionVector((Direction)99));
        Assert.Throws<ArgumentOutOfRangeException>("x", () => board.GetTile(-1, 0));
        Assert.Throws<ArgumentOutOfRangeException>("y", () => board.GetTile(0, ArcadeBoard.Size));
    }

    [Fact]
    public void FlameOnDetonatedVineTile_CannotFarmInfiniteVineBurnDetonation()
    {
        var board = new ArcadeBoard();
        board.StartEndless(baseSeed: 21, dailyLuck: 0.0);

        int tx = -1;
        int ty = -1;
        for (int y = 0; y < ArcadeBoard.Size && tx < 0; y++)
        {
            for (int x = 0; x < ArcadeBoard.Size; x++)
            {
                if (board.GetTile(x, y) == Tile.Floor && board.GetEnemyAt(x, y) == null)
                {
                    tx = x;
                    ty = y;
                    break;
                }
            }
        }

        Assert.True(tx >= 0);
        Assert.True(board.ApplyRune(Rune.Vine, tx, ty).Accepted);
        Assert.Equal(Tile.Vine, board.GetTile(tx, ty));

        MoveResult firstDetonation = board.ApplyRune(Rune.Flame, tx, ty);
        Assert.True(firstDetonation.Accepted);
        Assert.Equal(Tile.Fire, board.GetTile(tx, ty));
        Assert.Equal(1, board.GetReactionCount(Reaction.VineBurnDetonation));

        MoveResult secondCast = board.ApplyRune(Rune.Flame, tx, ty);
        Assert.True(secondCast.Accepted);
        Assert.Equal(1, board.GetReactionCount(Reaction.VineBurnDetonation));
    }

    [Fact]
    public void Frost_EmitsFrostFreezeShatterOnlyWhenShatteringAlreadyFrozenEnemy()
    {
        var board = new ArcadeBoard();
        board.LoadPuzzle(2);

        MoveResult freezeMove = board.ApplyRune(Rune.Frost, 2, 2);
        Assert.True(freezeMove.Accepted);
        Assert.True(board.Enemies[0].Frozen);
        Assert.Empty(freezeMove.Reactions);
        Assert.Equal(0, board.GetReactionCount(Reaction.FrostFreezeShatter));

        MoveResult shatterMove = board.ApplyRune(Rune.Frost, 2, 2);
        Assert.True(shatterMove.Accepted);
        Assert.Equal(GameStatus.Won, board.Status);
        Assert.Equal(1, board.GetReactionCount(Reaction.FrostFreezeShatter));
        Assert.Contains(shatterMove.Reactions, r => r.Reaction == Reaction.FrostFreezeShatter && r.Damage > 0);
    }

    [Fact]
    public void VineOntoFireWithNoEnemy_TriggersVineBurnDetonationImmediately()
    {
        var board = new ArcadeBoard();
        board.StartEndless(baseSeed: 33, dailyLuck: 0.0);

        int tx = -1;
        int ty = -1;
        for (int y = 0; y < ArcadeBoard.Size && tx < 0; y++)
        {
            for (int x = 0; x < ArcadeBoard.Size; x++)
            {
                if (board.GetTile(x, y) == Tile.Floor && board.GetEnemyAt(x, y) == null)
                {
                    tx = x;
                    ty = y;
                    break;
                }
            }
        }

        Assert.True(tx >= 0);
        Assert.True(board.ApplyRune(Rune.Flame, tx, ty).Accepted);
        Assert.Equal(Tile.Fire, board.GetTile(tx, ty));
        Assert.Null(board.GetEnemyAt(tx, ty));

        MoveResult vineResult = board.ApplyRune(Rune.Vine, tx, ty);
        Assert.True(vineResult.Accepted);
        Assert.Equal(1, board.GetReactionCount(Reaction.VineBurnDetonation));
        Assert.Equal(Tile.Fire, board.GetTile(tx, ty));
    }
}
