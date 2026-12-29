using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.Json;

namespace SrStardew.Core;

/// <summary>
/// Single leaderboard entry for Endless Saloon Arcade mode.
/// </summary>
public sealed class HighScoreEntry
{
    public int Score { get; set; }
    public int Wave { get; set; }
    public int BestCombo { get; set; }
    public int BonusShards { get; set; }
    public int Seed { get; set; }
    public double DailyLuck { get; set; }
    public string DateIso { get; set; } = string.Empty;
}

/// <summary>
/// Best completion record for one handcrafted puzzle.
/// </summary>
public sealed class PuzzleRecord
{
    public bool Completed { get; set; }
    public int BestMoves { get; set; }
    public int BestStars { get; set; }
}

/// <summary>
/// Pure System.Text.Json-serializable local high-score tracker for Shattered Realms Arcade.
/// Stores Top 5 Endless scores, puzzle star records, best combo, and total runs.
/// </summary>
public sealed class HighScoreStore
{
    public const int MaxEndlessEntries = 5;
    public const int PuzzleCount = ArcadeBoard.PuzzleCount;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
    };

    public int SchemaVersion { get; set; } = 1;
    public int BestCombo { get; set; }
    public int TotalRuns { get; set; }
    public List<HighScoreEntry> TopEndless { get; set; } = new();
    public Dictionary<string, PuzzleRecord> Puzzles { get; set; } = new();

    public void AddRun(
        int score,
        int wave,
        int bestCombo,
        int bonusShards,
        int seed,
        double dailyLuck,
        string dateIso = "")
    {
        Normalize();
        if (TotalRuns < int.MaxValue)
        {
            TotalRuns++;
        }

        int safeCombo = Math.Max(0, bestCombo);
        if (safeCombo > BestCombo)
        {
            BestCombo = safeCombo;
        }

        TopEndless.Add(new HighScoreEntry
        {
            Score = Math.Max(0, score),
            Wave = Math.Max(1, wave),
            BestCombo = safeCombo,
            BonusShards = Math.Max(0, bonusShards),
            Seed = seed,
            DailyLuck = ArcadeBoard.ClampDailyLuck(dailyLuck),
            DateIso = CapDateIso(dateIso),
        });

        SortAndTrimEndless();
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
            return true;
        }

        bool improved = false;
        if (!existing.Completed)
        {
            existing.Completed = true;
            existing.BestMoves = safeMoves;
            existing.BestStars = safeStars;
            return true;
        }

        if (safeStars > existing.BestStars)
        {
            existing.BestStars = safeStars;
            improved = true;
        }

        if (existing.BestMoves <= 0 || safeMoves < existing.BestMoves)
        {
            existing.BestMoves = safeMoves;
            improved = true;
        }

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
        if (SchemaVersion < 1)
        {
            SchemaVersion = 1;
        }

        if (BestCombo < 0)
        {
            BestCombo = 0;
        }

        if (TotalRuns < 0)
        {
            TotalRuns = 0;
        }

        TopEndless ??= new List<HighScoreEntry>();
        Puzzles ??= new Dictionary<string, PuzzleRecord>();

        var cleanEntries = new List<HighScoreEntry>(TopEndless.Count);
        foreach (HighScoreEntry? entry in TopEndless)
        {
            if (entry == null)
            {
                continue;
            }

            cleanEntries.Add(new HighScoreEntry
            {
                Score = Math.Max(0, entry.Score),
                Wave = Math.Max(1, entry.Wave),
                BestCombo = Math.Max(0, entry.BestCombo),
                BonusShards = Math.Max(0, entry.BonusShards),
                Seed = entry.Seed,
                DailyLuck = ArcadeBoard.ClampDailyLuck(entry.DailyLuck),
                DateIso = CapDateIso(entry.DateIso),
            });
        }

        TopEndless = cleanEntries;
        SortAndTrimEndless();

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
    }

    private const int MaxDateIsoLength = 32;

    private static string CapDateIso(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        return value.Length <= MaxDateIsoLength ? value : value.Substring(0, MaxDateIsoLength);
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
            if (cmp != 0)
            {
                return cmp;
            }

            cmp = b.Wave.CompareTo(a.Wave);
            if (cmp != 0)
            {
                return cmp;
            }

            cmp = b.BestCombo.CompareTo(a.BestCombo);
            if (cmp != 0)
            {
                return cmp;
            }

            return string.Compare(a.DateIso, b.DateIso, StringComparison.Ordinal);
        });

        if (TopEndless.Count > MaxEndlessEntries)
        {
            TopEndless.RemoveRange(MaxEndlessEntries, TopEndless.Count - MaxEndlessEntries);
        }
    }
}
