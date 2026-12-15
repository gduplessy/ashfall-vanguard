using Ashfall.Sim;
using NUnit.Framework;

public class ArmoryTests
{
    [Test]
    public void CostScalesAndCapsAtMaxLevel()
    {
        int c0 = ArmoryUpgrades.CostForNext(0);
        int c1 = ArmoryUpgrades.CostForNext(1);
        int c4 = ArmoryUpgrades.CostForNext(4);
        Assert.AreEqual(100, c0);
        Assert.Greater(c1, c0);
        Assert.Greater(c4, c1);
        Assert.AreEqual(0, ArmoryUpgrades.CostForNext(ArmoryUpgrades.MaxLevel));
    }

    [Test]
    public void TryBuyUpgradeDeductsScrapAndRejectsInsufficientOrMax()
    {
        var s = ProgressionState.CreateNew();
        s.scrap = 50;
        Assert.IsFalse(s.TryBuyUpgrade((int)ArmoryStat.Firepower));
        Assert.AreEqual(50, s.scrap);
        Assert.AreEqual(0, s.upgrades[0]);

        s.scrap = 10000;
        for (int i = 0; i < ArmoryUpgrades.MaxLevel; i++)
        {
            int before = s.scrap;
            int cost = ArmoryUpgrades.CostForNext(i);
            Assert.IsTrue(s.TryBuyUpgrade((int)ArmoryStat.Firepower));
            Assert.AreEqual(before - cost, s.scrap);
            Assert.AreEqual(i + 1, s.upgrades[0]);
        }
        // Maxed out rejects further buys
        int scrapAtMax = s.scrap;
        Assert.IsFalse(s.TryBuyUpgrade((int)ArmoryStat.Firepower));
        Assert.AreEqual(scrapAtMax, s.scrap);
    }

    [Test]
    public void ComputeBonusesStackCleanlyAndSanitizeHandlesLegacyNullUpgrades()
    {
        var s = ProgressionState.CreateNew();
        s.upgrades = null;
        s.scrap = -99;
        s.Sanitize();
        Assert.AreEqual(0, s.scrap);
        Assert.AreEqual(ArmoryUpgrades.Count, s.upgrades.Length);

        s.upgrades[(int)ArmoryStat.Firepower] = 5;
        s.upgrades[(int)ArmoryStat.LuckyCrit] = 4;
        s.upgrades[(int)ArmoryStat.SalvageCrew] = 2;
        var b = s.GetArmoryBonuses();
        Assert.AreEqual(1.40f, b.DamageMult, 0.001f);
        Assert.AreEqual(0.20f, b.CritChance, 0.001f);
        Assert.AreEqual(1.30f, b.ScrapMult, 0.001f);
    }

    [Test]
    public void BattleResultAwardsScrapOnVictoryAndDefeat()
    {
        var s = ProgressionState.CreateNew();
        var winRes = new BattleResult { Winner = Side.Player, Rounds = 20 };
        s.ApplyBattleResult(winRes, Campaign.Get(1));
        Assert.Greater(s.scrap, 0);

        int afterWin = s.scrap;
        var loseRes = new BattleResult { Winner = Side.Enemy, Rounds = 10 };
        s.ApplyBattleResult(loseRes, Campaign.Get(2));
        Assert.Greater(s.scrap, afterWin);
    }
}
