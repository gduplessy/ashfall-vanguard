using System;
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

    public sealed class Buff
    {
        public string Kind;   // "atk", "dmgTaken", "dot", "stun"
        public float Value;
        public int Rounds;
        public int SourceId;
    }

    public sealed class Squad
    {
        public int Id;
        public Side Side;
        public Row Row;
        public UnitDef Unit;
        public int Tier;
        public HeroDef Hero;
        public int HeroLevel;
        public UnitStats Stats;
        public int Initial;
        public float Alive;
        public float Wounded;
        public float Dead;
        public float Energy;
        public float DamageDealt;
        public float Kills;
        public readonly List<Buff> Buffs = new List<Buff>();

        public bool IsAlive => Alive >= 0.5f;
        public int AliveInt => (int)Math.Round(Alive);
        public UnitClass Class => Unit.Class;
        public bool HasUlt => Hero != null;
        public bool UltReady => HasUlt && Energy >= BattleSim.MaxEnergy;
        public bool Stunned => Buffs.Any(b => b.Kind == "stun");
        public float BuffSum(string kind) => Buffs.Where(b => b.Kind == kind).Sum(b => b.Value);
    }

    public enum EventType { Attack, Ultimate, Heal, Dot, Stunned, SquadDown, Buff }

    public sealed class BattleEvent
    {
        public EventType Type;
        public int Source;
        public int Target;
        public float Damage;
        public float Losses;      // units removed from Alive
        public float DeadPart;    // of Losses, permanently dead
        public bool Countered;
        public UltType Ult;
        public float Amount;      // heal/revive count etc.
        public override string ToString() => $"{Type} {Source}->{Target} dmg={Damage:F0} loss={Losses:F1}";
    }

    public sealed class BattleSim
    {
        public const int MaxRounds = 30;
        public const float MaxEnergy = 100f;
        public const float EnergyPerRound = 20f;
        public const float EnergyOnHit = 5f;
        public const float GlobalDamage = 0.4f;

        public readonly List<Squad> Squads = new List<Squad>();
        public int Round { get; private set; }
        public bool Finished { get; private set; }
        public Side Winner { get; private set; }
        public bool AutoPlayerUlts = false;

        readonly Random _rng;
        readonly Queue<int> _queuedUlts = new Queue<int>();

        public BattleSim(IEnumerable<SquadSetup> player, IEnumerable<SquadSetup> enemy, int seed)
        {
            _rng = new Random(seed);
            foreach (var s in player) Add(s, Side.Player);
            foreach (var s in enemy) Add(s, Side.Enemy);
            if (!Squads.Any(q => q.Side == Side.Player) || !Squads.Any(q => q.Side == Side.Enemy))
                throw new ArgumentException("Both sides need at least one squad.");
        }

        void Add(SquadSetup s, Side side)
        {
            var unit = Db.Units[s.UnitId];
            var stats = unit.Base.Scaled(Db.TierMult(s.Tier) * s.StatMult);
            HeroDef hero = null;
            if (!string.IsNullOrEmpty(s.HeroId))
            {
                hero = Db.Heroes[s.HeroId];
                float v = hero.PassiveValue * (1f + 0.05f * (s.HeroLevel - 1));
                if (hero.Affinity.HasValue && hero.Affinity.Value == unit.Class) v *= 1.5f;
                switch (hero.Passive)
                {
                    case PassiveType.Atk: stats.Atk *= 1 + v; break;
                    case PassiveType.Def: stats.Def *= 1 + v; break;
                    case PassiveType.Hp: stats.Hp *= 1 + v; break;
                    case PassiveType.Leth: stats.Leth *= 1 + v; break;
                }
            }
            Squads.Add(new Squad
            {
                Id = Squads.Count, Side = side, Row = s.Row, Unit = unit, Tier = s.Tier, Hero = hero, HeroLevel = s.HeroLevel,
                Stats = stats, Initial = s.Count, Alive = s.Count,
            });
        }

        public IEnumerable<Squad> Of(Side side) => Squads.Where(q => q.Side == side);
        public float AliveTotal(Side side) => Of(side).Sum(q => q.Alive);

        /// <summary>Player request; resolved at the start of the next round. Returns false if not ready.</summary>
        public bool QueueUltimate(int squadId)
        {
            var q = Squads[squadId];
            if (Finished || !q.IsAlive || !q.UltReady || _queuedUlts.Contains(squadId)) return false;
            _queuedUlts.Enqueue(squadId);
            return true;
        }

        public bool IsQueued(int squadId) => _queuedUlts.Contains(squadId);

        public List<BattleEvent> Step()
        {
            var ev = new List<BattleEvent>();
            if (Finished) return ev;
            Round++;

            // 1. Auto-ults (enemy bosses always, player if auto)
            foreach (var q in Squads)
                if (q.IsAlive && q.UltReady && !_queuedUlts.Contains(q.Id) && (q.Side == Side.Enemy || AutoPlayerUlts))
                    _queuedUlts.Enqueue(q.Id);

            // 2. Resolve ultimates
            while (_queuedUlts.Count > 0)
            {
                var q = Squads[_queuedUlts.Dequeue()];
                if (!q.IsAlive || !q.UltReady) continue;
                q.Energy = 0;
                ResolveUlt(q, ev);
            }

            // 3. Damage-over-time ticks
            foreach (var q in Squads.Where(s => s.IsAlive))
                foreach (var b in q.Buffs.Where(b => b.Kind == "dot").ToList())
                {
                    var src = Squads[b.SourceId];
                    float dmg = b.Value * Fatigue();
                    var e = ApplyDamage(src, q, dmg, EventType.Dot);
                    ev.Add(e);
                }

            // 4. Simultaneous attacks: compute from round-start state, then apply.
            var pending = new List<(Squad a, Squad t, float dmg, bool c)>();
            foreach (var a in Squads.Where(s => s.IsAlive))
            {
                if (a.Stunned) { ev.Add(new BattleEvent { Type = EventType.Stunned, Source = a.Id, Target = a.Id }); continue; }
                var t = PickTarget(a);
                if (t == null) continue;
                pending.Add((a, t, RawDamage(a, t, 1f), Counter.Beats(a.Class, t.Class)));
            }
            var hitThisRound = new HashSet<int>();
            foreach (var p in pending)
            {
                var t = p.t; float dmg = p.dmg; bool c = p.c;
                if (!t.IsAlive)
                {
                    // Target already wiped this round: redirect remaining fire.
                    t = PickTarget(p.a); if (t == null) continue;
                    dmg = RawDamage(p.a, t, 1f); c = Counter.Beats(p.a.Class, t.Class);
                }
                var e = ApplyDamage(p.a, t, dmg, EventType.Attack);
                e.Countered = c;
                ev.Add(e);
                hitThisRound.Add(t.Id);
            }

            // 5. Energy, buff decay, squad-down events
            foreach (var q in Squads)
            {
                if (q.IsAlive && q.HasUlt)
                    q.Energy = Math.Min(MaxEnergy, q.Energy + (q.Unit.IsBoss ? 15f : EnergyPerRound) + (hitThisRound.Contains(q.Id) ? EnergyOnHit : 0));
                foreach (var b in q.Buffs) b.Rounds--;
                q.Buffs.RemoveAll(b => b.Rounds <= 0);
            }
            foreach (var e in ev.Where(e => e.Type == EventType.Attack || e.Type == EventType.Dot || e.Type == EventType.Ultimate).ToList())
            {
                var t = Squads[e.Target];
                if (!t.IsAlive && !ev.Any(x => x.Type == EventType.SquadDown && x.Target == t.Id))
                {
                    t.Alive = 0;
                    ev.Add(new BattleEvent { Type = EventType.SquadDown, Source = e.Source, Target = t.Id });
                }
            }

            // 6. End check
            bool pAlive = Of(Side.Player).Any(q => q.IsAlive), eAlive = Of(Side.Enemy).Any(q => q.IsAlive);
            if (!pAlive || !eAlive || Round >= MaxRounds)
            {
                Finished = true;
                Winner = pAlive && !eAlive ? Side.Player : Side.Enemy; // defender (enemy) wins timeouts
            }
            return ev;
        }

        public void RunToEnd() { while (!Finished) Step(); }

        float Fatigue() => Math.Max(0.5f, 1f - 0.01f * Round);

        float RawDamage(Squad a, Squad t, float mult)
        {
            float atk = a.Stats.Atk * (1f + a.BuffSum("atk"));
            float def = t.Stats.Def;
            float variance = 0.95f + (float)_rng.NextDouble() * 0.10f;
            float reduction = Math.Max(0.1f, 1f - t.BuffSum("dmgTaken"));
            return a.Alive * atk * Counter.Mult(a.Class, t.Class) * (atk / (atk + def)) * Fatigue() * variance * reduction * GlobalDamage * mult;
        }

        BattleEvent ApplyDamage(Squad a, Squad t, float dmg, EventType type)
        {
            float losses = Math.Min(t.Alive, dmg / t.Stats.Hp);
            float deadShare = t.Unit.IsZombie ? 1f : Clamp(0.2f + a.Stats.Leth / (a.Stats.Leth + t.Stats.Def) * 0.5f, 0.2f, 0.7f);
            float dead = losses * deadShare;
            t.Alive -= losses;
            t.Dead += dead;
            t.Wounded += losses - dead;
            a.DamageDealt += dmg;
            a.Kills += losses;
            return new BattleEvent { Type = type, Source = a.Id, Target = t.Id, Damage = dmg, Losses = losses, DeadPart = dead };
        }

        Squad PickTarget(Squad a)
        {
            var foes = Squads.Where(s => s.Side != a.Side && s.IsAlive).ToList();
            if (foes.Count == 0) return null;
            var front = foes.Where(s => s.Row == Row.Front).ToList();
            var back = foes.Where(s => s.Row == Row.Back).ToList();
            var pool = new List<(Squad s, float w)>();
            if (front.Count == 0) foreach (var s in back) pool.Add((s, 1f));
            else
            {
                foreach (var s in front) pool.Add((s, 1f));
                if (a.Class == UnitClass.Ranged) foreach (var s in back) pool.Add((s, 0.5f));
            }
            for (int i = 0; i < pool.Count; i++)
                if (Counter.Beats(a.Class, pool[i].s.Class)) pool[i] = (pool[i].s, pool[i].w * 2f);
            float total = pool.Sum(p => p.w), r = (float)_rng.NextDouble() * total;
            foreach (var p in pool) { r -= p.w; if (r <= 0) return p.s; }
            return pool[pool.Count - 1].s;
        }

        void ResolveUlt(Squad q, List<BattleEvent> ev)
        {
            var h = q.Hero;
            float lvl = 1f + 0.05f * (q.HeroLevel - 1);
            var start = new BattleEvent { Type = EventType.Ultimate, Source = q.Id, Target = q.Id, Ult = h.Ult };
            switch (h.Ult)
            {
                case UltType.Warcry:
                    q.Buffs.Add(new Buff { Kind = "atk", Value = h.UltPower * lvl, Rounds = h.UltDuration + 1, SourceId = q.Id });
                    ev.Add(start); break;
                case UltType.Volley:
                case UltType.Ram:
                {
                    var t = PickTarget(q); if (t == null) return;
                    var e = ApplyDamage(q, t, RawDamage(q, t, h.UltPower * lvl), EventType.Ultimate);
                    e.Ult = h.Ult; e.Countered = Counter.Beats(q.Class, t.Class);
                    if (h.Ult == UltType.Ram) t.Buffs.Add(new Buff { Kind = "stun", Rounds = 1, SourceId = q.Id });
                    ev.Add(e); break;
                }
                case UltType.Incendiary:
                {
                    var t = PickTarget(q); if (t == null) return;
                    float perTick = RawDamage(q, t, h.UltPower * lvl);
                    t.Buffs.Add(new Buff { Kind = "dot", Value = perTick, Rounds = h.UltDuration, SourceId = q.Id });
                    start.Target = t.Id; ev.Add(start); break;
                }
                case UltType.Triage:
                {
                    float total = 0;
                    foreach (var f in Of(q.Side).Where(s => s.IsAlive))
                    {
                        float back = f.Wounded * h.UltPower * lvl;
                        f.Wounded -= back; f.Alive += back; total += back;
                    }
                    start.Amount = total; ev.Add(start); break;
                }
                case UltType.Bulwark:
                    foreach (var f in Of(q.Side)) f.Buffs.Add(new Buff { Kind = "dmgTaken", Value = h.UltPower, Rounds = h.UltDuration + 1, SourceId = q.Id });
                    ev.Add(start); break;
                case UltType.Spawn:
                {
                    float heal = q.Initial * h.UltPower;
                    heal = Math.Min(heal, q.Initial - q.Alive);
                    q.Alive += heal; q.Dead -= Math.Min(q.Dead, heal);
                    start.Amount = heal; ev.Add(start); break;
                }
                case UltType.Fear:
                    foreach (var f in Squads.Where(s => s.Side != q.Side))
                        f.Buffs.Add(new Buff { Kind = "atk", Value = -h.UltPower, Rounds = h.UltDuration + 1, SourceId = q.Id });
                    ev.Add(start); break;
                case UltType.Quake:
                    ev.Add(start);
                    foreach (var t in Squads.Where(s => s.Side != q.Side && s.IsAlive).ToList())
                    {
                        var e = ApplyDamage(q, t, RawDamage(q, t, h.UltPower), EventType.Ultimate);
                        e.Ult = h.Ult; ev.Add(e);
                    }
                    break;
            }
        }

        static float Clamp(float v, float lo, float hi) => v < lo ? lo : v > hi ? hi : v;

        public BattleResult Result()
        {
            var r = new BattleResult { Winner = Winner, Rounds = Round };
            foreach (var q in Squads)
                r.Squads.Add(new SquadResult
                {
                    SquadId = q.Id, Side = q.Side, UnitId = q.Unit.Id, Tier = q.Tier, HeroId = q.Hero?.Id, Initial = q.Initial,
                    Survivors = q.AliveInt, Wounded = (int)Math.Round(q.Wounded), Dead = (int)Math.Round(q.Dead),
                    DamageDealt = q.DamageDealt, Kills = (int)Math.Round(q.Kills),
                });
            return r;
        }
    }

    public sealed class SquadResult
    {
        public int SquadId; public Side Side; public string UnitId; public int Tier; public string HeroId;
        public int Initial, Survivors, Wounded, Dead, Kills; public float DamageDealt;
    }

    public sealed class BattleResult
    {
        public Side Winner; public int Rounds;
        public readonly List<SquadResult> Squads = new List<SquadResult>();
        public SquadResult Mvp => Squads.Where(s => s.Side == Side.Player).OrderByDescending(s => s.DamageDealt).FirstOrDefault();
    }
}
