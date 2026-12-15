using System;
using System.Linq;
using Ashfall.Sim;
using NUnit.Framework;

public class SimTests
{
    [TestCase(-1f)]
    [TestCase(1f)]
    public void SteeringSelectsUpgradeWithoutLockingOutTheCentre(float side)
    {
        float crate = side * 1.75f;
        Assert.IsTrue(CombatTuning.CanFocusUpgrade(side * 2.8f, crate));
        Assert.IsFalse(CombatTuning.CanFocusUpgrade(-side * 0.61f, crate));
        Assert.IsTrue(CombatTuning.CanFocusUpgrade(-side * 0.6f, crate));
        Assert.IsTrue(CombatTuning.CanFocusUpgrade(0f, crate));
        Assert.IsTrue(CombatTuning.CanFocusUpgrade(-side * 2.8f, 0f));
    }

    [TestCase(true)]
    [TestCase(false)]
    public void RescueCrossingsMirrorWithoutPenalizingTheSafeGap(bool left)
    {
        float side = left ? -1f : 1f;
        Assert.AreEqual(3, CombatTuning.CrossingDelta(side * 2.8f, left, false));
        Assert.AreEqual(6, CombatTuning.CrossingDelta(side * CombatTuning.RescueLaneX, left, true));
        Assert.AreEqual(0, CombatTuning.CrossingDelta(0f, left, true));
        Assert.AreEqual(0, CombatTuning.CrossingDelta(-side * 0.55f, left, false));
        Assert.AreEqual(-3, CombatTuning.CrossingDelta(-side * 0.65f, left, false));
        Assert.AreEqual(-3, CombatTuning.CrossingDelta(-side * 2.8f, left, true));
    }

    [Test]
    public void FrontRankResolvesOccupiedLaneWhileTheGapAllowsLateSteering()
    {
        Assert.IsTrue(CombatTuning.CrossingReached(2.5f, 2.85f, 6));
        Assert.IsFalse(CombatTuning.CrossingReached(2.7f, 2.85f, 6));
        Assert.IsTrue(CombatTuning.CrossingReached(2.5f, 2.85f, -3));
        Assert.IsFalse(CombatTuning.CrossingReached(2.7f, 2.85f, -3));
        Assert.IsFalse(CombatTuning.CrossingReached(2.5f, 2.85f, 0));
        Assert.IsTrue(CombatTuning.CrossingReached(0.5f, 2.85f, 0));
        Assert.IsFalse(CombatTuning.CrossingReached(0.6f, 2.85f, 0));
        Assert.IsTrue(CombatTuning.CrossingReached(0.55f, 2.85f, -3));
        Assert.IsTrue(CombatTuning.CrossingReached(-1.2f, 0.8f, 3));
    }

    [Test]
    public void CounterTriangle()
    {
        Assert.IsTrue(Counter.Beats(UnitClass.Melee, UnitClass.Ranged));
        Assert.IsTrue(Counter.Beats(UnitClass.Ranged, UnitClass.Heavy));
        Assert.IsTrue(Counter.Beats(UnitClass.Heavy, UnitClass.Melee));
        Assert.IsFalse(Counter.Beats(UnitClass.Ranged, UnitClass.Melee));
        Assert.IsFalse(Counter.Beats(UnitClass.Melee, UnitClass.Melee));
        Assert.AreEqual(Counter.Bonus, Counter.Mult(UnitClass.Melee, UnitClass.Ranged));
        Assert.AreEqual(1f, Counter.Mult(UnitClass.Melee, UnitClass.Heavy));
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

    [Test]
    public void CombatTuningMonotonicBossHpAndStarThresholds()
    {
        Assert.Greater(CombatTuning.LaneAlphaHp(20), CombatTuning.LaneAlphaHp(1));
        Assert.Greater(CombatTuning.ArenaBossHp(40), CombatTuning.ArenaBossHp(5));
        Assert.AreEqual(3, CombatTuning.ComputeStars(0.85f, 5, false));
        Assert.AreEqual(2, CombatTuning.ComputeStars(0.85f, 5, true));
        Assert.AreEqual(2, CombatTuning.ComputeStars(0.40f, 18, true));
        Assert.AreEqual(1, CombatTuning.ComputeStars(0.25f, 4, true));
    }

    [Test]
    public void ZoneRecordPersistsBestStarsTimeAndCombo()
    {
        var s = ProgressionState.CreateNew();
        var (st1, nb1) = s.RecordZoneWin(1, 52, 12, 0.55f, false);
        Assert.AreEqual(2, st1);
        Assert.IsTrue(nb1);
        Assert.AreEqual(52, s.GetRecord(1).bestSeconds);

        var (st2, nb2) = s.RecordZoneWin(1, 41, 25, 0.90f, false);
        Assert.AreEqual(3, st2);
        Assert.IsTrue(nb2);
        Assert.AreEqual(41, s.GetRecord(1).bestSeconds);
        Assert.AreEqual(25, s.GetRecord(1).bestCombo);
        Assert.AreEqual(3, s.GetRecord(1).stars);

        var (_, nb3) = s.RecordZoneWin(1, 60, 10, 0.40f, true);
        Assert.IsFalse(nb3);
        Assert.AreEqual(41, s.GetRecord(1).bestSeconds);
    }
}
