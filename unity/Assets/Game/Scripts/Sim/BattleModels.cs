using System.Collections.Generic;
using System.Linq;

namespace Ashfall.Sim
{
    public sealed class SquadSetup
    {
        public string UnitId;
        public int Tier = 1;
        public int Count;
        public Row Row;
        public string HeroId;     // optional
        public int HeroLevel = 1;
        public float StatMult = 1f; // enemy level scaling
    }

    public sealed class SquadResult
    {
        public int SquadId;
        public Side Side;
        public string UnitId;
        public int Tier;
        public string HeroId;
        public int Initial, Survivors, Wounded, Dead, Kills;
        public float DamageDealt;
    }

    public sealed class BattleResult
    {
        public Side Winner;
        public int Rounds, AlphasSlain;
        // Transient settlement. Only a first campaign clear can offer the next deployment.
        public int Stars, NextZone, TroopsPerType, HeroXp, Scrap;
        public bool Endless;
        public readonly List<SquadResult> Squads = new List<SquadResult>();
        public SquadResult Mvp => Squads.Where(s => s.Side == Side.Player).OrderByDescending(s => s.DamageDealt).FirstOrDefault();
    }
}
