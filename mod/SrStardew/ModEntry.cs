using System;
using System.Globalization;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using SrStardew.Core;
using SrStardew.Mod.Menus;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewModdingAPI.Utilities;
using StardewValley;
using StardewValley.Menus;
using xTile;
using xTile.Layers;
using xTile.Tiles;

namespace SrStardew.Mod;

/// <summary>
/// SMAPI 4.x / Stardew Valley 1.6 entry point for Shattered Realms Arcade (碎界星盤) v1.0.0.
/// Safely patches the third gilded CRT arcade cabinet into Maps/Saloon with native tile collision and Y-sorting,
/// registers the F8 hotkey and tile action, syncs live Stardew Season + Daily Luck, and persists high scores
/// safely across single-player, co-op farmhands, and split-screen via PerScreen state.
/// </summary>
public sealed class ModEntry : Mod
{
    public const string CabinetAssetName = "Mods/Hoshivel.SrStardew/ArcadeCabinet";
    public const string CabinetTileSheetId = "z_Hoshivel_SrStardew_Cabinet";
    public const string CabinetTileAction = "Hoshivel.SrStardew_Arcade";
    public const string ArcadeSheetRelativePath = "assets/sr-arcade-sheet.png";

    private const string SaveDataKey = "high-scores-v1";
    private const string GlobalDataKey = "global-high-scores-v1";

    private ModConfig _config = new();
    private PerScreen<HighScoreStore> _highScores = null!;
    private Texture2D? _arcadeSheet;

    public override void Entry(IModHelper helper)
    {
        _config = helper.ReadConfig<ModConfig>();
        _highScores = new PerScreen<HighScoreStore>(LoadHighScores);

        helper.Events.GameLoop.GameLaunched += OnGameLaunched;
        helper.Events.GameLoop.SaveLoaded += OnSaveLoaded;
        helper.Events.GameLoop.DayStarted += OnDayStarted;
        helper.Events.GameLoop.ReturnedToTitle += OnReturnedToTitle;
        helper.Events.Content.AssetRequested += OnAssetRequested;
        helper.Events.Display.RenderedWorld += OnRenderedWorld;
        helper.Events.Input.ButtonPressed += OnButtonPressed;
    }

    private void OnGameLaunched(object? sender, GameLaunchedEventArgs e)
    {
        TryLoadArcadeSheet();
        GameLocation.RegisterTileAction(CabinetTileAction, HandleCabinetTileAction);
        RegisterGmcm();
    }

    private void OnSaveLoaded(object? sender, SaveLoadedEventArgs e)
    {
        _highScores.Value = LoadHighScores();
    }

    private void OnDayStarted(object? sender, DayStartedEventArgs e)
    {
        _highScores.Value = LoadHighScores();
    }

    private void OnReturnedToTitle(object? sender, ReturnedToTitleEventArgs e)
    {
        _highScores.Value = LoadHighScores();
    }

    private void OnAssetRequested(object? sender, AssetRequestedEventArgs e)
    {
        if (e.NameWithoutLocale.IsEquivalentTo(CabinetAssetName))
        {
            e.LoadFromModFile<Texture2D>("assets/arcade-cabinet.png", AssetLoadPriority.Medium);
            return;
        }

        if (_config.SaloonCabinetEnabled && e.NameWithoutLocale.IsEquivalentTo("Maps/Saloon"))
        {
            e.Edit(EditSaloonMap, AssetEditPriority.Late);
        }
    }

    private void EditSaloonMap(IAssetData asset)
    {
        Map map = asset.AsMap().Data;
        Layer? buildings = map.GetLayer("Buildings");
        Layer? front = map.GetLayer("Front");
        if (buildings == null || front == null)
        {
            Monitor.Log("Maps/Saloon is missing Buildings or Front layer; skipping cabinet patch.", LogLevel.Warn);
            return;
        }

        int x = _config.SaloonTileX;
        int y = _config.SaloonTileY;
        if (x < 0 || x >= buildings.LayerWidth || y < 1 || y >= buildings.LayerHeight
            || x >= front.LayerWidth || (y - 1) >= front.LayerHeight)
        {
            Monitor.Log(
                $"Configured Saloon cabinet tile ({x}, {y}) is outside Maps/Saloon bounds ({buildings.LayerWidth}x{buildings.LayerHeight}); skipping patch.",
                LogLevel.Warn);
            return;
        }

        xTile.Tiles.Tile? existingBase = buildings.Tiles[x, y];
        if (existingBase != null && (existingBase.Properties.ContainsKey("Action") || existingBase.TileIndexProperties.ContainsKey("Action")))
        {
            Monitor.Log(
                $"Saloon tile ({x}, {y}) already has an Action property; skipping cabinet patch to avoid clobbering map interactions.",
                LogLevel.Warn);
            return;
        }

        TileSheet? sheet = map.GetTileSheet(CabinetTileSheetId);
        if (sheet == null)
        {
            // Sheet size is specified in TILES (1x2 tiles = 16x32 px), NOT pixels.
            sheet = new TileSheet(
                CabinetTileSheetId,
                map,
                CabinetAssetName,
                new xTile.Dimensions.Size(1, 2),
                new xTile.Dimensions.Size(16, 16));
            map.AddTileSheet(sheet);
        }

        // Top half on Front layer (Y - 1) and solid interactive base on Buildings layer (Y).
        front.Tiles[x, y - 1] = new StaticTile(front, sheet, BlendMode.Alpha, 0);
        var baseTile = new StaticTile(buildings, sheet, BlendMode.Alpha, 1);
        baseTile.Properties["Action"] = CabinetTileAction;
        buildings.Tiles[x, y] = baseTile;
    }

    private bool HandleCabinetTileAction(GameLocation location, string[] args, Farmer player, Point tile)
    {
        if (!_config.SaloonCabinetEnabled || !Context.IsWorldReady || !Context.IsPlayerFree)
        {
            return false;
        }

        OpenArcadeMenu();
        return true;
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

        if (Game1.currentLocation?.Map?.GetTileSheet(CabinetTileSheetId) == null)
        {
            return;
        }

        // Subtle golden star shimmer above the patched Saloon cabinet on lucky days.
        if (!_config.DailyLuckBonus)
        {
            return;
        }

        double luck = GetCurrentDailyLuck();
        if (luck <= 0.02)
        {
            return;
        }

        if (_arcadeSheet == null || _arcadeSheet.IsDisposed)
        {
            TryLoadArcadeSheet();
        }

        Vector2 worldPos = new(
            _config.SaloonTileX * Game1.tileSize,
            (_config.SaloonTileY - 1) * Game1.tileSize);
        Vector2 screenPos = Game1.GlobalToLocal(Game1.viewport, worldPos);
        if (screenPos.X + Game1.tileSize < 0 || screenPos.X > Game1.viewport.Width
            || screenPos.Y + Game1.tileSize * 2 < 0 || screenPos.Y > Game1.viewport.Height)
        {
            return;
        }

        double t = Game1.currentGameTime?.TotalGameTime.TotalSeconds ?? 0.0;
        float pulse = 0.60f + 0.40f * (float)Math.Sin(t * 3.4);
        int bobY = (int)(Math.Sin(t * 2.6) * 4.0);
        Rectangle starDest = new((int)screenPos.X + 16, (int)screenPos.Y - 28 + bobY, 32, 32);

        if (_arcadeSheet != null && !_arcadeSheet.IsDisposed)
        {
            e.SpriteBatch.Draw(_arcadeSheet, starDest, ArcadeSpriteAtlas.IconStar, Color.White * pulse);
        }
    }

    private void OnButtonPressed(object? sender, ButtonPressedEventArgs e)
    {
        if (e.Button != _config.ArcadeHotkey)
        {
            return;
        }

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
        }
    }

    private void OpenArcadeMenu()
    {
        _highScores.Value = LoadHighScores();
        if (_arcadeSheet == null || _arcadeSheet.IsDisposed)
        {
            TryLoadArcadeSheet();
        }

        double dailyLuck = _config.DailyLuckBonus ? GetCurrentDailyLuck() : 0.0;
        StardewSeason season = _config.SeasonModifiersEnabled ? GetCurrentSeason() : StardewSeason.Spring;
        int baseSeed = ComputeDailyBaseSeed();

        PlaySound("bigSelect");
        var menu = new ShatteredArcadeMenu(
            Helper,
            Monitor,
            ModManifest,
            _arcadeSheet,
            _highScores.Value,
            SaveHighScores,
            PlaySound,
            dailyLuck,
            season,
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

    private static StardewSeason GetCurrentSeason()
    {
        if (!Context.IsWorldReady)
        {
            return StardewSeason.Spring;
        }

        return Game1.season switch
        {
            Season.Summer => StardewSeason.Summer,
            Season.Fall => StardewSeason.Fall,
            Season.Winter => StardewSeason.Winter,
            _ => StardewSeason.Spring,
        };
    }

    private static double GetCurrentDailyLuck()
    {
        if (!Context.IsWorldReady || Game1.player?.team == null)
        {
            return 0.0;
        }

        return ArcadeBoard.ClampDailyLuck(Game1.player.DailyLuck);
    }

    private static int ComputeDailyBaseSeed()
    {
        if (Context.IsWorldReady)
        {
            int totalDays = Game1.Date.TotalDays + 1;
            int idHash = unchecked((int)(Game1.uniqueIDForThisGame ^ (Game1.uniqueIDForThisGame >> 32)));
            return unchecked(idHash * 31 + totalDays * 997 + Game1.year * 13);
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

    private void TryLoadArcadeSheet()
    {
        try
        {
            _arcadeSheet = Helper.ModContent.Load<Texture2D>(ArcadeSheetRelativePath);
        }
        catch (Exception ex)
        {
            Monitor.Log($"Unable to load arcade spritesheet '{ArcadeSheetRelativePath}': {ex.Message}", LogLevel.Warn);
            _arcadeSheet = null;
        }
    }

    private void PlaySound(string cue, int? pitch = null)
    {
        if (!_config.SoundEnabled || string.IsNullOrEmpty(cue))
        {
            return;
        }

        try
        {
            Game1.playSound(cue, pitch);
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
            reset: () =>
            {
                _config = new ModConfig();
                Helper.GameContent.InvalidateCache("Maps/Saloon");
            },
            save: () =>
            {
                Helper.WriteConfig(_config);
                Helper.GameContent.InvalidateCache("Maps/Saloon");
            });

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
            () => _config.SeasonModifiersEnabled,
            v => _config.SeasonModifiersEnabled = v,
            () => Helper.Translation.Get("config.season.name"),
            () => Helper.Translation.Get("config.season.tooltip"));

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
