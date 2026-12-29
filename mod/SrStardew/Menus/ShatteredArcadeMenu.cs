using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using SrStardew.Core;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;

namespace SrStardew.Mod.Menus;

/// <summary>
/// Standalone CRT-styled 3-tab arcade cabinet menu for Shattered Realms Arcade (碎界星盤).
/// </summary>
public sealed class ShatteredArcadeMenu : IClickableMenu
{
    private const int MenuWidth = 960;
    private const int MenuHeight = 640;

    private static readonly Color BezelOuter = new(44, 29, 21);
    private static readonly Color BezelBrass = new(196, 152, 74);
    private static readonly Color BezelInner = new(24, 18, 28);
    private static readonly Color CrtBackground = new(13, 19, 34);
    private static readonly Color CrtPanel = new(21, 30, 51);
    private static readonly Color CrtBorder = new(68, 192, 224);
    private static readonly Color CrtScanline = new(0, 0, 0, 42);
    private static readonly Color TextPrimary = new(235, 244, 255);
    private static readonly Color TextMuted = new(150, 172, 200);
    private static readonly Color AccentGold = new(250, 204, 88);
    private static readonly Color AccentDanger = new(240, 102, 102);
    private static readonly Color AccentSuccess = new(94, 224, 148);

    private readonly IModHelper _helper;
    private readonly IMonitor _monitor;
    private readonly IManifest _manifest;
    private readonly HighScoreStore _highScores;
    private readonly Action<HighScoreStore> _saveScores;
    private readonly Action<string> _playSound;
    private readonly double _dailyLuck;
    private readonly int _baseSeed;
    private readonly ArcadeBoard _board;

    private int _activeTab;
    private string _statusMessage = string.Empty;
    private string? _pendingUrl;
    private string? _pendingUrlLabel;
    private bool _runRecordedForCurrentGame;
    private int _endlessAttemptCounter;

    // Cached layout rectangles updated on construction and window resize.
    private Rectangle _closeButton;
    private readonly Rectangle[] _tabBounds = new Rectangle[3];
    private Rectangle _boardRect;
    private int _cellSize;
    private readonly Rectangle[] _runeBounds = new Rectangle[5];
    private Rectangle _dirButton;
    private Rectangle _resetButton;
    private Rectangle _endlessButton;
    private readonly Rectangle[] _puzzleButtons = new Rectangle[ArcadeBoard.PuzzleCount];
    private readonly Rectangle[] _draftCardBounds = new Rectangle[3];
    private readonly List<(Rectangle Bounds, SrLinkEntry Entry)> _linkButtons = new();
    private Rectangle _confirmOpenButton;
    private Rectangle _confirmCancelButton;

    public ShatteredArcadeMenu(
        IModHelper helper,
        IMonitor monitor,
        IManifest manifest,
        HighScoreStore highScores,
        Action<HighScoreStore> saveScores,
        Action<string> playSound,
        double dailyLuck,
        int baseSeed)
        : base(
            Math.Max(0, (Game1.uiViewport.Width - MenuWidth) / 2),
            Math.Max(0, (Game1.uiViewport.Height - MenuHeight) / 2),
            MenuWidth,
            MenuHeight,
            showUpperRightCloseButton: false)
    {
        _helper = helper;
        _monitor = monitor;
        _manifest = manifest;
        _highScores = highScores;
        _saveScores = saveScores;
        _playSound = playSound;
        _dailyLuck = ArcadeBoard.ClampDailyLuck(dailyLuck);
        _baseSeed = baseSeed;

        _board = new ArcadeBoard();
        _highScores.ApplyToBoard(_board);
        _board.LoadPuzzle(0);
        _statusMessage = T("msg.ready");

        RecalculateLayout();
    }

    public override void gameWindowSizeChanged(Rectangle oldBounds, Rectangle newBounds)
    {
        base.gameWindowSizeChanged(oldBounds, newBounds);
        xPositionOnScreen = Math.Max(0, (Game1.uiViewport.Width - width) / 2);
        yPositionOnScreen = Math.Max(0, (Game1.uiViewport.Height - height) / 2);
        RecalculateLayout();
    }

    private void RecalculateLayout()
    {
        int x = xPositionOnScreen;
        int y = yPositionOnScreen;

        _closeButton = new Rectangle(x + width - 48, y + 14, 34, 34);

        int tabY = y + 60;
        int tabW = 240;
        for (int i = 0; i < 3; i++)
        {
            _tabBounds[i] = new Rectangle(x + 28 + i * (tabW + 12), tabY, tabW, 42);
        }

        // Play tab layout.
        _cellSize = 62;
        int boardPx = _cellSize * ArcadeBoard.Size;
        _boardRect = new Rectangle(x + 36, y + 150, boardPx, boardPx);

        int paletteY = _boardRect.Bottom + 18;
        int runeW = 54;
        int runeGap = 4;
        for (int i = 0; i < 5; i++)
        {
            _runeBounds[i] = new Rectangle(_boardRect.X + i * (runeW + runeGap), paletteY, runeW, 44);
        }

        // Exact fit inside _boardRect.Width (5*54 + 4*4 + 4 + 82 = 372px), leaving 26px before sideX.
        _dirButton = new Rectangle(_runeBounds[4].Right + runeGap, paletteY, 82, 44);

        // Right-hand side control panel.
        int sideX = _boardRect.Right + 26;
        int sideW = x + width - 32 - sideX;

        int pBtnW = (sideW - 20) / 3;
        for (int i = 0; i < ArcadeBoard.PuzzleCount; i++)
        {
            int col = i % 3;
            int row = i / 3;
            _puzzleButtons[i] = new Rectangle(sideX + col * (pBtnW + 10), y + 188 + row * 42, pBtnW, 34);
        }

        _endlessButton = new Rectangle(sideX, y + 276, sideW / 2 - 6, 38);
        _resetButton = new Rectangle(sideX + sideW / 2 + 6, y + 276, sideW / 2 - 6, 38);

        // Draft overlay cards centered over the board.
        int cardW = 240;
        int cardH = 170;
        int totalDraftW = cardW * 3 + 32;
        int draftX = x + (width - totalDraftW) / 2;
        int draftY = y + 240;
        for (int i = 0; i < 3; i++)
        {
            _draftCardBounds[i] = new Rectangle(draftX + i * (cardW + 16), draftY, cardW, cardH);
        }

        // About tab link buttons.
        _linkButtons.Clear();
        IReadOnlyList<SrLinkEntry> links = SrLinks.GetAllLinks();
        int linkX = x + 48;
        int linkY = y + 248;
        int linkW = width - 96;
        for (int i = 0; i < links.Count; i++)
        {
            int col = i % 2;
            int row = i / 2;
            int w = (linkW - 20) / 2;
            Rectangle r = new(linkX + col * (w + 20), linkY + row * 56, w, 44);
            _linkButtons.Add((r, links[i]));
        }

        // Confirmation modal buttons.
        int modalW = 580;
        int modalX = x + (width - modalW) / 2;
        int modalY = y + 220;
        _confirmOpenButton = new Rectangle(modalX + 80, modalY + 148, 190, 44);
        _confirmCancelButton = new Rectangle(modalX + 310, modalY + 148, 190, 44);
    }

    public override void receiveLeftClick(int x, int y, bool playSound = true)
    {
        if (_closeButton.Contains(x, y))
        {
            CloseMenu();
            return;
        }

        // Handle outbound URL confirmation modal first.
        if (_pendingUrl != null)
        {
            if (_confirmOpenButton.Contains(x, y))
            {
                string url = _pendingUrl;
                _pendingUrl = null;
                _pendingUrlLabel = null;
                bool opened = TryOpenUrl(url);
                _statusMessage = opened ? T("about.opened") : T("about.open_failed");
                _playSound(opened ? "coin" : "cancel");
                return;
            }

            if (_confirmCancelButton.Contains(x, y))
            {
                _pendingUrl = null;
                _pendingUrlLabel = null;
                _playSound("cancel");
                return;
            }

            return;
        }

        // Handle tab switching.
        for (int i = 0; i < _tabBounds.Length; i++)
        {
            if (_tabBounds[i].Contains(x, y))
            {
                _activeTab = i;
                _playSound("smallSelect");
                return;
            }
        }

        if (_activeTab == 0)
        {
            HandlePlayTabClick(x, y);
        }
        else if (_activeTab == 2)
        {
            foreach ((Rectangle bounds, SrLinkEntry entry) in _linkButtons)
            {
                if (bounds.Contains(x, y))
                {
                    if (SrLinks.IsAllowedUrl(entry.Url))
                    {
                        _pendingUrl = entry.Url;
                        _pendingUrlLabel = T(entry.LabelKey);
                        _playSound("bigSelect");
                    }
                    else
                    {
                        _statusMessage = T("about.open_failed");
                        _playSound("cancel");
                    }

                    return;
                }
            }
        }
    }

    public override void receiveRightClick(int x, int y, bool playSound = true)
    {
        if (_pendingUrl != null)
        {
            _pendingUrl = null;
            _pendingUrlLabel = null;
            _playSound("cancel");
            return;
        }

        if (_activeTab == 0 && _board.Status == GameStatus.Playing)
        {
            _board.RotateDirection(1);
            _playSound("smallSelect");
            _statusMessage = T("msg.direction", new { dir = GetDirectionLabel(_board.CurrentDirection) });
        }
    }

    public override void receiveKeyPress(Keys key)
    {
        if (key == Keys.Escape)
        {
            if (_pendingUrl != null)
            {
                _pendingUrl = null;
                _pendingUrlLabel = null;
                _playSound("cancel");
                return;
            }

            CloseMenu();
            return;
        }

        if (_activeTab != 0 || _pendingUrl != null || _board.Status == GameStatus.Draft)
        {
            return;
        }

        switch (key)
        {
            case Keys.D1:
            case Keys.NumPad1:
                SelectRune(Rune.Flame);
                break;
            case Keys.D2:
            case Keys.NumPad2:
                SelectRune(Rune.Frost);
                break;
            case Keys.D3:
            case Keys.NumPad3:
                SelectRune(Rune.Wall);
                break;
            case Keys.D4:
            case Keys.NumPad4:
                SelectRune(Rune.Vine);
                break;
            case Keys.D5:
            case Keys.NumPad5:
                SelectRune(Rune.Rift);
                break;
            case Keys.Q:
                _board.RotateDirection(-1);
                _playSound("smallSelect");
                _statusMessage = T("msg.direction", new { dir = GetDirectionLabel(_board.CurrentDirection) });
                break;
            case Keys.E:
                _board.RotateDirection(1);
                _playSound("smallSelect");
                _statusMessage = T("msg.direction", new { dir = GetDirectionLabel(_board.CurrentDirection) });
                break;
            case Keys.R:
                _board.ResetCurrent();
                _runRecordedForCurrentGame = false;
                _playSound("bigSelect");
                _statusMessage = T("msg.reset");
                break;
        }
    }

    private void HandlePlayTabClick(int x, int y)
    {
        // Relic Draft overlay captures clicks while active.
        if (_board.Status == GameStatus.Draft)
        {
            for (int i = 0; i < _draftCardBounds.Length && i < _board.DraftChoices.Count; i++)
            {
                if (_draftCardBounds[i].Contains(x, y))
                {
                    Relic chosen = _board.DraftChoices[i];
                    if (_board.PickRelic(i))
                    {
                        _playSound("reward");
                        _statusMessage = T("msg.relic_picked", new { relic = GetRelicLabel(chosen), wave = _board.Wave });
                    }

                    return;
                }
            }

            return;
        }

        // Puzzle selection buttons.
        for (int i = 0; i < _puzzleButtons.Length; i++)
        {
            if (_puzzleButtons[i].Contains(x, y))
            {
                _board.LoadPuzzle(i);
                _runRecordedForCurrentGame = false;
                _playSound("bigSelect");
                _statusMessage = T("msg.puzzle_loaded", new { num = i + 1, par = _board.PuzzleParMoves });
                return;
            }
        }

        if (_endlessButton.Contains(x, y))
        {
            _endlessAttemptCounter++;
            int seed = unchecked(_baseSeed + _endlessAttemptCounter * 37);
            _board.StartEndless(seed, _dailyLuck);
            _runRecordedForCurrentGame = false;
            _playSound("bigSelect");
            _statusMessage = T("msg.endless_started", new { seed = _board.EffectiveSeed });
            return;
        }

        if (_resetButton.Contains(x, y))
        {
            _board.ResetCurrent();
            _runRecordedForCurrentGame = false;
            _playSound("smallSelect");
            _statusMessage = T("msg.reset");
            return;
        }

        // Rune selection palette.
        for (int i = 0; i < _runeBounds.Length; i++)
        {
            if (_runeBounds[i].Contains(x, y))
            {
                SelectRune((Rune)i);
                return;
            }
        }

        if (_dirButton.Contains(x, y))
        {
            _board.RotateDirection(1);
            _playSound("smallSelect");
            _statusMessage = T("msg.direction", new { dir = GetDirectionLabel(_board.CurrentDirection) });
            return;
        }

        // Board cell click-to-cast.
        if (_boardRect.Contains(x, y))
        {
            int gx = (x - _boardRect.X) / _cellSize;
            int gy = (y - _boardRect.Y) / _cellSize;
            if (!ArcadeBoard.IsInBounds(gx, gy))
            {
                return;
            }

            MoveResult result = _board.ApplyRune(_board.SelectedRune, gx, gy, _board.CurrentDirection);
            if (!result.Accepted)
            {
                _statusMessage = result.Message;
                _playSound("cancel");
                return;
            }

            _statusMessage = result.Reactions.Count > 0
                ? string.Join(" + ", GetReactionLabels(result.Reactions))
                : result.Message;

            if (result.Status == GameStatus.Won)
            {
                _playSound("jingle1");
                if (_board.Mode == GameMode.Puzzle)
                {
                    _highScores.RecordPuzzleClear(_board.CurrentPuzzleIndex, _board.MovesUsed, _board.LastStarsEarned);
                    _saveScores(_highScores);
                    _statusMessage = T("msg.puzzle_won", new { stars = _board.LastStarsEarned, moves = _board.MovesUsed });
                }
            }
            else if (result.Status == GameStatus.Draft)
            {
                _playSound("jingle1");
                _statusMessage = T("msg.wave_cleared", new { wave = _board.Wave });
            }
            else if (result.Status == GameStatus.Lost)
            {
                _playSound("cancel");
                RecordEndlessRunIfNeeded();
                _statusMessage = _board.Mode == GameMode.Puzzle ? T("msg.puzzle_lost") : T("msg.endless_lost", new { score = _board.Score });
            }
            else
            {
                _playSound(result.Reactions.Count > 0 ? "coin" : "smallSelect");
            }
        }
    }

    private void SelectRune(Rune rune)
    {
        _board.SelectedRune = rune;
        _playSound("smallSelect");
        _statusMessage = T("msg.rune_selected", new { rune = GetRuneLabel(rune) });
    }

    private void RecordEndlessRunIfNeeded()
    {
        if (_board.Mode != GameMode.Endless || _runRecordedForCurrentGame)
        {
            return;
        }

        _runRecordedForCurrentGame = true;
        string todayIso = DateTime.UtcNow.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        _highScores.AddRun(
            _board.Score,
            _board.Wave,
            _board.MaxCombo,
            _board.BonusShards,
            _board.EffectiveSeed,
            _board.DailyLuck,
            todayIso);
        _saveScores(_highScores);
    }

    internal void CloseMenu()
    {
        if (_board.Mode == GameMode.Endless && _board.Score > 0 && !_runRecordedForCurrentGame && _board.Status == GameStatus.Lost)
        {
            RecordEndlessRunIfNeeded();
        }

        _playSound("bigDeSelect");
        if (Game1.activeClickableMenu is TitleMenu && ReferenceEquals(TitleMenu.subMenu, this))
        {
            TitleMenu.subMenu = null;
        }
        else
        {
            exitThisMenu();
        }
    }

    /// <summary>
    /// Strictly validates <paramref name="url"/> via <see cref="SrLinks.IsAllowedUrl"/> before invoking the OS browser.
    /// </summary>
    private bool TryOpenUrl(string url)
    {
        if (!SrLinks.IsAllowedUrl(url))
        {
            _monitor.Log($"Blocked attempt to open non-allowlisted URL: '{url}'.", LogLevel.Warn);
            return false;
        }

        try
        {
            Process.Start(new ProcessStartInfo(url)
            {
                UseShellExecute = true,
            });
            return true;
        }
        catch (Exception ex)
        {
            _monitor.Log($"Failed to launch browser for '{url}': {ex.Message}", LogLevel.Warn);
            return false;
        }
    }

    public override void draw(SpriteBatch b)
    {
        // Dim background behind the cabinet using UI viewport dimensions.
        b.Draw(Game1.fadeToBlackRect, new Rectangle(0, 0, Game1.uiViewport.Width, Game1.uiViewport.Height), Color.Black * 0.72f);

        // Cabinet wood/brass outer frame.
        DrawFilledRect(b, new Rectangle(xPositionOnScreen, yPositionOnScreen, width, height), BezelOuter);
        DrawBorder(b, new Rectangle(xPositionOnScreen, yPositionOnScreen, width, height), BezelBrass, 4);
        DrawFilledRect(b, new Rectangle(xPositionOnScreen + 12, yPositionOnScreen + 12, width - 24, height - 24), BezelInner);
        DrawFilledRect(b, new Rectangle(xPositionOnScreen + 20, yPositionOnScreen + 108, width - 40, height - 128), CrtBackground);
        DrawBorder(b, new Rectangle(xPositionOnScreen + 20, yPositionOnScreen + 108, width - 40, height - 128), CrtBorder * 0.75f, 2);

        // Subtle CRT scanline stripes.
        for (int sy = yPositionOnScreen + 112; sy < yPositionOnScreen + height - 24; sy += 6)
        {
            b.Draw(Game1.staminaRect, new Rectangle(xPositionOnScreen + 22, sy, width - 44, 1), CrtScanline);
        }

        // Header title & close button.
        DrawText(b, T("ui.title"), xPositionOnScreen + 28, yPositionOnScreen + 20, AccentGold);
        DrawButton(b, _closeButton, "X", new Color(110, 42, 48), TextPrimary);

        // Tabs.
        string[] tabLabels = { T("tab.play"), T("tab.codex"), T("tab.about") };
        for (int i = 0; i < 3; i++)
        {
            bool active = i == _activeTab;
            Color bg = active ? new Color(36, 76, 108) : CrtPanel;
            Color border = active ? CrtBorder : new Color(68, 86, 114);
            DrawFilledRect(b, _tabBounds[i], bg);
            DrawBorder(b, _tabBounds[i], border, 2);
            DrawCenteredText(b, tabLabels[i], _tabBounds[i], active ? AccentGold : TextMuted);
        }

        if (_activeTab == 0)
        {
            DrawPlayTab(b);
        }
        else if (_activeTab == 1)
        {
            DrawCodexTab(b);
        }
        else
        {
            DrawAboutTab(b);
        }

        // Modal confirmation overlay for outbound links.
        if (_pendingUrl != null)
        {
            DrawConfirmModal(b);
        }

        drawMouse(b);
    }

    private void DrawPlayTab(SpriteBatch b)
    {
        // Board header status bar.
        string modeLabel = _board.Mode == GameMode.Puzzle
            ? T("hud.puzzle", new { num = _board.CurrentPuzzleIndex + 1, used = _board.MovesUsed, max = _board.PuzzleMaxMoves })
            : T("hud.endless", new { wave = _board.Wave, ap = _board.ActionPoints, maxAp = _board.MaxActionPoints });
        DrawText(b, modeLabel, _boardRect.X, _boardRect.Y - 30, TextPrimary);

        // 6x6 board tiles and enemies.
        for (int gy = 0; gy < ArcadeBoard.Size; gy++)
        {
            for (int gx = 0; gx < ArcadeBoard.Size; gx++)
            {
                Rectangle cell = new(_boardRect.X + gx * _cellSize, _boardRect.Y + gy * _cellSize, _cellSize - 2, _cellSize - 2);
                Tile tile = _board.GetTile(gx, gy);
                DrawFilledRect(b, cell, GetTileColor(tile));
                DrawBorder(b, cell, new Color(48, 66, 94), 1);

                string tileGlyph = GetTileGlyph(tile);
                if (!string.IsNullOrEmpty(tileGlyph))
                {
                    DrawText(b, tileGlyph, cell.X + 4, cell.Y + 2, Color.White * 0.72f);
                }

                Enemy? enemy = _board.GetEnemyAt(gx, gy);
                if (enemy != null)
                {
                    Rectangle body = new(cell.X + 10, cell.Y + 12, cell.Width - 20, cell.Height - 24);
                    Color enemyColor = enemy.Frozen
                        ? new Color(116, 214, 255)
                        : enemy.VineBound
                            ? new Color(110, 200, 96)
                            : enemy.Burning
                                ? new Color(255, 132, 64)
                                : new Color(214, 84, 108);
                    DrawFilledRect(b, body, enemyColor);
                    DrawBorder(b, body, Color.White * 0.8f, 2);
                    DrawCenteredText(b, enemy.Hp.ToString(CultureInfo.InvariantCulture), body, Color.Black);
                }
            }
        }

        // Rune palette buttons.
        IReadOnlyList<Rune> available = _board.GetAvailableRunes();
        for (int i = 0; i < 5; i++)
        {
            Rune rune = (Rune)i;
            bool isAvailable = _board.Mode == GameMode.Endless || ContainsRune(available, rune);
            bool selected = _board.SelectedRune == rune;
            Color bg = !isAvailable ? new Color(28, 32, 42) : selected ? GetRuneColor(rune) : CrtPanel;
            Color fg = !isAvailable ? TextMuted * 0.45f : selected ? Color.Black : TextPrimary;
            DrawButton(b, _runeBounds[i], $"{i + 1}:{GetRuneShort(rune)}", bg, fg);
        }

        DrawButton(b, _dirButton, GetDirectionLabel(_board.CurrentDirection), new Color(46, 62, 92), AccentGold);

        // Right-hand side panel.
        int sideX = _boardRect.Right + 26;
        int sideW = xPositionOnScreen + width - 32 - sideX;
        DrawText(b, T("hud.score_line", new { score = _board.Score, combo = _board.MaxCombo, shards = _board.BonusShards }), sideX, yPositionOnScreen + 122, AccentGold);
        DrawText(b, T("hud.luck_line", new { luck = _dailyLuck.ToString("+0.000;-0.000;0.000", CultureInfo.InvariantCulture), tier = GetLuckTierLabel(ArcadeBoard.GetDailyLuckTier(_dailyLuck)) }), sideX, yPositionOnScreen + 152, TextPrimary);

        for (int i = 0; i < ArcadeBoard.PuzzleCount; i++)
        {
            int stars = _highScores.GetPuzzleStars(i);
            bool active = _board.Mode == GameMode.Puzzle && _board.CurrentPuzzleIndex == i;
            Color bg = active ? new Color(54, 96, 134) : CrtPanel;
            string label = $"P{i + 1} {new string('*', stars)}";
            DrawButton(b, _puzzleButtons[i], label, bg, stars == 3 ? AccentGold : TextPrimary);
        }

        DrawButton(b, _endlessButton, T("btn.endless"), new Color(52, 108, 88), TextPrimary);
        DrawButton(b, _resetButton, T("btn.reset"), new Color(96, 68, 52), TextPrimary);

        // High-score summary panel.
        Rectangle scoreBox = new(sideX, yPositionOnScreen + 328, sideW, 200);
        DrawFilledRect(b, scoreBox, CrtPanel);
        DrawBorder(b, scoreBox, CrtBorder * 0.55f, 2);
        DrawText(b, T("hud.highscores_title", new { stars = _highScores.GetTotalPuzzleStars(), max = ArcadeBoard.PuzzleCount * 3 }), sideX + 12, scoreBox.Y + 10, AccentGold);

        if (_highScores.TopEndless.Count == 0)
        {
            DrawText(b, T("hud.highscores_empty"), sideX + 12, scoreBox.Y + 46, TextMuted);
        }
        else
        {
            for (int i = 0; i < _highScores.TopEndless.Count; i++)
            {
                HighScoreEntry entry = _highScores.TopEndless[i];
                string row = $"#{i + 1}  {entry.Score} pts  W{entry.Wave}  C{entry.BestCombo}";
                DrawText(b, row, sideX + 12, scoreBox.Y + 42 + i * 28, i == 0 ? AccentSuccess : TextPrimary);
            }
        }

        // Status message bar.
        Rectangle statusBox = new(sideX, scoreBox.Bottom + 14, sideW, 66);
        DrawFilledRect(b, statusBox, new Color(16, 24, 42));
        DrawBorder(b, statusBox, new Color(68, 92, 124), 1);
        DrawWrappedText(b, _statusMessage, statusBox.X + 10, statusBox.Y + 8, statusBox.Width - 20, TextPrimary);

        // Draft overlay when clearing an Endless wave.
        if (_board.Status == GameStatus.Draft)
        {
            DrawFilledRect(b, new Rectangle(xPositionOnScreen + 24, yPositionOnScreen + 112, width - 48, height - 136), Color.Black * 0.72f);
            DrawCenteredText(b, T("draft.title", new { wave = _board.Wave }), new Rectangle(xPositionOnScreen, yPositionOnScreen + 178, width, 40), AccentGold);

            for (int i = 0; i < _draftCardBounds.Length && i < _board.DraftChoices.Count; i++)
            {
                Relic relic = _board.DraftChoices[i];
                Rectangle card = _draftCardBounds[i];
                DrawFilledRect(b, card, new Color(26, 44, 72));
                DrawBorder(b, card, AccentGold, 3);
                DrawCenteredText(b, GetRelicLabel(relic), new Rectangle(card.X + 8, card.Y + 26, card.Width - 16, 36), AccentGold);
                DrawWrappedText(b, GetRelicDesc(relic), card.X + 16, card.Y + 74, card.Width - 32, TextPrimary);
            }
        }
    }

    private void DrawCodexTab(SpriteBatch b)
    {
        int lx = xPositionOnScreen + 48;
        int ly = yPositionOnScreen + 124;
        int colW = (width - 116) / 2;

        DrawText(b, T("codex.reactions_title"), lx, ly, AccentGold);
        Reaction[] reactions =
        {
            Reaction.WildfireSpread,
            Reaction.VineBurnDetonation,
            Reaction.FrostFreezeShatter,
            Reaction.SteamCloud,
            Reaction.RiftChasmKill,
            Reaction.RiftWallSlam,
        };

        for (int i = 0; i < reactions.Length; i++)
        {
            int col = i % 2;
            int row = i / 2;
            Rectangle card = new(lx + col * (colW + 20), ly + 32 + row * 86, colW, 76);
            DrawFilledRect(b, card, CrtPanel);
            DrawBorder(b, card, CrtBorder * 0.6f, 2);
            DrawText(b, T($"reaction.{i}.name"), card.X + 12, card.Y + 8, AccentGold);
            DrawWrappedText(b, T($"reaction.{i}.desc"), card.X + 12, card.Y + 32, card.Width - 24, TextPrimary);
        }

        // Bottom rune cards end at y + 586, leaving 34px clearance inside the CRT border (y + 620).
        int runeY = ly + 294;
        DrawText(b, T("codex.runes_title"), lx, runeY, AccentGold);
        for (int i = 0; i < 5; i++)
        {
            int col = i % 3;
            int row = i / 3;
            int rw = (width - 136) / 3;
            Rectangle card = new(lx + col * (rw + 20), runeY + 30 + row * 74, rw, 64);
            DrawFilledRect(b, card, CrtPanel);
            DrawBorder(b, card, GetRuneColor((Rune)i), 2);
            DrawText(b, $"{i + 1}. {GetRuneLabel((Rune)i)}", card.X + 10, card.Y + 8, GetRuneColor((Rune)i));
            DrawText(b, T($"rune.{i}.short"), card.X + 10, card.Y + 34, TextMuted);
        }
    }

    private void DrawAboutTab(SpriteBatch b)
    {
        int lx = xPositionOnScreen + 48;
        int ly = yPositionOnScreen + 132;

        DrawText(b, T("about.heading", new { version = _manifest.Version.ToString() }), lx, ly, AccentGold);
        DrawWrappedText(b, T("about.summary"), lx, ly + 38, width - 96, TextPrimary);

        foreach ((Rectangle bounds, SrLinkEntry entry) in _linkButtons)
        {
            DrawButton(b, bounds, T(entry.LabelKey), CrtPanel, TextPrimary);
        }

        DrawWrappedText(b, T("about.disclaimer"), lx, yPositionOnScreen + height - 110, width - 96, TextMuted);
    }

    private void DrawConfirmModal(SpriteBatch b)
    {
        b.Draw(Game1.fadeToBlackRect, new Rectangle(0, 0, Game1.uiViewport.Width, Game1.uiViewport.Height), Color.Black * 0.65f);
        Rectangle modal = new(xPositionOnScreen + (width - 580) / 2, yPositionOnScreen + 220, 580, 220);
        DrawFilledRect(b, modal, new Color(20, 28, 46));
        DrawBorder(b, modal, AccentGold, 3);

        DrawText(b, T("about.confirm_title"), modal.X + 24, modal.Y + 20, AccentGold);
        DrawText(b, _pendingUrlLabel ?? string.Empty, modal.X + 24, modal.Y + 58, TextPrimary);
        DrawWrappedText(b, _pendingUrl ?? string.Empty, modal.X + 24, modal.Y + 90, modal.Width - 48, CrtBorder);

        DrawButton(b, _confirmOpenButton, T("btn.open_link"), new Color(52, 118, 92), TextPrimary);
        DrawButton(b, _confirmCancelButton, T("btn.cancel"), new Color(110, 48, 56), TextPrimary);
    }

    private static bool ContainsRune(IReadOnlyList<Rune> list, Rune target)
    {
        for (int i = 0; i < list.Count; i++)
        {
            if (list[i] == target)
            {
                return true;
            }
        }

        return false;
    }

    private static Color GetTileColor(Tile tile) => tile switch
    {
        Tile.Grass => new Color(42, 92, 54),
        Tile.Water => new Color(34, 82, 138),
        Tile.Ice => new Color(120, 198, 226),
        Tile.Wall => new Color(86, 86, 98),
        Tile.Vine => new Color(58, 122, 62),
        Tile.BurningVine => new Color(196, 86, 36),
        Tile.Fire => new Color(188, 68, 34),
        Tile.Steam => new Color(152, 174, 186),
        Tile.Chasm => new Color(8, 8, 14),
        _ => new Color(32, 40, 60),
    };

    private static string GetTileGlyph(Tile tile) => tile switch
    {
        Tile.Grass => "G",
        Tile.Water => "~",
        Tile.Ice => "*",
        Tile.Wall => "#",
        Tile.Vine => "V",
        Tile.BurningVine => "B",
        Tile.Fire => "F",
        Tile.Steam => "S",
        Tile.Chasm => "O",
        _ => string.Empty,
    };

    private static Color GetRuneColor(Rune rune) => rune switch
    {
        Rune.Flame => new Color(255, 132, 74),
        Rune.Frost => new Color(120, 220, 255),
        Rune.Wall => new Color(198, 196, 206),
        Rune.Vine => new Color(128, 220, 122),
        Rune.Rift => new Color(212, 152, 255),
        _ => TextPrimary,
    };

    private string GetRuneLabel(Rune rune) => T($"rune.{(int)rune}.name");

    private string GetRuneShort(Rune rune) => T($"rune.{(int)rune}.glyph");

    private string GetDirectionLabel(Direction dir) => dir switch
    {
        Direction.North => T("dir.north"),
        Direction.East => T("dir.east"),
        Direction.South => T("dir.south"),
        _ => T("dir.west"),
    };

    private string GetRelicLabel(Relic relic) => T($"relic.{(int)relic}.name");

    private string GetRelicDesc(Relic relic) => T($"relic.{(int)relic}.desc");

    private string GetLuckTierLabel(DailyLuckTier tier) => tier switch
    {
        DailyLuckTier.Unlucky => T("luck.unlucky"),
        DailyLuckTier.Lucky => T("luck.lucky"),
        DailyLuckTier.VeryLucky => T("luck.very_lucky"),
        _ => T("luck.neutral"),
    };

    private List<string> GetReactionLabels(IReadOnlyList<ReactionEvent> reactions)
    {
        var names = new List<string>(reactions.Count);
        for (int i = 0; i < reactions.Count; i++)
        {
            names.Add(T($"reaction.{(int)reactions[i].Reaction}.name"));
        }

        return names;
    }

    private string T(string key, object? tokens = null) =>
        tokens == null ? _helper.Translation.Get(key) : _helper.Translation.Get(key, tokens);

    private static void DrawFilledRect(SpriteBatch b, Rectangle rect, Color color) =>
        b.Draw(Game1.staminaRect, rect, color);

    private static void DrawBorder(SpriteBatch b, Rectangle rect, Color color, int thickness)
    {
        b.Draw(Game1.staminaRect, new Rectangle(rect.X, rect.Y, rect.Width, thickness), color);
        b.Draw(Game1.staminaRect, new Rectangle(rect.X, rect.Bottom - thickness, rect.Width, thickness), color);
        b.Draw(Game1.staminaRect, new Rectangle(rect.X, rect.Y, thickness, rect.Height), color);
        b.Draw(Game1.staminaRect, new Rectangle(rect.Right - thickness, rect.Y, thickness, rect.Height), color);
    }

    private static void DrawButton(SpriteBatch b, Rectangle rect, string label, Color bg, Color fg)
    {
        DrawFilledRect(b, rect, bg);
        DrawBorder(b, rect, CrtBorder * 0.7f, 2);
        DrawCenteredText(b, label, rect, fg);
    }

    private static void DrawText(SpriteBatch b, string text, int x, int y, Color color) =>
        b.DrawString(Game1.smallFont, text, new Vector2(x, y), color);

    private static void DrawCenteredText(SpriteBatch b, string text, Rectangle bounds, Color color)
    {
        Vector2 size = Game1.smallFont.MeasureString(text);
        Vector2 pos = new(bounds.X + (bounds.Width - size.X) / 2f, bounds.Y + (bounds.Height - size.Y) / 2f);
        b.DrawString(Game1.smallFont, text, pos, color);
    }

    private static void DrawWrappedText(SpriteBatch b, string text, int x, int y, int maxWidth, Color color)
    {
        string wrapped = Game1.parseText(text, Game1.smallFont, maxWidth);
        b.DrawString(Game1.smallFont, wrapped, new Vector2(x, y), color);
    }
}
