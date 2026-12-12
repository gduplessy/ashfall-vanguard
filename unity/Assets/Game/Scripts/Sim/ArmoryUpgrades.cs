using System;

namespace Ashfall.Sim
{
    public enum ArmoryStat
    {
        Firepower = 0,
        ReinforcedGear = 1,
        RapidDeployment = 2,
        AirstrikeReadiness = 3,
        LuckyCrit = 4,
        SalvageCrew = 5,
    }

    public sealed class ArmoryUpgradeDef
    {
        public ArmoryStat Stat;
        public string Name;
        public string Icon;
        public string PerLevelDesc;
    }

    public struct ArmoryBonuses
    {
        public float DamageMult;
        public float ArmorBonus;
        public float HpMult;
        public int BonusLaneSoldiers;
        public float ArenaSizeMult;
        public float AirstrikeCooldownReduction;
        public float CritChance;
        public float ScrapMult;
    }

    /// <summary>Pure-C# permanent Scrap Armory upgrade catalog and stat math.</summary>
    public static class ArmoryUpgrades
    {
        public const int Count = 6;
        public const int MaxLevel = 5;

        public static readonly ArmoryUpgradeDef[] Catalog =
        {
            new ArmoryUpgradeDef { Stat = ArmoryStat.Firepower, Name = "Firepower", Icon = "icon_damage", PerLevelDesc = "+8% weapon & squad damage" },
            new ArmoryUpgradeDef { Stat = ArmoryStat.ReinforcedGear, Name = "Reinforced Gear", Icon = "icon_armor", PerLevelDesc = "+5% armor & max HP" },
            new ArmoryUpgradeDef { Stat = ArmoryStat.RapidDeployment, Name = "Rapid Deployment", Icon = "icon_soldiers", PerLevelDesc = "+2 Lane troops / +6% Arena HP" },
            new ArmoryUpgradeDef { Stat = ArmoryStat.AirstrikeReadiness, Name = "Airstrike Ready", Icon = "icon_rocket", PerLevelDesc = "-2.5s airstrike recharge" },
            new ArmoryUpgradeDef { Stat = ArmoryStat.LuckyCrit, Name = "Lucky Crit", Icon = "icon_firerate", PerLevelDesc = "+5% chance for 2x crit hits" },
            new ArmoryUpgradeDef { Stat = ArmoryStat.SalvageCrew, Name = "Salvage Crew", Icon = "icon_energy", PerLevelDesc = "+15% Scrap earned" },
        };

        public static int CostForNext(int currentLevel)
        {
            if (currentLevel < 0) currentLevel = 0;
            if (currentLevel >= MaxLevel) return 0;
            return (int)Math.Round(100.0 * Math.Pow(currentLevel + 1, 1.6));
        }

        public static int LevelOf(int[] levels, ArmoryStat stat)
        {
            int idx = (int)stat;
            if (levels == null || idx < 0 || idx >= levels.Length) return 0;
            return Math.Max(0, Math.Min(MaxLevel, levels[idx]));
        }

        public static ArmoryBonuses Compute(int[] levels)
        {
            int fp = LevelOf(levels, ArmoryStat.Firepower);
            int gear = LevelOf(levels, ArmoryStat.ReinforcedGear);
            int deploy = LevelOf(levels, ArmoryStat.RapidDeployment);
            int air = LevelOf(levels, ArmoryStat.AirstrikeReadiness);
            int crit = LevelOf(levels, ArmoryStat.LuckyCrit);
            int salvage = LevelOf(levels, ArmoryStat.SalvageCrew);
            return new ArmoryBonuses
            {
                DamageMult = 1f + 0.08f * fp,
                ArmorBonus = 0.05f * gear,
                HpMult = 1f + 0.05f * gear,
                BonusLaneSoldiers = 2 * deploy,
                ArenaSizeMult = 1f + 0.06f * deploy,
                AirstrikeCooldownReduction = 2.5f * air,
                CritChance = 0.05f * crit,
                ScrapMult = 1f + 0.15f * salvage,
            };
        }
    }
}
