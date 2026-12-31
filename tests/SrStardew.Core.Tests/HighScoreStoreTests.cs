using System;
using System.Collections.Generic;
using SrStardew.Core;
using Xunit;

namespace SrStardew.Core.Tests;

public sealed class HighScoreStoreTests
{
    [Fact]
    public void AddRun_KeepsTopFiveSortedDescendingAndAwardsStarTokens()
    {
        var store = new HighScoreStore();
        store.AddRun(100, 1, 2, 1, 10, 0.0, "2026-01-01", StardewSeason.Spring);
        store.AddRun(500, 4, 6, 4, 20, 0.09, "2026-01-02", StardewSeason.Summer);
        store.AddRun(300, 2, 4, 2, 30, -0.05, "2026-01-03", StardewSeason.Fall);
        store.AddRun(200, 2, 3, 1, 40, 0.02, "2026-01-04", StardewSeason.Winter);
        store.AddRun(400, 3, 5, 3, 50, 0.05, "2026-01-05", StardewSeason.Spring);
        store.AddRun(600, 5, 7, 5, 60, 0.1, "2026-01-06", StardewSeason.Summer);
        store.AddRun(50, 1, 1, 0, 70, -0.1, "2026-01-07", StardewSeason.Fall);

        Assert.Equal(7, store.TotalRuns);
        Assert.Equal(7, store.BestCombo);
        Assert.True(store.StarTokens > 0);
        Assert.True(store.SaloonChampionUnlocked); // Wave 5 reached!
        Assert.Equal(HighScoreStore.MaxEndlessEntries, store.TopEndless.Count);
        Assert.Equal(600, store.TopEndless[0].Score);
        Assert.Equal(500, store.TopEndless[1].Score);
        Assert.Equal(400, store.TopEndless[2].Score);
        Assert.Equal(300, store.TopEndless[3].Score);
        Assert.Equal(200, store.TopEndless[4].Score);
    }

    [Fact]
    public void RecordPuzzleClear_SupportsEightTrialsAndUnlocksChampionAtTwentyFourStars()
    {
        var store = new HighScoreStore();
        Assert.True(store.RecordPuzzleClear(0, moves: 2, stars: 2));
        Assert.Equal(2, store.GetPuzzleStars(0));
        Assert.Equal(2, store.Puzzles["0"].BestMoves);

        // Worse run does not overwrite best stars or moves.
        Assert.False(store.RecordPuzzleClear(0, moves: 3, stars: 1));
        Assert.Equal(2, store.GetPuzzleStars(0));
        Assert.Equal(2, store.Puzzles["0"].BestMoves);

        // Upgrade all 8 trials to 3 stars (24/24).
        for (int i = 0; i < ArcadeBoard.PuzzleCount; i++)
        {
            store.RecordPuzzleClear(i, moves: 1, stars: 3);
        }

        Assert.Equal(8, store.GetCompletedPuzzleCount());
        Assert.Equal(24, store.GetTotalPuzzleStars());
        Assert.True(store.SaloonChampionUnlocked);
        Assert.Equal(240, store.StarTokens);

        // Out-of-range index ignored cleanly.
        Assert.False(store.RecordPuzzleClear(-1, 1, 3));
        Assert.False(store.RecordPuzzleClear(99, 1, 3));
    }

    [Fact]
    public void SchemaVersionOneMigration_PreservesTopRunsAndSixLegacyPuzzles()
    {
        string v1Json = """
            {
              "SchemaVersion": 1,
              "BestCombo": 6,
              "TotalRuns": 4,
              "TopEndless": [
                { "Score": 420, "Wave": 3, "BestCombo": 5, "BonusShards": 2, "Seed": 777, "DailyLuck": 0.075, "DateIso": "2026-12-29" }
              ],
              "Puzzles": {
                "0": { "Completed": true, "BestMoves": 1, "BestStars": 3 },
                "5": { "Completed": true, "BestMoves": 2, "BestStars": 3 }
              }
            }
            """;

        HighScoreStore migrated = HighScoreStore.FromJson(v1Json);
        Assert.Equal(HighScoreStore.CurrentSchemaVersion, migrated.SchemaVersion);
        Assert.Equal(4, migrated.TotalRuns);
        Assert.Equal(6, migrated.BestCombo);
        Assert.Single(migrated.TopEndless);
        Assert.Equal(420, migrated.TopEndless[0].Score);
        Assert.Equal(3, migrated.GetPuzzleStars(0));
        Assert.Equal(3, migrated.GetPuzzleStars(5));
        Assert.Equal(0, migrated.GetPuzzleStars(6));
        Assert.Equal(0, migrated.GetPuzzleStars(7));
    }

    [Fact]
    public void JsonRoundTrip_PreservesExpeditionsMilestonesAndAllState()
    {
        var store = new HighScoreStore();
        store.AddRun(420, 3, 5, 2, 777, 0.075, "2026-12-29", StardewSeason.Fall);
        store.RecordPuzzleClear(0, 1, 3);
        store.RecordPuzzleClear(7, 3, 3);
        store.RecordExpeditionRun(
            score: 1280,
            nodesCleared: 6,
            victory: true,
            season: StardewSeason.Winter,
            dailyLuck: 0.08,
            starTokens: 110,
            squad: new[] { HeroId.Baitang, HeroId.Chiyan, HeroId.Cinder },
            dateIso: "2026-12-31");

        string json = store.ToJson();
        HighScoreStore restored = HighScoreStore.FromJson(json);

        Assert.Equal(1, restored.TotalRuns);
        Assert.Equal(1, restored.ExpeditionRuns);
        Assert.Equal(1, restored.ExpeditionWins);
        Assert.Equal(1280, restored.BestExpeditionScore);
        Assert.True(restored.SaloonChampionUnlocked);
        Assert.Single(restored.TopExpeditions);
        Assert.Equal("0,1,4", restored.TopExpeditions[0].SquadCsv);
        Assert.Equal(3, restored.GetPuzzleStars(0));
        Assert.Equal(3, restored.GetPuzzleStars(7));
        Assert.Equal(6, restored.GetTotalPuzzleStars());
        Assert.Equal(5, restored.GetMilestones().Count);

        var board = new ArcadeBoard();
        restored.ApplyToBoard(board);
        Assert.Equal(3, board.PuzzleStars[0]);
        Assert.Equal(3, board.PuzzleStars[7]);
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
        Assert.Empty(store.TopExpeditions);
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
              "StarTokens": -99,
              "TopEndless": [
                { "Score": -50, "Wave": 0, "BestCombo": -2, "DailyLuck": 9.9, "Season": 99 }
              ],
              "Puzzles": {
                "0": { "Completed": true, "BestMoves": 1, "BestStars": 9 },
                "99": { "Completed": true, "BestMoves": 1, "BestStars": 3 },
                "abc": { "Completed": true, "BestMoves": 1, "BestStars": 3 }
              }
            }
            """);

        Assert.Equal(HighScoreStore.CurrentSchemaVersion, store.SchemaVersion);
        Assert.Equal(0, store.BestCombo);
        Assert.Equal(0, store.TotalRuns);
        Assert.Equal(0, store.StarTokens);
        Assert.Single(store.TopEndless);
        Assert.Equal(0, store.TopEndless[0].Score);
        Assert.Equal(1, store.TopEndless[0].Wave);
        Assert.Equal(0.1, store.TopEndless[0].DailyLuck, 6);
        Assert.Equal(3, store.TopEndless[0].Season);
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

    [Fact]
    public void AddRun_LargeInputsSaturateStarTokensWithoutOverflow()
    {
        var store = new HighScoreStore();
        store.AddRun(
            score: int.MaxValue,
            wave: int.MaxValue,
            bestCombo: 99,
            bonusShards: int.MaxValue,
            seed: 42,
            dailyLuck: 0.1,
            dateIso: "2026-12-31",
            season: StardewSeason.Summer);

        Assert.Equal(int.MaxValue, store.StarTokens);
        Assert.True(store.SaloonChampionUnlocked);
    }
}
