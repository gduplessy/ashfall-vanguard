using System.Collections.Generic;
using Ashfall.Sim;
using NUnit.Framework;

public class MarchModifiersTests
{
    [Test]
    public void AffinityMatchGrantsOnePointFiveTimesPassive()
    {
        var matched = MarchModifiers.ForSquad(new SquadSetup { UnitId = "brawler", Count = 500, HeroId = "vex", HeroLevel = 1 });
        var mismatched = MarchModifiers.ForSquad(new SquadSetup { UnitId = "marksman", Count = 500, HeroId = "vex", HeroLevel = 1 });

        Assert.IsTrue(matched.AffinityMatched);
        Assert.IsFalse(mismatched.AffinityMatched);
        Assert.AreEqual(1.15f, mismatched.AtkMult, 0.0001f);
        Assert.AreEqual(1f + 0.15f * 1.5f, matched.AtkMult, 0.0001f);
    }

    [Test]
    public void NullAffinityHeroAppliesExactBasePassiveToAllTroopTypes()
    {
        foreach (var unit in Db.PlayerUnits)
        {
            var b = MarchModifiers.ForSquad(new SquadSetup { UnitId = unit, Count = 500, HeroId = "ilse", HeroLevel = 1 });
            Assert.IsFalse(b.AffinityMatched);
            Assert.AreEqual(1.15f, b.HpMult, 0.0001f);
        }
    }

    [Test]
    public void LaneCounterMultiplierReflectsTroopCompositionShares()
    {
        var allRigs = MarchModifiers.ForLane(new List<SquadSetup> { new SquadSetup { UnitId = "rig", Count = 1000 } });
        Assert.AreEqual(1.25f, allRigs.CounterMultAgainst(UnitClass.Melee), 0.0001f);
        Assert.AreEqual(1.0f, allRigs.CounterMultAgainst(UnitClass.Ranged), 0.0001f);
        Assert.AreEqual(1.0f, allRigs.CounterMultAgainst(UnitClass.Heavy), 0.0001f);

        var halfHalf = MarchModifiers.ForLane(new List<SquadSetup>
        {
            new SquadSetup { UnitId = "rig", Count = 500 },
            new SquadSetup { UnitId = "marksman", Count = 500 },
        });
        Assert.AreEqual(1.125f, halfHalf.CounterMultAgainst(UnitClass.Melee), 0.0001f);
        Assert.AreEqual(1.125f, halfHalf.CounterMultAgainst(UnitClass.Heavy), 0.0001f);
    }

    [Test]
    public void EmptyOrNullMarchReturnsNeutralDefaults()
    {
        var empty = MarchModifiers.ForLane(new List<SquadSetup>());
        Assert.AreEqual(1f, empty.DamageMult);
        Assert.AreEqual(0f, empty.StartArmor);
        Assert.AreEqual(1f, empty.RangeMult);
        Assert.AreEqual(1f, empty.HpMult);
        Assert.AreEqual(1f, empty.CounterMultAgainst(UnitClass.Melee));

        var nullMarch = MarchModifiers.ForLane(null);
        Assert.AreEqual(1f, nullMarch.DamageMult);
    }
}
