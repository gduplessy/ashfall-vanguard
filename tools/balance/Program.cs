using System;
using System.Linq;
using Ashfall.Sim;

// Live real-time Lane / Arena campaign balance sweep using shared CombatTuning & ProgressionState.
var state = ProgressionState.CreateNew();
for (int L = 1; L <= Campaign.LevelCount; L++)
{
    var lvl = Campaign.Get(L);
    // Spend earned scrap greedily on Firepower -> Gear -> Crit -> Deploy
    int[] priority = { (int)ArmoryStat.Firepower, (int)ArmoryStat.LuckyCrit, (int)ArmoryStat.ReinforcedGear, (int)ArmoryStat.RapidDeployment };
    foreach (int up in priority)
        while (state.TryBuyUpgrade(up)) { }

    // Fill all 3 slots up to capacity
    for (int i = 0; i < 3; i++)
        state.slots[i].count = Math.Min(state.Capacity, state.Available(state.slots[i].unitId, i));

    var march = state.BuildMarch();
    var armory = state.GetArmoryBonuses();
    var laneStats = MarchModifiers.ForLane(march);
    int totalTroops = march.Sum(m => m.Count);
    int heroLvlSum = march.Where(m => m.HeroId != null).Sum(m => m.HeroLevel);

    float bossHp = lvl.IsBoss ? CombatTuning.ArenaBossHp(L) : CombatTuning.LaneAlphaHp(L);
    float dps = lvl.IsBoss
        ? CombatTuning.EstimateArenaDps(march, armory.DamageMult * (1f + armory.CritChance))
        : CombatTuning.EstimateLaneDps(totalTroops, state.tier, heroLvlSum, armory.DamageMult * (1f + armory.CritChance), laneStats.DamageMult, Math.Min(5, 2 + L / 5));

    float killTime = bossHp / Math.Max(1f, dps);
    bool winnable = killTime <= 180f;
    Console.WriteLine($"L{L,2} {(lvl.IsBoss ? "ARENA" : "LANE ")} T{state.tier} cap={state.Capacity,4} troops={totalTroops,5} scrap={state.scrap,5} | dps={dps,7:F0} bossHp={bossHp,9:F0} ttk={killTime,5:F1}s");
    if (!winnable)
    {
        Console.WriteLine($"UNWINNABLE at L{L}: ttk={killTime:F1}s");
        return 1;
    }

    var res = new BattleResult { Winner = Side.Player, Rounds = (int)Math.Round(killTime + 25) };
    int id = 0;
    foreach (var m in march)
    {
        int dead = (int)Math.Round(m.Count * 0.04);
        res.Squads.Add(new SquadResult { SquadId = id++, Side = Side.Player, UnitId = m.UnitId, Tier = m.Tier, HeroId = m.HeroId, Initial = m.Count, Survivors = m.Count - dead, Dead = dead });
    }
    res.Squads.Add(new SquadResult { SquadId = id++, Side = Side.Enemy, UnitId = "shambler", Initial = 60, Dead = 60 });
    state.ApplyBattleResult(res, lvl);
}
Console.WriteLine($"ALL {Campaign.LevelCount} ZONES WINNABLE (Final T{state.tier}, Scrap {state.scrap}, Heroes {state.heroes.Count})");
return 0;
