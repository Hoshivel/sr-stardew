using Microsoft.Xna.Framework;
using SrStardew.Core;

namespace SrStardew.Mod.Menus;

/// <summary>
/// Source-rectangle lookup table for the 512x256 bespoke pixel-art spritesheet (assets/sr-arcade-sheet.png).
/// Grid layout: 16 columns x 8 rows of 32x32 cells (with 64x64 showcase banners on rows 6-7 cols 0..7).
/// </summary>
internal static class ArcadeSpriteAtlas
{
    public const int Cell = 32;

    private static Rectangle CellRect(int col, int row) => new(col * Cell, row * Cell, Cell, Cell);

    // Row 0: 12 Terrain Tiles + 4 Tactical Overlays
    public static Rectangle TileSprite(Tile tile) => CellRect((int)tile, 0);
    public static Rectangle CursorGold => CellRect(12, 0);
    public static Rectangle MoveRangeCyan => CellRect(13, 0);
    public static Rectangle TargetCrosshairRed => CellRect(14, 0);
    public static Rectangle HighGroundBadge => CellRect(15, 0);

    // Row 1: 5 SR Heroes + World Tree Mini + 6 Crossover Enemies + Boss Aura + 3 Constellation Nodes
    public static Rectangle HeroSprite(HeroId hero) => CellRect((int)hero, 1);
    public static Rectangle WorldTreeMini => CellRect(5, 1);
    public static Rectangle EnemySprite(EnemyArchetype arch) => CellRect(6 + (int)arch, 1);
    public static Rectangle BossPhaseAura => CellRect(12, 1);

    public static Rectangle NodeSprite(ConstellationNodeType type) => type switch
    {
        ConstellationNodeType.Elite => CellRect(14, 1),
        ConstellationNodeType.Boss => CellRect(14, 1),
        ConstellationNodeType.RestUpgrade => CellRect(15, 1),
        ConstellationNodeType.TreasureRelic => CellRect(15, 2),
        _ => CellRect(13, 1),
    };

    // Row 2: 12 Relics + Saloon Trophy + Star Token + Upgrade Anvil + Chest
    public static Rectangle RelicSprite(Relic relic) => CellRect((int)relic, 2);
    public static Rectangle TrophyChampion => CellRect(12, 2);
    public static Rectangle StarToken => CellRect(13, 2);
    public static Rectangle UpgradeAnvil => CellRect(14, 2);
    public static Rectangle TreasureChest => CellRect(15, 2);

    // Row 3: 5 Runes + 4 Seasons + 7 HUD Icons
    public static Rectangle RuneSprite(Rune rune) => CellRect((int)rune, 3);
    public static Rectangle SeasonSprite(StardewSeason season) => CellRect(5 + (int)season, 3);
    public static Rectangle IconHeart => CellRect(9, 3);
    public static Rectangle IconShield => CellRect(10, 3);
    public static Rectangle IconStar => CellRect(11, 3);
    public static Rectangle IconUlt => CellRect(12, 3);
    public static Rectangle IconEnergy => CellRect(13, 3);
    public static Rectangle IconUndo => CellRect(14, 3);
    public static Rectangle IconReset => CellRect(15, 3);

    // Row 4: 8 Status Badges + 8 CRT Frame Rivets/Corners
    public static Rectangle StatusBurn => CellRect(0, 4);
    public static Rectangle StatusFrost => CellRect(1, 4);
    public static Rectangle StatusFrozen => CellRect(2, 4);
    public static Rectangle StatusPoison => CellRect(3, 4);
    public static Rectangle StatusRoot => CellRect(4, 4);
    public static Rectangle StatusVulnerable => CellRect(5, 4);
    public static Rectangle StatusPhoenix => CellRect(6, 4);
    public static Rectangle StatusStunned => CellRect(7, 4);

    public static Rectangle CrtCornerTopLeft => CellRect(8, 4);
    public static Rectangle CrtCornerTopRight => CellRect(9, 4);
    public static Rectangle CrtCornerBottomLeft => CellRect(10, 4);
    public static Rectangle CrtCornerBottomRight => CellRect(11, 4);
    public static Rectangle CrtRivetPlaque => CellRect(12, 4);
    public static Rectangle CrtPowerBadge => CellRect(13, 4);
    public static Rectangle CrtTreeMedallion => CellRect(14, 4);
    public static Rectangle IconHttpsLock => CellRect(15, 4);

    // Row 5: 8 Card Arts + 4 Direction Arrows + 4 Daily Luck Emblems
    public static Rectangle CardArt(int iconIndex) => CellRect(iconIndex < 0 ? 0 : iconIndex % 8, 5);
    public static Rectangle DirectionArrow(Direction dir) => CellRect(8 + (int)dir, 5);
    public static Rectangle LuckEmblem(DailyLuckTier tier) => CellRect(12 + (int)tier, 5);

    // Rows 6-7: Four 64x64 Showcase Emblems + 5 Hero Portrait Medallions
    public static Rectangle BannerWorldTree => new(0, 192, 64, 64);
    public static Rectangle BannerStarColossus => new(64, 192, 64, 64);
    public static Rectangle BannerSaloonMarquee => new(128, 192, 64, 64);
    public static Rectangle BannerAlchemyWheel => new(192, 192, 64, 64);
    public static Rectangle HeroPortrait(HeroId hero) => CellRect(8 + (int)hero, 6);
    public static Rectangle DecalSaloonMug => CellRect(13, 6);
    public static Rectangle DecalJunimo => CellRect(14, 6);
    public static Rectangle DecalJoystick => CellRect(15, 6);
}
