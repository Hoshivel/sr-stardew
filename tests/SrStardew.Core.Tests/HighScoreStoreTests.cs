using System;
using SrStardew.Core;
using Xunit;

namespace SrStardew.Core.Tests;

public sealed class HighScoreStoreTests
{
    [Fact]
    public void AddRun_KeepsTopFiveSortedDescending()
    {
        var store = new HighScoreStore();
        store.AddRun(100, 1, 2, 1, 10, 0.0, "2026-01-01");
        store.AddRun(500, 4, 6, 4, 20, 0.09, "2026-01-02");
        store.AddRun(300, 2, 4, 2, 30, -0.05, "2026-01-03");
        store.AddRun(200, 2, 3, 1, 40, 0.02, "2026-01-04");
        store.AddRun(400, 3, 5, 3, 50, 0.05, "2026-01-05");
        store.AddRun(600, 5, 7, 5, 60, 0.1, "2026-01-06");
        store.AddRun(50, 1, 1, 0, 70, -0.1, "2026-01-07");

        Assert.Equal(7, store.TotalRuns);
        Assert.Equal(7, store.BestCombo);
        Assert.Equal(HighScoreStore.MaxEndlessEntries, store.TopEndless.Count);
        Assert.Equal(600, store.TopEndless[0].Score);
        Assert.Equal(500, store.TopEndless[1].Score);
        Assert.Equal(400, store.TopEndless[2].Score);
        Assert.Equal(300, store.TopEndless[3].Score);
        Assert.Equal(200, store.TopEndless[4].Score);
    }

    [Fact]
    public void RecordPuzzleClear_KeepsOnlyBestStarsAndFewestMoves()
    {
        var store = new HighScoreStore();
        Assert.True(store.RecordPuzzleClear(0, moves: 2, stars: 2));
        Assert.Equal(2, store.GetPuzzleStars(0));
        Assert.Equal(2, store.Puzzles["0"].BestMoves);

        // Worse run does not overwrite best stars or moves.
        Assert.False(store.RecordPuzzleClear(0, moves: 3, stars: 1));
        Assert.Equal(2, store.GetPuzzleStars(0));
        Assert.Equal(2, store.Puzzles["0"].BestMoves);

        // Better run upgrades both.
        Assert.True(store.RecordPuzzleClear(0, moves: 1, stars: 3));
        Assert.Equal(3, store.GetPuzzleStars(0));
        Assert.Equal(1, store.Puzzles["0"].BestMoves);
        Assert.Equal(1, store.GetCompletedPuzzleCount());
        Assert.Equal(3, store.GetTotalPuzzleStars());

        // Out-of-range index ignored cleanly.
        Assert.False(store.RecordPuzzleClear(-1, 1, 3));
        Assert.False(store.RecordPuzzleClear(99, 1, 3));
    }

    [Fact]
    public void JsonRoundTrip_PreservesAllState()
    {
        var store = new HighScoreStore();
        store.AddRun(420, 3, 5, 2, 777, 0.075, "2026-12-29");
        store.RecordPuzzleClear(0, 1, 3);
        store.RecordPuzzleClear(5, 2, 3);

        string json = store.ToJson();
        HighScoreStore restored = HighScoreStore.FromJson(json);

        Assert.Equal(1, restored.TotalRuns);
        Assert.Equal(5, restored.BestCombo);
        Assert.Single(restored.TopEndless);
        Assert.Equal(420, restored.TopEndless[0].Score);
        Assert.Equal(3, restored.TopEndless[0].Wave);
        Assert.Equal(0.075, restored.TopEndless[0].DailyLuck, 6);
        Assert.Equal(3, restored.GetPuzzleStars(0));
        Assert.Equal(3, restored.GetPuzzleStars(5));
        Assert.Equal(6, restored.GetTotalPuzzleStars());

        var board = new ArcadeBoard();
        restored.ApplyToBoard(board);
        Assert.Equal(3, board.PuzzleStars[0]);
        Assert.Equal(3, board.PuzzleStars[5]);
        Assert.Equal(0, board.PuzzleStars[1]);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("{not valid json")]
    [InlineData("null")]
    public void FromJson_HandlesEmptyOrCorruptInputWithoutThrowing(string? raw)
    {
        HighScoreStore store = HighScoreStore.FromJson(raw);
        Assert.NotNull(store);
        Assert.Empty(store.TopEndless);
        Assert.Empty(store.Puzzles);
        Assert.Equal(0, store.TotalRuns);
        Assert.Equal(0, store.BestCombo);
    }

    [Fact]
    public void Normalize_ClampsInvalidLuckAndStripsBadPuzzleKeys()
    {
        HighScoreStore store = HighScoreStore.FromJson("""
            {
              "SchemaVersion": 0,
              "BestCombo": -4,
              "TotalRuns": -1,
              "TopEndless": [
                { "Score": -50, "Wave": 0, "BestCombo": -2, "DailyLuck": 9.9 }
              ],
              "Puzzles": {
                "0": { "Completed": true, "BestMoves": 1, "BestStars": 9 },
                "99": { "Completed": true, "BestMoves": 1, "BestStars": 3 },
                "abc": { "Completed": true, "BestMoves": 1, "BestStars": 3 }
              }
            }
            """);

        Assert.Equal(1, store.SchemaVersion);
        Assert.Equal(0, store.BestCombo);
        Assert.Equal(0, store.TotalRuns);
        Assert.Single(store.TopEndless);
        Assert.Equal(0, store.TopEndless[0].Score);
        Assert.Equal(1, store.TopEndless[0].Wave);
        Assert.Equal(0.1, store.TopEndless[0].DailyLuck, 6);
        Assert.Single(store.Puzzles);
        Assert.Equal(3, store.GetPuzzleStars(0));
    }

    [Fact]
    public void Normalize_KeepsBetterRecordOnDuplicateKeysAndCapsDateIso()
    {
        HighScoreStore store = HighScoreStore.FromJson("""
            {
              "TotalRuns": 2147483647,
              "TopEndless": [
                { "Score": 100, "Wave": 2, "BestCombo": 3, "DailyLuck": 0.0, "DateIso": "2026-12-29T00:00:00Z-extra-trailing-characters" }
              ],
              "Puzzles": {
                "0": { "Completed": true, "BestMoves": 2, "BestStars": 2 },
                "00": { "Completed": true, "BestMoves": 1, "BestStars": 3 }
              }
            }
            """);

        Assert.Single(store.Puzzles);
        Assert.Equal(3, store.GetPuzzleStars(0));
        Assert.Equal(1, store.Puzzles["0"].BestMoves);
        Assert.Equal(32, store.TopEndless[0].DateIso.Length);

        // TotalRuns saturates at int.MaxValue instead of wrapping negative.
        store.AddRun(200, 3, 4, 2, 123, 0.05, "2026-12-30");
        Assert.Equal(int.MaxValue, store.TotalRuns);
    }
}
