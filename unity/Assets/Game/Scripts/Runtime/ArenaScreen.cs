using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Ashfall.Sim;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using UnityEngine.UI;
using ETouch = UnityEngine.InputSystem.EnhancedTouch.Touch;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace Ashfall
{
    /// <summary>
    /// Real-time boss arena. Drag a squad to move it; drag it onto an enemy or crate to focus fire.
    /// Squads fire concentrated volleys, the boss telegraphs attacks you can dodge, supply crates drop mid-fight.
    /// </summary>
    public class ArenaScreen : MonoBehaviour
    {
        const float HalfW = 4.6f, MinY = -7.6f, MaxY = 3.2f;

        const float RingEdge = 0.85f; // Peak opacity of Art.Ring, as a fraction of its texture radius.
        static readonly Color Danger = new Color(1f, 0.23f, 0.12f);
        static readonly Color Clear = new Color(0.19f, 1f, 0.82f);

        // ---------------------------------------------------------------- types
        class ASquad
        {
            public SquadSetup Setup; public UnitDef Def; public HeroDef Hero; public int Index;
            public Vector2 Pos, Dest; public object Focus;
            public float Hp, MaxHp, SoldierHp, Range, Dps, Rate, Splash, Speed, Armor, Spacing, FireAcc, LethBonus;
            public int MaxFigures; public float Kills, Dealt;
            public readonly List<SpriteRenderer> Figs = new List<SpriteRenderer>();
            public readonly List<SpriteRenderer> FigShadows = new List<SpriteRenderer>();
            public readonly List<SpriteRenderer> FigLifts = new List<SpriteRenderer>();
            public readonly List<SpriteRenderer> FigRims = new List<SpriteRenderer>();
            public SpriteRenderer Back;
            public readonly List<Vector2> FigPos = new List<Vector2>();
            public string CallSign;
            public int LastShownAlive = -1;
            public Transform Badge; public TextMeshPro Count; public SpriteRenderer Ring, Bar, Plate;
            public float EvadeUntil, HitUntil, ClearUntil;
            public float Footprint => Radius * 0.6f;
            public bool Dead => Hp <= 0;
            public int Alive => Mathf.Clamp(Mathf.CeilToInt(Hp / SoldierHp), 0, MaxFigures);
            public float Radius => (0.35f + 0.3f * Mathf.Sqrt(Mathf.Max(1, Alive))) * Spacing / 0.42f;
            public Vector2 Center => Pos + new Vector2(0, 0.5f);
        }

        class AEnemy
        {
            public string Kind; public UnitClass Class; public Transform T; public SpriteRenderer Sr, Shadow;
            public float Hp, MaxHp, Speed, Radius, Height, Flash, AtkT, Dmg, Phase, DeathT, DeathDir;
            public bool Boss, Leaping, Untargetable, Dying;
            public Color BaseTint = Color.white;
            public Vector2 Pos { get => T.position; set => T.position = value; }
            public Vector2 Center => Pos + new Vector2(0, Height * 0.45f);
            public void ResetForPool()
            {
                Kind = null; Class = default; Hp = MaxHp = Speed = Radius = Height = Flash = AtkT = Dmg = Phase = DeathT = DeathDir = 0f;
                Boss = Leaping = Untargetable = Dying = false; BaseTint = Color.white;
                if (T != null) { T.rotation = Quaternion.identity; T.localScale = Vector3.one; }
                if (Sr != null) { Sr.enabled = false; Sr.color = Color.white; Sr.flipX = false; }
                if (Shadow != null) Shadow.enabled = false;
            }
        }

        class ACrate { public Transform T; public SpriteRenderer Sr; public float Hp, MaxHp; public string Reward; public bool Landed; public float Flash; }

        static readonly Dictionary<string, (string icon, string label, Color col)> Rewards = new Dictionary<string, (string, string, Color)>
        {
            ["damage"] = ("icon_damage", "+25% DAMAGE", new Color(1f, 0.4f, 0.32f)),
            ["rate"] = ("icon_firerate", "+25% FIRE RATE", new Color(1f, 0.85f, 0.3f)),
            ["armor"] = ("icon_armor", "+ARMOR", new Color(0.5f, 0.75f, 1f)),
            ["reinforce"] = ("icon_soldiers", "REINFORCEMENTS", new Color(0.55f, 1f, 0.55f)),
            ["energy"] = ("icon_energy", "HERO ENERGY", new Color(1f, 0.7f, 0.2f)),
            ["weapon"] = ("icon_mg", "WEAPON UP", new Color(1f, 0.6f, 0.2f)),
        };

        // ---------------------------------------------------------------- state
        LevelDef _level; UnitDef _bossDef; string _bossId;
        Transform _world;
        readonly List<ASquad> _squads = new List<ASquad>();
        readonly List<AEnemy> _enemies = new List<AEnemy>();
        readonly List<AEnemy> _dyingEnemies = new List<AEnemy>();
        readonly Stack<AEnemy> _enemyPool = new Stack<AEnemy>(40);
        readonly List<ACrate> _crates = new List<ACrate>();
        AEnemy _boss; Vector2 _bossHome;
        float _hpMult, _time, _spawnT = 4f, _crateT = 4f, _bossAtkT = 0.85f;
        float _dmgMult = 1, _rateMult = 1, _armorAdd, _warcryT, _shieldT, _fireFieldT, _empStunT, _slowT;
        Vector2 _fireFieldPos;
        bool _over, _bossEnraged;
        ArmoryBonuses _armory;
        readonly Dictionary<string, int> _killsByKind = new Dictionary<string, int>();
        ASquad _selected, _drag; bool _pendingTap; int _dragFingerId = -1;
        readonly List<SpriteRenderer> _dragDots = new List<SpriteRenderer>();
        SpriteRenderer _dragRing;
        readonly List<Warning> _warnings = new List<Warning>(6);
        readonly Stack<Warning> _inactiveWarnings = new Stack<Warning>(6);
        float _windup;

        // HUD
        HeroUltBar _ultBar;
        AirstrikeButton _strike; bool _striking; ComboCounter _combo;
        Image _bossBar, _bossBarLag, _flash; TextMeshProUGUI _bossHpTxt, _buffTxt;
        BattleBanner _banner;
        Image _instruction, _timer;
        TextMeshProUGUI _instructionText;
        CombatPauseOverlay _pause;
        int _lastBossHpInt = -1;
        readonly System.Text.StringBuilder _buffSb = new System.Text.StringBuilder(64);
        float _lastHudDmg = -1f, _lastHudRate = -1f, _lastHudArmor = -1f;
        bool _lastHudWar, _lastHudShd;
        Image _bossBorder; TextMeshProUGUI _bossTag; Color _lastBorderCol;
        float _bossHitFlash;

        // Boss presence (fake lighting via additive glow; Light2D is banned on target GPUs)
        Color _bossAccent;
        float _bossBaseScale, _bossPunch, _introDrop = 1f, _presenceK, _emberT;
        SpriteRenderer _auraBack, _auraCore, _groundPool, _groundShadow;
        readonly SpriteRenderer[] _domainRings = new SpriteRenderer[2];

        static Color BossAccent(string id) => id switch
        {
            "boss_matriarch" => new Color(0.55f, 1f, 0.3f),
            "boss_ironhide" => new Color(1f, 0.55f, 0.2f),
            "boss_choir" => new Color(0.75f, 0.35f, 1f),
            "boss_leviathan" => new Color(0.25f, 0.85f, 0.9f),
            "boss_frostjaw" => new Color(0.45f, 0.85f, 1f),
            "boss_wyrm" => new Color(1f, 0.7f, 0.3f),
            "boss_helios" => new Color(1f, 0.78f, 0.25f),
            "boss_sovereign" => new Color(1f, 0.25f, 0.3f),
            _ => new Color(0.92f, 0.22f, 0.2f),
        };

        static string BossEpithet(string id) => id switch
        {
            "boss_matriarch" => "MOTHER OF THE BROOD",
            "boss_ironhide" => "THE WALKING SIEGE",
            "boss_choir" => "MANY MOUTHS, ONE SCREAM",
            "boss_leviathan" => "TERROR OF THE FLOODED DEEP",
            "boss_frostjaw" => "THE WINTER MAW",
            "boss_wyrm" => "IT HUNTS BENEATH YOU",
            "boss_helios" => "THE BURNING ENGINE",
            "boss_sovereign" => "APEX OF THE RISEN DEAD",
            _ => "APEX THREAT",
        };

        // ================================================================ setup
        public void Init(int level)
        {
            _level = Campaign.Get(level);
            _hpMult = Campaign.EnemyHpScale(level);
            var bossSetup = _level.Enemy.First(e => Db.Units[e.UnitId].IsBoss);
            _bossId = bossSetup.UnitId; _bossDef = Db.Units[_bossId];
            BuildWorld();
            BuildSquads();
            SpawnBoss();
            BuildHud();
            StartCoroutine(Intro());
        }

        void OnEnable() => EnhancedTouchSupport.Enable();
        void OnDisable() => EnhancedTouchSupport.Disable();

        void OnApplicationPause(bool paused) { if (paused && !_over) _pause?.Open(); }

        void OnDestroy()
        {
            _pause?.Dispose();
            if (_world) Destroy(_world.gameObject);
            if (GameBoot.I && GameBoot.I.IsActiveScreen(this))
            {
                if (CameraRig.I) { CameraRig.I.Drift = false; CameraRig.I.ResetPos(); }
                if (Sfx.I) Sfx.I.Ambience(0);
            }
        }

        void BuildWorld()
        {
            _world = new GameObject("Arena").transform;
            var cam = GameBoot.I.Cam;
            float h = cam.orthographicSize * 2, w = h * cam.aspect;
            var spr = Art.StageMap(_level.Background);
            var bg = new GameObject("bg").AddComponent<SpriteRenderer>();
            bg.transform.SetParent(_world, false);
            bg.sprite = spr; bg.sharedMaterial = Art.Unlit; bg.sortingOrder = -32000; bg.color = new Color(0.78f, 0.8f, 0.88f) * Art.StageTint;
            bg.transform.localScale = Vector3.one * Mathf.Max(w * 1.06f / spr.bounds.size.x, h * 1.04f / spr.bounds.size.y);
            // Arena boundary hint
            var floor = new GameObject("floorGlow").AddComponent<SpriteRenderer>();
            floor.transform.SetParent(_world, false);
            floor.sprite = Art.Glow; floor.sharedMaterial = Art.Additive; floor.sortingOrder = -31900;
            floor.color = new Color(1f, 0.45f, 0.2f) * 0.12f; floor.transform.position = new Vector3(0, 5.5f, 0); floor.transform.localScale = new Vector3(14, 9, 1);

            for (int i = 0; i < 12; i++)
            {
                var d = new GameObject("dot").AddComponent<SpriteRenderer>(); d.transform.SetParent(_world, false);
                d.sprite = Art.Dot; d.sharedMaterial = Art.Unlit; d.sortingOrder = 30800; d.transform.localScale = Vector3.one * 0.14f;
                d.gameObject.SetActive(false); _dragDots.Add(d);
            }
            _dragRing = new GameObject("dragRing").AddComponent<SpriteRenderer>(); _dragRing.transform.SetParent(_world, false);
            _dragRing.sprite = ThinRing(); _dragRing.sharedMaterial = Art.Unlit; _dragRing.sortingOrder = 30801;
            _dragRing.gameObject.SetActive(false);

            Fx.I.Ambient = true;
            CameraRig.I.Drift = true;
            Sfx.I.Ambience(0.35f);
        }

        // Use the original march order, so a lost or redeployed squad never renames its peers.
        public static string SquadCallSign(IReadOnlyList<SquadSetup> march, int slot)
        {
            string id = march[slot].UnitId;
            for (int i = 0; i < march.Count; i++)
            {
                if (i == slot || march[i].UnitId != id) continue;
                string role = id == "rig" ? "RIG" : id == "brawler" ? "MELEE" : "RANGED";
                return role + " " + (char)('A' + slot);
            }
            return id == "rig" ? "RIG" : Db.Units[id].Name.ToUpperInvariant();
        }

        void BuildSquads()
        {
            var save = SaveData.Current;
            _armory = save.GetArmoryBonuses();
            _armorAdd = _armory.ArmorBonus;
            var march = save.BuildMarch();
            var rimMat = RimMaterial();
            // Staged close to the boss so both sides read as engaged from the first frame.
            Vector2[] starts = { new Vector2(-2.6f, -3.3f), new Vector2(2.6f, -3.3f), new Vector2(0, -5.3f) };
            for (int i = 0; i < march.Count; i++)
            {
                var m = march[i]; var def = Db.Units[m.UnitId];
                var q = new ASquad { Setup = m, Def = def, Index = i, Hero = m.HeroId != null ? Db.Heroes[m.HeroId] : null };
                float tier = Db.TierMult(m.Tier) * (1f + 0.03f * (m.HeroId != null ? m.HeroLevel : 0));
                int n = Mathf.Clamp(Mathf.RoundToInt(4f * Mathf.Sqrt(m.Count / 100f)), 4, 16);
                switch (m.UnitId)
                {
                    case "brawler": q.Range = 1.7f; q.Dps = 9f; q.Rate = 1.7f; q.Speed = 4.2f; q.Armor = 0.25f; q.SoldierHp = 34; q.Spacing = 0.42f; break;
                    case "marksman": q.Range = 8.5f; q.Dps = 4.6f; q.Rate = 1.9f; q.Speed = 3.6f; q.Armor = 0f; q.SoldierHp = 20; q.Spacing = 0.42f; break;
                    default: q.Range = 6.8f; q.Dps = 16f; q.Rate = 0.9f; q.Splash = 1.5f; q.Speed = 3f; q.Armor = 0.4f; q.SoldierHp = 80; q.Spacing = 0.95f; n = Mathf.Max(2, n / 3); break;
                }
                var bonus = MarchModifiers.ForSquad(m);
                q.Dps *= tier * _armory.DamageMult * bonus.AtkMult;
                q.SoldierHp *= tier * 1.35f * _armory.HpMult * _armory.ArenaSizeMult * bonus.HpMult;
                q.Armor = Mathf.Min(0.70f, q.Armor + bonus.DefBonus);
                q.LethBonus = bonus.LethBonus;
                q.MaxFigures = n; q.MaxHp = q.Hp = n * q.SoldierHp;
                q.Pos = q.Dest = starts[Mathf.Min(i, starts.Length - 1)];
                var spr = Art.Get(Art.UnitSprite(m.UnitId));
                var cc = Art.ClassColor(def.Class);
                var liftTint = Color.Lerp(Color.white, cc, 0.4f) * 0.14f;
                var liftCol = new Color(liftTint.r, liftTint.g, liftTint.b, 1f);
                // Soft class-tinted light pool behind the formation: a backlight that rims the silhouettes.
                q.Back = WorldSprite("squadBack", Art.Glow, Art.Additive, -25300);
                q.Back.color = new Color(cc.r * 0.2f, cc.g * 0.2f, cc.b * 0.2f, 1f);
                for (int f = 0; f < n; f++)
                {
                    var go = new GameObject("soldier"); go.transform.SetParent(_world, false);
                    var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = spr; sr.sharedMaterial = Art.Lit;
                    float sc = m.UnitId == "rig" ? (f == 0 ? 0.91f : 0.67f) / spr.bounds.size.x
                        : (m.UnitId == "brawler" ? 1.04f : 1.15f) / spr.bounds.size.y;
                    go.transform.localScale = Vector3.one * sc;
                    var sh = new GameObject("sh").AddComponent<SpriteRenderer>(); sh.transform.SetParent(go.transform, false);
                    sh.sprite = Art.Shadow; sh.sharedMaterial = Art.Unlit; sh.color = new Color(0, 0, 0, 0.78f); sh.sortingOrder = -28000;
                    float sw = spr.bounds.size.x * 0.86f; sh.transform.localScale = new Vector3(sw, sw * 0.32f, 1);
                    // Additive copy of the same sprite: brightens the dark figure art ~1.4x with a faint class tint,
                    // so troops separate from the dark pavement without Light2D.
                    var lift = new GameObject("lift").AddComponent<SpriteRenderer>(); lift.transform.SetParent(go.transform, false);
                    lift.sprite = spr; lift.sharedMaterial = Art.Additive; lift.color = liftCol;
                    // Faction rim: a slightly enlarged flat-colour silhouette drawn behind the whole formation
                    // (UpdateSquadVisuals), so every figure gets a crisp class-coloured edge against the pavement.
                    SpriteRenderer rim = null;
                    if (rimMat != null)
                    {
                        rim = new GameObject("rim").AddComponent<SpriteRenderer>(); rim.transform.SetParent(go.transform, false);
                        rim.sprite = spr; rim.sharedMaterial = rimMat; rim.color = RimRgb(cc, 0.78f);
                        Vector3 bc = spr.bounds.center;
                        rim.transform.localPosition = new Vector3(bc.x * (1f - RimScale), bc.y * (1f - RimScale) + 0.03f / sc, 0f);
                        rim.transform.localScale = Vector3.one * RimScale;
                    }
                    q.FigRims.Add(rim);
                    q.Figs.Add(sr); q.FigShadows.Add(sh); q.FigLifts.Add(lift); q.FigPos.Add(q.Pos + new Vector2(Random.Range(-1f, 1f), -8f - Random.value * 2));
                }
                q.CallSign = SquadCallSign(march, i);
                // Selection ring + world badge
                q.Ring = new GameObject("ring").AddComponent<SpriteRenderer>(); q.Ring.transform.SetParent(_world, false);
                q.Ring.sprite = ThinRing(); q.Ring.sharedMaterial = Art.Unlit; q.Ring.sortingOrder = -25100;
                q.Badge = new GameObject("badge").transform; q.Badge.SetParent(_world, false);
                var pill = new GameObject("pill").AddComponent<SpriteRenderer>(); pill.transform.SetParent(q.Badge, false);
                pill.sprite = Art.Rounded; pill.drawMode = SpriteDrawMode.Sliced; pill.size = new Vector2(2.68f, 0.7f); q.Plate = pill;
                pill.sharedMaterial = Art.Unlit; pill.color = new Color(0.04f, 0.05f, 0.06f, 0.85f); pill.sortingOrder = 31700;
                var barBg = new GameObject("barBg").AddComponent<SpriteRenderer>(); barBg.transform.SetParent(q.Badge, false);
                barBg.sprite = Art.White; barBg.sharedMaterial = Art.Unlit; barBg.color = new Color(0, 0, 0, 0.8f); barBg.sortingOrder = 31701;
                barBg.transform.localPosition = new Vector3(0, -0.22f, 0); barBg.transform.localScale = new Vector3(1.8f / Art.White.bounds.size.x, 0.08f / Art.White.bounds.size.y, 1);
                q.Bar = new GameObject("bar").AddComponent<SpriteRenderer>(); q.Bar.transform.SetParent(q.Badge, false);
                q.Bar.sprite = Art.White; q.Bar.sharedMaterial = Art.Unlit; q.Bar.color = Art.ClassColor(def.Class); q.Bar.sortingOrder = 31702;
                q.Count = new GameObject("count").AddComponent<TextMeshPro>(); q.Count.transform.SetParent(q.Badge, false);
                q.Count.fontSize = 3.45f; q.Count.fontStyle = FontStyles.Bold; q.Count.alignment = TextAlignmentOptions.Center;
                q.Count.textWrappingMode = TextWrappingModes.NoWrap; q.Count.sortingOrder = 31703; q.Count.transform.localPosition = new Vector3(0, 0.07f, 0);
                _squads.Add(q);
            }
        }

        void SpawnBoss()
        {
            var go = new GameObject("boss"); go.transform.SetParent(_world, false);
            var b = new AEnemy { Kind = _bossId, Class = _bossDef.Class, T = go.transform, Boss = true, Radius = 1.9f, Height = 6.4f };
            b.Sr = go.AddComponent<SpriteRenderer>(); b.Sr.sprite = Art.BossSprite(_bossId, out b.BaseTint); b.Sr.sharedMaterial = Art.Lit; b.Sr.color = b.BaseTint;
            _bossBaseScale = b.Height / b.Sr.sprite.bounds.size.y;
            go.transform.localScale = Vector3.one * _bossBaseScale;
            var sh = new GameObject("sh").AddComponent<SpriteRenderer>(); sh.transform.SetParent(go.transform, false);
            sh.sprite = Art.Shadow; sh.sharedMaterial = Art.Unlit; sh.color = new Color(0, 0, 0, 0.6f); sh.sortingOrder = -28000;
            float sw = b.Sr.sprite.bounds.size.x * 0.8f; sh.transform.localScale = new Vector3(sw, sw * 0.3f, 1); b.Shadow = sh;
            b.MaxHp = b.Hp = CombatTuning.ArenaBossHp(_level.Level);
            b.Dmg = 0.11f; // fraction of squad max HP per melee hit
            // The opening formation can engage immediately with its ranged squads.
            _bossHome = new Vector2(0, 1.9f);
            b.Pos = _bossHome + new Vector2(0, 10);
            _boss = b;
            _enemies.Add(b);
            BuildBossPresence();
        }

        SpriteRenderer WorldSprite(string goName, Sprite s, Material m, int order)
        {
            var sr = new GameObject(goName).AddComponent<SpriteRenderer>();
            sr.transform.SetParent(_world, false);
            sr.sprite = s; sr.sharedMaterial = m; sr.sortingOrder = order;
            return sr;
        }

        // ---------------------------------------------------------------- ground-level indicators
        // Art.Ring is a thick neon band that blooms over squads at phone scale. Indicators in the arena use a thin
        // ring with the same peak radius (RingEdge), so all existing scale maths stays valid.
        static Sprite _thinRing;
        static Sprite ThinRing()
        {
            if (_thinRing != null) return _thinRing;
            const int size = 128;
            var t = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "arena_thinRing", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size - 0.5f, dy = (y + 0.5f) / size - 0.5f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy) * 2f;
                    float edge = Mathf.Clamp01(1f - Mathf.Abs(d - RingEdge) * 26f);
                    float inner = d < RingEdge ? Mathf.Clamp01((d - RingEdge * 0.55f) / (RingEdge * 0.45f)) * 0.16f : 0f;
                    px[y * size + x] = new Color(1f, 1f, 1f, Mathf.Max(edge, inner));
                }
            t.SetPixels(px); t.Apply(true, true);
            _thinRing = Sprite.Create(t, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
            return _thinRing;
        }

        // ---------------------------------------------------------------- thin tracers
        // Fx.Tracer is a wide AdditiveHot streak: ten of them per marksman volley fused into one overexposed block at
        // phone scale. Arena gunfire uses this pooled, narrow, sub-bloom streak with a per-shot stagger instead, so each
        // trajectory stays readable.
        class ArenaTracer { public SpriteRenderer Sr; public Vector2 From, Dir; public float Dist, Delay, T, Dur, Len; public Color C; }
        readonly List<ArenaTracer> _tracers = new List<ArenaTracer>(64);
        readonly Stack<ArenaTracer> _tracerPool = new Stack<ArenaTracer>(64);
        const float TracerWidth = 0.09f, TracerMaxLen = 1.05f;

        void ThinTracer(Vector2 from, Vector2 to, Color c, float speed, float delay)
        {
            if (_world == null || _tracers.Count >= 72) return;
            Vector2 d = to - from;
            float dist = d.magnitude;
            if (dist < 0.05f) return;
            var tr = _tracerPool.Count > 0 ? _tracerPool.Pop() : new ArenaTracer { Sr = WorldSprite("tracer", Art.Streak, Art.Additive, 31000) };
            tr.From = from; tr.Dir = d / dist; tr.Dist = dist;
            tr.Delay = delay; tr.T = 0f; tr.Dur = Mathf.Max(0.05f, dist / speed);
            tr.Len = Mathf.Min(TracerMaxLen, dist * 0.45f);
            tr.C = c;
            tr.Sr.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            tr.Sr.gameObject.SetActive(false);
            _tracers.Add(tr);
        }

        void TickTracers(float dt)
        {
            for (int i = _tracers.Count - 1; i >= 0; i--)
            {
                var tr = _tracers[i];
                if (tr.Sr == null) { _tracers.RemoveAt(i); continue; }
                if (tr.Delay > 0f) { tr.Delay -= dt; if (tr.Delay > 0f) continue; }
                tr.T += dt;
                float k = tr.T / tr.Dur;
                if (k >= 1f)
                {
                    tr.Sr.gameObject.SetActive(false);
                    _tracers.RemoveAt(i);
                    _tracerPool.Push(tr);
                    continue;
                }
                if (!tr.Sr.gameObject.activeSelf) tr.Sr.gameObject.SetActive(true);
                float head = k * tr.Dist;
                float len = Mathf.Min(tr.Len, head + 0.08f); // grows out of the muzzle instead of popping in full length
                tr.Sr.transform.position = tr.From + tr.Dir * (head - len * 0.5f);
                tr.Sr.transform.localScale = new Vector3(len, TracerWidth, 1f);
                float fade = k > 0.7f ? (1f - k) / 0.3f : 1f;
                tr.Sr.color = new Color(tr.C.r * fade, tr.C.g * fade, tr.C.b * fade, 1f);
            }
        }

        // ---------------------------------------------------------------- faction rim light
        const float RimScale = 1.12f;
        static Material _rimMat; static bool _rimTried;

        /// <summary>Flat-colour additive silhouette material (Resources/Shaders/ArenaRim.shader). Null when the shader is
        /// missing/unsupported: the rims are then simply skipped, nothing else depends on them.</summary>
        static Material RimMaterial()
        {
            if (_rimTried) return _rimMat;
            _rimTried = true;
            var sh = Resources.Load<Shader>("Shaders/ArenaRim");
            if (sh != null && sh.isSupported) _rimMat = new Material(sh) { name = "arena_rim" };
            return _rimMat;
        }

        // The rim shader outputs rgb * alpha (no texture colour, intensity 1): keep peaks under the 0.9 bloom threshold.
        static Color RimRgb(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, 1f);

        /// <summary>Pooled expanding ring/glow drawn on the ground beneath every unit (order -25050), used instead of
        /// Fx rings (order 31200, above units and labels) for effects centred on a squad.</summary>
        class GroundPulse { public SpriteRenderer Sr; public float T, Life, From, To; public Color C; }
        readonly List<GroundPulse> _pulses = new List<GroundPulse>(16);
        readonly Stack<GroundPulse> _pulsePool = new Stack<GroundPulse>(16);

        void GroundRing(Vector2 at, Color c, float from, float to, float life) => GroundFx(ThinRing(), at, c, from, to, life, 0.28f);
        void GroundGlow(Vector2 at, Color c, float size, float life) => GroundFx(Art.Glow, at, c, size, size * 1.2f, life, 0.16f);

        void GroundFx(Sprite s, Vector2 at, Color c, float from, float to, float life, float strength)
        {
            if (_world == null) return;
            var p = _pulsePool.Count > 0 ? _pulsePool.Pop() : new GroundPulse { Sr = WorldSprite("groundPulse", s, Art.Additive, -25050) };
            p.Sr.sprite = s;
            p.Sr.gameObject.SetActive(true);
            p.Sr.transform.position = at;
            p.T = 0f; p.Life = Mathf.Max(0.05f, life); p.From = from; p.To = to;
            // Additive output is rgb * a * 3: keep the peak channel under the 0.9 bloom threshold.
            p.C = new Color(c.r * strength, c.g * strength, c.b * strength, 1f);
            _pulses.Add(p);
            TickPulse(p, 0f);
        }

        bool TickPulse(GroundPulse p, float dt)
        {
            p.T += dt;
            float k = Mathf.Clamp01(p.T / p.Life);
            float e = 1f - (1f - k) * (1f - k);
            p.Sr.transform.localScale = Vector3.one * Mathf.Lerp(p.From, p.To, e);
            var c = p.C; c.a = 1f - k; p.Sr.color = c;
            return k < 1f;
        }

        void TickPulses(float dt)
        {
            for (int i = _pulses.Count - 1; i >= 0; i--)
            {
                var p = _pulses[i];
                if (p.Sr == null) { _pulses.RemoveAt(i); continue; }
                if (TickPulse(p, dt)) continue;
                p.Sr.gameObject.SetActive(false);
                _pulses.RemoveAt(i);
                _pulsePool.Push(p);
            }
        }

        /// <summary>Layered additive aura, ground light pool and a scarred "domain" under the boss: reads as a lit,
        /// grounded giant without Light2D. Six static quads; the two aura layers are the only large overdraw.</summary>
        void BuildBossPresence()
        {
            _bossAccent = BossAccent(_bossId);
            var crack = WorldSprite("domainCrack", Art.Crack, Art.Unlit, -28500);
            crack.transform.position = _bossHome + new Vector2(0, 0.2f);
            crack.transform.localScale = new Vector3(9f, 4.6f, 1); crack.color = new Color(1, 1, 1, 0.75f);
            _groundShadow = WorldSprite("bossGroundShadow", Art.Shadow, Art.Unlit, -27990);
            _groundPool = WorldSprite("bossPool", Art.Glow, Art.Additive, -27950);
            for (int i = 0; i < _domainRings.Length; i++) _domainRings[i] = WorldSprite("domainRing", Art.Ring, Art.Additive, -27900);
            _auraBack = WorldSprite("auraBack", Art.Glow, Art.Additive, -1000);
            _auraCore = WorldSprite("auraCore", Art.Glow, Art.Additive, -1000);
            // The generic floor glow takes the boss's colour so the whole arena reads as its domain.
            var floor = _world.Find("floorGlow");
            if (floor != null) floor.GetComponent<SpriteRenderer>().color = _bossAccent * 0.14f;
            UpdateBossPresence(0f);
        }

        void UpdateBossPresence(float dt)
        {
            var b = _boss;
            if (b == null || b.T == null || _auraBack == null) return;
            bool alive = b.Hp > 0 && !b.Dying;
            bool vis = alive && b.Sr != null && b.Sr.enabled;
            _presenceK = dt <= 0f ? (vis ? 1f : 0f) : Mathf.MoveTowards(_presenceK, vis ? 1f : 0f, dt * 3f);
            float t = Time.time;
            Color acc = _bossEnraged ? Color.Lerp(_bossAccent, new Color(1f, 0.2f, 0.15f), 0.65f) : _bossAccent;
            float pulse = 0.5f + 0.5f * Mathf.Sin(t * (_bossEnraged ? 5.5f : 2.2f));

            // Idle breathing + hit squash. Never touches rotation (the death tumble owns it).
            _bossPunch *= Mathf.Exp(-dt * 9f);
            if (alive)
            {
                float br = Mathf.Sin(t * (_bossEnraged ? 3.6f : 2.2f));
                b.T.localScale = new Vector3(_bossBaseScale * (1f - 0.012f * br + _bossPunch), _bossBaseScale * (1f + 0.022f * br - _bossPunch * 0.6f), 1f);
            }

            float k = _presenceK;
            Vector2 c = b.Center + new Vector2(0, 0.3f);
            int order = b.Sr != null ? b.Sr.sortingOrder : 0;
            _auraBack.transform.position = c;
            _auraBack.transform.localScale = new Vector3(8.8f, 9.6f, 1) * (1f + 0.04f * pulse);
            _auraBack.sortingOrder = order - 3;
            _auraBack.color = acc * ((0.26f + 0.12f * pulse) * k);
            _auraCore.transform.position = c + new Vector2(0, -0.6f);
            _auraCore.transform.localScale = new Vector3(4.6f, 4.2f, 1);
            _auraCore.sortingOrder = order - 2;
            _auraCore.color = Color.Lerp(acc, Color.white, 0.35f) * ((0.16f + 0.08f * (1f - pulse)) * k);

            // Ground stays put while the boss is still falling in.
            Vector2 g = _introDrop < 1f ? _bossHome : b.Pos;
            float gs = Mathf.Lerp(0.35f, 1f, _introDrop);
            _groundShadow.transform.position = g + new Vector2(0, 0.15f);
            _groundShadow.transform.localScale = new Vector3(8.5f, 2.6f, 1) * gs;
            _groundShadow.color = new Color(0, 0, 0, 0.6f * Mathf.Lerp(0.4f, 1f, _introDrop) * k);
            _groundPool.transform.position = g + new Vector2(0, 0.25f);
            _groundPool.transform.localScale = new Vector3(10f, 3f, 1) * gs;
            _groundPool.color = acc * ((0.28f + 0.1f * pulse) * k * _introDrop);
            for (int i = 0; i < _domainRings.Length; i++)
            {
                float ph = Mathf.Repeat(t / 2.4f + i * 0.5f, 1f);
                var r = _domainRings[i];
                r.transform.position = g + new Vector2(0, 0.2f);
                float w = Mathf.Lerp(2.5f, 11f, ph);
                r.transform.localScale = new Vector3(w, w * 0.32f, 1);
                r.color = acc * (0.5f * (1f - ph) * k * _introDrop);
            }

            // A slow trickle of spores/embers rising off the boss (pooled Fx particles, ~10 alive at once).
            if (vis && dt > 0f)
            {
                _emberT -= dt;
                if (_emberT <= 0f)
                {
                    _emberT = _bossEnraged ? 0.06f : 0.1f;
                    var p = b.Pos + new Vector2(Random.Range(-2.6f, 2.6f), Random.Range(0.3f, b.Height * 0.8f));
                    Fx.I.Rising(p, Art.Dot, Color.Lerp(acc, Color.white, 0.25f), 1, 0.3f);
                }
            }
        }

        IEnumerator Intro()
        {
            _over = true;
            Vector2 start = _bossHome + new Vector2(0, 10f);
            _boss.Pos = start; _introDrop = 0f;
            Sfx.I.Play("growl", 1f, 0);
            // Tremors before the drop while the landing shadow grows.
            float t = 0;
            while (t < 0.45f) { t += Time.deltaTime; CameraRig.I.Shake(0.5f * Time.deltaTime); yield return null; }
            t = 0;
            const float drop = 0.75f;
            while (t < drop)
            {
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / drop);
                _introDrop = k;
                _boss.Pos = Vector2.LerpUnclamped(start, _bossHome, k * k);
                yield return null;
            }
            _boss.Pos = _bossHome; _introDrop = 1f;
            // Impact: squash, shockwaves, debris, scorched crater, white flash.
            _bossPunch = 0.14f;
            CameraRig.I.Shake(0.9f);
            CameraRig.I.HitStop(0.07f);
            Fx.I.Explosion(_bossHome + Vector2.up * 0.4f, 2.2f, new Color(0.75f, 0.62f, 0.5f));
            Fx.I.Ring(_bossHome, _bossAccent, 1f, 13f, 0.8f);
            Fx.I.Ring(_bossHome + Vector2.up * 0.2f, new Color(1f, 0.9f, 0.75f), 0.6f, 8f, 0.45f);
            for (int i = 0; i < 16; i++) Fx.I.Debris(_bossHome + Random.insideUnitCircle * 1.5f, new Color(0.42f, 0.36f, 0.32f));
            Fx.I.Decal(_bossHome, new Color(0, 0, 0, 0.7f), 5f, Art.Crack);
            if (_flash != null) _flash.color = new Color(1, 1, 1, 0.35f);
            Sfx.I.Play("boom", 1f, 0);
            yield return new WaitForSeconds(0.2f);
            Sfx.I.Play("growl", 0.9f, 0.05f, 0f);
            StartCoroutine(IntroCard());
            yield return new WaitForSeconds(1.2f);
            _over = false;
            // Contextual instruction panel (UpdateInstruction) replaces the old static controls hint.
        }

        // While the intro card is up it owns the instruction slot under the boss bar; a live hazard
        // warning reclaims the slot immediately (UpdateInstruction zeroes this and the card fades out).
        float _cardUntil;

        /// <summary>
        /// Compact boss title card docked directly under the boss HP panel (in the instruction slot), so the
        /// battlefield between boss and squads stays continuous. The name already lives in the HP panel, so the
        /// card leads with the epithet and flashes the panel border to tie the two together.
        /// </summary>
        IEnumerator IntroCard()
        {
            var accent = _bossAccent;
            const float dur = 2.4f, fade = 0.35f;
            _cardUntil = Time.time + dur;
            _bossHitFlash = 1f;
            var card = UI.Rect(GameBoot.I.UiRoot, "bossCard");
            card.At(0.5f, 1f, 820f, 104f, 0f, -156f);
            UI.SubCanvas(card, raycast: false);
            var group = card.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false; group.interactable = false;
            var halo = UI.Img(card, Art.Glow, new Color(accent.r, accent.g, accent.b, 0.3f), "halo");
            halo.type = Image.Type.Simple; halo.rectTransform.At(0.5f, 0.5f, 1100, 250);
            var strip = UI.Img(card, Art.White, new Color(0.05f, 0.01f, 0.01f, 0.86f), "strip");
            strip.type = Image.Type.Simple; strip.rectTransform.Fill();
            var lineTop = UI.Img(card, Art.White, accent, "lineTop"); lineTop.type = Image.Type.Simple; lineTop.rectTransform.HStretch(1, 4);
            var lineBot = UI.Img(card, Art.White, accent, "lineBot"); lineBot.type = Image.Type.Simple; lineBot.rectTransform.HStretch(0, 4);
            var sub = UI.Txt(card, $"ZONE {_level.Level}  ·  BOSS ENCOUNTER", 22, Color.Lerp(accent, Color.white, 0.35f), TextAlignmentOptions.Center, true);
            sub.rectTransform.HStretch(1, 28, -12, 24); sub.characterSpacing = 8;
            var epi = UI.Txt(card, BossEpithet(_bossId), 46, new Color(1f, 0.9f, 0.82f), TextAlignmentOptions.Center, true);
            epi.rectTransform.HStretch(0, 56, 6, 24); epi.characterSpacing = 6; epi.fontStyle = FontStyles.Bold | FontStyles.Italic;
            epi.textWrappingMode = TextWrappingModes.NoWrap;
            epi.enableAutoSizing = true; epi.fontSizeMin = 30; epi.fontSizeMax = 46;
            epi.outlineWidth = 0.15f; epi.outlineColor = new Color32(0, 0, 0, 200);
            float t = 0;
            while (t < dur)
            {
                if (card == null) yield break;
                t += Time.deltaTime;
                // A live hazard warning cut the card short: skip straight to the fade-out.
                if (_cardUntil <= 0f && t < dur - fade) t = dur - fade;
                float open = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.18f));
                card.localScale = new Vector3(1f, Mathf.Max(0.001f, open), 1f);
                epi.rectTransform.localScale = Vector3.one * (Mathf.Lerp(1.35f, 1f, Mathf.Clamp01(t / 0.25f)) + 0.02f * t);
                float lines = Mathf.Clamp01((t - 0.08f) / 0.3f);
                lineTop.rectTransform.localScale = new Vector3(lines, 1, 1);
                lineBot.rectTransform.localScale = new Vector3(lines, 1, 1);
                group.alpha = t > dur - fade ? Mathf.Clamp01((dur - t) / fade) : 1f;
                yield return null;
            }
            _cardUntil = 0f;
            if (card != null) Destroy(card.gameObject);
        }

        // ================================================================ loop
        void Update()
        {
            if (_pause != null && _pause.IsOpen)
            {
                if (_drag != null || _pendingTap || _dragFingerId >= 0) CancelDrag();
                return;
            }
            float dt = Time.deltaTime;
            UpdateBossPresence(dt);
            TickDyingEnemies(dt);
            UpdateHud(dt);
            if (_over) { if (_drag != null || _pendingTap || _dragFingerId >= 0) CancelDrag(); return; }
            if (_drag != null && _drag.Dead) CancelDrag();
            _time += dt;
            _warcryT -= dt; _shieldT -= dt; _fireFieldT -= dt; _empStunT -= dt; _slowT -= dt;

            HandleInput();
            foreach (var q in _squads) if (!q.Dead) { MoveSquad(q, dt); FireSquad(q, dt); }
            UpdateEnemies(dt);
            UpdateCrates(dt);
            Spawning(dt);
            BossBrain(dt);
            if (_fireFieldT > 0) FireField(dt);
            FlushBossDamage();

            if (_boss.Hp <= 0) StartCoroutine(End(true));
            else if (AllSquadsDead()) StartCoroutine(End(false));
        }

        void LateUpdate()
        {
            if (_world == null || _pause == null || _pause.IsOpen) return;
            UpdateSquadVisuals(Time.deltaTime);
            UpdateEnemyVisuals(Time.deltaTime);
            TickPulses(Time.deltaTime);
            TickTracers(Time.deltaTime);
            UpdateInstruction();
        }

        bool AllSquadsDead()
        {
            for (int i = 0; i < _squads.Count; i++) if (!_squads[i].Dead) return false;
            return true;
        }

        ASquad NearestLiveSquad(Vector2 pos)
        {
            ASquad best = null;
            float bestSqr = float.MaxValue;
            for (int i = 0; i < _squads.Count; i++)
            {
                var q = _squads[i];
                if (q.Dead) continue;
                float sqr = (q.Center - pos).sqrMagnitude;
                if (sqr < bestSqr) { bestSqr = sqr; best = q; }
            }
            return best;
        }

        // ---------------------------------------------------------------- input
        void CancelDrag()
        {
            _drag = null;
            _pendingTap = false;
            _dragFingerId = -1;
            DrawPath(null, Vector2.zero, false);
        }

        void HandleInput()
        {
            var cam = GameBoot.I.Cam;
            var touches = ETouch.activeTouches;
            if (touches.Count > 0 || _dragFingerId >= 0)
            {
                if (_dragFingerId < 0)
                {
                    for (int i = 0; i < touches.Count; i++)
                    {
                        var t = touches[i];
                        if (t.phase == TouchPhase.Began && !UiInput.IsOverUi(t.screenPosition))
                        {
                            _dragFingerId = t.touchId;
                            BeginPress(cam.ScreenToWorldPoint(t.screenPosition));
                            break;
                        }
                    }
                    return;
                }
                bool found = false;
                for (int i = 0; i < touches.Count; i++)
                {
                    var t = touches[i];
                    if (t.touchId != _dragFingerId) continue;
                    found = true;
                    Vector2 wp = cam.ScreenToWorldPoint(t.screenPosition);
                    if (t.phase == TouchPhase.Ended)
                    {
                        CompletePress(wp);
                        CancelDrag();
                    }
                    else if (t.phase == TouchPhase.Canceled)
                    {
                        CancelDrag();
                    }
                    else
                    {
                        HoldPress(wp);
                    }
                    break;
                }
                if (!found) CancelDrag();
                return;
            }

            var mouse = Mouse.current;
            if (mouse == null) return;
            Vector2 sp = mouse.position.ReadValue();
            Vector2 mwp = cam.ScreenToWorldPoint(sp);
            if (mouse.leftButton.wasPressedThisFrame && !UiInput.IsOverUi(sp)) BeginPress(mwp);
            if (mouse.leftButton.isPressed) HoldPress(mwp);
            if (mouse.leftButton.wasReleasedThisFrame) { CompletePress(mwp); CancelDrag(); }
            else if (!mouse.leftButton.isPressed && (_drag != null || _pendingTap)) CancelDrag();
        }

        void BeginPress(Vector2 wp)
        {
            _drag = _squads.Where(q => !q.Dead && Vector2.Distance(q.Center, wp) < q.Radius + 1.0f).OrderBy(q => Vector2.Distance(q.Center, wp)).FirstOrDefault();
            if (_drag != null) { _selected = _drag; Sfx.I.Play("ui", 0.5f); }
            else _pendingTap = _selected != null && !_selected.Dead;
        }

        void HoldPress(Vector2 wp)
        {
            var actor = _drag ?? (_pendingTap ? _selected : null);
            if (actor == null || actor.Dead) { DrawPath(null, wp, false); return; }
            bool showPath = _drag != null && Vector2.Distance(wp, _drag.Center) > 0.6f;
            object target = showPath ? TargetAt(wp) : null;
            DrawPath(showPath ? actor.Pos : (Vector2?)null, target != null ? TargetPos(target) : Destination(wp), target != null);
        }

        static Vector2 Destination(Vector2 wp) =>
            new Vector2(Mathf.Clamp(wp.x, -HalfW, HalfW), Mathf.Clamp(wp.y - 0.5f, MinY, MaxY));

        void CompletePress(Vector2 wp)
        {
            var actor = _drag ?? (_pendingTap ? _selected : null);
            if (actor == null || actor.Dead) return;
            if (_drag == null || Vector2.Distance(wp, _drag.Center) > 0.6f)
            {
                var target = TargetAt(wp);
                if (target != null && TargetAlive(target))
                {
                    actor.EvadeUntil = 0;
                    actor.Focus = target;
                    Fx.I.Ring(TargetPos(target), Art.Red, 0.4f, 1.8f, 0.35f);
                }
                else
                {
                    actor.Focus = null;
                    actor.Dest = Destination(wp);
                    // A deliberate retreat has priority over melee auto-acquisition until impact.
                    foreach (var w in _warnings)
                        if (w.Covers(actor, actor.Pos)) actor.EvadeUntil = Mathf.Max(actor.EvadeUntil, w.End);
                    GroundRing(actor.Dest, Threatened(actor, actor.Dest) ? Danger : Clear, 0.3f, 1.4f, 0.35f);
                }
                Sfx.I.Play("ui", 0.6f);
            }
        }

        object TargetAt(Vector2 wp)
        {
            AEnemy nearest = null;
            float best = float.MaxValue;
            foreach (var e in _enemies)
            {
                if (e.Hp <= 0 || e.Untargetable) continue;
                float d = (e.Center - wp).sqrMagnitude, radius = e.Radius + (e.Boss ? 1.2f : 0.7f);
                if (d < best && d < radius * radius) { nearest = e; best = d; }
            }
            if (nearest != null) return nearest;
            foreach (var c in _crates)
                if (c.Landed && c.Hp > 0 && (TargetPos(c) - wp).sqrMagnitude < 1.21f) return c;
            return null;
        }

        void DrawPath(Vector2? from, Vector2 to, bool attack)
        {
            bool on = from.HasValue;
            _dragRing.gameObject.SetActive(on);
            var col = attack ? Art.Orange : on && Threatened(_drag, to) ? Danger : Clear;
            if (on) _dragRing.transform.localScale = Vector3.one * (attack ? 1.8f : 2f * _drag.Footprint / RingEdge);
            for (int i = 0; i < _dragDots.Count; i++)
            {
                _dragDots[i].gameObject.SetActive(on);
                if (!on) continue;
                float k = (i + Mathf.Repeat(Time.time * 4f, 1f)) / _dragDots.Count;
                _dragDots[i].transform.position = Vector2.Lerp(from.Value, to, k);
                _dragDots[i].color = col;
            }
            if (on) { _dragRing.transform.position = to; _dragRing.color = col; }
        }

        // ---------------------------------------------------------------- squads
        static Vector2 TargetPos(object t) => t is AEnemy e ? e.Center : (Vector2)((ACrate)t).T.position + Vector2.up * 0.4f;
        static bool TargetAlive(object t) => t is AEnemy e ? e.Hp > 0 && e.T != null && !e.Untargetable : t is ACrate c && c.T != null && c.Hp > 0;
        void ClearFocus(object target)
        {
            foreach (var q in _squads)
                if (q.Focus == target) q.Focus = null;
        }

        void MoveSquad(ASquad q, float dt)
        {
            if (q.Focus != null && !TargetAlive(q.Focus)) q.Focus = null;
            // Brawlers auto-engage anything close when idle.
            if (q.Focus == null && q.Def.Class == UnitClass.Melee && q.EvadeUntil <= _time && (q.Dest - q.Pos).sqrMagnitude < 0.04f)
            {
                AEnemy near = null;
                float bestSqr = 4.5f * 4.5f;
                for (int i = 0; i < _enemies.Count; i++)
                {
                    var e = _enemies[i];
                    if (e.Hp <= 0 || e.Untargetable) continue;
                    float sqr = (e.Center - q.Center).sqrMagnitude;
                    if (sqr < bestSqr) { bestSqr = sqr; near = e; }
                }
                if (near != null) q.Focus = near;
            }
            Vector2 goal = q.Dest;
            if (q.Focus != null)
            {
                var tp = TargetPos(q.Focus);
                float reach = q.Range + (q.Focus is AEnemy fe ? fe.Radius : 0.5f) + q.Radius * 0.5f;
                if (Vector2.Distance(tp, q.Center) > reach * 0.92f) { goal = tp - (tp - q.Center).normalized * reach * 0.85f - new Vector2(0, 0.5f); q.Dest = q.Pos; }
                else goal = q.Pos;
            }
            goal = new Vector2(Mathf.Clamp(goal.x, -HalfW, HalfW), Mathf.Clamp(goal.y, MinY, MaxY + 1.5f));
            float spd = q.Speed * (_slowT > 0 ? 0.55f : 1f) * (q.EvadeUntil > _time ? 1.55f : 1f);
            q.Pos = Vector2.MoveTowards(q.Pos, goal, spd * dt);
            if (q.Focus != null) q.Dest = q.Pos;
            // Walk over crates to open them.
            foreach (var c in _crates) if (c.Landed && c.Hp > 0 && Vector2.Distance(c.T.position, q.Pos) < q.Radius + 0.6f) OpenCrate(c, q);
        }

        object PickTarget(ASquad q)
        {
            if (q.Focus != null && TargetAlive(q.Focus) && Vector2.Distance(TargetPos(q.Focus), q.Center) <= q.Range + (q.Focus is AEnemy fe ? fe.Radius : 0.6f) + q.Radius)
                return q.Focus;
            AEnemy best = null; float bs = float.MaxValue;
            foreach (var e in _enemies)
            {
                if (e.Hp <= 0 || e.Untargetable) continue;
                float d = Vector2.Distance(e.Center, q.Center) - e.Radius;
                if (d > q.Range + q.Radius) continue;
                float score = d - (Counter.Beats(q.Def.Class, e.Class) ? 2f : 0) + (e.Boss ? 1.5f : 0);
                if (score < bs) { bs = score; best = e; }
            }
            return best;
        }

        void FireSquad(ASquad q, float dt)
        {
            q.FireAcc += q.Rate * _rateMult * (_warcryT > 0 ? 1.8f : 1f) * dt;
            if (q.FireAcc < 1) return;
            var target = PickTarget(q);
            if (target == null) { q.FireAcc = 1; return; }
            q.FireAcc -= 1;
            int alive = q.Alive;
            float volley = alive * q.Dps * _dmgMult / q.Rate;
            var tp = TargetPos(target);
            var enemy = target as AEnemy;
            if (enemy != null) volley *= Counter.Mult(q.Def.Class, enemy.Class);

            switch (q.Setup.UnitId)
            {
                case "brawler":
                    for (int i = 0; i < Mathf.Min(alive, 6); i++) Fx.I.Sparks(tp + Random.insideUnitCircle * 0.6f, 2, new Color(1f, 0.85f, 0.6f));
                    Fx.I.Ring(tp, new Color(1f, 0.7f, 0.4f), 0.3f, 1.4f, 0.18f);
                    Sfx.I.Play("slash", 0.5f, 0.2f, 0.05f);
                    LungeFigures(q, tp);
                    break;
                case "marksman":
                    for (int i = 0; i < alive; i++)
                    {
                        var from = q.FigPos[i] + new Vector2(0, 0.75f);
                        var to = tp + Random.insideUnitCircle * 0.35f;
                        // Staggered within the volley so ten rifles read as a ripple of distinct shots.
                        ThinTracer(from, to, new Color(0.32f, 0.27f, 0.15f), 55f, i * 0.024f + Random.value * 0.02f);
                        if (i < 3) Fx.I.MuzzleFlash(from, (to - from).normalized);
                    }
                    Fx.I.Sparks(tp, 6, new Color(1f, 0.8f, 0.4f));
                    Sfx.I.Play("mg", 0.4f, 0.12f, 0.04f);
                    break;
                default:
                    for (int i = 0; i < alive; i++)
                    {
                        var from = q.FigPos[i] + new Vector2(0, 0.6f);
                        Fx.I.Lob(from, tp + Random.insideUnitCircle * 0.3f, new Color(1f, 0.6f, 0.25f), 0.35f);
                    }
                    StartCoroutine(Delayed(0.35f, () => { Fx.I.Explosion(tp, 0.9f, new Color(1f, 0.55f, 0.2f)); Sfx.I.Play("boom", 0.45f, 0.15f, 0.05f); }, allowAfterVictory: true));
                    break;
            }

            if (q.Splash > 0)
            {
                // Full damage on the focus, half to anything else in the blast.
                StartCoroutine(Delayed(0.35f, () =>
                {
                    if (target is ACrate sc) DamageCrate(sc, volley, q);
                    foreach (var e in _enemies.ToList())
                        if (e.Hp > 0 && Vector2.Distance(e.Center, tp) < q.Splash + e.Radius)
                            DamageEnemy(e, (e == target ? 1f : 0.5f) * volley * Counter.Mult(q.Def.Class, e.Class) / Counter.Mult(q.Def.Class, enemy?.Class ?? e.Class), q, ignoreArmor: true);
                }));
            }
            else if (enemy != null) DamageEnemy(enemy, volley, q);
            else if (target is ACrate c) DamageCrate(c, volley, q);
        }

        void LungeFigures(ASquad q, Vector2 tp)
        {
            // Advance the ranks together so the rear line never collapses onto the front.
            Vector2 step = Vector2.ClampMagnitude((tp - q.Center) * 0.35f, 0.55f);
            for (int i = 0; i < q.Alive; i++) q.FigPos[i] += step;
        }

        IEnumerator Delayed(float t, System.Action a, bool allowAfterVictory = false)
        {
            yield return new WaitForSeconds(t);
            if (!_over || (allowAfterVictory && _boss != null && _boss.Hp <= 0)) a();
        }

        // Bottom pivots. Keep the lead rig in the open with two flanks and a trailing pair.
        static Vector2 RigSlot(int i, int alive)
        {
            if (alive == 1) return new Vector2(0, -0.48f);
            if (alive == 2) return i == 0 ? new Vector2(-0.4f, -0.31f) : new Vector2(0.48f, -0.65f);
            if (i == 0) return new Vector2(0, alive == 3 ? -0.22f : 0f);
            if (i <= 2) return new Vector2(i == 1 ? -0.86f : 0.86f, alive == 3 ? -0.69f : -0.42f);
            return new Vector2(alive == 4 ? 0f : i == 3 ? -0.43f : 0.43f, -1.13f);
        }

        static Vector2 InfantrySlot(int i, int alive, int columns, bool melee)
        {
            int row = i / columns, lastRow = (alive - 1) / columns;
            int count = Mathf.Min(columns, alive - row * columns);
            float x = (i % columns - (count - 1) * 0.5f) * (melee ? 0.56f : 0.47f);
            float y = (lastRow * 0.5f - row) * 0.46f - 0.27f;
            if (melee) y -= Mathf.Abs(x) * 0.22f;
            return new Vector2(x + (lastRow == 0 ? 0f : row % 2 == 0 ? -0.085f : 0.085f), y);
        }

        void UpdateSquadVisuals(float dt)
        {
            float halfWidth = GameBoot.I.Cam.orthographicSize * GameBoot.I.Cam.aspect;
            foreach (var q in _squads)
            {
                int alive = q.Alive;
                if (q.Focus != null && !TargetAlive(q.Focus)) q.Focus = null;
                object face = q.Focus ?? (object)PickTargetSafe(q);
                Vector2 faceAt = (face != null && TargetAlive(face)) ? TargetPos(face) : q.Center + Vector2.up;
                bool rig = q.Setup.UnitId == "rig", melee = q.Setup.UnitId == "brawler";
                int columns = Mathf.CeilToInt(Mathf.Sqrt(q.MaxFigures));
                float follow = 1f - Mathf.Exp(-dt * (rig ? 16f : 13f));
                // Keep the art on the phone at the arena edge. The ring stays at the true hit position.
                float margin = rig ? (alive >= 3 ? 1.30f : alive == 2 ? 0.94f : 0.54f)
                    : (Mathf.Min(columns, alive) - 1) * (melee ? 0.28f : 0.235f) + (melee ? 0.46f : 0.33f);
                float limit = Mathf.Max(0f, halfWidth - margin);
                var origin = new Vector2(Mathf.Clamp(q.Pos.x, -limit, limit), q.Pos.y);
                int minOrder = int.MaxValue;
                for (int i = 0; i < q.Figs.Count; i++)
                {
                    var sr = q.Figs[i];
                    bool on = i < alive;
                    if (sr.gameObject.activeSelf != on)
                    {
                        if (!on)
                        {
                            Fx.I.Blood(q.FigPos[i] + Vector2.up * 0.5f, 8, new Color(0.55f, 0.04f, 0.03f));
                            Fx.I.Decal(q.FigPos[i], new Color(0.35f, 0.02f, 0.02f, 0.6f), 0.7f);
                        }
                        else q.FigPos[i] = q.Pos + Random.insideUnitCircle * 0.5f;
                        sr.gameObject.SetActive(on);
                    }
                    if (!on) continue;
                    var target = origin + (rig ? RigSlot(i, alive) : InfantrySlot(i, alive, columns, melee));
                    q.FigPos[i] = Vector2.Lerp(q.FigPos[i], target, follow);
                    Vector2 travel = target - q.FigPos[i];
                    float bob = !rig && travel.sqrMagnitude > 0.0064f ? Mathf.Abs(Mathf.Sin(Time.time * 11f + i)) * 0.08f : 0;
                    sr.transform.position = new Vector3(q.FigPos[i].x, q.FigPos[i].y + bob, 0);
                    sr.sortingOrder = Mathf.RoundToInt(-q.FigPos[i].y * 100);
                    if (sr.sortingOrder < minOrder) minOrder = sr.sortingOrder;
                    if (rig) sr.transform.localRotation = Quaternion.Euler(0, 0, -Mathf.Clamp(travel.x * 36f, -10f, 10f));
                    else sr.flipX = melee == (faceAt.x < q.FigPos[i].x);
                    var lift = q.FigLifts[i];
                    lift.sortingOrder = sr.sortingOrder + 1;
                    lift.flipX = sr.flipX;
                    sr.color = _shieldT > 0 ? new Color(0.7f, 0.85f, 1f) : _warcryT > 0 ? new Color(1f, 0.85f, 0.7f) : Color.white;
                }
                bool sel = q == _selected && !q.Dead;
                q.Ring.gameObject.SetActive(!q.Dead);
                q.Ring.transform.position = q.Pos;
                bool danger = !q.Dead && Threatened(q, q.Pos);
                bool hit = _time < q.HitUntil;
                bool clear = _time < q.ClearUntil;
                var rc = Art.ClassColor(q.Def.Class);
                // Thin, dimmed footprint ring under the troops: identifies the squad without washing it out.
                q.Ring.transform.localScale = Vector3.one * (q.Footprint * 1.9f / RingEdge);
                q.Ring.color = danger || hit ? new Color(Danger.r * 0.9f, Danger.g, Danger.b, 0.78f)
                    : clear || sel ? new Color(Clear.r, Clear.g * 0.82f, Clear.b * 0.82f, 0.62f)
                    : new Color(rc.r * 0.85f, rc.g * 0.85f, rc.b * 0.85f, 0.4f);
                q.Back.gameObject.SetActive(!q.Dead);
                if (!q.Dead)
                {
                    float bw = q.Radius * (rig ? 2.5f : 2.3f);
                    q.Back.transform.position = origin + new Vector2(0f, rig ? -0.05f : 0.12f);
                    q.Back.transform.localScale = new Vector3(bw, bw * 0.62f, 1f);
                }
                q.Badge.gameObject.SetActive(!q.Dead);
                float edge = Mathf.Max(0f, halfWidth - 1.55f);
                var label = new Vector2(Mathf.Clamp(q.Pos.x, -edge, edge), q.Pos.y - q.Footprint - 0.47f);
                bool above = label.y < -7.85f || (label.x > 1.65f && label.y < -5.8f);
                // A squad crossing in front of the rear rank must not put its badge on their heads.
                foreach (var other in _squads)
                {
                    if (above) break;
                    if (other.Dead || other.Pos.y >= q.Pos.y) continue;
                    if (Mathf.Abs(label.x - other.Pos.x) < 1.34f + other.Footprint &&
                        label.y - 0.35f < other.Pos.y + other.Footprint + 0.65f) above = true;
                }
                if (above) label.y = q.Pos.y + q.Footprint + (rig ? 0.59f : 1.18f);
                foreach (var other in _squads)
                {
                    if (other == q) break;
                    if (other.Dead) continue;
                    Vector2 d = label - (Vector2)other.Badge.position;
                    if (Mathf.Abs(d.x) < 2.74f && Mathf.Abs(d.y) < 0.75f)
                        label.y = other.Badge.position.y + (!above && d.y < 0f && other.Badge.position.y > -7f ? -0.78f : 0.78f);
                }
                q.Badge.position = label;
                q.Plate.color = hit ? Danger : danger ? new Color(0.64f, 0.055f, 0.025f) :
                    clear || sel ? new Color(0.025f, 0.26f, 0.26f) : new Color(0.03f, 0.04f, 0.07f, 0.94f);
                int displayKey = alive + (danger ? 100 : 0);
                if (displayKey != q.LastShownAlive)
                {
                    q.LastShownAlive = displayKey;
                    q.Count.text = (danger ? "! " : "") + q.CallSign + "  " + alive;
                }
                q.Count.color = danger || sel || hit ? Color.white : rc;
                // Rims all sit one step behind the rearmost figure: they show only on the formation's outer silhouette
                // and in the gaps between soldiers, never as a flat wash over a neighbour's body.
                Color rimC = hit ? new Color(0.88f, 0.5f, 0.42f, 1f)
                    : danger ? RimRgb(Danger, 0.55f + 0.3f * Mathf.Abs(Mathf.Sin(Time.time * 9f)))
                    : clear || sel ? RimRgb(Clear, 0.8f)
                    : RimRgb(rc, 0.78f);
                for (int i = 0; i < alive && i < q.FigRims.Count; i++)
                {
                    var rim = q.FigRims[i];
                    if (rim == null) continue;
                    rim.sortingOrder = minOrder - 1;
                    rim.flipX = q.Figs[i].flipX;
                    rim.color = rimC;
                }
                float frac = Mathf.Clamp01(q.Hp / q.MaxHp);
                q.Bar.transform.localScale = new Vector3(1.8f * frac / Art.White.bounds.size.x, 0.08f / Art.White.bounds.size.y, 1);
                q.Bar.transform.localPosition = new Vector3(-0.9f + 0.9f * frac, -0.22f, 0);
                if (_shieldT > 0 && !q.Dead && Random.value < dt * 3f) GroundRing(q.Pos, new Color(0.4f, 0.7f, 1f), q.Radius * 1.6f, q.Radius * 2.1f, 0.4f);
            }
        }

        object PickTargetSafe(ASquad q) => q.Dead || _over ? null : PickTarget(q);

        void ReturnEnemy(AEnemy e)
        {
            if (e == null || e.T == null || e.Boss) return;
            e.ResetForPool();
            if (_enemyPool.Count < 40) _enemyPool.Push(e);
            else Destroy(e.T.gameObject);
        }

        void TickDyingEnemies(float dt)
        {
            for (int i = _dyingEnemies.Count - 1; i >= 0; i--)
            {
                var e = _dyingEnemies[i];
                if (e.T == null) { _dyingEnemies.RemoveAt(i); continue; }
                e.DeathT += dt;
                e.T.rotation = Quaternion.Euler(0, 0, e.DeathDir * 80f * Mathf.Clamp01(e.DeathT / 0.4f));
                if (e.Sr != null) { var c = e.Sr.color; c.a = 1f - Mathf.Clamp01((e.DeathT - 0.3f) / 0.4f); e.Sr.color = c; }
                if (e.DeathT > 0.8f)
                {
                    _dyingEnemies.RemoveAt(i);
                    if (e.Boss) { if (e.Sr != null) e.Sr.enabled = false; }
                    else ReturnEnemy(e);
                }
            }
        }

        // ---------------------------------------------------------------- enemies
        AEnemy SpawnAdd(string kind, Vector2 pos)
        {
            AEnemy z;
            if (_enemyPool.Count > 0)
            {
                z = _enemyPool.Pop();
                z.Sr.enabled = true;
                if (z.Shadow != null) z.Shadow.enabled = true;
                z.T.rotation = Quaternion.identity;
            }
            else
            {
                var go = new GameObject(kind); go.transform.SetParent(_world, false);
                z = new AEnemy { T = go.transform };
                z.Sr = go.AddComponent<SpriteRenderer>(); z.Sr.sharedMaterial = Art.Lit;
                var sh = new GameObject("sh").AddComponent<SpriteRenderer>(); sh.transform.SetParent(go.transform, false);
                sh.sprite = Art.Shadow; sh.sharedMaterial = Art.Unlit; sh.color = new Color(0, 0, 0, 0.5f); sh.sortingOrder = -28000;
                z.Shadow = sh;
            }
            z.Kind = kind; z.Class = Db.Units[kind].Class; z.Phase = Random.value * 10;
            z.Boss = false; z.Leaping = false; z.Untargetable = false; z.Dying = false; z.Flash = 0f; z.DeathT = 0f;
            z.Sr.sprite = Art.ZombieSprite(kind, out z.BaseTint); z.Sr.color = z.BaseTint; z.Sr.flipX = false;
            float hp;
            switch (kind)
            {
                case "runner": z.Height = 1.3f; z.Radius = 0.34f; hp = 20; z.Speed = Random.Range(2.4f, 3.0f); z.Dmg = 10; break;
                case "bloater": z.Height = 1.85f; z.Radius = 0.55f; hp = 56; z.Speed = 0.9f; z.Dmg = 14; break;
                case "shielder": z.Height = 1.85f; z.Radius = 0.55f; hp = 110; z.Speed = 0.9f; z.Dmg = 16; break;
                case "howler": z.Height = 1.55f; z.Radius = 0.42f; hp = 52; z.Speed = 0.85f; z.Dmg = 10; break;
                case "stalker": z.Height = 1.48f; z.Radius = 0.40f; hp = 48; z.Speed = 1.8f; z.Dmg = 18; break;
                case "spitter": z.Height = 1.4f; z.Radius = 0.38f; hp = 24; z.Speed = 1.0f; z.Dmg = 14; break;
                case "brute": z.Height = 2.1f; z.Radius = 0.7f; hp = 180; z.Speed = 0.8f; z.Dmg = 30; break;
                default: z.Height = 1.4f; z.Radius = 0.38f; hp = 32; z.Speed = Random.Range(1.2f, 1.7f); z.Dmg = 9; break;
            }
            z.T.localScale = Vector3.one * (z.Height / z.Sr.sprite.bounds.size.y);
            float sw = z.Sr.sprite.bounds.size.x * 0.7f; z.Shadow.transform.localScale = new Vector3(sw, sw * 0.3f, 1);
            z.MaxHp = z.Hp = hp * _hpMult;
            z.Dmg *= 0.7f * Mathf.Pow(_hpMult, 0.85f);
            z.AtkT = kind == "howler" ? 4.2f : Random.Range(0.5f, 1.5f);
            z.T.position = pos;
            _enemies.Add(z);
            return z;
        }

        void Spawning(float dt)
        {
            _spawnT -= dt;
            if (_spawnT > 0) return;
            _spawnT = Mathf.Lerp(9.5f, 6.5f, 1 - _boss.Hp / _boss.MaxHp);
            int n = 2 + _level.Level / 5;
            for (int i = 0; i < n; i++)
            {
                float side = i % 2 == 0 ? -1 : 1;
                float r = Random.value;
                string kind = "shambler";
                if (_level.Level >= 15 && r < 0.14f) kind = "stalker";
                else if (_level.Level >= 15 && r < 0.25f) kind = "howler";
                else if (_level.Level >= 10 && r < 0.38f) kind = "shielder";
                else if (r < 0.50f) kind = "bloater";
                else if (r < 0.68f) kind = "spitter";
                else if (r < 0.84f) kind = "runner";
                else if (_level.Level >= 10) kind = "brute";
                SpawnAdd(kind, new Vector2(side * Random.Range(3.5f, 4.8f), Random.Range(2.5f, 6.5f)));
            }
        }

        void UpdateEnemies(float dt)
        {
            for (int i = _enemies.Count - 1; i >= 0; i--)
            {
                var e = _enemies[i];
                if (e.Hp <= 0 || e.T == null) { _enemies.RemoveAt(i); continue; }
                if (e.Boss || e.Leaping) continue;
                if (_empStunT > 0) continue;
                var target = NearestLiveSquad(e.Center);
                if (target == null) continue;
                float d = Vector2.Distance(target.Center, e.Pos);
                if (e.Kind == "howler")
                {
                    if (d > 7.5f) e.Pos = Vector2.MoveTowards(e.Pos, target.Pos, e.Speed * dt);
                    e.AtkT -= dt;
                    if (e.AtkT <= 0)
                    {
                        e.AtkT = 4.5f;
                        Fx.I.Ring(e.Center, new Color(0.85f, 0.4f, 1f), 0.4f, 3f, 0.4f);
                        SpawnAdd("shambler", e.Pos + new Vector2(-0.7f, -0.4f));
                        SpawnAdd("shambler", e.Pos + new Vector2(0.7f, -0.4f));
                    }
                    continue;
                }
                if (e.Kind == "stalker" && d < 6.5f && d > 2.2f && e.AtkT <= 0)
                {
                    e.AtkT = 4.0f;
                    StartCoroutine(ArenaStalkerPounce(e, target.Pos));
                    continue;
                }
                float reach = e.Kind == "spitter" ? 6f : target.Radius + e.Radius + 0.2f;
                if (d > reach) e.Pos = Vector2.MoveTowards(e.Pos, target.Pos, e.Speed * dt);
                else
                {
                    e.AtkT -= dt;
                    if (e.AtkT <= 0)
                    {
                        e.AtkT = e.Kind == "spitter" ? 2.4f : 1.1f;
                        if (e.Kind == "spitter")
                        {
                            var at = target.Pos; var from = e.Center + Vector2.up * 0.4f;
                            float dur = Fx.I.Lob(from, at, Art.Acid, 0.8f);
                            Sfx.I.Play("spit", 0.35f, 0.2f, 0.1f);
                            StartCoroutine(AcidHit(at, dur, 1.2f, 0f, e.Dmg));
                        }
                        else
                        {
                            HurtSquad(target, e.Dmg, e.Center);
                            Sfx.I.Play("hit", 0.35f, 0.2f, 0.05f);
                        }
                    }
                }
            }
        }

        IEnumerator ArenaStalkerPounce(AEnemy e, Vector2 at)
        {
            e.Leaping = true;
            yield return Telegraph(at, 1.2f, 1.07f, Danger, "POUNCE", e);
            if (!_over && e.Hp > 0 && e.T != null) AreaHit(at, 1.2f, 0f, e.Dmg * 1.4f, Art.Red);
            e.Leaping = false;
        }

        void UpdateEnemyVisuals(float dt)
        {
            foreach (var e in _enemies)
            {
                if (e.T == null || e.Hp <= 0) continue;
                bool recovering = e.Flash > 0f;
                e.Flash = Mathf.Max(0f, e.Flash - dt * 5f);
                e.Sr.color = Color.Lerp(e.BaseTint, new Color(1f, 0.4f, 0.4f), e.Flash * e.Flash);
                e.Sr.sortingOrder = Mathf.RoundToInt(-e.Pos.y * 100);
                if (recovering)
                {
                    e.T.localRotation = Quaternion.RotateTowards(e.T.localRotation, Quaternion.identity, dt * (e.Boss ? 22f : 80f));
                }
                if (e.Boss || recovering)
                {
                    // Squash on impact and spring back around the feet. Never move the target or its hazard.
                    float recoil = e.Flash * (2f * e.Flash - 1f) * (e.Boss ? 0.065f : 0.18f);
                    float breath = e.Boss ? Mathf.Sin(_time * 3.3f) * 0.014f : 0f;
                    float windup = e.Boss ? _windup : 0f;
                    float size = e.Height / e.Sr.sprite.bounds.size.y;
                    e.T.localScale = new Vector3(size * (1f - breath - windup * 0.08f + recoil * 0.6f),
                        size * (1f + breath + windup * 0.12f - recoil), 1);
                }
                if (e.Boss) e.Sr.color = Color.Lerp(e.Sr.color, new Color(1f, 0.55f, 0.38f), _windup * 0.65f);
                else
                {
                    var t = NearestLiveSquad(e.Center);
                    if (t != null) e.Sr.flipX = t.Pos.x > e.Pos.x;
                }
            }
        }

        /// <summary>Bombers wipe every add, then walk a bomb line across the boss: heavy damage and a stun.</summary>
        IEnumerator AirstrikeRoutine()
        {
            if (_over) yield break;
            _striking = true;
            Sfx.I.Play("ult", 1f, 0);
            StartCoroutine(Banner("AIRSTRIKE", Art.Orange, 1.1f));
            var jet = new Color(1f, 0.95f, 0.8f);
            Fx.I.Tracer(_boss.Pos + new Vector2(-1.5f, -14), _boss.Pos + new Vector2(-1.5f, 10), jet, 70f);
            Fx.I.Tracer(_boss.Pos + new Vector2(1.5f, -14), _boss.Pos + new Vector2(1.5f, 10), jet, 70f);
            yield return new WaitForSeconds(0.25f);
            if (_over) { _striking = false; yield break; }
            var hot = new Color(1f, 0.5f, 0.2f);
            foreach (var e in _enemies.Where(x => !x.Boss && x.Hp > 0).ToList())
            {
                if (_over) break;
                if (e.T == null || e.Hp <= 0) continue;
                Fx.I.Explosion(e.Center, 0.8f, hot);
                DamageEnemy(e, e.MaxHp * 4f + 50f, null, ignoreArmor: true);
                Sfx.I.Play("boom", 0.45f, 0.15f);
                yield return new WaitForSeconds(0.04f);
            }
            if (!_over)
                foreach (var c in _crates.Where(c => c.Landed && c.Hp > 0).ToList()) DamageCrate(c, c.Hp + 1, null);
            for (int i = 0; i < 6 && !_over && _boss != null && _boss.T != null && _boss.Hp > 0; i++)
            {
                var p = _boss.Center + new Vector2(Random.Range(-1.6f, 1.6f), -1.5f + i * 0.6f);
                Fx.I.Explosion(p, 1.2f, hot);
                DamageEnemy(_boss, _boss.MaxHp * 0.055f, null);
                Sfx.I.Play("boom", 0.7f, 0.15f);
                CameraRig.I.Shake(0.25f);
                _flash.color = new Color(1, 0.8f, 0.6f, 0.2f);
                yield return new WaitForSeconds(0.09f);
            }
            if (!_over && _boss != null && _boss.T != null && _boss.Hp > 0)
            {
                _bossAtkT = Mathf.Max(_bossAtkT, 0) + 4.5f; // stunned: next attack is delayed
                Fx.I.Number(_boss.Center + Vector2.up * 2.5f, "STUNNED", new Color(1f, 0.9f, 0.4f), 1.4f);
            }
            _striking = false;
        }

        float _pendingBossDamage, _nextDamageLabel;
        bool _pendingCrit, _labelRight;

        // Combine simultaneous squad hits without changing damage or credit.
        void FlushBossDamage()
        {
            if (_pendingBossDamage <= 0 || _boss == null || !_boss.T) return;
            if (_boss.Hp > 0 && _time < _nextDamageLabel) return;
            _nextDamageLabel = _time + 0.46f;
            _labelRight = !_labelRight;
            var at = _boss.Center + new Vector2(_labelRight ? 1.45f : -1.45f, -0.55f);
            string amount = UI.Num(_pendingBossDamage);
            Fx.I.Number(at, _pendingCrit ? "CRIT " + amount : amount,
                _pendingCrit ? new Color(1f, 0.92f, 0.25f) : Color.white, _pendingCrit ? 0.94f : 0.85f);
            _pendingBossDamage = 0;
            _pendingCrit = false;
        }

        void DamageEnemy(AEnemy e, float dmg, ASquad by, bool ignoreArmor = false)
        {
            if (e.Hp <= 0 || e.T == null) return;
            if (e.Kind == "shielder" && !ignoreArmor)
            {
                dmg *= 0.4f;
                Fx.I.Sparks(e.Center, 2, new Color(0.6f, 0.85f, 1f));
            }
            float critChance = _armory.CritChance + (by != null ? by.LethBonus : 0f);
            bool crit = by != null && critChance > 0f && Random.value < critChance;
            if (crit)
            {
                dmg *= 2f;
                Fx.I.Sparks(e.Center, 5, new Color(1f, 0.92f, 0.3f));
            }
            float dealt = Mathf.Min(e.Hp, dmg);
            e.Hp -= dmg; e.Flash = 1;
            if (e.Boss) { _bossPunch = Mathf.Min(0.06f, _bossPunch + 0.012f); _bossHitFlash = 1f; }
            if (by != null) by.Dealt += dealt;
            if (e.Boss)
            {
                _pendingBossDamage += dealt;
                _pendingCrit |= crit;
            }
            else if (crit) Fx.I.Number(e.Center + Random.insideUnitCircle * 0.5f, $"CRIT {UI.Num(dmg)}", new Color(1f, 0.92f, 0.25f), 0.95f);
            else if (dmg > e.MaxHp * 0.25f) Fx.I.Number(e.Center + Random.insideUnitCircle * 0.6f, UI.Num(dmg), new Color(1f, 0.85f, 0.5f), 0.8f);
            float side = by == null ? 0f : Mathf.Clamp(by.Center.x - e.Pos.x, -1f, 1f);
            if (e.Hp > 0)
            {
                e.T.localRotation = Quaternion.Euler(0, 0, side * (e.Boss ? 3.5f : 13f));
                return;
            }
            e.Hp = 0;
            ClearFocus(e);
            if (by != null) by.Kills++;
            float mult = _combo != null ? _combo.Kill() : 1f;
            _ultBar?.AddEnergy((e.Kind == "brute" ? 8 : 3) * mult);
            if (!_striking && _strike != null) _strike.AddKill((e.Kind == "brute" ? 8f : 3.5f) * mult);
            if (!e.Boss) _killsByKind[e.Kind] = (_killsByKind.TryGetValue(e.Kind, out int kc) ? kc : 0) + 1;
            Vector2 pos = e.Pos, center = e.Center;
            Fx.I.Blood(center, e.Boss ? 40 : 10, new Color(0.35f, 0.45f, 0.15f));
            Fx.I.Decal(pos, new Color(0.2f, 0.28f, 0.08f, 0.6f), e.Boss ? 3f : 0.8f);
            if (e.Kind == "bloater")
            {
                Fx.I.Explosion(center, 1.3f, Art.Acid);
                Sfx.I.Play("boom", 0.55f, 0.2f, 0.06f);
                foreach (var other in _enemies.ToList())
                    if (other != e && other.Hp > 0 && other.T != null && !other.Boss && Vector2.Distance(other.Pos, pos) < 2.5f + other.Radius)
                        DamageEnemy(other, e.MaxHp * 1.3f, by, ignoreArmor: true);
                AreaHit(pos, 1.9f, 0f, e.Dmg * 1.4f, Art.Acid);
            }
            if (e.Boss)
            {
                Fx.I.Explosion(center, 3f, new Color(1f, 0.5f, 0.2f));
                CameraRig.I.Shake(1f);
                CameraRig.I.HitStop(0.06f);
                Sfx.I.Play("boom", 1f, 0);
            }
            e.Dying = true; e.DeathT = 0f; e.DeathDir = Random.value < 0.5f ? -1f : 1f;
            // Still consume the original random draw for head-on falls and deterministic replays.
            if (Mathf.Abs(side) > 0.25f) e.DeathDir = Mathf.Sign(side);
            if (e.Shadow != null) e.Shadow.enabled = false;
            _dyingEnemies.Add(e);
        }

        void HurtSquad(ASquad q, float dmg, Vector2 from)
        {
            if (q.Dead) return;
            if (_shieldT > 0) { GroundRing(q.Pos, new Color(0.4f, 0.7f, 1f), 0.4f, q.Radius * 2f, 0.3f); return; }
            dmg *= 1 - Mathf.Min(0.75f, q.Armor + _armorAdd);
            q.Hp -= dmg;
            q.HitUntil = _time + 0.16f;
            Fx.I.Sparks(Vector2.Lerp(q.Center, from, 0.3f), 3, new Color(1f, 0.4f, 0.3f));
            if (q.Dead)
            {
                Fx.I.Number(q.Center + Vector2.up, $"{q.CallSign} DOWN", Art.Red, 1.3f);
                if (_selected == q) _selected = _squads.FirstOrDefault(s => !s.Dead);
            }
        }

        /// <summary>Area hit: fraction of max HP (boss attacks, so dodging matters at every level) plus flat damage.</summary>
        void AreaHit(Vector2 at, float radius, float maxHpFrac, float flat, Color c)
        {
            // Phone readability: a dimmer, tighter flash plus a crisp edge ring, so the hit squad
            // stays visible through the burst instead of vanishing under a full-strength glow.
            // Both sit on the ground under the troops, below the bloom threshold, so silhouettes and labels stay clean.
            GroundGlow(at, c, radius * 1.4f, 0.3f);
            GroundRing(at, Color.Lerp(c, Color.white, 0.2f), radius * 0.9f, radius * 1.9f, 0.3f);
            Fx.I.Decal(at, new Color(c.r * 0.4f, c.g * 0.4f, c.b * 0.4f, 0.5f), radius);
            foreach (var q in _squads)
                if (!q.Dead && Overlaps(q, q.Pos, at, radius))
                    HurtSquad(q, q.MaxHp * maxHpFrac + flat, at);
        }

        // ---------------------------------------------------------------- boss
        void BossBrain(float dt)
        {
            var b = _boss;
            if (b.Hp <= 0) return;
            if (_empStunT > 0) return;
            // Melee anything that walks up to it.
            b.AtkT -= dt;
            if (b.AtkT <= 0 && !_bossBusy && !b.Untargetable)
            {
                b.AtkT = 1.4f;
                foreach (var q in _squads)
                    if (!q.Dead && Vector2.Distance(q.Center, b.Pos) < b.Radius + q.Radius + 0.8f)
                    {
                        HurtSquad(q, q.MaxHp * b.Dmg, b.Center);
                        GroundRing(q.Pos, Art.Red, 0.4f, 2f, 0.3f);
                        CameraRig.I.Shake(0.2f);
                        Sfx.I.Play("slash", 0.8f, 0.1f);
                    }
            }
            if (!_bossEnraged && b.Hp <= b.MaxHp * 0.5f)
            {
                _bossEnraged = true;
                b.BaseTint = Color.Lerp(b.BaseTint, new Color(1f, 0.45f, 0.4f), 0.45f);
                Sfx.I.Play("growl", 1f, 0);
                CameraRig.I.Shake(0.55f);
                Fx.I.Ring(b.Center, Art.Red, 0.8f, 7.5f, 0.55f);
                Fx.I.Ring(b.Pos, new Color(1f, 0.3f, 0.2f), 1f, 12f, 0.7f);
                Fx.I.Glow(b.Center, new Color(1f, 0.25f, 0.15f), 9f, 0.6f);
                _bossPunch = 0.1f;
                if (_bossTag != null) _bossTag.text = $"ZONE {_level.Level} · BOSS · ENRAGED";
                StartCoroutine(Banner("ENRAGED!", Art.Red, 1.1f));
            }
            if (!_bossBusy) b.Pos = Vector2.MoveTowards(b.Pos, _bossHome, 1.5f * dt);
            _bossAtkT -= dt * (_bossEnraged ? 1.2f : 1f);
            if (_bossAtkT > 0 || _bossBusy) return;
            float enraged = 1 - b.Hp / b.MaxHp;
            _bossAtkT = Mathf.Lerp(4.2f, 2.9f, enraged);
            _bossAttackCount++;
            if (_bossAttackCount % 2 == 1) StartCoroutine(Slam());
            else switch (_bossId)
                {
                    case "boss_matriarch": StartCoroutine(Brood()); break;
                    case "boss_ironhide": StartCoroutine(Charge()); break;
                    case "boss_choir": StartCoroutine(Scream()); break;
                    case "boss_frostjaw": StartCoroutine(FrostBarrage()); break;
                    case "boss_wyrm": StartCoroutine(Burrow()); break;
                    case "boss_helios": StartCoroutine(SolarSweep()); break;
                    case "boss_sovereign": StartCoroutine(SovereignPhase()); break;
                    default: StartCoroutine(Quake()); break;
                }
        }

        bool _bossBusy; int _bossAttackCount;

        ASquad RandomSquad() { var alive = _squads.Where(q => !q.Dead).ToList(); return alive.Count > 0 ? alive[Random.Range(0, alive.Count)] : null; }

        static bool Overlaps(ASquad q, Vector2 pos, Vector2 at, float radius)
        {
            float reach = radius + q.Footprint;
            return (pos - at).sqrMagnitude < reach * reach;
        }

        // A fixed outer edge marks the blast. The inner disk reaches that edge on the damage frame.
        class Warning
        {
            public Vector2 At;
            public float Radius, End, Duration;
            public string Name;
            public SpriteRenderer Rim, Floor, Fill;
            public int AtRisk;
            public Vector2 Direction;
            public float Length;

            public bool Covers(ASquad q, Vector2 pos) => Length > 0f
                ? CoversLane(q, pos, 0f, Length)
                : Overlaps(q, pos, At, Radius);

            // Closest point of a swept rectangle, including the rounded contact at each corner.
            public bool CoversLane(ASquad q, Vector2 pos, float start, float end)
            {
                var delta = pos - At;
                var normal = new Vector2(-Direction.y, Direction.x);
                var along = Mathf.Clamp(Vector2.Dot(delta, Direction), start, end);
                var across = Mathf.Clamp(Vector2.Dot(delta, normal), -Radius, Radius);
                return Overlaps(q, pos, At + Direction * along + normal * across, 0f);
            }
        }

        bool Threatened(ASquad q, Vector2 pos)
        {
            foreach (var w in _warnings) if (w.Covers(q, pos)) return true;
            return false;
        }

        SpriteRenderer Marker(Transform parent, string name, Sprite sprite, int order)
        {
            var sr = new GameObject(name).AddComponent<SpriteRenderer>();
            sr.transform.SetParent(parent, false);
            sr.sprite = sprite; sr.sharedMaterial = Art.Unlit; sr.sortingOrder = order;
            return sr;
        }

        IEnumerator AcidHit(Vector2 at, float duration, float radius, float fraction, float flat)
        {
            yield return Telegraph(at, radius, duration, Art.Acid, "ACID");
            if (!_over) AreaHit(at, radius, fraction, flat, Art.Acid);
        }

        IEnumerator Telegraph(Vector2 at, float radius, float duration, Color c, string name, AEnemy pouncer = null)
        {
            Warning w;
            if (_inactiveWarnings.Count > 0) w = _inactiveWarnings.Pop();
            else
            {
                w = new Warning();
                w.Rim = Marker(_world, "danger", ThinRing(), -25500);
                w.Floor = Marker(w.Rim.transform, "extent", Art.Circle, -25502);
                w.Fill = Marker(w.Rim.transform, "timer", Art.Circle, -25501);
                w.Floor.transform.localScale = Vector3.one * RingEdge;
            }
            w.At = at; w.Radius = radius; w.Name = name; w.Duration = duration; w.End = _time + duration;
            w.Rim.gameObject.SetActive(true);
            w.Rim.transform.position = at;
            w.Rim.transform.localScale = Vector3.one * (radius * 2f / RingEdge);
            // Dim, ground-hugging hazard: the squads standing in it must stay readable at phone scale.
            w.Floor.color = new Color(c.r * 0.5f, c.g * 0.38f, c.b * 0.38f, 0.26f);
            w.Fill.color = new Color(c.r * 0.72f, c.g * 0.72f, c.b * 0.72f, 0.3f);
            w.AtRisk = 0;
            foreach (var q in _squads) if (!q.Dead && w.Covers(q, q.Pos)) w.AtRisk |= 1 << q.Index;
            _warnings.Add(w);
            if (w.AtRisk != 0) Sfx.I.Play("danger", 0.85f, 0f, 0.65f);
            var from = pouncer != null ? pouncer.Pos : at;
            while (!_over && _time < w.End)
            {
                if (pouncer != null)
                {
                    if (pouncer.Hp <= 0 || pouncer.T == null) break;
                    pouncer.Pos = Vector2.Lerp(from, at, 1f - (w.End - _time) / 0.22f);
                }
                float k = Mathf.Clamp01(1f - (w.End - _time) / duration);
                var rim = Color.Lerp(c * 0.72f, Color.Lerp(c, Color.white, 0.3f) * 0.86f, k * k * k);
                rim.a = 0.62f + 0.3f * k;
                w.Rim.color = rim;
                w.Fill.transform.localScale = Vector3.one * (RingEdge * k);
                if (name == "SLAM") _windup = k;
                yield return null;
            }
            if (name == "SLAM") _windup = 0f;
            _warnings.Remove(w);
            w.Rim.gameObject.SetActive(false);
            _inactiveWarnings.Push(w);
            if (_over || (pouncer != null && (pouncer.Hp <= 0 || pouncer.T == null))) yield break;
            if (pouncer != null) pouncer.Pos = at;
            foreach (var q in _squads)
            {
                if (q.Dead || (w.AtRisk & (1 << q.Index)) == 0 || w.Covers(q, q.Pos) || q.ClearUntil > _time) continue;
                q.ClearUntil = _time + 0.65f;
                Sfx.I.Play("evade", 0.7f, 0f, 0.35f);
                Fx.I.Number(q.Center + Vector2.up * 0.75f, "DODGED", Clear, 0.86f);
                GroundRing(q.Pos, Clear, q.Footprint, q.Footprint * 2.5f, 0.28f);
            }
        }

        IEnumerator Slam()
        {
            // First cast pressures the front line, later casts can target anyone.
            var q = _bossAttackCount == 1 ? NearestLiveSquad(_boss.Pos) : RandomSquad();
            if (q == null) yield break;
            var at = q.Pos;
            Sfx.I.Play("growl", 0.6f, 0.2f);
            yield return Telegraph(at, 2f, _bossAttackCount == 1 ? 2.15f : 1.65f, Danger, "SLAM");
            if (_over) yield break;
            Fx.I.Explosion(at, 1.5f, new Color(1f, 0.45f, 0.2f));
            Fx.I.Ring(at, new Color(1f, 0.6f, 0.4f), 0.5f, 4.5f, 0.4f);
            CameraRig.I.Shake(0.5f);
            Sfx.I.Play("boom", 0.9f, 0.1f);
            AreaHit(at, 2.0f, 0.2f, 0, new Color(1f, 0.4f, 0.2f));
        }

        IEnumerator Brood()
        {
            _bossBusy = true;
            Sfx.I.Play("growl", 1f, 0.1f);
            yield return AnnounceCast("THE BROOD AWAKENS", Art.Acid, 0.9f);
            if (_over || _boss == null || _boss.Hp <= 0 || _boss.T == null) { _bossBusy = false; yield break; }
            for (int i = 0; i < 4 + _level.Level / 5; i++)
            {
                if (_over || _boss == null || _boss.Hp <= 0 || _boss.T == null) { _bossBusy = false; yield break; }
                var p = _boss.Pos + new Vector2(Random.Range(-3f, 3f), Random.Range(-1.5f, 0.5f));
                Fx.I.Glow(p, Art.Acid, 1.5f, 0.4f);
                SpawnAdd("shambler", p);
                yield return new WaitForSeconds(0.08f);
            }
            if (_over || _boss == null || _boss.Hp <= 0 || _boss.T == null) { _bossBusy = false; yield break; }
            for (int k = 0; k < 2; k++)
            {
                var q = RandomSquad(); if (q == null) break;
                var at = q.Pos;
                float dur = Fx.I.Lob(_boss.Center + Vector2.up, at, Art.Acid, 1.0f);
                StartCoroutine(AcidHit(at, dur, 1.6f, 0.12f, 0f));
            }
            _bossBusy = false;
        }

        IEnumerator Charge()
        {
            var q = RandomSquad(); if (q == null) yield break;
            _bossBusy = true;
            Vector2 from = _boss.Pos, to = q.Pos;
            var dir = (to - from).normalized;
            to = from + dir * Mathf.Min(13f, Vector2.Distance(from, to) + 2f);
            to = new Vector2(Mathf.Clamp(to.x, -HalfW, HalfW), Mathf.Clamp(to.y, MinY, MaxY + 2));
            // Use the clamped path for both the stripe and the swept collision test.
            const float windup = 1.35f, travel = 0.45f;
            var w = new Warning
            {
                Name = "CHARGE", At = from, Direction = (to - from).normalized,
                Length = Vector2.Distance(from, to), Radius = 1.3f, End = _time + windup, Duration = windup
            };
            if (w.Length <= 0.01f) { _bossBusy = false; yield break; }
            var lane = Marker(_world, "charge", Art.White, -25500);
            lane.transform.position = (from + to) / 2;
            lane.transform.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(w.Direction.y, w.Direction.x) * Mathf.Rad2Deg);
            lane.transform.localScale = new Vector3(w.Length, w.Radius * 2f, 1);
            _warnings.Add(w);
            Sfx.I.Play("danger", 0.85f, 0f, 0.65f);
            Sfx.I.Play("growl", 1f, 0.1f);
            while (!_over && _time < w.End)
            {
                lane.color = new Color(1f, 0.2f, 0.1f, Mathf.Lerp(0.68f, 0.3f, (w.End - _time) / windup));
                yield return null;
            }
            _warnings.Remove(w);
            lane.color = new Color(1f, 0.28f, 0.12f, 0.27f);
            int hit = 0;
            float prev = 0f;
            while (!_over && _boss.Hp > 0 && prev < w.Length)
            {
                float step = Mathf.Clamp01((_time - w.End) / travel) * w.Length;
                _boss.Pos = from + w.Direction * step;
                Fx.I.Glow(_boss.Pos, new Color(1f, 0.5f, 0.3f), 2.5f, 0.2f);
                foreach (var s in _squads)
                {
                    if (s.Dead || (hit & (1 << s.Index)) != 0 || !w.CoversLane(s, s.Pos, prev, step)) continue;
                    hit |= 1 << s.Index;
                    HurtSquad(s, s.MaxHp * 0.24f, _boss.Center);
                    Fx.I.Explosion(s.Center, 0.9f, new Color(1f, 0.5f, 0.2f));
                }
                prev = step;
                yield return null;
            }
            Destroy(lane.gameObject);
            if (_over || _boss.Hp <= 0) { _bossBusy = false; yield break; }
            CameraRig.I.Shake(0.7f);
            Sfx.I.Play("boom", 1f, 0.1f);
            yield return new WaitForSeconds(1.8f); // stunned: free damage window
            _bossBusy = false;
        }

        IEnumerator Scream()
        {
            _bossBusy = true;
            const float r = 5.6f;
            Sfx.I.Play("growl", 1f, 0.3f);
            yield return Telegraph(_boss.Pos, r, 1.8f, new Color(0.7f, 0.3f, 1f), "SCREAM");
            if (_over || _boss == null || _boss.Hp <= 0 || _boss.T == null) { _bossBusy = false; yield break; }
            Fx.I.Ring(_boss.Center, new Color(0.8f, 0.5f, 1f), 1f, r * 2.2f, 0.6f);
            CameraRig.I.Shake(0.4f);
            Sfx.I.Play("ult", 0.9f, 0.3f);
            AreaHit(_boss.Pos, r, 0.15f, 0, new Color(0.7f, 0.3f, 1f));
            _bossBusy = false;
        }

        IEnumerator Quake()
        {
            _bossBusy = true;
            Sfx.I.Play("growl", 1f, 0);
            var spots = _squads.Where(q => !q.Dead).Select(q => q.Pos).ToList();
            while (spots.Count < 5) spots.Add(new Vector2(Random.Range(-HalfW, HalfW), Random.Range(MinY, MaxY)));
            foreach (var at in spots)
            {
                if (_over || _boss == null || _boss.Hp <= 0) break;
                var a = at;
                StartCoroutine(QuakeHit(a));
                yield return new WaitForSeconds(0.25f);
            }
            _bossBusy = false;
        }

        IEnumerator QuakeHit(Vector2 at)
        {
            yield return Telegraph(at, 1.7f, 1.55f, new Color(1f, 0.5f, 0.1f), "QUAKE");
            if (_over) yield break;
            Fx.I.Explosion(at, 1.2f, new Color(0.8f, 0.55f, 0.35f));
            CameraRig.I.Shake(0.3f);
            Sfx.I.Play("boom", 0.7f, 0.2f, 0.05f);
            AreaHit(at, 1.7f, 0.17f, 0, new Color(1f, 0.5f, 0.2f));
        }

        IEnumerator FrostBarrage()
        {
            _bossBusy = true;
            Sfx.I.Play("growl", 1f, 0.2f);
            yield return AnnounceCast("FROST BARRAGE", new Color(0.55f, 0.9f, 1f), 0.8f);
            if (_over || _boss == null || _boss.Hp <= 0 || _boss.T == null) { _bossBusy = false; yield break; }
            for (int i = 0; i < 4; i++)
            {
                if (_over || _boss == null || _boss.Hp <= 0) break;
                var q = RandomSquad();
                Vector2 at = q != null ? q.Pos : new Vector2(Random.Range(-HalfW, HalfW), Random.Range(MinY, MaxY));
                StartCoroutine(FrostRingHit(at));
                yield return new WaitForSeconds(0.35f);
            }
            _bossBusy = false;
        }

        IEnumerator FrostRingHit(Vector2 at)
        {
            var ice = new Color(0.45f, 0.88f, 1f);
            yield return Telegraph(at, 2.2f, 1.35f, ice, "FROST");
            if (_over) yield break;
            Fx.I.Ring(at, ice, 0.5f, 4.6f, 0.45f);
            Fx.I.Explosion(at, 1.1f, ice);
            Sfx.I.Play("boom", 0.65f, 0.25f, 0.05f);
            bool hitAny = false;
            foreach (var q in _squads)
                if (!q.Dead && Overlaps(q, q.Pos, at, 2.2f))
                { hitAny = true; HurtSquad(q, q.MaxHp * 0.16f, at); }
            if (hitAny) _slowT = Mathf.Max(_slowT, 2.5f);
        }

        IEnumerator Burrow()
        {
            var q = RandomSquad(); if (q == null) yield break;
            _bossBusy = true;
            Sfx.I.Play("growl", 1f, -0.1f);
            _boss.Untargetable = true;
            if (_boss.Sr) _boss.Sr.enabled = false;
            if (_boss.Shadow) _boss.Shadow.enabled = false;
            ClearFocus(_boss);
            Fx.I.Explosion(_boss.Pos, 1.5f, new Color(0.55f, 0.45f, 0.35f));
            var targetPos = q.Pos;
            yield return Telegraph(targetPos, 2.4f, 1.2f, new Color(1f, 0.45f, 0.15f), "BURROW");
            if (_boss != null && _boss.T != null)
            {
                _boss.Untargetable = false;
                if (_boss.Sr) _boss.Sr.enabled = true;
                if (_boss.Shadow) _boss.Shadow.enabled = true;
            }
            if (_over || _boss == null || _boss.Hp <= 0 || _boss.T == null) { _bossBusy = false; yield break; }
            _boss.Pos = new Vector2(Mathf.Clamp(targetPos.x, -HalfW, HalfW), Mathf.Clamp(targetPos.y, MinY, MaxY + 1.5f));
            Fx.I.Explosion(_boss.Pos, 2.1f, new Color(0.9f, 0.55f, 0.25f));
            for (int i = 0; i < 12; i++) Fx.I.Debris(_boss.Pos, new Color(0.4f, 0.36f, 0.3f));
            CameraRig.I.Shake(0.75f);
            Sfx.I.Play("boom", 1f, 0f);
            AreaHit(_boss.Pos, 2.4f, 0.23f, 0, new Color(1f, 0.5f, 0.2f));
            yield return new WaitForSeconds(1.5f);
            _bossBusy = false;
        }

        IEnumerator SolarSweep()
        {
            _bossBusy = true;
            Sfx.I.Play("growl", 1f, 0.2f);
            yield return AnnounceCast("SOLAR SWEEP", new Color(1f, 0.72f, 0.2f), 0.75f);
            if (_over || _boss == null || _boss.Hp <= 0 || _boss.T == null) { _bossBusy = false; yield break; }
            var beam = new GameObject("solarBeam").AddComponent<SpriteRenderer>();
            beam.transform.SetParent(_world, false);
            beam.sprite = Art.White; beam.sharedMaterial = Art.AdditiveHot; beam.sortingOrder = 28500;
            float startDeg = -150f, endDeg = -30f;
            if (Random.value < 0.5f) { var tmp = startDeg; startDeg = endDeg; endDeg = tmp; }
            const float beamLen = 14f, beamWidth = 1.5f;
            float t = 0f;
            while (t < 1.0f && !_over && _boss != null && _boss.Hp > 0 && _boss.T != null)
            {
                t += Time.deltaTime;
                float rad = startDeg * Mathf.Deg2Rad;
                Vector2 dir = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
                beam.transform.position = _boss.Center + dir * (beamLen * 0.5f);
                beam.transform.rotation = Quaternion.Euler(0, 0, startDeg);
                beam.transform.localScale = new Vector3(beamLen / Art.White.bounds.size.x, beamWidth / Art.White.bounds.size.y, 1);
                beam.color = new Color(1f, 0.55f, 0.1f, 0.22f + 0.15f * Mathf.Sin(t * 26f));
                yield return null;
            }
            t = 0f;
            float sweepDur = 1.6f;
            var hit = new HashSet<ASquad>();
            Sfx.I.Play("laser", 0.8f, 0.05f);
            while (t < sweepDur && !_over && _boss != null && _boss.Hp > 0 && _boss.T != null)
            {
                t += Time.deltaTime;
                float deg = Mathf.Lerp(startDeg, endDeg, t / sweepDur);
                float rad = deg * Mathf.Deg2Rad;
                Vector2 dir = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
                Vector2 origin = _boss.Center;
                beam.transform.position = origin + dir * (beamLen * 0.5f);
                beam.transform.rotation = Quaternion.Euler(0, 0, deg);
                beam.transform.localScale = new Vector3(beamLen / Art.White.bounds.size.x, beamWidth / Art.White.bounds.size.y, 1);
                beam.color = new Color(1f, 0.82f, 0.3f, 0.95f);
                foreach (var sq in _squads)
                {
                    if (sq.Dead || hit.Contains(sq)) continue;
                    Vector2 rel = sq.Pos - origin;
                    float along = Mathf.Clamp(Vector2.Dot(rel, dir), 0f, beamLen);
                    Vector2 normal = new Vector2(-dir.y, dir.x);
                    float across = Mathf.Clamp(Vector2.Dot(rel, normal), -beamWidth * 0.5f, beamWidth * 0.5f);
                    if (Overlaps(sq, sq.Pos, origin + dir * along + normal * across, 0f))
                    {
                        hit.Add(sq);
                        HurtSquad(sq, sq.MaxHp * 0.20f, origin);
                        Fx.I.Explosion(sq.Center, 0.9f, new Color(1f, 0.75f, 0.2f));
                    }
                }
                yield return null;
            }
            if (beam) Destroy(beam.gameObject);
            _bossBusy = false;
        }

        IEnumerator SovereignPhase()
        {
            int pick = (_bossAttackCount / 2) % 3;
            if (pick == 0) yield return Brood();
            else if (pick == 1) yield return SolarSweep();
            else yield return Quake();
            if (_boss != null && _boss.Hp > 0 && _boss.Hp < _boss.MaxHp * 0.5f)
                _bossAtkT = Mathf.Min(_bossAtkT, 2.2f);
        }

        // ---------------------------------------------------------------- crates
        void UpdateCrates(float dt)
        {
            _crateT -= dt;
            if (_crateT <= 0)
            {
                _crateT = 6.5f;
                StartCoroutine(DropCrate());
            }
            foreach (var c in _crates)
            {
                if (c.T == null) continue;
                c.Flash = Mathf.Max(0, c.Flash - dt * 8);
                c.Sr.color = Color.Lerp(Color.white, new Color(1f, 0.85f, 0.6f), c.Flash);
            }
            _crates.RemoveAll(c => c.T == null);
        }

        IEnumerator DropCrate()
        {
            var keys = Rewards.Keys.ToList();
            string reward = keys[Random.Range(0, keys.Count)];
            var at = new Vector2(Random.Range(-HalfW + 0.6f, HalfW - 0.6f), Random.Range(-5.5f, 1.8f));
            var go = new GameObject("crate"); go.transform.SetParent(_world, false);
            var c = new ACrate { T = go.transform, Reward = reward };
            c.MaxHp = c.Hp = 60 * _hpMult;
            c.Sr = go.AddComponent<SpriteRenderer>(); c.Sr.sharedMaterial = Art.Lit;
            c.Sr.sprite = Art.Get(reward == "weapon" ? "crate_weapon" : "crate_supply");
            go.transform.localScale = Vector3.one * (1.5f / c.Sr.sprite.bounds.size.x);
            c.Sr.sortingOrder = Mathf.RoundToInt(-at.y * 100);
            var ic = new GameObject("icon").AddComponent<SpriteRenderer>(); ic.transform.SetParent(_world, false);
            ic.sprite = Art.Get(Rewards[reward].icon); ic.sortingOrder = 30200;
            ic.transform.localScale = Vector3.one * (1f / ic.sprite.bounds.size.x);
            ic.gameObject.AddComponent<Follow>().Init(go.transform, new Vector3(0, 1.6f, 0), bob: true);
            var glow = new GameObject("glow").AddComponent<SpriteRenderer>(); glow.transform.SetParent(ic.transform, false);
            glow.sprite = Art.Glow; glow.sharedMaterial = Art.Additive; glow.sortingOrder = 30199; glow.color = Rewards[reward].col * 0.6f;
            glow.transform.localScale = Vector3.one * (2.2f / ic.transform.localScale.x);
            ic.transform.SetParent(go.transform, true);
            _crates.Add(c);
            // Fall in with a landing marker.
            var mark = new GameObject("mark").AddComponent<SpriteRenderer>(); mark.transform.SetParent(_world, false);
            mark.sprite = Art.Ring; mark.sharedMaterial = Art.AdditiveHot; mark.sortingOrder = -26500; mark.transform.position = at;
            mark.transform.localScale = new Vector3(1.8f, 1.1f, 1); mark.color = Rewards[reward].col;
            float t = 0;
            while (t < 0.9f && !_over) { t += Time.deltaTime; go.transform.position = Vector2.Lerp(at + new Vector2(0, 12), at, (t / 0.9f) * (t / 0.9f)); yield return null; }
            if (_over)
            {
                if (mark) Destroy(mark.gameObject);
                if (go) Destroy(go);
                yield break;
            }
            go.transform.position = at;
            c.Landed = true;
            Destroy(mark.gameObject);
            Fx.I.Explosion(at, 0.6f, new Color(0.75f, 0.65f, 0.5f));
            _dropHintUntil = _time + 1.8f;
            Fx.I.Ring(at, Rewards[reward].col, 0.55f, 2.8f, 0.4f);
            Sfx.I.Play("boom", 0.4f, 0.1f);
        }

        void DamageCrate(ACrate c, float dmg, ASquad by)
        {
            if (c.Hp <= 0 || !c.Landed) return;
            c.Hp -= dmg; c.Flash = 1;
            if (c.Hp <= 0) OpenCrate(c, by);
        }

        void OpenCrate(ACrate c, ASquad by)
        {
            if (c.T == null) return;
            c.Hp = 0;
            var pos = (Vector2)c.T.position;
            var info = Rewards[c.Reward];
            string txt = info.label;
            switch (c.Reward)
            {
                case "damage": _dmgMult *= 1.25f; break;
                case "rate": _rateMult *= 1.25f; break;
                case "armor": _armorAdd = Mathf.Min(0.45f, _armorAdd + 0.12f); break;
                case "energy": _ultBar?.AddEnergy(50); break;
                case "weapon":
                    var tq = by ?? _squads.Where(q => !q.Dead).OrderByDescending(q => q.Dps).FirstOrDefault();
                    if (tq != null) { tq.Dps *= 1.4f; txt = $"{tq.CallSign} WEAPONS UP"; }
                    break;
                case "reinforce":
                    var rq = by ?? _squads.Where(q => !q.Dead).OrderBy(q => q.Hp / q.MaxHp).FirstOrDefault();
                    if (rq != null) rq.Hp = Mathf.Min(rq.MaxHp, rq.Hp + rq.MaxHp * 0.45f);
                    // Revive a wiped squad if any.
                    var dead = _squads.FirstOrDefault(q => q.Dead);
                    if (dead != null) { dead.Hp = dead.MaxHp * 0.3f; dead.Pos = dead.Dest = new Vector2(0, MinY); txt = $"{dead.CallSign} REDEPLOYED"; }
                    break;
            }
            Fx.I.Explosion(pos + Vector2.up * 0.5f, 0.8f, info.col);
            for (int i = 0; i < 10; i++) Fx.I.Debris(pos + Vector2.up * 0.5f, new Color(0.45f, 0.32f, 0.2f));
            Fx.I.Number(pos + Vector2.up * 1.8f, txt, info.col, 1.2f);
            Sfx.I.Play("ult", 0.5f, 0.1f);
            ClearFocus(c);
            Destroy(c.T.gameObject);
        }

        // ---------------------------------------------------------------- ultimates
        IEnumerator Ult(HeroDef h)
        {
            Sfx.I.Play("ult", 0.9f, 0);
            CameraRig.I.HitStop(0.05f);
            _flash.color = new Color(1, 1, 1, 0.45f);
            var owner = _squads.FirstOrDefault(q => q.Hero == h && !q.Dead) ?? _squads.FirstOrDefault(q => !q.Dead);
            if (owner == null) yield break;
            Fx.I.Number(owner.Center + Vector2.up * 2.5f, h.UltName.ToUpperInvariant(), Art.Orange, 1.5f);
            switch (h.Ult)
            {
                case UltType.Warcry:
                    _warcryT = 7f;
                    foreach (var q in _squads) if (!q.Dead) Fx.I.Ring(q.Center, Art.Orange, 0.5f, 5f, 0.5f);
                    CameraRig.I.Shake(0.25f);
                    break;
                case UltType.Volley:
                    var targets = _enemies.Where(e => e.Hp > 0).OrderByDescending(e => e.Boss).ThenByDescending(e => e.Hp).Take(24).ToList();
                    for (int i = 0; i < 36; i++)
                    {
                        if (_over) yield break;
                        var e = targets.Count > 0 ? targets[i % targets.Count] : null;
                        if (e == null || e.T == null || e.Hp <= 0) continue;
                        var from = owner.Center + Random.insideUnitCircle;
                        var to = e.Center + Random.insideUnitCircle * 0.5f;
                        ThinTracer(from, to, new Color(0.34f, 0.31f, 0.18f), 80f, 0f);
                        Fx.I.Sparks(to, 3, new Color(1, 0.8f, 0.4f));
                        DamageEnemy(e, e.Boss ? e.MaxHp * 0.0028f : e.MaxHp * 0.6f, owner);
                        Sfx.I.Play("shot", 0.4f, 0.2f, 0.02f);
                        yield return new WaitForSeconds(0.03f);
                    }
                    break;
                case UltType.Ram:
                {
                    if (_boss == null || _boss.T == null) yield break;
                    var rig = new GameObject("ram").AddComponent<SpriteRenderer>(); rig.transform.SetParent(_world, false);
                    var spr = Art.Get("troop_rig"); rig.sprite = spr; rig.sharedMaterial = Art.Lit; rig.sortingOrder = 29000;
                    rig.transform.localScale = Vector3.one * (3f / spr.bounds.size.x);
                    Vector2 a = owner.Center, b = _boss.Center;
                    var hit = new HashSet<AEnemy>();
                    float t = 0;
                    while (t < 0.6f && !_over)
                    {
                        t += Time.deltaTime;
                        var p = Vector2.Lerp(a, b, t / 0.6f);
                        rig.transform.position = p; rig.flipX = b.x > a.x;
                        Fx.I.Glow(p, new Color(1f, 0.6f, 0.3f), 2f, 0.2f);
                        for (int ei = _enemies.Count - 1; ei >= 0; ei--)
                        {
                            var e = _enemies[ei];
                            if (e.Hp > 0 && e.T != null && !hit.Contains(e) && Vector2.Distance(e.Center, p) < 1.5f + e.Radius)
                            { hit.Add(e); DamageEnemy(e, e.Boss ? e.MaxHp * 0.08f : e.MaxHp * 3, owner); Fx.I.Explosion(e.Center, 0.8f, new Color(1f, 0.5f, 0.2f)); }
                        }
                        yield return null;
                    }
                    if (!_over)
                    {
                        Fx.I.Explosion(b, 2f, new Color(1f, 0.5f, 0.2f));
                        CameraRig.I.Shake(0.6f);
                        Sfx.I.Play("boom", 1f, 0);
                    }
                    Destroy(rig.gameObject);
                    break;
                }
                case UltType.Triage:
                    foreach (var q in _squads)
                    {
                        if (q.Dead) { q.Hp = q.MaxHp * 0.3f; q.Pos = q.Dest = new Vector2(Random.Range(-2f, 2f), MinY); }
                        else q.Hp = Mathf.Min(q.MaxHp, q.Hp + q.MaxHp * 0.35f);
                        Fx.I.Rising(q.Center, Art.Dot, new Color(0.4f, 1f, 0.5f), 18, q.Radius);
                    }
                    break;
                case UltType.Incendiary:
                    if (_boss == null || _boss.T == null) yield break;
                    _fireFieldT = 6f; _fireFieldPos = _boss.Pos + new Vector2(0, -1f);
                    break;
                case UltType.Bulwark:
                    _shieldT = 5f;
                    break;
                case UltType.EmpStorm:
                {
                    _empStunT = Mathf.Max(_empStunT, 2.5f);
                    _bossAtkT = Mathf.Max(_bossAtkT, 0f) + 2.5f;
                    var cyan = new Color(0.35f, 0.92f, 1f);
                    Fx.I.Ring(owner.Center, cyan, 0.5f, 10f, 0.55f);
                    Sfx.I.Play("arc", 0.9f, 0.05f);
                    CameraRig.I.Shake(0.35f);
                    for (int ei = _enemies.Count - 1; ei >= 0; ei--)
                    {
                        var e = _enemies[ei];
                        if (e.Hp <= 0 || e.T == null || e.Untargetable) continue;
                        Fx.I.LightningArc(owner.Center, e.Center, cyan);
                        DamageEnemy(e, e.Boss ? e.MaxHp * 0.06f : e.MaxHp * 0.9f, owner, ignoreArmor: true);
                    }
                    if (_boss != null && _boss.Hp > 0 && _boss.T != null)
                        Fx.I.Number(_boss.Center + Vector2.up * 2.2f, "EMP STUN!", cyan, 1.4f);
                    break;
                }
                case UltType.TurretDrop:
                    StartCoroutine(ArenaTurretRoutine(owner.Pos + Vector2.up * 1.1f, owner));
                    break;
            }
        }

        IEnumerator ArenaTurretRoutine(Vector2 pos, ASquad owner)
        {
            var go = new GameObject("turret"); go.transform.SetParent(_world, false);
            go.transform.position = pos;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = Art.GetWithFallback("prop_turret", "troop_rig");
            sr.sharedMaterial = Art.Lit; sr.sortingOrder = Mathf.RoundToInt(-pos.y * 100);
            sr.color = new Color(0.85f, 0.95f, 1f);
            go.transform.localScale = Vector3.one * (1.25f / Mathf.Max(0.01f, sr.sprite.bounds.size.x));
            Fx.I.Ring(pos, Art.Teal, 0.4f, 2.4f, 0.35f);
            float t = 0f, fireAcc = 0f;
            float shotDmg = (owner != null ? owner.Dps * Mathf.Max(2, owner.Alive) : 200f) * 0.28f;
            while (t < 10f && !_over)
            {
                t += Time.deltaTime;
                fireAcc += Time.deltaTime;
                if (fireAcc >= 0.18f)
                {
                    fireAcc -= 0.18f;
                    AEnemy best = null; float bd = float.MaxValue;
                    for (int i = 0; i < _enemies.Count; i++)
                    {
                        var e = _enemies[i];
                        if (e.Hp <= 0 || e.T == null || e.Untargetable) continue;
                        float d = Vector2.Distance(e.Center, pos);
                        if (d < bd) { bd = d; best = e; }
                    }
                    if (best != null)
                    {
                        ThinTracer(pos + Vector2.up * 0.5f, best.Center, new Color(0.16f, 0.3f, 0.33f), 65f, 0f);
                        Fx.I.MuzzleFlash(pos + Vector2.up * 0.5f, (best.Center - pos).normalized);
                        DamageEnemy(best, shotDmg, owner, ignoreArmor: false);
                        Sfx.I.Play("mg", 0.25f, 0.15f, 0.08f);
                    }
                }
                yield return null;
            }
            if (go) { Fx.I.Explosion(pos, 0.6f, Art.Teal); Destroy(go); }
        }

        void FireField(float dt)
        {
            for (int i = 0; i < 3; i++) Fx.I.Fire(_fireFieldPos + new Vector2(Random.Range(-3f, 3f), Random.Range(-1.2f, 1.2f)), 0.25f);
            for (int i = _enemies.Count - 1; i >= 0; i--)
            {
                var e = _enemies[i];
                if (e.Hp > 0 && Mathf.Abs(e.Pos.x - _fireFieldPos.x) < 3.4f && Mathf.Abs(e.Pos.y - _fireFieldPos.y) < 1.8f)
                    DamageEnemy(e, (e.Boss ? e.MaxHp * 0.012f : e.MaxHp * 0.8f) * dt, null);
            }
        }

        // ---------------------------------------------------------------- end
        IEnumerator End(bool won)
        {
            _over = true;
            CancelDrag();
            Sfx.I.Play(won ? "win" : "lose", 0.9f, 0);
            yield return Banner(won ? "BOSS SLAIN" : "SQUADS LOST", won ? Art.Orange : Art.Red, 2.2f);
            var r = new BattleResult { Winner = won ? Side.Player : Side.Enemy, Rounds = Mathf.RoundToInt(_time) };
            int id = 0;
            foreach (var q in _squads)
            {
                float survive = Mathf.Clamp01(q.Hp / q.MaxHp);
                int lost = Mathf.RoundToInt(q.Setup.Count * (1 - survive) * (won ? 0.5f : 0.7f));
                int dead = Mathf.RoundToInt(lost * 0.4f);
                r.Squads.Add(new SquadResult
                {
                    SquadId = id++, Side = Side.Player, UnitId = q.Setup.UnitId, Tier = q.Setup.Tier, HeroId = q.Setup.HeroId, Initial = q.Setup.Count,
                    Survivors = q.Setup.Count - lost, Wounded = lost - dead, Dead = dead, Kills = Mathf.RoundToInt(q.Kills), DamageDealt = q.Dealt,
                });
            }
            int hpPct = won ? 0 : Mathf.Clamp(Mathf.CeilToInt(100f * _boss.Hp / _boss.MaxHp), 1, 100);
            r.Squads.Add(new SquadResult { SquadId = id++, Side = Side.Enemy, UnitId = _bossId, Initial = 100, Dead = 100 - hpPct, Survivors = hpPct });
            foreach (var kv in _killsByKind)
                if (kv.Value > 0 && Db.Units.ContainsKey(kv.Key))
                    r.Squads.Add(new SquadResult { SquadId = id++, Side = Side.Enemy, UnitId = kv.Key, Initial = kv.Value, Dead = kv.Value });
            List<string> notes;
            if (won)
            {
                float avgSurv = _squads.Count > 0 ? _squads.Average(q => Mathf.Clamp01(q.Hp / q.MaxHp)) : 0f;
                bool anyWiped = _squads.Any(q => q.Dead);
                var (stars, newBest) = SaveData.Current.RecordZoneWin(_level.Level, Mathf.RoundToInt(_time), _combo?.Best ?? 0, avgSurv, anyWiped);
                notes = SaveData.Current.Apply(r, _level);
                r.Stars = stars;
                notes.Insert(0, (newBest ? "NEW BEST!   " : "") + $"{_bossDef.Name} slain in {Mathf.RoundToInt(_time)}s");
            }
            else
            {
                notes = SaveData.Current.Apply(r, _level);
                notes.Insert(0, $"{_bossDef.Name} survived with {hpPct}% HP");
            }
            if (_combo != null && _combo.Best >= 3) notes.Insert(1, $"Best combo x{_combo.Best}");
            GameBoot.I.ShowReport(r, _level, notes);
        }

        // ================================================================ HUD
        void BuildHud()
        {
            var root = GameBoot.I.UiRoot; var full = GameBoot.I.UiFull;
            var topShade = UI.Img(full, Art.Gradient, new Color(0, 0, 0, 0.75f), "topShade"); topShade.type = Image.Type.Simple; topShade.rectTransform.HStretch(1, 360);
            UI.BottomShade(full, 480, 0.85f);

            // Boss bar
            var topHud = UI.Rect(root, "topHud").Fill();
            UI.SubCanvas(topHud, raycast: false);
            var acc = _bossAccent;
            // Boss-coloured underglow framing the bar (soft, behind the panel).
            var under = UI.Img(topHud, Art.Glow, new Color(acc.r, acc.g, acc.b, 0.32f), "bossUnderglow"); under.type = Image.Type.Simple;
            under.rectTransform.At(0.5f, 1f, 1400, 300, 0, 60);
            var bp = UI.Panel(topHud, new Color(0.12f, 0.02f, 0.02f, 0.92f), out var bpBorder); bp.rectTransform.HStretch(1, 128, -20, 24);
            _bossBorder = bpBorder;
            _lastBorderCol = bpBorder.color = new Color(1f, 0.3f, 0.25f, 0.5f);
            var por = UI.Img(bp.transform, Art.Circle, Color.Lerp(new Color(0.3f, 0.04f, 0.03f), acc, 0.2f), "por"); por.rectTransform.At(0, 0.5f, 100, 100, 12, 0);
            var porRing = UI.Img(por.transform, Art.Ring, new Color(acc.r, acc.g, acc.b, 0.9f), "porRing"); porRing.type = Image.Type.Simple; porRing.rectTransform.Fill(-8, -8, -8, -8);
            var bossPor = UI.Pic(por.transform, Art.BossSprite(_bossId, out var bossPorTint), "boss");
            bossPor.color = bossPorTint; bossPor.rectTransform.Fill(6, 4, 6, 4);
            _bossTag = UI.Label(bp.transform, $"Zone {_level.Level} · Boss", new Color(1f, 0.55f, 0.5f)); _bossTag.rectTransform.At(0, 1, 560, 24, 128, -14);
            var nm = UI.Txt(bp.transform, _bossDef.Name.ToUpperInvariant(), 36, Color.white, TextAlignmentOptions.Left, true); nm.rectTransform.At(0, 1, 560, 42, 128, -36); nm.characterSpacing = 4;
            nm.outlineWidth = 0.15f; nm.outlineColor = new Color32(0, 0, 0, 200);
            _bossHpTxt = UI.Txt(bp.transform, "", 26, new Color(0.95f, 0.9f, 0.88f), TextAlignmentOptions.Right, true); _bossHpTxt.rectTransform.At(1, 1, 300, 32, -20, -40);
            var bbg = UI.Img(bp.transform, Art.Rounded, new Color(0, 0, 0, 0.8f), "bbg"); bbg.rectTransform.At(0, 0, 0, 28, 128, 14);
            bbg.rectTransform.anchorMax = new Vector2(1, 0); bbg.rectTransform.sizeDelta = new Vector2(-148, 28); bbg.rectTransform.pivot = new Vector2(0, 0);
            _bossBarLag = UI.Img(bbg.transform, Art.White, new Color(1f, 0.85f, 0.6f), "lag"); _bossBarLag.type = Image.Type.Filled; _bossBarLag.fillMethod = Image.FillMethod.Horizontal; _bossBarLag.rectTransform.Fill(2, 2, 2, 2);
            _bossBar = UI.Img(bbg.transform, Art.White, UI.Bad, "bar"); _bossBar.type = Image.Type.Filled; _bossBar.fillMethod = Image.FillMethod.Horizontal; _bossBar.rectTransform.Fill(2, 2, 2, 2);
            var gloss = UI.Img(bbg.transform, Art.Gradient, new Color(1, 1, 1, 0.22f), "gloss"); gloss.type = Image.Type.Simple; gloss.rectTransform.Fill(2, 14, 2, 2);
            // 10% segment ticks, with a taller gold marker at the 50% enrage threshold.
            for (int i = 1; i < 10; i++)
            {
                bool half = i == 5;
                var tk = UI.Img(bbg.transform, Art.White, half ? new Color(1f, 0.82f, 0.3f) : new Color(0, 0, 0, 0.5f), half ? "enrageMark" : "tick");
                tk.type = Image.Type.Simple;
                var tr = tk.rectTransform;
                tr.anchorMin = new Vector2(i / 10f, 0); tr.anchorMax = new Vector2(i / 10f, 1); tr.pivot = new Vector2(0.5f, 0.5f);
                tr.sizeDelta = half ? new Vector2(5, 12) : new Vector2(3, -4); tr.anchoredPosition = Vector2.zero;
            }

            _buffTxt = UI.Txt(topHud, "", 22, new Color(1f, 0.8f, 0.55f), TextAlignmentOptions.Left, true); _buffTxt.rectTransform.At(0, 1, 700, 30, 32, -152);

            _pause = new CombatPauseOverlay(root, -150, () => _over, () => { if (!_over) foreach (var q in _squads) q.Hp = 0; });

            // Hero cards
            var heroes = _squads.Where(q => q.Hero != null).Select(q => q.Hero).ToList();
            _ultBar = new HeroUltBar(root, heroes, 25f, h => StartCoroutine(Ult(h)));

            float strikeCd = Mathf.Max(12f, 28f - _armory.AirstrikeCooldownReduction);
            _strike = new AirstrikeButton(root, 100, strikeCd, () => StartCoroutine(AirstrikeRoutine())); // boss fights open with one ready
            _combo = new ComboCounter(root, 3.2f); // adds trickle in, so the arena chain window is looser

            _instruction = UI.Panel(topHud, new Color(0.025f, 0.055f, 0.08f, 0.94f));
            _instruction.rectTransform.At(0.5f, 1f, 724, 68, 0, -157);
            _instructionText = UI.Txt(_instruction.transform, "", 29, Color.white, TextAlignmentOptions.Center, true);
            _instructionText.rectTransform.Fill(10, 8, 10, 2);
            _instructionText.textWrappingMode = TextWrappingModes.NoWrap;
            _instructionText.enableAutoSizing = true;
            _instructionText.fontSizeMin = 19;
            _instructionText.fontSizeMax = 29;
            _timer = UI.Img(_instruction.transform, Art.White, Danger, "impactTimer");
            _timer.rectTransform.HStretch(0, 6, 3, 18);
            _timer.type = Image.Type.Filled; _timer.fillMethod = Image.FillMethod.Horizontal;
            _instruction.gameObject.SetActive(false);

            _flash = UI.Img(full, Art.White, new Color(1, 1, 1, 0), "flash"); _flash.type = Image.Type.Simple; _flash.rectTransform.Fill();
            UI.SubCanvas(_flash.rectTransform, raycast: false);
            _banner = new BattleBanner(full, 110f);
        }

        float _dropHintUntil;
        string _cast;
        Color _castColor;

        // Keep the field clear for supply drops. Imminent hazards always take priority.
        IEnumerator AnnounceCast(string title, Color color, float duration)
        {
            _cast = title;
            _castColor = color;
            yield return new WaitForSeconds(duration);
            _cast = null;
        }

        void UpdateInstruction()
        {
            Warning next = null;
            int atRisk = 0;
            foreach (var w in _warnings)
            {
                // Track all threatened squads, but count down to the first dangerous impact.
                int targets = 0;
                for (int i = 0; i < _squads.Count; i++)
                {
                    var q = _squads[i];
                    if (!q.Dead && w.Covers(q, q.Pos)) targets |= 1 << i;
                }
                bool close = targets != 0;
                if (next == null || (close && atRisk == 0) || (close == (atRisk != 0) && w.End < next.End))
                    next = w;
                atRisk |= targets;
            }
            // The intro title card shares this slot; a hazard warning always wins and dismisses it.
            if (next != null) _cardUntil = 0f;
            bool cardUp = Time.time < _cardUntil;
            bool visible = !_over && !cardUp && (next != null || _cast != null || _time < 8f || _time < _dropHintUntil);
            if (_instruction.gameObject.activeSelf != visible) _instruction.gameObject.SetActive(visible);
            _buffTxt.enabled = !visible && !cardUp;
            if (!visible) return;
            _timer.enabled = next != null;
            if (next == null)
            {
                _lastWarning = null;
                _instructionText.color = _cast != null ? _castColor : Color.white;
                _instructionText.text = _cast ?? (_bossAttackCount == 0 && _time >= _dropHintUntil
                    ? "DRAG TO MOVE    /    DROP ON A FOE TO FOCUS"
                    : "MOVE ONTO CRATES FOR SUPPLIES");
                return;
            }
            bool danger = atRisk != 0;
            _timer.color = danger ? Danger : Clear;
            _timer.fillAmount = Mathf.Clamp01((next.End - _time) / next.Duration);
            _instructionText.color = danger ? new Color(1f, 0.79f, 0.66f) : Clear;
            if (_lastWarning != next.Name || _lastTargets != atRisk || _instructionText.text.Length == 0)
            {
                _lastWarning = next.Name;
                _lastTargets = atRisk;
                string action = "SQUADS CLEAR";
                if (danger)
                {
                    string targets = "";
                    int count = 0;
                    for (int i = 0; i < _squads.Count; i++)
                    {
                        if ((atRisk & (1 << i)) == 0) continue;
                        if (count++ > 0) targets += " + ";
                        targets += _squads[i].CallSign;
                    }
                    action = count >= 3 ? "MOVE ALL SQUADS" : "DRAG " + targets;
                }
                _instructionText.text = next.Name + "  /  " + action;
            }
        }

        string _lastWarning;
        int _lastTargets;

        void UpdateHud(float dt)
        {
            if (_bossBar == null) return;
            float f = Mathf.Clamp01(_boss.Hp / _boss.MaxHp);
            _bossBar.fillAmount = f;
            _bossBarLag.fillAmount = Mathf.Max(f, Mathf.MoveTowards(_bossBarLag.fillAmount, f, dt * 0.25f));
            int bossHpInt = Mathf.RoundToInt(Mathf.Max(0, _boss.Hp));
            if (bossHpInt != _lastBossHpInt)
            {
                _lastBossHpInt = bossHpInt;
                _bossHpTxt.text = $"{UI.Num(bossHpInt)} / {UI.Num(_boss.MaxHp)}";
            }
            bool war = _warcryT > 0, shd = _shieldT > 0;
            if (Mathf.Abs(_dmgMult - _lastHudDmg) > 0.005f || Mathf.Abs(_rateMult - _lastHudRate) > 0.005f || Mathf.Abs(_armorAdd - _lastHudArmor) > 0.005f || war != _lastHudWar || shd != _lastHudShd)
            {
                _lastHudDmg = _dmgMult; _lastHudRate = _rateMult; _lastHudArmor = _armorAdd; _lastHudWar = war; _lastHudShd = shd;
                _buffSb.Clear();
                void AppendPart(string part) { if (_buffSb.Length > 0) _buffSb.Append("   "); _buffSb.Append(part); }
                if (_dmgMult > 1.01f) AppendPart($"DMG x{_dmgMult:0.0}");
                if (_rateMult > 1.01f) AppendPart($"ROF x{_rateMult:0.0}");
                if (_armorAdd > 0) AppendPart($"ARMOR +{_armorAdd * 100:0}%");
                if (war) AppendPart("WARCRY");
                if (shd) AppendPart("SHIELDED");
                _buffTxt.text = _buffSb.ToString();
            }
            if (_flash.color.a > 0f) _flash.color = new Color(1, 1, 1, Mathf.Max(0, _flash.color.a - dt * 2.5f));
            // Panel border: flashes on boss hits, throbs red once enraged. Only dirties the canvas when it changes.
            _bossHitFlash = Mathf.Max(0f, _bossHitFlash - dt * 5f);
            if (_bossBorder != null)
            {
                var bc = _bossEnraged ? new Color(1f, 0.22f, 0.18f, 0.6f + 0.35f * Mathf.Sin(Time.time * 6f)) : new Color(1f, 0.3f, 0.25f, 0.5f);
                if (_bossHitFlash > 0f) bc = Color.Lerp(bc, new Color(1f, 0.92f, 0.8f, 1f), _bossHitFlash * 0.7f);
                if (bc != _lastBorderCol) { _lastBorderCol = bc; _bossBorder.color = bc; }
            }
            _strike?.Tick(dt, _over);
            _combo?.Tick(dt, _over);
            _ultBar?.Tick(dt, _over, 3.2f, SaveData.Current != null && SaveData.Current.autoUlts);
        }

        IEnumerator Banner(string text, Color c, float time) => _banner.Show(text, c, time);
    }
}
