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
}
