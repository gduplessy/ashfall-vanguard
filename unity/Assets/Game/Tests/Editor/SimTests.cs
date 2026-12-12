using System;
using System.Linq;
using Ashfall.Sim;
using NUnit.Framework;

public class SimTests
{
    static SquadSetup S(string unit, int count, Row row, string hero = null, int tier = 1) =>
        new SquadSetup { UnitId = unit, Count = count, Row = row, HeroId = hero, Tier = tier };

    [Test]
    public void CounterTriangle()
    {
        Assert.IsTrue(Counter.Beats(UnitClass.Melee, UnitClass.Ranged));
        Assert.IsTrue(Counter.Beats(UnitClass.Ranged, UnitClass.Heavy));
        Assert.IsTrue(Counter.Beats(UnitClass.Heavy, UnitClass.Melee));
        Assert.IsFalse(Counter.Beats(UnitClass.Ranged, UnitClass.Melee));
        Assert.IsFalse(Counter.Beats(UnitClass.Melee, UnitClass.Melee));
    }

    [Test]
    public void SameSeedIsDeterministic()
    {
        BattleResult Run() { var s = new BattleSim(new[] { S("brawler", 800, Row.Front, "vex") }, Campaign.Get(3).Enemy, 42) { AutoPlayerUlts = true }; s.RunToEnd(); return s.Result(); }
        var a = Run(); var b = Run();
        Assert.AreEqual(a.Rounds, b.Rounds);
        Assert.AreEqual(a.Squads.Select(x => x.Survivors), b.Squads.Select(x => x.Survivors));
    }

    [Test]
    public void CounterWinsMirroredFight()
    {
        // Rigs (Heavy) beat Brawlers (Melee) at equal counts.
        var sim = new BattleSim(new[] { S("rig", 1000, Row.Front) }, new[] { S("brawler", 1000, Row.Front) }, 1);
        sim.RunToEnd();
        Assert.AreEqual(Side.Player, sim.Winner);
    }

    [Test]
    public void FrontRowShieldsBackRowFromMelee()
    {
        var sim = new BattleSim(new[] { S("brawler", 500, Row.Front), S("marksman", 500, Row.Back) },
                                new[] { S("shambler", 300, Row.Front) }, 7);
        var ev = sim.Step();
        Assert.IsFalse(ev.Any(e => e.Type == EventType.Attack && sim.Squads[e.Source].Side == Side.Enemy && e.Target == 1));
    }

    [Test]
    public void LossesSplitIntoWoundedAndDead_ZombiesAllDead()
    {
        var sim = new BattleSim(new[] { S("brawler", 1000, Row.Front) }, new[] { S("shambler", 1000, Row.Front) }, 3);
        sim.RunToEnd();
        var r = sim.Result();
        var p = r.Squads[0]; var z = r.Squads[1];
        Assert.Greater(p.Wounded, 0);
        Assert.Greater(p.Wounded, p.Dead);
        Assert.AreEqual(0, z.Wounded);
        Assert.AreEqual(p.Initial, p.Survivors + p.Wounded + p.Dead, 2);
    }

    [Test]
    public void ManualUltOnlyWhenReady()
    {
        var sim = new BattleSim(new[] { S("brawler", 1000, Row.Front, "vex") }, new[] { S("shambler", 3000, Row.Front) }, 5);
        Assert.IsFalse(sim.QueueUltimate(0));
        for (int i = 0; i < 5 && !sim.Squads[0].UltReady; i++) sim.Step();
        Assert.IsTrue(sim.Squads[0].UltReady);
        Assert.IsTrue(sim.QueueUltimate(0));
        var ev = sim.Step();
        Assert.IsTrue(ev.Any(e => e.Type == EventType.Ultimate && e.Source == 0));
        Assert.Greater(sim.Squads[0].BuffSum("atk"), 0f);
    }

    [Test]
    public void TriageRevivesWounded()
    {
        var sim = new BattleSim(new[] { S("brawler", 1000, Row.Front, "ilse") }, new[] { S("shambler", 2000, Row.Front) }, 9);
        while (!sim.Squads[0].UltReady && !sim.Finished) sim.Step();
        float woundedBefore = sim.Squads[0].Wounded;
        Assert.Greater(woundedBefore, 0f);
        sim.QueueUltimate(0);
        var ev = sim.Step();
        var ult = ev.First(e => e.Type == EventType.Ultimate);
        Assert.Greater(ult.Amount, 0f);
        Assert.Less(sim.Squads[0].Wounded, woundedBefore + 1f);
        Assert.GreaterOrEqual(ult.Amount, woundedBefore * 0.25f);
    }

    [Test]
    public void BossLevelsHaveBoss()
    {
        foreach (var l in new[] { 5, 10, 15, 20, 25, 30, 35, 40 })
            Assert.IsTrue(Campaign.Get(l).Enemy.Any(e => Db.Units[e.UnitId].IsBoss));
        Assert.IsFalse(Campaign.Get(4).Enemy.Any(e => Db.Units[e.UnitId].IsBoss));
        Assert.IsFalse(Campaign.Get(39).Enemy.Any(e => Db.Units[e.UnitId].IsBoss));
    }

    [Test]
    public void TimeoutGoesToDefender()
    {
        var sim = new BattleSim(new[] { S("rig", 1000, Row.Front) }, new[] { S("brute", 1000, Row.Front) }, 2);
        sim.RunToEnd();
        Assert.AreEqual(BattleSim.MaxRounds, sim.Round);
        Assert.IsTrue(sim.Squads[0].IsAlive && sim.Squads[1].IsAlive);
        Assert.AreEqual(Side.Enemy, sim.Winner);
    }

    [Test]
    public void CampaignGetBoundsAndValidLevels()
    {
        for (int l = 1; l <= Campaign.LevelCount; l++)
        {
            var lvl = Campaign.Get(l);
            Assert.AreEqual(l, lvl.Level);
            Assert.IsNotEmpty(lvl.Name);
            Assert.Greater(lvl.Enemy.Count, 0);
        }
        Assert.Throws<ArgumentOutOfRangeException>(() => Campaign.Get(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => Campaign.Get(Campaign.LevelCount + 1));
    }

    [Test]
    public void HeroLevelAndCapacityProgression()
    {
        Assert.AreEqual(1, Campaign.HeroLevelForXp(0));
        Assert.AreEqual(5, Campaign.HeroLevelForXp(Campaign.XpForLevel(5)));
        Assert.AreEqual(30, Campaign.HeroLevelForXp(int.MaxValue / 2));
        Assert.AreEqual(600, Campaign.SquadCapacity(0));
        int prev = Campaign.SquadCapacity(0);
        for (int c = 1; c <= Campaign.LevelCount; c++)
        {
            int cur = Campaign.SquadCapacity(c);
            Assert.Greater(cur, prev);
            prev = cur;
        }
    }

    [Test]
    public void TierMultClampsBounds()
    {
        Assert.AreEqual(1f, Db.TierMult(0), 0.0001f);
        Assert.AreEqual(1f, Db.TierMult(-3), 0.0001f);
        Assert.AreEqual(1f, Db.TierMult(1), 0.0001f);
        Assert.AreEqual(Db.TierMult(Db.MaxTier), Db.TierMult(Db.MaxTier + 10), 0.0001f);
        Assert.Greater(Db.TierMult(Db.MaxTier), Db.TierMult(1));
    }

    [Test]
    public void CampaignUnlockHeroMilestones()
    {
        Assert.AreEqual(40, Campaign.LevelCount);
        Assert.AreEqual(8, Db.PlayableHeroes.Length);
        Assert.AreEqual("ilse", Campaign.Get(5).UnlockHeroId);
        Assert.AreEqual("sable", Campaign.Get(10).UnlockHeroId);
        Assert.AreEqual("ox", Campaign.Get(15).UnlockHeroId);
        Assert.AreEqual("volt", Campaign.Get(25).UnlockHeroId);
        Assert.AreEqual("kestrel", Campaign.Get(35).UnlockHeroId);
        Assert.IsNull(Campaign.Get(1).UnlockHeroId);
        Assert.IsNull(Campaign.Get(20).UnlockHeroId);
        Assert.IsNull(Campaign.Get(40).UnlockHeroId);
        Assert.Less(Campaign.Get(40).Enemy[1].Count, 10_000_000);
    }
}
