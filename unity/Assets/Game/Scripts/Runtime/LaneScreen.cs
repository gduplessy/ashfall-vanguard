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
    /// Lane push mode: the squad marches up a road firing automatically. Drag to steer/aim,
    /// shoot crates for weapons and buffs, steer through gates to grow the squad, kill the alpha at the end.
    /// </summary>
    public class LaneScreen : MonoBehaviour
    {
        // ---------- Tuning ----------
        const float RoadHalf = 3.4f; // matches the painted road: middle ~60% of the map width
        const float DefaultSquadY = -3.8f;
        const float MinSquadY = -6.8f;   // stays safely above bottom hero-card HUD
        const float MaxSquadY = 1.6f;    // allows aggressive push while staying below Horde Alpha (y=3.6, r=1.6)
        const float DespawnY = -12.5f;   // anchored to screen bottom, NOT relative to _squadY
        const float ScrollSpeed = 2.7f;
        const int MaxFigures = 60;

        public enum WeaponMode { Standard, Shotgun, Rail, Grenade, Arc, Flame, Minigun, Beam }

        public struct Weapon
        {
            public string Name, Icon, FallbackIcon;
            public int Tier;
            public WeaponMode Mode;
            public float Dps, Speed, Range, Splash, Shots, SpreadDeg, Knockback;
            public int Pierce, Pellets, ChainCount;
            public Color Col;
            public bool Flame => Mode == WeaponMode.Flame;
        }

        public static readonly Weapon[] Weapons =
        {
            new Weapon { Name = "Pistol", Tier = 0, Mode = WeaponMode.Standard, Icon = "icon_pistol", FallbackIcon = "icon_pistol", Dps = 2.9f, Speed = 24, Range = 11.5f, Shots = 2.6f, Pierce = 0, Col = new Color(1f, 0.85f, 0.5f) },
            new Weapon { Name = "Rifle", Tier = 1, Mode = WeaponMode.Standard, Icon = "icon_rifle", FallbackIcon = "icon_rifle", Dps = 4.6f, Speed = 30, Range = 14.5f, Shots = 3.4f, Pierce = 0, Col = new Color(1f, 0.8f, 0.45f) },
            new Weapon { Name = "Trench Shotgun", Tier = 1, Mode = WeaponMode.Shotgun, Icon = "icon_shotgun", FallbackIcon = "icon_pistol", Dps = 5.4f, Speed = 26, Range = 9.5f, Shots = 1.9f, Pellets = 5, SpreadDeg = 28f, Knockback = 0.35f, Col = new Color(1f, 0.72f, 0.3f) },
            new Weapon { Name = "SMG", Tier = 2, Mode = WeaponMode.Standard, Icon = "icon_smg", FallbackIcon = "icon_smg", Dps = 6.6f, Speed = 31, Range = 13, Shots = 6f, Pierce = 0, Col = new Color(1f, 0.9f, 0.5f) },
            new Weapon { Name = "Rail Carbine", Tier = 2, Mode = WeaponMode.Rail, Icon = "icon_rail", FallbackIcon = "icon_rifle", Dps = 7.2f, Speed = 48, Range = 16.5f, Shots = 1.7f, Pierce = 4, Col = new Color(0.55f, 0.92f, 1f) },
            new Weapon { Name = "Machine Gun", Tier = 3, Mode = WeaponMode.Standard, Icon = "icon_mg", FallbackIcon = "icon_mg", Dps = 9.0f, Speed = 34, Range = 15, Shots = 8f, Pierce = 1, Col = new Color(1f, 0.6f, 0.25f) },
            new Weapon { Name = "Grenade Launcher", Tier = 3, Mode = WeaponMode.Grenade, Icon = "icon_grenade", FallbackIcon = "icon_rocket", Dps = 9.8f, Speed = 0, Range = 14.5f, Shots = 1.5f, Splash = 2.1f, Col = new Color(1f, 0.65f, 0.2f) },
            new Weapon { Name = "Rocket Launcher", Tier = 4, Mode = WeaponMode.Standard, Icon = "icon_rocket", FallbackIcon = "icon_rocket", Dps = 11.5f, Speed = 19, Range = 15.5f, Shots = 1.4f, Splash = 2.2f, Pierce = 0, Col = new Color(1f, 0.55f, 0.2f) },
            new Weapon { Name = "Arc Coil", Tier = 4, Mode = WeaponMode.Arc, Icon = "icon_arc", FallbackIcon = "icon_energy", Dps = 11.8f, Speed = 0, Range = 13.5f, Shots = 2.5f, ChainCount = 3, Col = new Color(0.35f, 0.95f, 1f) },
            new Weapon { Name = "Flamethrower", Tier = 5, Mode = WeaponMode.Flame, Icon = "icon_flame", FallbackIcon = "icon_flame", Dps = 14.5f, Speed = 0, Range = 6.2f, Shots = 0, Pierce = 99, Col = new Color(1f, 0.5f, 0.1f) },
            new Weapon { Name = "Rotary Minigun", Tier = 5, Mode = WeaponMode.Minigun, Icon = "icon_minigun", FallbackIcon = "icon_mg", Dps = 12.5f, Speed = 38, Range = 15.5f, Shots = 9f, Pierce = 1, Col = new Color(1f, 0.78f, 0.35f) },
            new Weapon { Name = "Plasma Beam", Tier = 6, Mode = WeaponMode.Beam, Icon = "icon_beam", FallbackIcon = "icon_energy", Dps = 18.5f, Speed = 0, Range = 16.5f, Shots = 0, Pierce = 99, Col = new Color(1f, 0.85f, 0.45f) },
        };
        const int MaxWeaponTier = 6;

        enum Reward { Weapon, FireRate, Damage, Armor, Range, Soldiers, Energy }

        static readonly Dictionary<Reward, (string icon, string label, Color col)> RewardInfo = new Dictionary<Reward, (string, string, Color)>
        {
            [Reward.Weapon] = ("", "WEAPON UP", new Color(1f, 0.6f, 0.2f)),
            [Reward.FireRate] = ("icon_firerate", "+25% FIRE RATE", new Color(1f, 0.85f, 0.3f)),
            [Reward.Damage] = ("icon_damage", "+25% DAMAGE", new Color(1f, 0.35f, 0.3f)),
            [Reward.Armor] = ("icon_armor", "+ARMOR", new Color(0.5f, 0.75f, 1f)),
            [Reward.Range] = ("icon_range", "+30% RANGE", new Color(0.5f, 1f, 0.8f)),
            [Reward.Soldiers] = ("icon_soldiers", "REINFORCEMENTS", new Color(0.55f, 1f, 0.55f)),
            [Reward.Energy] = ("icon_energy", "HERO ENERGY", new Color(1f, 0.7f, 0.2f)),
        };

        // ---------- Entities ----------
        class Zombie
        {
            public string Kind; public Transform T; public SpriteRenderer Sr, Shadow, Aura, Rim, Foot; public Vector2 Pos;
            public float Hp, MaxHp, Walk, Weight, Radius, Height, Phase, Flash, SpitT;
            public bool Boss, Elite, LeapStarted, Dying, Flanking; public float BossState, DeathT, DeathDir, DeathDist; public Color BaseTint = Color.white, RimCol = Color.white;
            public void SetBacklight(float curb) => Shadow.color = new Color(1f, 0.09f, 0.04f, 0.22f + 0.16f * curb);

            public void ResetForPool()
            {
                Kind = null; Hp = MaxHp = Walk = Weight = Radius = Height = Phase = Flash = SpitT = BossState = DeathT = DeathDir = DeathDist = 0f;
                Boss = Elite = LeapStarted = Dying = Flanking = false; BaseTint = Color.white; Pos = Vector2.zero;
                if (T != null) { T.rotation = Quaternion.identity; T.localScale = Vector3.one; }
                if (Sr != null) { Sr.enabled = false; Sr.color = Color.white; Sr.flipX = false; }
                if (Shadow != null) Shadow.enabled = false;
                if (Aura != null) Aura.enabled = false;
                LaneRim.Hide(Rim, Foot);
            }
        }
        class Barrel { public Transform T; public SpriteRenderer Sr; public float Hp, MaxHp, Flash; public bool Detonated; public Color BaseTint = Color.white; }
        class Crate { public Transform T; public SpriteRenderer Sr, Icon; public TextMeshPro Label, Upgrade; public Vector2 Pos; public float Hp, MaxHp; public Reward Reward; public int WeaponIndex = -1; public float Flash; }
        class GateHalf
        {
            public SpriteRenderer Panel, Frame, Threshold;
            public TextMeshPro Text;
            public Color Tint;
            public char Op;
            public int Value;
            public float Acc, X0, X1, Emphasis;
        }
        class Gate { public Transform T, Posts; public GateHalf L, R; public bool Used, Support; }
        class Bullet { public Transform T; public SpriteRenderer Sr; public Vector2 Pos, Vel; public float Dmg, Life; public int Pierce; public float Splash, Knockback; public bool Active; public HashSet<object> Hit = new HashSet<object>(); }
        class Spit { public Vector2 From, To; public float T, Dur; public bool Done; }

        readonly List<Zombie> _zombies = new List<Zombie>();
        readonly Queue<(float at, Zombie unit)> _flanks = new Queue<(float, Zombie)>(8);
        readonly List<Zombie> _dyingZombies = new List<Zombie>();
        readonly Stack<Zombie> _zombiePool = new Stack<Zombie>(120);
        readonly List<Crate> _crates = new List<Crate>();
        readonly List<Barrel> _barrels = new List<Barrel>();
        readonly List<Gate> _gates = new List<Gate>();
        readonly List<Bullet> _bullets = new List<Bullet>();
        readonly List<Spit> _spits = new List<Spit>();
        readonly List<SpriteRenderer> _figs = new List<SpriteRenderer>();
        // Firing still reads _figPos. Only the sprite and its shoulder light follow this pose.
        struct MarchPose
        {
            public Vector2 Feet, FromRank;
            public float Joining, Leaving, FallSide;
        }
        readonly MarchPose[] _marchPoses = new MarchPose[MaxFigures];
        readonly SpriteRenderer[] _shoulderLights = new SpriteRenderer[MaxFigures];
        readonly SpriteRenderer[] _figShadows = new SpriteRenderer[MaxFigures];
        SpriteRenderer _squadShadow, _aimLight;
        // Tracers glow amber below bloom-white and travel under the units, so the squad is never buried in streaks.
        Material _tracerMat;
        const int TracerOrder = -27940;
        Vector2 _aimFocus; bool _aimHasTarget; float _aimAngle, _aimLen = 6f, _aimFade;
        Vector2 _rankExtent;
        Vector2 _roadblockEdge;
        // Move rank assignments only. Renderers and their child effects stay paired for life.
        readonly int[] _figureAtRank = new int[MaxFigures];
        int _roadblockLosses;
        float _regroup;
        int VisibleFigures => Mathf.Clamp(Mathf.CeilToInt(_soldiers), 0, MaxFigures);
        readonly List<Vector2> _figPos = new List<Vector2>();
        int _bulletCursor;
        int _lastShownSoldiers = -1, _lastShownWeapon = -1, _lastProgPct = -1, _lastEndlessSec = -1, _lastEndlessKills = -1;
        bool _lastBossSpawned, _lastBossDead;
        float _lastRof = -1f, _lastDmg = -1f, _lastRng = -1f, _lastArm = -1f;
        readonly List<(float at, System.Action spawn)> _script = new List<(float, System.Action)>();

        LevelDef _level;
        List<SquadSetup> _march;
        Transform _world;
        SpriteRenderer _bgA, _bgB, _bgC;
        float _bgH;
        int _script_i;
        float _dist, _length, _time;
        float _squadX, _squadY = DefaultSquadY;
        Vector2 _targetPos, _lastPointer;
        bool _dragging;
        int _steerFingerId = -1;
        float _bank, _surge, _countPulse;
        int _shooter;
        readonly Vector2[] _slots = new Vector2[MaxFigures];
        int _slotCount = -1;
        float _firewallY;
        float _soldiers, _startSoldiers, _peak;
        float _nextCritLabel, _lossWindow;
        int _pendingLoss;
        Vector2? _roadblockLossAt;
        int _countChange;
        SpriteRenderer _squadRim, _countPill, _countEdge, _countIcon;
        readonly SpriteRenderer[] _turnTrails = new SpriteRenderer[2];
        int _weapon, _weaponTierSpawned;
        float _fireRate = 1, _damage = 1, _range = 1, _armor = 0, _baseDmg = 1;
        float _fireAcc, _flameAcc, _minigunSpin, _beamFxAcc;
        float _warcryT, _shieldT, _firewallT, _frenzyT, _empStunT;
        int _kills;
        readonly Dictionary<string, int> _killsByKind = new Dictionary<string, int>();
        bool _eliteSpawned;
        bool _bossSpawned, _bossDead, _bossEnraged, _over;
        ArmoryBonuses _armory;
        LaneMarchStats _marchStats;
        bool _endless;
        float _nextEndlessDist, _nextEndlessBossT;
        int _endlessWaveIdx, _endlessBosses, _endlessBiome;
        Zombie _boss;
        System.Random _rng;
        Sprite _sprMarks, _sprBrawl, _sprRig;
        float _rigShare;

        // HUD
        const int FrenzyPercent = 45;
        int _shownFrenzy, _shownShield;
        TextMeshProUGUI _loadoutCaption, _weaponLbl, _progressLbl, _bossName;
        Image _progress, _weaponIcon, _bossBar, _flash;
        RectTransform _marker, _buffRow;
        CanvasGroup _loadout;
        readonly List<Image> _pips = new List<Image>();
        readonly Dictionary<string, (GameObject go, TextMeshProUGUI txt)> _buffs = new Dictionary<string, (GameObject, TextMeshProUGUI)>();
        RectTransform _bossPanel;
        TextMeshPro _countLbl;
        Transform _countBadge;
        HeroUltBar _ultBar;
        AirstrikeButton _strike; bool _striking; ComboCounter _combo;
        BattleBanner _banner;
        CombatPauseOverlay _pause;

        public void Init(int level)
        {
            _endless = false;
            _level = Campaign.Get(level);
            StartRun();
        }

        public void InitEndless()
        {
            _endless = true;
            int refLvl = Mathf.Max(1, SaveData.Current.cleared);
            _level = new LevelDef { Level = refLvl, Name = "Endless Horde", Background = "lane_01" };
            StartRun();
        }

        void StartRun()
        {
            var save = SaveData.Current;
            _march = save.BuildMarch();
            _rng = new System.Random((_endless ? Random.Range(1, 99999) : _level.Level * 1013) + Random.Range(0, 9999));
            _armory = save.GetArmoryBonuses();
            _marchStats = MarchModifiers.ForLane(_march);
            int total = _march.Sum(m => m.Count);
            _startSoldiers = _soldiers = _peak = Mathf.Round((Mathf.Max(8, Mathf.Round(6f * Mathf.Sqrt(total / 100f))) + _armory.BonusLaneSoldiers) * _marchStats.HpMult);
            _baseDmg = Db.TierMult(save.tier) * (1f + 0.02f * _march.Where(m => m.HeroId != null).Sum(m => m.HeroLevel)) * _armory.DamageMult * _marchStats.DamageMult;
            _armor = Mathf.Min(0.6f, _armory.ArmorBonus + _marchStats.StartArmor);
            _range = _marchStats.RangeMult;
            _rigShare = total > 0 ? _march.Where(m => m.UnitId == "rig").Sum(m => m.Count) / (float)total : 0;
            _sprMarks = Art.Get("troop_marksman"); _sprBrawl = Art.Get("troop_brawler"); _sprRig = Art.Get("troop_rig");
            BuildWorld();
            if (_endless)
            {
                _length = 999999f;
                _nextEndlessDist = 0f;
                _nextEndlessBossT = 60f;
            }
            else BuildScript();
            BuildHud();
            // Enter in formation, already in range. The route header identifies the zone.
            _targetPos = SquadPos;
            _fireAcc = 1f;
            UpdateFigures(0f);
        }

        void OnEnable() => EnhancedTouchSupport.Enable();
        void OnDisable() => EnhancedTouchSupport.Disable();

        void OnApplicationPause(bool paused) { if (paused && !_over) _pause?.Open(); }

        void OnDestroy()
        {
            _pause?.Dispose();
            if (_world) Destroy(_world.gameObject);
            if (_tracerMat) Destroy(_tracerMat);
            if (GameBoot.I && GameBoot.I.IsActiveScreen(this))
            {
                if (CameraRig.I) { CameraRig.I.Drift = false; CameraRig.I.ResetPos(); }
                if (Sfx.I) Sfx.I.Ambience(0);
            }
        }

        // =====================================================================
        // World + level script
        // =====================================================================

        void BuildWorld()
        {
            _world = new GameObject("Lane").transform;
            var cam = GameBoot.I.Cam;
            float h = cam.orthographicSize * 2, w = h * cam.aspect;
            var spr = Art.StageMap(_level.Background);
            // Three tiles cover the viewport through the wrap, even on tall phones.
            float scale = Mathf.Max(w * 1.12f / spr.bounds.size.x, (h + 1.5f) / (2f * spr.bounds.size.y));
            _bgH = spr.bounds.size.y * scale;
            _bgA = MakeBg(spr, scale); _bgB = MakeBg(spr, scale); // maps are pre-processed to tile seamlessly
            _bgA.transform.position = new Vector3(0, 0, 0);
            _bgB.transform.position = new Vector3(0, _bgH, 0);
            _bgC = MakeBg(spr, scale);
            _bgC.transform.position = new Vector3(0, -_bgH, 0);

            var key = new GameObject("squadGlow").AddComponent<SpriteRenderer>();
            key.transform.SetParent(_world, false);
            key.sprite = Art.Glow; key.sharedMaterial = Art.Additive; key.sortingOrder = -31500;
            // A tight cool pool marks the squad without washing the road and the troops in blue.
            key.color = new Color(0.08f, 0.55f, 1f, 0.24f); key.transform.localScale = new Vector3(6.2f, 4.6f, 1f);
            key.gameObject.AddComponent<FollowSquad>().Screen = this;

            // Ground the formation: one soft contact shadow under the whole squad...
            _squadShadow = new GameObject("squad shadow").AddComponent<SpriteRenderer>();
            _squadShadow.transform.SetParent(_world, false);
            _squadShadow.sprite = Art.Shadow; _squadShadow.sharedMaterial = Art.Unlit; _squadShadow.sortingOrder = -28002;
            _squadShadow.color = new Color(1f, 1f, 1f, 0.5f);
            // ...and a directional flashlight beam that follows the volley, so the engagement zone ahead is lit.
            _aimLight = new GameObject("aim light").AddComponent<SpriteRenderer>();
            _aimLight.transform.SetParent(_world, false);
            _aimLight.sprite = Art.Glow; _aimLight.sharedMaterial = Art.Additive; _aimLight.sortingOrder = -31400;
            _aimLight.color = new Color(0f, 0f, 0f, 0f);
            // Distant smoke haze behind the top HUD instead of a black cut-off.
            var haze = new GameObject("top haze").AddComponent<SpriteRenderer>();
            haze.transform.SetParent(_world, false);
            haze.sprite = Art.Gradient; haze.sharedMaterial = Art.Unlit; haze.sortingOrder = -29500;
            haze.color = new Color(0.2f, 0.155f, 0.135f, 0.62f);
            haze.transform.position = new Vector3(cam.transform.position.x, cam.transform.position.y + cam.orthographicSize - 3.2f, 0f);
            haze.transform.localScale = new Vector3(w * 1.3f, 6.4f, 1f);

            // Keep the whole formation legible on the wet road, even as it doubles in size.
            var halo = new GameObject("squad perimeter").AddComponent<SpriteRenderer>();
            _squadRim = halo;
            halo.transform.SetParent(_world, false);
            halo.sprite = Art.Ring;
            halo.sharedMaterial = Art.Additive;
            halo.sortingOrder = -27999;
            for (int i = 0; i < _turnTrails.Length; i++)
            {
                var trail = new GameObject("turn trail").AddComponent<SpriteRenderer>();
                trail.transform.SetParent(_world, false);
                trail.sprite = Art.Streak;
                trail.sharedMaterial = Art.Additive;
                trail.sortingOrder = -27998;
                trail.enabled = false;
                _turnTrails[i] = trail;
            }

            for (int i = 0; i < MaxFigures; i++)
            {
                var go = new GameObject("soldier"); go.transform.SetParent(_world, false);
                var sr = go.AddComponent<SpriteRenderer>(); sr.sharedMaterial = Art.Lit;
                // Directional cyan rim light, drawn in one band below every squad body so it edges
                // the head and shoulders against the asphalt without painting over the rank behind. Replaces the
                // old additive shoulder stripe that bloomed into a white bar over every unit.
                _shoulderLights[i] = LaneRim.CreateRim(go.transform, LaneRim.SquadOrder);
                // Per-soldier contact shadow, pooled with the figure.
                var feet = new GameObject("feet shadow").AddComponent<SpriteRenderer>();
                feet.transform.SetParent(go.transform, false);
                feet.sprite = Art.Shadow; feet.sharedMaterial = Art.Unlit; feet.sortingOrder = -28000;
                feet.color = new Color(1f, 1f, 1f, 0.7f);
                _figShadows[i] = feet;
                go.SetActive(false);
                _figureAtRank[i] = i;
                _figs.Add(sr); _figPos.Add(new Vector2(0, DefaultSquadY - 12));
            }
            _countLbl = new GameObject("count").AddComponent<TextMeshPro>();
            _countLbl.transform.SetParent(_world, false);
            _countLbl.fontSize = 9; _countLbl.fontStyle = FontStyles.Bold; _countLbl.alignment = TextAlignmentOptions.Center;
            _countLbl.textWrappingMode = TextWrappingModes.NoWrap;
            _countLbl.outlineWidth = 0.28f; _countLbl.outlineColor = new Color32(0, 0, 0, 255);
            _countLbl.sortingOrder = 30500;
            _countBadge = new GameObject("countBadge").transform; _countBadge.SetParent(_world, false);
            var pill = new GameObject("pill").AddComponent<SpriteRenderer>(); pill.transform.SetParent(_countBadge, false);
            pill.sprite = Art.Rounded; pill.drawMode = SpriteDrawMode.Sliced; pill.size = new Vector2(2.3f, 0.9f);
            pill.sharedMaterial = Art.Unlit; pill.color = new Color(0.04f, 0.05f, 0.06f, 0.82f); pill.sortingOrder = 30498;
            var edge = new GameObject("edge").AddComponent<SpriteRenderer>(); edge.transform.SetParent(_countBadge, false);
            edge.sprite = Art.RoundedBorder; edge.drawMode = SpriteDrawMode.Sliced; edge.size = pill.size;
            edge.sharedMaterial = Art.Unlit; edge.color = new Color(0.18f, 0.9f, 1f, 0.94f); edge.sortingOrder = 30499;
            var ico = new GameObject("icon").AddComponent<SpriteRenderer>(); ico.transform.SetParent(_countBadge, false);
            ico.sprite = Art.Get("icon_soldiers"); ico.sortingOrder = 30500;
            if (ico.sprite) ico.transform.localScale = Vector3.one * (0.7f / ico.sprite.bounds.size.y);
            ico.transform.localPosition = new Vector3(-0.62f, 0, 0);
            _countLbl.transform.SetParent(_countBadge, false); _countLbl.transform.localPosition = new Vector3(0.3f, -0.04f, 0);
            _countLbl.fontSize = 7; _countLbl.color = new Color(0.8f, 0.97f, 1f);
            _countPill = pill; _countEdge = edge; _countIcon = ico;

            _tracerMat = new Material(Art.Additive);
            _tracerMat.SetFloat("_Intensity", 2.4f);
            for (int i = 0; i < 360; i++)
            {
                var go = new GameObject("b"); go.transform.SetParent(_world, false);
                var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = Art.Streak; sr.sharedMaterial = _tracerMat; sr.sortingOrder = TracerOrder;
                go.SetActive(false);
                _bullets.Add(new Bullet { T = go.transform, Sr = sr });
            }

            _reticle = new GameObject("reticle").AddComponent<SpriteRenderer>();
            _reticle.transform.SetParent(_world, false);
            _reticle.sprite = Art.Ring; _reticle.sharedMaterial = Art.AdditiveHot; _reticle.sortingOrder = 29999;
            _reticle.transform.localScale = new Vector3(1.15f, 0.72f, 1);
            _reticle.enabled = false;

            Fx.I.Ambient = true;
            Sfx.I.Ambience(0.3f);
        }

        SpriteRenderer MakeBg(Sprite s, float scale)
        {
            var sr = new GameObject("bg").AddComponent<SpriteRenderer>();
            sr.transform.SetParent(_world, false);
            sr.sprite = s; sr.sharedMaterial = Art.Lit; sr.sortingOrder = -32000;
            sr.color = Art.StageTint;
            sr.transform.localScale = Vector3.one * scale;
            return sr;
        }

        float R(float a, float b) => a + (float)_rng.NextDouble() * (b - a);
        int RI(int a, int b) => _rng.Next(a, b);

        /// <summary>Procedural run layout: waves, crate rows and gates spaced along the road, alpha at the end.</summary>
        void BuildScript()
        {
            int L = _level.Level;
            // The first wave and gate are already on the road. Keep the six weapon
            // tiers and seven waves, with a clear approach to the first crate choice.
            int openingCount = 10 + L * 2 + RI(0, 6);
            _script.Add((0f, () => SpawnWave(openingCount, L, 0)));
            _script.Add((0f, () => SpawnGate(L, true)));
            _script.Add((0f, SpawnRescue));
            float d = 5f;
            int waveIdx = 1;
            string[] pattern = { "weapon", "wave", "crates", "weapon", "wave", "gate", "weapon", "wave", "crates", "weapon", "wave", "gate", "weapon", "wave", "weapon", "wave" };
            foreach (var p in pattern)
            {
                float at = d;
                switch (p)
                {
                    case "wave":
                        int n = Mathf.RoundToInt((10 + L * 2f + RI(0, 6)) * (1f + 0.12f * waveIdx));
                        int wi = waveIdx++;
                        _script.Add((at, () => SpawnWave(n, L + wi / 2, wi)));
                        d += 13; break;
                    case "crates":
                        // Bracket the first supply row without moving or replacing its rewards.
                        if (waveIdx == 2)
                        {
                            bool left = L % 2 == 1;
                            _script.Add((at - 6.5f, () => SpawnCrossing(left)));
                            _script.Add((at, () => SpawnCrateRow(L, false)));
                            _script.Add((at + 3.5f, () => SpawnCrossing(!left)));
                        }
                        else _script.Add((at, () => SpawnCrateRow(L, false)));
                        d += 9; break;
                    case "weapon":
                        _script.Add((at, () => SpawnCrateRow(L, true)));
                        if (waveIdx == 2) _script.Add((at + 3.1f, SpawnSupportGate));
                        d += 9; break;
                    case "gate":
                        _script.Add((at, () => SpawnGate(L)));
                        d += 10; break;
                }
            }
            _length = d + 8;
            _script.Add((_length - 6, SpawnBoss));
        }

        float HpMult => _endless ? (1f + _time * 0.032f + _endlessBosses * 0.45f) * Campaign.EnemyHpScale(Mathf.Min(10, _level.Level)) : Campaign.EnemyHpScale(_level.Level);

        void SpawnWave(int n, int L, int waveIdx = 0)
        {
            int zoneLvl = _level.Level;
            // Split the two long stretches after the opening into alternating curb entries.
            // Roll each unit in its original order, keeping at least six in the main pack.
            int flankBudget = !_endless && (waveIdx == 1 || waveIdx == 2) ? Mathf.Min(8, n - 6) : 0;
            int flank = 0;
            var intel = (!_endless && _level.Enemy != null && _level.Enemy.Count > 0) ? _level.Enemy : null;
            for (int i = 0; i < n; i++)
            {
                string kind = "shambler";
                float r = (float)_rng.NextDouble();
                if (intel != null && r < 0.45f)
                {
                    // Honor FormationScreen hostile intel composition
                    kind = intel[_rng.Next(intel.Count)].UnitId;
                    if (Db.Units[kind].IsBoss) kind = "shambler";
                }
                else if (zoneLvl >= 6 && r < 0.52f) kind = "stalker";
                else if (zoneLvl >= 4 && r < 0.58f) kind = "howler";
                else if (zoneLvl >= 3 && r < 0.66f) kind = "shielder";
                else if (zoneLvl >= 2 && r < 0.74f) kind = "bloater";
                else if (L >= 2 && r < 0.82f) kind = "spitter";
                else if (r > 0.90f) kind = "runner";
                else if (L >= 2 && r > 0.85f) kind = "brute";
                if ((waveIdx == 0 || (_endless && waveIdx == 1)) && i < 9)
                {
                    // A staggered point and two flanks leave space to steer past them.
                    int column = i % 3 - 1;
                    float x = column * 1.95f + R(-0.28f, 0.28f);
                    float y = 3.4f + (i / 3) * 1.55f + Mathf.Abs(column) * 0.55f + R(-0.17f, 0.17f);
                    SpawnZombie(kind, new Vector2(x, y));
                }
                else
                {
                    float x = R(-RoadHalf + 0.4f, RoadHalf - 0.4f), offset = R(0, 5f);
                    if (flank < flankBudget && (kind == "shambler" || kind == "runner"))
                    {
                        int pair = flank / 2;
                        float side = (pair + waveIdx) % 2 == 0 ? 1f : -1f;
                        float at = _dist + (waveIdx == 1 ? 13f : 1.5f) + pair * 5f + (flank % 2) * 1.3f;
                        SpawnZombie(kind, new Vector2(side * 4.85f + x * 0.08f, 6f + offset * 0.28f), flankAt: at);
                        flank++;
                    }
                    else SpawnZombie(kind, new Vector2(x, 13f + offset + i * 0.15f));
                }
            }
            // Mid-run Mutated Elite bounty
            if (!_eliteSpawned && waveIdx == 3)
            {
                _eliteSpawned = true;
                string eliteKind = zoneLvl >= 4 ? "shielder" : zoneLvl >= 2 ? "bloater" : "brute";
                SpawnZombie(eliteKind, new Vector2(R(-1.8f, 1.8f), 14.5f), elite: true);
            }
            // ~55% of waves include 1-2 explosive red fuel barrels
            if (_rng.NextDouble() < 0.55)
            {
                int barrels = _rng.NextDouble() < 0.4 ? 2 : 1;
                for (int b = 0; b < barrels; b++)
                    SpawnBarrel(new Vector2(R(-RoadHalf + 0.9f, RoadHalf - 0.9f), 13.2f + b * 2.2f + R(0f, 1.5f)));
            }
        }

        void SpawnBarrel(Vector2 pos)
        {
            var go = new GameObject("barrel"); go.transform.SetParent(_world, false);
            var b = new Barrel { T = go.transform };
            b.MaxHp = b.Hp = 30f * HpMult;
            b.Sr = go.AddComponent<SpriteRenderer>(); b.Sr.sharedMaterial = Art.Lit;
            b.Sr.sprite = Art.BarrelSprite(out b.BaseTint);
            b.Sr.color = b.BaseTint;
            float sc = 1.25f / Mathf.Max(0.01f, b.Sr.sprite.bounds.size.x);
            go.transform.localScale = Vector3.one * sc;
            var glow = new GameObject("glow").AddComponent<SpriteRenderer>();
            glow.transform.SetParent(go.transform, false);
            glow.sprite = Art.Glow; glow.sharedMaterial = Art.Additive; glow.sortingOrder = -27500;
            glow.color = new Color(1f, 0.35f, 0.1f, 0.55f);
            glow.transform.localScale = Vector3.one * (2.0f / Mathf.Max(0.1f, sc));
            go.transform.position = pos;
            _barrels.Add(b);
        }

        void ReturnZombie(Zombie z)
        {
            if (z == null || z.T == null) return;
            z.ResetForPool();
            if (_zombiePool.Count < 120) _zombiePool.Push(z);
            else Destroy(z.T.gameObject);
        }

        Zombie SpawnZombie(string kind, Vector2 pos, bool elite = false, float flankAt = 0f)
        {
            Zombie z;
            if (_zombiePool.Count > 0)
            {
                z = _zombiePool.Pop();
                z.Sr.enabled = true;
                if (z.Shadow != null) z.Shadow.enabled = true;
                z.T.rotation = Quaternion.identity;
            }
            else
            {
                var go = new GameObject(kind); go.transform.SetParent(_world, false);
                z = new Zombie { T = go.transform };
                z.Sr = go.AddComponent<SpriteRenderer>(); z.Sr.sharedMaterial = Art.Lit;
                z.Shadow = new GameObject("sh").AddComponent<SpriteRenderer>();
                z.Shadow.transform.SetParent(go.transform, false);
                z.Rim = LaneRim.CreateRim(z.T, LaneRim.EnemyOrder);
                z.Foot = LaneRim.CreateFoot(z.T);
            }
            z.Kind = kind; z.Phase = R(0, 10); z.Elite = elite; z.Boss = false; z.LeapStarted = false; z.Dying = false; z.Flash = 0f; z.BossState = 0f; z.DeathT = 0f;
            z.Sr.sprite = Art.ZombieSprite(kind, out z.BaseTint);
            bool backlit = !elite && kind != "brute";
            if (!elite) z.BaseTint = backlit ? new Color(1f, 0.93f, 0.84f) : new Color(1f, 0.87f, 0.79f);
            if (elite) z.BaseTint = Color.Lerp(z.BaseTint, new Color(1f, 0.65f, 0.25f), 0.55f);
            z.Sr.color = z.BaseTint;
            z.Sr.flipX = _rng.Next(2) == 0;
            float hgt, hp, walk, weight, radius;
            switch (kind)
            {
                case "runner": hgt = 1.32f; hp = 18; walk = R(2.4f, 3.2f); weight = 1; radius = 0.34f; break;
                case "bloater": hgt = 1.85f; hp = 48; walk = R(0.6f, 1.0f); weight = 3; radius = 0.58f; break;
                case "shielder": hgt = 1.85f; hp = 95; walk = R(0.7f, 1.1f); weight = 4; radius = 0.55f; break;
                case "howler": hgt = 1.55f; hp = 45; walk = 0.6f; weight = 2; radius = 0.42f; break;
                case "stalker": hgt = 1.48f; hp = 40; walk = R(1.4f, 1.9f); weight = 3; radius = 0.40f; break;
                case "spitter": hgt = 1.45f; hp = 20; walk = 0f; weight = 1; radius = 0.38f; break;
                case "brute": hgt = 2.2f; hp = 160; walk = 0.7f; weight = 8; radius = 0.75f; break;
                default: hgt = 1.45f; hp = 26; walk = R(1.0f, 1.8f); weight = 1; radius = 0.38f; break;
            }
            if (elite) { hgt *= 1.35f; hp *= 3f; radius *= 1.3f; weight *= 2f; }
            z.MaxHp = z.Hp = hp * HpMult;
            z.Walk = walk; z.Weight = weight; z.Radius = radius; z.Height = hgt;
            z.SpitT = kind == "howler" ? 3.5f : R(1.0f, 2.5f);
            var size = z.Sr.sprite.bounds.size;
            float sc = hgt / size.y;
            z.T.localScale = Vector3.one * sc;
            float sw = size.x * 0.7f;
            // Reuse the pooled shadow pass to silhouette small attackers against the wet road.
            var sh = z.Shadow;
            if (backlit)
            {
                sh.sprite = Art.Glow; sh.sharedMaterial = Art.Additive; sh.sortingOrder = -28001;
                sh.transform.localPosition = Vector3.up * (size.y * 0.56f);
                sh.transform.localScale = new Vector3(size.y * 1.35f, size.y * 1.65f, 1f);
                z.SetBacklight(flankAt > 0f ? 1f : 0f);
            }
            else
            {
                sh.sprite = Art.Shadow; sh.sharedMaterial = Art.Unlit; sh.sortingOrder = -28000;
                sh.color = new Color(0, 0, 0, 0.5f);
                sh.transform.localPosition = Vector3.zero;
                sh.transform.localScale = new Vector3(sw, sw * 0.3f, 1f);
            }
            // Directional rim on the lit edge + a dark contact shadow, so attackers pop off the asphalt.
            z.RimCol = elite ? LaneRim.EnemyHot : LaneRim.EnemyCool;
            LaneRim.Fit(z.Sr, z.Rim, sc, LaneRim.EnemyLift, LaneRim.EnemyWrap, z.RimCol);
            if (backlit) LaneRim.FitFoot(z.Foot, sw * 1.05f, 0.6f);
            else if (z.Foot != null) z.Foot.enabled = false;
            if (elite)
            {
                if (z.Aura == null)
                {
                    var aura = new GameObject("aura").AddComponent<SpriteRenderer>(); aura.transform.SetParent(z.T, false);
                    aura.sprite = Art.Ring; aura.sharedMaterial = Art.AdditiveHot; aura.sortingOrder = -27400;
                    aura.color = Art.Orange;
                    z.Aura = aura;
                }
                z.Aura.enabled = true;
                z.Aura.transform.localScale = new Vector3(sw * 1.6f, sw * 0.85f, 1);
            }
            else if (z.Aura != null) z.Aura.enabled = false;
            z.Pos = pos;
            z.T.position = pos;
            if (flankAt > 0f)
            {
                z.Flanking = true;
                z.T.gameObject.SetActive(false);
                _flanks.Enqueue((flankAt, z));
            }
            else _zombies.Add(z);
            return z;
        }

        void SpawnCrateRow(int L, bool weapon)
        {
            if (weapon)
            {
                _weaponTierSpawned = Mathf.Min(MaxWeaponTier, _weaponTierSpawned + 1);
                if (_weaponTierSpawned < MaxWeaponTier)
                {
                    int wA = _weaponTierSpawned * 2 - 1;
                    int wB = _weaponTierSpawned * 2;
                    SpawnCrate(new Vector2(-1.75f, 13.5f), Reward.Weapon, 175, true, wA);
                    SpawnCrate(new Vector2(1.75f, 13.5f), Reward.Weapon, 175, true, wB);
                }
                else
                {
                    SpawnCrate(new Vector2(0f, 13.5f), Reward.Weapon, 220, true, Weapons.Length - 1);
                }
                return;
            }
            int count = RI(2, 4);
            var pool = new List<Reward> { Reward.FireRate, Reward.Damage, Reward.Armor, Reward.Range, Reward.Soldiers, Reward.Energy };
            for (int i = 0; i < count; i++)
            {
                float x = count == 1 ? R(-2.5f, 2.5f) : Mathf.Lerp(-RoadHalf + 1.2f, RoadHalf - 1.2f, count == 1 ? 0.5f : i / (float)(count - 1));
                Reward rw = pool[RI(0, pool.Count)];
                pool.Remove(rw);
                SpawnCrate(new Vector2(x, 13.5f), rw, 85, false);
            }
        }

        void SpawnCrate(Vector2 pos, Reward rw, float baseHp, bool weapon, int weaponIndex = -1)
        {
            var go = new GameObject("crate"); go.transform.SetParent(_world, false);
            var c = new Crate { T = go.transform, Reward = rw, WeaponIndex = weaponIndex };
            c.MaxHp = c.Hp = baseHp * HpMult * (1 + Weapons[_weapon].Tier * 0.14f);
            c.Sr = go.AddComponent<SpriteRenderer>(); c.Sr.sharedMaterial = Art.Lit;
            c.Sr.sprite = Art.Get(weapon ? "crate_weapon" : "crate_supply") ?? Art.Rounded;
            float sc = 1.7f / Mathf.Max(0.01f, c.Sr.sprite.bounds.size.x);
            go.transform.localScale = Vector3.one * sc;
            // Reward icon floating above the crate.
            Sprite iconSpr;
            if (rw == Reward.Weapon)
            {
                int wi = weaponIndex >= 0 && weaponIndex < Weapons.Length ? weaponIndex : Mathf.Min(_weapon + 1, Weapons.Length - 1);
                iconSpr = Art.GetWithFallback(Weapons[wi].Icon, Weapons[wi].FallbackIcon);
            }
            else iconSpr = Art.Get(RewardInfo[rw].icon);
            var ic = new GameObject("icon").AddComponent<SpriteRenderer>();
            ic.transform.SetParent(_world, false);
            ic.sprite = iconSpr ?? Art.Circle; ic.sortingOrder = 30200;
            ic.transform.localScale = Vector3.one * (1.1f / Mathf.Max(0.01f, ic.sprite.bounds.size.x));
            ic.gameObject.AddComponent<Follow>().Init(go.transform, new Vector3(0, 1.75f, 0), bob: true);
            var glow = new GameObject("glow").AddComponent<SpriteRenderer>();
            glow.transform.SetParent(ic.transform, false);
            glow.sprite = Art.Glow; glow.sharedMaterial = Art.Additive; glow.sortingOrder = 30199;
            glow.color = RewardInfo[rw].col * 0.6f;
            glow.transform.localScale = Vector3.one * (2.2f / ic.transform.localScale.x);
            if (rw == Reward.Weapon && weaponIndex >= 0 && weaponIndex < Weapons.Length)
            {
                var wTag = new GameObject("wname").AddComponent<TextMeshPro>();
                wTag.transform.SetParent(_world, false);
                wTag.fontSize = 3.8f; wTag.fontStyle = FontStyles.Bold; wTag.alignment = TextAlignmentOptions.Center;
                wTag.outlineWidth = 0.28f; wTag.outlineColor = new Color32(0, 0, 0, 255); wTag.sortingOrder = 30301;
                wTag.textWrappingMode = TextWrappingModes.NoWrap;
                wTag.color = Weapons[weaponIndex].Col;
                wTag.text = Weapons[weaponIndex].Name.ToUpperInvariant();
                wTag.gameObject.AddComponent<Follow>().Init(go.transform, new Vector3(0, 2.55f, 0), bob: true);
                wTag.transform.SetParent(go.transform, true);
                c.Upgrade = wTag;
                c.Icon = ic;
                RefreshUpgrade(c);
            }
            c.Label = new GameObject("hp").AddComponent<TextMeshPro>();
            c.Label.transform.SetParent(_world, false);
            c.Label.fontSize = 5.5f; c.Label.fontStyle = FontStyles.Bold; c.Label.alignment = TextAlignmentOptions.Center;
            c.Label.outlineWidth = 0.3f; c.Label.outlineColor = new Color32(0, 0, 0, 255); c.Label.sortingOrder = 30300;
            c.Label.textWrappingMode = TextWrappingModes.NoWrap;
            c.Label.SetText("{0}", Mathf.CeilToInt(c.Hp));
            c.Label.gameObject.AddComponent<Follow>().Init(go.transform, new Vector3(0, -0.25f, 0));
            ic.transform.SetParent(go.transform, true); c.Label.transform.SetParent(go.transform, true);
            c.Pos = pos;
            go.transform.position = pos;
            _crates.Add(c);
        }

        // Stranded crew offer a short detour before the first gate. Missing them is safe.
        Transform _rescue;
        TextMeshProUGUI _steeringHint;
        static readonly Color RescueColor = new Color(0.38f, 1f, 0.67f);

        void SpawnRescue()
        {
            float x = _level.Level % 2 == 1 ? -2.75f : 2.75f;
            _rescue = CreateCrew(_world, new Vector2(x, 1.65f), out _);
        }

        Transform CreateCrew(Transform parent, Vector2 position, out TextMeshPro label)
        {
            var group = new GameObject("stranded crew").transform;
            group.SetParent(parent, false);
            group.localPosition = position;
            SpriteRenderer Part(Sprite sprite, Vector2 offset, int order)
            {
                var sr = new GameObject("rescue").AddComponent<SpriteRenderer>();
                sr.transform.SetParent(group, false);
                sr.transform.localPosition = offset;
                sr.sprite = sprite;
                sr.sharedMaterial = Art.Unlit;
                sr.sortingOrder = order;
                return sr;
            }
            var pool = Part(Art.Circle, Vector2.zero, -25000);
            pool.color = new Color(0.025f, 0.46f, 0.28f, 0.68f);
            pool.transform.localScale = new Vector3(1.95f, 1.3f, 1);
            var rim = Part(Art.Ring, Vector2.zero, -24999);
            rim.color = RescueColor;
            rim.sharedMaterial = Art.Additive;
            rim.transform.localScale = new Vector3(2.24f, 1.5f, 1);
            for (int i = 0; i < 3; i++)
            {
                var crew = Part(_sprMarks, new Vector2((i - 1) * 0.44f, i == 1 ? 0.22f : -0.22f), i == 1 ? 800 : 801);
                crew.transform.localScale = Vector3.one * (1.08f / _sprMarks.bounds.size.y);
                crew.color = new Color(0.78f, 1f, 0.85f);
            }
            label = new GameObject("rescue reward").AddComponent<TextMeshPro>();
            label.transform.SetParent(group, false);
            label.transform.localPosition = Vector3.up * 1.58f;
            label.text = "+3";
            label.color = RescueColor;
            label.fontStyle = FontStyles.Bold;
            label.fontSize = 7.5f;
            label.alignment = TextAlignmentOptions.Center;
            label.outlineWidth = 0.3f;
            label.outlineColor = new Color32(0, 0, 0, 255);
            label.sortingOrder = 30001;
            return group;
        }

        sealed class Crossing
        {
            public Transform Root, Crew;
            public SpriteRenderer Barrier, Beacon;
            public TextMeshPro Label;
            public bool Left, Linked, Passed;
            public float ImpactAge = -1f;
        }

        readonly List<Crossing> _crossings = new List<Crossing>(2);
        bool _lastRescued;

        void SpawnCrossing(bool left)
        {
            var row = new Crossing { Left = left, Root = new GameObject("road rescue").transform };
            row.Root.SetParent(_world, false);
            row.Root.position = new Vector3(0, 13.5f, 0);
            float x = left ? -CombatTuning.RescueLaneX : CombatTuning.RescueLaneX;
            row.Crew = CreateCrew(row.Root, new Vector2(x, 0), out row.Label);
            row.Barrier = new GameObject("roadblock").AddComponent<SpriteRenderer>();
            row.Barrier.transform.SetParent(row.Root, false);
            row.Barrier.transform.localPosition = new Vector3(-x, -0.34f, 0);
            row.Barrier.sprite = Art.Get("prop_barricade");
            if (row.Barrier.sprite)
                row.Barrier.transform.localScale = Vector3.one * (CombatTuning.RoadblockWidth / row.Barrier.sprite.bounds.size.x);
            else
            {
                row.Barrier.sprite = Art.Rounded;
                row.Barrier.color = Art.Red;
                row.Barrier.transform.localScale = new Vector3(CombatTuning.RoadblockWidth, 0.74f, 1f);
            }
            row.Barrier.sharedMaterial = Art.Unlit;
            row.Barrier.sortingOrder = 802;
            row.Beacon = new GameObject("warning light").AddComponent<SpriteRenderer>();
            row.Beacon.transform.SetParent(row.Root, false);
            row.Beacon.transform.localPosition = new Vector3(-x, 0.12f, 0);
            row.Beacon.transform.localScale = new Vector3(4.6f, 2.5f, 1f);
            row.Beacon.sprite = Art.Glow;
            row.Beacon.sharedMaterial = Art.AdditiveHot;
            row.Beacon.sortingOrder = 799;
            _crossings.Add(row);
        }

        void UpdateCrossings(float travel)
        {
            for (int i = 0; i < _crossings.Count; i++)
            {
                var row = _crossings[i];
                row.Root.position += Vector3.down * travel;
                if (row.Passed)
                {
                    if (row.ImpactAge >= 0f)
                    {
                        row.ImpactAge += Time.deltaTime;
                        float t = Mathf.Clamp01(row.ImpactAge / 0.44f);
                        float side = row.Left ? 1f : -1f;
                        row.Barrier.transform.localPosition = new Vector3(side * (CombatTuning.RescueLaneX + 2.4f * t),
                            -0.34f + 4.4f * t * (1f - t), 0);
                        row.Barrier.transform.localRotation = Quaternion.Euler(0, 0, -side * 135f * t);
                        row.Barrier.color = new Color(1f, 1f, 1f, Mathf.Clamp01((1f - t) * 3f));
                    }
                    else
                    {
                        // A cleared barrier retracts before the trailing ranks sweep across it.
                        float side = row.Left ? 1f : -1f;
                        row.Barrier.transform.localPosition += Vector3.right * (side * travel * 3.8f);
                    }
                    if (Mathf.Abs(row.Barrier.transform.localPosition.x) > 7.5f ||
                        row.Root.position.y < DespawnY || row.ImpactAge >= 0.44f)
                    {
                        Destroy(row.Root.gameObject);
                        _crossings.RemoveAt(i--);
                    }
                    continue;
                }
                // The barrier slides out of the curb and locks before contact, even
                // at the forward limit of the player's drag.
                float extension = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(6.8f, 3.6f, row.Root.position.y));
                float edge = (row.Left ? 1f : -1f) * (CombatTuning.RescueLaneX + (1f - extension) * 2.3f);
                row.Barrier.transform.localPosition = new Vector3(edge, -0.34f, 0);
                row.Beacon.transform.localPosition = new Vector3(edge, 0.12f, 0);
                float pulse = 0.68f + 0.27f * Mathf.Sin(_time * 10f);
                row.Beacon.color = new Color(1f, 0.06f, 0.015f, pulse);
                if (_lastRescued && !row.Linked)
                {
                    row.Linked = true;
                    row.Label.text = "+6";
                    row.Label.fontSize = 9f;
                    row.Label.color = new Color(0.92f, 1f, 0.32f);
                }
                // Resolve once even if a dropped frame or vertical drag skips over the line.
                float gap = row.Root.position.y - _squadY;
                int change = CombatTuning.CrossingDelta(_squadX, row.Left, row.Linked);
                if (!CombatTuning.CrossingReached(gap, CrowdRadius, change)) continue;
                _lastRescued = change > 0;
                if (change > 0)
                {
                    Vector2 at = row.Crew.position;
                    float before = _soldiers;
                    AddSoldiers(change);
                    int gained = Mathf.RoundToInt(_soldiers - before);
                    Fx.I.Ring(at, RescueColor, 0.4f, 3.5f, 0.42f);
                    Fx.I.Sparks(at, 12, RescueColor);
                    Fx.I.Number(at + Vector2.up * 1.3f, gained > 0 ? $"+{gained}" : "MAX", RescueColor, 1.35f);
                    Sfx.I.Play("combo", 0.75f, 0f);
                }
                else if (change < 0)
                {
                    Vector2 at = row.Barrier.transform.position;
                    int before = VisibleFigures;
                    LoseSoldiers(-change, at);
                    _roadblockLosses = before - VisibleFigures;
                    _roadblockEdge = at + Vector2.right * (Mathf.Sign(edge) * CombatTuning.RoadblockWidth * 0.5f);
                    if (_roadblockLosses > 0) _roadblockLossAt = _roadblockEdge + Vector2.up * 0.45f;
                    Fx.I.Sparks(at, 14, Art.Orange);
                    CameraRig.I.Shake(0.12f);
                }
                // One resolution per crossing, even if the player steers back through it.
                row.Passed = true;
                row.Beacon.enabled = false;
                if (change < 0) row.ImpactAge = 0f;
                row.Crew.gameObject.SetActive(false);
            }
        }

        void UpdateRescue(float dt, float scroll)
        {
            if (!_rescue) return;
            var last = _rescue.position;
            _rescue.position += Vector3.down * (scroll * dt);
            Vector2 p = _rescue.position;
            if (p.y <= _squadY + 0.95f && last.y >= _squadY - 1.2f && Mathf.Abs(_squadX - p.x) < 1.18f)
            {
                AddSoldiers(3);
                Fx.I.Ring(p, RescueColor, 0.4f, 3.5f, 0.42f);
                Fx.I.Sparks(p, 10, RescueColor);
                Sfx.I.Play("combo", 0.65f, 0f);
            }
            else if (p.y > -8.25f)
            {
                if (p.y < _squadY - 1.2f && _steeringHint) _steeringHint.text = "DRAG TO CHOOSE A GATE";
                return;
            }
            if (_steeringHint) _steeringHint.text = "DRAG TO CHOOSE A GATE";
            Destroy(_rescue.gameObject);
            _rescue = null;
        }

        // A short-lived buff choice after the rescue route. Both options are
        // fixed, so this gate never attracts or absorbs squad fire.
        void SpawnSupportGate()
        {
            bool left = _level.Level % 2 == 1;
            PlaceGate((left ? 'F' : 'S', 4), (left ? 'S' : 'F', 4), support: true);
        }

        void PlaceGate((char, int) a, (char, int) b, bool opening = false, bool support = false)
        {
            var go = new GameObject("gate"); go.transform.SetParent(_world, false);
            go.transform.position = new Vector3(0, opening ? 9.4f : 13.5f, 0);
            var g = new Gate { T = go.transform, Support = support };
            // Keep arithmetic and support labels aligned when they share a gate.
            float height = support ? 0.98f : 1.38f;
            g.L = MakeHalf(go.transform, -RoadHalf, 0, a.Item1, a.Item2, height);
            g.R = MakeHalf(go.transform, 0, RoadHalf, b.Item1, b.Item2, height);
            g.Posts = AddGatePosts(go.transform, Art.Get("prop_gate_post"));
            if (support && g.Posts) g.Posts.localScale = new Vector3(1f, 0.73f, 1f);
            _gates.Add(g);
        }

        void SpawnGate(int L, bool opening = false)
        {
            int plus = 4 + L * 2 + RI(0, 5);
            int minus = 6 + L * 3 + RI(0, 6);
            int mul = L >= 8 && _rng.NextDouble() < 0.3 ? 3 : 2;
            var opts = new List<(char, int)> { ('+', plus), ('x', mul), ('-', minus), ('+', plus + RI(3, 8)) };
            var a = opts[RI(0, opts.Count)];
            var b = opts[RI(0, opts.Count)];
            if (a.Item1 == '-' && b.Item1 == '-') b = ('+', plus);
            if (a.Item1 == b.Item1 && a.Item2 == b.Item2) b = a.Item1 == 'x' ? ('+', plus) : ('x', mul);
            if (_rng.NextDouble() < 0.22)
            {
                var special = _rng.Next(2) == 0 ? ('F', 8) : ('S', 4);
                if (_rng.Next(2) == 0) a = special; else b = special;
            }
            if (opening)
            {
                // Choose a guaranteed reserve or double the crew that survives contact.
                var reserve = ('+', Mathf.Max(8, Mathf.RoundToInt(_startSoldiers * 0.7f)));
                if (_rng.Next(2) == 0) { a = reserve; b = ('x', 2); }
                else { a = ('x', 2); b = reserve; }
            }
            PlaceGate(a, b, opening);
        }

        // The pylon is a single offline Blender render shared by all three lane markers.
        static Transform AddGatePosts(Transform parent, Sprite art)
        {
            if (!art) return null;
            var group = new GameObject("gate supports").transform;
            group.SetParent(parent, false);
            float scale = 1.86f / art.bounds.size.y;
            for (int side = -1; side <= 1; side++)
            {
                var post = new GameObject("gate post").AddComponent<SpriteRenderer>();
                post.transform.SetParent(group, false);
                post.sprite = art;
                post.sharedMaterial = Art.Unlit;
                post.sortingOrder = 30101;
                post.transform.localPosition = new Vector3(side * RoadHalf, -0.96f, 0);
                post.transform.localScale = Vector3.one * scale;
            }
            return group;
        }

        GateHalf MakeHalf(Transform parent, float x0, float x1, char op, int value, float height)
        {
            var h = new GateHalf { Op = op, Value = value, X0 = x0, X1 = x1 };
            var p = new GameObject("panel").AddComponent<SpriteRenderer>();
            p.transform.SetParent(parent, false);
            p.sprite = Art.Rounded; p.drawMode = SpriteDrawMode.Sliced; p.size = new Vector2(x1 - x0 - 0.13f, height);
            p.sharedMaterial = Art.Unlit; p.sortingOrder = 30100;
            p.transform.localPosition = new Vector3((x0 + x1) / 2, 0, 0);
            h.Panel = p;
            var frame = new GameObject("frame").AddComponent<SpriteRenderer>();
            frame.transform.SetParent(p.transform, false);
            frame.sprite = Art.RoundedBorder; frame.drawMode = SpriteDrawMode.Sliced; frame.size = p.size;
            frame.sharedMaterial = Art.Additive; frame.sortingOrder = 30101;
            h.Frame = frame;
            var line = new GameObject("threshold").AddComponent<SpriteRenderer>();
            line.transform.SetParent(p.transform, false);
            line.transform.localScale = new Vector3(x1 - x0 - 0.25f, 0.13f, 1);
            line.transform.localPosition = new Vector3(0, -height * 0.5f - 0.11f, 0);
            line.sprite = Art.Streak; line.sharedMaterial = Art.AdditiveHot;
            line.sortingOrder = 30101;
            h.Threshold = line;
            h.Text = new GameObject("t").AddComponent<TextMeshPro>();
            h.Text.transform.SetParent(p.transform, false);
            h.Text.rectTransform.sizeDelta = new Vector2(x1 - x0 - 0.44f, 1.24f);
            h.Text.enableAutoSizing = true; h.Text.fontSizeMin = 3.5f; h.Text.fontSizeMax = 10f;
            h.Text.fontStyle = FontStyles.Bold; h.Text.alignment = TextAlignmentOptions.Center;
            h.Text.outlineWidth = 0.25f; h.Text.outlineColor = new Color32(0, 0, 0, 220); h.Text.sortingOrder = 30102;
            h.Text.textWrappingMode = TextWrappingModes.NoWrap;
            RefreshHalf(h);
            return h;
        }

        void RefreshHalf(GateHalf h)
        {
            Color c;
            if (h.Op == 'F') { c = new Color(1f, 0.78f, 0.15f); h.Text.text = "FRENZY"; }
            else if (h.Op == 'S') { c = new Color(0.25f, 0.85f, 1f); h.Text.text = "SHIELD"; }
            else
            {
                bool good = h.Op != '-' && h.Value > 0;
                c = good ? new Color(0.2f, 0.55f, 1f) : new Color(1f, 0.2f, 0.15f);
                h.Text.SetText(h.Op == 'x' ? "x{0}" : h.Op == '+' ? "+{0}" : "-{0}", h.Value);
            }
            h.Tint = c;
            EmphasizeHalf(h, false, 0f, 0.9f);
        }

        static void EmphasizeHalf(GateHalf h, bool selected, float dt, float opacity)
        {
            h.Emphasis = Mathf.MoveTowards(h.Emphasis, selected ? 1f : 0f, dt * 9f);
            float t = h.Emphasis;
            Color c = h.Tint;
            var panel = c * (0.29f + t * 0.32f);
            panel.a = opacity;
            h.Panel.color = panel;
            c.a = 0.42f + 0.5f * t;
            h.Frame.color = c;
            c.a = 0.04f + 0.8f * t;
            h.Threshold.color = c;
            h.Panel.transform.localScale = new Vector3(1, 1f + 0.09f * t, 1);
        }

        void SpawnBoss()
        {
            _bossSpawned = true;
            _bossEnraged = false;
            var z = SpawnZombie("brute", new Vector2(0, 14f));
            z.Boss = true;
            z.MaxHp = z.Hp = CombatTuning.LaneAlphaHp(_level.Level) * (_endless ? (HpMult / Mathf.Max(0.01f, Campaign.EnemyHpScale(_level.Level))) : 1f);
            z.Walk = 0.9f; z.Weight = 0; z.Radius = 1.6f; z.Height = 5f;
            float bossScale = 5f / z.Sr.sprite.bounds.size.y;
            z.T.localScale = Vector3.one * bossScale;
            z.Sr.flipX = false;
            z.RimCol = LaneRim.Boss;
            LaneRim.Fit(z.Sr, z.Rim, bossScale, LaneRim.BossLift, LaneRim.BossWrap, z.RimCol);
            _boss = z;
            _bossBar.fillAmount = 1f;
            _bossPanel.gameObject.SetActive(true);
            _bossName.text = "HORDE ALPHA";
            Sfx.I.Play("growl", 1f, 0);
            CameraRig.I.Shake(0.3f);
            StartCoroutine(BannerRoutine("ALPHA INBOUND", Art.Red, 1.4f));
        }

        // =====================================================================
        // Loop
        // =====================================================================

        void Update()
        {
            if (_pause != null && _pause.IsOpen)
            {
                _dragging = false;
                _steerFingerId = -1;
                return;
            }
            float dt = Time.deltaTime;
            if (!_over) HandleInput(dt);
            UpdateFigures(dt);
            TickDyingZombies(dt);
            if (_over) { UpdateHud(); _dragging = false; _steerFingerId = -1; return; }
            _time += dt;
            if (_pendingLoss > 0 && (_lossWindow -= dt) <= 0)
            {
                // Keep the centre free for gate rewards when several enemies hit together.
                float side = _squadX > 0 ? -1f : 1f;
                var lossAt = _roadblockLossAt ?? (SquadPos + new Vector2(side * (CrowdRadius + 0.25f), 0.7f));
                _roadblockLossAt = null;
                Fx.I.Number(lossAt, $"-{_pendingLoss}", Art.Red, 0.88f);
                _pendingLoss = 0;
            }
            _surge = Mathf.Max(0f, _surge - dt);
            float pace = ScrollSpeed + (_endless ? 0f : 0.65f * Mathf.Clamp01((12f - _time) / 4f));
            float scroll = (_bossSpawned && _boss != null && _boss.Hp > 0 && _boss.T.position.y <= 3.6f)
                ? 0f : pace + 1.8f * _surge;
            _dist += scroll * dt;
            ScrollBg(scroll * dt);
            if (_endless) UpdateEndlessDirector();
            else while (_script_i < _script.Count && _dist >= _script[_script_i].at) { _script[_script_i].spawn(); _script_i++; }
            while (_flanks.Count > 0 && _dist >= _flanks.Peek().at)
            {
                var unit = _flanks.Dequeue().unit;
                unit.T.gameObject.SetActive(true);
                _zombies.Add(unit);
            }

            _warcryT -= dt; _shieldT -= dt; _firewallT -= dt; _frenzyT -= dt; _empStunT -= dt;
            Fire(dt);
            UpdateBullets(dt);
            UpdateZombies(dt, scroll);
            UpdateCrates(dt, scroll);
            UpdateBarrels(dt, scroll);
            UpdateRescue(dt, scroll);
            UpdateCrossings(scroll * dt);
            UpdateGates(dt, scroll);
            UpdateHud();
            UpdateSpits(dt);
            if (_firewallT > 0) Firewall(dt);

            if (!_endless && _bossDead && !_over) StartCoroutine(End(true));
            else if (_soldiers < 1 && !_over) StartCoroutine(End(false));
        }

        static readonly Color[] EndlessBiomeTints =
        {
            Color.white,
            new Color(0.75f, 0.9f, 1f),
            new Color(1f, 0.85f, 0.68f),
            new Color(1f, 0.72f, 0.74f),
            new Color(0.75f, 0.86f, 0.85f),
        };

        void UpdateEndlessDirector()
        {
            int biome = Mathf.FloorToInt(_time / 60f) % EndlessBiomeTints.Length;
            if (biome != _endlessBiome)
            {
                _endlessBiome = biome;
                var tc = EndlessBiomeTints[biome];
                if (_bgA) _bgA.color = tc;
                if (_bgB) _bgB.color = tc;
                if (_bgC) _bgC.color = tc;
            }
            if (!_bossSpawned && _time >= _nextEndlessBossT)
            {
                _nextEndlessBossT += 60f;
                SpawnBoss();
            }
            if (_dist >= _nextEndlessDist)
            {
                int step = _endlessWaveIdx % 5;
                _endlessWaveIdx++;
                int effL = _level.Level + _endlessWaveIdx / 2;
                if (step == 0 || step == 2) { SpawnWave(Mathf.RoundToInt(12 + _endlessWaveIdx * 1.4f), effL, _endlessWaveIdx); _nextEndlessDist += 11f; }
                else if (step == 1) { SpawnCrateRow(effL, _endlessWaveIdx % 10 == 1 || _weaponTierSpawned < MaxWeaponTier); _nextEndlessDist += 9f; }
                else if (step == 3) { SpawnGate(effL); _nextEndlessDist += 9f; }
                else { SpawnCrateRow(effL, false); _nextEndlessDist += 9f; }
            }
        }

        void HandleInput(float dt)
        {
            float maxY = MaxSquadY;
            if (_bossSpawned && _boss != null && _boss.Hp > 0 && _boss.T != null)
                maxY = Mathf.Min(maxY, _boss.T.position.y - _boss.Radius - CrowdRadius * 0.6f);
            maxY = Mathf.Max(MinSquadY, maxY);

            var touches = ETouch.activeTouches;
            if (touches.Count > 0 || _steerFingerId >= 0)
            {
                if (_steerFingerId < 0)
                {
                    for (int i = 0; i < touches.Count; i++)
                    {
                        var t = touches[i];
                        if (t.phase == TouchPhase.Began && !UiInput.IsOverUi(t.screenPosition))
                        {
                            _steerFingerId = t.touchId;
                            _dragging = true;
                            _lastPointer = t.screenPosition;
                            break;
                        }
                    }
                }
                else
                {
                    bool found = false;
                    for (int i = 0; i < touches.Count; i++)
                    {
                        var t = touches[i];
                        if (t.touchId != _steerFingerId) continue;
                        found = true;
                        if (_dragging && t.phase != TouchPhase.Canceled) DragTo(t.screenPosition);
                        if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled)
                        {
                            _dragging = false;
                            _steerFingerId = -1;
                        }
                        break;
                    }
                    if (!found) { _dragging = false; _steerFingerId = -1; }
                }
            }
            else
            {
                var mouse = Mouse.current;
                if (mouse != null)
                {
                    if (mouse.leftButton.wasPressedThisFrame)
                    {
                        Vector2 sp = mouse.position.ReadValue();
                        if (!UiInput.IsOverUi(sp))
                        {
                            _dragging = true;
                            _lastPointer = sp;
                        }
                    }
                    if (_dragging) DragTo(mouse.position.ReadValue());
                    if (!mouse.leftButton.isPressed) _dragging = false;
                }
                var keys = Keyboard.current;
                if (!_dragging && keys != null)
                {
                    int x = (keys.rightArrowKey.isPressed || keys.dKey.isPressed ? 1 : 0)
                          - (keys.leftArrowKey.isPressed || keys.aKey.isPressed ? 1 : 0);
                    int y = (keys.upArrowKey.isPressed || keys.wKey.isPressed ? 1 : 0)
                          - (keys.downArrowKey.isPressed || keys.sKey.isPressed ? 1 : 0);
                    _targetPos += new Vector2(x, y).normalized * (7f * dt);
                }
            }
            _targetPos.x = Mathf.Clamp(_targetPos.x, -RoadHalf + 0.6f, RoadHalf - 0.6f);
            _targetPos.y = Mathf.Clamp(_targetPos.y, MinSquadY, maxY);
            float previousX = _squadX;
            _squadX = Mathf.Lerp(_squadX, _targetPos.x, 1f - Mathf.Exp(-dt * 23f));
            _squadY = Mathf.Clamp(Mathf.Lerp(_squadY, _targetPos.y, 1f - Mathf.Exp(-dt * 17f)), MinSquadY, maxY);
            float turn = Mathf.Clamp((_squadX - previousX) / Mathf.Max(0.001f, dt * 9f), -1f, 1f);
            _bank = Mathf.Lerp(_bank, turn, 1f - Mathf.Exp(-dt * 16f));
        }

        void DragTo(Vector2 pointer)
        {
            // Screen deltas ignore camera shake and discard overshoot at either curb.
            var cam = GameBoot.I.Cam;
            var delta = (pointer - _lastPointer) * (2f * cam.orthographicSize / Mathf.Max(1, cam.pixelHeight));
            _lastPointer = pointer;
            _targetPos += new Vector2(delta.x * 1.25f, delta.y * 1.1f);
        }

        void ScrollBg(float dy)
        {
            ScrollOne(_bgA, dy);
            ScrollOne(_bgB, dy);
            ScrollOne(_bgC, dy);
        }

        void ScrollOne(SpriteRenderer bg, float dy)
        {
            var p = bg.transform.position;
            p.y -= dy;
            if (p.y < -1.5f * _bgH) p.y += _bgH * 3f;
            bg.transform.position = p;
        }

        float CrowdRadius => 0.45f + 0.34f * Mathf.Sqrt(Mathf.Clamp(_soldiers, 0f, MaxFigures));
        public Vector2 SquadPos => new Vector2(_squadX, _squadY);

        // ---------- Squad visuals ----------
        // Grow a staggered hexagon in opposing pairs. Each soldier keeps its place
        // when a new shell fills in, including when the formation loses members.
        static readonly Vector2[] MarchRanks = BuildMarchRanks();

        static Vector2[] BuildMarchRanks()
        {
            var ranks = new Vector2[MaxFigures];
            int next = 1; // centre
            void Pair(float x, int row)
            {
                if (next < ranks.Length) ranks[next++] = new Vector2(x, row);
                if (next < ranks.Length) ranks[next++] = new Vector2(-x, -row);
            }
            for (int ring = 1; next < ranks.Length; ring++)
            {
                float half = ring * 0.5f;
                for (float x = 1f - half; x < half; x++) Pair(x, ring);
                for (int row = ring - 1; row > 0; row--)
                {
                    float x = ring - row * 0.5f;
                    Pair(x, row);
                    Pair(-x, row);
                }
                Pair(ring, 0);
                Pair(half, ring);
                Pair(-half, ring);
            }
            return ranks;
        }

        // Preserve the original shot origins independently of the displayed ranks.
        static readonly int[] RankWidths = { 3, 4, 5, 6, 7, 8, 7, 6, 5, 4, 3, 2 };

        void ArrangeRanks(int visible)
        {
            _slotCount = visible;
            int row = 0;
            for (int i = 0; i < visible; row++)
            {
                int width = Mathf.Min(RankWidths[row], visible - i);
                for (int col = 0; col < width; col++)
                    _slots[i++] = new Vector2((col - (width - 1) * 0.5f) * 0.69f, -row);
            }
            float step = Mathf.Min(0.62f, 3.6f / Mathf.Max(1, row - 1));
            for (int i = 0; i < visible; i++)
                _slots[i].y = (_slots[i].y + (row - 1) * 0.5f) * step - Mathf.Abs(_slots[i].x) * 0.09f;
            _rankExtent = Vector2.zero;
            for (int i = 0; i < visible; i++)
            {
                var rank = MarchRanks[i];
                _rankExtent.x = Mathf.Max(_rankExtent.x, Mathf.Abs(rank.x));
                _rankExtent.y = Mathf.Max(_rankExtent.y, Mathf.Abs(rank.y));
            }
        }

        // Squad figures render ~20% larger than the original art scale so each survivor reads at phone size.
        const float UnitScale = 1.2f;

        // Show the real headcount, including reserves above the renderer cap.
        // Coalesce hits within the damage-number window without cancelling a pickup.
        float UpdateHeadcount(float dt)
        {
            const float hold = 0.92f;
            int shown = Mathf.CeilToInt(Mathf.Max(0f, _soldiers));
            bool hadChange = _countPulse > 0f;
            _countPulse = Mathf.Max(0f, _countPulse - dt);
            if (_lastShownSoldiers >= 0 && shown != _lastShownSoldiers)
            {
                int delta = shown - _lastShownSoldiers;
                // Keep the gate award readable through a small hit. The total below
                // still updates immediately, and the red loss floats over the squad.
                bool keepAward = _countChange >= 6 && _countPulse > hold - 0.6f &&
                    delta < 0 && delta >= -2 && shown > 0;
                if (!keepAward)
                {
                    bool combine = _countPulse > hold - 0.22f && (_countChange > 0) == (delta > 0);
                    _countChange = combine ? _countChange + delta : delta;
                    _countPulse = hold;
                }
            }

            bool changing = _countPulse > 0f;
            if (shown != _lastShownSoldiers || changing != hadChange)
            {
                _lastShownSoldiers = shown;
                _countIcon.enabled = !changing;
                _countPill.size = _countEdge.size = new Vector2(changing ? 3.65f : 2.3f, 0.94f);
                _countLbl.transform.localPosition = new Vector3(changing ? 0f : 0.3f, -0.04f, 0);
                _countEdge.color = !changing ? new Color(0.18f, 0.9f, 1f, 0.94f)
                    : _countChange > 0 ? RescueColor : new Color(1f, 0.34f, 0.24f);
                if (!changing) _countLbl.SetText("{0}", shown);
                else if (_countChange > 0) _countLbl.SetText("{0}  <color=#6FFF9F>+{1}</color>", (float)shown, _countChange);
                else _countLbl.SetText("{0}  <color=#FF755C>-{1}</color>", (float)shown, -_countChange);
            }
            float beat = Mathf.SmoothStep(0f, 1f, (_countPulse - 0.35f) / 0.57f);
            _countBadge.localScale = Vector3.one * (1f + beat * 0.14f);
            return _countChange < 0 ? -beat : beat;
        }

        // Move casualties to the pool tail via adjacent ranks. Only the visuals
        // trade places, so each survivor steps into the gap behind a neighbour.
        void OpenFlank(int previous, int visible)
        {
            int count = Mathf.Min(_roadblockLosses, previous - visible);
            _roadblockLosses = 0; // A pickup in the same tick can cancel the visible loss.
            if (count <= 0) return;
            _regroup = 0.44f;
            for (int i = 0; i < previous; i++) _marchPoses[_figureAtRank[i]].FromRank = MarchRanks[i];

            for (int tail = previous - 1; tail >= previous - count; tail--)
            {
                int hole = 0;
                float nearest = float.MaxValue;
                for (int i = 0; i <= tail; i++)
                {
                    Vector2 feet = _figs[_figureAtRank[i]].transform.position;
                    float distance = (feet + Vector2.up * 0.5f - _roadblockEdge).sqrMagnitude;
                    if (distance < nearest) { nearest = distance; hole = i; }
                }

                while (hole != tail)
                {
                    int next = tail;
                    float best = (MarchRanks[hole] - MarchRanks[tail]).sqrMagnitude;
                    // Neighbours are one column or a half-column and one row away.
                    for (int i = 0; i <= tail && best > 0f; i++)
                    {
                        if ((MarchRanks[i] - MarchRanks[hole]).sqrMagnitude > 1.25f) continue;
                        float distance = (MarchRanks[i] - MarchRanks[tail]).sqrMagnitude;
                        if (distance < best) { best = distance; next = i; }
                    }
                    (_figureAtRank[hole], _figureAtRank[next]) = (_figureAtRank[next], _figureAtRank[hole]);
                    hole = next;
                }
                int fallen = _figureAtRank[tail];
                _marchPoses[fallen].Feet = _figs[fallen].transform.position;
                _marchPoses[fallen].FallSide = Mathf.Sign(_roadblockEdge.x);
            }
        }

        // Recycle the original renderer after a short fall. A replacement can claim
        // this same slot immediately, even while its previous occupant is fading.
        void DropFigure(int rankIndex, bool lost, float dt)
        {
            int i = _figureAtRank[rankIndex];
            ref MarchPose pose = ref _marchPoses[i];
            if (lost)
            {
                pose.Leaving = 0.4f;
                Fx.I.Blood(pose.Feet + Vector2.up * 0.5f, 6, new Color(0.55f, 0.04f, 0.03f));
                Fx.I.Decal(pose.Feet, new Color(0.35f, 0.02f, 0.02f, 0.6f), 0.6f);
            }
            if (pose.Leaving <= 0f) return;
            var sr = _figs[i];
            pose.Leaving = Mathf.Max(0f, pose.Leaving - dt);
            if (pose.Leaving <= 0f) { sr.gameObject.SetActive(false); return; }
            float t = 1f - pose.Leaving / 0.4f;
            float side = pose.FallSide != 0f ? pose.FallSide :
                MarchRanks[rankIndex].x == 0f ? (rankIndex % 2 == 0 ? 1f : -1f) : Mathf.Sign(MarchRanks[rankIndex].x);
            var pos = pose.Feet + new Vector2(side * t * (2f - t) * 0.85f, t * (0.55f - 1.85f * t));
            sr.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, 0, -side * t * 84f));
            float fade = Mathf.Clamp01((1f - t) * 2f);
            sr.sortingOrder = 780;
            sr.color = new Color(1f, 0.34f, 0.24f, fade);
            Color signal = LaneRim.SquadLoss;
            signal.a *= fade;
            _shoulderLights[i].color = signal;
            _shoulderLights[i].sortingOrder = 779;
            _figShadows[i].color = new Color(1f, 1f, 1f, 0.7f * fade * fade);
        }

        void UpdateFigures(float dt)
        {
            int visible = VisibleFigures;
            int previous = _slotCount;
            bool initial = previous < 0;
            if (_roadblockLosses > 0) OpenFlank(previous, visible);
            _regroup = Mathf.Max(0f, _regroup - dt);
            float hold = Mathf.SmoothStep(0f, 1f, _regroup / 0.28f);
            if (visible != _slotCount) ArrangeRanks(visible);
            float curb = Mathf.Abs(_squadX) / (RoadHalf - 0.6f);
            // A gate payoff spreads the new ranks out before they settle back into formation.
            float width = (1f - 0.22f * curb) * (1f + 0.22f * _surge);
            float center = _squadX * (1f - 0.12f * curb);
            float beat = UpdateHeadcount(dt);
            var cam = GameBoot.I.Cam;
            float halfView = cam.orthographicSize * cam.aspect;
            float dock = Mathf.InverseLerp(-4.9f, MinSquadY, _squadY);
            // Slightly looser ranks for the larger figures, so the rim lights can separate neighbours.
            var pitch = new Vector2(0.8f * (1f - 0.17f * curb) * (1f + 0.1f * _surge + 0.13f * beat),
                Mathf.Lerp(0.6f, 0.465f, dock) * (1f + 0.105f * beat));
            var span = Vector2.Scale(_rankExtent, pitch);
            float room = Mathf.Max(0f, halfView - span.x - 0.48f);
            var origin = new Vector2(Mathf.Clamp(center, -room, room), _squadY + dock * _rankExtent.y * 0.27f);

            // Keep the readout inboard of the airstrike button on the lower right.
            float badgeY = Mathf.Max(-7.5f, origin.y - span.y - 0.82f);
            float strikeTop = -cam.orthographicSize + halfView * 1.06f;
            float clearance = halfView * 0.45f * Mathf.InverseLerp(strikeTop + 0.8f, strikeTop, badgeY);
            float badgeHalf = _countPulse > 0f ? 2.14f : 1.2f;
            float badgeX = Mathf.Clamp(origin.x, badgeHalf - halfView, halfView - clearance - badgeHalf);
            _countBadge.position = new Vector3(badgeX, badgeY, 0f);

            float diameter = Mathf.Max(2.1f, (span.x + 0.62f) * 2.52f);
            float haloHeight = Mathf.Max(1.5f, (span.y + 0.44f) * 2.5f);
            float lean = Mathf.Clamp(_bank * 2.2f, -1f, 1f);
            float turn = Mathf.Abs(lean), side = Mathf.Sign(lean);
            _squadRim.enabled = visible > 0 || beat < 0f;
            // Quiet perimeter: the per-unit rims carry readability now, so the ring (and its red loss
            // flash) stays below bloom instead of a glaring disc around the squad.
            _squadRim.color = Color.Lerp(new Color(0.04f, 0.66f, 1f, 0.085f),
                beat < 0f ? new Color(1f, 0.12f, 0.04f, 0.22f) : new Color(0.1f, 1f, 0.45f, 0.24f), Mathf.Abs(beat));
            _squadRim.transform.SetPositionAndRotation(new Vector3(origin.x, origin.y + 0.12f, 0), Quaternion.Euler(0, 0, -lean * 9f));
            _squadRim.transform.localScale = new Vector3(diameter, haloHeight, 1f);
            for (int i = 0; i < _turnTrails.Length; i++)
            {
                var trail = _turnTrails[i];
                trail.enabled = turn > 0.08f && visible > 0 && !_over;
                if (!trail.enabled) continue;
                float reach = diameter * (0.41f - i * 0.06f) + turn * 0.55f;
                trail.transform.SetPositionAndRotation(new Vector3(origin.x - side * reach, origin.y - diameter * 0.1f - i * 0.38f, 0),
                    Quaternion.Euler(0, 0, side * 18f));
                trail.transform.localScale = new Vector3(turn * (2.35f - i * 0.6f), 0.12f, 1f);
                trail.color = new Color(0.2f, 0.9f, 1f, turn * 0.85f);
            }
            float stride = Time.time * 10f;
            float angle = -lean * 12f;
            float frontFollow = 1f - Mathf.Exp(-dt * 31f);
            float rearFollow = 1f - Mathf.Exp(-dt * 8.5f);
            Color cloth = _shieldT > 0 ? new Color(0.7f, 0.85f, 1f) : _warcryT > 0 ? new Color(1f, 0.85f, 0.7f) : Color.white;
            for (int rankIndex = 0; rankIndex < MaxFigures; rankIndex++)
            {
                if (rankIndex >= visible)
                {
                    DropFigure(rankIndex, rankIndex < previous, dt);
                    continue;
                }
                int i = _figureAtRank[rankIndex];
                var sr = _figs[i];
                Vector2 slot = _slots[rankIndex];
                float depth = Mathf.Clamp01(0.5f - slot.y * 0.3f);
                var target = new Vector2(center + slot.x * width - _bank * depth * 0.49f, _squadY + slot.y);
                if (rankIndex >= previous)
                {
                    sr.gameObject.SetActive(true);
                    float share = (rankIndex * 7 % 20) / 20f;
                    bool rig = share < _marchStats.HeavyShare * 0.45f;
                    bool brawler = !rig && share < _marchStats.HeavyShare * 0.45f + _marchStats.MeleeShare;
                    sr.sprite = rig ? _sprRig : (brawler ? _sprBrawl : _sprMarks);
                    // Survivors read at phone size: ~20% taller than before, still inside the road.
                    float height = (rig ? 1.07f : brawler ? 0.9f : 1.17f) * UnitScale;
                    Vector3 size = sr.sprite.bounds.size;
                    float unit = height / size.y;
                    sr.transform.localScale = Vector3.one * unit;
                    sr.flipX = rankIndex % 2 == 0 && !rig;
                    LaneRim.Fit(sr, _shoulderLights[i], unit, LaneRim.SquadLift, LaneRim.SquadWrap, LaneRim.Squad);
                    var feet = _figShadows[i];
                    feet.transform.localPosition = new Vector3(0f, size.y * 0.02f, 0f);
                    feet.transform.localScale = new Vector3(size.x * (rig ? 0.95f : 0.82f), size.x * 0.3f, 1f);
                    feet.color = new Color(1f, 1f, 1f, 0.7f);
                    _marchPoses[i].Leaving = 0f;
                    _marchPoses[i].FallSide = 0f;
                    _marchPoses[i].FromRank = MarchRanks[rankIndex];
                    _marchPoses[i].Joining = initial ? 0f : 0.74f + ((rankIndex - previous) / 2 % 4) * 0.045f;
                    _figPos[rankIndex] = initial ? target : new Vector2(center + slot.x * 0.16f, _squadY - 1.7f);
                }
                var cur = Vector2.Lerp(_figPos[rankIndex], target, Mathf.Lerp(frontFollow, rearFollow, depth));
                _figPos[rankIndex] = cur;
                // Keep the old aim coordinates above. Only the rendered ranks fan out.
                ref MarchPose pose = ref _marchPoses[i];
                var rank = hold > 0f ? Vector2.Lerp(MarchRanks[rankIndex], pose.FromRank, hold) : MarchRanks[rankIndex];
                var offset = Vector2.Scale(rank, pitch);
                float back = Mathf.Clamp01(0.5f - rank.y * 0.125f);
                offset.x -= _bank * back * 0.36f;
                offset.y -= Mathf.Abs(offset.x) * 0.075f;
                var goal = origin + offset;
                pose.Feet = rankIndex >= previous ? goal : Vector2.Lerp(pose.Feet, goal, Mathf.Lerp(frontFollow, rearFollow, back));

                Vector2 draw = pose.Feet;
                float join = 0f;
                if (pose.Joining > 0f)
                {
                    pose.Joining = Mathf.Max(0f, pose.Joining - dt);
                    join = Mathf.Clamp01(pose.Joining * 2.35f);
                    float enter = Mathf.SmoothStep(0f, 1f, (pose.Joining - 0.31f) / 0.43f);
                    draw.x -= offset.x * enter * 0.48f;
                    draw.y -= enter * 1.25f;
                }
                float step = sr.sprite == _sprRig ? 0f : Mathf.Sin(stride + rankIndex * 2.4f);
                sr.transform.SetPositionAndRotation(new Vector3(draw.x, draw.y + Mathf.Abs(step) * 0.067f, 0),
                    Quaternion.Euler(0f, 0f, angle + step * 2.8f));
                int order = Mathf.RoundToInt(-draw.y * 100);
                sr.sortingOrder = order;
                sr.color = Color.Lerp(cloth, new Color(0.73f, 1f, 0.74f), join);
                var rimLight = _shoulderLights[i];
                rimLight.sortingOrder = LaneRim.SquadOrder;
                rimLight.color = Color.Lerp(LaneRim.Squad, LaneRim.SquadJoin, join);
            }
            if (_shieldT > 0 && Random.value < 0.3f) Fx.I.Ring(SquadPos + Vector2.up * 0.4f, new Color(0.4f, 0.7f, 1f), CrowdRadius * 2, CrowdRadius * 2.4f, 0.3f);
            UpdateLaneLights(dt, origin, span, visible);
        }

        // Visual only: formation contact shadow plus a flashlight beam that swings toward the current aim point.
        void UpdateLaneLights(float dt, Vector2 origin, Vector2 span, int visible)
        {
            if (_squadShadow == null || _aimLight == null) return;
            _squadShadow.enabled = visible > 0;
            if (visible > 0)
            {
                _squadShadow.transform.position = new Vector3(origin.x, origin.y - 0.1f, 0f);
                _squadShadow.transform.localScale = new Vector3(span.x * 2f + 1.5f, span.y * 2f + 1.1f, 1f);
            }

            var mode = Weapons[_weapon].Mode;
            bool aimed = _aimHasTarget && mode != WeaponMode.Flame && mode != WeaponMode.Beam;
            var from = new Vector2(origin.x, origin.y + span.y + 0.6f);
            var to = aimed ? _aimFocus : new Vector2(origin.x, from.y + 7.5f);
            var d = to - from;
            float len = Mathf.Clamp(d.magnitude, 4f, 10.5f);
            float ang = d.sqrMagnitude > 0.01f ? Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg - 90f : 0f;
            ang = Mathf.Clamp(Mathf.DeltaAngle(0f, ang), -38f, 38f);
            float k = 1f - Mathf.Exp(-dt * 7f);
            _aimAngle = Mathf.LerpAngle(_aimAngle, ang, k);
            _aimLen = Mathf.Lerp(_aimLen, len, k);
            _aimFade = Mathf.MoveTowards(_aimFade, _over || visible == 0 ? 0f : aimed ? 1f : 0.6f, dt * 2.5f);
            _aimLight.enabled = _aimFade > 0.01f;
            if (!_aimLight.enabled) return;
            var rot = Quaternion.Euler(0f, 0f, _aimAngle);
            var center = from + (Vector2)(rot * Vector3.up) * (_aimLen * 0.5f);
            _aimLight.transform.SetPositionAndRotation(new Vector3(center.x, center.y, 0f), rot);
            _aimLight.transform.localScale = new Vector3(2.4f + span.x * 0.7f, _aimLen * 1.15f, 1f);
            _aimLight.color = new Color(0.95f, 0.9f, 0.8f, 0.15f * _aimFade);
        }

        Bullet NextBullet()
        {
            int n = _bullets.Count;
            for (int k = 0; k < n; k++)
            {
                int idx = (_bulletCursor + k) % n;
                if (!_bullets[idx].Active) { _bulletCursor = (idx + 1) % n; return _bullets[idx]; }
            }
            return null;
        }

        // ---------- Firing ----------
        void Fire(float dt)
        {
            var w = Weapons[_weapon];
            float fr = _fireRate * (_warcryT > 0 ? 2f : 1f) * (_frenzyT > 0 ? 1f + FrenzyPercent / 100f : 1f) * (_combo != null ? _combo.FireRateBonus : 1f);
            if (w.Mode == WeaponMode.Minigun)
            {
                bool hasTarget = false;
                float topCheck = _squadY + w.Range * _range;
                for (int i = 0; i < _zombies.Count; i++) if (_zombies[i].Hp > 0 && _zombies[i].T.position.y <= topCheck && _zombies[i].T.position.y >= _squadY - 1f) { hasTarget = true; break; }
                _minigunSpin = hasTarget ? Mathf.Min(1f, _minigunSpin + dt * 0.65f) : Mathf.Max(0f, _minigunSpin - dt * 0.9f);
                fr *= 1f + 0.8f * _minigunSpin;
            }
            else _minigunSpin = 0f;

            float dps = Mathf.Max(1, _soldiers) * w.Dps * _damage * _baseDmg * fr;
            if (w.Mode == WeaponMode.Flame)
            {
                if (_reticle) _reticle.enabled = false;
                // Cone of fire in front of the squad: continuous damage to anything in range.
                float range = w.Range * _range, halfW = CrowdRadius * 0.9f + 0.6f;
                float top = _squadY + range;
                _flameAcc += dt * 70f;
                while (_flameAcc > 1)
                {
                    _flameAcc--;
                    int idx = Random.Range(0, Mathf.Min(MaxFigures, Mathf.CeilToInt(_soldiers)));
                    var from = _figPos[Mathf.Clamp(idx, 0, MaxFigures - 1)] + Vector2.up * 0.7f;
                    var to = new Vector2(_squadX + Random.Range(-halfW, halfW), top - Random.Range(0, 1.5f));
                    Fx.I.FlameJet(from, to);
                }
                float per = dps * dt;
                foreach (var z in _zombies) if (z.Hp > 0 && z.T.position.y < top && z.T.position.y > _squadY - 0.6f && Mathf.Abs(z.T.position.x - _squadX) < halfW + z.Radius) Damage(z, per, true, true);
                foreach (var c in _crates) if (c.Hp > 0 && c.T.position.y < top && c.T.position.y > _squadY - 0.6f && Mathf.Abs(c.T.position.x - _squadX) < halfW + 0.8f) DamageCrate(c, per);
                foreach (var b in _barrels) if (!b.Detonated && b.T != null && b.T.position.y < top && b.T.position.y > _squadY - 0.6f && Mathf.Abs(b.T.position.x - _squadX) < halfW + 0.7f) DamageBarrel(b, per);
                foreach (var g in _gates) if (!g.Used && !g.Support && g.T.position.y < top && g.T.position.y > _squadY - 0.6f) DamageGate(_squadX < 0 ? g.L : g.R, per);
                Sfx.I.Play("spit", 0.15f, 0.3f, 0.12f);
                return;
            }
            if (w.Mode == WeaponMode.Beam)
            {
                if (_reticle) _reticle.enabled = false;
                float range = w.Range * _range;
                float top = _squadY + range;
                float halfW = 0.85f + CrowdRadius * 0.25f;
                _beamFxAcc += dt * 24f;
                if (_beamFxAcc >= 1f)
                {
                    _beamFxAcc = 0f;
                    Fx.I.Beam(SquadPos + Vector2.up * 0.8f, range, halfW * 1.4f, w.Col);
                }
                float per = dps * dt;
                foreach (var z in _zombies) if (z.Hp > 0 && z.T.position.y < top && z.T.position.y > _squadY - 0.5f && Mathf.Abs(z.T.position.x - _squadX) < halfW + z.Radius) Damage(z, per, true, true);
                foreach (var c in _crates) if (c.Hp > 0 && c.T.position.y < top && c.T.position.y > _squadY - 0.5f && Mathf.Abs(c.T.position.x - _squadX) < halfW + 0.7f) DamageCrate(c, per);
                foreach (var b in _barrels) if (!b.Detonated && b.T != null && b.T.position.y < top && b.T.position.y > _squadY - 0.5f && Mathf.Abs(b.T.position.x - _squadX) < halfW + 0.7f) DamageBarrel(b, per);
                foreach (var g in _gates) if (!g.Used && !g.Support && g.T.position.y < top && g.T.position.y > _squadY - 0.5f) DamageGate(_squadX < 0 ? g.L : g.R, per);
                Sfx.I.Play("laser", 0.18f, 0.08f, 0.14f);
                return;
            }
            // Rotate early automatic fire through smaller groups. The same total
            // damage is spread over the interval so steering can redirect the next group.
            int groups = w.Mode == WeaponMode.Standard && w.Tier <= 2 && _soldiers >= 6f ? 3 : 1;
            _fireAcc = Mathf.Min(_fireAcc + w.Shots * fr * groups * dt, 2f);
            if (_fireAcc < 1) return;
            _fireAcc -= 1;
            var focus = PickFocus(w.Range * _range);
            int vis = Mathf.Clamp(Mathf.CeilToInt(_soldiers), 1, MaxFigures);
            float volleyDmg = dps / (w.Shots * fr * groups);

            if (w.Mode == WeaponMode.Grenade)
            {
                int shells = Mathf.Clamp(vis / 8 + 1, 1, 4);
                float each = volleyDmg / shells;
                for (int s = 0; s < shells; s++)
                {
                    var from = _figPos[(s * 5) % vis] + Vector2.up * 0.8f;
                    var to = focus + Random.insideUnitCircle * (shells > 1 ? 0.75f : 0.2f);
                    float dur = Fx.I.Lob(from, to, w.Col, 0.42f);
                    StartCoroutine(DelayedGrenade(dur, to, each, w.Splash));
                }
                Sfx.I.Play("shotgun", 0.3f, 0.15f, 0.05f);
                return;
            }

            if (w.Mode == WeaponMode.Arc)
            {
                FireArc(focus, volleyDmg, w.ChainCount, w.Col, vis);
                return;
            }

            int desired;
            if (w.Mode == WeaponMode.Shotgun) desired = Mathf.Min(w.Pellets * Mathf.Clamp(vis / 6 + 1, 1, 3), 20);
            else if (w.Mode == WeaponMode.Rail) desired = Mathf.Clamp(vis / 5 + 1, 1, 6);
            else desired = w.Splash > 0 ? Mathf.Max(1, vis / 4) : (Mathf.Min(vis, 18) + groups - 1) / groups;

            int freeCount = 0;
            for (int i = 0; i < _bullets.Count; i++) if (!_bullets[i].Active) { freeCount++; if (freeCount >= desired) break; }
            int rounds = Mathf.Min(desired, freeCount);
            if (rounds <= 0) return;
            float dmg = volleyDmg / rounds;
            for (int r = 0; r < rounds; r++)
            {
                var b = NextBullet();
                if (b == null) break;
                int source = (_shooter + (rounds <= vis ? r * vis / rounds : r)) % vis;
                var from = _figPos[source] + new Vector2(0, 1.03f);
                Vector2 dir;
                float dist;
                if (w.Mode == WeaponMode.Shotgun)
                {
                    Vector2 baseDir = (focus - from).normalized;
                    float spread = ((r % Mathf.Max(1, w.Pellets)) / (float)Mathf.Max(1, w.Pellets - 1) - 0.5f) * w.SpreadDeg + Random.Range(-3f, 3f);
                    dir = (Vector2)(Quaternion.Euler(0, 0, spread) * baseDir);
                    dist = w.Range * _range;
                }
                else
                {
                    var aim = focus + Random.insideUnitCircle * (w.Splash > 0 || w.Mode == WeaponMode.Rail ? 0.15f : 0.35f);
                    dir = (aim - from).normalized;
                    dist = w.Mode == WeaponMode.Rail ? w.Range * _range : Vector2.Distance(from, aim);
                }
                b.Active = true; b.T.gameObject.SetActive(true);
                b.Pos = from;
                b.T.position = from;
                b.Vel = dir * w.Speed;
                b.Dmg = dmg; b.Life = (dist + 1.2f) / w.Speed; b.Pierce = w.Pierce; b.Splash = w.Splash; b.Knockback = w.Knockback;
                if (w.Pierce > 0) b.Hit.Clear();
                bool rocket = w.Splash > 0;
                bool rail = w.Mode == WeaponMode.Rail;
                // Slim, slightly amber tracers stay as individual rounds instead of blooming into white bars.
                b.Sr.color = rocket ? w.Col : new Color(w.Col.r, w.Col.g * 0.9f, w.Col.b * 0.72f, 0.8f);
                b.Sr.sprite = rocket ? Art.Glow : Art.Streak;
                b.Sr.sharedMaterial = rocket ? Art.AdditiveHot : _tracerMat;
                b.Sr.sortingOrder = rocket ? 30000 : TracerOrder;
                b.T.localScale = rocket ? new Vector3(0.45f, 0.45f, 1) : rail ? new Vector3(1.4f, 0.15f, 1) : new Vector3(0.44f + w.Speed * 0.011f, 0.095f, 1);
                b.T.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
                // Cap stacked flashes per volley so pellets from one rank never sum into a white blob over the squad.
                if (r < Mathf.Min(3, 6 / groups)) Fx.I.MuzzleFlash(from, dir);
            }
            _shooter = (_shooter + 1) % vis;
            string sfxKey = w.Mode == WeaponMode.Shotgun ? "shotgun" : w.Mode == WeaponMode.Rail ? "laser" : w.Splash > 0 ? "boom" : w.Tier >= 3 ? "mg" : "shot";
            Sfx.I.Play(sfxKey, w.Splash > 0 ? 0.3f : 0.4f, 0.12f, 0.03f);
            CameraRig.I.Shake(0.015f * Mathf.Min(rounds, 20) / 20f);
        }

        IEnumerator DelayedGrenade(float delay, Vector2 at, float dmg, float radius)
        {
            yield return new WaitForSeconds(delay);
            if (_over) yield break;
            Splash(at, dmg, radius);
        }

        void FireArc(Vector2 focus, float dmg, int chains, Color col, int vis)
        {
            var from = _figPos[Random.Range(0, vis)] + Vector2.up * 0.8f;
            Zombie primary = null; float bestD = 2.6f;
            foreach (var z in _zombies)
            {
                if (z.Hp <= 0 || z.T == null) continue;
                float d = Vector2.Distance((Vector2)z.T.position + Vector2.up * z.Height * 0.45f, focus);
                if (d < bestD) { bestD = d; primary = z; }
            }
            if (primary != null)
            {
                Vector2 p0 = (Vector2)primary.T.position + Vector2.up * primary.Height * 0.45f;
                Fx.I.LightningArc(from, p0, col);
                Damage(primary, dmg, false, true);
                var hit = new HashSet<Zombie> { primary };
                Vector2 cur = p0;
                float chainDmg = dmg * 0.72f;
                for (int c = 0; c < chains; c++)
                {
                    Zombie next = null; float nd = 4.2f;
                    foreach (var z in _zombies)
                    {
                        if (z.Hp <= 0 || z.T == null || hit.Contains(z)) continue;
                        float d = Vector2.Distance((Vector2)z.T.position + Vector2.up * z.Height * 0.45f, cur);
                        if (d < nd) { nd = d; next = z; }
                    }
                    if (next == null) break;
                    hit.Add(next);
                    Vector2 pn = (Vector2)next.T.position + Vector2.up * next.Height * 0.45f;
                    Fx.I.LightningArc(cur, pn, col);
                    Damage(next, chainDmg, false, true);
                    cur = pn;
                    chainDmg *= 0.8f;
                }
            }
            else
            {
                Fx.I.LightningArc(from, focus, col);
                foreach (var b in _barrels) if (!b.Detonated && b.T != null && Vector2.Distance(b.T.position, focus) < 1.8f) { DamageBarrel(b, dmg); break; }
                foreach (var c in _crates) if (c.Hp > 0 && Vector2.Distance(c.T.position, focus) < 1.8f) { DamageCrate(c, dmg); break; }
                foreach (var g in _gates) if (!g.Used && !g.Support && Mathf.Abs(g.T.position.y - focus.y) < 1.1f) { DamageGate(focus.x < 0 ? g.L : g.R, dmg); break; }
            }
            Sfx.I.Play("arc", 0.35f, 0.15f, 0.04f);
        }

        SpriteRenderer _reticle;

        /// <summary>Choose where the whole squad aims: closest threat in the lane, else a crate/gate ahead, else straight up the road.</summary>
        Vector2 PickFocus(float range)
        {
            float top = _squadY + range;
            float best = float.MaxValue; Vector2? pick = null;
            foreach (var z in _zombies)
            {
                if (z.Hp <= 0) continue;
                Vector2 p = (Vector2)z.T.position + new Vector2(0, z.Height * 0.45f);
                if (p.y > top || p.y < _squadY - 1.0f) continue;
                float dx = Mathf.Abs(p.x - _squadX), dy = Mathf.Max(0f, p.y - _squadY);
                float score = dy + dx * 2.2f - (dy < 5 ? 4 : 0) - (z.Boss ? 2 : 0) - (z.Kind == "brute" ? 1 : 0);
                if (score < best) { best = score; pick = p; }
            }
            foreach (var b in _barrels)
            {
                if (b.Detonated || b.T == null) continue;
                Vector2 p = (Vector2)b.T.position + new Vector2(0, 0.5f);
                if (p.y > top || p.y < _squadY) continue;
                float dx = Mathf.Abs(p.x - _squadX), dy = p.y - _squadY;
                float score = dy + dx * 2.0f - (dx < 1.6f ? 3.5f : 0f);
                if (score < best) { best = score; pick = p; }
            }
            foreach (var c in _crates)
            {
                if (c.Hp <= 0) continue;
                // Once committed, steer across to focus the other upgrade. Incidental hits still count.
                if (c.Reward == Reward.Weapon && !CombatTuning.CanFocusUpgrade(_squadX, c.Pos.x)) continue;
                Vector2 p = (Vector2)c.T.position + new Vector2(0, 0.5f);
                if (p.y > top || p.y < _squadY) continue;
                float dx = Mathf.Abs(p.x - _squadX), dy = p.y - _squadY;
                float score = dy + dx * 2.2f - (dx < 1.8f ? 3 : 0) + 1;
                if (score < best) { best = score; pick = p; }
            }
            foreach (var g in _gates)
            {
                if (g.Used || g.Support) continue;
                Vector2 p = new Vector2(_squadX < 0 ? (g.L.X0 + g.L.X1) / 2 : (g.R.X0 + g.R.X1) / 2, g.T.position.y);
                if (p.y > top || p.y < _squadY) continue;
                float score = (p.y - _squadY) + 2;
                if (score < best) { best = score; pick = p; }
            }
            var target = pick ?? new Vector2(_squadX, _squadY + range * 0.85f);
            _aimHasTarget = pick.HasValue; _aimFocus = target;
            if (_reticle)
            {
                _reticle.enabled = pick.HasValue;
                _reticle.transform.position = target;
                _reticle.color = new Color(1f, 0.55f, 0.2f, 0.48f);
            }
            return target;
        }

        void UpdateBullets(float dt)
        {
            float maxY = Mathf.Max(16f, _squadY + Weapons[_weapon].Range * _range + 2f);
            for (int bi = 0; bi < _bullets.Count; bi++)
            {
                var b = _bullets[bi];
                if (!b.Active) continue;
                b.Pos += b.Vel * dt;
                b.T.position = new Vector3(b.Pos.x, b.Pos.y, 0);
                b.Life -= dt;
                Vector2 p = b.Pos;
                if (b.Splash > 0 && Random.value < 0.5f) Fx.I.Glow(p, new Color(0.5f, 0.45f, 0.4f), 0.4f, 0.4f);
                bool consumed = false;
                bool piercing = b.Pierce > 0;
                for (int zi = 0; zi < _zombies.Count; zi++)
                {
                    var z = _zombies[zi];
                    if (z.Hp <= 0) continue;
                    float zcy = z.Pos.y + z.Height * 0.45f;
                    if (Mathf.Abs(p.y - zcy) >= z.Height * 0.5f) continue;
                    if (Mathf.Abs(p.x - z.Pos.x) >= z.Radius + 0.12f) continue;
                    if (piercing && b.Hit.Contains(z)) continue;
                    if (piercing) b.Hit.Add(z);
                    if (b.Splash > 0) { Splash(p, b.Dmg, b.Splash); consumed = true; break; }
                    Damage(z, b.Dmg, false, piercing);
                    if (b.Knockback > 0 && !z.Boss && z.Hp > 0 && z.T != null) { z.Pos.y += b.Knockback; z.T.position = new Vector3(z.Pos.x, z.Pos.y, 0); }
                    Fx.I.Sparks(p, 1, new Color(1, 0.8f, 0.4f));
                    if (b.Pierce-- <= 0) { consumed = true; break; }
                }
                if (!consumed)
                    for (int bri = 0; bri < _barrels.Count; bri++)
                    {
                        var br = _barrels[bri];
                        if (br.Detonated || br.T == null) continue;
                        Vector2 bc = br.T.position;
                        if (Mathf.Abs(p.x - bc.x) < 0.72f && p.y > bc.y - 0.2f && p.y < bc.y + 1.1f)
                        {
                            if (b.Splash > 0) Splash(p, b.Dmg, b.Splash); else DamageBarrel(br, b.Dmg);
                            Fx.I.Sparks(p, 3, new Color(1, 0.6f, 0.2f));
                            consumed = true; break;
                        }
                    }
                if (!consumed)
                    for (int ci = 0; ci < _crates.Count; ci++)
                    {
                        var c = _crates[ci];
                        if (c.Hp <= 0) continue;
                        Vector2 cc = c.Pos;
                        if (Mathf.Abs(p.x - cc.x) < 0.85f && p.y > cc.y - 0.2f && p.y < cc.y + 1.2f)
                        {
                            if (b.Splash > 0) Splash(p, b.Dmg, b.Splash); else DamageCrate(c, b.Dmg);
                            Fx.I.Sparks(p, 2, new Color(1, 0.85f, 0.5f));
                            consumed = true; break;
                        }
                    }
                if (!consumed)
                    for (int gi = 0; gi < _gates.Count; gi++)
                    {
                        var g = _gates[gi];
                        if (g.Used || g.Support) continue;
                        if (Mathf.Abs(p.y - g.T.position.y) < 0.6f)
                        {
                            DamageGate(p.x < 0 ? g.L : g.R, b.Dmg);
                            consumed = true; break;
                        }
                    }
                if (consumed || b.Life <= 0 || p.y > maxY) { b.Active = false; b.T.gameObject.SetActive(false); }
            }
        }

        void Splash(Vector2 p, float dmg, float radius)
        {
            Fx.I.Explosion(p, 0.7f, new Color(1f, 0.55f, 0.2f));
            Sfx.I.Play("boom", 0.35f, 0.2f, 0.08f);
            foreach (var z in _zombies) if (z.Hp > 0 && z.T != null && Vector2.Distance(z.T.position, p) < radius + z.Radius) Damage(z, dmg, false, true);
            foreach (var b in _barrels) if (!b.Detonated && b.T != null && Vector2.Distance(b.T.position, p) < radius + 0.7f) DamageBarrel(b, dmg);
            foreach (var c in _crates) if (c.Hp > 0 && c.T != null && Vector2.Distance(c.T.position, p) < radius + 0.8f) DamageCrate(c, dmg);
        }

        void DamageBarrel(Barrel b, float dmg)
        {
            if (b.Detonated || b.T == null) return;
            b.Hp -= dmg; b.Flash = 1f;
            if (b.Hp <= 0) DetonateBarrel(b);
        }

        void DetonateBarrel(Barrel b)
        {
            if (b.Detonated || b.T == null) return;
            b.Detonated = true;
            Vector2 pos = b.T.position;
            Destroy(b.T.gameObject);
            Fx.I.Explosion(pos, 2.2f, Art.Orange);
            Fx.I.Ring(pos, Art.Orange, 0.5f, 7.2f, 0.4f);
            CameraRig.I.Shake(0.45f);
            CameraRig.I.HitStop(0.045f);
            Sfx.I.Play("boom", 0.9f, 0.12f);
            float blastDmg = 350f * HpMult;
            foreach (var z in _zombies)
                if (z.Hp > 0 && z.T != null && Vector2.Distance(z.T.position, pos) < 3.6f + z.Radius)
                    Damage(z, z.Boss ? Mathf.Min(blastDmg, z.MaxHp * 0.10f) : blastDmg, true, true);
            foreach (var other in _barrels)
                if (!other.Detonated && other.T != null && Vector2.Distance(other.T.position, pos) < 3.6f)
                    StartCoroutine(ChainBarrel(other, 0.12f));
        }

        IEnumerator ChainBarrel(Barrel other, float delay)
        {
            yield return new WaitForSeconds(delay);
            if (!_over && other != null && !other.Detonated && other.T != null) DetonateBarrel(other);
        }

        void UpdateBarrels(float dt, float scroll)
        {
            for (int i = _barrels.Count - 1; i >= 0; i--)
            {
                var b = _barrels[i];
                if (b.Detonated || b.T == null) { _barrels.RemoveAt(i); continue; }
                b.T.position += Vector3.down * scroll * dt;
                b.Flash = Mathf.Max(0, b.Flash - dt * 8);
                float pulse = 0.88f + 0.12f * Mathf.Sin(Time.time * 8f + i);
                b.Sr.color = Color.Lerp(b.BaseTint * pulse, Color.white, b.Flash);
                b.Sr.sortingOrder = Mathf.RoundToInt(-b.T.position.y * 100);
                if (b.T.position.y < DespawnY) { Destroy(b.T.gameObject); _barrels.RemoveAt(i); }
            }
        }

        // ---------- Damage ----------
        void Damage(Zombie z, float dmg, bool burn, bool ignoreArmor = false)
        {
            if (z.Hp <= 0 || z.T == null) return;
            if (Db.Units.TryGetValue(z.Kind, out var zDef))
                dmg *= _marchStats.CounterMultAgainst(zDef.Class);
            if (z.Kind == "shielder" && !ignoreArmor && !burn)
            {
                dmg *= 0.4f;
                Fx.I.Sparks((Vector2)z.T.position + Vector2.up * 0.7f, 2, new Color(0.6f, 0.85f, 1f));
            }
            float critChance = _armory.CritChance + _marchStats.CritBonus;
            if (!burn && critChance > 0f && Random.value < critChance)
            {
                dmg *= 2f;
                Vector2 cp = (Vector2)z.T.position + Vector2.up * (z.Height * 0.75f);
                Fx.I.Sparks(cp, 4, new Color(1f, 0.92f, 0.3f));
                if ((z.Boss || dmg > z.MaxHp * 0.3f) && Time.time >= _nextCritLabel)
                {
                    _nextCritLabel = Time.time + 0.78f;
                    cp.x = Mathf.Clamp(cp.x, -2.3f, 3.6f);
                    Fx.I.Number(cp + Vector2.up * 0.55f, "CRIT", new Color(1f, 0.92f, 0.25f), 0.78f);
                }
            }
            z.Hp -= dmg;
            // A brief light at contact reads on dark sprites. Glow uses the FX pool and no RNG.
            if (!burn && (z.Flash <= 0f || z.Hp <= 0f))
                Fx.I.Glow(z.Pos + Vector2.up * (z.Height * 0.52f), new Color(1f, 0.56f, 0.18f, 0.8f),
                    z.Hp <= 0f ? 2.1f : 1.2f, 0.11f);
            z.Flash = 1f;
            if (burn && Random.value < 0.15f) Fx.I.Fire((Vector2)z.T.position + Vector2.up * 0.3f, 0.3f);
            if (z.Hp > 0) return;
            z.Hp = 0;
            _kills++;
            if (!z.Boss) _killsByKind[z.Kind] = (_killsByKind.TryGetValue(z.Kind, out int kc) ? kc : 0) + 1;
            float mult = _combo != null ? _combo.Kill() : 1f;
            _ultBar?.AddEnergy((z.Boss ? 0 : z.Kind == "brute" || z.Elite ? 6 : 1.6f) * mult);
            if (!_striking && _strike != null) _strike.AddKill((z.Boss ? 0 : z.Kind == "brute" || z.Elite ? 5f : 1.2f) * mult);
            Vector2 pos = z.T.position;
            var col = new Color(0.65f, 0.82f, 0.2f);
            Fx.I.Blood(pos + Vector2.up * z.Height * 0.4f, z.Kind == "brute" || z.Elite ? 18 : 8, col);
            Fx.I.Decal(pos, new Color(0.2f, 0.28f, 0.08f, 0.6f), z.Kind == "brute" || z.Elite ? 1.4f : 0.7f);
            if (z.Kind == "brute") { Fx.I.Ring(pos, new Color(1, 0.8f, 0.6f), 0.4f, 2.5f, 0.3f); CameraRig.I.Shake(0.1f); }
            if (z.Kind == "bloater")
            {
                Fx.I.Explosion(pos + Vector2.up * 0.5f, 1.35f, Art.Acid);
                Sfx.I.Play("boom", 0.55f, 0.2f, 0.06f);
                CameraRig.I.Shake(0.18f);
                float blast = z.MaxHp * 1.4f;
                foreach (var other in _zombies)
                    if (other != z && other.Hp > 0 && other.T != null && Vector2.Distance(other.T.position, pos) < 2.4f + other.Radius)
                        Damage(other, blast, false, true);
                if (Vector2.Distance(SquadPos, pos) < 2.0f + CrowdRadius * 0.4f) LoseSoldiers(4, pos);
            }
            if (z.Elite)
            {
                bool dmgReward = Random.value < 0.5f;
                if (dmgReward) _damage *= 1.15f;
                else _ultBar?.AddEnergy(40);
                Fx.I.Ring(pos, Art.Orange, 0.5f, 4.5f, 0.45f);
                Fx.I.Number(pos + Vector2.up * 2.2f, dmgReward ? "ELITE DOWN! +15% DMG" : "ELITE DOWN! +40 ENERGY", Art.Orange, 1.45f);
                Sfx.I.Play("combo", 0.8f, 0);
            }
            if (z.Boss)
            {
                Fx.I.Explosion(pos + Vector2.up * 2, 2.5f, new Color(1f, 0.5f, 0.2f));
                CameraRig.I.Shake(0.8f);
                CameraRig.I.HitStop(0.06f);
                Sfx.I.Play("boom", 1f, 0);
                _bossBar.fillAmount = 0f;
                _bossPanel.gameObject.SetActive(false);
                if (_endless)
                {
                    _endlessBosses++;
                    _bossSpawned = false;
                    _boss = null;
                    AddSoldiers(10);
                    _damage *= 1.15f;
                    StartCoroutine(BannerRoutine($"ALPHA #{_endlessBosses} DOWN!", Art.Orange, 1.2f));
                    SpawnCrateRow(_level.Level + _endlessBosses * 2, true);
                }
                else _bossDead = true;
            }
            z.Dying = true; z.DeathT = 0f; z.DeathDir = Random.value < 0.5f ? -1f : 1f;
            z.DeathDist = _dist;
            z.Sr.color = Color.white;
            if (z.Shadow != null) z.Shadow.enabled = false;
            if (z.Aura != null) z.Aura.enabled = false;
            LaneRim.Hide(z.Rim, z.Foot);
            _dyingZombies.Add(z);
        }

        void DamageCrate(Crate c, float dmg)
        {
            c.Hp -= dmg; c.Flash = 1f;
            c.Label.SetText("{0}", Mathf.CeilToInt(Mathf.Max(0, c.Hp)));
            if (c.Hp > 0) return;
            ApplyReward(c.Reward, c.T.position, c.WeaponIndex);
            Fx.I.Explosion((Vector2)c.T.position + Vector2.up * 0.5f, 0.8f, RewardInfo[c.Reward].col);
            for (int i = 0; i < 12; i++) Fx.I.Debris((Vector2)c.T.position + Vector2.up * 0.5f, new Color(0.45f, 0.32f, 0.2f));
            Sfx.I.Play("boom", 0.5f, 0.1f);
            Destroy(c.T.gameObject);
        }

        void DamageGate(GateHalf h, float dmg)
        {
            if (h.Op == 'F' || h.Op == 'S' || (h.Op == 'x' && h.Value >= 5)) return;
            // A multiplier needs sustained focus. Fixed thresholds make the payoff predictable.
            h.Acc += dmg;
            float per = (h.Op == 'x' ? 192f : 16f) * HpMult;
            int steps = Mathf.FloorToInt(h.Acc / per);
            if (steps <= 0) return;
            h.Acc -= steps * per;
            if (h.Op == '-')
            {
                if (steps < h.Value) h.Value -= steps;
                else { h.Op = '+'; h.Value = steps - h.Value + 1; }
            }
            else if (h.Op == '+') h.Value += steps;
            else h.Value = Mathf.Min(5, h.Value + steps);
            RefreshHalf(h);
            h.Text.transform.localScale = Vector3.one * 1.12f;
        }

        void RefreshUpgrade(Crate c)
        {
            if (!c.Upgrade || _weapon == 0 || Weapons[c.WeaponIndex].Tier > Weapons[_weapon].Tier) return;
            // A second crate of the same tier grants damage instead of replacing the loadout.
            c.Upgrade.text = "+20% DMG";
            c.Upgrade.color = RewardInfo[Reward.Weapon].col;
            c.Upgrade.GetComponent<Follow>().Init(c.T, new Vector3(0, 1.8f, 0), bob: true);
            c.Icon.gameObject.SetActive(false);
        }

        void ApplyReward(Reward r, Vector2 pos, int weaponIndex = -1)
        {
            string txt = RewardInfo[r].label;
            switch (r)
            {
                case Reward.Weapon:
                    int target = weaponIndex >= 0 && weaponIndex < Weapons.Length ? weaponIndex : Mathf.Min(_weapon + 1, Weapons.Length - 1);
                    if (Weapons[target].Tier > Weapons[_weapon].Tier || _weapon == 0)
                    {
                        _weapon = target;
                        foreach (var crate in _crates) if (crate.Hp > 0) RefreshUpgrade(crate);
                        txt = Weapons[_weapon].Name.ToUpperInvariant() + "!";
                        _weaponIcon.rectTransform.localScale = Vector3.one * 1.35f;
                    }
                    else
                    {
                        _damage *= 1.2f;
                        txt = "+20% DAMAGE!";
                    }
                    break;
                case Reward.FireRate: _fireRate *= 1.25f; break;
                case Reward.Damage: _damage *= 1.25f; break;
                case Reward.Armor: _armor = Mathf.Min(0.6f, _armor + 0.15f); break;
                case Reward.Range: _range *= 1.3f; break;
                case Reward.Soldiers: { int add = Mathf.RoundToInt(6 + _level.Level * 1.5f); AddSoldiers(add); txt = $"+{add} SOLDIERS"; break; }
                case Reward.Energy: _ultBar?.AddEnergy(50); break;
            }
            // Long pickup names need the width of the road, even at the outer crate.
            float rewardY = Mathf.Min(5.6f, pos.y + 1.5f);
            foreach (var gate in _gates)
            {
                if (gate.Used || Mathf.Abs(rewardY - gate.T.position.y) > 1.6f) continue;
                // Separate the rising reward from the descending choice before their paths cross.
                if (gate.T.position.y < 4f) rewardY = gate.T.position.y + 1.6f;
            }
            Fx.I.Number(new Vector2(0, rewardY), txt, RewardInfo[r].col, 1.04f);
            Sfx.I.Play("ult", 0.4f, 0.1f);
        }

        void AddSoldiers(float n)
        {
            _soldiers = Mathf.Min(_soldiers + n, 999);
            _peak = Mathf.Max(_peak, _soldiers);
        }

        void LoseSoldiers(float n, Vector2 at)
        {
            if (_shieldT > 0) { Fx.I.Ring(at, new Color(0.4f, 0.7f, 1f), 0.4f, 1.6f, 0.3f); return; }
            n *= 1 - _armor;
            int before = Mathf.CeilToInt(_soldiers);
            _soldiers = Mathf.Max(0f, _soldiers - n);
            if (_pendingLoss <= 0) _lossWindow = 0.22f;
            // Match the badge when armor absorbs a fractional hit.
            _pendingLoss += before - Mathf.CeilToInt(_soldiers);
            Sfx.I.Play("hit", 0.5f, 0.2f, 0.04f);
        }

        void TickDyingZombies(float dt)
        {
            for (int i = _dyingZombies.Count - 1; i >= 0; i--)
            {
                var z = _dyingZombies[i];
                if (z.T == null) { _dyingZombies.RemoveAt(i); continue; }
                z.DeathT += dt;
                // Kick the silhouette away from the hit, then carry it down with the road.
                float t = Mathf.Clamp01(z.DeathT / 0.36f);
                float fall = t * (2f - t);
                float lift = 4f * t * (1f - t);
                var p = z.Pos + new Vector2(z.DeathDir * 0.56f * fall, lift + 0.5f * fall - (_dist - z.DeathDist));
                z.T.SetPositionAndRotation(p, Quaternion.Euler(0, 0, -z.DeathDir * 88f * fall));
                var tint = Color.Lerp(Color.white, new Color(0.46f, 0.32f, 0.32f), t);
                tint.a = 1f - Mathf.InverseLerp(0.36f, 0.72f, z.DeathT);
                z.Sr.color = tint;
                if (t >= 1f) z.Sr.sortingOrder = -27000;
                if (z.DeathT > 0.8f) { _dyingZombies.RemoveAt(i); ReturnZombie(z); }
            }
        }

        // ---------- Zombies ----------
        void UpdateZombies(float dt, float scroll)
        {
            float cr = CrowdRadius;
            for (int i = _zombies.Count - 1; i >= 0; i--)
            {
                var z = _zombies[i];
                if (z.Hp <= 0 || z.T == null)
                {
                    if (!z.Dying && z.T != null) ReturnZombie(z);
                    _zombies.RemoveAt(i);
                    continue;
                }
                var p = z.Pos;
                if (z.Boss) { UpdateBoss(z, dt); continue; }
                if (z.Flash > 0f)
                {
                    z.Flash = Mathf.Max(0f, z.Flash - dt * 8f);
                    float kick = z.Sr.flipX ? 10f : -10f;
                    z.T.rotation = Quaternion.Euler(0, 0, kick * z.Flash);
                }
                if (_empStunT > 0)
                {
                    z.Sr.color = Color.Lerp(new Color(0.45f, 0.9f, 1f), Color.white, z.Flash);
                    continue;
                }
                if (z.Kind == "howler" && p.y <= 7.2f && p.y > _squadY + 2f)
                {
                    p.y -= scroll * 0.25f * dt;
                    z.SpitT -= dt;
                    if (z.SpitT <= 0)
                    {
                        z.SpitT = 4.5f;
                        Fx.I.Ring(p + Vector2.up * 0.6f, new Color(0.85f, 0.4f, 1f), 0.4f, 3.2f, 0.45f);
                        Sfx.I.Play("growl", 0.4f, 0.35f, 0.1f);
                        SpawnZombie("shambler", p + new Vector2(-0.8f, -0.4f));
                        SpawnZombie("shambler", p + new Vector2(0.8f, -0.4f));
                    }
                }
                else if (z.Kind == "stalker" && !z.LeapStarted && p.y < 8.5f && p.y > _squadY + 1.6f)
                {
                    z.LeapStarted = true;
                    StartCoroutine(StalkerLeap(z));
                    continue;
                }
                else if (!z.LeapStarted)
                {
                    p.y -= (scroll + z.Walk) * dt;
                    if (z.Flanking)
                    {
                        p.x = Mathf.MoveTowards(p.x, Mathf.Sign(p.x) * 1.9f, 5.5f * dt);
                        z.Flanking = Mathf.Abs(p.x) > 1.9f;
                        z.SetBacklight(Mathf.InverseLerp(1.9f, RoadHalf, Mathf.Abs(p.x)));
                    }
                    else if (z.Kind == "runner")
                        p.x = Mathf.Clamp(p.x + Mathf.Sin(Time.time * 7f + z.Phase) * 1.4f * dt, -RoadHalf + 0.4f, RoadHalf - 0.4f);
                    else if (z.Kind != "spitter")
                        p.x = Mathf.MoveTowards(p.x, _squadX, (z.Kind == "brute" || z.Kind == "shielder" ? 0.3f : 0.55f) * dt * (p.y < 6 ? 1 : 0.3f));
                }
                z.Pos = p;
                z.Sr.color = Color.Lerp(z.BaseTint, Color.white, z.Flash);
                LaneRim.Tick(z.Rim, z.RimCol, z.Flash);
                float bob = Mathf.Sin(Time.time * 6f + z.Phase) * 0.04f;
                z.T.position = new Vector3(p.x, p.y + bob, 0);
                z.Sr.sortingOrder = Mathf.RoundToInt(-p.y * 100);

                if (z.Kind == "spitter" && p.y < 10.5f && p.y > _squadY + 1.8f)
                {
                    z.SpitT -= dt;
                    if (z.SpitT <= 0)
                    {
                        z.SpitT = R(2.2f, 3.2f);
                        var from = p + Vector2.up * z.Height * 0.7f;
                        var to = new Vector2(_squadX, _squadY + 0.3f);
                        float dur = Fx.I.Lob(from, to, Art.Acid, 0.85f);
                        _spits.Add(new Spit { From = from, To = to, Dur = dur });
                        Sfx.I.Play("spit", 0.35f, 0.2f, 0.1f);
                    }
                }
                // Contact with the squad
                if (p.y < _squadY + cr * 0.6f + 0.2f && p.y > _squadY - cr && Mathf.Abs(p.x - _squadX) < cr + z.Radius)
                {
                    LoseSoldiers(z.Weight, p);
                    z.Hp = 0;
                    Fx.I.Blood(p + Vector2.up * 0.5f, 10, new Color(0.35f, 0.45f, 0.15f));
                    ReturnZombie(z);
                    _zombies.RemoveAt(i);
                    continue;
                }
                if (p.y < DespawnY) { ReturnZombie(z); _zombies.RemoveAt(i); }
            }
        }

        IEnumerator StalkerLeap(Zombie z)
        {
            if (z == null || z.Hp <= 0 || z.T == null) yield break;
            Vector2 from = z.T.position, to = SquadPos;
            float dur = 0.9f, r = 1.15f, t = 0f;
            var mark = new GameObject("leapTele").AddComponent<SpriteRenderer>();
            mark.transform.SetParent(_world, false);
            mark.sprite = Art.Ring; mark.sharedMaterial = Art.AdditiveHot; mark.sortingOrder = -27000;
            mark.transform.position = to; mark.transform.localScale = new Vector3(r * 2f, r * 1.3f, 1);
            while (t < dur && !_over && z.Hp > 0 && z.T != null)
            {
                t += Time.deltaTime;
                mark.color = new Color(1f, 0.25f, 0.25f, 0.65f + 0.35f * Mathf.Sin(t * 28f));
                yield return null;
            }
            Destroy(mark.gameObject);
            if (_over || z.Hp <= 0 || z.T == null) yield break;
            from = z.Pos;
            t = 0f;
            while (t < 0.24f && !_over && z.Hp > 0 && z.T != null)
            {
                t += Time.deltaTime;
                z.Pos = Vector2.Lerp(from, to, t / 0.24f);
                z.T.position = z.Pos;
                yield return null;
            }
            if (_over || z.Hp <= 0 || z.T == null) yield break;
            Fx.I.Ring(to, Art.Red, 0.3f, 2.2f, 0.25f);
            if (Vector2.Distance(SquadPos, to) < r + CrowdRadius * 0.45f)
            {
                LoseSoldiers(z.Weight, to);
                z.Hp = 0;
                Fx.I.Blood(to + Vector2.up * 0.5f, 10, new Color(0.35f, 0.45f, 0.15f));
            }
            else z.LeapStarted = false;
        }

        void UpdateBoss(Zombie z, float dt)
        {
            var p = z.Pos;
            if (p.y > 3.6f) p.y = Mathf.Max(3.6f, p.y - (ScrollSpeed + z.Walk) * dt);
            else if (_empStunT <= 0)
            {
                if (p.y < 3.6f) p.y = Mathf.MoveTowards(p.y, 3.6f, 0.8f * dt);
                if (!_bossEnraged && z.Hp <= z.MaxHp * 0.5f)
                {
                    _bossEnraged = true;
                    z.BaseTint = new Color(1f, 0.65f, 0.6f);
                    Sfx.I.Play("growl", 1f, 0);
                    CameraRig.I.Shake(0.45f);
                    Fx.I.Ring(p + Vector2.up * 1.5f, Art.Red, 0.6f, 6f, 0.5f);
                    StartCoroutine(BannerRoutine("ALPHA ENRAGED!", Art.Red, 1.0f));
                }
                // Telegraphed slam at the squad's position: move to dodge.
                z.BossState += dt * (_bossEnraged ? 1.25f : 1f);
                if (z.BossState > 2.4f)
                {
                    z.BossState = 0;
                    StartCoroutine(Slam(new Vector2(_squadX, _squadY)));
                }
                if (Random.value < dt * 0.9f) SpawnZombie("shambler", new Vector2(p.x + R(-2, 2), p.y + 0.5f));
            }
            p.x = Mathf.MoveTowards(p.x, _squadX * 0.6f, 0.5f * dt);
            z.Pos = p;
            z.T.position = p;
            z.Flash = Mathf.Max(0, z.Flash - dt * 8);
            z.Sr.color = Color.Lerp(z.BaseTint, new Color(1f, 0.4f, 0.4f), z.Flash);
            LaneRim.Tick(z.Rim, z.RimCol, z.Flash * 0.6f);
            z.Sr.sortingOrder = Mathf.RoundToInt(-p.y * 100);
            _bossBar.fillAmount = Mathf.Lerp(_bossBar.fillAmount, Mathf.Clamp01(z.Hp / z.MaxHp), dt * 10);
        }

        IEnumerator Slam(Vector2 at)
        {
            float t = 0, dur = 1.1f, r = 2.0f;
            var marker = new GameObject("telegraph").AddComponent<SpriteRenderer>();
            marker.transform.SetParent(_world, false);
            marker.sprite = Art.Ring; marker.sharedMaterial = Art.AdditiveHot; marker.sortingOrder = -27000;
            marker.transform.position = at;
            var fill = new GameObject("fill").AddComponent<SpriteRenderer>();
            fill.transform.SetParent(marker.transform, false);
            fill.sprite = Art.Circle; fill.sharedMaterial = Art.Additive; fill.sortingOrder = -27001;
            while (t < dur && !_over)
            {
                t += Time.deltaTime;
                float k = t / dur;
                marker.transform.localScale = new Vector3(r * 2, r * 1.2f, 1);
                marker.color = new Color(1f, 0.2f, 0.1f, 0.8f + 0.2f * Mathf.Sin(t * 30));
                fill.transform.localScale = Vector3.one * k;
                fill.color = new Color(1f, 0.15f, 0.05f, 0.35f);
                yield return null;
            }
            Destroy(marker.gameObject);
            if (_over || _bossDead || _boss == null || _boss.Hp <= 0 || _boss.T == null) yield break;
            Fx.I.Explosion(at, 1.6f, new Color(1f, 0.4f, 0.15f));
            CameraRig.I.Shake(0.5f);
            Sfx.I.Play("boom", 0.9f, 0.1f);
            if (_boss != null) { _boss.Pos.y -= 0.15f; _boss.T.position = _boss.Pos; }
            Vector2 delta = SquadPos - at;
            float normDistSq = (delta.x / r) * (delta.x / r) + (delta.y / (r * 0.65f)) * (delta.y / (r * 0.65f));
            if (normDistSq < 1f) LoseSoldiers(Mathf.Max(3, _soldiers * 0.14f), at);
        }

        void UpdateSpits(float dt)
        {
            foreach (var s in _spits)
            {
                if (s.Done) continue;
                s.T += dt;
                if (s.T >= s.Dur)
                {
                    s.Done = true;
                    Fx.I.Glow(s.To, Art.Acid, 1.4f, 0.3f);
                    Fx.I.Decal(s.To, new Color(0.35f, 0.6f, 0.1f, 0.5f), 0.9f);
                    if (Vector2.Distance(SquadPos, s.To) < CrowdRadius * 0.95f + 0.45f) LoseSoldiers(3, s.To);
                }
            }
            _spits.RemoveAll(s => s.Done);
        }

        void UpdateCrates(float dt, float scroll)
        {
            for (int i = _crates.Count - 1; i >= 0; i--)
            {
                var c = _crates[i];
                if (c.T == null) { _crates.RemoveAt(i); continue; }
                c.Pos.y -= scroll * dt;
                c.T.position = new Vector3(c.Pos.x, c.Pos.y, 0);
                c.Flash = Mathf.Max(0, c.Flash - dt * 8);
                c.Sr.color = Color.Lerp(Color.white, new Color(1f, 0.85f, 0.6f), c.Flash);
                c.Sr.sortingOrder = Mathf.RoundToInt(-c.Pos.y * 100);
                if (c.Pos.y < DespawnY) { Destroy(c.T.gameObject); _crates.RemoveAt(i); }
            }
        }

        void UpdateGates(float dt, float scroll)
        {
            for (int i = _gates.Count - 1; i >= 0; i--)
            {
                var g = _gates[i];
                g.T.position += Vector3.down * scroll * dt;
                g.L.Text.transform.localScale = Vector3.Lerp(g.L.Text.transform.localScale, Vector3.one, dt * 8);
                g.R.Text.transform.localScale = Vector3.Lerp(g.R.Text.transform.localScale, Vector3.one, dt * 8);
                if (!g.Used)
                {
                    // Leave the decision labels solid while the squad passes through.
                    float opacity = Mathf.Lerp(0.36f, 0.9f, Mathf.InverseLerp(0.3f, 2.55f, g.T.position.y - _squadY));
                    EmphasizeHalf(g.L, _squadX < 0f, dt, opacity);
                    EmphasizeHalf(g.R, _squadX >= 0f, dt, opacity);
                }
                // The gate starts ahead of the squad. A fast forward drag can cross
                // the entire collection band in one frame, so only test the leading edge.
                if (!g.Used && g.T.position.y <= _squadY + (g.Support ? CrowdRadius * 0.9f : 0.3f))
                {
                    g.Used = true;
                    if (g.Posts) g.Posts.gameObject.SetActive(false);
                    var h = _squadX < 0 ? g.L : g.R;
                    float before = _soldiers;
                    if (h.Op == 'F') { _frenzyT = Mathf.Max(_frenzyT, h.Value); }
                    else if (h.Op == 'S') { _shieldT = Mathf.Max(_shieldT, h.Value); }
                    else if (h.Op == '+') AddSoldiers(h.Value);
                    else if (h.Op == 'x') AddSoldiers(_soldiers * (h.Value - 1));
                    else LoseSoldiers(h.Value / Mathf.Max(0.01f, 1 - _armor), SquadPos);
                    bool good = h.Op == 'F' || h.Op == 'S' || _soldiers >= before;
                    Color ringCol = h.Op == 'F' ? new Color(1f, 0.78f, 0.15f) : h.Op == 'S' ? new Color(0.25f, 0.85f, 1f) : good ? new Color(0.3f, 0.6f, 1f) : Art.Red;
                    Fx.I.Ring(SquadPos, ringCol, 0.5f, 6f, 0.5f);
                    if (good)
                    {
                        _surge = 0.85f;
                        Fx.I.Sparks(new Vector2(h.X0 + 0.12f, _squadY), 7, ringCol);
                        Fx.I.Sparks(new Vector2(h.X1 - 0.12f, _squadY), 7, ringCol);
                        int added = Mathf.CeilToInt(_soldiers) - Mathf.CeilToInt(before);
                        string outcome = added > 0 ? $"+{added}" : h.Op == 'F' || h.Op == 'S' ? h.Text.text : "MAX";
                        var payoff = new Vector2(Mathf.Clamp(_squadX, -2.15f, 2.15f), _squadY + 3.2f);
                        Fx.I.Number(payoff, outcome, new Color(0.48f, 1f, 0.87f), 1.6f);
                    }
                    Sfx.I.Play(good ? "ult" : "hit", 0.6f, 0.05f);
                    h.Panel.color = new Color(1, 1, 1, 0.55f);
                    g.L.Text.enabled = g.R.Text.enabled = false;
                }
                if (g.Used)
                {
                    FadeGateHalf(g.L, dt);
                    FadeGateHalf(g.R, dt);
                }
                if (g.T.position.y < DespawnY) { Destroy(g.T.gameObject); _gates.RemoveAt(i); }
            }
        }

        static void FadeGateHalf(GateHalf h, float dt)
        {
            float alpha = Mathf.Max(0, h.Panel.color.a - dt * 5f);
            var c = h.Panel.color; c.a = alpha; h.Panel.color = c;
            c = h.Frame.color; c.a = alpha; h.Frame.color = c;
            c = h.Threshold.color; c.a = alpha; h.Threshold.color = c;
        }

        void Firewall(float dt)
        {
            float y = _firewallY;
            if (Random.value < 0.9f) for (int i = 0; i < 3; i++) Fx.I.Fire(new Vector2(Random.Range(-RoadHalf, RoadHalf), y), 0.2f);
            float dps = 60 * HpMult;
            foreach (var z in _zombies) if (z.Hp > 0 && Mathf.Abs(z.T.position.y - y) < 0.8f) Damage(z, (z.Boss ? 0.05f : 1f) * dps * dt * 10, true);
        }

        // =====================================================================
        // Hero ultimates
        // =====================================================================

        /// <summary>Carpet-bomb the lane ahead: three bomb lines walk up the road, wiping adds and crates; the Alpha takes a heavy hit.</summary>
        IEnumerator AirstrikeRoutine()
        {
            if (_over) yield break;
            _striking = true;
            Sfx.I.Play("ult", 1f, 0);
            StartCoroutine(BannerRoutine("AIRSTRIKE", Art.Orange, 1.1f));
            var jet = new Color(1f, 0.95f, 0.8f);
            Fx.I.Tracer(new Vector2(-2.3f, MinSquadY - 4), new Vector2(-2.3f, 16), jet, 70f);
            Fx.I.Tracer(new Vector2(2.3f, MinSquadY - 4), new Vector2(2.3f, 16), jet, 70f);
            yield return new WaitForSeconds(0.25f);
            if (_over) { _striking = false; yield break; }
            var hot = new Color(1f, 0.5f, 0.2f);
            for (float y = Mathf.Max(MinSquadY + 1.5f, _squadY + 1.8f); y < 14f && !_over; y += 1.2f)
            {
                foreach (float x in new[] { -2.3f, 0f, 2.3f })
                {
                    var p = new Vector2(x + Random.Range(-0.4f, 0.4f), y + Random.Range(-0.3f, 0.3f));
                    Fx.I.Explosion(p, 1.05f, hot);
                    foreach (var z in _zombies.ToList())
                        if (z.T != null && z.Hp > 0 && !z.Boss && Vector2.Distance(z.T.position, p) < 2.5f) Damage(z, z.MaxHp * 6f + 100f, true, true);
                    foreach (var b in _barrels.ToList())
                        if (!b.Detonated && b.T != null && Vector2.Distance(b.T.position, p) < 2.5f) DamageBarrel(b, b.Hp + 1);
                    foreach (var c in _crates.ToList())
                        if (c.Hp > 0 && Vector2.Distance(c.T.position, p) < 2.5f) DamageCrate(c, c.Hp + 1);
                }
                Sfx.I.Play("boom", 0.6f, 0.15f);
                CameraRig.I.Shake(0.18f);
                _flash.color = new Color(1, 0.8f, 0.6f, 0.18f);
                yield return new WaitForSeconds(0.07f);
            }
            if (!_over && !_bossDead && _boss != null && _boss.T != null && _boss.Hp > 0 && _boss.T.position.y < 15f)
            {
                Fx.I.Explosion((Vector2)_boss.T.position + Vector2.up * 1.5f, 2f, hot);
                Damage(_boss, _boss.MaxHp * 0.35f, true);
                Fx.I.Number((Vector2)_boss.T.position + Vector2.up * 3.5f, "DIRECT HIT", Art.Orange, 1.4f);
                CameraRig.I.Shake(0.5f);
            }
            _striking = false;
        }

        IEnumerator UltRoutine(HeroDef h)
        {
            Sfx.I.Play("ult", 0.9f, 0);
            CameraRig.I.HitStop(0.05f);
            _flash.color = new Color(1, 1, 1, 0.5f);
            Fx.I.Number(SquadPos + Vector2.up * 3f, h.UltName.ToUpperInvariant(), Art.Orange, 1.6f);
            switch (h.Ult)
            {
                case UltType.Warcry:
                    _warcryT = 6f;
                    Fx.I.Ring(SquadPos, Art.Orange, 0.5f, 8f, 0.6f);
                    CameraRig.I.Shake(0.25f);
                    break;
                case UltType.Volley:
                    var targets = _zombies.Where(z => z.Hp > 0 && z.T.position.y < 11).OrderByDescending(z => z.Hp).Take(30).ToList();
                    foreach (var z in targets)
                    {
                        if (_over) yield break;
                        if (z.T == null || z.Hp <= 0) continue;
                        var from = SquadPos + new Vector2(Random.Range(-1f, 1f), 0.8f);
                        Vector2 to = (Vector2)z.T.position + Vector2.up * z.Height * 0.5f;
                        Fx.I.Tracer(from, to, new Color(1f, 0.95f, 0.6f), 70f);
                        Fx.I.Sparks(to, 4, new Color(1, 0.8f, 0.4f));
                        Damage(z, z.Boss ? z.MaxHp * 0.06f : z.MaxHp * 2f, false);
                        Sfx.I.Play("shot", 0.4f, 0.2f, 0.02f);
                        yield return new WaitForSeconds(0.03f);
                    }
                    break;
                case UltType.Ram:
                {
                    var rig = new GameObject("ram").AddComponent<SpriteRenderer>();
                    rig.transform.SetParent(_world, false);
                    rig.sprite = _sprRig; rig.sharedMaterial = Art.Lit; rig.sortingOrder = 29000;
                    rig.transform.localScale = Vector3.one * (3f / _sprRig.bounds.size.x);
                    float x = _squadX, y = _squadY;
                    var hit = new HashSet<Zombie>();
                    while (y < 13 && !_over)
                    {
                        y += 18 * Time.deltaTime;
                        rig.transform.position = new Vector3(x, y, 0);
                        Fx.I.Glow(new Vector2(x, y - 0.5f), new Color(1, 0.6f, 0.3f), 1.5f, 0.2f);
                        foreach (var z in _zombies.ToList()) if (z.Hp > 0 && z.T != null && !hit.Contains(z) && Mathf.Abs(z.T.position.x - x) < 1.6f && Mathf.Abs(z.T.position.y - y) < 1.2f)
                            { hit.Add(z); Damage(z, z.Boss ? z.MaxHp * 0.12f : z.MaxHp * 5, false, true); Fx.I.Explosion(z.T.position, 0.6f, new Color(1, 0.5f, 0.2f)); }
                        foreach (var b in _barrels.ToList()) if (!b.Detonated && b.T != null && Mathf.Abs(b.T.position.x - x) < 1.6f && Mathf.Abs(b.T.position.y - y) < 1.2f) DamageBarrel(b, b.Hp + 1);
                        foreach (var c in _crates.ToList()) if (c.T != null && c.Hp > 0 && Mathf.Abs(c.T.position.x - x) < 1.6f && Mathf.Abs(c.T.position.y - y) < 1.2f) DamageCrate(c, c.Hp + 1);
                        yield return null;
                    }
                    Destroy(rig.gameObject);
                    if (!_over) CameraRig.I.Shake(0.4f);
                    break;
                }
                case UltType.Triage:
                {
                    int add = Mathf.RoundToInt(_startSoldiers * 0.3f);
                    AddSoldiers(add);
                    Fx.I.Rising(SquadPos, Art.Dot, new Color(0.4f, 1f, 0.5f), 30, CrowdRadius);
                    Fx.I.Number(SquadPos + Vector2.up * 2f, $"+{add} REVIVED", new Color(0.5f, 1f, 0.6f), 1.3f);
                    break;
                }
                case UltType.Incendiary:
                    _firewallT = 5f;
                    _firewallY = Mathf.Clamp(_squadY + 4.5f, -3f, 6f);
                    break;
                case UltType.Bulwark:
                    _shieldT = 5f;
                    Fx.I.Glow(SquadPos, new Color(0.3f, 0.6f, 1f), CrowdRadius * 3, 0.8f);
                    break;
                case UltType.EmpStorm:
                {
                    _empStunT = Mathf.Max(_empStunT, 2.5f);
                    var cyan = new Color(0.35f, 0.92f, 1f);
                    Fx.I.Ring(SquadPos, cyan, 0.5f, 10f, 0.55f);
                    Sfx.I.Play("arc", 0.9f, 0.05f);
                    CameraRig.I.Shake(0.35f);
                    foreach (var z in _zombies.ToList())
                    {
                        if (z.Hp <= 0 || z.T == null || z.T.position.y > 13f) continue;
                        Fx.I.LightningArc(SquadPos + Vector2.up * 0.8f, (Vector2)z.T.position + Vector2.up * z.Height * 0.4f, cyan);
                        Damage(z, z.Boss ? z.MaxHp * 0.08f : z.MaxHp * 1.2f, false, true);
                    }
                    break;
                }
                case UltType.TurretDrop:
                    StartCoroutine(LaneTurretRoutine(SquadPos + Vector2.up * 1.4f));
                    break;
            }
        }

        IEnumerator LaneTurretRoutine(Vector2 pos)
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
            while (t < 10f && !_over)
            {
                t += Time.deltaTime;
                fireAcc += Time.deltaTime;
                if (fireAcc >= 0.18f)
                {
                    fireAcc -= 0.18f;
                    Zombie best = null; float bd = float.MaxValue;
                    for (int i = 0; i < _zombies.Count; i++)
                    {
                        var z = _zombies[i];
                        if (z.Hp <= 0 || z.T == null || z.T.position.y > 13f) continue;
                        float d = Vector2.Distance(z.T.position, pos);
                        if (d < bd) { bd = d; best = z; }
                    }
                    if (best != null)
                    {
                        Vector2 aim = (Vector2)best.T.position + Vector2.up * best.Height * 0.45f;
                        Fx.I.Tracer(pos + Vector2.up * 0.5f, aim, new Color(0.5f, 0.95f, 1f), 65f);
                        Fx.I.MuzzleFlash(pos + Vector2.up * 0.5f, (aim - pos).normalized);
                        float dmg = Mathf.Max(20f, _soldiers * Weapons[_weapon].Dps * _damage * _baseDmg * 0.08f);
                        Damage(best, dmg, false, false);
                        Sfx.I.Play("mg", 0.25f, 0.15f, 0.08f);
                    }
                }
                yield return null;
            }
            if (go) { Fx.I.Explosion(pos, 0.6f, Art.Teal); Destroy(go); }
        }

        // =====================================================================
        // End of run
        // =====================================================================

        IEnumerator End(bool won)
        {
            _over = true;
            foreach (var b in _bullets) { b.Active = false; b.T.gameObject.SetActive(false); }
            Sfx.I.Play(won ? "win" : "lose", 0.9f, 0);
            yield return BannerRoutine(_endless ? $"SURVIVED {Mathf.RoundToInt(_time)}s" : won ? "VICTORY" : "OVERRUN", _endless || won ? Art.Orange : Art.Red, 2.2f);
            var result = BuildResult(won);
            List<string> notes;
            if (_endless)
            {
                result.Winner = Side.Player; // celebratory Endless summary
                notes = SaveData.Current.ApplyEndless(Mathf.RoundToInt(_time), _kills, _endlessBosses, result);
                notes.Insert(0, $"Peak {Mathf.CeilToInt(_peak)} soldiers · {_kills} kills · {_endlessBosses} Alphas · {Weapons[_weapon].Name}");
            }
            else
            {
                if (won)
                {
                    float survive = Mathf.Clamp01(Mathf.Max(0, _soldiers) / Mathf.Max(1f, _startSoldiers));
                    var (stars, newBest) = SaveData.Current.RecordZoneWin(_level.Level, Mathf.RoundToInt(_time), _combo?.Best ?? 0, survive, false);
                    notes = SaveData.Current.Apply(result, _level);
                    result.Stars = stars;
                    notes.Insert(0, (newBest ? "NEW BEST!   " : "") + $"Finished with {Mathf.CeilToInt(Mathf.Max(0, _soldiers))} soldiers · {_kills} kills · {Weapons[_weapon].Name}");
                }
                else
                {
                    notes = SaveData.Current.Apply(result, _level);
                    notes.Insert(0, $"Finished with {Mathf.CeilToInt(Mathf.Max(0, _soldiers))} soldiers (peak {Mathf.CeilToInt(_peak)}) · {_kills} kills · best combo x{(_combo?.Best ?? 0)} · {Weapons[_weapon].Name}");
                }
            }
            GameBoot.I.ShowReport(result, _level, notes);
        }

        /// <summary>Translate the run into persistent losses for the campaign layer.</summary>
        BattleResult BuildResult(bool won)
        {
            var r = new BattleResult { Winner = won ? Side.Player : Side.Enemy, Rounds = Mathf.RoundToInt(_time),
                AlphasSlain = _endless ? _endlessBosses : _bossDead ? 1 : 0 };
            float survive = Mathf.Clamp01(Mathf.Max(0, _soldiers) / _startSoldiers);
            float lossShare = won ? (1 - survive) * 0.25f : 0.35f;
            int id = 0;
            foreach (var m in _march)
            {
                int lost = Mathf.RoundToInt(m.Count * lossShare);
                int dead = Mathf.RoundToInt(lost * 0.4f);
                r.Squads.Add(new SquadResult
                {
                    SquadId = id++, Side = Side.Player, UnitId = m.UnitId, Tier = m.Tier, HeroId = m.HeroId, Initial = m.Count,
                    Survivors = m.Count - lost, Wounded = lost - dead, Dead = dead,
                });
            }
            foreach (var kv in _killsByKind)
                if (kv.Value > 0 && Db.Units.ContainsKey(kv.Key))
                    r.Squads.Add(new SquadResult { SquadId = id++, Side = Side.Enemy, UnitId = kv.Key, Initial = kv.Value, Dead = kv.Value });
            return r;
        }

        // =====================================================================
        // HUD
        // =====================================================================

        void BuildHud()
        {
            var root = GameBoot.I.UiRoot; var full = GameBoot.I.UiFull;
            var topShade = UI.Img(full, Art.Gradient, new Color(0, 0, 0, 0.6f), "topShade"); topShade.type = Image.Type.Simple; topShade.rectTransform.HStretch(1, 420);
            UI.BottomShade(full, 520, 0.85f);

            // ---- Route progress: zone name, track with squad marker and alpha skull at the end ----
            var topHud = UI.Rect(root, "topHud").Fill();
            UI.SubCanvas(topHud, raycast: false);
            var zone = UI.Txt(topHud, _endless ? "<color=#ff6a50>ENDLESS</color>   HORDE MODE" : $"<color=#9aa0a6>ZONE {_level.Level}</color>   {_level.Name.ToUpperInvariant()}", 26, Color.white, TextAlignmentOptions.Left, true);
            zone.rectTransform.HStretch(1, 34, -24, 32); zone.characterSpacing = 4; zone.textWrappingMode = TextWrappingModes.NoWrap;
            _progressLbl = UI.Txt(topHud, "", 22, Art.TextDim, TextAlignmentOptions.Right, true); _progressLbl.rectTransform.HStretch(1, 34, -24, 32);
            var track = UI.Img(topHud, Art.Rounded, new Color(0, 0, 0, 0.6f), "track"); track.rectTransform.HStretch(1, 14, -68, 92);
            _progress = UI.Img(track.transform, Art.White, Art.Orange, "fill"); _progress.type = Image.Type.Filled; _progress.fillMethod = Image.FillMethod.Horizontal; _progress.rectTransform.Fill(2, 2, 2, 2);
            _marker = UI.Img(track.transform, Art.Circle, Color.white, "marker").rectTransform;
            _marker.anchorMin = _marker.anchorMax = new Vector2(0, 0.5f); _marker.sizeDelta = new Vector2(26, 26);
            UI.Img(_marker, Art.Ring, Art.Orange, "ring").rectTransform.Fill(-4, -4, -4, -4);
            var skullBg = UI.Img(topHud, Art.Circle, new Color(0.35f, 0.04f, 0.03f, 0.95f), "skullBg"); skullBg.rectTransform.At(1, 1, 64, 64, -24, -44);
            UI.Img(skullBg.transform, Art.Ring, UI.Bad, "ring").rectTransform.Fill(-2, -2, -2, -2);
            UI.Pic(skullBg.transform, Art.Get("zombie_brute"), "boss").rectTransform.Fill(8, 6, 8, 4);

            // ---- Loadout: weapon slot, tier pips, buff chips ----
            var loadoutRoot = UI.Rect(topHud, "loadout").Fill();
            _loadout = loadoutRoot.gameObject.AddComponent<CanvasGroup>();
            _loadout.blocksRaycasts = false;
            var wp = UI.Panel(loadoutRoot, new Color(0.05f, 0.06f, 0.07f, 0.82f), true); wp.rectTransform.At(0, 1, 520, 132, 24, -108);
            var accent = UI.Img(wp.transform, Art.White, Art.Orange, "accent"); accent.type = Image.Type.Simple; accent.rectTransform.anchorMin = new Vector2(0, 0); accent.rectTransform.anchorMax = new Vector2(0, 1); accent.rectTransform.sizeDelta = new Vector2(6, -24); accent.rectTransform.anchoredPosition = new Vector2(3, 0);
            var slot = UI.Panel(wp.transform, new Color(1, 1, 1, 0.05f), true); slot.rectTransform.At(0, 0.5f, 108, 108, 18, 0);
            _weaponIcon = UI.Pic(slot.transform, null, "icon"); _weaponIcon.rectTransform.Fill(8, 8, 8, 8);
            _loadoutCaption = UI.Label(wp.transform, "Weapon", size: 23);
            _loadoutCaption.rectTransform.At(0, 1, 364, 28, 142, -10);
            _weaponLbl = UI.Txt(wp.transform, "", 32, Color.white, TextAlignmentOptions.Left, true); _weaponLbl.rectTransform.At(0, 1, 360, 40, 142, -38);
            _weaponLbl.textWrappingMode = TextWrappingModes.NoWrap; _weaponLbl.enableAutoSizing = true; _weaponLbl.fontSizeMin = 20; _weaponLbl.fontSizeMax = 32;
            for (int i = 0; i <= MaxWeaponTier; i++)
            {
                var pip = UI.Img(wp.transform, Art.Rounded, new Color(1, 1, 1, 0.15f), "pip"); pip.rectTransform.At(0, 0, 42, 10, 142 + i * 48, 20);
                _pips.Add(pip);
            }
            _buffRow = UI.Rect(loadoutRoot, "buffs").At(0, 1, 700, 52, 24, -252);
            foreach (var (key, icon) in new[] { ("rof", "icon_firerate"), ("dmg", "icon_damage"), ("rng", "icon_range"), ("arm", "icon_armor") })
            {
                var chip = UI.Panel(_buffRow, new Color(0.05f, 0.06f, 0.07f, 0.82f), true);
                chip.rectTransform.sizeDelta = new Vector2(124, 52);
                UI.Pic(chip.transform, Art.Get(icon), "icon").rectTransform.At(0, 0.5f, 40, 40, 6, 0);
                var t = UI.Txt(chip.transform, "", 22, Color.white, TextAlignmentOptions.Left, true); t.rectTransform.At(0, 0.5f, 76, 40, 48, 0); t.textWrappingMode = TextWrappingModes.NoWrap;
                chip.gameObject.SetActive(false);
                _buffs[key] = (chip.gameObject, t);
            }

            // ---- Boss bar ----
            var bp = UI.Panel(topHud, new Color(0.14f, 0.02f, 0.02f, 0.88f), out var bpBorder); _bossPanel = bp.rectTransform; _bossPanel.HStretch(1, 92, -320, 32);
            bpBorder.color = new Color(1f, 0.3f, 0.25f, 0.5f);
            _bossName = UI.Title(bp.transform, "", 28, Color.white); _bossName.rectTransform.HStretch(1, 40, -6);
            var bbg = UI.Img(bp.transform, Art.Rounded, new Color(0, 0, 0, 0.7f), "bbg"); bbg.rectTransform.HStretch(0, 22, 14, 20);
            _bossBar = UI.Img(bbg.transform, Art.White, UI.Bad, "bar"); _bossBar.type = Image.Type.Filled; _bossBar.fillMethod = Image.FillMethod.Horizontal; _bossBar.rectTransform.Fill(2, 2, 2, 2); _bossBar.fillAmount = 1;
            _bossPanel.gameObject.SetActive(false);

            // ---- Hero ultimates ----
            var heroes = _march.Where(m => m.HeroId != null).Select(m => Db.Heroes[m.HeroId]).ToList();
            _ultBar = new HeroUltBar(root, heroes, 30f, h => StartCoroutine(UltRoutine(h)));

            float strikeCd = Mathf.Max(12f, 28f - _armory.AirstrikeCooldownReduction);
            _strike = new AirstrikeButton(root, 100, strikeCd, () => StartCoroutine(AirstrikeRoutine()));
            _combo = new ComboCounter(root, boostsFireRate: true);

            var hint = UI.Txt(root, _endless ? "DRAG TO STEER" : "DRAG TO RESCUE THE CREW", 28, new Color(1, 1, 1, 0.8f), TextAlignmentOptions.Center, true);
            hint.rectTransform.At(0.5f, 0, 660, 44, -65, 304); hint.characterSpacing = 3;
            _steeringHint = hint;
            hint.gameObject.AddComponent<FadeOut>().Delay = _endless ? 1.7f : 2.65f;

            _pause = new CombatPauseOverlay(root, -126, () => _over, () => { if (!_over) _soldiers = 0; });

            _flash = UI.Img(full, Art.White, new Color(1, 1, 1, 0), "flash"); _flash.type = Image.Type.Simple; _flash.rectTransform.Fill();
            UI.SubCanvas(_flash.rectTransform, raycast: false);
            _banner = new BattleBanner(full, 78f);
        }

        void UpdateHud()
        {
            if (_progress == null) return;
            // Fade the readout while a gate passes behind it, including on short phones.
            float opacity = _endless || _weapon != 0 ? 1f : Mathf.InverseLerp(4.5f, 5f, _time);
            foreach (var gate in _gates)
            {
                if (gate.Used) continue;
                float y = GameBoot.I.Cam.WorldToViewportPoint(gate.T.position).y;
                if (y > 0.74f && y < 1.1f)
                    opacity = Mathf.Min(opacity, Mathf.InverseLerp(0.82f, 0.74f, y));
            }
            if (!Mathf.Approximately(_loadout.alpha, opacity)) _loadout.alpha = opacity;
            float prog = _endless ? ((_time % 60f) / 60f) : Mathf.Clamp01(_dist / _length);
            _progress.fillAmount = prog;
            float tw = ((RectTransform)_progress.transform.parent).rect.width;
            _marker.anchoredPosition = new Vector2(prog * tw, 0);
            if (_endless)
            {
                int sec = Mathf.FloorToInt(_time);
                if (sec != _lastEndlessSec || _kills != _lastEndlessKills)
                {
                    _lastEndlessSec = sec; _lastEndlessKills = _kills;
                    _progressLbl.text = $"<color=#ff9a4a>{sec}s</color> · {_kills} kills";
                }
            }
            else
            {
                int pct = Mathf.RoundToInt(prog * 100);
                if (pct != _lastProgPct || _bossSpawned != _lastBossSpawned || _bossDead != _lastBossDead)
                {
                    _lastProgPct = pct; _lastBossSpawned = _bossSpawned; _lastBossDead = _bossDead;
                    _progressLbl.text = _bossSpawned ? (_bossDead ? "<color=#6ee08a>ALPHA DOWN</color>" : "<color=#ff5c4d>KILL THE ALPHA</color>") : $"{pct}%";
                }
            }
            if (_weapon != _lastShownWeapon)
            {
                _lastShownWeapon = _weapon;
                var w = Weapons[_weapon];
                _weaponIcon.sprite = Art.GetWithFallback(w.Icon, w.FallbackIcon);
                _weaponLbl.text = w.Name.ToUpperInvariant();
                for (int i = 0; i < _pips.Count; i++) _pips[i].color = i <= w.Tier ? w.Col : new Color(1, 1, 1, 0.15f);
            }
            // Replace the generic caption only while support is active.
            // Read the gameplay clocks so pauses and extensions stay in sync.
            int frenzy = Mathf.CeilToInt(Mathf.Max(0f, _frenzyT));
            int shield = Mathf.CeilToInt(Mathf.Max(0f, _shieldT));
            if (frenzy != _shownFrenzy || shield != _shownShield)
            {
                _shownFrenzy = frenzy;
                _shownShield = shield;
                if (frenzy > 0 && shield > 0)
                    _loadoutCaption.SetText("<color=#FFD25A>+{0}% {1}s</color>  <color=#64DFFF>SHIELD {2}s</color>", (float)FrenzyPercent, frenzy, shield);
                else if (frenzy > 0)
                    _loadoutCaption.SetText("<color=#FFD25A>+{0}% FIRE RATE   {1}s</color>", (float)FrenzyPercent, frenzy);
                else if (shield > 0)
                    _loadoutCaption.SetText("<color=#64DFFF>SHIELDED   {0}s</color>", shield);
                else _loadoutCaption.text = "WEAPON";
            }
            var icon = _weaponIcon.rectTransform;
            if (icon.localScale.x > 1f) icon.localScale = Vector3.MoveTowards(icon.localScale, Vector3.one, Time.deltaTime * 2f);
            SetBuff("rof", _fireRate > 1.01f, _fireRate, ref _lastRof, false);
            SetBuff("dmg", _damage > 1.01f, _damage, ref _lastDmg, false);
            SetBuff("rng", _range > 1.01f, _range, ref _lastRng, false);
            SetBuff("arm", _armor > 0, _armor, ref _lastArm, true);
            float bx = 0;
            foreach (var kv in _buffs) { if (!kv.Value.go.activeSelf) continue; var rt = (RectTransform)kv.Value.go.transform; rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0, 0.5f); rt.anchoredPosition = new Vector2(bx, 0); bx += 136; }
            if (_flash.color.a > 0f) _flash.color = new Color(1, 1, 1, Mathf.Max(0, _flash.color.a - Time.deltaTime * 2.5f));
            _strike?.Tick(Time.deltaTime, _over);
            bool choosing = _crossings.Count > 0;
            foreach (var gate in _gates)
                if (gate.Support && !gate.Used) { choosing = true; break; }
            _combo?.Tick(Time.deltaTime, _over, choosing);
            _ultBar?.Tick(Time.deltaTime, _over, 0f, SaveData.Current != null && SaveData.Current.autoUlts);
        }

        void SetBuff(string key, bool on, float val, ref float lastVal, bool percent)
        {
            var b = _buffs[key];
            if (b.go.activeSelf != on) { b.go.SetActive(on); if (on) b.go.transform.localScale = Vector3.one * 1.3f; }
            if (!on) return;
            if (Mathf.Abs(val - lastVal) > 0.005f)
            {
                lastVal = val;
                b.txt.text = percent ? $"{val * 100:0}%" : $"x{val:0.0}";
            }
            b.go.transform.localScale = Vector3.Lerp(b.go.transform.localScale, Vector3.one, Time.deltaTime * 8);
        }

        IEnumerator BannerRoutine(string text, Color c, float time) => _banner.Show(text, c, time);
    }

    public class FollowSquad : MonoBehaviour
    {
        public LaneScreen Screen;
        void LateUpdate() { if (Screen) transform.position = Screen.SquadPos + Vector2.up * 1.5f; }
    }
}
