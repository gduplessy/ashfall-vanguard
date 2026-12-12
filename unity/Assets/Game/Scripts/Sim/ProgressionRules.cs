using System;
using System.Collections.Generic;
using System.Linq;

namespace Ashfall.Sim
{
    [Serializable]
    public class HeroSave
    {
        public string id;
        public int xp;
    }

    [Serializable]
    public class SlotSave
    {
        public string heroId;
        public string unitId;
        public int count;
    }

    /// <summary>Pure-C# campaign progression state and rules (zero UnityEngine dependencies).</summary>
    [Serializable]
    public class ProgressionState
    {
        public int cleared;                         // highest level cleared
        public int tier = 1;                        // troop tier, applies to all types
        public int brawler = 800, marksman = 800, rig = 800;
        public List<HeroSave> heroes = new List<HeroSave>();
        public SlotSave[] slots = new SlotSave[3];
        public bool autoUlts;
        public bool devUnlock;                      // TEMP testing: every zone selectable; progression unchanged
        public int speed = 1;

        public static readonly Row[] SlotRows = { Row.Front, Row.Front, Row.Back };
        public static readonly string[] SlotNames = { "Front Left", "Front Right", "Back Line" };

        public static ProgressionState CreateNew()
        {
            var d = new ProgressionState();
            d.InitNewGame();
            return d;
        }

        public void InitNewGame()
        {
            heroes.Clear();
            foreach (var h in new[] { "vex", "juno", "brick" })
                heroes.Add(new HeroSave { id = h });
            ResetSlots();
        }

        public void ResetSlots()
        {
            int cap = Capacity;
            slots = new[]
            {
                new SlotSave { heroId = Has("vex") ? "vex" : null, unitId = "brawler", count = Math.Min(cap, brawler) },
                new SlotSave { heroId = Has("brick") ? "brick" : null, unitId = "rig", count = Math.Min(cap, rig) },
                new SlotSave { heroId = Has("juno") ? "juno" : null, unitId = "marksman", count = Math.Min(cap, marksman) },
            };
        }

        public int Capacity => Campaign.SquadCapacity(cleared);
        public bool Has(string heroId) => heroes != null && heroes.Any(h => h != null && h.id == heroId);
        public int HeroLevel(string heroId) => Campaign.HeroLevelForXp(heroes?.FirstOrDefault(h => h != null && h.id == heroId)?.xp ?? 0);

        public int Troops(string unit) => unit == "brawler" ? brawler : unit == "marksman" ? marksman : rig;

        public void AddTroops(string unit, int n)
        {
            if (unit == "brawler") brawler = Math.Max(0, brawler + n);
            else if (unit == "marksman") marksman = Math.Max(0, marksman + n);
            else rig = Math.Max(0, rig + n);
        }

        /// <summary>Troops of a type not already committed to other slots.</summary>
        public int Available(string unit, int exceptSlot)
        {
            int used = 0;
            if (slots != null)
            {
                for (int i = 0; i < slots.Length; i++)
                    if (i != exceptSlot && slots[i] != null && slots[i].unitId == unit)
                        used += Math.Max(0, slots[i].count);
            }
            return Math.Max(0, Troops(unit) - used);
        }

        public List<SquadSetup> BuildMarch()
        {
            var list = new List<SquadSetup>();
            if (slots == null) return list;
            for (int i = 0; i < Math.Min(3, slots.Length); i++)
            {
                var s = slots[i];
                if (s == null || s.count <= 0) continue;
                list.Add(new SquadSetup
                {
                    UnitId = s.unitId,
                    Count = s.count,
                    Row = SlotRows[i],
                    Tier = tier,
                    HeroId = s.heroId,
                    HeroLevel = s.heroId != null ? HeroLevel(s.heroId) : 1,
                });
            }
            return list;
        }

        /// <summary>Apply battle outcome to progression state. Returns a human-readable reward summary.</summary>
        public List<string> ApplyBattleResult(BattleResult r, LevelDef level)
        {
            var notes = new List<string>();
            foreach (var s in r.Squads.Where(s => s.Side == Side.Player))
                AddTroops(s.UnitId, -s.Dead);
            if (r.Winner == Side.Player)
            {
                bool first = level.Level == cleared + 1; // dev-unlocked skips do not advance progression
                int troops = first ? level.RewardTroops : level.RewardTroops / 3;
                foreach (var u in Db.PlayerUnits) AddTroops(u, troops);
                notes.Add($"+{troops} of each troop type");
                if (first)
                {
                    cleared = level.Level;
                    if (level.RewardTier > tier) { tier = level.RewardTier; notes.Add($"Troops promoted to Tier {tier}"); }
                    string unlock = level.Level == 5 ? "ilse" : level.Level == 10 ? "sable" : level.Level == 15 ? "ox" : null;
                    if (unlock != null && !Has(unlock))
                    {
                        int maxXp = heroes.Count > 0 ? heroes.Max(h => h.xp) : 0;
                        heroes.Add(new HeroSave { id = unlock, xp = maxXp });
                        notes.Add($"New hero: {Db.Heroes[unlock].Name}");
                    }
                }
                int xp = first ? level.RewardHeroXp : level.RewardHeroXp / 2;
                foreach (var s in r.Squads.Where(s => s.Side == Side.Player && s.HeroId != null))
                {
                    var h = heroes.FirstOrDefault(x => x.id == s.HeroId);
                    if (h == null) continue;
                    int before = Campaign.HeroLevelForXp(h.xp);
                    h.xp += xp;
                    int after = Campaign.HeroLevelForXp(h.xp);
                    if (after > before) notes.Add($"{Db.Heroes[h.id].Name} reached level {after}");
                }
                notes.Add($"+{xp} hero XP");
            }
            else
            {
                int pity = level.RewardTroops / 4;
                foreach (var u in Db.PlayerUnits) AddTroops(u, pity);
                notes.Add($"Survivors regrouped: +{pity} of each troop type");
            }
            notes.Add("Wounded troops have been treated and returned");
            // Clamp slot counts to what's left.
            for (int i = 0; i < 3; i++)
                slots[i].count = Math.Min(slots[i].count, Math.Min(Capacity, Available(slots[i].unitId, i)));
            return notes;
        }

        public static float Power(string unitId, int tier, int count, string heroId, int heroLevel)
        {
            var u = Db.Units[unitId].Base.Scaled(Db.TierMult(tier));
            float p = count * (u.Atk * 2 + u.Def + u.Hp / 3 + u.Leth);
            if (heroId != null) p *= 1.1f + 0.02f * heroLevel;
            return p / 10f;
        }
    }
}
