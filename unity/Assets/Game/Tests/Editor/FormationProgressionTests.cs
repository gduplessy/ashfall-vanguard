using System.Linq;
using Ashfall.Sim;
using NUnit.Framework;

public class FormationProgressionTests
{
    static BattleResult Victory(ProgressionState state)
    {
        var result = new BattleResult { Winner = Side.Player };
        foreach (var squad in state.BuildMarch())
        {
            int dead = squad.Count / 10;
            result.Squads.Add(new SquadResult
            {
                Side = Side.Player, UnitId = squad.UnitId, HeroId = squad.HeroId,
                Initial = squad.Count, Dead = dead, Survivors = squad.Count - dead,
            });
        }
        return result;
    }

    [Test]
    public void DefaultMarchKeepsPaceWithCapacityThroughAllZones()
    {
        var state = ProgressionState.CreateNew();
        for (int level = 1; level <= Campaign.LevelCount; level++)
        {
            var zone = Campaign.Get(level);
            int stock = state.brawler - state.Capacity / 10 + zone.RewardTroops;
            state.ApplyBattleResult(Victory(state), zone);
            state.Sanitize();

            Assert.AreEqual(3 * Campaign.SquadCapacity(level), state.BuildMarch().Sum(m => m.Count), $"Zone {level}");
            foreach (var unit in Db.PlayerUnits)
                Assert.AreEqual(stock, state.Troops(unit), $"Zone {level}, {unit}");
        }
    }

    [Test]
    public void FirstClearPreservesPartialAndEmptySlots()
    {
        var state = ProgressionState.CreateNew();
        int custom = state.Capacity - 1;
        state.slots[1].count = custom;
        state.slots[2].count = 0;

        state.ApplyBattleResult(Victory(state), Campaign.Get(1));

        Assert.AreEqual(state.Capacity, state.slots[0].count);
        Assert.AreEqual(custom, state.slots[1].count);
        Assert.AreEqual(0, state.slots[2].count);
        Assert.AreEqual("juno", state.slots[2].heroId);
    }

    [Test]
    public void FullSlotsOnlyGrowFromUncommittedTroopsOfTheirType()
    {
        var state = ProgressionState.CreateNew();
        foreach (var slot in state.slots) slot.unitId = "brawler";
        state.slots[2].count = 450;
        state.brawler = 1650;

        state.ApplyBattleResult(Victory(state), Campaign.Get(1));

        // 1,650 - 165 dead + 340 recruits leaves only 175 of the 190 extra places fillable.
        Assert.AreEqual(1825, state.brawler);
        Assert.AreEqual(450, state.slots[2].count);
        Assert.AreEqual(state.brawler, state.BuildMarch().Sum(m => m.Count));
        Assert.IsTrue(state.slots.All(slot => slot.count <= state.Capacity));
    }

    [Test]
    public void SwappingHeroesPreservesSlotsAndRejectsLockedHeroes()
    {
        var state = ProgressionState.CreateNew();
        Assert.IsTrue(state.AssignHero(0, "juno"));
        Assert.IsFalse(state.AssignHero(0, "volt"));
        Assert.IsFalse(state.AssignHero(-1, "vex"));
        Assert.IsFalse(state.AssignHero(3, null));
        Assert.IsTrue(state.AssignHero(1, "brick"));
        CollectionAssert.AreEqual(new[] { "juno", "brick", "vex" }, state.slots.Select(s => s.heroId));
        Assert.IsTrue(state.AssignHero(2, null));
        Assert.IsTrue(state.AssignHero(2, "brick"));
        state.Sanitize();
        CollectionAssert.AreEqual(new[] { "juno", null, "brick" }, state.slots.Select(s => s.heroId));
        CollectionAssert.AreEqual(new[] { "brawler", "rig", "marksman" }, state.slots.Select(s => s.unitId));
    }

    [TestCase(0, 1, true)]
    [TestCase(1, 1, false)]
    [TestCase(0, 5, false)]
    public void PreviewMatchesTroopsAndHeroXpAwarded(int cleared, int zone, bool firstClear)
    {
        var state = ProgressionState.CreateNew();
        state.cleared = cleared;
        var level = Campaign.Get(zone);
        var preview = state.VictoryRewards(level);
        Assert.AreEqual(firstClear, preview.first);
        Assert.AreEqual(firstClear ? level.RewardTroops : level.RewardTroops / 3, preview.troops);
        Assert.AreEqual(firstClear ? level.RewardHeroXp : level.RewardHeroXp / 2, preview.xp);
        var march = Victory(state);
        int expected = state.brawler - march.Squads.Single(s => s.UnitId == "brawler").Dead + preview.troops;
        state.ApplyBattleResult(march, level);
        Assert.AreEqual(expected, state.brawler);
        Assert.AreEqual(preview.xp, state.heroes.Single(h => h.id == "vex").xp);
    }
}
