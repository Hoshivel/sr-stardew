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
        yield return new object[]
        {
            6,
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
            7,
            Reaction.FrostFreezeShatter,
            3,
            new[]
            {
                (Rune.Frost, 2, 2, Direction.East),
                (Rune.Frost, 2, 2, Direction.East),
                (Rune.Rift, 3, 4, Direction.East),
            },
        };
    }

    [Fact]
    public void PuzzleCatalog_CoversEightTrialsAndAllSixReactionsForTwentyFourMaxStars()
    {
        IReadOnlyList<PuzzleInfo> catalog = ArcadeBoard.GetPuzzleCatalog();
        Assert.Equal(ArcadeBoard.PuzzleCount, catalog.Count);
        Assert.Equal(8, catalog.Count);
        Assert.Equal(24, ArcadeBoard.MaxPuzzleStars);

        var reactions = new HashSet<Reaction>(catalog.Select(p => p.TargetReaction));
        Assert.Equal(Enum.GetValues<Reaction>().Length, reactions.Count);

        foreach (PuzzleInfo puzzle in catalog)
        {
            Assert.InRange(puzzle.ParMoves, 1, 3);
            Assert.True(puzzle.MaxMoves >= puzzle.ParMoves);
            Assert.NotEmpty(puzzle.StartingHand);
        }
    }

    [Theory]
    [MemberData(nameof(AllPuzzleSolutions))]
    public void AllEightTrials_AreSolvableAtParAndEarnThreeStars(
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
            Assert.True(last.Accepted, $"Expected move {rune} at ({x},{y}) dir {dir} to be accepted on trial {puzzleIndex}: {last.Message}");
        }

        Assert.NotNull(last);
        Assert.Equal(GameStatus.Won, board.Status);
        Assert.Equal(expectedMoves, board.MovesUsed);
        Assert.Equal(0, board.AliveEnemyCount);
        Assert.True(board.GetReactionCount(expectedReaction) >= 1,
            $"Expected reaction {expectedReaction} on trial {puzzleIndex}.");
        Assert.Equal(3, board.LastStarsEarned);
        Assert.Equal(3, board.PuzzleStars[puzzleIndex]);
    }

    [Fact]
    public void AllEightTrials_TotalStarsReachTwentyFourOfTwentyFour()
    {
        var board = new ArcadeBoard();
        foreach (object[] row in AllPuzzleSolutions())
        {
            int idx = (int)row[0];
            var steps = ((Rune Rune, int X, int Y, Direction Dir)[])row[3];
            board.LoadPuzzle(idx);
            foreach ((Rune rune, int x, int y, Direction dir) in steps)
            {
                Assert.True(board.ApplyRune(rune, x, y, dir).Accepted);
            }

            Assert.Equal(GameStatus.Won, board.Status);
            Assert.Equal(3, board.LastStarsEarned);
        }

        Assert.Equal(24, board.PuzzleStars.Sum());
    }

    [Fact]
    public void AllEightTrials_ExhaustiveDfsProvesZeroSubParCheese()
    {
        var board = new ArcadeBoard();
        for (int puzzleIdx = 0; puzzleIdx < ArcadeBoard.PuzzleCount; puzzleIdx++)
        {
            PuzzleInfo info = ArcadeBoard.GetPuzzleInfo(puzzleIdx);
            board.LoadPuzzle(puzzleIdx);

            // Depth 0 must never already be won.
            Assert.Equal(GameStatus.Playing, board.Status);
            Assert.True(board.AliveEnemyCount > 0);

            int maxSubParDepth = info.ParMoves - 1;
            if (maxSubParDepth <= 0)
            {
                continue;
            }

            string? cheesePath = FindSubParWinDfs(board, info.StartingHand, maxSubParDepth, new List<string>());
            Assert.True(
                cheesePath == null,
                $"Trial {puzzleIdx} ({info.Id}, Par {info.ParMoves}) has a sub-par cheese win: {cheesePath}");
        }
    }

    private static string? FindSubParWinDfs(
        ArcadeBoard board,
        IReadOnlyList<Rune> hand,
        int remainingDepth,
        List<string> trace)
    {
        if (board.Status == GameStatus.Won)
        {
            return string.Join(" -> ", trace);
        }

        if (remainingDepth <= 0 || board.Status != GameStatus.Playing)
        {
            return null;
        }

        for (int r = 0; r < hand.Count; r++)
        {
            Rune rune = hand[r];
            if (rune == Rune.Rift)
            {
                // Rift is only legal on tiles currently occupied by an alive enemy.
                var alivePositions = new List<(int X, int Y)>();
                for (int i = 0; i < board.Enemies.Count; i++)
                {
                    if (board.Enemies[i].IsAlive)
                    {
                        alivePositions.Add((board.Enemies[i].X, board.Enemies[i].Y));
                    }
                }

                for (int p = 0; p < alivePositions.Count; p++)
                {
                    (int ex, int ey) = alivePositions[p];
                    for (int d = 0; d < 4; d++)
                    {
                        Direction dir = (Direction)d;
                        MoveResult res = board.ApplyRune(Rune.Rift, ex, ey, dir);
                        if (!res.Accepted) continue;

                        trace.Add($"Rift({ex},{ey},{dir})");
                        string? found = FindSubParWinDfs(board, hand, remainingDepth - 1, trace);
                        trace.RemoveAt(trace.Count - 1);
                        Assert.True(board.Undo());
                        if (found != null)
                        {
                            return found;
                        }
                    }
                }
            }
            else
            {
                for (int y = 0; y < ArcadeBoard.Size; y++)
                {
                    for (int x = 0; x < ArcadeBoard.Size; x++)
                    {
                        MoveResult res = board.ApplyRune(rune, x, y);
                        if (!res.Accepted) continue;

                        trace.Add($"{rune}({x},{y})");
                        string? found = FindSubParWinDfs(board, hand, remainingDepth - 1, trace);
                        trace.RemoveAt(trace.Count - 1);
                        Assert.True(board.Undo());
                        if (found != null)
                        {
                            return found;
                        }
                    }
                }
            }
        }

        return null;
    }

    [Fact]
    public void Trial6_ChainConflagrationTriggersBothVineDetonationAndWildfire()
    {
        var board = new ArcadeBoard();
        board.LoadPuzzle(6);

        Assert.True(board.ApplyRune(Rune.Vine, 2, 2).Accepted);
        Assert.Equal(GameStatus.Playing, board.Status);

        MoveResult fin = board.ApplyRune(Rune.Flame, 2, 2);
        Assert.True(fin.Accepted);
        Assert.Equal(GameStatus.Won, board.Status);
        Assert.Equal(3, board.LastStarsEarned);
        Assert.True(board.GetReactionCount(Reaction.VineBurnDetonation) >= 1);
        Assert.True(board.GetReactionCount(Reaction.WildfireSpread) >= 1);
    }

    [Fact]
    public void Trial7_StarlightFinaleTriggersBothFrostShatterAndRiftChasmKill()
    {
        var board = new ArcadeBoard();
        board.LoadPuzzle(7);

        Assert.True(board.ApplyRune(Rune.Frost, 2, 2).Accepted);
        Assert.True(board.ApplyRune(Rune.Frost, 2, 2).Accepted);
        Assert.Equal(1, board.AliveEnemyCount);
        Assert.True(board.GetReactionCount(Reaction.FrostFreezeShatter) >= 1);

        MoveResult fin = board.ApplyRune(Rune.Rift, 3, 4, Direction.East);
        Assert.True(fin.Accepted);
        Assert.Equal(GameStatus.Won, board.Status);
        Assert.Equal(3, board.LastStarsEarned);
        Assert.True(board.GetReactionCount(Reaction.RiftChasmKill) >= 1);
    }

    [Fact]
    public void Undo_DeterministicallyRestoresPreviousBoardAndEnemyState()
    {
        var board = new ArcadeBoard();
        board.LoadPuzzle(1);
        Assert.False(board.CanUndo);

        Assert.True(board.ApplyRune(Rune.Vine, 2, 2).Accepted);
        Assert.True(board.CanUndo);
        Assert.Equal(1, board.MovesUsed);
        Assert.Equal(Tile.Vine, board.GetTile(2, 2));
        Assert.Equal(4, board.Enemies[0].Hp);

        Assert.True(board.Undo());
        Assert.False(board.CanUndo);
        Assert.Equal(0, board.MovesUsed);
        Assert.Equal(Tile.Floor, board.GetTile(2, 2));
        Assert.Equal(5, board.Enemies[0].Hp);
        Assert.False(board.Enemies[0].VineBound);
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
    public void InvalidMoves_ReturnStructuredRejectReasonWithoutSpendingActionPoints()
    {
        var board = new ArcadeBoard();
        board.LoadPuzzle(5);
        int apBefore = board.ActionPoints;

        MoveResult oob = board.ApplyRune(Rune.Wall, -1, 0);
        Assert.False(oob.Accepted);
        Assert.Equal(MoveRejectReason.OutOfBounds, oob.RejectReason);

        MoveResult wallBlocked = board.ApplyRune(Rune.Wall, 2, 2);
        Assert.False(wallBlocked.Accepted);
        Assert.Equal(MoveRejectReason.WallBlocked, wallBlocked.RejectReason);

        MoveResult riftEmpty = board.ApplyRune(Rune.Rift, 0, 0);
        Assert.False(riftEmpty.Accepted);
        Assert.Equal(MoveRejectReason.RiftNeedsEnemy, riftEmpty.RejectReason);

        MoveResult wrongRune = board.ApplyRune(Rune.Flame, 0, 0);
        Assert.False(wrongRune.Accepted);
        Assert.Equal(MoveRejectReason.RuneNotAvailable, wrongRune.RejectReason);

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
    public void EndlessMode_IsDeterministicForSeedSeasonAndDailyLuck()
    {
        var a = new ArcadeBoard();
        var b = new ArcadeBoard();
        var c = new ArcadeBoard();
        var w = new ArcadeBoard();

        a.StartEndless(baseSeed: 4242, dailyLuck: 0.08, season: StardewSeason.Spring);
        b.StartEndless(baseSeed: 4242, dailyLuck: 0.08, season: StardewSeason.Spring);
        c.StartEndless(baseSeed: 4242, dailyLuck: -0.08, season: StardewSeason.Spring);
        w.StartEndless(baseSeed: 4242, dailyLuck: 0.08, season: StardewSeason.Winter);

        Assert.Equal(a.EffectiveSeed, b.EffectiveSeed);
        Assert.NotEqual(a.EffectiveSeed, c.EffectiveSeed);
        Assert.Equal(StardewSeason.Winter, w.Season);

        bool sawWinterIce = false;
        for (int y = 0; y < ArcadeBoard.Size; y++)
        {
            for (int x = 0; x < ArcadeBoard.Size; x++)
            {
                Assert.Equal(a.GetTile(x, y), b.GetTile(x, y));
                if (w.GetTile(x, y) == Tile.Ice) sawWinterIce = true;
            }
        }

        Assert.True(sawWinterIce, "Winter Endless boards should freeze water spawns into Ice.");
        Assert.Equal(12, ArcadeBoard.GetAllRelics().Count);
    }

    [Fact]
    public void EndlessMode_DefeatingWaveOpensRelicDraftAndAdvancesWave()
    {
        var board = new ArcadeBoard();
        bool reachedDraft = false;
        for (int seed = 1; seed <= 100 && !reachedDraft; seed++)
        {
            board.StartEndless(seed, 0.05, StardewSeason.Fall);
            var enemies = board.Enemies.ToList();
            foreach (Enemy e in enemies)
            {
                if (!e.IsAlive || board.Status != GameStatus.Playing)
                {
                    break;
                }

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
        Assert.False(board.CanUndo);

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
        Assert.Equal(MoveRejectReason.InvalidRune, badRune.RejectReason);
        Assert.Equal(0, board.MovesUsed);
        Assert.Equal(apBefore, board.ActionPoints);
        Assert.Equal(comboBefore, board.Combo);

        Enemy enemy = board.Enemies[0];
        MoveResult badDir = board.ApplyRune(Rune.Rift, enemy.X, enemy.Y, (Direction)99);
        Assert.False(badDir.Accepted);
        Assert.Equal(MoveRejectReason.InvalidDirection, badDir.RejectReason);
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

    [Fact]
    public void EndlessMode_LossClearsUndoStackAndForbidsUndo()
    {
        var endless = new ArcadeBoard();
        endless.StartEndless(baseSeed: 99, dailyLuck: 0.0, season: StardewSeason.Spring);

        int emptyX = -1;
        int emptyY = -1;
        for (int y = 0; y < ArcadeBoard.Size && emptyX < 0; y++)
        {
            for (int x = 0; x < ArcadeBoard.Size; x++)
            {
                if (endless.GetTile(x, y) == Tile.Floor && endless.GetEnemyAt(x, y) == null)
                {
                    emptyX = x;
                    emptyY = y;
                    break;
                }
            }
        }

        Assert.True(emptyX >= 0);
        // First move pushes undo snapshot while still Playing.
        Assert.True(endless.ApplyRune(Rune.Frost, emptyX, emptyY).Accepted);
        Assert.Equal(GameStatus.Playing, endless.Status);
        Assert.True(endless.CanUndo);

        // Exhaust remaining AP to transition Endless into Lost -> undo stack must be cleared and Undo blocked!
        while (endless.ActionPoints > 0 && endless.Status == GameStatus.Playing)
        {
            Assert.True(endless.ApplyRune(Rune.Frost, emptyX, emptyY).Accepted);
        }

        Assert.Equal(GameStatus.Lost, endless.Status);
        Assert.False(endless.CanUndo);
        Assert.Equal(0, endless.UndoDepth);
        Assert.False(endless.Undo());

        // Contrast: Puzzle loss still permits Undo so players can iterate on Alchemy Trials!
        var puzzle = new ArcadeBoard();
        puzzle.LoadPuzzle(0);
        while (puzzle.Status == GameStatus.Playing)
        {
            Assert.True(puzzle.ApplyRune(Rune.Flame, 0, 0).Accepted);
        }

        Assert.Equal(GameStatus.Lost, puzzle.Status);
        Assert.True(puzzle.CanUndo);
        Assert.True(puzzle.Undo());
        Assert.Equal(GameStatus.Playing, puzzle.Status);
    }
}
