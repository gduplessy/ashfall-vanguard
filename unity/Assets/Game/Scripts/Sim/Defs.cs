using System;
using System.Collections.Generic;

namespace Ashfall.Sim
{
    /// <summary>Counter triangle: Melee beats Ranged, Ranged beats Heavy, Heavy beats Melee.</summary>
    public enum UnitClass { Melee = 0, Ranged = 1, Heavy = 2 }
    public enum Side { Player = 0, Enemy = 1 }
    public enum Row { Front = 0, Back = 1 }

    public struct UnitStats
    {
        public float Atk, Def, Hp, Leth;
        public UnitStats(float atk, float def, float hp, float leth) { Atk = atk; Def = def; Hp = hp; Leth = leth; }
        public UnitStats Scaled(float k) => new UnitStats(Atk * k, Def * k, Hp * k, Leth * k);
    }

    public sealed class UnitDef
    {
        public string Id;
        public string Name;
        public UnitClass Class;
        public UnitStats Base;
        public bool IsZombie;
        public bool IsBoss;
    }

    public enum PassiveType { Atk, Def, Hp, Leth }

    public enum UltType
    {
        Warcry,     // +ATK to own squad for N rounds
        Volley,     // immediate multi-strike on target
        Ram,        // strike + stun target 1 round
        Triage,     // revive share of this battle's wounded across the army
        Incendiary, // damage-over-time on target
        Bulwark,    // army-wide damage reduction
        EmpStorm,   // stuns enemies/boss + chain-shocks the whole screen
        TurretDrop, // deploys an automated twin-gun sentry turret
        Spawn,      // boss: heal self
        Fear,       // boss: enemy army ATK down
        Quake,      // boss: hit every enemy squad
    }

    public sealed class HeroDef
    {
        public string Id;
        public string Name;
        public string Title;
        public UnitClass? Affinity;   // bonus passive x1.5 when leading this class
        public PassiveType Passive;
        public float PassiveValue;    // e.g. 0.15 = +15%
        public UltType Ult;
        public string UltName;
        public string UltDesc;
        public float UltPower;        // meaning depends on Ult
        public int UltDuration;
    }

    public static class Counter
    {
        public const float Bonus = 1.25f;
        public static bool Beats(UnitClass a, UnitClass b) => ((int)b - (int)a + 3) % 3 == 1;
        public static float Mult(UnitClass a, UnitClass b) => Beats(a, b) ? Bonus : 1f;
    }

    public static class Db
    {
        public const int MaxTier = 7;
        public const float TierScale = 1.35f;

        public static readonly Dictionary<string, UnitDef> Units = new Dictionary<string, UnitDef>
        {
            ["brawler"] = new UnitDef { Id = "brawler", Name = "Brawler", Class = UnitClass.Melee, Base = new UnitStats(10, 12, 30, 2) },
            ["marksman"] = new UnitDef { Id = "marksman", Name = "Marksman", Class = UnitClass.Ranged, Base = new UnitStats(14, 6, 20, 4) },
            ["rig"] = new UnitDef { Id = "rig", Name = "War Rig", Class = UnitClass.Heavy, Base = new UnitStats(12, 16, 45, 3) },

            ["shambler"] = new UnitDef { Id = "shambler", Name = "Shambler", Class = UnitClass.Melee, Base = new UnitStats(9, 8, 28, 0), IsZombie = true },
            ["spitter"] = new UnitDef { Id = "spitter", Name = "Spitter", Class = UnitClass.Ranged, Base = new UnitStats(13, 5, 18, 0), IsZombie = true },
            ["brute"] = new UnitDef { Id = "brute", Name = "Brute", Class = UnitClass.Heavy, Base = new UnitStats(12, 14, 50, 0), IsZombie = true },
            ["runner"] = new UnitDef { Id = "runner", Name = "Sprinter", Class = UnitClass.Melee, Base = new UnitStats(12, 4, 18, 0), IsZombie = true },
            ["bloater"] = new UnitDef { Id = "bloater", Name = "Bloater", Class = UnitClass.Heavy, Base = new UnitStats(14, 7, 52, 0), IsZombie = true },
            ["shielder"] = new UnitDef { Id = "shielder", Name = "Riot Walker", Class = UnitClass.Heavy, Base = new UnitStats(10, 18, 85, 0), IsZombie = true },
            ["howler"] = new UnitDef { Id = "howler", Name = "Howler", Class = UnitClass.Ranged, Base = new UnitStats(11, 6, 46, 0), IsZombie = true },
            ["stalker"] = new UnitDef { Id = "stalker", Name = "Stalker", Class = UnitClass.Melee, Base = new UnitStats(16, 6, 42, 0), IsZombie = true },

            ["boss_matriarch"] = new UnitDef { Id = "boss_matriarch", Name = "Bloat Matriarch", Class = UnitClass.Melee, Base = new UnitStats(70, 30, 320, 0), IsZombie = true, IsBoss = true },
            ["boss_ironhide"] = new UnitDef { Id = "boss_ironhide", Name = "Ironhide", Class = UnitClass.Heavy, Base = new UnitStats(85, 48, 520, 0), IsZombie = true, IsBoss = true },
            ["boss_choir"] = new UnitDef { Id = "boss_choir", Name = "The Choir", Class = UnitClass.Ranged, Base = new UnitStats(110, 40, 640, 0), IsZombie = true, IsBoss = true },
            ["boss_leviathan"] = new UnitDef { Id = "boss_leviathan", Name = "Leviathan", Class = UnitClass.Heavy, Base = new UnitStats(140, 62, 950, 0), IsZombie = true, IsBoss = true },
            ["boss_frostjaw"] = new UnitDef { Id = "boss_frostjaw", Name = "Frostjaw", Class = UnitClass.Melee, Base = new UnitStats(165, 72, 1180, 0), IsZombie = true, IsBoss = true },
            ["boss_wyrm"] = new UnitDef { Id = "boss_wyrm", Name = "Tunnel Wyrm", Class = UnitClass.Heavy, Base = new UnitStats(190, 88, 1450, 0), IsZombie = true, IsBoss = true },
            ["boss_helios"] = new UnitDef { Id = "boss_helios", Name = "Helios Hulk", Class = UnitClass.Ranged, Base = new UnitStats(220, 96, 1720, 0), IsZombie = true, IsBoss = true },
            ["boss_sovereign"] = new UnitDef { Id = "boss_sovereign", Name = "Apex Sovereign", Class = UnitClass.Heavy, Base = new UnitStats(260, 115, 2100, 0), IsZombie = true, IsBoss = true },
        };

        public static readonly string[] PlayerUnits = { "brawler", "marksman", "rig" };

        public static readonly Dictionary<string, HeroDef> Heroes = new Dictionary<string, HeroDef>
        {
            ["vex"] = new HeroDef { Id = "vex", Name = "Vex \"Rust\" Marlow", Title = "Breaker", Affinity = UnitClass.Melee, Passive = PassiveType.Atk, PassiveValue = 0.15f,
                Ult = UltType.Warcry, UltName = "Warcry", UltDesc = "+40% ATK to her squad for 3 rounds.", UltPower = 0.40f, UltDuration = 3 },
            ["juno"] = new HeroDef { Id = "juno", Name = "Juno Kade", Title = "Deadeye", Affinity = UnitClass.Ranged, Passive = PassiveType.Leth, PassiveValue = 0.30f,
                Ult = UltType.Volley, UltName = "Overwatch", UltDesc = "Instant triple volley on the target.", UltPower = 3.0f },
            ["brick"] = new HeroDef { Id = "brick", Name = "Brick Halvorsen", Title = "Wrench King", Affinity = UnitClass.Heavy, Passive = PassiveType.Def, PassiveValue = 0.20f,
                Ult = UltType.Ram, UltName = "Battering Ram", UltDesc = "Heavy hit that stuns the target for 1 round.", UltPower = 1.6f, UltDuration = 1 },
            ["ilse"] = new HeroDef { Id = "ilse", Name = "Dr. Ilse Varga", Title = "Field Surgeon", Affinity = null, Passive = PassiveType.Hp, PassiveValue = 0.15f,
                Ult = UltType.Triage, UltName = "Triage", UltDesc = "Returns 30% of this battle's wounded to the fight.", UltPower = 0.30f },
            ["sable"] = new HeroDef { Id = "sable", Name = "Sable", Title = "Firestarter", Affinity = UnitClass.Ranged, Passive = PassiveType.Atk, PassiveValue = 0.10f,
                Ult = UltType.Incendiary, UltName = "Incendiary", UltDesc = "Sets the target ablaze for 3 rounds.", UltPower = 0.6f, UltDuration = 3 },
            ["ox"] = new HeroDef { Id = "ox", Name = "Ox", Title = "The Wall", Affinity = UnitClass.Melee, Passive = PassiveType.Def, PassiveValue = 0.25f,
                Ult = UltType.Bulwark, UltName = "Bulwark", UltDesc = "-50% damage taken by the whole march for 2 rounds.", UltPower = 0.5f, UltDuration = 2 },
            ["volt"] = new HeroDef { Id = "volt", Name = "Volt", Title = "Stormcaller", Affinity = UnitClass.Ranged, Passive = PassiveType.Atk, PassiveValue = 0.20f,
                Ult = UltType.EmpStorm, UltName = "EMP Storm", UltDesc = "Stuns all enemies for 2.5s and chain-shocks the battlefield.", UltPower = 1.8f, UltDuration = 2 },
            ["kestrel"] = new HeroDef { Id = "kestrel", Name = "Kestrel", Title = "Engineer", Affinity = UnitClass.Heavy, Passive = PassiveType.Hp, PassiveValue = 0.20f,
                Ult = UltType.TurretDrop, UltName = "Auto-Turret", UltDesc = "Deploys a twin-gun sentry turret for 10 seconds.", UltPower = 2.0f, UltDuration = 10 },

            ["b_matriarch"] = new HeroDef { Id = "b_matriarch", Name = "Bloat Matriarch", Ult = UltType.Spawn, UltName = "Brood Surge", UltPower = 0.15f },
            ["b_ironhide"] = new HeroDef { Id = "b_ironhide", Name = "Ironhide", Ult = UltType.Ram, UltName = "Furnace Charge", UltPower = 2.0f, UltDuration = 1 },
            ["b_choir"] = new HeroDef { Id = "b_choir", Name = "The Choir", Ult = UltType.Fear, UltName = "Dirge", UltPower = 0.30f, UltDuration = 2 },
            ["b_leviathan"] = new HeroDef { Id = "b_leviathan", Name = "Leviathan", Ult = UltType.Quake, UltName = "Upheaval", UltPower = 0.9f },
            ["b_frostjaw"] = new HeroDef { Id = "b_frostjaw", Name = "Frostjaw", Ult = UltType.Quake, UltName = "Frost Barrage", UltPower = 0.95f },
            ["b_wyrm"] = new HeroDef { Id = "b_wyrm", Name = "Tunnel Wyrm", Ult = UltType.Ram, UltName = "Burrow Eruption", UltPower = 2.1f, UltDuration = 1 },
            ["b_helios"] = new HeroDef { Id = "b_helios", Name = "Helios Hulk", Ult = UltType.Quake, UltName = "Solar Sweep", UltPower = 1.05f },
            ["b_sovereign"] = new HeroDef { Id = "b_sovereign", Name = "Apex Sovereign", Ult = UltType.Quake, UltName = "Sovereign Wrath", UltPower = 1.15f },
        };

        public static readonly string[] PlayableHeroes = { "vex", "juno", "brick", "ilse", "sable", "ox", "volt", "kestrel" };

        public static float TierMult(int tier) => (float)Math.Pow(TierScale, Math.Max(1, Math.Min(MaxTier, tier)) - 1);
    }
}
