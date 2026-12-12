using System;
using System.Collections.Generic;
using System.Linq;

namespace Ashfall.Sim
{
    public sealed class LevelDef
    {
        public int Level;
        public string Name;
        public bool IsBoss;
        public string Background; // per-stage map: lane_LL (scrolling road) or arena_LL (boss arena)
        public List<SquadSetup> Enemy = new List<SquadSetup>();
        public int RewardTroops;
        public int RewardTier;
        public int RewardHeroXp;
        public string UnlockHeroId;
    }

    /// <summary>Deterministic PvE level generator for the Horde Map.</summary>
    public static class Campaign
    {
        public const int LevelCount = 40;
        public const int BossMass = 100; // bosses are 100 "mass" units so damage output decays with HP

        public static readonly string[] SectorNames =
        {
            "The Outskirts", "Iron Corridor", "The Burn", "The Maw",
            "Frozen Harbor", "Sunken Subway", "Dead Solar", "Ground Zero",
        };

        static readonly string[] Names =
        {
            "Gas Station Outpost", "Shattered Mall", "Route 9 Pileup", "Flooded Underpass", "Brood Nest",
            "Rail Yard", "Old Precinct", "Cinder Blocks", "Tunnel Gate", "Iron Graveyard",
            "Chem Works", "Radio Tower", "Burnt Suburbs", "Stadium Ruins", "Cathedral of Teeth",
            "Dam Spillway", "Quarantine Wall", "Airfield Husk", "Sinkhole District", "The Maw",
            "Icebound Pier", "Drydock Hull", "Frozen Cranes", "Breakwater Road", "Frostjaw Reef",
            "Flooded Concourse", "Metro Line 4", "Derailment Vault", "Signal Junction", "Wyrm Terminus",
            "Mirror Flats", "Collector Ridge", "Cooling Towers", "Substation Nine", "Helios Core",
            "Ash Boulevard", "Crater Perimeter", "Obsidian Spire", "The Fallout Line", "Ground Zero",
        };

        static readonly string[] Bosses =
        {
            "boss_matriarch", "boss_ironhide", "boss_choir", "boss_leviathan",
            "boss_frostjaw", "boss_wyrm", "boss_helios", "boss_sovereign",
        };
        static readonly string[] BossHeroes =
        {
            "b_matriarch", "b_ironhide", "b_choir", "b_leviathan",
            "b_frostjaw", "b_wyrm", "b_helios", "b_sovereign",
        };

        /// <summary>Smooth enemy HP scaling across L1-40 with gentle late-game dampening above L20.</summary>
        public static float EnemyHpScale(int level)
        {
            int l = Math.Max(1, level);
            return (float)(Math.Pow(1.13, Math.Min(l - 1, 19)) * Math.Pow(1.09, Math.Max(0, l - 20)));
        }

        public static LevelDef Get(int level)
        {
            if (level < 1 || level > LevelCount) throw new ArgumentOutOfRangeException(nameof(level));
            var d = new LevelDef
            {
                Level = level,
                Name = Names[level - 1],
                IsBoss = level % 5 == 0,
                Background = (level % 5 == 0 ? "arena_" : "lane_") + level.ToString("00"),
                RewardTroops = 250 + level * 90,
                RewardTier = Math.Min(Db.MaxTier, 1 + level / 6),
                RewardHeroXp = 60 + level * 25,
                UnlockHeroId = level == 5 ? "ilse" : level == 10 ? "sable" : level == 15 ? "ox" : level == 25 ? "volt" : level == 35 ? "kestrel" : null,
            };
            float statMult = 1f + 0.085f * Math.Min(level - 1, 19) + 0.055f * Math.Max(0, level - 20);
            int baseCount = (int)Math.Min(1_000_000, 470 * EnemyHpScale(level));
            var rng = new Random(level * 7919);

            if (d.IsBoss)
            {
                int b = level / 5 - 1;
                float bossStat = 1.4f + 0.14f * Math.Min(level - 5, 15) + 0.09f * Math.Max(0, level - 20);
                d.Enemy.Add(new SquadSetup { UnitId = Bosses[b], Count = BossMass, Row = Row.Front, HeroId = BossHeroes[b], StatMult = bossStat });
                d.Enemy.Add(new SquadSetup { UnitId = "shambler", Count = baseCount / 2, Row = Row.Front, StatMult = statMult });
                d.Enemy.Add(new SquadSetup { UnitId = "spitter", Count = baseCount / 3, Row = Row.Back, StatMult = statMult });
            }
            else
            {
                string[] pool = { "shambler", "spitter", "brute" };
                string f1 = level <= 2 ? "shambler" : pool[rng.Next(3)];
                string f2 = level <= 3 ? "shambler" : pool[rng.Next(3)];
                string bk = level <= 1 ? "shambler" : (rng.Next(2) == 0 ? "spitter" : pool[rng.Next(3)]);
                d.Enemy.Add(new SquadSetup { UnitId = f1, Count = baseCount, Row = Row.Front, StatMult = statMult });
                d.Enemy.Add(new SquadSetup { UnitId = f2, Count = baseCount, Row = Row.Front, StatMult = statMult });
                d.Enemy.Add(new SquadSetup { UnitId = bk, Count = (int)(baseCount * 0.8), Row = Row.Back, StatMult = statMult });
            }
            return d;
        }

        public static int HeroLevelForXp(int xp)
        {
            int lvl = 1;
            while (lvl < 30 && xp >= XpForLevel(lvl + 1)) lvl++;
            return lvl;
        }

        public static int XpForLevel(int lvl) => (int)(100 * Math.Pow(lvl - 1, 1.5));

        public static int SquadCapacity(int levelsCleared) => 600 + 95 * levelsCleared;
    }
}
