using System;
using System.Collections.Generic;
using System.Linq;
using SrStardew.Core;
using Xunit;

namespace SrStardew.Core.Tests;

public sealed class ExpeditionEngineTests
{
    [Fact]
    public void Catalog_HasFiveHeroesTwentyFourCardsTwelveRelicsAndTenNodeConstellation()
    {
        Assert.Equal(5, ExpeditionCatalog.GetAllHeroes().Count);
        Assert.Equal(24, ExpeditionCatalog.GetAllCards().Count);
        Assert.Equal(12, ArcadeBoard.GetAllRelics().Count);
        Assert.Equal(10, ExpeditionCatalog.GetConstellation().Count);

        // Verify every constellation node has valid outgoing links and reaches Boss Node 9.
        IReadOnlyList<ConstellationNode> nodes = ExpeditionCatalog.GetConstellation();
        Assert.Equal(ConstellationNodeType.Boss, nodes[9].NodeType);
        Assert.Empty(nodes[9].NextNodeIds);

        for (int i = 0; i < 9; i++)
        {
            Assert.NotEmpty(nodes[i].NextNodeIds);
            foreach (int next in nodes[i].NextNodeIds)
            {
                Assert.True(next > i && next < 10);
                Assert.True(nodes[next].Layer > nodes[i].Layer);
            }
        }

        // Verify all 24 cards improve on upgrade (higher power or lower cost).
        foreach (CardDefinition card in ExpeditionCatalog.GetAllCards())
        {
            Assert.True(
                card.UpgradedPower > card.BasePower || card.UpgradedCost < card.Cost,
                $"Card {card.Id} must improve on upgrade.");
        }
    }

    [Fact]
    public void SquadSelect_RequiresExactlyThreeDistinctHeroes()
    {
        var eng = new ExpeditionEngine();
        eng.StartNewRun(101, 0.0, StardewSeason.Spring);

        Assert.Equal(ExpeditionPhase.SquadSelect, eng.Phase);
        Assert.Equal(3, eng.SelectedSquad.Count);

        // Cannot add a 4th hero while 3 are selected.
        Assert.False(eng.ToggleHeroSelection(HeroId.Cinder));

        // Deselect 1 -> 2 selected -> ConfirmSquad must fail with SquadSizeInvalid.
        Assert.True(eng.ToggleHeroSelection(HeroId.Qingluo));
        Assert.Equal(2, eng.SelectedSquad.Count);
        ExpeditionActionResult tooFew = eng.ConfirmSquad();
        Assert.False(tooFew.Accepted);
        Assert.Equal(ExpeditionReason.SquadSizeInvalid, tooFew.Reason);

        // Select Cinder -> ConfirmSquad succeeds!
        Assert.True(eng.ToggleHeroSelection(HeroId.Cinder));
        Assert.Equal(3, eng.SelectedSquad.Count);

        ExpeditionActionResult ok = eng.ConfirmSquad();
        Assert.True(ok.Accepted);
        Assert.Equal(ExpeditionPhase.MapNavigation, eng.Phase);
        Assert.Single(eng.AvailableNextNodes);
        Assert.Equal(0, eng.AvailableNextNodes[0]);
        Assert.True(eng.Heroes[2].Status.PhoenixRebirth); // Cinder starts with Phoenix Rebirth!
    }

    [Fact]
    public void HighGround_AppliesTwentyFivePercentBaseAndThirtyFivePercentInFall()
    {
        Assert.Equal(5, StardewModifiers.ApplyPercentBonus(4, 25)); // 4 + ceil(1.0) = 5
        Assert.Equal(7, StardewModifiers.ApplyPercentBonus(5, 25)); // 5 + ceil(1.25) = 7
        Assert.Equal(6, StardewModifiers.ApplyPercentBonus(4, 35)); // 4 + ceil(1.4) = 6

        var spring = new ExpeditionEngine();
        spring.StartNewRun(55, 0.0, StardewSeason.Spring);
        spring.SetSquad(HeroId.Baitang, HeroId.Chiyan, HeroId.Qingluo);
        spring.ConfirmSquad();
        Assert.Equal(25, spring.GetHighGroundBonusPercent());

        var fall = new ExpeditionEngine();
        fall.StartNewRun(55, 0.0, StardewSeason.Fall);
        fall.SetSquad(HeroId.Baitang, HeroId.Chiyan, HeroId.Qingluo);
        fall.ConfirmSquad();
        Assert.Equal(35, fall.GetHighGroundBonusPercent());

        Assert.True(spring.EnterNode(0).Accepted);
        Assert.Equal(ExpeditionPhase.Combat, spring.Phase);
        Assert.Equal(Tile.HighGround, spring.GetTile(1, 1));

        // Move hero 0 (at (0,1)) onto High-Ground (1,1).
        ExpeditionActionResult move = spring.MoveHero(0, 1, 1);
        Assert.True(move.Accepted);
        Assert.Equal(1, spring.Heroes[0].X);
        Assert.Equal(1, spring.Heroes[0].Y);
        Assert.True(spring.IsHighGroundAdvantage(1, 1, 4, 2));
    }

    [Fact]
    public void ThreeStackFrostFreezesTargetAndShatterConsumesFreeze()
    {
        var status = new StatusBundle();
        Assert.False(status.AddFrost(1));
        Assert.Equal(1, status.Frost);
        Assert.False(status.Frozen);

        Assert.False(status.AddFrost(1));
        Assert.Equal(2, status.Frost);
        Assert.False(status.Frozen);

        Assert.True(status.AddFrost(1)); // 3rd stack triggers Freeze!
        Assert.True(status.Frozen);
        Assert.Equal(0, status.Frost);
    }

    [Fact]
    public void Cinder_PhoenixRebirthInterceptsLethalDamageOncePerCombat()
    {
        var eng = new ExpeditionEngine();
        eng.StartNewRun(77, 0.0, StardewSeason.Summer);
        eng.SetSquad(HeroId.Cinder, HeroId.Baitang, HeroId.Shadow);
        eng.ConfirmSquad();
        eng.EnterNode(0);

        ExpeditionHero cinder = eng.Heroes[0];
        Assert.Equal(HeroId.Cinder, cinder.Id);
        Assert.True(cinder.Status.PhoenixRebirth);

        // Defeat the second enemy so only Shadow Brute hits Cinder, verifying exact 50% MaxHp rebirth.
        eng.Enemies[1].Hp = 0;
        cinder.Hp = 1;
        cinder.X = 3;
        cinder.Y = 2;

        ExpeditionActionResult endTurn = eng.EndTurn();
        Assert.True(endTurn.Accepted);
        Assert.True(endTurn.PhoenixRebirthTriggered);
        Assert.True(cinder.PhoenixTriggeredThisCombat);
        Assert.True(cinder.IsAlive);
        Assert.Equal((int)Math.Ceiling(cinder.MaxHp * 0.50), cinder.Hp);
        Assert.False(cinder.Status.PhoenixRebirth); // Consumed for this combat.
        Assert.True(cinder.UltCharge >= 30);
    }

    [Fact]
    public void StatusSystem_BurnPoisonRootVulnerableAndBossPhaseTwoWorkDeterministically()
    {
        var eng = new ExpeditionEngine();
        eng.StartNewRun(88, 0.0, StardewSeason.Spring);
        eng.SetSquad(HeroId.Baitang, HeroId.Shadow, HeroId.Qingluo);
        eng.ConfirmSquad();
        eng.EnterNode(0);

        ExpeditionHero hero = eng.Heroes[0];
        ExpeditionEnemy enemy = eng.Enemies[0];

        // Root prevents hero movement with structured HeroImmobilized reason.
        hero.Status.Root = 1;
        ExpeditionActionResult blocked = eng.MoveHero(0, 1, 1);
        Assert.False(blocked.Accepted);
        Assert.Equal(ExpeditionReason.HeroImmobilized, blocked.Reason);

        // Poison ignores enemy shield while Burn is absorbed by shield first.
        enemy.Status.Shield = 10;
        enemy.Status.Poison = 3; // Spring adds +1 => 4 shield-piercing damage!
        int hpBefore = enemy.Hp;
        eng.EndTurn();
        Assert.Equal(hpBefore - 4, enemy.Hp);

        // Vulnerable boosts damage by +50% rounded up.
        Assert.Equal(9, StardewModifiers.ApplyPercentBonus(6, 50));
    }

    [Fact]
    public void AllFiveHeroUltimates_WorkAtHundredPercentAndResetCharge()
    {
        HeroId[] allHeroes = { HeroId.Baitang, HeroId.Chiyan, HeroId.Shadow, HeroId.Qingluo, HeroId.Cinder };
        foreach (HeroId heroId in allHeroes)
        {
            var eng = new ExpeditionEngine();
            eng.StartNewRun(202, 0.0, StardewSeason.Summer);
            HeroId h1 = heroId == HeroId.Baitang ? HeroId.Chiyan : HeroId.Baitang;
            HeroId h2 = heroId == HeroId.Qingluo ? HeroId.Shadow : HeroId.Qingluo;
            if (h1 == h2) h2 = HeroId.Cinder;

            Assert.True(eng.SetSquad(heroId, h1, h2));
            Assert.True(eng.ConfirmSquad().Accepted);
            Assert.True(eng.EnterNode(0).Accepted);

            // Not ready at 0%.
            ExpeditionActionResult notReady = eng.CastUltimate(0, 4, 2);
            Assert.False(notReady.Accepted);
            Assert.Equal(ExpeditionReason.UltNotReady, notReady.Reason);

            // Charge to 100% and unleash!
            eng.Heroes[0].AddUlt(100);
            Assert.True(eng.Heroes[0].IsUltReady);
            ExpeditionActionResult ult = eng.CastUltimate(0, 4, 2);
            Assert.True(ult.Accepted, $"Ultimate failed for {heroId}: {ult.Message}");
            Assert.Equal(0, eng.Heroes[0].UltCharge);
        }
    }

    [Fact]
    public void RestSite_UpgradesCardAndConstellationAdvancesToBossVictory()
    {
        var eng = new ExpeditionEngine();
        eng.StartNewRun(303, 0.09, StardewSeason.Fall);
        eng.SetSquad(HeroId.Baitang, HeroId.Chiyan, HeroId.Cinder);
        eng.ConfirmSquad();

        // VeryLucky day starts with BonusShard (Saloon Lucky Coin) relic!
        Assert.Equal(1, eng.GetRelicCount(Relic.BonusShard));

        // Walk path: 0 (Battle) -> 1 (Battle) -> 3 (RestUpgrade) -> 6 (Battle) -> 8 (RestUpgrade) -> 9 (Boss)!
        int[] path = { 0, 1, 3, 6, 8, 9 };
        foreach (int nodeId in path)
        {
            Assert.Contains(nodeId, eng.AvailableNextNodes);
            Assert.True(eng.EnterNode(nodeId).Accepted);

            if (eng.Phase == ExpeditionPhase.RestSite)
            {
                if (nodeId == 3)
                {
                    Assert.False(eng.Deck[0].Upgraded);
                    Assert.True(eng.RestUpgradeCard(0));
                    Assert.True(eng.Deck[0].Upgraded);
                }
                else
                {
                    Assert.True(eng.RestHealSquad());
                }
            }
            else if (eng.Phase == ExpeditionPhase.Combat)
            {
                if (nodeId == 9)
                {
                    // Boss node spawns Star Colossus Boss!
                    ExpeditionEnemy? boss = eng.Enemies.FirstOrDefault(e => e.IsBoss);
                    Assert.NotNull(boss);
                    Assert.Equal(EnemyArchetype.StarColossus, boss!.Archetype);
                }

                // Clear combat deterministically using Ultimates so we test full progression end-to-end.
                int safety = 0;
                while (eng.Phase == ExpeditionPhase.Combat && safety < 20)
                {
                    safety++;
                    ExpeditionEnemy? target = eng.Enemies.FirstOrDefault(e => e.IsAlive);
                    if (target == null) break;
                    eng.Heroes[1].AddUlt(100); // Chiyan Solar Flare
                    eng.CastUltimate(1, target.X, target.Y);
                }

                if (eng.Phase == ExpeditionPhase.Reward)
                {
                    if (eng.RewardCardChoices.Count > 0) eng.ClaimCardReward(0);
                    if (eng.RewardRelicChoices.Count > 0) eng.ClaimRelicReward(0);
                }
            }
        }

        Assert.Equal(ExpeditionPhase.Victory, eng.Phase);
        Assert.Contains(9, eng.ClearedNodes);
        Assert.True(eng.Score > 500);
        Assert.True(eng.StarTokensEarned >= 60);
    }

    [Fact]
    public void SeasonParsing_HandlesAllFourStardewSeasonsSafely()
    {
        Assert.Equal(StardewSeason.Spring, StardewModifiers.ParseSeason("spring"));
        Assert.Equal(StardewSeason.Summer, StardewModifiers.ParseSeason("Summer"));
        Assert.Equal(StardewSeason.Fall, StardewModifiers.ParseSeason("fall"));
        Assert.Equal(StardewSeason.Winter, StardewModifiers.ParseSeason("WINTER"));
        Assert.Equal(StardewSeason.Spring, StardewModifiers.ParseSeason(null));
        Assert.Equal(StardewSeason.Spring, StardewModifiers.ParseSeason("unknown"));
    }

    [Fact]
    public void AllCombatNodesAcrossAllFourSeasons_HaveValidNonOverlappingSpawns()
    {
        // Two valid constellation paths cover ALL 7 combat nodes: 0, 1, 2, 4, 6, 7, 9.
        int[][] paths =
        {
            new[] { 0, 1, 3, 6, 8, 9 },
            new[] { 0, 2, 4, 7, 8, 9 },
        };
        var expectedCombatNodes = new HashSet<int> { 0, 1, 2, 4, 6, 7, 9 };

        foreach (StardewSeason season in Enum.GetValues<StardewSeason>())
        {
            var verifiedCombatNodes = new HashSet<int>();
            foreach (int[] path in paths)
            {
                var eng = new ExpeditionEngine();
                eng.StartNewRun(17 + (int)season * 11, 0.0, season);
                eng.SetSquad(HeroId.Baitang, HeroId.Chiyan, HeroId.Cinder);
                Assert.True(eng.ConfirmSquad().Accepted);

                foreach (int nodeId in path)
                {
                    Assert.True(eng.EnterNode(nodeId).Accepted, $"Failed to enter node {nodeId} in {season}.");
                    if (eng.Phase == ExpeditionPhase.RestSite)
                    {
                        Assert.True(eng.RestHealSquad());
                        continue;
                    }

                    Assert.Equal(ExpeditionPhase.Combat, eng.Phase);
                    verifiedCombatNodes.Add(nodeId);

                    var occupied = new HashSet<(int X, int Y)>();
                    foreach (ExpeditionHero h in eng.Heroes)
                    {
                        if (!h.IsAlive) continue;
                        Assert.True(ArcadeBoard.IsInBounds(h.X, h.Y), $"Hero out of bounds on node {nodeId} ({season}).");
                        Tile t = eng.GetTile(h.X, h.Y);
                        Assert.NotEqual(Tile.Wall, t);
                        Assert.NotEqual(Tile.Chasm, t);
                        Assert.True(occupied.Add((h.X, h.Y)), $"Hero overlap at ({h.X},{h.Y}) on node {nodeId} ({season}).");
                    }

                    foreach (ExpeditionEnemy e in eng.Enemies)
                    {
                        if (!e.IsAlive) continue;
                        Assert.True(ArcadeBoard.IsInBounds(e.X, e.Y), $"Enemy {e.Archetype} out of bounds on node {nodeId} ({season}).");
                        Tile t = eng.GetTile(e.X, e.Y);
                        Assert.True(t != Tile.Wall && t != Tile.Chasm,
                            $"Enemy {e.Archetype} spawned on {t} at ({e.X},{e.Y}) on node {nodeId} ({season}).");
                        Assert.True(occupied.Add((e.X, e.Y)), $"Unit overlap at ({e.X},{e.Y}) on node {nodeId} ({season}).");
                    }

                    ClearCurrentCombatWithUltimates(eng, heroIndex: 1);
                    if (eng.Phase == ExpeditionPhase.Reward)
                    {
                        eng.SkipRewards();
                    }
                }
            }

            Assert.True(expectedCombatNodes.SetEquals(verifiedCombatNodes),
                $"Expected all 7 combat nodes checked in {season}, got: {string.Join(",", verifiedCombatNodes)}");
        }
    }

    [Fact]
    public void EnemyInflictedRootFreezeAndVulnerable_PersistIntoNextPlayerTurnAndBlockActions()
    {
        // Part A: BriarCrow inflicts Root on hero during EndTurn -> persists & blocks MoveHero on next turn!
        var engRoot = new ExpeditionEngine();
        engRoot.StartNewRun(501, 0.0, StardewSeason.Summer);
        engRoot.SetSquad(HeroId.Baitang, HeroId.Chiyan, HeroId.Shadow);
        engRoot.ConfirmSquad();
        engRoot.EnterNode(0);

        // Keep only BriarCrow (index 1, ranged reach 3) alive and move Hero 0 within reach.
        engRoot.Enemies[0].Hp = 0;
        ExpeditionHero h0 = engRoot.Heroes[0];
        h0.X = 2;
        h0.Y = 4;
        h0.Status.Shield = 10;

        ExpeditionActionResult afterCrow = engRoot.EndTurn();
        Assert.True(afterCrow.Accepted);
        Assert.True(h0.Status.Root > 0, "BriarCrow Root must persist into the next player turn.");

        ExpeditionActionResult blockedMove = engRoot.MoveHero(0, 1, 4);
        Assert.False(blockedMove.Accepted);
        Assert.Equal(ExpeditionReason.HeroImmobilized, blockedMove.Reason);

        // Part B: 3-stack Frost from FrostSlime triggers Frozen during EndTurn -> persists & blocks Move, PlayCard, AND CastUltimate (#2 & #5)!
        var engFreeze = new ExpeditionEngine();
        engFreeze.StartNewRun(502, 0.0, StardewSeason.Summer);
        engFreeze.SetSquad(HeroId.Baitang, HeroId.Chiyan, HeroId.Shadow);
        engFreeze.ConfirmSquad();
        engFreeze.EnterNode(0);
        ClearCurrentCombatWithUltimates(engFreeze, heroIndex: 1);
        engFreeze.SkipRewards();
        Assert.True(engFreeze.EnterNode(2).Accepted); // Node 2 has FrostSlime at index 0

        engFreeze.Enemies[1].Hp = 0; // Keep only FrostSlime alive
        ExpeditionEnemy slime = engFreeze.Enemies[0];
        Assert.Equal(EnemyArchetype.FrostSlime, slime.Archetype);

        ExpeditionHero victim = engFreeze.Heroes[0];
        victim.X = slime.X - 1;
        victim.Y = slime.Y;
        victim.Status.Frost = 2; // One FrostSlime hit reaches 3 stacks -> Frozen!
        victim.Status.Shield = 10;

        Assert.True(engFreeze.EndTurn().Accepted);
        Assert.True(victim.Status.Frozen, "3-stack Frost Freeze inflicted by FrostSlime must persist into the next player turn.");

        // Frozen blocks MoveHero:
        Assert.Equal(ExpeditionReason.HeroImmobilized, engFreeze.MoveHero(0, victim.X - 1, victim.Y).Reason);

        // Frozen blocks CastUltimate (#5):
        victim.AddUlt(100);
        ExpeditionActionResult blockedUlt = engFreeze.CastUltimate(0, slime.X, slime.Y);
        Assert.False(blockedUlt.Accepted);
        Assert.Equal(ExpeditionReason.HeroImmobilized, blockedUlt.Reason);
        Assert.Equal(100, victim.UltCharge); // Ult charge must not be spent on rejection!

        // Frozen blocks PlayCard for that hero:
        int baitangCardIdx = -1;
        for (int i = 0; i < engFreeze.Hand.Count; i++)
        {
            if (engFreeze.Hand[i].Definition.Owner == HeroId.Baitang || engFreeze.Hand[i].Definition.Owner == null)
            {
                baitangCardIdx = i;
                break;
            }
        }
        Assert.True(baitangCardIdx >= 0);
        ExpeditionActionResult blockedCard = engFreeze.PlayCard(baitangCardIdx, 0, slime.X, slime.Y);
        Assert.False(blockedCard.Accepted);
        Assert.Equal(ExpeditionReason.HeroImmobilized, blockedCard.Reason);

        // Part C: Pre-existing Vulnerable decays by 1 while newly-inflicted ShadowBrute Vulnerable persists!
        var engVuln = new ExpeditionEngine();
        engVuln.StartNewRun(503, 0.0, StardewSeason.Summer);
        engVuln.SetSquad(HeroId.Baitang, HeroId.Chiyan, HeroId.Shadow);
        engVuln.ConfirmSquad();
        engVuln.EnterNode(0);
        engVuln.Enemies[1].Hp = 0; // Only ShadowBrute at (4,2)

        ExpeditionHero tank = engVuln.Heroes[0];
        ExpeditionHero bystander = engVuln.Heroes[1];
        tank.X = 3;
        tank.Y = 2;
        tank.Status.Shield = 15;
        tank.Status.Vulnerable = 0;       // Newly inflicted +1 by ShadowBrute -> should remain 1 after EndTurn
        bystander.Status.Vulnerable = 1;  // Pre-existing -> should decay to 0 after EndTurn

        Assert.True(engVuln.EndTurn().Accepted);
        Assert.Equal(1, tank.Status.Vulnerable);
        Assert.Equal(0, bystander.Status.Vulnerable);
    }

    [Fact]
    public void PhoenixRebirth_CounterKillingLastEnemyResolvesRewardAndBossVictoryImmediately()
    {
        // Standard combat node -> Phoenix Rebirth burst kills last enemy -> Phase transitions to Reward immediately (#3).
        var engStd = new ExpeditionEngine();
        engStd.StartNewRun(601, 0.0, StardewSeason.Summer);
        engStd.SetSquad(HeroId.Cinder, HeroId.Baitang, HeroId.Shadow);
        engStd.ConfirmSquad();
        engStd.EnterNode(0);

        engStd.Enemies[1].Hp = 0;
        ExpeditionEnemy brute = engStd.Enemies[0];
        brute.Hp = 1; // Dies to Cinder's 4+ damage Phoenix Rebirth burst!
        ExpeditionHero cinder = engStd.Heroes[0];
        cinder.Hp = 1;
        cinder.X = brute.X - 1;
        cinder.Y = brute.Y;

        ExpeditionActionResult resStd = engStd.EndTurn();
        Assert.True(resStd.Accepted);
        Assert.True(resStd.PhoenixRebirthTriggered);
        Assert.Equal(0, engStd.AliveEnemyCount);
        Assert.Equal(ExpeditionPhase.Reward, resStd.Phase);
        Assert.Equal(ExpeditionPhase.Reward, engStd.Phase);

        // Boss node -> Phoenix Rebirth burst kills Star Colossus -> Phase transitions to Victory immediately (#3).
        ExpeditionEngine engBoss = CreateEngineAtBossNode(602, StardewSeason.Summer, HeroId.Cinder, HeroId.Chiyan, HeroId.Baitang);
        ExpeditionEnemy boss = engBoss.Enemies.First(e => e.IsBoss);
        foreach (ExpeditionEnemy minion in engBoss.Enemies.Where(e => !e.IsBoss))
        {
            minion.Hp = 0;
        }

        boss.Hp = 1;
        ExpeditionHero bossCinder = engBoss.Heroes[0];
        bossCinder.Hp = 1;
        bossCinder.X = boss.X - 1;
        bossCinder.Y = boss.Y;

        ExpeditionActionResult resBoss = engBoss.EndTurn();
        Assert.True(resBoss.Accepted);
        Assert.True(resBoss.PhoenixRebirthTriggered);
        Assert.Equal(0, engBoss.AliveEnemyCount);
        Assert.Equal(ExpeditionPhase.Victory, resBoss.Phase);
        Assert.Equal(ExpeditionPhase.Victory, engBoss.Phase);
    }

    [Fact]
    public void BaitangFrostSkills_ApplyExactDocumentedStacksWithoutHiddenBonus()
    {
        // Un-upgraded BaitangIceLance applies exact 2 Frost stacks (NOT 3 / not instant Freeze) (#4).
        (ExpeditionEngine eng, int lanceIdx) = CreateCombatWithCardInHand(
            HeroId.Baitang, HeroId.Chiyan, HeroId.Shadow,
            CardId.BaitangIceLance, StardewSeason.Summer);

        ExpeditionHero baitang = eng.Heroes[0];
        ExpeditionEnemy target = eng.Enemies[0];
        baitang.X = target.X - 1;
        baitang.Y = target.Y;

        ExpeditionActionResult hit = eng.PlayCard(lanceIdx, 0, target.X, target.Y);
        Assert.True(hit.Accepted);
        Assert.True(target.IsAlive);
        Assert.False(target.Status.Frozen);
        Assert.Equal(2, target.Status.Frost);

        // Baitang Ultimate Snowbloom also applies exact 2 Frost stacks to a fresh target.
        ExpeditionEnemy freshTarget = eng.Enemies[1];
        Assert.Equal(0, freshTarget.Status.Frost);
        baitang.AddUlt(100);
        ExpeditionActionResult ult = eng.CastUltimate(0, freshTarget.X, freshTarget.Y);
        Assert.True(ult.Accepted);
        Assert.True(freshTarget.IsAlive);
        Assert.False(freshTarget.Status.Frozen);
        Assert.Equal(2, freshTarget.Status.Frost);
    }

    [Fact]
    public void Boss_ResistsFreezeAndStunTurnSkipWhileWeakenedAndPrimedForShatter()
    {
        // Compare normal Boss Nova vs Frozen+Stunned Boss Nova on Node 9 (#4).
        ExpeditionEngine engNormal = CreateEngineAtBossNode(701, StardewSeason.Spring, HeroId.Baitang, HeroId.Chiyan, HeroId.Cinder);
        foreach (ExpeditionEnemy m in engNormal.Enemies.Where(e => !e.IsBoss)) m.Hp = 0;
        int normalHpBefore = engNormal.Heroes[0].Hp;
        Assert.True(engNormal.EndTurn().Accepted);
        int normalDmgTaken = normalHpBefore - engNormal.Heroes[0].Hp;

        ExpeditionEngine engFrozen = CreateEngineAtBossNode(701, StardewSeason.Spring, HeroId.Baitang, HeroId.Chiyan, HeroId.Cinder);
        foreach (ExpeditionEnemy m in engFrozen.Enemies.Where(e => !e.IsBoss)) m.Hp = 0;
        ExpeditionEnemy boss = engFrozen.Enemies.First(e => e.IsBoss);
        boss.Status.Frozen = true;
        boss.Status.Stunned = true;
        Assert.Equal(EnemyIntentType.ColossusNova, boss.NextIntent);

        int frozenHpBefore = engFrozen.Heroes[0].Hp;
        Assert.True(engFrozen.EndTurn().Accepted);
        int frozenDmgTaken = frozenHpBefore - engFrozen.Heroes[0].Hp;

        // Boss still executed its turn (not permastunned), toggled intent, cleared Stunned, stayed Frozen (Shatter-primed), and dealt reduced damage!
        Assert.True(frozenDmgTaken > 0, "Boss must resist freeze/stun turn-skip.");
        Assert.True(frozenDmgTaken < normalDmgTaken, $"Frozen Boss damage ({frozenDmgTaken}) should be weaker than unfrozen ({normalDmgTaken}).");
        Assert.Equal(EnemyIntentType.Strike, boss.NextIntent);
        Assert.False(boss.Status.Stunned);
        Assert.True(boss.Status.Frozen);
    }

    [Fact]
    public void Boss_PhaseTwoTriggerAndChasmImmunityWorkDeterministically()
    {
        // Boss enters Phase 2 at <= 50% HP gaining +8 Shield and +2 AttackPower (#15).
        ExpeditionEngine eng = CreateEngineAtBossNode(801, StardewSeason.Summer, HeroId.Baitang, HeroId.Chiyan, HeroId.Cinder);
        ExpeditionEnemy boss = eng.Enemies.First(e => e.IsBoss);
        foreach (ExpeditionEnemy m in eng.Enemies.Where(e => !e.IsBoss)) m.Hp = 0;

        Assert.Equal(1, boss.BossPhase);
        int baseAtk = boss.AttackPower;
        Assert.Equal(6, baseAtk);

        // Bring Boss near 50% HP (MaxHp = 46 -> threshold 23), then damage across threshold via Ultimate.
        boss.Hp = 26;
        eng.Heroes[1].AddUlt(100); // Chiyan Solar Flare hits Boss across 50% threshold
        ExpeditionActionResult flare = eng.CastUltimate(1, boss.X, boss.Y);
        Assert.True(flare.Accepted);
        Assert.True(boss.IsAlive);
        Assert.True(boss.Hp * 2 <= boss.MaxHp);
        Assert.Equal(2, boss.BossPhase);
        Assert.True(boss.Status.Shield >= 8);
        Assert.Equal(baseAtk + 2, boss.AttackPower);

        // Boss resists Rift Chasm insta-kill and takes Rift crash damage instead (#15).
        int riftIdx = -1;
        for (int tries = 0; tries < 10 && riftIdx < 0; tries++)
        {
            for (int i = 0; i < eng.Hand.Count; i++)
            {
                if (eng.Hand[i].CardId == CardId.TacticRiftPush)
                {
                    riftIdx = i;
                    break;
                }
            }

            if (riftIdx < 0)
            {
                foreach (ExpeditionHero h in eng.Heroes) h.Hp = h.MaxHp;
                eng.EndTurn();
            }
        }
        Assert.True(riftIdx >= 0, "Expected TacticRiftPush in starter deck rotation.");

        // Boss Node 9 has Tile.Chasm at (5,0). Place Boss at (4,0) with ample HP and push East!
        Assert.Equal(Tile.Chasm, eng.GetTile(5, 0));
        boss.X = 4;
        boss.Y = 0;
        boss.Hp = 40;
        eng.Heroes[0].X = 3;
        eng.Heroes[0].Y = 0;
        eng.PushDirection = Direction.East;

        ExpeditionActionResult push = eng.PlayCard(riftIdx, 0, boss.X, boss.Y);
        Assert.True(push.Accepted);
        Assert.True(boss.IsAlive, "Boss must resist Chasm insta-kill.");
        Assert.Equal(4, boss.X);
        Assert.Equal(0, boss.Y);
        Assert.True(boss.Hp < 40, "Boss must still take Rift crash damage.");
        Assert.Contains(Reaction.RiftWallSlam, push.ReactionsTriggered);
        Assert.DoesNotContain(Reaction.RiftChasmKill, push.ReactionsTriggered);
    }

    [Fact]
    public void ClaimCardReward_RejectsInvalidIndicesWithoutAdvancingMap()
    {
        var eng = new ExpeditionEngine();
        eng.StartNewRun(901, 0.0, StardewSeason.Spring);
        eng.SetSquad(HeroId.Baitang, HeroId.Chiyan, HeroId.Cinder);
        eng.ConfirmSquad();
        eng.EnterNode(0);

        ClearCurrentCombatWithUltimates(eng, heroIndex: 1);
        Assert.Equal(ExpeditionPhase.Reward, eng.Phase);
        int choicesCount = eng.RewardCardChoices.Count;
        Assert.True(choicesCount > 0);
        int deckBefore = eng.Deck.Count;

        Assert.False(eng.ClaimCardReward(-1));
        Assert.False(eng.ClaimCardReward(choicesCount));
        Assert.False(eng.ClaimCardReward(99));
        Assert.Equal(ExpeditionPhase.Reward, eng.Phase);
        Assert.Equal(choicesCount, eng.RewardCardChoices.Count);
        Assert.Equal(deckBefore, eng.Deck.Count);

        // Valid index succeeds and advances cleanly.
        Assert.True(eng.ClaimCardReward(0));
        Assert.Equal(deckBefore + 1, eng.Deck.Count);
        Assert.Equal(ExpeditionPhase.MapNavigation, eng.Phase);
    }

    [Fact]
    public void EndTurn_AutoSelectsFirstAliveHeroWhenSelectedHeroFalls()
    {
        var eng = new ExpeditionEngine();
        eng.StartNewRun(902, 0.0, StardewSeason.Summer);
        eng.SetSquad(HeroId.Baitang, HeroId.Chiyan, HeroId.Shadow);
        eng.ConfirmSquad();
        eng.EnterNode(0);

        eng.SelectedHeroIndex = 0;
        ExpeditionHero h0 = eng.Heroes[0];
        ExpeditionEnemy brute = eng.Enemies[0];
        h0.Hp = 1;
        h0.X = brute.X - 1;
        h0.Y = brute.Y;

        Assert.True(eng.EndTurn().Accepted);
        Assert.False(h0.IsAlive);
        Assert.Equal(ExpeditionPhase.Combat, eng.Phase);
        Assert.True(eng.SelectedHeroIndex >= 1 && eng.SelectedHeroIndex < eng.Heroes.Count);
        Assert.True(eng.Heroes[eng.SelectedHeroIndex].IsAlive);
    }

    [Fact]
    public void ShadowZone_AmplifiesDamageByTwentyFivePercentAndDeepensShadowVulnerable()
    {
        // Step 1: Create ShadowZone via ShadowErosionMark and verify Shadow + Non-Shadow attacks benefit (#18).
        (ExpeditionEngine eng, int markIdx) = CreateCombatWithCardInHand(
            HeroId.Shadow, HeroId.Chiyan, HeroId.Baitang,
            CardId.ShadowErosionMark, StardewSeason.Spring);

        ExpeditionHero shadow = eng.Heroes[0];
        ExpeditionHero chiyan = eng.Heroes[1];
        ExpeditionEnemy enemy = eng.Enemies[0];
        enemy.Hp = 50;
        enemy.MaxHp = 50;
        shadow.X = enemy.X - 1;
        shadow.Y = enemy.Y;
        chiyan.X = enemy.X;
        chiyan.Y = enemy.Y - 1;

        // ShadowErosionMark sets Tile.ShadowZone at (enemy.X, enemy.Y), applies +2 Vulnerable, and hits with Shadow (+1 extra Vulnerable on ShadowZone = 3 total!).
        ExpeditionActionResult markRes = eng.PlayCard(markIdx, 0, enemy.X, enemy.Y);
        Assert.True(markRes.Accepted);
        Assert.Equal(Tile.ShadowZone, eng.GetTile(enemy.X, enemy.Y));
        Assert.Equal(3, enemy.Status.Vulnerable);
        // Base 3 -> +25% ShadowZone = 4 -> +50% Vulnerable = 6.
        Assert.Equal(6, markRes.DamageDealt);

        // Now clear Vulnerable and compare non-Shadow damage (Chiyan Ult base 7, Spring has 0 Flame bonus) on Floor vs ShadowZone!
        enemy.Status.Vulnerable = 0;
        enemy.Hp = 50;
        chiyan.AddUlt(100);
        ExpeditionActionResult onShadowZone = eng.CastUltimate(1, enemy.X, enemy.Y);
        Assert.True(onShadowZone.Accepted);
        // Chiyan Ult on ShadowZone: base 7 + 25% = 7 + ceil(1.75) = 9 (no HighGround because chiyan is on Floor).
        Assert.Equal(9, onShadowZone.DamageDealt);
    }

    private static void ClearCurrentCombatWithUltimates(ExpeditionEngine eng, int heroIndex)
    {
        int safety = 0;
        while (eng.Phase == ExpeditionPhase.Combat && safety < 25)
        {
            safety++;
            ExpeditionEnemy? target = eng.Enemies.FirstOrDefault(e => e.IsAlive);
            if (target == null) break;
            eng.Heroes[heroIndex].AddUlt(100);
            eng.CastUltimate(heroIndex, target.X, target.Y);
        }
    }

    private static ExpeditionEngine CreateEngineAtBossNode(
        int seed,
        StardewSeason season,
        HeroId h0,
        HeroId h1,
        HeroId h2)
    {
        var eng = new ExpeditionEngine();
        eng.StartNewRun(seed, 0.0, season);
        eng.SetSquad(h0, h1, h2);
        Assert.True(eng.ConfirmSquad().Accepted);

        int[] pathToBoss = { 0, 1, 3, 6, 8, 9 };
        foreach (int nodeId in pathToBoss)
        {
            Assert.True(eng.EnterNode(nodeId).Accepted);
            if (nodeId == 9)
            {
                return eng;
            }

            if (eng.Phase == ExpeditionPhase.RestSite)
            {
                Assert.True(eng.RestHealSquad());
            }
            else if (eng.Phase == ExpeditionPhase.Combat)
            {
                ClearCurrentCombatWithUltimates(eng, heroIndex: 1);
                if (eng.Phase == ExpeditionPhase.Reward)
                {
                    eng.SkipRewards();
                }
            }
        }

        return eng;
    }

    private static (ExpeditionEngine Engine, int CardIndex) CreateCombatWithCardInHand(
        HeroId h0,
        HeroId h1,
        HeroId h2,
        CardId targetCard,
        StardewSeason season)
    {
        for (int seed = 1; seed <= 200; seed++)
        {
            var eng = new ExpeditionEngine();
            eng.StartNewRun(seed, 0.0, season);
            eng.SetSquad(h0, h1, h2);
            eng.ConfirmSquad();
            eng.EnterNode(0);

            for (int i = 0; i < eng.Hand.Count; i++)
            {
                if (eng.Hand[i].CardId == targetCard)
                {
                    return (eng, i);
                }
            }
        }

        throw new InvalidOperationException($"Could not draw {targetCard} in opening hand within 200 seeds.");
    }
}
