using System.Linq;
using Ashfall.Sim;
using NUnit.Framework;

public class ProgressionTests
{
    static BattleResult MakeResult(Side winner, ProgressionState state, int deadPerSquad = 0)
    {
        var r = new BattleResult { Winner = winner, Rounds = 10 };
        int id = 0;
        foreach (var m in state.BuildMarch())
        {
            r.Squads.Add(new SquadResult
            {
                SquadId = id++,
                Side = Side.Player,
                UnitId = m.UnitId,
                Tier = m.Tier,
                HeroId = m.HeroId,
                Initial = m.Count,
                Survivors = m.Count - deadPerSquad,
                Wounded = 0,
                Dead = deadPerSquad,
            });
        }
        return r;
    }

    [Test]
    public void FirstClearOffersNextZoneAndReportsActualGrants()
    {
        var state = ProgressionState.CreateNew();
        for (int i = 1; i <= Campaign.LevelCount; i++)
        {
            var level = Campaign.Get(i);
            var win = MakeResult(Side.Player, state);
            int scrap = state.scrap, troops = state.brawler, xp = state.heroes[0].xp;
            state.ApplyBattleResult(win, level);
            Assert.AreEqual(i < Campaign.LevelCount ? i + 1 : 0, win.NextZone);
            Assert.AreEqual(state.scrap - scrap, win.Scrap);
            Assert.AreEqual(state.brawler - troops, win.TroopsPerType);
            Assert.AreEqual(state.heroes[0].xp - xp, win.HeroXp);
            Assert.IsFalse(win.Endless);
        }
    }

    [Test]
    public void ReplayLossAndEndlessNeverOfferLockedProgression()
    {
        var state = ProgressionState.CreateNew();
        var zone = Campaign.Get(1);
        var r = MakeResult(Side.Player, state);
        state.ApplyBattleResult(r, zone);
        state.ApplyBattleResult(r, zone);
        Assert.AreEqual(0, r.NextZone);
        Assert.AreEqual(zone.RewardTroops / 3, r.TroopsPerType);
        Assert.AreEqual(zone.RewardHeroXp / 2, r.HeroXp);
        r.Winner = Side.Enemy;
        state.ApplyBattleResult(r, Campaign.Get(2));
        Assert.AreEqual(0, r.NextZone);
        Assert.AreEqual(0, r.HeroXp);
        Assert.AreEqual(Campaign.Get(2).RewardTroops / 4, r.TroopsPerType);
        int scrap = state.scrap;
        state.ApplyEndlessResult(31, 20, 1, r);
        Assert.IsTrue(r.Endless);
        Assert.AreEqual(0, r.NextZone);
        Assert.AreEqual(state.scrap - scrap, r.Scrap);
        Assert.AreEqual(1, state.cleared);
    }

    [Test]
    public void AvailableSubtractsOtherSlotsAndNeverNegative()
    {
        var s = ProgressionState.CreateNew();
        s.brawler = 1000;
        s.slots[0] = new SlotSave { unitId = "brawler", count = 400, heroId = "vex" };
        s.slots[1] = new SlotSave { unitId = "brawler", count = 350, heroId = "brick" };
        s.slots[2] = new SlotSave { unitId = "marksman", count = 200, heroId = "juno" };

        Assert.AreEqual(650, s.Available("brawler", 0));
        Assert.AreEqual(600, s.Available("brawler", 1));
        Assert.AreEqual(250, s.Available("brawler", 2));

        s.brawler = 100;
        Assert.AreEqual(0, s.Available("brawler", 2));
    }

    [Test]
    public void BuildMarchSkipsZeroSlotsPreservesRowsAndHeroLevel()
    {
        var s = ProgressionState.CreateNew();
        s.heroes.First(h => h.id == "vex").xp = Campaign.XpForLevel(6);
        s.slots[0] = new SlotSave { unitId = "brawler", count = 300, heroId = "vex" };
        s.slots[1] = new SlotSave { unitId = "rig", count = 0, heroId = "brick" };
        s.slots[2] = new SlotSave { unitId = "marksman", count = 250, heroId = "juno" };

        var march = s.BuildMarch();
        Assert.AreEqual(2, march.Count);
        Assert.AreEqual(Row.Front, march[0].Row);
        Assert.AreEqual(6, march[0].HeroLevel);
        Assert.AreEqual(Row.Back, march[1].Row);
        Assert.AreEqual(1, march[1].HeroLevel);
    }

    [Test]
    public void ApplyFirstClearAdvancesClearedPromotesTierAndUnlocksHeroes()
    {
        var s = ProgressionState.CreateNew();
        s.cleared = 4;
        s.heroes.First(h => h.id == "vex").xp = 500;
        var lvl5 = Campaign.Get(5);
        int brawlerBefore = s.brawler;

        var notes = s.ApplyBattleResult(MakeResult(Side.Player, s), lvl5);

        Assert.AreEqual(5, s.cleared);
        Assert.AreEqual(brawlerBefore + lvl5.RewardTroops, s.brawler);
        Assert.AreEqual(lvl5.RewardTier, s.tier);
        Assert.IsTrue(s.Has("ilse"));
        Assert.AreEqual(500, s.heroes.First(h => h.id == "ilse").xp);
        Assert.AreEqual(500 + lvl5.RewardHeroXp, s.heroes.First(h => h.id == "vex").xp);
        Assert.IsTrue(notes.Any(n => n.Contains("Dr. Ilse Varga")));
    }

    [Test]
    public void ApplyRepeatOrSkippedVictoryDoesNotAdvanceClearedAndGivesReducedRewards()
    {
        var s = ProgressionState.CreateNew();
        s.cleared = 3;
        var lvl2 = Campaign.Get(2); // repeat
        int brawlerBefore = s.brawler;
        int vexXpBefore = s.heroes.First(h => h.id == "vex").xp;

        s.ApplyBattleResult(MakeResult(Side.Player, s), lvl2);

        Assert.AreEqual(3, s.cleared);
        Assert.AreEqual(brawlerBefore + lvl2.RewardTroops / 3, s.brawler);
        Assert.AreEqual(vexXpBefore + lvl2.RewardHeroXp / 2, s.heroes.First(h => h.id == "vex").xp);

        // Dev-unlocked skip (L8 when cleared == 3)
        var lvl8 = Campaign.Get(8);
        int brawlerBeforeSkip = s.brawler;
        s.ApplyBattleResult(MakeResult(Side.Player, s), lvl8);
        Assert.AreEqual(3, s.cleared);
        Assert.AreEqual(brawlerBeforeSkip + lvl8.RewardTroops / 3, s.brawler);
    }

    [Test]
    public void ApplyDefeatDeductsDeadGrantsPityAndClampsSlots()
    {
        var s = ProgressionState.CreateNew();
        s.brawler = 600;
        s.slots[0].count = 600;
        var lvl1 = Campaign.Get(1);

        s.ApplyBattleResult(MakeResult(Side.Enemy, s, deadPerSquad: 400), lvl1);

        Assert.AreEqual(0, s.cleared);
        int expectedBrawler = 600 - 400 + lvl1.RewardTroops / 4;
        Assert.AreEqual(expectedBrawler, s.brawler);
        Assert.LessOrEqual(s.slots[0].count, s.brawler);
        Assert.LessOrEqual(s.slots[0].count, s.Capacity);
    }

    [Test]
    public void PowerScalesWithTierCountHeroAndHeroLevel()
    {
        float pBase = ProgressionState.Power("brawler", 1, 100, null, 1);
        float pTier = ProgressionState.Power("brawler", 3, 100, null, 1);
        float pCount = ProgressionState.Power("brawler", 1, 200, null, 1);
        float pHero = ProgressionState.Power("brawler", 1, 100, "vex", 1);
        float pHeroLvl = ProgressionState.Power("brawler", 1, 100, "vex", 10);

        Assert.Greater(pTier, pBase);
        Assert.AreEqual(pBase * 2f, pCount, 0.01f);
        Assert.Greater(pHero, pBase);
        Assert.Greater(pHeroLvl, pHero);
    }

    [Test]
    public void SanitizeRestoresStarterHeroesWhenNullOrEmpty()
    {
        var s = new ProgressionState { heroes = null };
        s.Sanitize();
        Assert.IsTrue(s.Has("vex"));
        Assert.IsTrue(s.Has("juno"));
        Assert.IsTrue(s.Has("brick"));

        s.heroes.Clear();
        s.Sanitize();
        Assert.AreEqual(3, s.heroes.Count);
    }

    [Test]
    public void SanitizeStripsUnknownHeroIdsAndEnemyUnitIds()
    {
        var s = ProgressionState.CreateNew();
        s.heroes.Add(new HeroSave { id = "deleted_hero", xp = 100 });
        s.heroes.Add(new HeroSave { id = "b_matriarch", xp = 100 });
        s.slots[0] = new SlotSave { heroId = "deleted_hero", unitId = "shambler", count = 200 };
        s.slots[1] = new SlotSave { heroId = "vex", unitId = "boss_matriarch", count = 200 };
        s.slots[2] = new SlotSave { heroId = "juno", unitId = "marksman", count = 200 };

        s.Sanitize();

        Assert.IsFalse(s.Has("deleted_hero"));
        Assert.IsFalse(s.Has("b_matriarch"));
        Assert.IsNull(s.slots[0].heroId);
        Assert.AreEqual("brawler", s.slots[0].unitId);
        Assert.AreEqual("brawler", s.slots[1].unitId);
        Assert.AreEqual("vex", s.slots[1].heroId);
        Assert.AreEqual("marksman", s.slots[2].unitId);
    }

    [Test]
    public void SanitizeDeduplicatesAssignedHeroesAcrossSlots()
    {
        var s = ProgressionState.CreateNew();
        s.slots[0] = new SlotSave { heroId = "vex", unitId = "brawler", count = 100 };
        s.slots[1] = new SlotSave { heroId = "vex", unitId = "rig", count = 100 };
        s.slots[2] = new SlotSave { heroId = "vex", unitId = "marksman", count = 100 };

        s.Sanitize();

        Assert.AreEqual("vex", s.slots[0].heroId);
        Assert.IsNull(s.slots[1].heroId);
        Assert.IsNull(s.slots[2].heroId);
    }

    [Test]
    public void SanitizeClampsNegativeCountsAndOutOfRangeBounds()
    {
        var s = ProgressionState.CreateNew();
        s.cleared = -5;
        s.tier = 0;
        s.brawler = -50;
        s.marksman = -10;
        s.rig = -1;
        s.slots[0].count = 9999;

        s.Sanitize();

        Assert.AreEqual(0, s.cleared);
        Assert.AreEqual(1, s.tier);
        Assert.AreEqual(0, s.brawler);
        Assert.AreEqual(0, s.marksman);
        Assert.AreEqual(0, s.rig);
        Assert.AreEqual(0, s.slots[0].count);

        s.cleared = 999;
        s.tier = 99;
        s.Sanitize();
        Assert.AreEqual(Campaign.LevelCount, s.cleared);
        Assert.AreEqual(Db.MaxTier, s.tier);
    }

    [Test]
    public void ApplyBattleResultOnLevel5WithEmptyHeroesDoesNotThrow()
    {
        var s = ProgressionState.CreateNew();
        s.cleared = 4;
        s.heroes.Clear();
        var r = new BattleResult { Winner = Side.Player, Rounds = 10 };
        Assert.DoesNotThrow(() => s.ApplyBattleResult(r, Campaign.Get(5)));
        Assert.IsTrue(s.Has("ilse"));
    }

    [Test]
    public void ApplyEndlessResultUpdatesPersonalBestsAndAwardsRewards()
    {
        var s = ProgressionState.CreateNew();
        int brawlerBefore = s.brawler;
        var notes = s.ApplyEndlessResult(135, 240, 2, MakeResult(Side.Enemy, s, deadPerSquad: 20));
        Assert.AreEqual(135, s.bestEndlessSeconds);
        Assert.AreEqual(240, s.bestEndlessKills);
        Assert.AreEqual(2, s.bestEndlessBosses);
        Assert.Greater(s.brawler, brawlerBefore);
        Assert.IsTrue(notes.Any(n => n.Contains("NEW BEST")));

        // Shorter run should preserve prior bests
        s.ApplyEndlessResult(50, 80, 0, MakeResult(Side.Enemy, s, deadPerSquad: 0));
        Assert.AreEqual(135, s.bestEndlessSeconds);
        Assert.AreEqual(240, s.bestEndlessKills);
        Assert.AreEqual(2, s.bestEndlessBosses);
    }
}
