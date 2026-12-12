using System;
using System.Collections.Generic;

namespace Ashfall.Sim
{
    public struct SquadBonus
    {
        public float AtkMult;
        public float DefBonus;
        public float HpMult;
        public float LethBonus;
        public bool AffinityMatched;

        public static SquadBonus Neutral => new SquadBonus { AtkMult = 1f, DefBonus = 0f, HpMult = 1f, LethBonus = 0f, AffinityMatched = false };
    }

    public struct LaneMarchStats
    {
        public float MeleeShare;
        public float RangedShare;
        public float HeavyShare;
        public float DamageMult;
        public float StartArmor;
        public float RangeMult;
        public float HpMult;
        public float CritBonus;

        public float CounterMultAgainst(UnitClass enemyClass)
        {
            float share = enemyClass == UnitClass.Ranged ? MeleeShare
                        : enemyClass == UnitClass.Heavy ? RangedShare
                        : HeavyShare;
            return 1f + (Counter.Bonus - 1f) * share;
        }

        public static LaneMarchStats Neutral => new LaneMarchStats
        {
            DamageMult = 1f,
            StartArmor = 0f,
            RangeMult = 1f,
            HpMult = 1f,
            CritBonus = 0f,
        };
    }

    /// <summary>Pure-C# computation of Formation troop-class counters and hero passives/affinity.</summary>
    public static class MarchModifiers
    {
        public static SquadBonus ForSquad(SquadSetup s)
        {
            var b = SquadBonus.Neutral;
            if (s == null || string.IsNullOrEmpty(s.UnitId) || !Db.Units.TryGetValue(s.UnitId, out var u))
                return b;
            if (string.IsNullOrEmpty(s.HeroId) || !Db.Heroes.TryGetValue(s.HeroId, out var h))
                return b;

            bool affMatch = h.Affinity.HasValue && h.Affinity.Value == u.Class;
            b.AffinityMatched = affMatch;
            float lvlScale = 1f + 0.03f * Math.Max(0, s.HeroLevel - 1);
            float v = h.PassiveValue * lvlScale * (affMatch ? 1.5f : 1f);

            switch (h.Passive)
            {
                case PassiveType.Atk: b.AtkMult = 1f + v; break;
                case PassiveType.Def: b.DefBonus = Math.Min(0.40f, v * 0.6f); break;
                case PassiveType.Hp: b.HpMult = 1f + v; break;
                case PassiveType.Leth: b.LethBonus = Math.Min(0.45f, v * 0.5f); break;
            }
            return b;
        }

        public static LaneMarchStats ForLane(List<SquadSetup> march)
        {
            var st = LaneMarchStats.Neutral;
            if (march == null || march.Count == 0) return st;

            int total = 0, melee = 0, ranged = 0, heavy = 0;
            for (int i = 0; i < march.Count; i++)
            {
                var m = march[i];
                if (m == null || m.Count <= 0 || !Db.Units.TryGetValue(m.UnitId ?? "", out var u)) continue;
                total += m.Count;
                if (u.Class == UnitClass.Melee) melee += m.Count;
                else if (u.Class == UnitClass.Ranged) ranged += m.Count;
                else heavy += m.Count;
            }
            if (total <= 0) return st;

            st.MeleeShare = melee / (float)total;
            st.RangedShare = ranged / (float)total;
            st.HeavyShare = heavy / (float)total;

            // Composition bonuses
            float armorAdd = 0.08f * st.MeleeShare + 0.12f * st.HeavyShare;
            float rangeAdd = 0.14f * st.RangedShare;
            float atkAdd = 0f;
            float hpAdd = 0f;
            float critAdd = 0f;

            for (int i = 0; i < march.Count; i++)
            {
                var m = march[i];
                if (m == null || m.Count <= 0) continue;
                float weight = m.Count / (float)total;
                var b = ForSquad(m);
                atkAdd += (b.AtkMult - 1f) * weight;
                armorAdd += b.DefBonus * weight;
                hpAdd += (b.HpMult - 1f) * weight;
                critAdd += b.LethBonus * weight;
            }

            st.DamageMult = 1f + Math.Min(0.60f, atkAdd);
            st.StartArmor = Math.Min(0.45f, armorAdd);
            st.RangeMult = 1f + rangeAdd;
            st.HpMult = 1f + Math.Min(0.45f, hpAdd);
            st.CritBonus = Math.Min(0.35f, critAdd);
            return st;
        }

        public static string DescribePassive(HeroDef h, UnitClass unitClass)
        {
            if (h == null) return "";
            bool aff = h.Affinity.HasValue && h.Affinity.Value == unitClass;
            int pct = (int)Math.Round(h.PassiveValue * (aff ? 150f : 100f));
            string stat = h.Passive == PassiveType.Atk ? "ATK" : h.Passive == PassiveType.Def ? "DEF" : h.Passive == PassiveType.Hp ? "HP" : "CRIT";
            return aff ? $"+{pct}% {stat} · AFFINITY +50%" : $"+{pct}% {stat}";
        }
    }
}
