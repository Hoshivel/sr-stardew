using System;
using System.Globalization;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using SrStardew.Core;
using SrStardew.Mod.Menus;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using StardewValley.Menus;

namespace SrStardew.Mod;

/// <summary>
/// SMAPI 4.x entry point for Shattered Realms Arcade (碎界星盤).
/// Adds the third arcade cabinet to the Stardrop Saloon, registers the F8 hotkey,
/// seeds Endless runs from Stardew's daily luck, and persists local high scores safely.
/// </summary>
public sealed class ModEntry : Mod
{
    public const string CabinetAssetName = "Mods/Hoshivel.SrStardew/ArcadeCabinet";
    private const string SaveDataKey = "high-scores-v1";
    private const string GlobalDataKey = "global-high-scores-v1";

    private ModConfig _config = new();
    private HighScoreStore _highScores = new();
    private Texture2D? _cabinetTexture;

    public override void Entry(IModHelper helper)
    {
        _config = helper.ReadConfig<ModConfig>();
        _highScores = LoadHighScores();

        helper.Events.GameLoop.GameLaunched += OnGameLaunched;
        helper.Events.GameLoop.SaveLoaded += OnSaveLoaded;
        helper.Events.GameLoop.DayStarted += OnDayStarted;
        helper.Events.GameLoop.ReturnedToTitle += OnReturnedToTitle;
        helper.Events.Content.AssetRequested += OnAssetRequested;
        helper.Events.Content.AssetsInvalidated += OnAssetsInvalidated;
        helper.Events.Display.RenderedWorld += OnRenderedWorld;
        helper.Events.Input.ButtonPressed += OnButtonPressed;
    }

    private void OnGameLaunched(object? sender, GameLaunchedEventArgs e)
    {
        TryLoadCabinetTexture();
        RegisterGmcm();
    }

    private void OnSaveLoaded(object? sender, SaveLoadedEventArgs e)
    {
        _highScores = LoadHighScores();
    }

    private void OnDayStarted(object? sender, DayStartedEventArgs e)
    {
        _highScores = LoadHighScores();
    }

    private void OnReturnedToTitle(object? sender, ReturnedToTitleEventArgs e)
    {
        _highScores = LoadHighScores();
    }

    private void OnAssetRequested(object? sender, AssetRequestedEventArgs e)
    {
        if (e.NameWithoutLocale.IsEquivalentTo(CabinetAssetName))
        {
            e.LoadFromModFile<Texture2D>("assets/arcade-cabinet.png", AssetLoadPriority.Medium);
        }
    }

    private void OnAssetsInvalidated(object? sender, AssetsInvalidatedEventArgs e)
    {
        foreach (IAssetName name in e.NamesWithoutLocale)
        {
            if (name.IsEquivalentTo(CabinetAssetName))
            {
                _cabinetTexture = null;
                break;
            }
        }
    }

    private void OnRenderedWorld(object? sender, RenderedWorldEventArgs e)
    {
        if (!_config.SaloonCabinetEnabled || !Context.IsWorldReady)
        {
            return;
        }

        if (!string.Equals(Game1.currentLocation?.Name, "Saloon", StringComparison.Ordinal))
        {
            return;
        }

        if (_cabinetTexture == null || _cabinetTexture.IsDisposed)
        {
            TryLoadCabinetTexture();
            if (_cabinetTexture == null)
            {
                return;
            }
        }

        const int scale = 4;
        const int drawWidth = 16 * scale;
        const int drawHeight = 32 * scale;
        Vector2 worldPos = new(
            _config.SaloonTileX * Game1.tileSize,
            (_config.SaloonTileY - 1) * Game1.tileSize);
        Vector2 screenPos = Game1.GlobalToLocal(Game1.viewport, worldPos);

        // Skip drawing when outside the current viewport bounds.
        if (screenPos.X + drawWidth < 0 || screenPos.X > Game1.viewport.Width
            || screenPos.Y + drawHeight < 0 || screenPos.Y > Game1.viewport.Height)
        {
            return;
        }

        // Known v0.1.0 limitation: SMAPI Display.RenderedWorld renders with SpriteSortMode.Deferred,
        // so layerDepth does not Y-sort against players/NPCs walking directly south of the cabinet,
        // and no map tile collision is injected yet. Follow-up planned after verifying exact Maps/Saloon tiles.
        float layerDepth = Math.Clamp(
            ((_config.SaloonTileY + 1) * Game1.tileSize) / 10000f,
            0.001f,
            0.999f);

        e.SpriteBatch.Draw(
            _cabinetTexture,
            new Rectangle((int)screenPos.X, (int)screenPos.Y, drawWidth, drawHeight),
            null,
            Color.White,
            0f,
            Vector2.Zero,
            SpriteEffects.None,
            layerDepth);

        // Subtle golden star shimmer above the cabinet on lucky days.
        if (_config.DailyLuckBonus)
        {
            double luck = GetCurrentDailyLuck();
            if (luck > 0.02)
            {
                double t = Game1.currentGameTime?.TotalGameTime.TotalSeconds ?? 0.0;
                float pulse = 0.55f + 0.45f * (float)Math.Sin(t * 3.2);
                int bobY = (int)(Math.Sin(t * 2.4) * 3.0);
                Vector2 starCenter = new(screenPos.X + drawWidth / 2f, screenPos.Y - 10 + bobY);
                Color gold = new Color(255, 224, 102) * pulse;
                e.SpriteBatch.Draw(
                    Game1.staminaRect,
                    new Rectangle((int)starCenter.X - 2, (int)starCenter.Y - 7, 4, 14),
                    null,
                    gold,
                    0f,
                    Vector2.Zero,
                    SpriteEffects.None,
                    Math.Min(0.9999f, layerDepth + 0.001f));
                e.SpriteBatch.Draw(
                    Game1.staminaRect,
                    new Rectangle((int)starCenter.X - 7, (int)starCenter.Y - 2, 14, 4),
                    null,
                    gold,
                    0f,
                    Vector2.Zero,
                    SpriteEffects.None,
                    Math.Min(0.9999f, layerDepth + 0.001f));
            }
        }
    }

    private void OnButtonPressed(object? sender, ButtonPressedEventArgs e)
    {
        // Hotkey toggles the cabinet in-game when player is free, or via TitleMenu.subMenu on the title screen.
        if (e.Button == _config.ArcadeHotkey)
        {
            if (Game1.activeClickableMenu is ShatteredArcadeMenu openMenu)
            {
                Helper.Input.Suppress(e.Button);
                openMenu.CloseMenu();
                return;
            }

            if (!Context.IsWorldReady && TitleMenu.subMenu is ShatteredArcadeMenu subMenu)
            {
                Helper.Input.Suppress(e.Button);
                subMenu.CloseMenu();
                return;
            }

            if (Context.IsWorldReady && Context.IsPlayerFree)
            {
                Helper.Input.Suppress(e.Button);
                OpenArcadeMenu();
                return;
            }

            if (!Context.IsWorldReady
                && _config.AllowTitleScreenHotkey
                && Game1.activeClickableMenu is TitleMenu
                && TitleMenu.subMenu == null)
            {
                Helper.Input.Suppress(e.Button);
                OpenArcadeMenu();
                return;
            }
        }

        // Saloon cabinet interaction (base tile and upper half tile).
        if (!_config.SaloonCabinetEnabled || !Context.IsWorldReady || !Context.IsPlayerFree)
        {
            return;
        }

        if (!string.Equals(Game1.currentLocation?.Name, "Saloon", StringComparison.Ordinal))
        {
            return;
        }

        if (!e.Button.IsActionButton() && e.Button != SButton.MouseRight)
        {
            return;
        }

        Vector2 targetTile = e.Button == SButton.MouseRight ? e.Cursor.Tile : e.Cursor.GrabTile;
        int tx = (int)targetTile.X;
        int ty = (int)targetTile.Y;
        bool hitsCabinet = tx == _config.SaloonTileX
            && (ty == _config.SaloonTileY || ty == _config.SaloonTileY - 1);

        if (!hitsCabinet)
        {
            return;
        }

        // Ensure the player is close enough to interact when using mouse click.
        Vector2 playerTile = Game1.player.Tile;
        float dist = Vector2.Distance(playerTile, new Vector2(_config.SaloonTileX, _config.SaloonTileY));
        if (dist > 2.6f)
        {
            return;
        }

        Helper.Input.Suppress(e.Button);
        OpenArcadeMenu();
    }

    private void OpenArcadeMenu()
    {
        _highScores = LoadHighScores();
        double dailyLuck = _config.DailyLuckBonus ? GetCurrentDailyLuck() : 0.0;
        int baseSeed = ComputeDailyBaseSeed();

        PlaySound("bigSelect");
        var menu = new ShatteredArcadeMenu(
            Helper,
            Monitor,
            ModManifest,
            _highScores,
            SaveHighScores,
            PlaySound,
            dailyLuck,
            baseSeed);

        if (!Context.IsWorldReady && Game1.activeClickableMenu is TitleMenu)
        {
            TitleMenu.subMenu = menu;
        }
        else
        {
            Game1.activeClickableMenu = menu;
        }
    }

    private double GetCurrentDailyLuck()
    {
        if (!Context.IsWorldReady || Game1.player?.team == null)
        {
            return 0.0;
        }

        return ArcadeBoard.ClampDailyLuck(Game1.player.team.sharedDailyLuck.Value);
    }

    private static int ComputeDailyBaseSeed()
    {
        if (Context.IsWorldReady)
        {
            int days = Math.Max(1, Game1.stats?.DaysPlayed > 0 ? (int)Game1.stats.DaysPlayed : Game1.dayOfMonth);
            int idHash = unchecked((int)(Game1.uniqueIDForThisGame ^ (Game1.uniqueIDForThisGame >> 32)));
            return unchecked(idHash * 31 + days * 997 + Game1.year * 13);
        }

        DateTime today = DateTime.UtcNow.Date;
        return today.Year * 10000 + today.Month * 100 + today.Day;
    }

    private HighScoreStore LoadHighScores()
    {
        try
        {
            HighScoreStore? loaded = Context.IsWorldReady && Context.IsMainPlayer
                ? Helper.Data.ReadSaveData<HighScoreStore>(SaveDataKey)
                : Helper.Data.ReadGlobalData<HighScoreStore>(GlobalDataKey);

            if (loaded == null)
            {
                return new HighScoreStore();
            }

            loaded.Normalize();
            return loaded;
        }
        catch (Exception ex)
        {
            Monitor.Log($"Failed to load arcade high scores; starting fresh. Details: {ex.Message}", LogLevel.Warn);
            return new HighScoreStore();
        }
    }

    private void SaveHighScores(HighScoreStore store)
    {
        if (store == null)
        {
            return;
        }

        store.Normalize();
        try
        {
            if (Context.IsWorldReady && Context.IsMainPlayer)
            {
                Helper.Data.WriteSaveData(SaveDataKey, store);
            }
            else
            {
                Helper.Data.WriteGlobalData(GlobalDataKey, store);
            }
        }
        catch (Exception ex)
        {
            Monitor.Log($"Failed to save arcade high scores: {ex.Message}", LogLevel.Warn);
        }
    }

    private void TryLoadCabinetTexture()
    {
        try
        {
            _cabinetTexture = Helper.GameContent.Load<Texture2D>(CabinetAssetName);
        }
        catch (Exception ex)
        {
            Monitor.Log($"Unable to load cabinet texture '{CabinetAssetName}': {ex.Message}", LogLevel.Warn);
            _cabinetTexture = null;
        }
    }

    private void PlaySound(string cue)
    {
        if (!_config.SoundEnabled || string.IsNullOrEmpty(cue))
        {
            return;
        }

        try
        {
            Game1.playSound(cue);
        }
        catch (Exception ex)
        {
            Monitor.Log($"Sound cue '{cue}' could not play: {ex.Message}", LogLevel.Trace);
        }
    }

    private void RegisterGmcm()
    {
        IGenericModConfigMenuApi? api = Helper.ModRegistry.GetApi<IGenericModConfigMenuApi>(
            "spacechase0.GenericModConfigMenu");
        if (api == null)
        {
            return;
        }

        api.Register(
            mod: ModManifest,
            reset: () => _config = new ModConfig(),
            save: () => Helper.WriteConfig(_config));

        api.AddSectionTitle(
            ModManifest,
            () => Helper.Translation.Get("config.section.main"));

        api.AddKeybind(
            ModManifest,
            () => _config.ArcadeHotkey,
            v => _config.ArcadeHotkey = v,
            () => Helper.Translation.Get("config.hotkey.name"),
            () => Helper.Translation.Get("config.hotkey.tooltip"));

        api.AddBoolOption(
            ModManifest,
            () => _config.SaloonCabinetEnabled,
            v => _config.SaloonCabinetEnabled = v,
            () => Helper.Translation.Get("config.cabinet.name"),
            () => Helper.Translation.Get("config.cabinet.tooltip"));

        api.AddNumberOption(
            ModManifest,
            () => _config.SaloonTileX,
            v => _config.SaloonTileX = v,
            () => Helper.Translation.Get("config.tile_x.name"),
            () => Helper.Translation.Get("config.tile_x.tooltip"),
            min: 0,
            max: 60);

        api.AddNumberOption(
            ModManifest,
            () => _config.SaloonTileY,
            v => _config.SaloonTileY = v,
            () => Helper.Translation.Get("config.tile_y.name"),
            () => Helper.Translation.Get("config.tile_y.tooltip"),
            min: 1,
            max: 60);

        api.AddBoolOption(
            ModManifest,
            () => _config.SoundEnabled,
            v => _config.SoundEnabled = v,
            () => Helper.Translation.Get("config.sound.name"),
            () => Helper.Translation.Get("config.sound.tooltip"));

        api.AddBoolOption(
            ModManifest,
            () => _config.DailyLuckBonus,
            v => _config.DailyLuckBonus = v,
            () => Helper.Translation.Get("config.luck.name"),
            () => Helper.Translation.Get("config.luck.tooltip"));

        api.AddBoolOption(
            ModManifest,
            () => _config.AllowTitleScreenHotkey,
            v => _config.AllowTitleScreenHotkey = v,
            () => Helper.Translation.Get("config.title_hotkey.name"),
            () => Helper.Translation.Get("config.title_hotkey.tooltip"));

        api.AddSectionTitle(
            ModManifest,
            () => Helper.Translation.Get("config.section.about"));

        api.AddParagraph(
            ModManifest,
            () => Helper.Translation.Get("config.about.paragraph", new
            {
                version = ModManifest.Version.ToString(),
                website = "sr.hoshivel.com",
                demo = "demo.sr.hoshivel.com",
                day = Context.IsWorldReady ? Game1.dayOfMonth.ToString(CultureInfo.InvariantCulture) : "-",
            }));
    }
}
