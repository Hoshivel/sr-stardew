using System;

namespace SrStardew.Core;

/// <summary>
/// Stardew Valley seasonal cycle synced from live Game1.currentSeason.
/// Alters Expedition and Endless modifiers while never altering Trial puzzle solvability.
/// </summary>
public enum StardewSeason
{
    Spring = 0,
    Summer = 1,
    Fall = 2,
    Winter = 3,
}

/// <summary>
/// Deterministic seasonal gameplay modifiers applied to Expedition and Endless runs.
/// </summary>
public sealed record SeasonEffect(
    StardewSeason Season,
    string NameKey,
    string DescKey,
    int FlameBonusDamage,
    int FrostBonusDamage,
    int VinePoisonBonusDamage,
    int HighGroundBonusPercent,
    int BattleStartHeal,
    int UltGainBonusPercent,
    int ScoreBonusPercent,
    int ChilledEnemyDamagePenalty);

/// <summary>
/// Pure helper methods for syncing Stardew Valley seasons and clamped daily luck.
/// </summary>
public static class StardewModifiers
{
    public const int BaseHighGroundBonusPercent = 25;

    private static readonly SeasonEffect[] Effects =
    {
        new(
            StardewSeason.Spring,
            "season.spring.name",
            "season.spring.desc",
            FlameBonusDamage: 0,
            FrostBonusDamage: 0,
            VinePoisonBonusDamage: 1,
            HighGroundBonusPercent: BaseHighGroundBonusPercent,
            BattleStartHeal: 2,
            UltGainBonusPercent: 0,
            ScoreBonusPercent: 0,
            ChilledEnemyDamagePenalty: 0),
        new(
            StardewSeason.Summer,
            "season.summer.name",
            "season.summer.desc",
            FlameBonusDamage: 1,
            FrostBonusDamage: 0,
            VinePoisonBonusDamage: 0,
            HighGroundBonusPercent: BaseHighGroundBonusPercent,
            BattleStartHeal: 0,
            UltGainBonusPercent: 5,
            ScoreBonusPercent: 0,
            ChilledEnemyDamagePenalty: 0),
        new(
            StardewSeason.Fall,
            "season.fall.name",
            "season.fall.desc",
            FlameBonusDamage: 0,
            FrostBonusDamage: 0,
            VinePoisonBonusDamage: 0,
            HighGroundBonusPercent: 35,
            BattleStartHeal: 0,
            UltGainBonusPercent: 0,
            ScoreBonusPercent: 15,
            ChilledEnemyDamagePenalty: 0),
        new(
            StardewSeason.Winter,
            "season.winter.name",
            "season.winter.desc",
            FlameBonusDamage: 0,
            FrostBonusDamage: 1,
            VinePoisonBonusDamage: 0,
            HighGroundBonusPercent: BaseHighGroundBonusPercent,
            BattleStartHeal: 0,
            UltGainBonusPercent: 0,
            ScoreBonusPercent: 0,
            ChilledEnemyDamagePenalty: 1),
    };

    /// <summary>
    /// Safely parses Stardew Valley's Game1.currentSeason string ("spring", "summer", "fall", "winter").
    /// </summary>
    public static StardewSeason ParseSeason(string? seasonName)
    {
        if (string.IsNullOrWhiteSpace(seasonName))
        {
            return StardewSeason.Spring;
        }

        string trimmed = seasonName.Trim();
        if (string.Equals(trimmed, "summer", StringComparison.OrdinalIgnoreCase))
        {
            return StardewSeason.Summer;
        }

        if (string.Equals(trimmed, "fall", StringComparison.OrdinalIgnoreCase)
            || string.Equals(trimmed, "autumn", StringComparison.OrdinalIgnoreCase))
        {
            return StardewSeason.Fall;
        }

        if (string.Equals(trimmed, "winter", StringComparison.OrdinalIgnoreCase))
        {
            return StardewSeason.Winter;
        }

        return StardewSeason.Spring;
    }

    public static SeasonEffect GetSeasonEffect(StardewSeason season)
    {
        int idx = (int)season;
        if (idx < 0 || idx >= Effects.Length)
        {
            return Effects[0];
        }

        return Effects[idx];
    }

    /// <summary>
    /// Applies a percentage damage bonus (e.g., +25% High-Ground) rounding up so even low hits feel impactful.
    /// </summary>
    public static int ApplyPercentBonus(int baseDamage, int bonusPercent)
    {
        if (baseDamage <= 0 || bonusPercent <= 0)
        {
            return Math.Max(0, baseDamage);
        }

        int extra = (int)Math.Ceiling(baseDamage * (bonusPercent / 100.0));
        return baseDamage + Math.Max(1, extra);
    }
}
