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
/// Bespoke CRT-styled 4-tab Stardrop Saloon arcade cabinet menu for Shattered Realms Arcade v1.0.0.
/// Renders crisp integer-scaled pixel-art sprites from assets/sr-arcade-sheet.png with complete mouse,
/// keyboard, and gamepad navigation across all modes and phases (safe down to 720x520 viewports).
/// </summary>
public sealed class ShatteredArcadeMenu : IClickableMenu
{
    private const int PreferredWidth = 1040;
    private const int PreferredHeight = 680;
    private const int MinWidth = 720;
    private const int MinHeight = 520;
    private const int TabCount = 4;

    // Premultiplied-alpha safe opaque palette colors (always apply translucency via `color * alpha`).
    private static readonly Color BezelOuter = new(56, 33, 22);
    private static readonly Color BezelBrass = new(214, 162, 68);
    private static readonly Color BezelInner = new(24, 17, 26);
    private static readonly Color CrtBackground = new(11, 19, 36);
    private static readonly Color CrtPanel = new(20, 31, 54);
    private static readonly Color CrtPanelActive = new(34, 62, 98);
    private static readonly Color CrtBorder = new(91, 226, 255);
    private static readonly Color TextPrimary = new(236, 245, 255);
    private static readonly Color TextMuted = new(152, 174, 204);
    private static readonly Color AccentGold = new(252, 214, 98);
    private static readonly Color AccentDanger = new(238, 86, 102);
    private static readonly Color AccentSuccess = new(92, 224, 140);
    private static readonly Color AccentViolet = new(194, 123, 255);

    private readonly IModHelper _helper;
    private readonly IMonitor _monitor;
    private readonly IManifest _manifest;
    private readonly Texture2D? _sheet;
    private readonly HighScoreStore _highScores;
    private readonly Action<HighScoreStore> _saveScores;
    private readonly Action<string, int?> _playSound;
    private readonly double _dailyLuck;
    private readonly StardewSeason _season;
    private readonly int _baseSeed;

    private readonly ExpeditionEngine _expedition;
    private readonly ArcadeBoard _trialsBoard;
    private readonly ArcadeBoard _endlessBoard;

    private int _activeTab;
    private double _animTime;
    private bool _audioAllowedForInput = true;
    private Point _hoverPoint = new(-1, -1);
    private Point _cursorTile = new(2, 2);
    private int _selectedHandIndex = -1;
    private bool _targetingUltimate;

    // Phase-specific keyboard/gamepad focus cursors preventing softlocks across all menus/overlays.
    private int _squadCursor;
    private int _mapCursor;
    private int _rewardCursor;
    private int _restCursor;
    private int _draftCursor;
    private int _linkCursor;
    private bool _confirmCancelFocused;

    private string _statusMessage = string.Empty;
    private string? _pendingUrl;
    private string? _pendingUrlLabel;
    private bool _endlessRecorded;
    private bool _expeditionRecorded;
    private int _endlessAttemptCounter;
    private int _expeditionAttemptCounter;

    // Cached layout hitboxes recalculated on construction and viewport resize.
    private Rectangle _closeButton;
    private readonly Rectangle[] _tabBounds = new Rectangle[TabCount];
    private Rectangle _crtRect;
    private Rectangle _boardRect;
    private int _cellSize = 64;

    // Expedition hitboxes
    private readonly Rectangle[] _squadHeroCards = new Rectangle[ExpeditionCatalog.HeroCount];
    private Rectangle _confirmSquadButton;
    private readonly Rectangle[] _constellationNodes = new Rectangle[ExpeditionCatalog.ConstellationNodeCount];
    private readonly Rectangle[] _heroRosterBounds = new Rectangle[ExpeditionCatalog.SquadSize];
    private readonly Rectangle[] _handCardBounds = new Rectangle[7];
    private Rectangle _ultButton;
    private Rectangle _endTurnButton;
    private Rectangle _expPushDirButton;
    private Rectangle _newExpeditionButton;
    private Rectangle _expMsgBox;
    private readonly Rectangle[] _rewardCardBounds = new Rectangle[3];
    private readonly Rectangle[] _rewardRelicBounds = new Rectangle[3];
    private Rectangle _skipRewardButton;
    private Rectangle _restHealButton;
    private readonly Rectangle[] _restUpgradeBounds = new Rectangle[6];

    // Trials & Endless hitboxes
    private readonly Rectangle[] _runeBounds = new Rectangle[5];
    private Rectangle _dirButton;
    private Rectangle _undoButton;
    private Rectangle _resetButton;
    private Rectangle _newEndlessButton;
    private readonly Rectangle[] _trialButtons = new Rectangle[ArcadeBoard.PuzzleCount];
    private readonly Rectangle[] _draftCardBounds = new Rectangle[3];

    // Codex & Links hitboxes
    private readonly List<(Rectangle Bounds, SrLinkEntry Entry)> _linkButtons = new();
    private Rectangle _confirmModalRect;
    private Rectangle _confirmOpenButton;
    private Rectangle _confirmCancelButton;

    public ShatteredArcadeMenu(
        IModHelper helper,
        IMonitor monitor,
        IManifest manifest,
        Texture2D? arcadeSheet,
        HighScoreStore highScores,
        Action<HighScoreStore> saveScores,
        Action<string, int?> playSound,
        double dailyLuck,
        StardewSeason season,
        int baseSeed)
        : base(
            ComputeMenuX(ComputeMenuWidth()),
            ComputeMenuY(ComputeMenuHeight()),
            ComputeMenuWidth(),
            ComputeMenuHeight(),
            showUpperRightCloseButton: false)
    {
        _helper = helper;
        _monitor = monitor;
        _manifest = manifest;
        _sheet = arcadeSheet;
        _highScores = highScores;
        _saveScores = saveScores;
        _playSound = playSound;
        _dailyLuck = ArcadeBoard.ClampDailyLuck(dailyLuck);
        _season = season;
        _baseSeed = baseSeed;

        _expedition = new ExpeditionEngine();
        _expedition.StartNewRun(baseSeed, _dailyLuck, _season);

        _trialsBoard = new ArcadeBoard();
        _highScores.ApplyToBoard(_trialsBoard);
        _trialsBoard.LoadPuzzle(0);

        _endlessBoard = new ArcadeBoard();
        _endlessBoard.StartEndless(baseSeed, _dailyLuck, _season);

        _statusMessage = T("msg.welcome");
        RecalculateLayout();
    }

    private static int ComputeMenuWidth() =>
        Math.Min(PreferredWidth, Math.Max(MinWidth, Game1.uiViewport.Width - 24));

    private static int ComputeMenuHeight() =>
        Math.Min(PreferredHeight, Math.Max(MinHeight, Game1.uiViewport.Height - 24));

    private static int ComputeMenuX(int w) => Math.Max(0, (Game1.uiViewport.Width - w) / 2);
    private static int ComputeMenuY(int h) => Math.Max(0, (Game1.uiViewport.Height - h) / 2);

    public override void gameWindowSizeChanged(Rectangle oldBounds, Rectangle newBounds)
    {
        base.gameWindowSizeChanged(oldBounds, newBounds);
        width = ComputeMenuWidth();
        height = ComputeMenuHeight();
        xPositionOnScreen = ComputeMenuX(width);
        yPositionOnScreen = ComputeMenuY(height);
        RecalculateLayout();
    }

    public override void update(GameTime time)
    {
        base.update(time);
        double dt = Math.Min(0.1, Math.Max(0.0, time.ElapsedGameTime.TotalSeconds));
        _animTime += dt;
    }

    public override void performHoverAction(int x, int y)
    {
        base.performHoverAction(x, y);
        _hoverPoint = new Point(x, y);
        if (_boardRect.Contains(x, y) && _cellSize > 0)
        {
            int gx = (x - _boardRect.X) / _cellSize;
            int gy = (y - _boardRect.Y) / _cellSize;
            if (ArcadeBoard.IsInBounds(gx, gy))
            {
                _cursorTile = new Point(gx, gy);
            }
        }
    }

    protected override void cleanupBeforeExit()
    {
        PersistPendingRuns();
        base.cleanupBeforeExit();
    }

    public override void emergencyShutDown()
    {
        PersistPendingRuns();
        base.emergencyShutDown();
    }

    internal void CloseMenu()
    {
        PersistPendingRuns();
        PlaySfx("bigDeSelect");
        if (Game1.activeClickableMenu is TitleMenu && ReferenceEquals(TitleMenu.subMenu, this))
        {
            TitleMenu.subMenu = null;
        }
        else
        {
            exitThisMenu();
        }
    }

    private void PlaySfx(string cue, int? pitch = null)
    {
        if (!_audioAllowedForInput)
        {
            return;
        }

        _playSound(cue, pitch);
    }

    private void PersistPendingRuns()
    {
        if (!_endlessRecorded && _endlessBoard.Score > 0 && _endlessBoard.Status == GameStatus.Lost)
        {
            RecordEndlessRun();
        }

        if (!_expeditionRecorded && (_expedition.Phase == ExpeditionPhase.Victory || _expedition.Phase == ExpeditionPhase.Defeat))
        {
            RecordExpeditionRun();
        }
    }

    private void RecalculateLayout()
    {
        int x = xPositionOnScreen;
        int y = yPositionOnScreen;
        bool compact = width < 940 || height < 660;

        _closeButton = new Rectangle(x + width - 48, y + 14, 32, 32);
        _crtRect = new Rectangle(x + 20, y + 100, width - 40, height - 118);

        int tabY = y + 54;
        int tabGap = 8;
        int tabW = (width - 52 - tabGap * (TabCount - 1)) / TabCount;
        for (int i = 0; i < TabCount; i++)
        {
            _tabBounds[i] = new Rectangle(x + 26 + i * (tabW + tabGap), tabY, tabW, 38);
        }

        // Exact integer scaling of 32x32 sprites: 64x64 (2x) on standard, 32x32 (1x) on compact 720x520 viewports.
        _cellSize = compact ? 32 : 64;
        int boardPx = _cellSize * ArcadeBoard.Size; // 384px (standard) or 192px (compact)
        _boardRect = new Rectangle(_crtRect.X + 16, _crtRect.Y + 38, boardPx, boardPx);

        // Expedition Squad Select layout scaled proportionally to _crtRect.
        int sqGap = 8;
        int sqW = (_crtRect.Width - 32 - sqGap * 4) / 5;
        int sqH = Math.Min(280, _crtRect.Height - 134);
        for (int i = 0; i < ExpeditionCatalog.HeroCount; i++)
        {
            _squadHeroCards[i] = new Rectangle(_crtRect.X + 16 + i * (sqW + sqGap), _crtRect.Y + 52, sqW, sqH);
        }

        int confirmW = Math.Min(260, _crtRect.Width - 40);
        _confirmSquadButton = new Rectangle(_crtRect.X + (_crtRect.Width - confirmW) / 2, _crtRect.Y + 52 + sqH + 12, confirmW, 42);

        // 10-Node World Tree Constellation proportional layout.
        IReadOnlyList<ConstellationNode> nodes = ExpeditionCatalog.GetConstellation();
        int mapInfoW = Math.Min(270, Math.Max(210, _crtRect.Width / 3));
        int mapX = _crtRect.X + 24;
        int mapY = _crtRect.Y + 46;
        int mapW = Math.Max(220, _crtRect.Width - mapInfoW - 56);
        int mapH = Math.Max(200, _crtRect.Height - 76);
        for (int i = 0; i < nodes.Count; i++)
        {
            int nx = mapX + (int)(mapW * (nodes[i].VisualXPercent / 100.0)) - 20;
            int ny = mapY + (int)(mapH * (nodes[i].VisualYPercent / 100.0)) - 20;
            _constellationNodes[i] = new Rectangle(nx, ny, 40, 40);
        }

        // Right-hand tactical panel shared across Expedition / Trials / Endless.
        int sideX = _boardRect.Right + 16;
        int sideW = Math.Max(180, _crtRect.Right - 16 - sideX);

        int rosterH = compact ? 38 : 56;
        int rosterGap = compact ? 4 : 6;
        for (int i = 0; i < ExpeditionCatalog.SquadSize; i++)
        {
            _heroRosterBounds[i] = new Rectangle(sideX, _boardRect.Y + i * (rosterH + rosterGap), sideW, rosterH);
        }

        int actionH = compact ? 34 : 38;
        int btnRowY = _heroRosterBounds[2].Bottom + (compact ? 4 : 8);
        int thirdW = (sideW - 12) / 3;
        _ultButton = new Rectangle(sideX, btnRowY, thirdW, actionH);
        _endTurnButton = new Rectangle(sideX + thirdW + 6, btnRowY, thirdW, actionH);
        _expPushDirButton = new Rectangle(sideX + (thirdW + 6) * 2, btnRowY, sideW - (thirdW + 6) * 2, actionH);
        _newExpeditionButton = new Rectangle(sideX, btnRowY + actionH + (compact ? 4 : 6), sideW, compact ? 28 : 34);

        // Expedition combat status ticker + hand cards below board with zero overlap at 720x520.
        int handY;
        if (compact)
        {
            int tickerY = Math.Max(_boardRect.Bottom, _newExpeditionButton.Bottom) + 4;
            _expMsgBox = new Rectangle(_crtRect.X + 16, tickerY, _crtRect.Width - 32, 26);
            handY = _expMsgBox.Bottom + 4;
        }
        else
        {
            int msgH = Math.Max(28, _boardRect.Bottom - (_newExpeditionButton.Bottom + 6));
            _expMsgBox = new Rectangle(sideX, _newExpeditionButton.Bottom + 6, sideW, msgH);
            handY = _boardRect.Bottom + 10;
        }

        int handH = Math.Max(92, _crtRect.Bottom - 8 - handY);
        int handGap = 6;
        int handCardW = (_crtRect.Width - 32 - handGap * 6) / 7;
        for (int i = 0; i < _handCardBounds.Length; i++)
        {
            _handCardBounds[i] = new Rectangle(_crtRect.X + 16 + i * (handCardW + handGap), handY, handCardW, handH);
        }

        // Reward & Rest overlays scaled proportionally to _crtRect.
        int rwGap = 12;
        int rwW = Math.Min(220, (_crtRect.Width - 40 - rwGap * 2) / 3);
        int rwStart = _crtRect.X + (_crtRect.Width - (rwW * 3 + rwGap * 2)) / 2;
        int rwCardH = Math.Min(156, (_crtRect.Height - 150) / 2);
        int rwRelicY = _crtRect.Y + 62 + rwCardH + 14;
        int rwRelicH = Math.Min(126, _crtRect.Bottom - 62 - rwRelicY);
        for (int i = 0; i < 3; i++)
        {
            _rewardCardBounds[i] = new Rectangle(rwStart + i * (rwW + rwGap), _crtRect.Y + 62, rwW, rwCardH);
            _rewardRelicBounds[i] = new Rectangle(rwStart + i * (rwW + rwGap), rwRelicY, rwW, Math.Max(78, rwRelicH));
            _draftCardBounds[i] = new Rectangle(rwStart + i * (rwW + rwGap), _crtRect.Y + Math.Max(80, (_crtRect.Height - 170) / 2), rwW, Math.Min(172, _crtRect.Height - 130));
        }

        _skipRewardButton = new Rectangle(_crtRect.X + (_crtRect.Width - 190) / 2, _crtRect.Bottom - 48, 190, 38);

        int restBtnW = Math.Min(260, _crtRect.Width - 48);
        _restHealButton = new Rectangle(_crtRect.X + 24, _crtRect.Y + 78, restBtnW, 46);
        int upgGap = 10;
        int upgW = (_crtRect.Width - 48 - upgGap * 2) / 3;
        int upgH = Math.Min(78, Math.Max(58, (_crtRect.Bottom - (_crtRect.Y + 174) - 24) / 2));
        for (int i = 0; i < _restUpgradeBounds.Length; i++)
        {
            int col = i % 3;
            int row = i / 3;
            _restUpgradeBounds[i] = new Rectangle(_crtRect.X + 24 + col * (upgW + upgGap), _crtRect.Y + 166 + row * (upgH + 8), upgW, upgH);
        }

        // Trials / Endless Rune palette below 6x6 board strictly bounded inside boardPx width.
        int palY = _boardRect.Bottom + 10;
        int runeGap = compact ? 2 : 4;
        int runeW = Math.Max(36, Math.Min(68, (boardPx - runeGap * 4) / 5));
        int runeH = compact ? 40 : 44;
        for (int i = 0; i < 5; i++)
        {
            _runeBounds[i] = new Rectangle(_boardRect.X + i * (runeW + runeGap), palY, runeW, runeH);
        }

        int ctrlY = palY + runeH + 8;
        int ctrlTotalW = boardPx;
        int ctrlGap = compact ? 4 : 6;
        int ctrlW = (ctrlTotalW - ctrlGap * 2) / 3;
        _dirButton = new Rectangle(_boardRect.X, ctrlY, ctrlW, 38);
        _undoButton = new Rectangle(_boardRect.X + ctrlW + ctrlGap, ctrlY, ctrlW, 38);
        _resetButton = new Rectangle(_boardRect.X + (ctrlW + ctrlGap) * 2, ctrlY, ctrlTotalW - (ctrlW + ctrlGap) * 2, 38);

        // 8 Trial buttons (4 columns x 2 rows on right panel).
        int tbGap = 6;
        int tbW = (sideW - tbGap * 3) / 4;
        int tbH = compact ? 36 : 42;
        for (int i = 0; i < ArcadeBoard.PuzzleCount; i++)
        {
            int col = i % 4;
            int row = i / 4;
            _trialButtons[i] = new Rectangle(sideX + col * (tbW + tbGap), _boardRect.Y + 56 + row * (tbH + 6), tbW, tbH);
        }

        _newEndlessButton = new Rectangle(sideX, _boardRect.Y + 56, sideW, 38);

        // Codex & Links outbound buttons proportionally fitted inside bottom half of CRT area.
        _linkButtons.Clear();
        IReadOnlyList<SrLinkEntry> links = SrLinks.GetAllLinks();
        int linkColW = (_crtRect.Width - 48) / 2;
        int linksRows = (links.Count + 1) / 2;
        int linkRowH = Math.Min(38, Math.Max(26, (_crtRect.Height - 252) / Math.Max(1, linksRows) - 4));
        int linkStartY = _crtRect.Bottom - (linksRows * (linkRowH + 4)) - 10;
        for (int i = 0; i < links.Count; i++)
        {
            int col = i % 2;
            int row = i / 2;
            Rectangle r = new(_crtRect.X + 16 + col * (linkColW + 16), linkStartY + row * (linkRowH + 4), linkColW, linkRowH);
            _linkButtons.Add((r, links[i]));
        }

        int modalW = Math.Min(620, width - 40);
        int modalH = Math.Min(236, height - 40);
        _confirmModalRect = new Rectangle(x + (width - modalW) / 2, y + (height - modalH) / 2, modalW, modalH);
        int modalBtnW = Math.Min(196, (modalW - 72) / 2);
        _confirmOpenButton = new Rectangle(_confirmModalRect.X + 24, _confirmModalRect.Bottom - 56, modalBtnW, 40);
        _confirmCancelButton = new Rectangle(_confirmModalRect.Right - 24 - modalBtnW, _confirmModalRect.Bottom - 56, modalBtnW, 40);
    }

    public override void receiveLeftClick(int x, int y, bool playSound = true)
    {
        bool prevAudio = _audioAllowedForInput;
        _audioAllowedForInput = playSound;
        try
        {
            HandleLeftClickInternal(x, y);
        }
        finally
        {
            _audioAllowedForInput = prevAudio;
        }
    }

    private void HandleLeftClickInternal(int x, int y)
    {
        if (_closeButton.Contains(x, y))
        {
            CloseMenu();
            return;
        }

        if (_pendingUrl != null)
        {
            if (_confirmOpenButton.Contains(x, y))
            {
                ConfirmOpenPendingUrl();
                return;
            }

            if (_confirmCancelButton.Contains(x, y))
            {
                CancelPendingUrl();
                return;
            }

            return;
        }

        for (int i = 0; i < _tabBounds.Length; i++)
        {
            if (_tabBounds[i].Contains(x, y))
            {
                SwitchTab(i);
                return;
            }
        }

        switch (_activeTab)
        {
            case 0:
                HandleExpeditionClick(x, y);
                break;
            case 1:
                HandleTrialsClick(x, y);
                break;
            case 2:
                HandleEndlessClick(x, y);
                break;
            case 3:
                HandleCodexLinksClick(x, y);
                break;
        }
    }

    public override void receiveRightClick(int x, int y, bool playSound = true)
    {
        bool prevAudio = _audioAllowedForInput;
        _audioAllowedForInput = playSound;
        try
        {
            if (_pendingUrl != null)
            {
                CancelPendingUrl();
                return;
            }

            if (_activeTab == 0)
            {
                if (_selectedHandIndex >= 0 || _targetingUltimate)
                {
                    _selectedHandIndex = -1;
                    _targetingUltimate = false;
                    PlaySfx("cancel");
                    return;
                }

                RotateExpeditionPushDirection(1);
            }
            else if (_activeTab == 1 || _activeTab == 2)
            {
                ArcadeBoard board = _activeTab == 1 ? _trialsBoard : _endlessBoard;
                if (board.Status == GameStatus.Playing)
                {
                    board.RotateDirection(1);
                    PlaySfx("smallSelect");
                    _statusMessage = T("msg.direction", new { dir = GetDirectionLabel(board.CurrentDirection) });
                }
            }
        }
        finally
        {
            _audioAllowedForInput = prevAudio;
        }
    }

    public override void receiveKeyPress(Keys key)
    {
        if (key == Keys.Escape)
        {
            if (_pendingUrl != null)
            {
                CancelPendingUrl();
                return;
            }

            if (_selectedHandIndex >= 0 || _targetingUltimate)
            {
                _selectedHandIndex = -1;
                _targetingUltimate = false;
                PlaySfx("cancel");
                return;
            }

            CloseMenu();
            return;
        }

        if (_pendingUrl != null)
        {
            if (key == Keys.Left || key == Keys.A || key == Keys.Right || key == Keys.D)
            {
                _confirmCancelFocused = !_confirmCancelFocused;
                PlaySfx("smallSelect");
            }
            else if (key == Keys.Enter || key == Keys.Space)
            {
                if (_confirmCancelFocused) CancelPendingUrl();
                else ConfirmOpenPendingUrl();
            }

            return;
        }

        if (key == Keys.Tab)
        {
            SwitchTab((_activeTab + 1) % TabCount);
            return;
        }

        // Deliberately do NOT forward keys (especially E) to base.receiveKeyPress so E never closes the menu.
        switch (key)
        {
            case Keys.W:
            case Keys.Up:
                NavigateDirection(0, -1);
                return;
            case Keys.S:
            case Keys.Down:
                NavigateDirection(0, 1);
                return;
            case Keys.A:
            case Keys.Left:
                NavigateDirection(-1, 0);
                return;
            case Keys.D:
            case Keys.Right:
                NavigateDirection(1, 0);
                return;
            case Keys.Space:
            case Keys.Enter:
                ActivateAtCursor();
                return;
            case Keys.D1:
            case Keys.NumPad1:
                SelectSlotShortcut(0);
                return;
            case Keys.D2:
            case Keys.NumPad2:
                SelectSlotShortcut(1);
                return;
            case Keys.D3:
            case Keys.NumPad3:
                SelectSlotShortcut(2);
                return;
            case Keys.D4:
            case Keys.NumPad4:
                SelectSlotShortcut(3);
                return;
            case Keys.D5:
            case Keys.NumPad5:
                SelectSlotShortcut(4);
                return;
            case Keys.D6:
            case Keys.NumPad6:
                SelectSlotShortcut(5);
                return;
            case Keys.D7:
            case Keys.NumPad7:
                SelectSlotShortcut(6);
                return;
            case Keys.Q:
                HandleRotateOrCycle(-1);
                return;
            case Keys.E:
                HandleRotateOrCycle(1);
                return;
            case Keys.V:
                if (_activeTab == 0 && _expedition.Phase == ExpeditionPhase.Combat)
                {
                    RotateExpeditionPushDirection(1);
                }
                return;
            case Keys.U:
                if (_activeTab == 0 && _expedition.Phase == ExpeditionPhase.Combat)
                {
                    ToggleUltimateTargeting();
                }
                return;
            case Keys.T:
                if (_activeTab == 0 && _expedition.Phase == ExpeditionPhase.Combat)
                {
                    TriggerExpeditionEndTurn();
                }
                return;
            case Keys.OemOpenBrackets:
            case Keys.PageUp:
                if (_activeTab == 1)
                {
                    LoadTrialIndex((_trialsBoard.CurrentPuzzleIndex + ArcadeBoard.PuzzleCount - 1) % ArcadeBoard.PuzzleCount);
                }
                return;
            case Keys.OemCloseBrackets:
            case Keys.PageDown:
                if (_activeTab == 1)
                {
                    LoadTrialIndex((_trialsBoard.CurrentPuzzleIndex + 1) % ArcadeBoard.PuzzleCount);
                }
                return;
            case Keys.Z:
                HandleUndoShortcut();
                return;
            case Keys.R:
                HandleResetShortcut();
                return;
        }
    }

    public override void receiveGamePadButton(Buttons b)
    {
        if (_pendingUrl != null)
        {
            if (b == Buttons.DPadLeft || b == Buttons.LeftThumbstickLeft || b == Buttons.DPadRight || b == Buttons.LeftThumbstickRight)
            {
                _confirmCancelFocused = !_confirmCancelFocused;
                PlaySfx("smallSelect");
            }
            else if (b == Buttons.A)
            {
                if (_confirmCancelFocused) CancelPendingUrl();
                else ConfirmOpenPendingUrl();
            }
            else if (b == Buttons.B)
            {
                CancelPendingUrl();
            }

            return;
        }

        switch (b)
        {
            case Buttons.DPadUp:
            case Buttons.LeftThumbstickUp:
                NavigateDirection(0, -1);
                break;
            case Buttons.DPadDown:
            case Buttons.LeftThumbstickDown:
                NavigateDirection(0, 1);
                break;
            case Buttons.DPadLeft:
            case Buttons.LeftThumbstickLeft:
                NavigateDirection(-1, 0);
                break;
            case Buttons.DPadRight:
            case Buttons.LeftThumbstickRight:
                NavigateDirection(1, 0);
                break;
            case Buttons.A:
                ActivateAtCursor();
                break;
            case Buttons.B:
                if (_selectedHandIndex >= 0 || _targetingUltimate)
                {
                    _selectedHandIndex = -1;
                    _targetingUltimate = false;
                    PlaySfx("cancel");
                }
                else
                {
                    CloseMenu();
                }
                break;
            case Buttons.X:
                if (_activeTab == 0 && _expedition.Phase == ExpeditionPhase.Combat)
                {
                    TriggerExpeditionEndTurn();
                }
                else
                {
                    HandleUndoShortcut();
                }
                break;
            case Buttons.Y:
                if (_activeTab == 0 && _expedition.Phase == ExpeditionPhase.Combat)
                {
                    ToggleUltimateTargeting();
                }
                else
                {
                    HandleRotateOrCycle(1);
                }
                break;
            case Buttons.LeftShoulder:
                SwitchTab((_activeTab + TabCount - 1) % TabCount);
                break;
            case Buttons.RightShoulder:
                SwitchTab((_activeTab + 1) % TabCount);
                break;
            case Buttons.LeftTrigger:
                CycleActiveSelection(-1);
                break;
            case Buttons.RightTrigger:
                CycleActiveSelection(1);
                break;
            case Buttons.RightThumbstickLeft:
                if (_activeTab == 1)
                {
                    LoadTrialIndex((_trialsBoard.CurrentPuzzleIndex + ArcadeBoard.PuzzleCount - 1) % ArcadeBoard.PuzzleCount);
                }
                else if (_activeTab == 0 && _expedition.Phase == ExpeditionPhase.Combat)
                {
                    RotateExpeditionPushDirection(-1);
                }
                break;
            case Buttons.RightThumbstickRight:
                if (_activeTab == 1)
                {
                    LoadTrialIndex((_trialsBoard.CurrentPuzzleIndex + 1) % ArcadeBoard.PuzzleCount);
                }
                else if (_activeTab == 0 && _expedition.Phase == ExpeditionPhase.Combat)
                {
                    RotateExpeditionPushDirection(1);
                }
                break;
            case Buttons.Back:
            case Buttons.Start:
                if (_activeTab == 1 || _activeTab == 2)
                {
                    HandleResetShortcut();
                }
                break;
        }
    }

    private void NavigateDirection(int dx, int dy)
    {
        if (_activeTab == 0)
        {
            switch (_expedition.Phase)
            {
                case ExpeditionPhase.SquadSelect:
                    // 0..4 are the 5 hero cards, 5 is the Confirm button.
                    if (dy > 0) _squadCursor = 5;
                    else if (dy < 0 && _squadCursor == 5) _squadCursor = 2;
                    else if (dx != 0 && _squadCursor < 5) _squadCursor = (_squadCursor + dx + ExpeditionCatalog.HeroCount) % ExpeditionCatalog.HeroCount;
                    PlaySfx("smallSelect");
                    return;

                case ExpeditionPhase.MapNavigation:
                    if (_expedition.AvailableNextNodes.Count > 0)
                    {
                        int step = dx != 0 ? dx : dy;
                        _mapCursor = (_mapCursor + step + _expedition.AvailableNextNodes.Count) % _expedition.AvailableNextNodes.Count;
                        PlaySfx("smallSelect");
                    }
                    return;

                case ExpeditionPhase.Reward:
                    int totalRewards = _expedition.RewardCardChoices.Count + _expedition.RewardRelicChoices.Count + 1;
                    if (totalRewards > 0)
                    {
                        int step = dx != 0 ? dx : dy;
                        _rewardCursor = (_rewardCursor + step + totalRewards) % totalRewards;
                        PlaySfx("smallSelect");
                    }
                    return;

                case ExpeditionPhase.RestSite:
                    int upgradeSlots = CountUpgradeableDeckCards();
                    int totalRest = 1 + upgradeSlots;
                    int restStep = dx != 0 ? dx : dy;
                    _restCursor = (_restCursor + restStep + totalRest) % totalRest;
                    PlaySfx("smallSelect");
                    return;

                case ExpeditionPhase.Victory:
                case ExpeditionPhase.Defeat:
                    return;
            }
        }
        else if (_activeTab == 2 && _endlessBoard.Status == GameStatus.Draft)
        {
            int count = Math.Max(1, _endlessBoard.DraftChoices.Count);
            int step = dx != 0 ? dx : dy;
            _draftCursor = (_draftCursor + step + count) % count;
            PlaySfx("smallSelect");
            return;
        }
        else if (_activeTab == 3)
        {
            if (_linkButtons.Count > 0)
            {
                int step = dx != 0 ? dx : dy * 2;
                _linkCursor = (_linkCursor + step + _linkButtons.Count) % _linkButtons.Count;
                PlaySfx("smallSelect");
            }
            return;
        }

        // Standard 6x6 board cursor navigation.
        _cursorTile = new Point(
            Math.Clamp(_cursorTile.X + dx, 0, ArcadeBoard.Size - 1),
            Math.Clamp(_cursorTile.Y + dy, 0, ArcadeBoard.Size - 1));
        PlaySfx("shiny4", 1100);
    }

    private void SwitchTab(int tab)
    {
        _activeTab = Math.Clamp(tab, 0, TabCount - 1);
        _selectedHandIndex = -1;
        _targetingUltimate = false;
        PlaySfx("smallSelect");
    }

    private void LoadTrialIndex(int idx)
    {
        _trialsBoard.LoadPuzzle(idx);
        PlaySfx("bigSelect");
        _statusMessage = T("msg.puzzle_loaded", new { num = idx + 1, par = _trialsBoard.PuzzleParMoves });
    }

    private void RotateExpeditionPushDirection(int delta)
    {
        _expedition.PushDirection = (Direction)(((int)_expedition.PushDirection + delta + 4) % 4);
        PlaySfx("smallSelect");
        _statusMessage = T("msg.direction", new { dir = GetDirectionLabel(_expedition.PushDirection) });
    }

    private void SelectSlotShortcut(int index)
    {
        if (_activeTab == 0 && _expedition.Phase == ExpeditionPhase.Combat)
        {
            if (index >= 0 && index < _expedition.Hand.Count)
            {
                _selectedHandIndex = index;
                _targetingUltimate = false;
                PlaySfx("smallSelect");
            }
        }
        else if (_activeTab == 1 || _activeTab == 2)
        {
            ArcadeBoard board = _activeTab == 1 ? _trialsBoard : _endlessBoard;
            if (index >= 0 && index < 5)
            {
                board.SelectedRune = (Rune)index;
                PlaySfx("smallSelect");
                _statusMessage = T("msg.rune_selected", new { rune = GetRuneLabel(board.SelectedRune) });
            }
        }
    }

    private void CycleActiveSelection(int delta)
    {
        if (_activeTab == 0 && _expedition.Phase == ExpeditionPhase.Combat && _expedition.Hand.Count > 0)
        {
            int next = _selectedHandIndex < 0 ? 0 : (_selectedHandIndex + delta + _expedition.Hand.Count) % _expedition.Hand.Count;
            SelectSlotShortcut(next);
        }
        else if (_activeTab == 1 || _activeTab == 2)
        {
            ArcadeBoard board = _activeTab == 1 ? _trialsBoard : _endlessBoard;
            if (_activeTab == 1)
            {
                IReadOnlyList<Rune> available = board.GetAvailableRunes();
                if (available.Count > 0)
                {
                    int curIdx = -1;
                    for (int i = 0; i < available.Count; i++)
                    {
                        if (available[i] == board.SelectedRune)
                        {
                            curIdx = i;
                            break;
                        }
                    }
                    int nextAvail = curIdx < 0 ? 0 : (curIdx + delta + available.Count) % available.Count;
                    SelectSlotShortcut((int)available[nextAvail]);
                    return;
                }
            }
            int next = ((int)board.SelectedRune + delta + 5) % 5;
            SelectSlotShortcut(next);
        }
    }

    private void HandleRotateOrCycle(int delta)
    {
        if (_activeTab == 0 && _expedition.Phase == ExpeditionPhase.Combat && _expedition.Heroes.Count > 0)
        {
            int count = _expedition.Heroes.Count;
            for (int step = 1; step <= count; step++)
            {
                int cand = (_expedition.SelectedHeroIndex + delta * step + count * 4) % count;
                if (_expedition.Heroes[cand].IsAlive)
                {
                    _expedition.SelectedHeroIndex = cand;
                    PlaySfx("smallSelect");
                    _statusMessage = T("msg.exp_hero_selected", new { hero = T(ExpeditionCatalog.GetHero(_expedition.Heroes[cand].Id).NameKey) });
                    return;
                }
            }
        }
        else if (_activeTab == 1 || _activeTab == 2)
        {
            ArcadeBoard board = _activeTab == 1 ? _trialsBoard : _endlessBoard;
            board.RotateDirection(delta);
            PlaySfx("smallSelect");
            _statusMessage = T("msg.direction", new { dir = GetDirectionLabel(board.CurrentDirection) });
        }
    }

    private void HandleUndoShortcut()
    {
        if (_activeTab != 1 && _activeTab != 2)
        {
            return;
        }

        ArcadeBoard board = _activeTab == 1 ? _trialsBoard : _endlessBoard;
        if (board.Undo())
        {
            PlaySfx("smallSelect", 1050);
            _statusMessage = T("msg.undone");
        }
        else
        {
            PlaySfx("cancel");
        }
    }

    private void HandleResetShortcut()
    {
        if (_activeTab == 1)
        {
            _trialsBoard.ResetCurrent();
            PlaySfx("bigSelect");
            _statusMessage = T("msg.reset");
        }
        else if (_activeTab == 2)
        {
            _endlessBoard.ResetCurrent();
            _endlessRecorded = false;
            PlaySfx("bigSelect");
            _statusMessage = T("msg.reset");
        }
    }

    private void ActivateAtCursor()
    {
        if (_activeTab == 0)
        {
            switch (_expedition.Phase)
            {
                case ExpeditionPhase.SquadSelect:
                    if (_squadCursor < ExpeditionCatalog.HeroCount)
                    {
                        bool toggled = _expedition.ToggleHeroSelection((HeroId)_squadCursor);
                        PlaySfx(toggled ? "smallSelect" : "cancel");
                    }
                    else
                    {
                        ConfirmExpeditionSquad();
                    }
                    return;

                case ExpeditionPhase.MapNavigation:
                    if (_expedition.AvailableNextNodes.Count > 0)
                    {
                        int idx = Math.Clamp(_mapCursor, 0, _expedition.AvailableNextNodes.Count - 1);
                        EnterExpeditionNode(_expedition.AvailableNextNodes[idx]);
                    }
                    return;

                case ExpeditionPhase.Reward:
                    int cardCount = _expedition.RewardCardChoices.Count;
                    int relicCount = _expedition.RewardRelicChoices.Count;
                    if (_rewardCursor < cardCount)
                    {
                        if (_expedition.ClaimCardReward(_rewardCursor))
                        {
                            _rewardCursor = 0;
                            PlaySfx("reward");
                            _statusMessage = T("msg.exp_card_claimed");
                        }
                    }
                    else if (_rewardCursor < cardCount + relicCount)
                    {
                        if (_expedition.ClaimRelicReward(_rewardCursor - cardCount))
                        {
                            _rewardCursor = 0;
                            PlaySfx("reward");
                            _statusMessage = T("msg.exp_relic_claimed");
                        }
                    }
                    else
                    {
                        _expedition.SkipRewards();
                        _rewardCursor = 0;
                        PlaySfx("smallSelect");
                    }
                    return;

                case ExpeditionPhase.RestSite:
                    if (_restCursor == 0)
                    {
                        _expedition.RestHealSquad();
                        PlaySfx("healSound");
                        _statusMessage = T("msg.exp_rest_healed");
                    }
                    else
                    {
                        int deckIndex = FindUpgradeableDeckIndex(_restCursor - 1);
                        if (deckIndex >= 0 && _expedition.RestUpgradeCard(deckIndex))
                        {
                            _restCursor = 0;
                            PlaySfx("yoba");
                            _statusMessage = T("msg.exp_card_upgraded");
                        }
                    }
                    return;

                case ExpeditionPhase.Victory:
                case ExpeditionPhase.Defeat:
                    StartFreshExpedition();
                    return;

                case ExpeditionPhase.Combat:
                    ApplyExpeditionBoardTile(_cursorTile.X, _cursorTile.Y);
                    return;
            }
        }
        else if (_activeTab == 1)
        {
            CastOnArcadeBoard(_trialsBoard, _cursorTile.X, _cursorTile.Y, isEndless: false);
        }
        else if (_activeTab == 2)
        {
            if (_endlessBoard.Status == GameStatus.Draft && _endlessBoard.DraftChoices.Count > 0)
            {
                PickEndlessRelic(Math.Clamp(_draftCursor, 0, _endlessBoard.DraftChoices.Count - 1));
            }
            else if (_endlessBoard.Status == GameStatus.Lost)
            {
                HandleResetShortcut();
            }
            else
            {
                CastOnArcadeBoard(_endlessBoard, _cursorTile.X, _cursorTile.Y, isEndless: true);
            }
        }
        else if (_activeTab == 3 && _linkButtons.Count > 0)
        {
            int idx = Math.Clamp(_linkCursor, 0, _linkButtons.Count - 1);
            PromptOpenLink(_linkButtons[idx].Entry);
        }
    }

    private void ConfirmExpeditionSquad()
    {
        ExpeditionActionResult res = _expedition.ConfirmSquad();
        _mapCursor = 0;
        _statusMessage = res.Accepted ? T("msg.exp_squad_ready") : TranslateExpeditionReason(res.Reason);
        PlaySfx(res.Accepted ? "jingle1" : "cancel");
    }

    private void HandleExpeditionClick(int x, int y)
    {
        if (_expedition.Phase == ExpeditionPhase.SquadSelect)
        {
            for (int i = 0; i < _squadHeroCards.Length; i++)
            {
                if (_squadHeroCards[i].Contains(x, y))
                {
                    _squadCursor = i;
                    PlaySfx(_expedition.ToggleHeroSelection((HeroId)i) ? "smallSelect" : "cancel");
                    return;
                }
            }

            if (_confirmSquadButton.Contains(x, y))
            {
                _squadCursor = ExpeditionCatalog.HeroCount;
                ConfirmExpeditionSquad();
            }

            return;
        }

        if (_expedition.Phase == ExpeditionPhase.MapNavigation)
        {
            for (int i = 0; i < _constellationNodes.Length; i++)
            {
                if (_constellationNodes[i].Contains(x, y))
                {
                    EnterExpeditionNode(i);
                    return;
                }
            }

            return;
        }

        if (_expedition.Phase == ExpeditionPhase.Reward)
        {
            for (int i = 0; i < _expedition.RewardCardChoices.Count && i < _rewardCardBounds.Length; i++)
            {
                if (_rewardCardBounds[i].Contains(x, y))
                {
                    if (_expedition.ClaimCardReward(i))
                    {
                        _rewardCursor = 0;
                        PlaySfx("reward");
                        _statusMessage = T("msg.exp_card_claimed");
                    }

                    return;
                }
            }

            for (int i = 0; i < _expedition.RewardRelicChoices.Count && i < _rewardRelicBounds.Length; i++)
            {
                if (_rewardRelicBounds[i].Contains(x, y))
                {
                    if (_expedition.ClaimRelicReward(i))
                    {
                        _rewardCursor = 0;
                        PlaySfx("reward");
                        _statusMessage = T("msg.exp_relic_claimed");
                    }

                    return;
                }
            }

            if (_skipRewardButton.Contains(x, y))
            {
                _expedition.SkipRewards();
                _rewardCursor = 0;
                PlaySfx("smallSelect");
            }

            return;
        }

        if (_expedition.Phase == ExpeditionPhase.RestSite)
        {
            if (_restHealButton.Contains(x, y))
            {
                _expedition.RestHealSquad();
                _restCursor = 0;
                PlaySfx("healSound");
                _statusMessage = T("msg.exp_rest_healed");
                return;
            }

            int slot = 0;
            for (int d = 0; d < _expedition.Deck.Count && slot < _restUpgradeBounds.Length; d++)
            {
                if (_expedition.Deck[d].Upgraded) continue;
                if (_restUpgradeBounds[slot].Contains(x, y))
                {
                    _expedition.RestUpgradeCard(d);
                    _restCursor = 0;
                    PlaySfx("yoba");
                    _statusMessage = T("msg.exp_card_upgraded");
                    return;
                }

                slot++;
            }

            return;
        }

        if (_expedition.Phase == ExpeditionPhase.Victory || _expedition.Phase == ExpeditionPhase.Defeat)
        {
            if (_newExpeditionButton.Contains(x, y) || _confirmSquadButton.Contains(x, y))
            {
                StartFreshExpedition();
            }

            return;
        }

        // Clickable right-hand squad roster rows (#12).
        for (int i = 0; i < _expedition.Heroes.Count && i < _heroRosterBounds.Length; i++)
        {
            if (_heroRosterBounds[i].Contains(x, y) && _expedition.Heroes[i].IsAlive)
            {
                _expedition.SelectedHeroIndex = i;
                PlaySfx("smallSelect");
                _statusMessage = T("msg.exp_hero_selected", new { hero = T(ExpeditionCatalog.GetHero(_expedition.Heroes[i].Id).NameKey) });
                return;
            }
        }

        if (_ultButton.Contains(x, y))
        {
            ToggleUltimateTargeting();
            return;
        }

        if (_endTurnButton.Contains(x, y))
        {
            TriggerExpeditionEndTurn();
            return;
        }

        if (_expPushDirButton.Contains(x, y))
        {
            RotateExpeditionPushDirection(1);
            return;
        }

        if (_newExpeditionButton.Contains(x, y))
        {
            StartFreshExpedition();
            return;
        }

        for (int i = 0; i < _expedition.Hand.Count && i < _handCardBounds.Length; i++)
        {
            if (_handCardBounds[i].Contains(x, y))
            {
                _selectedHandIndex = i;
                _targetingUltimate = false;
                PlaySfx("smallSelect");

                CardDefinition def = _expedition.Hand[i].Definition;
                if (def.TargetType == CardTargetType.Self && _expedition.SelectedHeroIndex < _expedition.Heroes.Count)
                {
                    ExpeditionHero h = _expedition.Heroes[_expedition.SelectedHeroIndex];
                    ApplyExpeditionBoardTile(h.X, h.Y);
                }

                return;
            }
        }

        if (_boardRect.Contains(x, y))
        {
            int gx = (x - _boardRect.X) / _cellSize;
            int gy = (y - _boardRect.Y) / _cellSize;
            if (ArcadeBoard.IsInBounds(gx, gy))
            {
                _cursorTile = new Point(gx, gy);
                ApplyExpeditionBoardTile(gx, gy);
            }
        }
    }

    private void EnterExpeditionNode(int nodeId)
    {
        ExpeditionActionResult res = _expedition.EnterNode(nodeId);
        if (!res.Accepted)
        {
            _statusMessage = TranslateExpeditionReason(res.Reason);
            PlaySfx("cancel");
            return;
        }

        _selectedHandIndex = -1;
        _targetingUltimate = false;
        _rewardCursor = 0;
        _restCursor = 0;
        PlaySfx("bigSelect");
        _statusMessage = T(ExpeditionCatalog.GetNode(nodeId).NameKey);
    }

    private void ToggleUltimateTargeting()
    {
        if (_expedition.SelectedHeroIndex < 0 || _expedition.SelectedHeroIndex >= _expedition.Heroes.Count)
        {
            return;
        }

        ExpeditionHero h = _expedition.Heroes[_expedition.SelectedHeroIndex];
        if (h.Status.Frozen || h.Status.Stunned)
        {
            _statusMessage = TranslateExpeditionReason(ExpeditionReason.HeroImmobilized);
            PlaySfx("cancel");
            return;
        }

        if (!h.IsUltReady)
        {
            _statusMessage = TranslateExpeditionReason(ExpeditionReason.UltNotReady);
            PlaySfx("cancel");
            return;
        }

        _targetingUltimate = !_targetingUltimate;
        _selectedHandIndex = -1;
        PlaySfx("wand");
        _statusMessage = T("msg.exp_ult_armed");
    }

    private void TriggerExpeditionEndTurn()
    {
        ExpeditionActionResult res = _expedition.EndTurn();
        _selectedHandIndex = -1;
        _targetingUltimate = false;

        // Evaluate terminal/transition phase independently of PhoenixRebirthTriggered so Victory/Defeat are always recorded (#3).
        if (res.Phase == ExpeditionPhase.Victory)
        {
            RecordExpeditionRun();
            PlaySfx("jingle1");
            _statusMessage = T("msg.exp_victory", new { score = _expedition.Score });
            return;
        }

        if (res.Phase == ExpeditionPhase.Defeat)
        {
            RecordExpeditionRun();
            PlaySfx("cancel");
            _statusMessage = T("msg.exp_defeat");
            return;
        }

        if (res.Phase == ExpeditionPhase.Reward)
        {
            _rewardCursor = 0;
            PlaySfx(res.PhoenixRebirthTriggered ? "yoba" : "reward");
            _statusMessage = res.PhoenixRebirthTriggered ? T("msg.exp_phoenix") : T("msg.exp_node_cleared");
            return;
        }

        if (res.PhoenixRebirthTriggered)
        {
            PlaySfx("yoba");
            _statusMessage = T("msg.exp_phoenix");
            return;
        }

        PlaySfx("smallSelect");
        _statusMessage = T("msg.exp_turn", new { turn = _expedition.TurnNumber });
    }

    private void ApplyExpeditionBoardTile(int gx, int gy)
    {
        if (_targetingUltimate)
        {
            ExpeditionActionResult ult = _expedition.CastUltimate(_expedition.SelectedHeroIndex, gx, gy);
            _targetingUltimate = false;
            HandleExpeditionCombatFeedback(ult, isUlt: true);
            return;
        }

        if (_selectedHandIndex >= 0 && _selectedHandIndex < _expedition.Hand.Count)
        {
            ExpeditionActionResult play = _expedition.PlayCard(_selectedHandIndex, _expedition.SelectedHeroIndex, gx, gy);
            if (play.Accepted)
            {
                _selectedHandIndex = -1;
            }

            HandleExpeditionCombatFeedback(play, isUlt: false);
            return;
        }

        for (int i = 0; i < _expedition.Heroes.Count; i++)
        {
            ExpeditionHero h = _expedition.Heroes[i];
            if (h.IsAlive && h.X == gx && h.Y == gy)
            {
                _expedition.SelectedHeroIndex = i;
                PlaySfx("smallSelect");
                _statusMessage = T("msg.exp_hero_selected", new { hero = T(ExpeditionCatalog.GetHero(h.Id).NameKey) });
                return;
            }
        }

        ExpeditionActionResult move = _expedition.MoveHero(_expedition.SelectedHeroIndex, gx, gy);
        if (move.Accepted)
        {
            PlaySfx("sandyStep");
            _statusMessage = T("msg.exp_moved");
        }
        else
        {
            PlaySfx("cancel");
            _statusMessage = TranslateExpeditionReason(move.Reason);
        }
    }

    private void HandleExpeditionCombatFeedback(ExpeditionActionResult res, bool isUlt)
    {
        if (!res.Accepted)
        {
            PlaySfx("cancel");
            _statusMessage = TranslateExpeditionReason(res.Reason);
            return;
        }

        if (res.Phase == ExpeditionPhase.Victory)
        {
            RecordExpeditionRun();
            PlaySfx("jingle1");
            _statusMessage = T("msg.exp_victory", new { score = _expedition.Score });
            return;
        }

        if (res.Phase == ExpeditionPhase.Reward)
        {
            _rewardCursor = 0;
            PlaySfx("reward");
            _statusMessage = T("msg.exp_node_cleared");
            return;
        }

        PlaySfx(isUlt ? "yoba" : res.ShatterTriggered || res.HighGroundTriggered ? "crit" : "coin");
        if (res.ShatterTriggered)
        {
            _statusMessage = T("msg.exp_shatter", new { dmg = res.DamageDealt });
        }
        else if (res.HighGroundTriggered)
        {
            _statusMessage = T("msg.exp_highground", new { dmg = res.DamageDealt, pct = _expedition.GetHighGroundBonusPercent() });
        }
        else
        {
            _statusMessage = T("msg.exp_damage", new { dmg = res.DamageDealt });
        }
    }

    private void StartFreshExpedition()
    {
        _expeditionAttemptCounter++;
        _expeditionRecorded = false;
        _selectedHandIndex = -1;
        _targetingUltimate = false;
        _squadCursor = 0;
        _mapCursor = 0;
        _rewardCursor = 0;
        _restCursor = 0;
        _expedition.StartNewRun(unchecked(_baseSeed + _expeditionAttemptCounter * 53), _dailyLuck, _season);
        PlaySfx("bigSelect");
        _statusMessage = T("msg.welcome");
    }

    private void HandleTrialsClick(int x, int y)
    {
        for (int i = 0; i < _trialButtons.Length; i++)
        {
            if (_trialButtons[i].Contains(x, y))
            {
                LoadTrialIndex(i);
                return;
            }
        }

        if (HandleBoardControlsClick(_trialsBoard, x, y, isEndless: false))
        {
            return;
        }

        if (_boardRect.Contains(x, y))
        {
            int gx = (x - _boardRect.X) / _cellSize;
            int gy = (y - _boardRect.Y) / _cellSize;
            if (ArcadeBoard.IsInBounds(gx, gy))
            {
                _cursorTile = new Point(gx, gy);
                CastOnArcadeBoard(_trialsBoard, gx, gy, isEndless: false);
            }
        }
    }

    private void HandleEndlessClick(int x, int y)
    {
        if (_endlessBoard.Status == GameStatus.Draft)
        {
            for (int i = 0; i < _draftCardBounds.Length && i < _endlessBoard.DraftChoices.Count; i++)
            {
                if (_draftCardBounds[i].Contains(x, y))
                {
                    PickEndlessRelic(i);
                    return;
                }
            }

            return;
        }

        if (_newEndlessButton.Contains(x, y))
        {
            _endlessAttemptCounter++;
            int seed = unchecked(_baseSeed + _endlessAttemptCounter * 37);
            _endlessBoard.StartEndless(seed, _dailyLuck, _season);
            _endlessRecorded = false;
            PlaySfx("bigSelect");
            _statusMessage = T("msg.endless_started", new { seed = _endlessBoard.EffectiveSeed });
            return;
        }

        if (HandleBoardControlsClick(_endlessBoard, x, y, isEndless: true))
        {
            return;
        }

        if (_boardRect.Contains(x, y))
        {
            int gx = (x - _boardRect.X) / _cellSize;
            int gy = (y - _boardRect.Y) / _cellSize;
            if (ArcadeBoard.IsInBounds(gx, gy))
            {
                _cursorTile = new Point(gx, gy);
                CastOnArcadeBoard(_endlessBoard, gx, gy, isEndless: true);
            }
        }
    }

    private bool HandleBoardControlsClick(ArcadeBoard board, int x, int y, bool isEndless)
    {
        for (int i = 0; i < _runeBounds.Length; i++)
        {
            if (_runeBounds[i].Contains(x, y))
            {
                board.SelectedRune = (Rune)i;
                PlaySfx("smallSelect");
                _statusMessage = T("msg.rune_selected", new { rune = GetRuneLabel((Rune)i) });
                return true;
            }
        }

        if (_dirButton.Contains(x, y))
        {
            board.RotateDirection(1);
            PlaySfx("smallSelect");
            _statusMessage = T("msg.direction", new { dir = GetDirectionLabel(board.CurrentDirection) });
            return true;
        }

        if (_undoButton.Contains(x, y))
        {
            if (board.Undo())
            {
                PlaySfx("smallSelect", 1050);
                _statusMessage = T("msg.undone");
            }
            else
            {
                PlaySfx("cancel");
            }

            return true;
        }

        if (_resetButton.Contains(x, y))
        {
            board.ResetCurrent();
            if (isEndless) _endlessRecorded = false;
            PlaySfx("smallSelect");
            _statusMessage = T("msg.reset");
            return true;
        }

        return false;
    }

    private void PickEndlessRelic(int index)
    {
        if (index < 0 || index >= _endlessBoard.DraftChoices.Count)
        {
            return;
        }

        Relic chosen = _endlessBoard.DraftChoices[index];
        if (_endlessBoard.PickRelic(index))
        {
            _draftCursor = 0;
            PlaySfx("reward");
            _statusMessage = T("msg.relic_picked", new { relic = GetRelicLabel(chosen), wave = _endlessBoard.Wave });
        }
    }

    private void CastOnArcadeBoard(ArcadeBoard board, int gx, int gy, bool isEndless)
    {
        MoveResult result = board.ApplyRune(board.SelectedRune, gx, gy, board.CurrentDirection);
        if (!result.Accepted)
        {
            _statusMessage = TranslateMoveReject(result.RejectReason);
            PlaySfx("cancel");
            return;
        }

        _statusMessage = result.Reactions.Count > 0
            ? string.Join(" + ", GetReactionLabels(result.Reactions))
            : T("msg.rune_cast", new { rune = GetRuneLabel(board.SelectedRune) });

        if (result.Status == GameStatus.Won && !isEndless)
        {
            PlaySfx("jingle1");
            _highScores.RecordPuzzleClear(board.CurrentPuzzleIndex, board.MovesUsed, board.LastStarsEarned);
            _saveScores(_highScores);
            _statusMessage = T("msg.puzzle_won", new { stars = board.LastStarsEarned, moves = board.MovesUsed });
        }
        else if (result.Status == GameStatus.Draft && isEndless)
        {
            _draftCursor = 0;
            PlaySfx("jingle1");
            _statusMessage = T("msg.wave_cleared", new { wave = board.Wave });
        }
        else if (result.Status == GameStatus.Lost)
        {
            PlaySfx("cancel");
            if (isEndless)
            {
                RecordEndlessRun();
                _statusMessage = T("msg.endless_lost", new { score = board.Score });
            }
            else
            {
                _statusMessage = T("msg.puzzle_lost");
            }
        }
        else
        {
            PlaySfx(result.Reactions.Count > 0 ? "coin" : "smallSelect");
        }
    }

    private void HandleCodexLinksClick(int x, int y)
    {
        for (int i = 0; i < _linkButtons.Count; i++)
        {
            (Rectangle bounds, SrLinkEntry entry) = _linkButtons[i];
            if (bounds.Contains(x, y))
            {
                _linkCursor = i;
                PromptOpenLink(entry);
                return;
            }
        }
    }

    private void PromptOpenLink(SrLinkEntry entry)
    {
        if (SrLinks.TryGetCanonicalUrl(entry.Url, out string canonical))
        {
            _pendingUrl = canonical;
            _pendingUrlLabel = T(entry.LabelKey);
            _confirmCancelFocused = false;
            PlaySfx("bigSelect");
        }
        else
        {
            _statusMessage = T("about.open_failed");
            PlaySfx("cancel");
        }
    }

    private void ConfirmOpenPendingUrl()
    {
        if (_pendingUrl == null) return;
        string url = _pendingUrl;
        _pendingUrl = null;
        _pendingUrlLabel = null;
        bool opened = TryOpenUrl(url);
        _statusMessage = opened ? T("about.opened") : T("about.open_failed");
        PlaySfx(opened ? "coin" : "cancel");
    }

    private void CancelPendingUrl()
    {
        _pendingUrl = null;
        _pendingUrlLabel = null;
        PlaySfx("cancel");
    }

    private int CountUpgradeableDeckCards()
    {
        int count = 0;
        for (int i = 0; i < _expedition.Deck.Count && count < _restUpgradeBounds.Length; i++)
        {
            if (!_expedition.Deck[i].Upgraded) count++;
        }

        return count;
    }

    private int FindUpgradeableDeckIndex(int visualSlot)
    {
        int slot = 0;
        for (int i = 0; i < _expedition.Deck.Count; i++)
        {
            if (_expedition.Deck[i].Upgraded) continue;
            if (slot == visualSlot) return i;
            slot++;
        }

        return -1;
    }

    private void RecordEndlessRun()
    {
        if (_endlessRecorded) return;
        _endlessRecorded = true;
        string todayIso = DateTime.UtcNow.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        _highScores.AddRun(
            _endlessBoard.Score,
            _endlessBoard.Wave,
            _endlessBoard.MaxCombo,
            _endlessBoard.BonusShards,
            _endlessBoard.EffectiveSeed,
            _endlessBoard.DailyLuck,
            todayIso,
            _endlessBoard.Season);
        _saveScores(_highScores);
    }

    private void RecordExpeditionRun()
    {
        if (_expeditionRecorded) return;
        _expeditionRecorded = true;
        string todayIso = DateTime.UtcNow.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        _highScores.RecordExpeditionRun(
            _expedition.Score,
            _expedition.ClearedNodes.Count,
            _expedition.Phase == ExpeditionPhase.Victory,
            _expedition.Season,
            _expedition.DailyLuck,
            _expedition.StarTokensEarned,
            _expedition.SelectedSquad,
            todayIso);
        _saveScores(_highScores);
    }

    /// <summary>
    /// Validates <paramref name="url"/> via <see cref="SrLinks.TryGetCanonicalUrl"/> returning a compile-time
    /// constant allowlisted URL before launching the OS browser cleanly with resource disposal.
    /// </summary>
    private bool TryOpenUrl(string url)
    {
        if (!SrLinks.TryGetCanonicalUrl(url, out string canonicalUrl))
        {
            _monitor.Log($"Blocked attempt to open non-allowlisted URL: '{url}'.", LogLevel.Warn);
            return false;
        }

        try
        {
            using Process? proc = Process.Start(new ProcessStartInfo(canonicalUrl)
            {
                UseShellExecute = true,
            });
            _ = proc;
            return true;
        }
        catch (Exception ex)
        {
            _monitor.Log($"Failed to launch browser for '{canonicalUrl}': {ex.Message}", LogLevel.Warn);
            return false;
        }
    }

    public override void draw(SpriteBatch b)
    {
        // Dim background behind the cabinet using premultiplied alpha.
        b.Draw(Game1.fadeToBlackRect, new Rectangle(0, 0, Game1.uiViewport.Width, Game1.uiViewport.Height), Color.Black * 0.72f);

        // Walnut & gilded brass CRT arcade bezel.
        Rectangle outer = new(xPositionOnScreen, yPositionOnScreen, width, height);
        DrawFilledRect(b, outer, BezelOuter);
        DrawBorder(b, outer, BezelBrass, 4);
        DrawFilledRect(b, new Rectangle(xPositionOnScreen + 12, yPositionOnScreen + 12, width - 24, height - 24), BezelInner);
        DrawFilledRect(b, _crtRect, CrtBackground);
        DrawBorder(b, _crtRect, CrtBorder * 0.78f, 2);

        // Integer 32x32 CRT brass corner brackets & rivets from spritesheet.
        DrawSprite(b, ArcadeSpriteAtlas.CrtCornerTopLeft, new Rectangle(xPositionOnScreen + 2, yPositionOnScreen + 2, 32, 32));
        DrawSprite(b, ArcadeSpriteAtlas.CrtCornerTopRight, new Rectangle(xPositionOnScreen + width - 34, yPositionOnScreen + 2, 32, 32));
        DrawSprite(b, ArcadeSpriteAtlas.CrtCornerBottomLeft, new Rectangle(xPositionOnScreen + 2, yPositionOnScreen + height - 34, 32, 32));
        DrawSprite(b, ArcadeSpriteAtlas.CrtCornerBottomRight, new Rectangle(xPositionOnScreen + width - 34, yPositionOnScreen + height - 34, 32, 32));

        // Subtle premultiplied-alpha CRT scanlines.
        for (int sy = _crtRect.Y + 4; sy < _crtRect.Bottom - 4; sy += 6)
        {
            b.Draw(Game1.staminaRect, new Rectangle(_crtRect.X + 2, sy, _crtRect.Width - 4, 1), Color.Black * 0.16f);
        }

        // Top Marquee Bar (all sprites drawn at exact 32x32 integer scale).
        DrawSprite(b, ArcadeSpriteAtlas.CrtTreeMedallion, new Rectangle(xPositionOnScreen + 38, yPositionOnScreen + 14, 32, 32));
        DrawFittedText(b, T("ui.title"), new Rectangle(xPositionOnScreen + 76, yPositionOnScreen + 14, Math.Max(140, width - 336), 32), AccentGold, center: false);

        DrawSprite(b, ArcadeSpriteAtlas.SeasonSprite(_season), new Rectangle(xPositionOnScreen + width - 234, yPositionOnScreen + 14, 32, 32));
        DrawSprite(b, ArcadeSpriteAtlas.LuckEmblem(ArcadeBoard.GetDailyLuckTier(_dailyLuck)), new Rectangle(xPositionOnScreen + width - 198, yPositionOnScreen + 14, 32, 32));
        DrawSprite(b, ArcadeSpriteAtlas.StarToken, new Rectangle(xPositionOnScreen + width - 162, yPositionOnScreen + 14, 32, 32));
        DrawFittedText(b, _highScores.StarTokens.ToString(CultureInfo.InvariantCulture), new Rectangle(xPositionOnScreen + width - 126, yPositionOnScreen + 14, 72, 32), AccentGold, center: false);

        DrawButton(b, _closeButton, "X", new Color(118, 42, 52), TextPrimary);

        // 4 Navigation Tabs.
        string[] tabLabels = { T("tab.expedition"), T("tab.trials"), T("tab.endless"), T("tab.codex") };
        for (int i = 0; i < TabCount; i++)
        {
            bool active = i == _activeTab;
            Color bg = active ? CrtPanelActive : CrtPanel;
            Color border = active ? CrtBorder : new Color(68, 86, 114);
            DrawFilledRect(b, _tabBounds[i], bg);
            DrawBorder(b, _tabBounds[i], border, 2);
            DrawFittedText(b, tabLabels[i], _tabBounds[i], active ? AccentGold : TextMuted);
        }

        switch (_activeTab)
        {
            case 0:
                DrawExpeditionTab(b);
                break;
            case 1:
                DrawTrialsTab(b);
                break;
            case 2:
                DrawEndlessTab(b);
                break;
            case 3:
                DrawCodexTab(b);
                break;
        }

        if (_pendingUrl != null)
        {
            DrawConfirmModal(b);
        }

        drawMouse(b);
    }

    private void DrawExpeditionTab(SpriteBatch b)
    {
        if (_expedition.Phase == ExpeditionPhase.SquadSelect)
        {
            DrawExpeditionSquadSelect(b);
            return;
        }

        if (_expedition.Phase == ExpeditionPhase.MapNavigation)
        {
            DrawExpeditionConstellation(b);
            return;
        }

        if (_expedition.Phase == ExpeditionPhase.Reward)
        {
            DrawExpeditionRewards(b);
            return;
        }

        if (_expedition.Phase == ExpeditionPhase.RestSite)
        {
            DrawExpeditionRestSite(b);
            return;
        }

        DrawExpeditionCombat(b);
    }

    private void DrawExpeditionSquadSelect(SpriteBatch b)
    {
        DrawFittedText(
            b,
            T("exp.squad_title", new { count = _expedition.SelectedSquad.Count }),
            new Rectangle(_crtRect.X + 16, _crtRect.Y + 10, _crtRect.Width - 32, 32),
            AccentGold);

        IReadOnlyList<HeroProfile> heroes = ExpeditionCatalog.GetAllHeroes();
        int spriteSize = _squadHeroCards[0].Height >= 220 ? 64 : 32;
        for (int i = 0; i < heroes.Count; i++)
        {
            HeroProfile profile = heroes[i];
            Rectangle card = _squadHeroCards[i];
            bool selected = ContainsHero(_expedition.SelectedSquad, profile.Id);
            bool focused = _squadCursor == i;
            DrawFilledRect(b, card, selected ? CrtPanelActive : CrtPanel);
            DrawBorder(b, card, focused ? AccentGold : selected ? AccentSuccess : CrtBorder * 0.55f, focused || selected ? 3 : 2);

            DrawSprite(b, ArcadeSpriteAtlas.HeroSprite(profile.Id), new Rectangle(card.X + (card.Width - spriteSize) / 2, card.Y + 8, spriteSize, spriteSize));

            // Clamp CJK-safe row pitches cleanly within card budget.
            int textTop = card.Y + 12 + spriteSize;
            int remH = Math.Max(60, card.Bottom - 8 - textTop);
            int rowH = Math.Min(Math.Max(18, remH / 4), Game1.smallFont.LineSpacing);

            DrawFittedText(b, T(profile.NameKey), new Rectangle(card.X + 4, textTop, card.Width - 8, rowH), AccentGold);
            DrawFittedText(b, T(profile.TitleKey), new Rectangle(card.X + 4, textTop + rowH, card.Width - 8, rowH), TextMuted);

            int statY = textTop + rowH * 2 + 2;
            DrawSprite(b, ArcadeSpriteAtlas.IconHeart, new Rectangle(card.X + 8, statY, 16, 16));
            DrawFittedText(b, profile.MaxHp.ToString(CultureInfo.InvariantCulture), new Rectangle(card.X + 28, statY, card.Width - 36, rowH), TextPrimary, center: false);

            int ultY = statY + rowH;
            DrawSprite(b, ArcadeSpriteAtlas.IconUlt, new Rectangle(card.X + 8, ultY, 16, 16));
            DrawFittedText(b, T(profile.UltNameKey), new Rectangle(card.X + 28, ultY, card.Width - 36, rowH), CrtBorder, center: false);

            if (profile.StartsWithPhoenixRebirth && card.Bottom - (ultY + rowH) >= 18)
            {
                DrawSprite(b, ArcadeSpriteAtlas.StatusPhoenix, new Rectangle(card.Right - 22, card.Y + 6, 16, 16));
            }
        }

        bool ready = _expedition.SelectedSquad.Count == ExpeditionCatalog.SquadSize;
        bool btnFocused = _squadCursor == ExpeditionCatalog.HeroCount;
        DrawFilledRect(b, _confirmSquadButton, ready ? new Color(46, 122, 86) : new Color(52, 58, 72));
        DrawBorder(b, _confirmSquadButton, btnFocused ? AccentGold : CrtBorder * 0.7f, btnFocused ? 3 : 2);
        DrawFittedText(b, T("btn.start_expedition"), _confirmSquadButton, ready ? AccentGold : TextMuted);
        DrawFittedText(b, _statusMessage, new Rectangle(_crtRect.X + 16, _crtRect.Bottom - 28, _crtRect.Width - 32, 24), TextPrimary);
    }

    private void DrawExpeditionConstellation(SpriteBatch b)
    {
        DrawFittedText(b, T("exp.map_title"), new Rectangle(_crtRect.X + 16, _crtRect.Y + 8, _crtRect.Width - 32, 28), AccentGold);

        IReadOnlyList<ConstellationNode> nodes = ExpeditionCatalog.GetConstellation();
        for (int i = 0; i < nodes.Count; i++)
        {
            Point from = _constellationNodes[i].Center;
            for (int n = 0; n < nodes[i].NextNodeIds.Count; n++)
            {
                int targetId = nodes[i].NextNodeIds[n];
                Point to = _constellationNodes[targetId].Center;
                bool activeEdge = _expedition.ClearedNodes.Contains(i) && _expedition.AvailableNextNodes.Contains(targetId);
                DrawLine(b, from, to, activeEdge ? AccentGold : CrtBorder * 0.45f, activeEdge ? 3 : 2);
            }
        }

        int focusedNodeId = _expedition.AvailableNextNodes.Count > 0
            ? _expedition.AvailableNextNodes[Math.Clamp(_mapCursor, 0, _expedition.AvailableNextNodes.Count - 1)]
            : -1;
        float nodePulse = 0.78f + 0.22f * (float)Math.Sin(_animTime * 4.2);

        for (int i = 0; i < nodes.Count; i++)
        {
            Rectangle r = _constellationNodes[i];
            bool cleared = _expedition.ClearedNodes.Contains(i);
            bool reachable = _expedition.AvailableNextNodes.Contains(i);
            bool focused = i == focusedNodeId;
            bool isBossOrElite = nodes[i].NodeType == ConstellationNodeType.Boss || nodes[i].NodeType == ConstellationNodeType.Elite;
            Color bg = cleared ? new Color(36, 94, 68) : reachable ? CrtPanelActive : CrtPanel;
            Color rim = focused ? AccentGold : reachable ? (AccentGold * nodePulse) : cleared ? AccentSuccess : isBossOrElite ? AccentViolet : CrtBorder * 0.45f;
            DrawFilledRect(b, r, bg);
            DrawBorder(b, r, rim, focused ? 4 : reachable ? 3 : 2);
            DrawSprite(b, ArcadeSpriteAtlas.NodeSprite(nodes[i].NodeType), new Rectangle(r.X + 4, r.Y + 4, 32, 32));
        }

        // Right-hand World Tree Banner & Squad status panel.
        int infoW = Math.Min(270, Math.Max(210, _crtRect.Width / 3));
        Rectangle infoBox = new(_crtRect.Right - infoW - 14, _crtRect.Y + 42, infoW, _crtRect.Height - 54);
        DrawFilledRect(b, infoBox, CrtPanel);
        DrawBorder(b, infoBox, BezelBrass * 0.8f, 2);

        DrawSprite(b, ArcadeSpriteAtlas.BannerWorldTree, new Rectangle(infoBox.X + (infoBox.Width - 64) / 2, infoBox.Y + 8, 64, 64));
        DrawFittedText(b, T("exp.tree_heading"), new Rectangle(infoBox.X + 8, infoBox.Y + 76, infoBox.Width - 16, 24), AccentGold);

        int yOff = infoBox.Y + 106;
        for (int i = 0; i < _expedition.Heroes.Count; i++)
        {
            ExpeditionHero h = _expedition.Heroes[i];
            DrawSprite(b, ArcadeSpriteAtlas.HeroPortrait(h.Id), new Rectangle(infoBox.X + 10, yOff, 32, 32));
            DrawFittedText(b, $"{T(ExpeditionCatalog.GetHero(h.Id).NameKey)} {h.Hp}/{h.MaxHp}", new Rectangle(infoBox.X + 48, yOff + 4, infoBox.Width - 56, 24), TextPrimary, center: false);
            yOff += 36;
        }

        DrawSprite(b, ArcadeSpriteAtlas.SeasonSprite(_expedition.Season), new Rectangle(infoBox.X + 10, yOff + 6, 32, 32));
        DrawFittedText(b, T(_expedition.ActiveSeasonEffect.NameKey), new Rectangle(infoBox.X + 48, yOff + 10, infoBox.Width - 56, 24), CrtBorder, center: false);
        if (infoBox.Bottom - (yOff + 44) >= 26)
        {
            DrawWrappedText(b, T(_expedition.ActiveSeasonEffect.DescKey), infoBox.X + 10, yOff + 44, infoBox.Width - 20, TextMuted);
        }
    }

    private void DrawExpeditionCombat(SpriteBatch b)
    {
        DrawSprite(b, ArcadeSpriteAtlas.IconEnergy, new Rectangle(_boardRect.X, _crtRect.Y + 4, 32, 32));
        DrawFittedText(
            b,
            T("hud.exp_bar", new { turn = _expedition.TurnNumber, energy = _expedition.Energy, max = _expedition.MaxEnergy, hg = _expedition.GetHighGroundBonusPercent() }),
            new Rectangle(_boardRect.X + 36, _crtRect.Y + 6, _crtRect.Width - 72, 28),
            AccentGold,
            center: false);

        // 6x6 Integer-Scaled Sprite Board (64x64 standard / 32x32 compact).
        for (int gy = 0; gy < ArcadeBoard.Size; gy++)
        {
            for (int gx = 0; gx < ArcadeBoard.Size; gx++)
            {
                Rectangle cell = new(_boardRect.X + gx * _cellSize, _boardRect.Y + gy * _cellSize, _cellSize, _cellSize);
                Tile tile = _expedition.GetTile(gx, gy);
                DrawSprite(b, ArcadeSpriteAtlas.TileSprite(tile), cell);

                if (_selectedHandIndex < 0 && !_targetingUltimate && _expedition.SelectedHeroIndex < _expedition.Heroes.Count)
                {
                    ExpeditionHero sel = _expedition.Heroes[_expedition.SelectedHeroIndex];
                    int d = Math.Abs(sel.X - gx) + Math.Abs(sel.Y - gy);
                    if (sel.IsAlive && d > 0 && d <= sel.MoveRemaining && tile != Tile.Wall && tile != Tile.Chasm
                        && _expedition.GetHeroAt(gx, gy) == null && _expedition.GetEnemyAt(gx, gy) == null)
                    {
                        DrawSprite(b, ArcadeSpriteAtlas.MoveRangeCyan, cell);
                    }
                }

                ExpeditionHero? hero = _expedition.GetHeroAt(gx, gy);
                if (hero != null)
                {
                    DrawSprite(b, ArcadeSpriteAtlas.HeroSprite(hero.Id), cell);
                    DrawUnitMiniBar(b, cell, hero.Hp, hero.MaxHp, AccentSuccess, hero.Status.Shield > 0);
                    DrawPrimaryStatusBadge(b, cell, hero.Status);
                }

                ExpeditionEnemy? enemy = _expedition.GetEnemyAt(gx, gy);
                if (enemy != null)
                {
                    if (enemy.IsBoss && enemy.BossPhase >= 2)
                    {
                        DrawSprite(b, ArcadeSpriteAtlas.BossPhaseAura, cell);
                    }

                    DrawSprite(b, ArcadeSpriteAtlas.EnemySprite(enemy.Archetype), cell);
                    DrawUnitMiniBar(b, cell, enemy.Hp, enemy.MaxHp, AccentDanger, enemy.Status.Shield > 0);
                    DrawPrimaryStatusBadge(b, cell, enemy.Status);
                }

                if (_cursorTile.X == gx && _cursorTile.Y == gy)
                {
                    Rectangle overlay = _selectedHandIndex >= 0 || _targetingUltimate
                        ? ArcadeSpriteAtlas.TargetCrosshairRed
                        : ArcadeSpriteAtlas.CursorGold;
                    DrawSprite(b, overlay, cell);
                }
            }
        }

        // Right-hand Clickable Squad Roster + Ult / EndTurn / PushDirection + New Run + Status.
        for (int i = 0; i < _expedition.Heroes.Count && i < _heroRosterBounds.Length; i++)
        {
            ExpeditionHero h = _expedition.Heroes[i];
            Rectangle row = _heroRosterBounds[i];
            bool sel = i == _expedition.SelectedHeroIndex;
            DrawFilledRect(b, row, sel ? CrtPanelActive : CrtPanel);
            DrawBorder(b, row, sel ? AccentGold : CrtBorder * 0.5f, sel ? 2 : 1);
            DrawSprite(b, ArcadeSpriteAtlas.HeroPortrait(h.Id), new Rectangle(row.X + 4, row.Y + (row.Height - 32) / 2, 32, 32));
            DrawFittedText(b, $"{T(ExpeditionCatalog.GetHero(h.Id).NameKey)} HP {h.Hp}/{h.MaxHp} ULT {h.UltCharge}%", new Rectangle(row.X + 40, row.Y + 2, row.Width - 46, row.Height / 2), h.IsAlive ? TextPrimary : TextMuted, center: false);
            DrawUnitMiniBar(b, new Rectangle(row.X + 40, row.Bottom - 12, row.Width - 48, 10), h.UltCharge, 100, h.IsUltReady ? AccentGold : CrtBorder, false);
        }

        bool ultReady = _expedition.SelectedHeroIndex >= 0 && _expedition.SelectedHeroIndex < _expedition.Heroes.Count && _expedition.Heroes[_expedition.SelectedHeroIndex].IsUltReady;
        DrawButton(b, _ultButton, T("btn.ultimate"), ultReady ? new Color(162, 112, 32) : CrtPanel, ultReady ? AccentGold : TextMuted);
        DrawButton(b, _endTurnButton, T("btn.end_turn"), new Color(128, 52, 62), TextPrimary);

        // Visible & clickable Mode 1 PushDirection HUD button (#13).
        DrawFilledRect(b, _expPushDirButton, CrtPanel);
        DrawBorder(b, _expPushDirButton, CrtBorder * 0.7f, 2);
        int pushIcon = _expPushDirButton.Width >= 72 && _expPushDirButton.Height >= 34 ? 32 : 16;
        DrawSprite(b, ArcadeSpriteAtlas.DirectionArrow(_expedition.PushDirection), new Rectangle(_expPushDirButton.X + 2, _expPushDirButton.Y + (_expPushDirButton.Height - pushIcon) / 2, pushIcon, pushIcon));
        DrawFittedText(b, GetDirectionLabel(_expedition.PushDirection), new Rectangle(_expPushDirButton.X + pushIcon + 4, _expPushDirButton.Y, Math.Max(18, _expPushDirButton.Width - pushIcon - 6), _expPushDirButton.Height), AccentGold);

        DrawButton(b, _newExpeditionButton, T("btn.new_expedition"), new Color(42, 74, 106), TextPrimary);

        DrawFilledRect(b, _expMsgBox, new Color(14, 22, 40));
        DrawBorder(b, _expMsgBox, CrtBorder * 0.5f, 1);
        DrawFittedText(b, _statusMessage, _expMsgBox, TextPrimary);

        // Bottom Hand of Pixel-Art Cards (integer 32x32 card art).
        for (int i = 0; i < _expedition.Hand.Count && i < _handCardBounds.Length; i++)
        {
            CardInstance card = _expedition.Hand[i];
            CardDefinition def = card.Definition;
            Rectangle r = _handCardBounds[i];
            bool sel = i == _selectedHandIndex;
            DrawFilledRect(b, r, sel ? CrtPanelActive : CrtPanel);
            DrawBorder(b, r, sel ? AccentGold : CrtBorder * 0.65f, sel ? 3 : 2);
            DrawSprite(b, ArcadeSpriteAtlas.CardArt(def.IconIndex), new Rectangle(r.X + (r.Width - 32) / 2, r.Y + 4, 32, 32));
            string title = card.Upgraded ? $"{T(def.NameKey)}+" : T(def.NameKey);
            int rowH = Math.Max(16, (r.Height - 40) / 3);
            DrawFittedText(b, title, new Rectangle(r.X + 2, r.Y + 38, r.Width - 4, rowH), card.Upgraded ? AccentGold : TextPrimary);
            DrawFittedText(b, $"[{i + 1}] E:{card.EffectiveCost} P:{card.EffectivePower}", new Rectangle(r.X + 2, r.Y + 38 + rowH, r.Width - 4, rowH), CrtBorder);
            DrawFittedText(b, T(def.DescKey), new Rectangle(r.X + 2, r.Y + 38 + rowH * 2, r.Width - 4, rowH), TextMuted);
        }

        if (_expedition.Phase == ExpeditionPhase.Victory || _expedition.Phase == ExpeditionPhase.Defeat)
        {
            DrawFilledRect(b, _crtRect, Color.Black * 0.74f);
            bool won = _expedition.Phase == ExpeditionPhase.Victory;
            DrawSprite(b, won ? ArcadeSpriteAtlas.TrophyChampion : ArcadeSpriteAtlas.BannerStarColossus, new Rectangle(_crtRect.Center.X - 32, _crtRect.Y + 64, 64, 64));
            DrawFittedText(b, won ? T("exp.victory_banner") : T("exp.defeat_banner"), new Rectangle(_crtRect.X + 20, _crtRect.Y + 144, _crtRect.Width - 40, 38), won ? AccentGold : AccentDanger);
            DrawButton(b, _confirmSquadButton, T("btn.new_expedition"), new Color(46, 122, 86), AccentGold);
        }
    }

    private void DrawExpeditionRewards(SpriteBatch b)
    {
        DrawFittedText(b, T("exp.reward_title"), new Rectangle(_crtRect.X + 16, _crtRect.Y + 14, _crtRect.Width - 32, 34), AccentGold);

        int cardCount = _expedition.RewardCardChoices.Count;
        for (int i = 0; i < cardCount && i < _rewardCardBounds.Length; i++)
        {
            CardDefinition def = ExpeditionCatalog.GetCard(_expedition.RewardCardChoices[i]);
            Rectangle r = _rewardCardBounds[i];
            bool focused = _rewardCursor == i;
            DrawFilledRect(b, r, focused ? CrtPanelActive : CrtPanel);
            DrawBorder(b, r, focused ? AccentGold : CrtBorder, focused ? 3 : 2);
            DrawSprite(b, ArcadeSpriteAtlas.CardArt(def.IconIndex), new Rectangle(r.Center.X - 16, r.Y + 8, 32, 32));
            DrawFittedText(b, T(def.NameKey), new Rectangle(r.X + 6, r.Y + 44, r.Width - 12, 24), AccentGold);
            DrawWrappedText(b, T(def.DescKey), r.X + 8, r.Y + 72, r.Width - 16, TextPrimary);
        }

        for (int i = 0; i < _expedition.RewardRelicChoices.Count && i < _rewardRelicBounds.Length; i++)
        {
            Relic relic = _expedition.RewardRelicChoices[i];
            Rectangle r = _rewardRelicBounds[i];
            bool focused = _rewardCursor == cardCount + i;
            DrawFilledRect(b, r, focused ? CrtPanelActive : new Color(36, 48, 78));
            DrawBorder(b, r, focused ? AccentGold : BezelBrass, focused ? 3 : 2);
            DrawSprite(b, ArcadeSpriteAtlas.RelicSprite(relic), new Rectangle(r.X + 8, r.Y + 8, 32, 32));
            DrawFittedText(b, GetRelicLabel(relic), new Rectangle(r.X + 46, r.Y + 8, r.Width - 52, 28), AccentGold, center: false);
            DrawWrappedText(b, GetRelicDesc(relic), r.X + 8, r.Y + 44, r.Width - 16, TextPrimary);
        }

        bool skipFocused = _rewardCursor == cardCount + _expedition.RewardRelicChoices.Count;
        DrawFilledRect(b, _skipRewardButton, new Color(76, 54, 62));
        DrawBorder(b, _skipRewardButton, skipFocused ? AccentGold : CrtBorder * 0.7f, skipFocused ? 3 : 2);
        DrawFittedText(b, T("btn.skip"), _skipRewardButton, skipFocused ? AccentGold : TextPrimary);
    }

    private void DrawExpeditionRestSite(SpriteBatch b)
    {
        DrawSprite(b, ArcadeSpriteAtlas.NodeSprite(ConstellationNodeType.RestUpgrade), new Rectangle(_crtRect.X + 24, _crtRect.Y + 20, 32, 32));
        DrawFittedText(b, T("exp.rest_title"), new Rectangle(_crtRect.X + 64, _crtRect.Y + 20, _crtRect.Width - 88, 32), AccentGold, center: false);

        bool healFocused = _restCursor == 0;
        DrawFilledRect(b, _restHealButton, new Color(46, 118, 82));
        DrawBorder(b, _restHealButton, healFocused ? AccentGold : CrtBorder * 0.7f, healFocused ? 3 : 2);
        DrawFittedText(b, T("btn.rest_heal"), _restHealButton, AccentGold);

        DrawFittedText(b, T("exp.rest_upgrade_heading"), new Rectangle(_crtRect.X + 24, _crtRect.Y + 134, _crtRect.Width - 48, 26), CrtBorder, center: false);
        int slot = 0;
        for (int d = 0; d < _expedition.Deck.Count && slot < _restUpgradeBounds.Length; d++)
        {
            CardInstance card = _expedition.Deck[d];
            if (card.Upgraded) continue;
            Rectangle r = _restUpgradeBounds[slot];
            bool focused = _restCursor == slot + 1;
            DrawFilledRect(b, r, focused ? CrtPanelActive : CrtPanel);
            DrawBorder(b, r, focused ? AccentGold : BezelBrass * 0.75f, focused ? 3 : 2);
            DrawSprite(b, ArcadeSpriteAtlas.UpgradeAnvil, new Rectangle(r.X + 6, r.Y + (r.Height - 32) / 2, 32, 32));
            DrawFittedText(b, $"{T(card.Definition.NameKey)} -> +", new Rectangle(r.X + 42, r.Y + 6, r.Width - 46, r.Height / 2 - 4), AccentGold, center: false);
            DrawFittedText(b, $"P:{card.Definition.BasePower} -> {card.Definition.UpgradedPower}", new Rectangle(r.X + 42, r.Y + r.Height / 2, r.Width - 46, r.Height / 2 - 6), AccentSuccess, center: false);
            slot++;
        }
    }

    private void DrawTrialsTab(SpriteBatch b)
    {
        DrawArcadeBoardCore(b, _trialsBoard, isEndless: false);

        int sideX = _boardRect.Right + 16;
        int sideW = Math.Max(180, _crtRect.Right - 16 - sideX);
        DrawFittedText(
            b,
            T("hud.trials_progress", new { stars = _highScores.GetTotalPuzzleStars(), max = ArcadeBoard.MaxPuzzleStars }),
            new Rectangle(sideX, _boardRect.Y, sideW, 26),
            AccentGold,
            center: false);
        DrawFittedText(
            b,
            T(_trialsBoard.CurrentPuzzleInfo.NameKey),
            new Rectangle(sideX, _boardRect.Y + 26, sideW, 26),
            CrtBorder,
            center: false);

        for (int i = 0; i < ArcadeBoard.PuzzleCount; i++)
        {
            int stars = _highScores.GetPuzzleStars(i);
            bool active = _trialsBoard.CurrentPuzzleIndex == i;
            DrawButton(b, _trialButtons[i], $"T{i + 1} {new string('*', stars)}", active ? CrtPanelActive : CrtPanel, stars == 3 ? AccentGold : TextPrimary);
        }

        int infoY = _trialButtons[7].Bottom + 10;
        int msgH = 54;
        int infoH = Math.Max(60, _crtRect.Bottom - 14 - msgH - 8 - infoY);
        Rectangle infoBox = new(sideX, infoY, sideW, infoH);
        DrawFilledRect(b, infoBox, CrtPanel);
        DrawBorder(b, infoBox, CrtBorder * 0.55f, 2);
        DrawWrappedText(b, T("trials.hint_undo"), infoBox.X + 10, infoBox.Y + 8, infoBox.Width - 20, TextMuted);

        Rectangle msgBox = new(sideX, infoBox.Bottom + 8, sideW, msgH);
        DrawFilledRect(b, msgBox, new Color(14, 22, 40));
        DrawBorder(b, msgBox, CrtBorder * 0.5f, 1);
        DrawFittedText(b, _statusMessage, msgBox, TextPrimary);
    }

    private void DrawEndlessTab(SpriteBatch b)
    {
        DrawArcadeBoardCore(b, _endlessBoard, isEndless: true);

        int sideX = _boardRect.Right + 16;
        int sideW = Math.Max(180, _crtRect.Right - 16 - sideX);
        DrawFittedText(
            b,
            T("hud.score_line", new { score = _endlessBoard.Score, combo = _endlessBoard.MaxCombo, shards = _endlessBoard.BonusShards }),
            new Rectangle(sideX, _boardRect.Y, sideW, 26),
            AccentGold,
            center: false);
        DrawFittedText(
            b,
            T("hud.luck_line", new { luck = _dailyLuck.ToString("+0.000;-0.000;0.000", CultureInfo.InvariantCulture), tier = GetLuckTierLabel(ArcadeBoard.GetDailyLuckTier(_dailyLuck)) }),
            new Rectangle(sideX, _boardRect.Y + 26, sideW, 24),
            TextPrimary,
            center: false);

        DrawButton(b, _newEndlessButton, T("btn.new_endless"), new Color(46, 114, 88), AccentGold);

        // Leaderboard + Gus's Saloon Champion Trophy Panel scaled cleanly to remaining CRT height (#9).
        int lbY = _newEndlessButton.Bottom + 8;
        int msgH = 44;
        int lbH = Math.Max(136, _crtRect.Bottom - 14 - msgH - 8 - lbY);
        Rectangle lbBox = new(sideX, lbY, sideW, lbH);
        DrawFilledRect(b, lbBox, CrtPanel);
        DrawBorder(b, lbBox, BezelBrass * 0.75f, 2);

        DrawSprite(b, ArcadeSpriteAtlas.TrophyChampion, new Rectangle(lbBox.X + 8, lbBox.Y + 6, 32, 32));
        string champTitle = _highScores.SaloonChampionUnlocked ? T("trophy.champion_unlocked") : T("trophy.champion_locked");
        DrawFittedText(b, champTitle, new Rectangle(lbBox.X + 44, lbBox.Y + 8, lbBox.Width - 52, 28), _highScores.SaloonChampionUnlocked ? AccentGold : TextMuted, center: false);

        int rowsTop = lbBox.Y + 42;
        int rowPitch = Math.Min(Math.Max(16, (lbBox.Bottom - 6 - rowsTop) / HighScoreStore.MaxEndlessEntries), Game1.smallFont.LineSpacing);
        if (_highScores.TopEndless.Count == 0)
        {
            DrawFittedText(b, T("hud.highscores_empty"), new Rectangle(lbBox.X + 10, rowsTop, lbBox.Width - 20, rowPitch), TextMuted, center: false);
        }
        else
        {
            for (int i = 0; i < _highScores.TopEndless.Count; i++)
            {
                HighScoreEntry e = _highScores.TopEndless[i];
                string row = $"#{i + 1}  {e.Score} pts  W{e.Wave}  C{e.BestCombo}";
                DrawFittedText(b, row, new Rectangle(lbBox.X + 10, rowsTop + i * rowPitch, lbBox.Width - 20, rowPitch), i == 0 ? AccentSuccess : TextPrimary, center: false);
            }
        }

        Rectangle msgBox = new(sideX, lbBox.Bottom + 8, sideW, msgH);
        DrawFilledRect(b, msgBox, new Color(14, 22, 40));
        DrawBorder(b, msgBox, CrtBorder * 0.5f, 1);
        DrawFittedText(b, _statusMessage, msgBox, TextPrimary);

        if (_endlessBoard.Status == GameStatus.Draft)
        {
            DrawFilledRect(b, _crtRect, Color.Black * 0.76f);
            DrawFittedText(b, T("draft.title", new { wave = _endlessBoard.Wave }), new Rectangle(_crtRect.X + 16, _crtRect.Y + 28, _crtRect.Width - 32, 34), AccentGold);
            for (int i = 0; i < _draftCardBounds.Length && i < _endlessBoard.DraftChoices.Count; i++)
            {
                Relic relic = _endlessBoard.DraftChoices[i];
                Rectangle card = _draftCardBounds[i];
                bool focused = _draftCursor == i;
                DrawFilledRect(b, card, focused ? CrtPanelActive : CrtPanel);
                DrawBorder(b, card, focused ? AccentGold : BezelBrass, focused ? 4 : 2);
                DrawSprite(b, ArcadeSpriteAtlas.RelicSprite(relic), new Rectangle(card.Center.X - 16, card.Y + 12, 32, 32));
                DrawFittedText(b, GetRelicLabel(relic), new Rectangle(card.X + 6, card.Y + 50, card.Width - 12, 26), AccentGold);
                DrawWrappedText(b, GetRelicDesc(relic), card.X + 10, card.Y + 82, card.Width - 20, TextPrimary);
            }
        }
    }

    private void DrawArcadeBoardCore(SpriteBatch b, ArcadeBoard board, bool isEndless)
    {
        string header = isEndless
            ? T("hud.endless", new { wave = board.Wave, ap = board.ActionPoints, maxAp = board.MaxActionPoints })
            : T("hud.puzzle", new { num = board.CurrentPuzzleIndex + 1, used = board.MovesUsed, max = board.PuzzleMaxMoves, par = board.PuzzleParMoves });
        DrawFittedText(b, header, new Rectangle(_boardRect.X, _crtRect.Y + 8, _crtRect.Width - 32, 26), AccentGold, center: false);

        for (int gy = 0; gy < ArcadeBoard.Size; gy++)
        {
            for (int gx = 0; gx < ArcadeBoard.Size; gx++)
            {
                Rectangle cell = new(_boardRect.X + gx * _cellSize, _boardRect.Y + gy * _cellSize, _cellSize, _cellSize);
                DrawSprite(b, ArcadeSpriteAtlas.TileSprite(board.GetTile(gx, gy)), cell);

                Enemy? enemy = board.GetEnemyAt(gx, gy);
                if (enemy != null)
                {
                    DrawSprite(b, ArcadeSpriteAtlas.EnemySprite(enemy.Archetype), cell);
                    DrawUnitMiniBar(b, cell, enemy.Hp, enemy.MaxHp, AccentDanger, false);
                    if (enemy.Frozen) DrawSprite(b, ArcadeSpriteAtlas.StatusFrozen, new Rectangle(cell.Right - 16, cell.Y, 16, 16));
                    else if (enemy.VineBound) DrawSprite(b, ArcadeSpriteAtlas.StatusRoot, new Rectangle(cell.Right - 16, cell.Y, 16, 16));
                    else if (enemy.Burning) DrawSprite(b, ArcadeSpriteAtlas.StatusBurn, new Rectangle(cell.Right - 16, cell.Y, 16, 16));
                }

                if (_cursorTile.X == gx && _cursorTile.Y == gy)
                {
                    DrawSprite(b, ArcadeSpriteAtlas.CursorGold, cell);
                }
            }
        }

        IReadOnlyList<Rune> avail = board.GetAvailableRunes();
        for (int i = 0; i < 5; i++)
        {
            Rune rune = (Rune)i;
            bool enabled = isEndless || ContainsRune(avail, rune);
            bool sel = board.SelectedRune == rune;
            Rectangle r = _runeBounds[i];
            DrawFilledRect(b, r, sel ? CrtPanelActive : CrtPanel);
            DrawBorder(b, r, sel ? AccentGold : CrtBorder * 0.55f, sel ? 3 : 1);
            DrawSprite(b, ArcadeSpriteAtlas.RuneSprite(rune), new Rectangle(r.X + (r.Width - 32) / 2, r.Y + (r.Height - 32) / 2, 32, 32), enabled ? Color.White : Color.White * 0.35f);
        }

        int ctrlIcon = _dirButton.Width >= 90 ? 32 : 16;

        DrawFilledRect(b, _dirButton, CrtPanel);
        DrawBorder(b, _dirButton, CrtBorder * 0.7f, 2);
        DrawSprite(b, ArcadeSpriteAtlas.DirectionArrow(board.CurrentDirection), new Rectangle(_dirButton.X + 2, _dirButton.Y + (_dirButton.Height - ctrlIcon) / 2, ctrlIcon, ctrlIcon));
        DrawFittedText(b, GetDirectionLabel(board.CurrentDirection), new Rectangle(_dirButton.X + ctrlIcon + 4, _dirButton.Y, Math.Max(18, _dirButton.Width - ctrlIcon - 6), _dirButton.Height), AccentGold);

        DrawFilledRect(b, _undoButton, board.CanUndo ? CrtPanelActive : CrtPanel);
        DrawBorder(b, _undoButton, board.CanUndo ? AccentGold : CrtBorder * 0.4f, 2);
        DrawSprite(b, ArcadeSpriteAtlas.IconUndo, new Rectangle(_undoButton.X + 2, _undoButton.Y + (_undoButton.Height - ctrlIcon) / 2, ctrlIcon, ctrlIcon));
        DrawFittedText(b, T("btn.undo"), new Rectangle(_undoButton.X + ctrlIcon + 4, _undoButton.Y, Math.Max(18, _undoButton.Width - ctrlIcon - 6), _undoButton.Height), board.CanUndo ? AccentGold : TextMuted);

        DrawFilledRect(b, _resetButton, new Color(84, 54, 44));
        DrawBorder(b, _resetButton, BezelBrass * 0.8f, 2);
        DrawSprite(b, ArcadeSpriteAtlas.IconReset, new Rectangle(_resetButton.X + 2, _resetButton.Y + (_resetButton.Height - ctrlIcon) / 2, ctrlIcon, ctrlIcon));
        DrawFittedText(b, T("btn.reset"), new Rectangle(_resetButton.X + ctrlIcon + 4, _resetButton.Y, Math.Max(18, _resetButton.Width - ctrlIcon - 6), _resetButton.Height), TextPrimary);
    }

    private void DrawCodexTab(SpriteBatch b)
    {
        int lx = _crtRect.X + 16;
        int ly = _crtRect.Y + 8;
        int halfW = (_crtRect.Width - 48) / 2;
        int topSectionBottom = _linkButtons.Count > 0 ? _linkButtons[0].Bounds.Y - 38 : _crtRect.Y + 260;
        int topAvailH = Math.Max(140, topSectionBottom - ly - 38);

        DrawSprite(b, ArcadeSpriteAtlas.BannerAlchemyWheel, new Rectangle(lx, ly, 32, 32));
        DrawFittedText(b, T("codex.reactions_title"), new Rectangle(lx + 38, ly + 2, halfW - 38, 28), AccentGold, center: false);
        int reactRowH = Math.Max(20, topAvailH / 6 - 3);
        for (int i = 0; i < 6; i++)
        {
            Rectangle row = new(lx, ly + 36 + i * (reactRowH + 3), halfW, reactRowH);
            DrawFilledRect(b, row, CrtPanel);
            DrawBorder(b, row, CrtBorder * 0.45f, 1);
            DrawFittedText(b, $"{T($"reaction.{i}.name")}: {T($"reaction.{i}.desc")}", new Rectangle(row.X + 6, row.Y, row.Width - 12, row.Height), TextPrimary, center: false);
        }

        int rx = lx + halfW + 16;
        DrawFittedText(b, T("codex.seasons_title"), new Rectangle(rx, ly + 2, halfW, 28), AccentGold, center: false);
        int seasonRowH = Math.Max(34, topAvailH / 4 - 4);
        for (int s = 0; s < 4; s++)
        {
            SeasonEffect eff = StardewModifiers.GetSeasonEffect((StardewSeason)s);
            Rectangle row = new(rx, ly + 36 + s * (seasonRowH + 4), halfW, seasonRowH);
            DrawFilledRect(b, row, CrtPanel);
            DrawBorder(b, row, (StardewSeason)s == _season ? AccentGold : CrtBorder * 0.45f, (StardewSeason)s == _season ? 2 : 1);
            DrawSprite(b, ArcadeSpriteAtlas.SeasonSprite((StardewSeason)s), new Rectangle(row.X + 4, row.Y + (row.Height - 32) / 2, 32, 32));
            DrawFittedText(b, $"{T(eff.NameKey)} - {T(eff.DescKey)}", new Rectangle(row.X + 40, row.Y, row.Width - 46, row.Height), TextPrimary, center: false);
        }

        int linksHeaderY = _linkButtons.Count > 0 ? _linkButtons[0].Bounds.Y - 34 : _crtRect.Y + 266;
        DrawSprite(b, ArcadeSpriteAtlas.IconHttpsLock, new Rectangle(lx, linksHeaderY, 32, 32));
        DrawFittedText(b, T("about.heading", new { version = _manifest.Version.ToString() }), new Rectangle(lx + 38, linksHeaderY + 2, _crtRect.Width - 76, 28), AccentGold, center: false);

        for (int i = 0; i < _linkButtons.Count; i++)
        {
            (Rectangle bounds, SrLinkEntry entry) = _linkButtons[i];
            bool focused = bounds.Contains(_hoverPoint) || _linkCursor == i;
            DrawFilledRect(b, bounds, focused ? CrtPanelActive : CrtPanel);
            DrawBorder(b, bounds, focused ? AccentGold : CrtBorder * 0.65f, focused ? 2 : 1);
            DrawFittedText(b, T(entry.LabelKey), bounds, focused ? AccentGold : TextPrimary);
        }
    }

    private void DrawConfirmModal(SpriteBatch b)
    {
        b.Draw(Game1.fadeToBlackRect, new Rectangle(0, 0, Game1.uiViewport.Width, Game1.uiViewport.Height), Color.Black * 0.68f);
        Rectangle modal = _confirmModalRect;
        DrawFilledRect(b, modal, new Color(18, 26, 46));
        DrawBorder(b, modal, AccentGold, 3);

        DrawSprite(b, ArcadeSpriteAtlas.IconHttpsLock, new Rectangle(modal.X + 18, modal.Y + 14, 32, 32));
        DrawFittedText(b, T("about.confirm_title"), new Rectangle(modal.X + 56, modal.Y + 16, modal.Width - 74, 28), AccentGold, center: false);
        DrawFittedText(b, _pendingUrlLabel ?? string.Empty, new Rectangle(modal.X + 20, modal.Y + 52, modal.Width - 40, 26), TextPrimary, center: false);

        // Render full allowlisted URL cleanly without clipping or overflow even at 720x520 (#9).
        DrawFittedUrlLines(b, _pendingUrl ?? string.Empty, new Rectangle(modal.X + 20, modal.Y + 84, modal.Width - 40, 56), CrtBorder);

        DrawFilledRect(b, _confirmOpenButton, new Color(46, 122, 86));
        DrawBorder(b, _confirmOpenButton, !_confirmCancelFocused ? AccentGold : CrtBorder * 0.7f, !_confirmCancelFocused ? 3 : 2);
        DrawFittedText(b, T("btn.open_link"), _confirmOpenButton, TextPrimary);

        DrawFilledRect(b, _confirmCancelButton, new Color(118, 48, 56));
        DrawBorder(b, _confirmCancelButton, _confirmCancelFocused ? AccentGold : CrtBorder * 0.7f, _confirmCancelFocused ? 3 : 2);
        DrawFittedText(b, T("btn.cancel"), _confirmCancelButton, TextPrimary);
    }

    private static void DrawFittedUrlLines(SpriteBatch b, string url, Rectangle area, Color color)
    {
        if (string.IsNullOrEmpty(url)) return;
        int qIdx = url.IndexOf('?');
        if (qIdx > 0 && qIdx + 1 < url.Length)
        {
            string line1 = url.Substring(0, qIdx);
            string line2 = url.Substring(qIdx);
            int halfH = area.Height / 2;
            DrawFittedText(b, line1, new Rectangle(area.X, area.Y, area.Width, halfH), color, center: false);
            DrawFittedText(b, line2, new Rectangle(area.X, area.Y + halfH, area.Width, halfH), color, center: false);
        }
        else
        {
            DrawFittedText(b, url, area, color, center: false);
        }
    }

    private void DrawUnitMiniBar(SpriteBatch b, Rectangle cell, int cur, int max, Color fill, bool hasShield)
    {
        Rectangle bar = new(cell.X + 2, cell.Bottom - 7, Math.Max(8, cell.Width - 4), 6);
        DrawFilledRect(b, bar, Color.Black * 0.8f);
        int fillW = max > 0 ? Math.Clamp((int)Math.Round((bar.Width - 2) * (cur / (double)max)), 0, bar.Width - 2) : 0;
        if (fillW > 0)
        {
            DrawFilledRect(b, new Rectangle(bar.X + 1, bar.Y + 1, fillW, bar.Height - 2), fill);
        }

        if (hasShield)
        {
            DrawBorder(b, bar, CrtBorder, 1);
        }
    }

    private void DrawPrimaryStatusBadge(SpriteBatch b, Rectangle cell, StatusBundle st)
    {
        Rectangle? badge = null;
        if (st.Frozen) badge = ArcadeSpriteAtlas.StatusFrozen;
        else if (st.Burn > 0) badge = ArcadeSpriteAtlas.StatusBurn;
        else if (st.Poison > 0) badge = ArcadeSpriteAtlas.StatusPoison;
        else if (st.Root > 0) badge = ArcadeSpriteAtlas.StatusRoot;
        else if (st.Vulnerable > 0) badge = ArcadeSpriteAtlas.StatusVulnerable;
        else if (st.Frost > 0) badge = ArcadeSpriteAtlas.StatusFrost;
        else if (st.PhoenixRebirth) badge = ArcadeSpriteAtlas.StatusPhoenix;

        if (badge.HasValue)
        {
            DrawSprite(b, badge.Value, new Rectangle(cell.Right - 16, cell.Y, 16, 16));
        }
    }

    private void DrawSprite(SpriteBatch b, Rectangle src, Rectangle dest, Color? tint = null)
    {
        if (_sheet != null && !_sheet.IsDisposed)
        {
            b.Draw(_sheet, dest, src, tint ?? Color.White);
        }
    }

    private static bool ContainsHero(IReadOnlyList<HeroId> list, HeroId id)
    {
        for (int i = 0; i < list.Count; i++)
        {
            if (list[i] == id) return true;
        }

        return false;
    }

    private static bool ContainsRune(IReadOnlyList<Rune> list, Rune target)
    {
        for (int i = 0; i < list.Count; i++)
        {
            if (list[i] == target) return true;
        }

        return false;
    }

    private string TranslateMoveReject(MoveRejectReason reason) => reason switch
    {
        MoveRejectReason.NotPlaying => T("err.move.not_playing"),
        MoveRejectReason.OutOfBounds => T("err.move.out_of_bounds"),
        MoveRejectReason.RuneNotAvailable => T("err.move.rune_unavailable"),
        MoveRejectReason.NoActionPoints => T("err.move.no_ap"),
        MoveRejectReason.WallBlocked => T("err.move.wall_blocked"),
        MoveRejectReason.RiftNeedsEnemy => T("err.move.rift_needs_enemy"),
        _ => T("err.move.invalid"),
    };

    private string TranslateExpeditionReason(ExpeditionReason reason) => reason switch
    {
        ExpeditionReason.HeroImmobilized => T("err.exp.immobilized"),
        ExpeditionReason.TileBlocked => T("err.exp.tile_blocked"),
        ExpeditionReason.InsufficientMove => T("err.exp.no_move"),
        ExpeditionReason.InsufficientEnergy => T("err.exp.no_energy"),
        ExpeditionReason.OutOfRange => T("err.exp.out_of_range"),
        ExpeditionReason.InvalidTarget => T("err.exp.invalid_target"),
        ExpeditionReason.UltNotReady => T("err.exp.ult_not_ready"),
        ExpeditionReason.InvalidNode => T("err.exp.invalid_node"),
        ExpeditionReason.SquadSizeInvalid => T("err.exp.squad_size"),
        _ => T("err.exp.invalid"),
    };

    private string GetRuneLabel(Rune rune) => T($"rune.{(int)rune}.name");
    private string GetRelicLabel(Relic relic) => T($"relic.{(int)relic}.name");
    private string GetRelicDesc(Relic relic) => T($"relic.{(int)relic}.desc");

    private string GetDirectionLabel(Direction dir) => dir switch
    {
        Direction.North => T("dir.north"),
        Direction.East => T("dir.east"),
        Direction.South => T("dir.south"),
        _ => T("dir.west"),
    };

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

    private static void DrawLine(SpriteBatch b, Point a, Point c, Color color, int thickness)
    {
        Vector2 edge = new(c.X - a.X, c.Y - a.Y);
        float angle = (float)Math.Atan2(edge.Y, edge.X);
        float length = edge.Length();
        b.Draw(Game1.staminaRect, new Rectangle(a.X, a.Y, (int)Math.Ceiling(length), thickness), null, color, angle, Vector2.Zero, SpriteEffects.None, 0f);
    }

    private static void DrawButton(SpriteBatch b, Rectangle rect, string label, Color bg, Color fg)
    {
        DrawFilledRect(b, rect, bg);
        DrawBorder(b, rect, CrtBorder * 0.7f, 2);
        DrawFittedText(b, label, rect, fg, center: true);
    }

    /// <summary>
    /// Draws CJK-safe text scaled neatly to fit within <paramref name="bounds"/> without clipping or overflow.
    /// </summary>
    private static void DrawFittedText(SpriteBatch b, string text, Rectangle bounds, Color color, bool center = true)
    {
        if (string.IsNullOrEmpty(text)) return;
        Vector2 size = Game1.smallFont.MeasureString(text);
        float maxW = Math.Max(12f, bounds.Width - 8f);
        float maxH = Math.Max(12f, bounds.Height - 4f);
        float scale = Math.Min(1f, Math.Min(maxW / Math.Max(1f, size.X), maxH / Math.Max(1f, size.Y)));
        float drawX = center ? bounds.X + (bounds.Width - size.X * scale) / 2f : bounds.X + 4f;
        float drawY = bounds.Y + (bounds.Height - size.Y * scale) / 2f;
        b.DrawString(Game1.smallFont, text, new Vector2(drawX, drawY), color, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
    }

    private static void DrawWrappedText(SpriteBatch b, string text, int x, int y, int maxWidth, Color color)
    {
        if (string.IsNullOrEmpty(text)) return;
        string wrapped = Game1.parseText(text, Game1.smallFont, Math.Max(40, maxWidth));
        b.DrawString(Game1.smallFont, wrapped, new Vector2(x, y), color);
    }
}
