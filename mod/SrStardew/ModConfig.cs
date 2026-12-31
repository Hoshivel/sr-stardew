using StardewModdingAPI;

namespace SrStardew.Mod;

/// <summary>
/// User-configurable options for Shattered Realms Arcade (saved to config.json and exposed via GMCM).
/// </summary>
public sealed class ModConfig
{
    /// <summary>Hotkey to toggle or open the Shattered Astrolabe arcade cabinet UI.</summary>
    public SButton ArcadeHotkey { get; set; } = SButton.F8;

    /// <summary>Whether to patch and enable the third arcade cabinet inside the Stardrop Saloon map.</summary>
    public bool SaloonCabinetEnabled { get; set; } = true;

    /// <summary>
    /// Base tile X coordinate for the Saloon cabinet (Buildings layer with Action property).
    /// Adjust in config.json or GMCM if map overhauls relocate the arcade corner.
    /// </summary>
    public int SaloonTileX { get; set; } = 37;

    /// <summary>
    /// Base tile Y coordinate for the Saloon cabinet (upper marquee renders on Front layer at Y - 1).
    /// </summary>
    public int SaloonTileY { get; set; } = 17;

    /// <summary>Whether to play subtle Stardew UI/arcade sound effects during gameplay.</summary>
    public bool SoundEnabled { get; set; } = true;

    /// <summary>Whether Stardew's daily luck gently seeds Expedition/Endless runs and bonus shard odds.</summary>
    public bool DailyLuckBonus { get; set; } = true;

    /// <summary>Whether Stardew's current season (Spring/Summer/Fall/Winter) applies seasonal arcade modifiers.</summary>
    public bool SeasonModifiersEnabled { get; set; } = true;

    /// <summary>Whether pressing the hotkey on the title screen opens the standalone arcade UI.</summary>
    public bool AllowTitleScreenHotkey { get; set; } = true;
}
