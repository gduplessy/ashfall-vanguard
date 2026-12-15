using System;
using System.Collections.Generic;

namespace Ashfall.Sim
{
    /// <summary>Shared real-time combat scaling tables consumed by LaneScreen, ArenaScreen, and tools/balance.</summary>
    public static class CombatTuning
    {
        public static readonly float[] WeaponTierDps = { 2.9f, 5.0f, 6.9f, 9.4f, 11.6f, 14.5f, 18.5f };

        // The squad centre determines the route. A larger formation never widens the hitbox.
        public const float RescueLaneX = 2.05f;
        public const float RoadblockWidth = 2.9f;

        // Inside the safe gap either upgrade is eligible. Single central upgrades are always eligible.
        public static bool CanFocusUpgrade(float squadX, float crateX)
            => Math.Abs(squadX) <= 0.6f || crateX * squadX >= 0f;

        public static int CrossingDelta(float squadX, bool crewOnLeft, bool linked)
        {
            float towardCrew = crewOnLeft ? -squadX : squadX;
            if (towardCrew <= -RescueLaneX + RoadblockWidth / 2f) return -3;
            if (Math.Abs(towardCrew - RescueLaneX) <= 1.18f) return linked ? 6 : 3;
            return 0;
        }

        // Resolve an occupied lane at front-rank contact. The middle remains
        // steerable until the centre passes the row, even for a large squad.
        public static bool CrossingReached(float gap, float crowdRadius, int delta)
            => gap <= (delta != 0 ? Math.Max(0.55f, crowdRadius * 0.9f) : 0.55f);

        public static float ZombieBaseHp(string kind)
        {
            switch (kind)
            {
                case "runner": return 18f;
                case "spitter": return 20f;
                case "stalker": return 40f;
                case "howler": return 45f;
                case "bloater": return 48f;
                case "shielder": return 95f;
                case "brute": return 160f;
                default: return 26f;
            }
        }

        public static float LaneAlphaHp(int level) =>
            1400f * Campaign.EnemyHpScale(level) * (1f + Math.Max(1, level) * 0.05f);

        public static float ArenaBossHp(int level) =>
            1400f * Campaign.EnemyHpScale(level) * (1f + Math.Max(1, level) * 0.05f) * 1.3f;

        public static float EstimateLaneDps(int totalTroops, int tier, int heroLevelSum, float armoryDmgMult, float marchDmgMult, int weaponTier)
        {
            float soldiers = Math.Max(8f, (float)Math.Round(6.0 * Math.Sqrt(Math.Max(1, totalTroops) / 100.0)));
            float baseDmg = Db.TierMult(tier) * (1f + 0.02f * heroLevelSum) * armoryDmgMult * marchDmgMult;
            int wt = Math.Max(0, Math.Min(WeaponTierDps.Length - 1, weaponTier));
            // Assume mid-run squad growth (~2.4x soldiers from gates/crates) and ~1.5x crate ROF/DMG buffs
            return soldiers * 2.4f * WeaponTierDps[wt] * 1.5f * baseDmg;
        }

        public static float EstimateArenaDps(List<SquadSetup> march, float armoryDmgMult)
        {
            if (march == null || march.Count == 0) return 0f;
            float totalDps = 0f;
            for (int i = 0; i < march.Count; i++)
            {
                var m = march[i];
                if (m == null || m.Count <= 0) continue;
                float tier = Db.TierMult(m.Tier) * (1f + 0.03f * (m.HeroId != null ? m.HeroLevel : 0));
                int n = Math.Max(4, Math.Min(16, (int)Math.Round(4.0 * Math.Sqrt(m.Count / 100.0))));
                float dps;
                if (m.UnitId == "brawler") dps = 9f;
                else if (m.UnitId == "marksman") dps = 4.6f;
                else { dps = 16f; n = Math.Max(2, n / 3); }
                var bonus = MarchModifiers.ForSquad(m);
                totalDps += n * dps * tier * armoryDmgMult * bonus.AtkMult * (1f + bonus.LethBonus);
            }
            return totalDps * 1.4f; // supply crates + hero ults + airstrikes
        }

        public static int ComputeStars(float surviveRatio, int bestCombo, bool anySquadWiped)
        {
            if (surviveRatio >= 0.80f && !anySquadWiped) return 3;
            if (surviveRatio >= 0.50f || bestCombo >= 15) return 2;
            return 1;
        }
    }
}
