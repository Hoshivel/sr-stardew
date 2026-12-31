using System;
using System.Collections.Generic;
using System.Linq;

namespace SrStardew.Core;

/// <summary>
/// Mode 1: Deterministic 5-Hero Tactical Expedition engine ("Starpath Breakthrough 1.0").
/// Features 3-of-5 SR Hero draft, 10-node branching Shattered Realms Tree constellation,
/// 6x6 tactical combat with High-Ground (+25%), 0..100% Hero Ultimates, full status suite
/// (Burn, Frost, 3-stack Freeze + Shatter, Poison, Root, Vulnerable, Phoenix Rebirth),
/// 24 upgradeable cards, 12 relics, Star Colossus Boss, and Stardew 4-Season + Daily Luck sync.
/// </summary>
public sealed class ExpeditionEngine
{
    public const int BoardSize = ArcadeBoard.Size;
    public const int BaseTurnEnergy = 3;
    public const int BaseHandDraw = 5;

    private static readonly (int Dx, int Dy)[] CardinalDirs =
    {
        (0, -1),
        (1, 0),
        (0, 1),
        (-1, 0),
    };

    private readonly Tile[,] _tiles = new Tile[BoardSize, BoardSize];
    private readonly List<HeroId> _selectedSquad = new() { HeroId.Baitang, HeroId.Chiyan, HeroId.Qingluo };
    private readonly List<ExpeditionHero> _heroes = new();
    private readonly List<ExpeditionEnemy> _enemies = new();
    private readonly List<CardInstance> _deck = new();
    private readonly List<CardInstance> _drawPile = new();
    private readonly List<CardInstance> _hand = new();
    private readonly List<CardInstance> _discardPile = new();
    private readonly Dictionary<Relic, int> _relics = new();
    private readonly HashSet<int> _clearedNodes = new();
    private readonly List<int> _availableNextNodes = new();
    private readonly List<CardId> _rewardCardChoices = new();
    private readonly List<Relic> _rewardRelicChoices = new();

    private Random _rng = new(1);
    private int _nextCardInstanceId = 1;
    private int _nextEnemyId = 1;
    private bool _firstCardPlayedThisTurn;

    public ExpeditionPhase Phase { get; private set; } = ExpeditionPhase.SquadSelect;
    public StardewSeason Season { get; private set; } = StardewSeason.Spring;
    public double DailyLuck { get; private set; }
    public int BaseSeed { get; private set; } = 1;
    public int EffectiveSeed { get; private set; } = 1;

    public int CurrentNodeId { get; private set; } = -1;
    public int TurnNumber { get; private set; }
    public int Energy { get; private set; }
    public int MaxEnergy { get; private set; } = BaseTurnEnergy;
    public int Score { get; private set; }
    public int StarTokensEarned { get; private set; }
    public int EnemiesDefeatedTotal { get; private set; }
    public int ReactionsTriggeredTotal { get; private set; }
    public int SelectedHeroIndex { get; set; }
    public Direction PushDirection { get; set; } = Direction.East;

    public IReadOnlyList<HeroId> SelectedSquad => _selectedSquad;
    public IReadOnlyList<ExpeditionHero> Heroes => _heroes;
    public IReadOnlyList<ExpeditionEnemy> Enemies => _enemies;
    public IReadOnlyList<CardInstance> Deck => _deck;
    public IReadOnlyList<CardInstance> Hand => _hand;
    public IReadOnlyList<CardInstance> DrawPile => _drawPile;
    public IReadOnlyList<CardInstance> DiscardPile => _discardPile;
    public IReadOnlyDictionary<Relic, int> Relics => _relics;
    public IReadOnlyCollection<int> ClearedNodes => _clearedNodes;
    public IReadOnlyList<int> AvailableNextNodes => _availableNextNodes;
    public IReadOnlyList<CardId> RewardCardChoices => _rewardCardChoices;
    public IReadOnlyList<Relic> RewardRelicChoices => _rewardRelicChoices;

    public int AliveHeroCount => _heroes.Count(h => h.IsAlive);
    public int AliveEnemyCount => _enemies.Count(e => e.IsAlive);
    public SeasonEffect ActiveSeasonEffect => StardewModifiers.GetSeasonEffect(Season);

    public ExpeditionEngine()
    {
        StartNewRun(1, 0.0, StardewSeason.Spring);
    }

    /// <summary>
    /// Initializes a fresh Expedition run in SquadSelect phase synced with Stardew's season and daily luck.
    /// </summary>
    public void StartNewRun(int baseSeed, double dailyLuck = 0.0, StardewSeason season = StardewSeason.Spring)
    {
        BaseSeed = baseSeed;
        DailyLuck = ArcadeBoard.ClampDailyLuck(dailyLuck);
        Season = Enum.IsDefined(typeof(StardewSeason), season) ? season : StardewSeason.Spring;
        EffectiveSeed = ArcadeBoard.ComputeEffectiveSeed(baseSeed, DailyLuck);
        _rng = new Random(EffectiveSeed);

        _heroes.Clear();
        _enemies.Clear();
        _deck.Clear();
        _drawPile.Clear();
        _hand.Clear();
        _discardPile.Clear();
        _relics.Clear();
        _clearedNodes.Clear();
        _availableNextNodes.Clear();
        _rewardCardChoices.Clear();
        _rewardRelicChoices.Clear();

        _nextCardInstanceId = 1;
        _nextEnemyId = 1;
        CurrentNodeId = -1;
        TurnNumber = 0;
        Energy = BaseTurnEnergy;
        MaxEnergy = BaseTurnEnergy;
        Score = 0;
        StarTokensEarned = 0;
        EnemiesDefeatedTotal = 0;
        ReactionsTriggeredTotal = 0;
        SelectedHeroIndex = 0;
        PushDirection = Direction.East;
        _firstCardPlayedThisTurn = false;
        Phase = ExpeditionPhase.SquadSelect;

        if (_selectedSquad.Count != ExpeditionCatalog.SquadSize)
        {
            _selectedSquad.Clear();
            _selectedSquad.Add(HeroId.Baitang);
            _selectedSquad.Add(HeroId.Chiyan);
            _selectedSquad.Add(HeroId.Qingluo);
        }
    }

    public bool ToggleHeroSelection(HeroId hero)
    {
        if (Phase != ExpeditionPhase.SquadSelect || !Enum.IsDefined(typeof(HeroId), hero))
        {
            return false;
        }

        int idx = _selectedSquad.IndexOf(hero);
        if (idx >= 0)
        {
            _selectedSquad.RemoveAt(idx);
            return true;
        }

        if (_selectedSquad.Count >= ExpeditionCatalog.SquadSize)
        {
            return false;
        }

        _selectedSquad.Add(hero);
        return true;
    }

    public bool SetSquad(HeroId h0, HeroId h1, HeroId h2)
    {
        if (Phase != ExpeditionPhase.SquadSelect)
        {
            return false;
        }

        if (!Enum.IsDefined(typeof(HeroId), h0)
            || !Enum.IsDefined(typeof(HeroId), h1)
            || !Enum.IsDefined(typeof(HeroId), h2))
        {
            return false;
        }

        if (h0 == h1 || h0 == h2 || h1 == h2)
        {
            return false;
        }

        _selectedSquad.Clear();
        _selectedSquad.Add(h0);
        _selectedSquad.Add(h1);
        _selectedSquad.Add(h2);
        return true;
    }

    /// <summary>
    /// Locks in the 3 chosen heroes, builds the starting deck, and opens Node 0 on the World Tree Constellation.
    /// </summary>
    public ExpeditionActionResult ConfirmSquad()
    {
        if (Phase != ExpeditionPhase.SquadSelect)
        {
            return Reject(ExpeditionReason.WrongPhase, "Not in squad selection phase.");
        }

        if (_selectedSquad.Count != ExpeditionCatalog.SquadSize)
        {
            return Reject(ExpeditionReason.SquadSizeInvalid, "Exactly 3 heroes must be selected.");
        }

        _heroes.Clear();
        _deck.Clear();
        _relics.Clear();

        for (int i = 0; i < _selectedSquad.Count; i++)
        {
            HeroProfile profile = ExpeditionCatalog.GetHero(_selectedSquad[i]);
            var hero = new ExpeditionHero
            {
                Id = profile.Id,
                MaxHp = profile.MaxHp,
                Hp = profile.MaxHp,
                MoveRange = profile.MoveRange,
                MoveRemaining = profile.MoveRange,
                UltCharge = 0,
            };
            hero.Status.PhoenixRebirth = profile.StartsWithPhoenixRebirth;
            _heroes.Add(hero);

            IReadOnlyList<CardId> starterCards = ExpeditionCatalog.GetStarterCardsForHero(profile.Id);
            for (int c = 0; c < starterCards.Count; c++)
            {
                AddCardToDeck(starterCards[c]);
            }
        }

        // Add universal starter tactics so Rift/Terrain play is available immediately.
        AddCardToDeck(CardId.TacticRiftPush);
        AddCardToDeck(CardId.TacticStoneBastion);
        AddCardToDeck(CardId.TacticStarSurge);

        // VeryLucky Stardew days begin with a Saloon Lucky Coin relic!
        if (ArcadeBoard.GetDailyLuckTier(DailyLuck) == DailyLuckTier.VeryLucky)
        {
            AddRelic(Relic.BonusShard);
        }

        _availableNextNodes.Clear();
        _availableNextNodes.Add(0);
        Phase = ExpeditionPhase.MapNavigation;
        return Accept("Squad confirmed.", 0, false, false, false, Array.Empty<Reaction>());
    }

    /// <summary>
    /// Enters a reachable node on the 10-node World Tree Constellation.
    /// </summary>
    public ExpeditionActionResult EnterNode(int nodeId)
    {
        if (Phase != ExpeditionPhase.MapNavigation)
        {
            return Reject(ExpeditionReason.WrongPhase, "Not in constellation navigation phase.");
        }

        if (!_availableNextNodes.Contains(nodeId))
        {
            return Reject(ExpeditionReason.InvalidNode, "Constellation node is not currently reachable.");
        }

        ConstellationNode node = ExpeditionCatalog.GetNode(nodeId);
        CurrentNodeId = nodeId;

        if (node.NodeType == ConstellationNodeType.RestUpgrade)
        {
            Phase = ExpeditionPhase.RestSite;
            return Accept("Entered World Tree sanctuary.", 0, false, false, false, Array.Empty<Reaction>());
        }

        if (node.NodeType == ConstellationNodeType.TreasureRelic)
        {
            PrepareRewards(includeRelic: true, includeCards: false);
            Score += ScaleScore(80);
            StarTokensEarned += 20;
            Phase = ExpeditionPhase.Reward;
            return Accept("Discovered Starlight Shrine.", 0, false, false, false, Array.Empty<Reaction>());
        }

        BeginCombatForNode(node);
        return Accept("Combat started.", 0, false, false, false, Array.Empty<Reaction>());
    }

    public Tile GetTile(int x, int y)
    {
        if (x < 0 || x >= BoardSize)
        {
            throw new ArgumentOutOfRangeException(nameof(x), x, "X coordinate out of bounds.");
        }

        if (y < 0 || y >= BoardSize)
        {
            throw new ArgumentOutOfRangeException(nameof(y), y, "Y coordinate out of bounds.");
        }

        return _tiles[x, y];
    }

    public ExpeditionHero? GetHeroAt(int x, int y)
    {
        for (int i = 0; i < _heroes.Count; i++)
        {
            ExpeditionHero h = _heroes[i];
            if (h.IsAlive && h.X == x && h.Y == y)
            {
                return h;
            }
        }

        return null;
    }

    public ExpeditionEnemy? GetEnemyAt(int x, int y)
    {
        for (int i = 0; i < _enemies.Count; i++)
        {
            ExpeditionEnemy e = _enemies[i];
            if (e.IsAlive && e.X == x && e.Y == y)
            {
                return e;
            }
        }

        return null;
    }

    public int GetRelicCount(Relic relic) =>
        _relics.TryGetValue(relic, out int count) ? count : 0;

    /// <summary>
    /// Computes effective High-Ground bonus percentage (+25% base, +35% in Fall, +15% extra per HighlandCompass).
    /// </summary>
    public int GetHighGroundBonusPercent()
    {
        return ActiveSeasonEffect.HighGroundBonusPercent + GetRelicCount(Relic.HighlandCompass) * 15;
    }

    public bool IsHighGroundAdvantage(int attackerX, int attackerY, int targetX, int targetY)
    {
        return ArcadeBoard.IsInBounds(attackerX, attackerY)
            && ArcadeBoard.IsInBounds(targetX, targetY)
            && _tiles[attackerX, attackerY] == Tile.HighGround
            && _tiles[targetX, targetY] != Tile.HighGround;
    }

    /// <summary>
    /// Manually moves a hero on the 6x6 tactical board within their remaining movement range.
    /// </summary>
    public ExpeditionActionResult MoveHero(int heroIndex, int targetX, int targetY)
    {
        if (Phase != ExpeditionPhase.Combat)
        {
            return Reject(ExpeditionReason.WrongPhase, "Can only move heroes during combat.");
        }

        if (heroIndex < 0 || heroIndex >= _heroes.Count)
        {
            return Reject(ExpeditionReason.InvalidHero, "Invalid hero index.");
        }

        ExpeditionHero hero = _heroes[heroIndex];
        if (!hero.IsAlive)
        {
            return Reject(ExpeditionReason.HeroDead, "Hero is defeated.");
        }

        if (hero.Status.Frozen || hero.Status.Root > 0 || hero.Status.Stunned)
        {
            return Reject(ExpeditionReason.HeroImmobilized, "Hero is immobilized.");
        }

        if (!ArcadeBoard.IsInBounds(targetX, targetY))
        {
            return Reject(ExpeditionReason.OutOfBounds, "Destination is out of bounds.");
        }

        int dist = Math.Abs(hero.X - targetX) + Math.Abs(hero.Y - targetY);
        if (dist == 0 || dist > hero.MoveRemaining)
        {
            return Reject(ExpeditionReason.InsufficientMove, "Not enough movement points.");
        }

        Tile tile = _tiles[targetX, targetY];
        if (tile == Tile.Wall || tile == Tile.Chasm || GetHeroAt(targetX, targetY) != null || GetEnemyAt(targetX, targetY) != null)
        {
            return Reject(ExpeditionReason.TileBlocked, "Destination tile is blocked.");
        }

        hero.X = targetX;
        hero.Y = targetY;
        hero.MoveRemaining -= dist;
        SelectedHeroIndex = heroIndex;

        // Stepping onto Fire applies 1 Burn unless shielded by PhoenixFeather.
        if ((tile == Tile.Fire || tile == Tile.BurningVine) && GetRelicCount(Relic.PhoenixFeather) == 0)
        {
            hero.Status.Burn += 1;
        }

        return Accept("Hero moved.", 0, false, false, false, Array.Empty<Reaction>());
    }

    /// <summary>
    /// Plays a card from the active hand using the selected hero (or the card's owner hero if alive).
    /// </summary>
    public ExpeditionActionResult PlayCard(int handIndex, int heroIndex, int targetX, int targetY)
    {
        if (Phase != ExpeditionPhase.Combat)
        {
            return Reject(ExpeditionReason.WrongPhase, "Cards can only be played during combat.");
        }

        if (handIndex < 0 || handIndex >= _hand.Count)
        {
            return Reject(ExpeditionReason.InvalidCard, "Invalid hand index.");
        }

        CardInstance instance = _hand[handIndex];
        CardDefinition def = instance.Definition;

        int actorIndex = ResolveActorIndex(def, heroIndex);
        if (actorIndex < 0 || actorIndex >= _heroes.Count)
        {
            return Reject(ExpeditionReason.InvalidHero, "No eligible alive hero for this card.");
        }

        ExpeditionHero actor = _heroes[actorIndex];
        if (!actor.IsAlive)
        {
            return Reject(ExpeditionReason.HeroDead, "Selected hero is defeated.");
        }

        if (actor.Status.Frozen || actor.Status.Stunned)
        {
            return Reject(ExpeditionReason.HeroImmobilized, "Selected hero cannot act.");
        }

        int cost = instance.EffectiveCost;
        if (Energy < cost)
        {
            return Reject(ExpeditionReason.InsufficientEnergy, "Insufficient energy.");
        }

        if (!ArcadeBoard.IsInBounds(targetX, targetY))
        {
            return Reject(ExpeditionReason.OutOfBounds, "Target is out of bounds.");
        }

        int dist = Math.Abs(actor.X - targetX) + Math.Abs(actor.Y - targetY);
        if (def.TargetType != CardTargetType.Self && dist > def.Range)
        {
            return Reject(ExpeditionReason.OutOfRange, "Target is out of card range.");
        }

        // Validate target type before spending energy or card.
        ExpeditionEnemy? targetEnemy = GetEnemyAt(targetX, targetY);
        ExpeditionHero? targetAlly = GetHeroAt(targetX, targetY);
        if (def.TargetType == CardTargetType.Enemy && targetEnemy == null)
        {
            return Reject(ExpeditionReason.InvalidTarget, "Card requires an enemy target.");
        }

        if (def.TargetType == CardTargetType.Ally && targetAlly == null)
        {
            return Reject(ExpeditionReason.InvalidTarget, "Card requires an ally target.");
        }

        if (instance.CardId == CardId.ShadowBlinkStep || instance.CardId == CardId.CinderPhoenixDive)
        {
            Tile dest = _tiles[targetX, targetY];
            if (dest == Tile.Wall || dest == Tile.Chasm || targetEnemy != null || targetAlly != null)
            {
                return Reject(ExpeditionReason.TileBlocked, "Leap destination must be an open passable tile.");
            }
        }

        if (instance.CardId == CardId.TacticStoneBastion)
        {
            Tile dest = _tiles[targetX, targetY];
            if (dest == Tile.Wall || dest == Tile.Chasm || targetEnemy != null || targetAlly != null)
            {
                return Reject(ExpeditionReason.TileBlocked, "Bastion tile must be unoccupied.");
            }
        }

        // Commit energy & move card to discard.
        Energy -= cost;
        _hand.RemoveAt(handIndex);
        _discardPile.Add(instance);
        SelectedHeroIndex = actorIndex;

        bool firstCardSpice = !_firstCardPlayedThisTurn && GetRelicCount(Relic.GusSpiceFlask) > 0;
        _firstCardPlayedThisTurn = true;

        int ultGain = (def.Owner.HasValue && def.Owner.Value == actor.Id ? 20 : 12)
            + ActiveSeasonEffect.UltGainBonusPercent
            + (firstCardSpice ? 15 : 0);
        actor.AddUlt(ultGain);

        var reactions = new List<Reaction>();
        bool highGroundHit = false;
        bool shatterHit = false;
        int totalDamage = ResolveCardEffect(instance, actor, targetX, targetY, firstCardSpice, reactions, ref highGroundHit, ref shatterHit);

        ReactionsTriggeredTotal += reactions.Count;
        Score += ScaleScore(totalDamage * 4 + reactions.Count * 25);

        CheckCombatEndAfterPlayerAction();
        return Accept("Card played.", totalDamage, highGroundHit, shatterHit, false, reactions);
    }

    /// <summary>
    /// Fires a hero's 100%-charged Ultimate ability for 0 Energy.
    /// </summary>
    public ExpeditionActionResult CastUltimate(int heroIndex, int targetX, int targetY)
    {
        if (Phase != ExpeditionPhase.Combat)
        {
            return Reject(ExpeditionReason.WrongPhase, "Ultimates can only be cast in combat.");
        }

        if (heroIndex < 0 || heroIndex >= _heroes.Count)
        {
            return Reject(ExpeditionReason.InvalidHero, "Invalid hero index.");
        }

        ExpeditionHero hero = _heroes[heroIndex];
        if (!hero.IsAlive)
        {
            return Reject(ExpeditionReason.HeroDead, "Hero is defeated.");
        }

        if (hero.Status.Frozen || hero.Status.Stunned)
        {
            return Reject(ExpeditionReason.HeroImmobilized, "Hero is immobilized and cannot cast Ultimate.");
        }

        if (!hero.IsUltReady)
        {
            return Reject(ExpeditionReason.UltNotReady, "Ultimate is not at 100%.");
        }

        if (!ArcadeBoard.IsInBounds(targetX, targetY))
        {
            return Reject(ExpeditionReason.OutOfBounds, "Target out of bounds.");
        }

        hero.UltCharge = 0;
        SelectedHeroIndex = heroIndex;
        var reactions = new List<Reaction>();
        bool highGround = false;
        bool shatter = false;
        int totalDamage = 0;

        switch (hero.Id)
        {
            case HeroId.Baitang: // Snowbloom: Cleanse + Heal all allies 5 + Frost +2 to all enemies!
                for (int i = 0; i < _heroes.Count; i++)
                {
                    if (_heroes[i].IsAlive)
                    {
                        _heroes[i].Status.CleanseNegativeStatuses();
                        _heroes[i].Hp = Math.Min(_heroes[i].MaxHp, _heroes[i].Hp + 5);
                    }
                }

                for (int i = 0; i < _enemies.Count; i++)
                {
                    ExpeditionEnemy e = _enemies[i];
                    if (!e.IsAlive) continue;
                    totalDamage += ApplyFrostHit(hero, e, 3, frostStacks: 2, isShatterSkill: true, ref highGround, ref shatter, reactions);
                }
                break;

            case HeroId.Chiyan: // Solar Flare: 3x3 Flame blast + Burn 3 + ignite Grass/Vines!
                for (int dy = -1; dy <= 1; dy++)
                {
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int nx = targetX + dx;
                        int ny = targetY + dy;
                        if (!ArcadeBoard.IsInBounds(nx, ny)) continue;
                        if (_tiles[nx, ny] == Tile.Grass || _tiles[nx, ny] == Tile.Vine)
                        {
                            totalDamage += TriggerCombatWildfire(hero, nx, ny, reactions);
                        }
                        else if (_tiles[nx, ny] == Tile.Floor)
                        {
                            _tiles[nx, ny] = Tile.Fire;
                        }

                        ExpeditionEnemy? e = GetEnemyAt(nx, ny);
                        if (e != null)
                        {
                            e.Status.Burn += 3;
                            totalDamage += DealHeroDamage(hero, e, 7 + ActiveSeasonEffect.FlameBonusDamage, CardElement.Flame, ignoreShield: false, ref highGround);
                        }
                    }
                }
                break;

            case HeroId.Shadow: // Umbral Convergence: Pierce 9 dmg + Vulnerable 2 to target & adjacent!
                ExpeditionEnemy? mainTarget = GetEnemyAt(targetX, targetY) ?? _enemies.FirstOrDefault(e => e.IsAlive);
                if (mainTarget != null)
                {
                    mainTarget.Status.Vulnerable += 2;
                    totalDamage += DealHeroDamage(hero, mainTarget, 9, CardElement.Shadow, ignoreShield: true, ref highGround);
                    for (int i = 0; i < _enemies.Count; i++)
                    {
                        ExpeditionEnemy other = _enemies[i];
                        if (other.IsAlive && other.Id != mainTarget.Id && Math.Abs(other.X - mainTarget.X) <= 1 && Math.Abs(other.Y - mainTarget.Y) <= 1)
                        {
                            other.Status.Vulnerable += 2;
                            totalDamage += DealHeroDamage(hero, other, 4, CardElement.Shadow, ignoreShield: true, ref highGround);
                        }
                    }
                }
                break;

            case HeroId.Qingluo: // Star-Devouring Briar: Root 2 + Poison 3 + Vine terrain to all enemies!
                for (int i = 0; i < _enemies.Count; i++)
                {
                    ExpeditionEnemy e = _enemies[i];
                    if (!e.IsAlive) continue;
                    if (_tiles[e.X, e.Y] == Tile.Floor || _tiles[e.X, e.Y] == Tile.Grass)
                    {
                        _tiles[e.X, e.Y] = Tile.Vine;
                    }

                    e.Status.Root += 2;
                    e.Status.Poison += 3 + ActiveSeasonEffect.VinePoisonBonusDamage;
                    totalDamage += DealHeroDamage(hero, e, 4, CardElement.Vine, ignoreShield: false, ref highGround);
                }
                break;

            case HeroId.Cinder: // Undying Phoenix Wings: All allies +5 Shield, re-arm Phoenix Rebirth, blast nearby foes!
                for (int i = 0; i < _heroes.Count; i++)
                {
                    if (_heroes[i].IsAlive)
                    {
                        _heroes[i].Status.Shield += 5;
                    }
                }

                hero.Status.PhoenixRebirth = true;
                for (int i = 0; i < _enemies.Count; i++)
                {
                    ExpeditionEnemy e = _enemies[i];
                    if (!e.IsAlive) continue;
                    if (Math.Abs(e.X - hero.X) + Math.Abs(e.Y - hero.Y) <= 3)
                    {
                        e.Status.Burn += 2;
                        totalDamage += DealHeroDamage(hero, e, 6 + ActiveSeasonEffect.FlameBonusDamage, CardElement.Flame, ignoreShield: false, ref highGround);
                    }
                }
                break;
        }

        ReactionsTriggeredTotal += reactions.Count;
        Score += ScaleScore(totalDamage * 5 + 40);
        CheckCombatEndAfterPlayerAction();
        return Accept("Ultimate unleashed.", totalDamage, highGround, shatter, false, reactions);
    }

    /// <summary>
    /// Ends the player's turn: resolves enemy DoTs (Burn/Poison), enemy actions, Phoenix Rebirth,
    /// status decay, and draws the next player hand.
    /// </summary>
    public ExpeditionActionResult EndTurn()
    {
        if (Phase != ExpeditionPhase.Combat)
        {
            return Reject(ExpeditionReason.WrongPhase, "Can only end turn during combat.");
        }

        bool phoenixTriggered = false;
        int enemyDotDamage = 0;

        // 1. Discard remaining hand, decay hero control statuses from the completed player turn,
        // and snapshot pre-existing Vulnerable stacks so enemy-inflicted statuses persist into the next turn.
        _discardPile.AddRange(_hand);
        _hand.Clear();

        var preStep3Vulnerable = new int[_heroes.Count];
        for (int i = 0; i < _heroes.Count; i++)
        {
            ExpeditionHero h = _heroes[i];
            preStep3Vulnerable[i] = h.Status.Vulnerable;
            if (!h.IsAlive) continue;
            h.Status.Frozen = false;
            h.Status.Stunned = false;
            h.Status.Root = Math.Max(0, h.Status.Root - 1);
        }

        // 2. Process enemy DoTs (Burn & Poison).
        for (int i = 0; i < _enemies.Count; i++)
        {
            ExpeditionEnemy e = _enemies[i];
            if (!e.IsAlive) continue;

            if (e.Status.Burn > 0)
            {
                int burnDmg = e.Status.Burn + ActiveSeasonEffect.FlameBonusDamage + GetRelicCount(Relic.WildfireBoost);
                enemyDotDamage += ApplyDirectEnemyDamage(e, burnDmg, ignoreShield: false);
                e.Status.Burn = Math.Max(0, e.Status.Burn - 1);
            }

            if (e.IsAlive && e.Status.Poison > 0)
            {
                int poisonDmg = e.Status.Poison + ActiveSeasonEffect.VinePoisonBonusDamage;
                enemyDotDamage += ApplyDirectEnemyDamage(e, poisonDmg, ignoreShield: true);
                e.Status.Poison = Math.Max(0, e.Status.Poison - 1);
            }
        }

        if (CheckCombatEndAfterPlayerAction())
        {
            return Accept("Enemies fell to status effects.", enemyDotDamage, false, false, false, Array.Empty<Reaction>());
        }

        // 3. Enemy actions (Bosses resist freeze/stun turn-skip while taking a chill attack penalty and staying Shatter-primed).
        for (int i = 0; i < _enemies.Count; i++)
        {
            ExpeditionEnemy e = _enemies[i];
            if (!e.IsAlive) continue;

            if (e.IsBoss)
            {
                e.Status.Stunned = false;
            }
            else if (e.Status.Frozen || e.Status.Stunned)
            {
                e.Status.Frozen = false;
                e.Status.Stunned = false;
                e.Status.Root = Math.Max(0, e.Status.Root - 1);
                e.Status.Vulnerable = Math.Max(0, e.Status.Vulnerable - 1);
                continue;
            }

            ExecuteEnemyTurn(e, ref phoenixTriggered);

            e.Status.Root = Math.Max(0, e.Status.Root - 1);
            e.Status.Vulnerable = Math.Max(0, e.Status.Vulnerable - 1);

            if (AliveHeroCount == 0)
            {
                Phase = ExpeditionPhase.Defeat;
                return Accept("Squad defeated.", enemyDotDamage, false, false, phoenixTriggered, Array.Empty<Reaction>());
            }

            if (CheckCombatEndAfterPlayerAction())
            {
                return Accept("Enemies fell during counter-phase.", enemyDotDamage, false, false, phoenixTriggered, Array.Empty<Reaction>());
            }
        }

        // 4. Hero end-of-turn DoT ticks & refresh for next turn (preserve newly inflicted Root/Frozen/Stunned/Vulnerable).
        for (int i = 0; i < _heroes.Count; i++)
        {
            ExpeditionHero h = _heroes[i];
            if (!h.IsAlive) continue;

            if (h.Status.Burn > 0 && GetRelicCount(Relic.PhoenixFeather) == 0)
            {
                ApplyHeroDamage(h, h.Status.Burn, ignoreShield: false, ref phoenixTriggered);
                h.Status.Burn = Math.Max(0, h.Status.Burn - 1);
            }

            if (h.IsAlive && h.Status.Poison > 0)
            {
                ApplyHeroDamage(h, h.Status.Poison, ignoreShield: true, ref phoenixTriggered);
                h.Status.Poison = Math.Max(0, h.Status.Poison - 1);
            }

            if (!h.IsAlive) continue;

            if (preStep3Vulnerable[i] > 0)
            {
                h.Status.Vulnerable = Math.Max(0, h.Status.Vulnerable - 1);
            }

            h.Status.Shield = 0;
            h.MoveRemaining = h.MoveRange + GetRelicCount(Relic.ShadowVeilCloak);
        }

        if (AliveHeroCount == 0)
        {
            Phase = ExpeditionPhase.Defeat;
            return Accept("Squad fell to statuses.", enemyDotDamage, false, false, phoenixTriggered, Array.Empty<Reaction>());
        }

        if (CheckCombatEndAfterPlayerAction())
        {
            return Accept("Enemies fell during end-of-turn resolution.", enemyDotDamage, false, false, phoenixTriggered, Array.Empty<Reaction>());
        }

        // 5. Start next player turn and auto-select an alive hero if current selection fell.
        TurnNumber++;
        MaxEnergy = BaseTurnEnergy + GetRelicCount(Relic.SwiftAction);
        Energy = MaxEnergy;
        _firstCardPlayedThisTurn = false;
        if (SelectedHeroIndex < 0 || SelectedHeroIndex >= _heroes.Count || !_heroes[SelectedHeroIndex].IsAlive)
        {
            int firstAlive = _heroes.FindIndex(h => h.IsAlive);
            if (firstAlive >= 0)
            {
                SelectedHeroIndex = firstAlive;
            }
        }

        DrawCards(BaseHandDraw);

        return Accept("Next turn started.", enemyDotDamage, false, false, phoenixTriggered, Array.Empty<Reaction>());
    }

    public bool ClaimCardReward(int choiceIndex)
    {
        if (Phase != ExpeditionPhase.Reward)
        {
            return false;
        }

        if (choiceIndex < 0 || choiceIndex >= _rewardCardChoices.Count)
        {
            return false;
        }

        AddCardToDeck(_rewardCardChoices[choiceIndex]);
        _rewardCardChoices.Clear();

        if (_rewardRelicChoices.Count == 0)
        {
            CompleteCurrentNodeAndAdvanceMap();
        }

        return true;
    }

    public bool ClaimRelicReward(int choiceIndex)
    {
        if (Phase != ExpeditionPhase.Reward)
        {
            return false;
        }

        if (choiceIndex < 0 || choiceIndex >= _rewardRelicChoices.Count)
        {
            return false;
        }

        AddRelic(_rewardRelicChoices[choiceIndex]);
        _rewardRelicChoices.Clear();

        if (_rewardCardChoices.Count == 0)
        {
            CompleteCurrentNodeAndAdvanceMap();
        }

        return true;
    }

    public bool SkipRewards()
    {
        if (Phase != ExpeditionPhase.Reward)
        {
            return false;
        }

        _rewardCardChoices.Clear();
        _rewardRelicChoices.Clear();
        CompleteCurrentNodeAndAdvanceMap();
        return true;
    }

    /// <summary>
    /// Rest site option 1: Heal all alive heroes (40% at Node 3, 50% at Node 8).
    /// </summary>
    public bool RestHealSquad()
    {
        if (Phase != ExpeditionPhase.RestSite)
        {
            return false;
        }

        double pct = CurrentNodeId >= 8 ? 0.50 : 0.40;
        for (int i = 0; i < _heroes.Count; i++)
        {
            ExpeditionHero h = _heroes[i];
            if (!h.IsAlive)
            {
                // Revive fallen hero with 30% HP at World Tree sanctuary.
                h.Hp = Math.Max(1, (int)Math.Ceiling(h.MaxHp * 0.30));
            }
            else
            {
                int heal = Math.Max(1, (int)Math.Ceiling(h.MaxHp * pct));
                h.Hp = Math.Min(h.MaxHp, h.Hp + heal);
            }
        }

        CompleteCurrentNodeAndAdvanceMap();
        return true;
    }

    /// <summary>
    /// Rest site option 2: Permanently upgrade a card in the deck to its '+' version.
    /// </summary>
    public bool RestUpgradeCard(int deckIndex)
    {
        if (Phase != ExpeditionPhase.RestSite)
        {
            return false;
        }

        if (deckIndex < 0 || deckIndex >= _deck.Count || _deck[deckIndex].Upgraded)
        {
            return false;
        }

        _deck[deckIndex].Upgraded = true;
        Score += ScaleScore(35);
        CompleteCurrentNodeAndAdvanceMap();
        return true;
    }

    private void AddCardToDeck(CardId cardId)
    {
        _deck.Add(new CardInstance
        {
            InstanceId = _nextCardInstanceId++,
            CardId = cardId,
            Upgraded = false,
        });
    }

    private void AddRelic(Relic relic)
    {
        _relics[relic] = GetRelicCount(relic) + 1;
        if (relic == Relic.LuckyStar) // Stardrop Charm: +4 Max HP & heal +4 to all heroes!
        {
            for (int i = 0; i < _heroes.Count; i++)
            {
                _heroes[i].MaxHp += 4;
                if (_heroes[i].IsAlive)
                {
                    _heroes[i].Hp = Math.Min(_heroes[i].MaxHp, _heroes[i].Hp + 4);
                }
            }
        }
        else if (relic == Relic.SwiftAction)
        {
            MaxEnergy = BaseTurnEnergy + GetRelicCount(Relic.SwiftAction);
        }
    }

    private void BeginCombatForNode(ConstellationNode node)
    {
        for (int y = 0; y < BoardSize; y++)
        {
            for (int x = 0; x < BoardSize; x++)
            {
                _tiles[x, y] = Tile.Floor;
            }
        }

        _enemies.Clear();
        _nextEnemyId = 1;

        // Deterministic handcrafted tactical terrain per constellation layer.
        SetupNodeTerrain(node);

        // Place heroes along left flank (column 0..1).
        (int X, int Y)[] heroSpawns = { (0, 1), (0, 3), (1, 2) };
        for (int i = 0; i < _heroes.Count; i++)
        {
            ExpeditionHero h = _heroes[i];
            HeroProfile profile = ExpeditionCatalog.GetHero(h.Id);
            h.Status.ClearCombatTemporary(keepPhoenix: false);
            h.Status.PhoenixRebirth = profile.StartsWithPhoenixRebirth;
            h.PhoenixTriggeredThisCombat = false;
            h.BonusAttackDamage = 0;

            if (h.IsAlive)
            {
                h.X = heroSpawns[i].X;
                h.Y = heroSpawns[i].Y;
                h.MoveRemaining = h.MoveRange + GetRelicCount(Relic.ShadowVeilCloak);
                if (ActiveSeasonEffect.BattleStartHeal > 0)
                {
                    h.Hp = Math.Min(h.MaxHp, h.Hp + ActiveSeasonEffect.BattleStartHeal);
                }

                if (GetRelicCount(Relic.ThornguardBrooch) > 0)
                {
                    h.Status.Shield += 4 * GetRelicCount(Relic.ThornguardBrooch);
                }

                if (GetRelicCount(Relic.PhoenixFeather) > 0)
                {
                    h.AddUlt(20 * GetRelicCount(Relic.PhoenixFeather));
                }
            }
        }

        SpawnNodeEnemies(node);

        // Shuffle deck deterministically using Fisher-Yates (net6.0 safe).
        _drawPile.Clear();
        _hand.Clear();
        _discardPile.Clear();
        for (int i = 0; i < _deck.Count; i++)
        {
            _drawPile.Add(_deck[i]);
        }

        ShuffleList(_drawPile);

        TurnNumber = 1;
        MaxEnergy = BaseTurnEnergy + GetRelicCount(Relic.SwiftAction);
        Energy = MaxEnergy;
        _firstCardPlayedThisTurn = false;
        SelectedHeroIndex = _heroes.FindIndex(h => h.IsAlive);
        if (SelectedHeroIndex < 0)
        {
            SelectedHeroIndex = 0;
        }

        int openingDraw = BaseHandDraw + GetRelicCount(Relic.BonusShard);
        DrawCards(openingDraw);
        Phase = ExpeditionPhase.Combat;
    }

    private void SetupNodeTerrain(ConstellationNode node)
    {
        // High-Ground platforms reward tactical positioning.
        _tiles[1, 1] = Tile.HighGround;
        _tiles[2, 4] = Tile.HighGround;

        if (node.NodeType == ConstellationNodeType.Boss)
        {
            _tiles[1, 2] = Tile.HighGround;
            _tiles[2, 1] = Tile.Grass;
            _tiles[3, 1] = Tile.Grass;
            _tiles[2, 4] = Season == StardewSeason.Winter ? Tile.Ice : Tile.Water;
            _tiles[3, 4] = Season == StardewSeason.Winter ? Tile.Ice : Tile.Water;
            _tiles[5, 0] = Tile.Chasm;
            _tiles[5, 5] = Tile.Chasm;
            return;
        }

        switch (node.Id % 3)
        {
            case 0:
                _tiles[2, 2] = Tile.Grass;
                _tiles[3, 2] = Tile.Grass;
                _tiles[3, 3] = Tile.Grass;
                _tiles[3, 1] = Tile.Wall;
                _tiles[5, 3] = Tile.Chasm;
                break;
            case 1:
                _tiles[2, 1] = Tile.Vine;
                _tiles[3, 2] = Tile.Grass;
                _tiles[2, 3] = Season == StardewSeason.Winter ? Tile.Ice : Tile.Water;
                _tiles[3, 3] = Season == StardewSeason.Winter ? Tile.Ice : Tile.Water;
                _tiles[5, 2] = Tile.Chasm;
                break;
            default:
                _tiles[2, 2] = Season == StardewSeason.Winter ? Tile.Ice : Tile.Water;
                _tiles[3, 2] = Season == StardewSeason.Winter ? Tile.Ice : Tile.Water;
                _tiles[4, 2] = Tile.HighGround;
                _tiles[3, 4] = Tile.Wall;
                _tiles[5, 1] = Tile.Chasm;
                break;
        }

        if (Season == StardewSeason.Spring)
        {
            if (_tiles[1, 4] == Tile.Floor) _tiles[1, 4] = Tile.Grass;
        }
        else if (Season == StardewSeason.Fall)
        {
            if (_tiles[1, 3] == Tile.Floor) _tiles[1, 3] = Tile.HighGround;
        }
    }

    private void SpawnNodeEnemies(ConstellationNode node)
    {
        if (node.NodeType == ConstellationNodeType.Boss)
        {
            AddCombatEnemy(EnemyArchetype.StarColossus, 4, 2, hp: 46, atk: 6, move: 1, isBoss: true, EnemyIntentType.ColossusNova);
            AddCombatEnemy(EnemyArchetype.FrostSlime, 4, 1, hp: 14, atk: 4, move: 2, isBoss: false, EnemyIntentType.Chill);
            AddCombatEnemy(EnemyArchetype.MagmaSprite, 4, 4, hp: 14, atk: 4, move: 2, isBoss: false, EnemyIntentType.EmberBlast);
            return;
        }

        int scale = node.Layer;
        if (node.NodeType == ConstellationNodeType.Elite)
        {
            if (node.Id == 4)
            {
                AddCombatEnemy(EnemyArchetype.ShadowBrute, 4, 2, hp: 20 + scale * 3, atk: 5 + scale / 2, move: 2, isBoss: false, EnemyIntentType.Strike);
                AddCombatEnemy(EnemyArchetype.MagmaSprite, 4, 4, hp: 15 + scale * 2, atk: 4 + scale / 2, move: 2, isBoss: false, EnemyIntentType.EmberBlast);
            }
            else
            {
                AddCombatEnemy(EnemyArchetype.VoidSerpent, 4, 1, hp: 22 + scale * 3, atk: 6 + scale / 2, move: 3, isBoss: false, EnemyIntentType.VoidDive);
                AddCombatEnemy(EnemyArchetype.FrostSlime, 4, 3, hp: 16 + scale * 2, atk: 4 + scale / 2, move: 2, isBoss: false, EnemyIntentType.Chill);
            }
            return;
        }

        // Standard Battle nodes (0, 1, 2, 6).
        switch (node.Id)
        {
            case 0:
                AddCombatEnemy(EnemyArchetype.ShadowBrute, 4, 2, hp: 12, atk: 4, move: 2, isBoss: false, EnemyIntentType.Strike);
                AddCombatEnemy(EnemyArchetype.BriarCrow, 4, 4, hp: 10, atk: 3, move: 2, isBoss: false, EnemyIntentType.VenomSnare);
                break;
            case 1:
                AddCombatEnemy(EnemyArchetype.BriarCrow, 4, 1, hp: 13, atk: 4, move: 2, isBoss: false, EnemyIntentType.VenomSnare);
                AddCombatEnemy(EnemyArchetype.ShadowBrute, 4, 3, hp: 15, atk: 4, move: 2, isBoss: false, EnemyIntentType.Strike);
                break;
            case 2:
                AddCombatEnemy(EnemyArchetype.FrostSlime, 4, 2, hp: 13, atk: 4, move: 2, isBoss: false, EnemyIntentType.Chill);
                AddCombatEnemy(EnemyArchetype.MagmaSprite, 4, 4, hp: 12, atk: 4, move: 2, isBoss: false, EnemyIntentType.EmberBlast);
                break;
            default:
                AddCombatEnemy(EnemyArchetype.ShadowBrute, 4, 1, hp: 18, atk: 5, move: 2, isBoss: false, EnemyIntentType.Strike);
                AddCombatEnemy(EnemyArchetype.BriarCrow, 4, 3, hp: 15, atk: 4, move: 2, isBoss: false, EnemyIntentType.VenomSnare);
                AddCombatEnemy(EnemyArchetype.FrostSlime, 5, 2, hp: 14, atk: 4, move: 2, isBoss: false, EnemyIntentType.Chill);
                break;
        }
    }

    private void AddCombatEnemy(
        EnemyArchetype arch,
        int x,
        int y,
        int hp,
        int atk,
        int move,
        bool isBoss,
        EnemyIntentType intent)
    {
        _enemies.Add(new ExpeditionEnemy
        {
            Id = _nextEnemyId++,
            Archetype = arch,
            NameKey = $"enemy.{(int)arch}.name",
            X = x,
            Y = y,
            Hp = hp,
            MaxHp = hp,
            AttackPower = atk,
            MoveRange = move,
            IsBoss = isBoss,
            BossPhase = 1,
            NextIntent = intent,
        });
    }

    private int ResolveActorIndex(CardDefinition def, int requestedIndex)
    {
        if (def.Owner.HasValue)
        {
            for (int i = 0; i < _heroes.Count; i++)
            {
                if (_heroes[i].Id == def.Owner.Value && _heroes[i].IsAlive)
                {
                    return i;
                }
            }
        }

        if (requestedIndex >= 0 && requestedIndex < _heroes.Count && _heroes[requestedIndex].IsAlive)
        {
            return requestedIndex;
        }

        return _heroes.FindIndex(h => h.IsAlive);
    }

    private int ResolveCardEffect(
        CardInstance card,
        ExpeditionHero actor,
        int tx,
        int ty,
        bool firstCardSpice,
        List<Reaction> reactions,
        ref bool highGroundHit,
        ref bool shatterHit)
    {
        int power = card.EffectivePower + (firstCardSpice ? 1 : 0);
        int dealt = 0;
        ExpeditionEnemy? targetEnemy = GetEnemyAt(tx, ty);
        ExpeditionHero? targetAlly = GetHeroAt(tx, ty);

        switch (card.CardId)
        {
            case CardId.BaitangIceLance:
                if (targetEnemy != null)
                {
                    int stacks = card.Upgraded ? 3 : 2;
                    dealt += ApplyFrostHit(actor, targetEnemy, power, stacks, isShatterSkill: false, ref highGroundHit, ref shatterHit, reactions);
                }
                break;

            case CardId.BaitangFrostRing:
                for (int dy = -1; dy <= 1; dy++)
                {
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int nx = tx + dx;
                        int ny = ty + dy;
                        if (!ArcadeBoard.IsInBounds(nx, ny)) continue;
                        if (_tiles[nx, ny] == Tile.Water) _tiles[nx, ny] = Tile.Ice;
                        ExpeditionEnemy? e = GetEnemyAt(nx, ny);
                        if (e != null)
                        {
                            dealt += ApplyFrostHit(actor, e, power, 2, isShatterSkill: false, ref highGroundHit, ref shatterHit, reactions);
                        }
                    }
                }
                break;

            case CardId.BaitangSnowVeil:
                if (targetAlly != null)
                {
                    targetAlly.Status.Shield += power;
                    targetAlly.Status.CleanseNegativeStatuses();
                }
                break;

            case CardId.BaitangShatterSpike:
                if (targetEnemy != null)
                {
                    int shatterBonus = card.Upgraded ? 9 : 6;
                    if (targetEnemy.Status.Frozen)
                    {
                        targetEnemy.Status.Frozen = false;
                        targetEnemy.Status.Frost = 0;
                        shatterHit = true;
                        reactions.Add(Reaction.FrostFreezeShatter);
                        int total = power + shatterBonus + GetRelicCount(Relic.PermafrostShatter) * 3 + GetRelicCount(Relic.PrismaticShard) * 3;
                        dealt += DealHeroDamage(actor, targetEnemy, total, CardElement.Frost, ignoreShield: false, ref highGroundHit);
                    }
                    else
                    {
                        dealt += ApplyFrostHit(actor, targetEnemy, power, 2, isShatterSkill: false, ref highGroundHit, ref shatterHit, reactions);
                    }
                }
                break;

            case CardId.ChiyanBlazeSlash:
                if (targetEnemy != null)
                {
                    int burnBonus = targetEnemy.Status.Burn > 0 ? 1 : 0;
                    targetEnemy.Status.Burn += card.Upgraded ? 3 : 2;
                    dealt += DealHeroDamage(actor, targetEnemy, power + burnBonus, CardElement.Flame, ignoreShield: false, ref highGroundHit);
                }
                break;

            case CardId.ChiyanEmberArc:
                if (_tiles[tx, ty] == Tile.Grass || _tiles[tx, ty] == Tile.Vine)
                {
                    dealt += TriggerCombatWildfire(actor, tx, ty, reactions);
                }
                else if (_tiles[tx, ty] == Tile.Water || _tiles[tx, ty] == Tile.Ice)
                {
                    dealt += TriggerCombatSteam(actor, tx, ty, power, reactions);
                }
                else if (_tiles[tx, ty] == Tile.Floor)
                {
                    _tiles[tx, ty] = Tile.Fire;
                }

                if (targetEnemy != null)
                {
                    targetEnemy.Status.Burn += card.Upgraded ? 2 : 1;
                    dealt += DealHeroDamage(actor, targetEnemy, power, CardElement.Flame, ignoreShield: false, ref highGroundHit);
                }
                break;

            case CardId.ChiyanCinderNova:
                for (int dy = -1; dy <= 1; dy++)
                {
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int nx = tx + dx;
                        int ny = ty + dy;
                        if (!ArcadeBoard.IsInBounds(nx, ny)) continue;
                        if (_tiles[nx, ny] == Tile.Vine || _tiles[nx, ny] == Tile.Grass)
                        {
                            dealt += TriggerCombatWildfire(actor, nx, ny, reactions);
                        }
                        ExpeditionEnemy? e = GetEnemyAt(nx, ny);
                        if (e != null)
                        {
                            e.Status.Burn += 2;
                            dealt += DealHeroDamage(actor, e, power, CardElement.Flame, ignoreShield: false, ref highGroundHit);
                        }
                    }
                }
                break;

            case CardId.ChiyanSunforgedGuard:
                actor.Status.Shield += power;
                actor.AddUlt(card.Upgraded ? 30 : 20);
                break;

            case CardId.ShadowPhantomCut:
                if (targetEnemy != null)
                {
                    int bonus = targetEnemy.Status.Vulnerable > 0 ? 2 : 0;
                    targetEnemy.Status.Vulnerable += card.Upgraded ? 2 : 1;
                    dealt += DealHeroDamage(actor, targetEnemy, power + bonus, CardElement.Shadow, ignoreShield: false, ref highGroundHit);
                }
                break;

            case CardId.ShadowBlinkStep:
                actor.X = tx;
                actor.Y = ty;
                actor.BonusAttackDamage += power;
                actor.AddUlt(card.Upgraded ? 25 : 15);
                break;

            case CardId.ShadowErosionMark:
                _tiles[tx, ty] = Tile.ShadowZone;
                if (targetEnemy != null)
                {
                    targetEnemy.Status.Vulnerable += card.Upgraded ? 3 : 2;
                    dealt += DealHeroDamage(actor, targetEnemy, power, CardElement.Shadow, ignoreShield: false, ref highGroundHit);
                }
                break;

            case CardId.ShadowReapExecute:
                if (targetEnemy != null)
                {
                    bool executeCond = targetEnemy.Status.Vulnerable > 0 || targetEnemy.Hp * 2 <= targetEnemy.MaxHp;
                    int extra = executeCond ? (card.Upgraded ? 6 : 4) : 0;
                    dealt += DealHeroDamage(actor, targetEnemy, power + extra, CardElement.Shadow, ignoreShield: true, ref highGroundHit);
                }
                break;

            case CardId.QingluoBriarShot:
                if (targetEnemy != null)
                {
                    targetEnemy.Status.Poison += card.Upgraded ? 3 : 2;
                    dealt += DealHeroDamage(actor, targetEnemy, power, CardElement.Vine, ignoreShield: false, ref highGroundHit);
                }
                break;

            case CardId.QingluoTangleSnare:
                if (_tiles[tx, ty] == Tile.Floor || _tiles[tx, ty] == Tile.Grass)
                {
                    _tiles[tx, ty] = Tile.Vine;
                }

                for (int d = 0; d < CardinalDirs.Length; d++)
                {
                    int nx = tx + CardinalDirs[d].Dx;
                    int ny = ty + CardinalDirs[d].Dy;
                    if (ArcadeBoard.IsInBounds(nx, ny) && (_tiles[nx, ny] == Tile.Floor || _tiles[nx, ny] == Tile.Grass))
                    {
                        _tiles[nx, ny] = Tile.Vine;
                    }
                }

                if (targetEnemy != null)
                {
                    targetEnemy.Status.Root += 2;
                    targetEnemy.Status.Poison += 1;
                    dealt += DealHeroDamage(actor, targetEnemy, power, CardElement.Vine, ignoreShield: false, ref highGroundHit);
                }
                break;

            case CardId.QingluoVenomBurst:
                if (targetEnemy != null)
                {
                    int mult = card.Upgraded ? 3 : 2;
                    int poisonPop = targetEnemy.Status.Poison * mult;
                    dealt += DealHeroDamage(actor, targetEnemy, power + poisonPop, CardElement.Vine, ignoreShield: true, ref highGroundHit);
                }
                break;

            case CardId.QingluoHighlandAim:
                actor.MoveRemaining += 2;
                actor.BonusAttackDamage += power;
                break;

            case CardId.CinderAshLance:
                actor.Status.Shield += card.Upgraded ? 4 : 2;
                if (targetEnemy != null)
                {
                    targetEnemy.Status.Burn += 2;
                    dealt += DealHeroDamage(actor, targetEnemy, power, CardElement.Flame, ignoreShield: false, ref highGroundHit);
                }
                break;

            case CardId.CinderPyreBulwark:
                if (targetAlly != null)
                {
                    targetAlly.Status.Shield += power;
                    for (int i = 0; i < _enemies.Count; i++)
                    {
                        ExpeditionEnemy e = _enemies[i];
                        if (e.IsAlive && Math.Abs(e.X - targetAlly.X) + Math.Abs(e.Y - targetAlly.Y) <= 1)
                        {
                            e.Status.Burn += 1;
                        }
                    }
                }
                break;

            case CardId.CinderPhoenixDive:
                actor.X = tx;
                actor.Y = ty;
                for (int i = 0; i < _enemies.Count; i++)
                {
                    ExpeditionEnemy e = _enemies[i];
                    if (e.IsAlive && Math.Abs(e.X - tx) <= 1 && Math.Abs(e.Y - ty) <= 1)
                    {
                        e.Status.Burn += 2;
                        dealt += DealHeroDamage(actor, e, power, CardElement.Flame, ignoreShield: false, ref highGroundHit);
                    }
                }
                break;

            case CardId.CinderKindleSoul:
                actor.Hp = Math.Min(actor.MaxHp, actor.Hp + power);
                actor.AddUlt(card.Upgraded ? 45 : 30);
                if (card.Upgraded)
                {
                    actor.Status.PhoenixRebirth = true;
                }
                break;

            case CardId.TacticRiftPush:
                if (targetEnemy != null)
                {
                    int pushDist = (card.Upgraded ? 3 : 2) + GetRelicCount(Relic.DeepKnockback);
                    dealt += ResolveCombatRiftPush(actor, targetEnemy, PushDirection, pushDist, power, reactions, ref highGroundHit);
                }
                break;

            case CardId.TacticStoneBastion:
                _tiles[tx, ty] = card.Upgraded ? Tile.HighGround : Tile.Wall;
                actor.Status.Shield += power;
                break;

            case CardId.TacticStarSurge:
                Energy += 1;
                actor.AddUlt(15);
                DrawCards(power);
                break;

            case CardId.TacticTidalWave:
                if (_tiles[tx, ty] == Tile.Fire || _tiles[tx, ty] == Tile.BurningVine)
                {
                    dealt += TriggerCombatSteam(actor, tx, ty, power + 2, reactions);
                }
                else if (_tiles[tx, ty] == Tile.Floor)
                {
                    _tiles[tx, ty] = Tile.Water;
                }

                if (targetEnemy != null)
                {
                    targetEnemy.Status.Burn = 0;
                    dealt += DealHeroDamage(actor, targetEnemy, power, CardElement.Frost, ignoreShield: false, ref highGroundHit);
                }
                break;
        }

        return dealt;
    }

    private int ApplyFrostHit(
        ExpeditionHero actor,
        ExpeditionEnemy enemy,
        int basePower,
        int frostStacks,
        bool isShatterSkill,
        ref bool highGroundHit,
        ref bool shatterHit,
        List<Reaction> reactions)
    {
        int dealt = 0;
        if (enemy.Status.Frozen && isShatterSkill)
        {
            enemy.Status.Frozen = false;
            enemy.Status.Frost = 0;
            shatterHit = true;
            reactions.Add(Reaction.FrostFreezeShatter);
            int shatterTotal = basePower + 6 + GetRelicCount(Relic.PermafrostShatter) * 3 + GetRelicCount(Relic.PrismaticShard) * 3;
            return DealHeroDamage(actor, enemy, shatterTotal, CardElement.Frost, ignoreShield: false, ref highGroundHit);
        }

        dealt += DealHeroDamage(actor, enemy, basePower, CardElement.Frost, ignoreShield: false, ref highGroundHit);
        if (enemy.IsAlive)
        {
            enemy.Status.AddFrost(frostStacks);
        }

        return dealt;
    }

    private int DealHeroDamage(
        ExpeditionHero actor,
        ExpeditionEnemy target,
        int baseDamage,
        CardElement element,
        bool ignoreShield,
        ref bool highGroundHit)
    {
        if (!target.IsAlive || baseDamage <= 0)
        {
            return 0;
        }

        int dmg = baseDamage + actor.BonusAttackDamage;
        actor.BonusAttackDamage = 0;

        // Seasonal elemental bonuses.
        if (element == CardElement.Flame)
        {
            dmg += ActiveSeasonEffect.FlameBonusDamage + GetRelicCount(Relic.WildfireBoost) * 2;
        }
        else if (element == CardElement.Frost)
        {
            dmg += ActiveSeasonEffect.FrostBonusDamage;
        }
        else if (element == CardElement.Vine)
        {
            dmg += ActiveSeasonEffect.VinePoisonBonusDamage + GetRelicCount(Relic.ThornguardBrooch);
        }

        // High-Ground +25% bonus (+35% in Fall, +15% extra with HighlandCompass).
        if (IsHighGroundAdvantage(actor.X, actor.Y, target.X, target.Y))
        {
            highGroundHit = true;
            dmg = StardewModifiers.ApplyPercentBonus(dmg, GetHighGroundBonusPercent());
        }

        // ShadowZone amplifies damage by +25% against enemies inside the dark field (and deepens Shadow erosion).
        if (_tiles[target.X, target.Y] == Tile.ShadowZone)
        {
            dmg = StardewModifiers.ApplyPercentBonus(dmg, 25);
            if (element == CardElement.Shadow)
            {
                target.Status.Vulnerable += 1;
            }
        }

        // Vulnerable +50% damage bonus + ShadowVeilCloak bonus.
        if (target.Status.Vulnerable > 0)
        {
            dmg = StardewModifiers.ApplyPercentBonus(dmg, 50) + GetRelicCount(Relic.ShadowVeilCloak) * 2;
        }

        return ApplyDirectEnemyDamage(target, dmg, ignoreShield);
    }

    private int ApplyDirectEnemyDamage(ExpeditionEnemy target, int amount, bool ignoreShield)
    {
        if (!target.IsAlive || amount <= 0)
        {
            return 0;
        }

        int remaining = amount;
        if (!ignoreShield && target.Status.Shield > 0)
        {
            int absorbed = Math.Min(target.Status.Shield, remaining);
            target.Status.Shield -= absorbed;
            remaining -= absorbed;
        }

        int actual = Math.Min(target.Hp, remaining);
        target.Hp -= actual;

        // Star Colossus Boss enters Phase 2 at <= 50% HP.
        if (target.IsBoss && target.IsAlive && target.BossPhase == 1 && target.Hp * 2 <= target.MaxHp)
        {
            target.BossPhase = 2;
            target.Status.Shield += 8;
            target.AttackPower += 2;
        }

        if (!target.IsAlive)
        {
            EnemiesDefeatedTotal++;
        }

        return actual;
    }

    private int TriggerCombatWildfire(ExpeditionHero actor, int startX, int startY, List<Reaction> reactions)
    {
        var queue = new Queue<(int X, int Y)>();
        var visited = new HashSet<(int X, int Y)>();
        queue.Enqueue((startX, startY));
        visited.Add((startX, startY));

        int totalDmg = 0;
        int burned = 0;
        bool dummyHg = false;
        int wildfireDmg = 3 + GetRelicCount(Relic.WildfireBoost) * 2 + GetRelicCount(Relic.PrismaticShard) * 3;

        while (queue.Count > 0 && burned < 12)
        {
            (int cx, int cy) = queue.Dequeue();
            Tile t = _tiles[cx, cy];
            if (t != Tile.Grass && t != Tile.Vine) continue;
            _tiles[cx, cy] = Tile.Fire;
            burned++;

            ExpeditionEnemy? e = GetEnemyAt(cx, cy);
            if (e != null)
            {
                e.Status.Burn += 2;
                totalDmg += DealHeroDamage(actor, e, wildfireDmg, CardElement.Flame, ignoreShield: false, ref dummyHg);
            }

            for (int d = 0; d < CardinalDirs.Length; d++)
            {
                int nx = cx + CardinalDirs[d].Dx;
                int ny = cy + CardinalDirs[d].Dy;
                if (ArcadeBoard.IsInBounds(nx, ny) && !visited.Contains((nx, ny))
                    && (_tiles[nx, ny] == Tile.Grass || _tiles[nx, ny] == Tile.Vine))
                {
                    visited.Add((nx, ny));
                    queue.Enqueue((nx, ny));
                }
            }
        }

        if (burned > 0)
        {
            reactions.Add(Reaction.WildfireSpread);
        }

        return totalDmg;
    }

    private int TriggerCombatSteam(ExpeditionHero actor, int tx, int ty, int dmg, List<Reaction> reactions)
    {
        _tiles[tx, ty] = Tile.Steam;
        reactions.Add(Reaction.SteamCloud);
        bool dummyHg = false;
        int total = 0;
        int steamDmg = dmg + GetRelicCount(Relic.PrismaticShard) * 3;
        for (int i = 0; i < _enemies.Count; i++)
        {
            ExpeditionEnemy e = _enemies[i];
            if (e.IsAlive && Math.Abs(e.X - tx) <= 1 && Math.Abs(e.Y - ty) <= 1)
            {
                total += DealHeroDamage(actor, e, steamDmg, CardElement.Frost, ignoreShield: false, ref dummyHg);
            }
        }

        return total;
    }

    private int ResolveCombatRiftPush(
        ExpeditionHero actor,
        ExpeditionEnemy enemy,
        Direction dir,
        int dist,
        int baseDmg,
        List<Reaction> reactions,
        ref bool highGroundHit)
    {
        (int dx, int dy) = ArcadeBoard.GetDirectionVector(dir);
        int slamExtra = 4 + GetRelicCount(Relic.DeepKnockback) * 2 + GetRelicCount(Relic.PrismaticShard) * 3;

        for (int step = 0; step < dist; step++)
        {
            int nx = enemy.X + dx;
            int ny = enemy.Y + dy;

            if (!ArcadeBoard.IsInBounds(nx, ny) || _tiles[nx, ny] == Tile.Wall || GetEnemyAt(nx, ny) != null || GetHeroAt(nx, ny) != null)
            {
                enemy.Status.Stunned = true;
                reactions.Add(Reaction.RiftWallSlam);
                return DealHeroDamage(actor, enemy, baseDmg + slamExtra, CardElement.Rift, ignoreShield: false, ref highGroundHit);
            }

            if (_tiles[nx, ny] == Tile.Chasm)
            {
                if (enemy.IsBoss)
                {
                    // Bosses resist chasm insta-kill and take heavy Rift crash damage instead.
                    reactions.Add(Reaction.RiftWallSlam);
                    return DealHeroDamage(actor, enemy, baseDmg + slamExtra + 4, CardElement.Rift, ignoreShield: true, ref highGroundHit);
                }

                int overkill = enemy.Hp;
                enemy.X = nx;
                enemy.Y = ny;
                enemy.Hp = 0;
                EnemiesDefeatedTotal++;
                reactions.Add(Reaction.RiftChasmKill);
                return overkill;
            }

            enemy.X = nx;
            enemy.Y = ny;
        }

        return DealHeroDamage(actor, enemy, baseDmg, CardElement.Rift, ignoreShield: false, ref highGroundHit);
    }

    private void ExecuteEnemyTurn(ExpeditionEnemy enemy, ref bool phoenixTriggered)
    {
        ExpeditionHero? target = FindNearestAliveHero(enemy.X, enemy.Y);
        if (target == null)
        {
            return;
        }

        // Move closer if not rooted and out of attack reach.
        int attackReach = enemy.Archetype == EnemyArchetype.MagmaSprite || enemy.Archetype == EnemyArchetype.BriarCrow || enemy.IsBoss ? 3 : 1;
        int dist = Math.Abs(enemy.X - target.X) + Math.Abs(enemy.Y - target.Y);
        if (enemy.Status.Root == 0 && dist > attackReach)
        {
            StepEnemyToward(enemy, target.X, target.Y, enemy.MoveRange);
            dist = Math.Abs(enemy.X - target.X) + Math.Abs(enemy.Y - target.Y);
        }

        int chillPenalty = enemy.Status.Frost > 0 ? ActiveSeasonEffect.ChilledEnemyDamagePenalty : 0;
        int bossFreezePenalty = enemy.IsBoss && enemy.Status.Frozen ? 2 : 0;
        int dmg = Math.Max(1, enemy.AttackPower - chillPenalty - bossFreezePenalty);

        if (enemy.IsBoss)
        {
            // Boss alternates ColossusNova (hits all alive heroes lightly) and heavy Strike.
            if (enemy.NextIntent == EnemyIntentType.ColossusNova)
            {
                for (int i = 0; i < _heroes.Count; i++)
                {
                    if (_heroes[i].IsAlive)
                    {
                        ApplyHeroDamage(_heroes[i], Math.Max(2, dmg - 1), ignoreShield: false, ref phoenixTriggered);
                    }
                }
                enemy.NextIntent = EnemyIntentType.Strike;
            }
            else
            {
                ApplyHeroDamage(target, dmg + 2, ignoreShield: false, ref phoenixTriggered);
                target.Status.Vulnerable += 1;
                enemy.NextIntent = EnemyIntentType.ColossusNova;
            }
            return;
        }

        if (dist <= attackReach)
        {
            ApplyHeroDamage(target, dmg, ignoreShield: false, ref phoenixTriggered);
            switch (enemy.Archetype)
            {
                case EnemyArchetype.ShadowBrute:
                    target.Status.Vulnerable += 1;
                    break;
                case EnemyArchetype.FrostSlime:
                    target.Status.AddFrost(1);
                    break;
                case EnemyArchetype.BriarCrow:
                    target.Status.Poison += 1;
                    target.Status.Root += 1;
                    break;
                case EnemyArchetype.MagmaSprite:
                    target.Status.Burn += 1;
                    break;
                case EnemyArchetype.VoidSerpent:
                    target.Status.Vulnerable += 1;
                    break;
            }
        }
    }

    private void StepEnemyToward(ExpeditionEnemy enemy, int goalX, int goalY, int steps)
    {
        for (int s = 0; s < steps; s++)
        {
            int bestX = enemy.X;
            int bestY = enemy.Y;
            int bestDist = Math.Abs(enemy.X - goalX) + Math.Abs(enemy.Y - goalY);

            for (int d = 0; d < CardinalDirs.Length; d++)
            {
                int nx = enemy.X + CardinalDirs[d].Dx;
                int ny = enemy.Y + CardinalDirs[d].Dy;
                if (!ArcadeBoard.IsInBounds(nx, ny)) continue;
                Tile t = _tiles[nx, ny];
                if (t == Tile.Wall || t == Tile.Chasm) continue;
                if (GetEnemyAt(nx, ny) != null || GetHeroAt(nx, ny) != null) continue;

                int candDist = Math.Abs(nx - goalX) + Math.Abs(ny - goalY);
                if (candDist < bestDist)
                {
                    bestDist = candDist;
                    bestX = nx;
                    bestY = ny;
                }
            }

            if (bestX == enemy.X && bestY == enemy.Y)
            {
                break;
            }

            enemy.X = bestX;
            enemy.Y = bestY;
        }
    }

    private ExpeditionHero? FindNearestAliveHero(int x, int y)
    {
        ExpeditionHero? best = null;
        int bestDist = int.MaxValue;
        for (int i = 0; i < _heroes.Count; i++)
        {
            ExpeditionHero h = _heroes[i];
            if (!h.IsAlive) continue;
            int d = Math.Abs(h.X - x) + Math.Abs(h.Y - y);
            if (d < bestDist)
            {
                bestDist = d;
                best = h;
            }
        }

        return best;
    }

    private void ApplyHeroDamage(ExpeditionHero hero, int amount, bool ignoreShield, ref bool phoenixTriggered)
    {
        if (!hero.IsAlive || amount <= 0)
        {
            return;
        }

        int dmg = hero.Status.Vulnerable > 0 ? StardewModifiers.ApplyPercentBonus(amount, 50) : amount;
        if (!ignoreShield && hero.Status.Shield > 0)
        {
            int absorbed = Math.Min(hero.Status.Shield, dmg);
            hero.Status.Shield -= absorbed;
            dmg -= absorbed;
        }

        if (dmg <= 0)
        {
            return;
        }

        hero.Hp -= dmg;
        hero.AddUlt(10);

        // Phoenix Rebirth intercepts lethal damage once per combat!
        if (hero.Hp <= 0 && hero.Status.PhoenixRebirth)
        {
            hero.Status.PhoenixRebirth = false;
            hero.PhoenixTriggeredThisCombat = true;
            phoenixTriggered = true;
            hero.Hp = Math.Max(1, (int)Math.Ceiling(hero.MaxHp * 0.50));
            hero.Status.CleanseNegativeStatuses();
            hero.AddUlt(30 + GetRelicCount(Relic.PhoenixFeather) * 20);

            // Fiery rebirth burst damages adjacent enemies!
            for (int i = 0; i < _enemies.Count; i++)
            {
                ExpeditionEnemy e = _enemies[i];
                if (e.IsAlive && Math.Abs(e.X - hero.X) <= 1 && Math.Abs(e.Y - hero.Y) <= 1)
                {
                    e.Status.Burn += 2;
                    ApplyDirectEnemyDamage(e, 4 + ActiveSeasonEffect.FlameBonusDamage, ignoreShield: false);
                }
            }
        }
        else if (hero.Hp < 0)
        {
            hero.Hp = 0;
        }
    }

    private bool CheckCombatEndAfterPlayerAction()
    {
        if (AliveEnemyCount > 0)
        {
            return false;
        }

        ConstellationNode node = ExpeditionCatalog.GetNode(CurrentNodeId);
        if (node.NodeType == ConstellationNodeType.Boss)
        {
            _clearedNodes.Add(CurrentNodeId);
            Score += ScaleScore(500 + AliveHeroCount * 60);
            StarTokensEarned += 60 + GetRelicCount(Relic.BonusShard) * 10;
            Phase = ExpeditionPhase.Victory;
            return true;
        }

        int nodeBonus = node.NodeType == ConstellationNodeType.Elite ? 180 : 90;
        Score += ScaleScore(nodeBonus);
        StarTokensEarned += node.NodeType == ConstellationNodeType.Elite ? 25 : 12;

        PrepareRewards(includeRelic: node.NodeType == ConstellationNodeType.Elite, includeCards: true);
        Phase = ExpeditionPhase.Reward;
        return true;
    }

    private void PrepareRewards(bool includeRelic, bool includeCards)
    {
        _rewardCardChoices.Clear();
        _rewardRelicChoices.Clear();

        if (includeCards)
        {
            var pool = new List<CardId>();
            IReadOnlyList<CardDefinition> allCards = ExpeditionCatalog.GetAllCards();
            for (int i = 0; i < allCards.Count; i++)
            {
                CardDefinition c = allCards[i];
                if (!c.Owner.HasValue || _selectedSquad.Contains(c.Owner.Value))
                {
                    pool.Add(c.Id);
                }
            }

            ShuffleList(pool);
            for (int i = 0; i < Math.Min(3, pool.Count); i++)
            {
                _rewardCardChoices.Add(pool[i]);
            }
        }

        if (includeRelic)
        {
            var relicPool = new List<Relic>(ArcadeBoard.GetAllRelics());
            ShuffleList(relicPool);
            for (int i = 0; i < Math.Min(3, relicPool.Count); i++)
            {
                _rewardRelicChoices.Add(relicPool[i]);
            }
        }
    }

    private void CompleteCurrentNodeAndAdvanceMap()
    {
        if (CurrentNodeId >= 0)
        {
            _clearedNodes.Add(CurrentNodeId);
            ConstellationNode node = ExpeditionCatalog.GetNode(CurrentNodeId);
            _availableNextNodes.Clear();
            for (int i = 0; i < node.NextNodeIds.Count; i++)
            {
                _availableNextNodes.Add(node.NextNodeIds[i]);
            }
        }

        Phase = _availableNextNodes.Count == 0 ? ExpeditionPhase.Victory : ExpeditionPhase.MapNavigation;
    }

    private void DrawCards(int count)
    {
        for (int i = 0; i < count; i++)
        {
            if (_hand.Count >= 7)
            {
                break;
            }

            if (_drawPile.Count == 0)
            {
                if (_discardPile.Count == 0)
                {
                    break;
                }

                _drawPile.AddRange(_discardPile);
                _discardPile.Clear();
                ShuffleList(_drawPile);
            }

            int last = _drawPile.Count - 1;
            _hand.Add(_drawPile[last]);
            _drawPile.RemoveAt(last);
        }
    }

    private void ShuffleList<T>(List<T> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = _rng.Next(i + 1);
            T tmp = list[i];
            list[i] = list[j];
            list[j] = tmp;
        }
    }

    private int ScaleScore(int basePoints)
    {
        if (basePoints <= 0) return 0;
        int mult = 100 + ActiveSeasonEffect.ScoreBonusPercent
            + GetRelicCount(Relic.PrismaticShard) * 25
            + ArcadeBoard.ComputeDailyLuckBonusScore(DailyLuck);
        return (int)Math.Round(basePoints * (mult / 100.0));
    }

    private ExpeditionActionResult Reject(ExpeditionReason reason, string message) =>
        new(false, reason, message, 0, false, false, false, Array.Empty<Reaction>(), Phase);

    private ExpeditionActionResult Accept(
        string message,
        int damage,
        bool highGround,
        bool shatter,
        bool phoenix,
        IReadOnlyList<Reaction> reactions) =>
        new(true, ExpeditionReason.Ok, message, damage, highGround, shatter, phoenix, reactions, Phase);
}
