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

    [Serializable]
    public class ZoneRecord
    {
        public int level;
        public int bestSeconds;
        public int bestCombo;
        public int stars;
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
        public bool muted;
        public bool devUnlock;                      // TEMP testing: every zone selectable; progression unchanged
        public int bestEndlessSeconds, bestEndlessKills, bestEndlessBosses;
        public int scrap;
        public int[] upgrades = new int[ArmoryUpgrades.Count];
        public List<ZoneRecord> records = new List<ZoneRecord>();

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

        /// <summary>Clamp and repair corrupted or outdated save data in place.</summary>
        public void Sanitize()
        {
            cleared = Math.Max(0, Math.Min(Campaign.LevelCount, cleared));
            tier = Math.Max(1, Math.Min(Db.MaxTier, tier));
            brawler = Math.Max(0, brawler);
            marksman = Math.Max(0, marksman);
            rig = Math.Max(0, rig);
            bestEndlessSeconds = Math.Max(0, bestEndlessSeconds);
            bestEndlessKills = Math.Max(0, bestEndlessKills);
            bestEndlessBosses = Math.Max(0, bestEndlessBosses);
            scrap = Math.Max(0, scrap);
            if (upgrades == null || upgrades.Length != ArmoryUpgrades.Count)
            {
                var fixedUp = new int[ArmoryUpgrades.Count];
                if (upgrades != null)
                    for (int i = 0; i < Math.Min(upgrades.Length, fixedUp.Length); i++)
                        fixedUp[i] = Math.Max(0, Math.Min(ArmoryUpgrades.MaxLevel, upgrades[i]));
                upgrades = fixedUp;
            }
            else
            {
                for (int i = 0; i < upgrades.Length; i++)
                    upgrades[i] = Math.Max(0, Math.Min(ArmoryUpgrades.MaxLevel, upgrades[i]));
            }

            var playable = new HashSet<string>(Db.PlayableHeroes);
            var cleanHeroes = new List<HeroSave>();
            var seenHeroIds = new HashSet<string>();
            if (heroes != null)
            {
                foreach (var h in heroes)
                {
                    if (h == null || string.IsNullOrEmpty(h.id) || !playable.Contains(h.id) || !seenHeroIds.Add(h.id))
                        continue;
                    h.xp = Math.Max(0, h.xp);
                    cleanHeroes.Add(h);
                }
            }
            if (cleanHeroes.Count == 0)
            {
                foreach (var starter in new[] { "vex", "juno", "brick" })
                    cleanHeroes.Add(new HeroSave { id = starter, xp = 0 });
            }
            heroes = cleanHeroes;

            if (slots == null || slots.Length != 3 || slots.Any(s => s == null))
                ResetSlots();

            var playerUnits = new HashSet<string>(Db.PlayerUnits);
            var assignedHeroes = new HashSet<string>();
            for (int i = 0; i < 3; i++)
            {
                var s = slots[i];
                if (string.IsNullOrEmpty(s.heroId) || !Has(s.heroId) || !assignedHeroes.Add(s.heroId))
                    s.heroId = null;
                if (string.IsNullOrEmpty(s.unitId) || !playerUnits.Contains(s.unitId))
                    s.unitId = "brawler";
                s.count = Math.Max(0, s.count);
            }
            for (int i = 0; i < 3; i++)
            {
                var s = slots[i];
                s.count = Math.Min(s.count, Math.Min(Capacity, Available(s.unitId, i)));
            }

            var cleanRecs = new List<ZoneRecord>();
            var seenLvl = new HashSet<int>();
            if (records != null)
            {
                foreach (var rec in records)
                {
                    if (rec == null || rec.level < 1 || rec.level > Campaign.LevelCount || !seenLvl.Add(rec.level))
                        continue;
                    rec.bestSeconds = Math.Max(0, rec.bestSeconds);
                    rec.bestCombo = Math.Max(0, rec.bestCombo);
                    rec.stars = Math.Max(0, Math.Min(3, rec.stars));
                    cleanRecs.Add(rec);
                }
            }
            records = cleanRecs;
        }

        public ZoneRecord GetRecord(int level) => records?.FirstOrDefault(r => r != null && r.level == level);

        public (int stars, bool newBest) RecordZoneWin(int level, int seconds, int bestCombo, float surviveRatio, bool anySquadWiped)
        {
            if (records == null) records = new List<ZoneRecord>();
            int stars = CombatTuning.ComputeStars(surviveRatio, bestCombo, anySquadWiped);
            seconds = Math.Max(1, seconds);
            bestCombo = Math.Max(0, bestCombo);
            var rec = GetRecord(level);
            bool newBest = false;
            if (rec == null)
            {
                rec = new ZoneRecord { level = level, bestSeconds = seconds, bestCombo = bestCombo, stars = stars };
                records.Add(rec);
                newBest = true;
            }
            else
            {
                if (stars > rec.stars) { rec.stars = stars; newBest = true; }
                if (rec.bestSeconds == 0 || seconds < rec.bestSeconds) { rec.bestSeconds = seconds; newBest = true; }
                if (bestCombo > rec.bestCombo) { rec.bestCombo = bestCombo; newBest = true; }
            }
            return (stars, newBest);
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

        // Swap occupied heroes in a single operation so another squad never loses its assignment silently.
        public bool AssignHero(int slot, string heroId)
        {
            if (slot < 0 || slot >= slots.Length || (heroId != null && !Has(heroId))) return false;
            if (heroId != null)
            {
                foreach (var other in slots)
                    if (other.heroId == heroId) { other.heroId = slots[slot].heroId; break; }
            }
            slots[slot].heroId = heroId;
            return true;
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

        public bool TryBuyUpgrade(int index)
        {
            if (index < 0 || index >= ArmoryUpgrades.Count) return false;
            if (upgrades == null || upgrades.Length != ArmoryUpgrades.Count) Sanitize();
            int cur = upgrades[index];
            if (cur >= ArmoryUpgrades.MaxLevel) return false;
            int cost = ArmoryUpgrades.CostForNext(cur);
            if (scrap < cost) return false;
            scrap -= cost;
            upgrades[index] = cur + 1;
            return true;
        }

        public ArmoryBonuses GetArmoryBonuses() => ArmoryUpgrades.Compute(upgrades);

        // Fixed rewards shown before deployment. Scrap also depends on kills during the run.
        public (bool first, int troops, int xp) VictoryRewards(LevelDef level)
        {
            bool first = level.Level == cleared + 1;
            return (first, first ? level.RewardTroops : level.RewardTroops / 3,
                first ? level.RewardHeroXp : level.RewardHeroXp / 2);
        }

        /// <summary>Apply battle outcome to progression state. Returns a human-readable reward summary.</summary>
        public List<string> ApplyBattleResult(BattleResult r, LevelDef level)
        {
            var notes = new List<string>();
            int previousCapacity = Capacity;
            var armory = GetArmoryBonuses();
            int enemyKills = r.Squads.Where(s => s.Side == Side.Enemy).Sum(s => s.Dead);
            foreach (var s in r.Squads.Where(s => s.Side == Side.Player))
                AddTroops(s.UnitId, -s.Dead);
            if (r.Winner == Side.Player)
            {
                var (first, troops, xp) = VictoryRewards(level);
                foreach (var u in Db.PlayerUnits) AddTroops(u, troops);
                notes.Add($"+{troops} of each troop type");
                if (first)
                {
                    cleared = level.Level;
                    if (level.RewardTier > tier) { tier = level.RewardTier; notes.Add($"Troops promoted to Tier {tier}"); }
                    string unlock = level.UnlockHeroId;
                    if (unlock != null && !Has(unlock))
                    {
                        int maxXp = heroes.Count > 0 ? heroes.Max(h => h.xp) : 0;
                        heroes.Add(new HeroSave { id = unlock, xp = maxXp });
                        notes.Add($"New hero: {Db.Heroes[unlock].Name}");
                    }
                }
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
                int earnedScrap = (int)Math.Round((65 + level.Level * 18 + Math.Min(120, enemyKills / 2)) * (first ? 1.0 : 0.55) * armory.ScrapMult);
                scrap += earnedScrap;
                notes.Add($"+{earnedScrap} Scrap salvaged");
            }
            else
            {
                int pity = level.RewardTroops / 4;
                foreach (var u in Db.PlayerUnits) AddTroops(u, pity);
                notes.Add($"Survivors regrouped: +{pity} of each troop type");
                int pityScrap = (int)Math.Round((25 + level.Level * 6 + Math.Min(60, enemyKills / 3)) * armory.ScrapMult);
                scrap += pityScrap;
                notes.Add($"+{pityScrap} Scrap salvaged");
            }
            notes.Add("Wounded troops have been treated and returned");
            // Only full squads follow a first-clear capacity increase. Respect other slots sharing the pool.
            for (int i = 0; i < 3; i++)
            {
                var slot = slots[i];
                int target = slot.count == previousCapacity ? Capacity : slot.count;
                slot.count = Math.Min(target, Math.Min(Capacity, Available(slot.unitId, i)));
            }
            return notes;
        }

        /// <summary>Record Endless Horde run results and grant survival-scaled rewards.</summary>
        public List<string> ApplyEndlessResult(int seconds, int kills, int bosses, BattleResult r)
        {
            var notes = new List<string>();
            var armory = GetArmoryBonuses();
            seconds = Math.Max(0, seconds);
            kills = Math.Max(0, kills);
            bosses = Math.Max(0, bosses);
            bool newBestTime = seconds > bestEndlessSeconds;
            bestEndlessSeconds = Math.Max(bestEndlessSeconds, seconds);
            bestEndlessKills = Math.Max(bestEndlessKills, kills);
            bestEndlessBosses = Math.Max(bestEndlessBosses, bosses);

            foreach (var s in r.Squads.Where(s => s.Side == Side.Player))
                AddTroops(s.UnitId, -s.Dead);

            int troops = 120 + seconds * 4 + bosses * 140;
            foreach (var u in Db.PlayerUnits) AddTroops(u, troops);
            notes.Add(newBestTime ? $"NEW BEST SURVIVAL: {seconds}s ({kills} kills, {bosses} alphas)" : $"Survived {seconds}s · Best {bestEndlessSeconds}s");
            notes.Add($"+{troops} of each troop type");

            int earnedScrap = (int)Math.Round((40 + seconds * 2 + kills / 3 + bosses * 80) * armory.ScrapMult);
            scrap += earnedScrap;
            notes.Add($"+{earnedScrap} Scrap salvaged");

            int xp = 40 + seconds * 2 + bosses * 60;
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
            notes.Add("Wounded troops have been treated and returned");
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
