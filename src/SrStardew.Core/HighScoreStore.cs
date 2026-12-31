using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.Json;

namespace SrStardew.Core;

/// <summary>
/// Single leaderboard entry for Endless Saloon Arcade mode.
/// Plain public POCO compatible with both System.Text.Json and SMAPI's Newtonsoft.Json.
/// </summary>
public sealed class HighScoreEntry
{
    public int Score { get; set; }
    public int Wave { get; set; }
    public int BestCombo { get; set; }
    public int BonusShards { get; set; }
    public int Seed { get; set; }
    public double DailyLuck { get; set; }
    public int Season { get; set; }
    public string DateIso { get; set; } = string.Empty;
}

/// <summary>
/// Single completed Expedition entry for Mode 1 leaderboard history.
/// </summary>
public sealed class ExpeditionScoreEntry
{
    public int Score { get; set; }
    public int NodesCleared { get; set; }
    public bool Victory { get; set; }
    public int Season { get; set; }
    public double DailyLuck { get; set; }
    public int StarTokens { get; set; }
    public string SquadCsv { get; set; } = string.Empty;
    public string DateIso { get; set; } = string.Empty;
}

/// <summary>
/// Best completion record for one handcrafted Elemental Alchemy Trial.
/// </summary>
public sealed class PuzzleRecord
{
    public bool Completed { get; set; }
    public int BestMoves { get; set; }
    public int BestStars { get; set; }
}

/// <summary>
/// Computed milestone status for Gus's Saloon Arcade Trophy Tracker (non-persisted view).
/// </summary>
public sealed record SaloonMilestone(
    string Id,
    string NameKey,
    bool Unlocked,
    int Current,
    int Target);

/// <summary>
/// Pure JSON-serializable local arcade high-score and milestone store for Shattered Realms Arcade.
/// Backward-compatible with v0.1.0 SchemaVersion 1 saves (preserving Top-5 Endless runs and Puzzles 0..5)
/// while adding v1.0.0 8-Trial mastery (24/24 stars), Expedition history, Star Tokens, and Gus's Saloon Champion trophy.
/// Never alters vanilla Stardew Valley gold, items, or farm balance.
/// </summary>
public sealed class HighScoreStore
{
    public const int CurrentSchemaVersion = 2;
    public const int MaxEndlessEntries = 5;
    public const int MaxExpeditionEntries = 5;
    public const int PuzzleCount = ArcadeBoard.PuzzleCount;
    public const int ChampionWaveRequirement = 5;
    public const int ChampionScoreRequirement = 1500;
    public const int StarTokenMilestoneTarget = 250;

    private const int MaxDateIsoLength = 32;
    private const int MaxSquadCsvLength = 48;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
    };

    public int SchemaVersion { get; set; } = CurrentSchemaVersion;
    public int BestCombo { get; set; }
    public int TotalRuns { get; set; }
    public int StarTokens { get; set; }
    public int ExpeditionRuns { get; set; }
    public int ExpeditionWins { get; set; }
    public int BestExpeditionScore { get; set; }
    public bool SaloonChampionUnlocked { get; set; }
    public List<HighScoreEntry> TopEndless { get; set; } = new();
    public List<ExpeditionScoreEntry> TopExpeditions { get; set; } = new();
    public Dictionary<string, PuzzleRecord> Puzzles { get; set; } = new();

    public void AddRun(
        int score,
        int wave,
        int bestCombo,
        int bonusShards,
        int seed,
        double dailyLuck,
        string dateIso = "",
        StardewSeason season = StardewSeason.Spring)
    {
        Normalize();
        if (TotalRuns < int.MaxValue)
        {
            TotalRuns++;
        }

        int safeScore = Math.Max(0, score);
        int safeWave = Math.Max(1, wave);
        int safeCombo = Math.Max(0, bestCombo);
        int safeShards = Math.Max(0, bonusShards);

        if (safeCombo > BestCombo)
        {
            BestCombo = safeCombo;
        }

        long earnedTokensLong = (long)safeWave * 5L + (long)safeShards * 3L + (long)safeScore / 100L;
        int earnedTokens = earnedTokensLong >= int.MaxValue ? int.MaxValue : (int)Math.Max(0L, earnedTokensLong);
        AddStarTokens(earnedTokens);

        TopEndless.Add(new HighScoreEntry
        {
            Score = safeScore,
            Wave = safeWave,
            BestCombo = safeCombo,
            BonusShards = safeShards,
            Seed = seed,
            DailyLuck = ArcadeBoard.ClampDailyLuck(dailyLuck),
            Season = (int)(Enum.IsDefined(typeof(StardewSeason), season) ? season : StardewSeason.Spring),
            DateIso = CapString(dateIso, MaxDateIsoLength),
        });

        SortAndTrimEndless();
        EvaluateChampionMilestone();
    }

    public void RecordExpeditionRun(
        int score,
        int nodesCleared,
        bool victory,
        StardewSeason season,
        double dailyLuck,
        int starTokens,
        IReadOnlyList<HeroId>? squad = null,
        string dateIso = "")
    {
        Normalize();
        if (ExpeditionRuns < int.MaxValue)
        {
            ExpeditionRuns++;
        }

        if (victory && ExpeditionWins < int.MaxValue)
        {
            ExpeditionWins++;
        }

        int safeScore = Math.Max(0, score);
        if (safeScore > BestExpeditionScore)
        {
            BestExpeditionScore = safeScore;
        }

        int safeTokens = Math.Max(0, starTokens);
        AddStarTokens(safeTokens);

        string squadCsv = string.Empty;
        if (squad != null && squad.Count > 0)
        {
            var parts = new string[squad.Count];
            for (int i = 0; i < squad.Count; i++)
            {
                parts[i] = ((int)squad[i]).ToString(CultureInfo.InvariantCulture);
            }

            squadCsv = string.Join(",", parts);
        }

        TopExpeditions.Add(new ExpeditionScoreEntry
        {
            Score = safeScore,
            NodesCleared = Math.Clamp(nodesCleared, 0, ExpeditionCatalog.ConstellationNodeCount),
            Victory = victory,
            Season = (int)(Enum.IsDefined(typeof(StardewSeason), season) ? season : StardewSeason.Spring),
            DailyLuck = ArcadeBoard.ClampDailyLuck(dailyLuck),
            StarTokens = safeTokens,
            SquadCsv = CapString(squadCsv, MaxSquadCsvLength),
            DateIso = CapString(dateIso, MaxDateIsoLength),
        });

        SortAndTrimExpeditions();
        EvaluateChampionMilestone();
    }

    public bool RecordPuzzleClear(int puzzleIndex, int moves, int stars)
    {
        Normalize();
        if (puzzleIndex < 0 || puzzleIndex >= PuzzleCount)
        {
            return false;
        }

        int safeMoves = Math.Max(1, moves);
        int safeStars = Math.Clamp(stars, 1, 3);
        string key = puzzleIndex.ToString(CultureInfo.InvariantCulture);

        if (!Puzzles.TryGetValue(key, out PuzzleRecord? existing) || existing == null)
        {
            Puzzles[key] = new PuzzleRecord
            {
                Completed = true,
                BestMoves = safeMoves,
                BestStars = safeStars,
            };
            AddStarTokens(safeStars * 10);
            EvaluateChampionMilestone();
            return true;
        }

        bool improved = false;
        if (!existing.Completed)
        {
            existing.Completed = true;
            existing.BestMoves = safeMoves;
            existing.BestStars = safeStars;
            AddStarTokens(safeStars * 10);
            EvaluateChampionMilestone();
            return true;
        }

        if (safeStars > existing.BestStars)
        {
            int deltaStars = safeStars - existing.BestStars;
            existing.BestStars = safeStars;
            AddStarTokens(deltaStars * 10);
            improved = true;
        }

        if (existing.BestMoves <= 0 || safeMoves < existing.BestMoves)
        {
            existing.BestMoves = safeMoves;
            improved = true;
        }

        EvaluateChampionMilestone();
        return improved;
    }

    public int GetPuzzleStars(int puzzleIndex)
    {
        if (puzzleIndex < 0 || puzzleIndex >= PuzzleCount || Puzzles == null)
        {
            return 0;
        }

        string key = puzzleIndex.ToString(CultureInfo.InvariantCulture);
        if (Puzzles.TryGetValue(key, out PuzzleRecord? record) && record != null)
        {
            return Math.Clamp(record.BestStars, 0, 3);
        }

        return 0;
    }

    public int GetTotalPuzzleStars()
    {
        int total = 0;
        for (int i = 0; i < PuzzleCount; i++)
        {
            total += GetPuzzleStars(i);
        }

        return total;
    }

    public int GetCompletedPuzzleCount()
    {
        int count = 0;
        for (int i = 0; i < PuzzleCount; i++)
        {
            if (GetPuzzleStars(i) > 0)
            {
                count++;
            }
        }

        return count;
    }

    public int GetHighestEndlessWave()
    {
        int max = 0;
        if (TopEndless != null)
        {
            for (int i = 0; i < TopEndless.Count; i++)
            {
                if (TopEndless[i] != null && TopEndless[i].Wave > max)
                {
                    max = TopEndless[i].Wave;
                }
            }
        }

        return max;
    }

    public int GetHighestEndlessScore()
    {
        return TopEndless != null && TopEndless.Count > 0 && TopEndless[0] != null
            ? Math.Max(0, TopEndless[0].Score)
            : 0;
    }

    /// <summary>
    /// Computes Gus's Saloon Arcade Trophy milestone progress.
    /// </summary>
    public IReadOnlyList<SaloonMilestone> GetMilestones()
    {
        int totalStars = GetTotalPuzzleStars();
        int maxStars = ArcadeBoard.MaxPuzzleStars;
        int bestWave = GetHighestEndlessWave();
        return new SaloonMilestone[]
        {
            new("trials_master", "milestone.trials_master", totalStars >= maxStars, totalStars, maxStars),
            new("expedition_boss", "milestone.expedition_boss", ExpeditionWins > 0, Math.Min(1, ExpeditionWins), 1),
            new("endless_wave5", "milestone.endless_wave5", bestWave >= ChampionWaveRequirement, Math.Min(ChampionWaveRequirement, bestWave), ChampionWaveRequirement),
            new("star_tokens", "milestone.star_tokens", StarTokens >= StarTokenMilestoneTarget, Math.Min(StarTokenMilestoneTarget, StarTokens), StarTokenMilestoneTarget),
            new("saloon_champion", "milestone.saloon_champion", SaloonChampionUnlocked, SaloonChampionUnlocked ? 1 : 0, 1),
        };
    }

    public void ApplyToBoard(ArcadeBoard board)
    {
        if (board == null)
        {
            return;
        }

        for (int i = 0; i < PuzzleCount; i++)
        {
            int stars = GetPuzzleStars(i);
            if (stars > 0)
            {
                board.SetPuzzleStars(i, stars);
            }
        }
    }

    public void Normalize()
    {
        // Backward-compatible upgrade from v0.1.0 SchemaVersion 1 (or corrupt 0) -> CurrentSchemaVersion (2).
        if (SchemaVersion < CurrentSchemaVersion)
        {
            SchemaVersion = CurrentSchemaVersion;
        }

        if (BestCombo < 0) BestCombo = 0;
        if (TotalRuns < 0) TotalRuns = 0;
        if (StarTokens < 0) StarTokens = 0;
        if (ExpeditionRuns < 0) ExpeditionRuns = 0;
        if (ExpeditionWins < 0) ExpeditionWins = 0;
        if (BestExpeditionScore < 0) BestExpeditionScore = 0;

        TopEndless ??= new List<HighScoreEntry>();
        TopExpeditions ??= new List<ExpeditionScoreEntry>();
        Puzzles ??= new Dictionary<string, PuzzleRecord>();

        var cleanEntries = new List<HighScoreEntry>(TopEndless.Count);
        foreach (HighScoreEntry? entry in TopEndless)
        {
            if (entry == null) continue;
            cleanEntries.Add(new HighScoreEntry
            {
                Score = Math.Max(0, entry.Score),
                Wave = Math.Max(1, entry.Wave),
                BestCombo = Math.Max(0, entry.BestCombo),
                BonusShards = Math.Max(0, entry.BonusShards),
                Seed = entry.Seed,
                DailyLuck = ArcadeBoard.ClampDailyLuck(entry.DailyLuck),
                Season = Math.Clamp(entry.Season, 0, 3),
                DateIso = CapString(entry.DateIso, MaxDateIsoLength),
            });
        }

        TopEndless = cleanEntries;
        SortAndTrimEndless();

        var cleanExpeditions = new List<ExpeditionScoreEntry>(TopExpeditions.Count);
        foreach (ExpeditionScoreEntry? entry in TopExpeditions)
        {
            if (entry == null) continue;
            cleanExpeditions.Add(new ExpeditionScoreEntry
            {
                Score = Math.Max(0, entry.Score),
                NodesCleared = Math.Clamp(entry.NodesCleared, 0, ExpeditionCatalog.ConstellationNodeCount),
                Victory = entry.Victory,
                Season = Math.Clamp(entry.Season, 0, 3),
                DailyLuck = ArcadeBoard.ClampDailyLuck(entry.DailyLuck),
                StarTokens = Math.Max(0, entry.StarTokens),
                SquadCsv = CapString(entry.SquadCsv, MaxSquadCsvLength),
                DateIso = CapString(entry.DateIso, MaxDateIsoLength),
            });
        }

        TopExpeditions = cleanExpeditions;
        SortAndTrimExpeditions();

        var cleanPuzzles = new Dictionary<string, PuzzleRecord>();
        foreach (KeyValuePair<string, PuzzleRecord> kv in Puzzles)
        {
            if (!int.TryParse(kv.Key, NumberStyles.Integer, CultureInfo.InvariantCulture, out int idx))
            {
                continue;
            }

            if (idx < 0 || idx >= PuzzleCount || kv.Value == null)
            {
                continue;
            }

            string normalizedKey = idx.ToString(CultureInfo.InvariantCulture);
            var candidate = new PuzzleRecord
            {
                Completed = kv.Value.Completed || kv.Value.BestStars > 0,
                BestMoves = Math.Max(0, kv.Value.BestMoves),
                BestStars = Math.Clamp(kv.Value.BestStars, 0, 3),
            };

            if (!cleanPuzzles.TryGetValue(normalizedKey, out PuzzleRecord? existing) || IsBetterPuzzleRecord(candidate, existing))
            {
                cleanPuzzles[normalizedKey] = candidate;
            }
        }

        Puzzles = cleanPuzzles;
        EvaluateChampionMilestone();
    }

    private void AddStarTokens(int amount)
    {
        if (amount <= 0)
        {
            return;
        }

        long sum = (long)StarTokens + amount;
        StarTokens = sum >= int.MaxValue ? int.MaxValue : (int)sum;
    }

    private void EvaluateChampionMilestone()
    {
        if (SaloonChampionUnlocked)
        {
            return;
        }

        if (ExpeditionWins > 0
            || GetTotalPuzzleStars() >= ArcadeBoard.MaxPuzzleStars
            || GetHighestEndlessWave() >= ChampionWaveRequirement
            || GetHighestEndlessScore() >= ChampionScoreRequirement)
        {
            SaloonChampionUnlocked = true;
        }
    }

    private static string CapString(string? value, int maxLen)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        return value.Length <= maxLen ? value : value.Substring(0, maxLen);
    }

    private static bool IsBetterPuzzleRecord(PuzzleRecord candidate, PuzzleRecord existing)
    {
        if (candidate.BestStars != existing.BestStars)
        {
            return candidate.BestStars > existing.BestStars;
        }

        if (candidate.Completed != existing.Completed)
        {
            return candidate.Completed;
        }

        if (candidate.BestMoves > 0 && existing.BestMoves > 0)
        {
            return candidate.BestMoves < existing.BestMoves;
        }

        return candidate.BestMoves > 0 && existing.BestMoves == 0;
    }

    public string ToJson()
    {
        Normalize();
        return JsonSerializer.Serialize(this, JsonOptions);
    }

    public static HighScoreStore FromJson(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return new HighScoreStore();
        }

        try
        {
            HighScoreStore? parsed = JsonSerializer.Deserialize<HighScoreStore>(json, JsonOptions);
            if (parsed == null)
            {
                return new HighScoreStore();
            }

            parsed.Normalize();
            return parsed;
        }
        catch (JsonException)
        {
            return new HighScoreStore();
        }
    }

    private void SortAndTrimEndless()
    {
        TopEndless.Sort((a, b) =>
        {
            int cmp = b.Score.CompareTo(a.Score);
            if (cmp != 0) return cmp;
            cmp = b.Wave.CompareTo(a.Wave);
            if (cmp != 0) return cmp;
            cmp = b.BestCombo.CompareTo(a.BestCombo);
            if (cmp != 0) return cmp;
            return string.Compare(a.DateIso, b.DateIso, StringComparison.Ordinal);
        });

        if (TopEndless.Count > MaxEndlessEntries)
        {
            TopEndless.RemoveRange(MaxEndlessEntries, TopEndless.Count - MaxEndlessEntries);
        }
    }

    private void SortAndTrimExpeditions()
    {
        TopExpeditions.Sort((a, b) =>
        {
            int cmp = b.Victory.CompareTo(a.Victory);
            if (cmp != 0) return cmp;
            cmp = b.Score.CompareTo(a.Score);
            if (cmp != 0) return cmp;
            cmp = b.NodesCleared.CompareTo(a.NodesCleared);
            if (cmp != 0) return cmp;
            return string.Compare(a.DateIso, b.DateIso, StringComparison.Ordinal);
        });

        if (TopExpeditions.Count > MaxExpeditionEntries)
        {
            TopExpeditions.RemoveRange(MaxExpeditionEntries, TopExpeditions.Count - MaxExpeditionEntries);
        }
    }
}
