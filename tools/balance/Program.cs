using System; using System.Collections.Generic; using System.Linq; using Ashfall.Sim;
var count = new Dictionary<string,int>{{"brawler",800},{"marksman",800},{"rig",800}};
var heroes = new List<string>{"vex","juno","brick"}; var xp = new Dictionary<string,int>{{"vex",0},{"juno",0},{"brick",0}};
int cleared=0, tier=1;
for (int L=1; L<=Campaign.LevelCount; L++){
  bool won=false; int attempts=0;
  while(!won && attempts<6){
    attempts++;
    var lvl=Campaign.Get(L); int cap=Campaign.SquadCapacity(cleared);
    var plan=new[]{("brawler",Row.Front,new[]{"vex","ox"}),("rig",Row.Front,new[]{"brick","ilse"}),("marksman",Row.Back,new[]{"juno","sable"})};
    var free=new List<string>(heroes);
    var setups=new List<SquadSetup>();
    foreach(var (u,row,prefs) in plan){ var h=prefs.FirstOrDefault(free.Contains) ?? free[0]; free.Remove(h);
      setups.Add(new SquadSetup{UnitId=u,Tier=tier,Count=Math.Min(cap,count[u]),Row=row,HeroId=h,HeroLevel=Campaign.HeroLevelForXp(xp[h])}); }
    var sim=new BattleSim(setups,lvl.Enemy,L*31+attempts){AutoPlayerUlts=true}; sim.RunToEnd(); var r=sim.Result();
    won=r.Winner==Side.Player; int dead=0,wounded=0,surv=0;
    foreach(var s in r.Squads.Where(s=>s.Side==Side.Player)){ count[s.UnitId]-=s.Dead; dead+=s.Dead; wounded+=s.Wounded; surv+=s.Survivors; }
    var pAll=r.Squads.Where(s=>s.Side==Side.Player).Sum(s=>s.Initial);
    var eLeft=r.Squads.Where(s=>s.Side==Side.Enemy).Sum(s=>s.Survivors); var eAll=r.Squads.Where(s=>s.Side==Side.Enemy).Sum(s=>s.Initial);
    Console.WriteLine($"L{L,2} {(lvl.IsBoss?"BOSS":"    ")} try{attempts} {(won?"WIN ":"LOSS")} rounds={r.Rounds,2} cap={cap} T{tier} pool={count["brawler"]}/{count["rig"]}/{count["marksman"]} player {surv}/{pAll} dead={dead} wnd={wounded} | enemy left {eLeft}/{eAll}");
    if(won){ cleared++; foreach(var u in Db.PlayerUnits) count[u]+=lvl.RewardTroops; tier=Math.Max(tier,lvl.RewardTier);
      foreach(var h in setups.Select(s=>s.HeroId)) xp[h]+=lvl.RewardHeroXp;
      if(L==5){heroes.Add("ilse");xp["ilse"]=xp["vex"];} if(L==10){heroes.Add("sable");xp["sable"]=xp["vex"];} if(L==15){heroes.Add("ox");xp["ox"]=xp["vex"];}
    } else foreach(var u in Db.PlayerUnits) count[u]+=lvl.RewardTroops/3;
  }
  if(!won){Console.WriteLine("STUCK"); return 1;}
}
return 0;
