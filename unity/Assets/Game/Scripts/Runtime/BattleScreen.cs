using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Ashfall.Sim;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using EventType = Ashfall.Sim.EventType;

namespace Ashfall
{
    /// <summary>Animated auto-battle with manual hero ultimates.</summary>
    public class BattleScreen : MonoBehaviour
    {
        BattleSim _sim;
        LevelDef _level;
        readonly Dictionary<int, SquadView> _views = new Dictionary<int, SquadView>();
        Transform _world;
        float Speed => SaveData.Current.speed;
        bool _skip, _wakeEarly;

        // HUD
        TextMeshProUGUI _round, _enemyTotal, _playerTotal;
        Image _enemyBar, _playerBar, _flash;
        readonly List<HeroCard> _cards = new List<HeroCard>();
        RectTransform _cutIn;
        TextMeshProUGUI _banner;

        class HeroCard
        {
            public Squad Squad; public Image Frame, Energy, Glow, Portrait; public TextMeshProUGUI Status, Count; public Button Btn;
        }

        public void Init(int level)
        {
            _level = Campaign.Get(level);
            var save = SaveData.Current;
            _sim = new BattleSim(save.BuildMarch(), _level.Enemy, Random.Range(1, int.MaxValue)) { AutoPlayerUlts = save.autoUlts };
            BuildWorld();
            BuildHud();
            StartCoroutine(Run());
        }

        void OnDestroy()
        {
            if (_world) Destroy(_world.gameObject);
            if (CameraRig.I) { CameraRig.I.Drift = false; CameraRig.I.ResetPos(); }
            if (Sfx.I) Sfx.I.Ambience(0);
        }

        // ---------------- World ----------------

        void BuildWorld()
        {
            _world = new GameObject("Battlefield").transform;
            var cam = GameBoot.I.Cam;
            float h = cam.orthographicSize * 2, w = h * cam.aspect;

            var bg = new GameObject("bg").AddComponent<SpriteRenderer>();
            bg.transform.SetParent(_world, false);
            bg.sprite = Art.Get(_level.Background); bg.sharedMaterial = Art.Lit; bg.sortingOrder = -32000;
            var bs = bg.sprite.bounds.size;
            bg.transform.localScale = Vector3.one * Mathf.Max(h / bs.y, w / bs.x) * 1.06f;

            // Atmosphere: cool moonlit global, warm fire pools at the edges.
            var global = FindAnyObjectByType<Light2D>();
            if (global && global.lightType == Light2D.LightType.Global) { global.intensity = 0.78f; global.color = new Color(0.78f, 0.84f, 1f); }
            AddFireLight(new Vector2(-w * 0.45f, h * 0.3f), new Color(1f, 0.5f, 0.2f), 6f);
            AddFireLight(new Vector2(w * 0.48f, -h * 0.05f), new Color(1f, 0.45f, 0.15f), 5f);
            AddFireLight(new Vector2(-w * 0.4f, -h * 0.35f), new Color(1f, 0.55f, 0.25f), 5f);
            AddFireLight(new Vector2(0, 0.3f), new Color(1f, 0.85f, 0.7f), 9f, 0.35f);

            var player = _sim.Of(Side.Player).ToList();
            var enemy = _sim.Of(Side.Enemy).ToList();
            Place(player, -2.0f, -4.9f);
            Place(enemy, 2.4f, 5.6f);
            float i = 0;
            foreach (var v in _views.Values)
            {
                float dy = v.IsPlayer ? -9f : 9f;
                foreach (var f in v.Figures) f.MarchIn(f.Home + new Vector2(0, dy), 1.6f, i * 0.08f + Random.Range(0, 0.25f));
                i++;
            }
            Fx.I.Ambient = true;
            CameraRig.I.Drift = true;
            Sfx.I.Ambience(0.35f);
        }

        void AddFireLight(Vector2 pos, Color c, float radius, float intensity = 1.1f)
        {
            // Fake firelight: soft additive glow that flickers.
            var l = new GameObject("fire").AddComponent<SpriteRenderer>();
            l.transform.SetParent(_world, false);
            l.transform.position = pos;
            l.sprite = Art.Glow; l.sharedMaterial = Art.Additive; l.sortingOrder = -31500;
            l.color = c * 0.32f * intensity;
            l.transform.localScale = Vector3.one * radius * 2.2f;
            l.gameObject.AddComponent<Flicker>();
        }

        void Place(List<Squad> squads, float frontY, float backY)
        {
            var front = squads.Where(s => s.Row == Row.Front).ToList();
            var back = squads.Where(s => s.Row == Row.Back).ToList();
            void Lay(List<Squad> row, float y)
            {
                for (int k = 0; k < row.Count; k++)
                {
                    float x = row.Count == 1 ? 0 : row.Count == 2 ? (k == 0 ? -2.35f : 2.35f) : (k - 1) * 3.1f;
                    float yy = y + (row[k].Unit.IsBoss ? (row[k].Side == Side.Enemy ? 0.4f : 0) : 0);
                    _views[row[k].Id] = new SquadView(row[k], new Vector2(x, yy), _world);
                }
            }
            // Boss sits center front; regular front squads flank it.
            var boss = front.FirstOrDefault(s => s.Unit.IsBoss);
            if (boss != null)
            {
                _views[boss.Id] = new SquadView(boss, new Vector2(0, frontY + 0.5f), _world);
                var rest = front.Where(s => s != boss).ToList();
                for (int k = 0; k < rest.Count; k++) _views[rest[k].Id] = new SquadView(rest[k], new Vector2(k == 0 ? -3.2f : 3.2f, frontY - 0.3f), _world);
            }
            else Lay(front, frontY);
            Lay(back, backY);
        }

        void Update()
        {
            foreach (var v in _views.Values) v.Tick(Time.deltaTime);
            UpdateHud();
        }

        // ---------------- Flow ----------------

        IEnumerator Run()
        {
            yield return Banner("WAVE INCOMING", Art.Orange, 1.4f);
            Sfx.I.Play("growl", 0.8f);
            yield return new WaitForSeconds(0.4f);

            while (!_sim.Finished)
            {
                if (_skip) { _sim.RunToEnd(); break; }
                var before = _sim.Squads.ToDictionary(s => s.Id, s => s.Alive);
                var events = _sim.Step();
                foreach (var v in _views.Values) v.ShownAlive = before[v.Squad.Id];
                yield return PlayRound(events);
            }

            foreach (var v in _views.Values) { v.ShownAlive = v.Squad.Alive; v.SyncFigures(v.Squad.Unit.IsZombie); }
            var result = _sim.Result();
            bool won = result.Winner == Side.Player;
            Sfx.I.Play(won ? "win" : "lose", 0.9f, 0);
            if (won)
                foreach (var v in _views.Values.Where(v => v.IsPlayer))
                    foreach (var f in v.Alive) f.Lunge(Vector2.up, 0.25f, 0.5f);
            yield return Banner(won ? "VICTORY" : "DEFEAT", won ? Art.Orange : Art.Red, 2.2f);
            var notes = SaveData.Current.Apply(result, _level);
            GameBoot.I.ShowReport(result, _level, notes);
        }

        IEnumerator PlayRound(List<BattleEvent> events)
        {
            float roundLen = 1.25f / Speed;
            // Ultimates play first, sequentially, with a cut-in.
            foreach (var src in events.Where(e => e.Type == EventType.Ultimate).Select(e => e.Source).Distinct().ToList())
                yield return PlayUlt(events.First(e => e.Type == EventType.Ultimate && e.Source == src), events);

            float t0 = Time.time;
            foreach (var e in events.Where(e => e.Type == EventType.Dot)) StartCoroutine(PlayDot(e));
            var attacks = events.Where(e => e.Type == EventType.Attack).ToList();
            foreach (var e in attacks) StartCoroutine(PlayAttack(e, Random.Range(0.02f, 0.55f) / Speed));
            foreach (var e in events.Where(e => e.Type == EventType.Stunned))
                Fx.I.Number(_views[e.Source].Front + Vector2.up * 1.5f, "STUNNED", new Color(0.7f, 0.8f, 1f), 0.8f);

            _wakeEarly = false;
            while (Time.time - t0 < roundLen && !_skip)
            {
                if (_wakeEarly && Time.time - t0 > 0.8f / Speed) break;
                yield return null;
            }
            foreach (var v in _views.Values) { v.ShownAlive = v.Squad.Alive; v.SyncFigures(v.Squad.Unit.IsZombie); }
        }

        IEnumerator PlayAttack(BattleEvent e, float delay)
        {
            yield return new WaitForSeconds(delay);
            if (!_views.TryGetValue(e.Source, out var a) || !_views.TryGetValue(e.Target, out var t)) yield break;
            var unit = a.Squad.Unit;
            var c = unit.Class;
            float impactDelay = 0.1f;

            if (unit.IsBoss) { yield return BossAttack(a, t, e); yield break; }

            switch (unit.Id)
            {
                case "brawler":
                case "shambler":
                case "brute":
                {
                    var dir = (t.Front - a.Front).normalized;
                    int n = unit.Id == "brute" ? 2 : 4;
                    foreach (var f in a.Alive.OrderBy(_ => Random.value).Take(n)) f.Lunge(dir, unit.Id == "brute" ? 1.6f : 1.4f, 0.45f / Mathf.Sqrt(Speed));
                    impactDelay = 0.16f / Mathf.Sqrt(Speed);
                    Sfx.I.Play(unit.IsZombie ? "growl" : "slash", 0.35f, 0.25f, 0.08f);
                    break;
                }
                case "marksman":
                {
                    foreach (var f in a.Alive.OrderBy(_ => Random.value).Take(4))
                    {
                        var to = t.HitPoint();
                        Fx.I.MuzzleFlash(f.Muzzle, (to - f.Muzzle).normalized);
                        Fx.I.Tracer(f.Muzzle, to, new Color(1f, 0.85f, 0.55f));
                        Fx.I.Flash(f.Muzzle, new Color(1, 0.7f, 0.35f), 1.6f, 2.2f, 0.08f);
                        f.Recoil();
                        yield return new WaitForSeconds(0.05f / Speed);
                    }
                    Sfx.I.Play("shot", 0.45f, 0.15f, 0.04f);
                    impactDelay = 0.03f;
                    break;
                }
                case "rig":
                {
                    var rigs = a.Alive.ToList();
                    for (int i = 0; i < 8; i++)
                    {
                        if (rigs.Count == 0) break;
                        var f = rigs[i % rigs.Count];
                        var from = f.Muzzle + new Vector2(0, 0.15f);
                        var to = t.HitPoint();
                        Fx.I.MuzzleFlash(from, (to - from).normalized);
                        Fx.I.Tracer(from, to, new Color(1f, 0.6f, 0.25f), 46f);
                        if (i % 2 == 0) Fx.I.Flash(from, new Color(1, 0.6f, 0.25f), 1.4f, 2f, 0.06f);
                        f.Recoil();
                        Sfx.I.Play("mg", 0.3f, 0.12f, 0.03f);
                        yield return new WaitForSeconds(0.035f / Speed);
                    }
                    impactDelay = 0.03f;
                    break;
                }
                case "spitter":
                {
                    float fly = 0;
                    foreach (var f in a.Alive.OrderBy(_ => Random.value).Take(3))
                    {
                        fly = Fx.I.Lob(f.Muzzle, t.HitPoint(), Art.Acid, 0.42f / Mathf.Sqrt(Speed));
                        f.Recoil();
                    }
                    Sfx.I.Play("spit", 0.4f, 0.2f, 0.08f);
                    impactDelay = fly;
                    break;
                }
            }

            yield return new WaitForSeconds(impactDelay);
            Impact(t, e, a);
        }

        IEnumerator BossAttack(SquadView a, SquadView t, BattleEvent e)
        {
            var boss = a.Figures[0];
            var dir = (t.Front - a.Front).normalized;
            boss.Lunge(dir, 1.2f, 0.6f / Mathf.Sqrt(Speed));
            yield return new WaitForSeconds(0.2f / Mathf.Sqrt(Speed));
            var p = t.HitPoint();
            Color tint = a.Squad.Unit.Id == "boss_choir" ? new Color(0.7f, 0.3f, 1f) : a.Squad.Unit.Id == "boss_matriarch" ? Art.Acid : new Color(1f, 0.45f, 0.15f);
            Fx.I.Explosion(p, 1.1f, tint);
            Fx.I.Ring(p, tint, 0.5f, 4f);
            CameraRig.I.Shake(0.35f);
            Sfx.I.Play("boom", 0.6f, 0.15f, 0.1f);
            Impact(t, e, a);
        }

        IEnumerator PlayDot(BattleEvent e)
        {
            yield return new WaitForSeconds(0.1f);
            if (_views.TryGetValue(e.Target, out var t))
            {
                for (int i = 0; i < 10; i++) { var f = t.RandomAlive(); if (f) Fx.I.Fire(f.Pos, 0.4f); }
                Impact(t, e, null, new Color(1f, 0.55f, 0.15f));
            }
        }

        void Impact(SquadView t, BattleEvent e, SquadView a, Color? col = null)
        {
            bool zombie = t.Squad.Unit.IsZombie;
            foreach (var f in t.Alive.OrderBy(_ => Random.value).Take(3))
            {
                f.Hit();
                Fx.I.Blood(f.Chest, 5, zombie ? new Color(0.4f, 0.5f, 0.15f) : new Color(0.6f, 0.05f, 0.04f));
                if (a != null && (a.Squad.Unit.Id == "rig" || a.Squad.Unit.Id == "marksman")) Fx.I.Sparks(f.Chest, 3, new Color(1, 0.8f, 0.4f));
            }
            if (a != null && a.Squad.Unit.Class == UnitClass.Melee) Fx.I.Sparks(t.Front + Vector2.up * 0.5f, 6, new Color(1, 0.9f, 0.6f));
            if (a != null && a.Squad.Unit.Id == "spitter")
            {
                var p = t.HitPoint();
                Fx.I.Glow(p, Art.Acid, 1.2f, 0.3f);
                Fx.I.Decal(p - Vector2.up * 0.5f, new Color(0.35f, 0.6f, 0.1f, 0.6f), 0.9f);
            }
            if (a != null && a.Squad.Unit.Id == "brute") { Fx.I.Ring(t.Front, new Color(1, 0.8f, 0.6f), 0.4f, 2.5f, 0.35f); CameraRig.I.Shake(0.12f); }
            Sfx.I.Play("hit", 0.3f, 0.2f, 0.04f);

            t.ShownAlive -= e.Losses;
            t.SyncFigures(zombie);
            int n = Mathf.RoundToInt(e.Losses);
            if (n > 0)
            {
                bool big = e.Type == EventType.Ultimate;
                var c = col ?? (big ? new Color(1f, 0.85f, 0.3f) : e.Countered ? Art.Orange : Color.white);
                string txt = t.Squad.Unit.IsBoss ? $"-{Mathf.CeilToInt(e.Losses / t.Squad.Initial * 100f)}%" : $"-{UI.Num(n)}";
                Fx.I.Number(t.Front + Vector2.up * (t.IsPlayer ? 0.8f : 1.8f), e.Countered ? txt + "<size=55%>\nCOUNTER</size>" : txt, c, big ? 1.5f : e.Countered ? 1.15f : 0.9f);
            }
        }

        // ---------------- Ultimates ----------------

        IEnumerator PlayUlt(BattleEvent first, List<BattleEvent> all)
        {
            var src = _views[first.Source];
            var hero = src.Squad.Hero;
            Sfx.I.Play("ult", 0.8f, 0);
            yield return CutIn(hero, src.IsPlayer);
            var related = all.Where(x => x.Type == EventType.Ultimate && x.Source == first.Source).ToList();
            var c = Art.Orange;
            switch (hero.Ult)
            {
                case UltType.Warcry:
                    Fx.I.Ring(src.Center, Art.Orange, 0.5f, 6f, 0.6f);
                    foreach (var f in src.Alive) { f.Lunge(Vector2.up, 0.3f, 0.4f); Fx.I.Glow(f.Chest, Art.Orange, 1.0f, 0.5f); }
                    Fx.I.Flash(src.Center, Art.Orange, 4f, 6f, 0.5f);
                    CameraRig.I.Shake(0.25f);
                    break;
                case UltType.Volley:
                {
                    var tgt = _views[related[0].Target];
                    for (int i = 0; i < 26; i++)
                    {
                        var f = src.RandomAlive(); if (!f) break;
                        var to = tgt.HitPoint();
                        Fx.I.MuzzleFlash(f.Muzzle, (to - f.Muzzle).normalized);
                        Fx.I.Tracer(f.Muzzle, to, new Color(1f, 0.95f, 0.6f), 60f);
                        Fx.I.Sparks(to, 2, new Color(1, 0.8f, 0.4f));
                        f.Recoil();
                        Sfx.I.Play("shot", 0.35f, 0.2f, 0.02f);
                        if (i % 4 == 0) Fx.I.Flash(f.Muzzle, new Color(1, 0.8f, 0.4f), 2.5f, 3f, 0.08f);
                        yield return new WaitForSeconds(0.022f);
                    }
                    Impact(tgt, related[0], src, new Color(1f, 0.85f, 0.3f));
                    CameraRig.I.Shake(0.3f);
                    break;
                }
                case UltType.Ram:
                {
                    var tgt = _views[related[0].Target];
                    var dir = (tgt.Front - src.Front);
                    foreach (var f in src.Alive) f.Lunge(dir, dir.magnitude * 0.85f, 0.7f);
                    if (src.Squad.Unit.IsBoss) src.Figures[0].Lunge(dir, dir.magnitude * 0.7f, 0.8f);
                    yield return new WaitForSeconds(0.25f);
                    Fx.I.Explosion(tgt.Front + Vector2.up * 0.5f, 1.8f, new Color(1f, 0.55f, 0.2f));
                    CameraRig.I.Shake(0.6f);
                    Sfx.I.Play("boom", 1f, 0.05f);
                    Impact(tgt, related[0], src, new Color(1f, 0.85f, 0.3f));
                    Fx.I.Number(tgt.Front + Vector2.up * 2.6f, "STUN", new Color(0.7f, 0.85f, 1f), 1.2f);
                    break;
                }
                case UltType.Incendiary:
                {
                    var tgt = _views[first.Target];
                    float fly = 0;
                    for (int i = 0; i < 5; i++) { var f = src.RandomAlive(); if (f) fly = Fx.I.Lob(f.Muzzle, tgt.HitPoint(), new Color(1f, 0.5f, 0.1f), 0.5f); }
                    yield return new WaitForSeconds(fly);
                    Fx.I.Explosion(tgt.Center, 1.3f, new Color(1f, 0.4f, 0.1f));
                    for (int i = 0; i < 30; i++) Fx.I.Fire(tgt.Center, 1.6f);
                    CameraRig.I.Shake(0.3f);
                    Sfx.I.Play("boom", 0.7f);
                    break;
                }
                case UltType.Triage:
                    foreach (var v in _views.Values.Where(v => v.Squad.Side == src.Squad.Side))
                    {
                        Fx.I.Rising(v.Center, Art.Dot, new Color(0.4f, 1f, 0.5f), 24, 1.6f);
                        Fx.I.Ring(v.Center, new Color(0.4f, 1f, 0.5f), 0.5f, 4f, 0.7f);
                        v.ShownAlive = v.Squad.Alive; v.SyncFigures(false);
                    }
                    Fx.I.Number(src.Center + Vector2.up * 2.2f, $"+{UI.Num(first.Amount)} REVIVED", new Color(0.5f, 1f, 0.6f), 1.2f);
                    break;
                case UltType.Bulwark:
                    foreach (var v in _views.Values.Where(v => v.Squad.Side == src.Squad.Side))
                    {
                        Fx.I.Ring(v.Center, new Color(0.35f, 0.65f, 1f), 0.5f, 4.5f, 0.8f);
                        Fx.I.Glow(v.Center, new Color(0.3f, 0.6f, 1f), 4f, 0.8f);
                    }
                    CameraRig.I.Shake(0.15f);
                    break;
                case UltType.Spawn:
                    Fx.I.Explosion(src.Center + Vector2.up * 1.5f, 1.5f, Art.Acid);
                    for (int i = 0; i < 20; i++) Fx.I.Blood(src.Center + Vector2.up * 1.5f, 3, Art.Acid);
                    Fx.I.Number(src.Center + Vector2.up * 4f, $"+{Mathf.RoundToInt(first.Amount)}% REGEN", Art.Acid, 1.3f);
                    src.ShownAlive = src.Squad.Alive; src.Refresh();
                    break;
                case UltType.Fear:
                    for (int i = 0; i < 3; i++) { Fx.I.Ring(src.Center + Vector2.up * 2f, new Color(0.7f, 0.3f, 1f), 1f, 16f, 1.1f); yield return new WaitForSeconds(0.15f); }
                    foreach (var v in _views.Values.Where(v => v.Squad.Side != src.Squad.Side)) foreach (var f in v.Alive) f.Hit();
                    CameraRig.I.Shake(0.4f);
                    Fx.I.Number(new Vector2(0, -1f), "TERRIFIED  -ATK", new Color(0.8f, 0.5f, 1f), 1.4f);
                    break;
                case UltType.Quake:
                    CameraRig.I.Shake(1f);
                    Sfx.I.Play("boom", 1f, 0);
                    foreach (var e in related.Where(r => r.Target != r.Source))
                    {
                        var tgt = _views[e.Target];
                        Fx.I.Explosion(tgt.Center, 1.6f, new Color(1f, 0.35f, 0.2f));
                        Impact(tgt, e, src, new Color(1f, 0.85f, 0.3f));
                        yield return new WaitForSeconds(0.12f);
                    }
                    break;
            }
            src.Refresh();
            yield return new WaitForSeconds(0.35f);
        }

        IEnumerator CutIn(HeroDef hero, bool player)
        {
            _cutIn.gameObject.SetActive(true);
            var portrait = _cutIn.Find("portrait").GetComponent<Image>();
            var name = _cutIn.Find("name").GetComponent<TextMeshProUGUI>();
            var ult = _cutIn.Find("ult").GetComponent<TextMeshProUGUI>();
            var band = _cutIn.GetComponent<Image>();
            string spriteName = player ? Art.HeroSprite(hero.Id) : null;
            portrait.sprite = player ? Art.Get(spriteName) : Art.Get(Art.UnitSprite(_sim.Squads.First(s => s.Hero == hero).Unit.Id));
            name.text = hero.Name.ToUpperInvariant();
            ult.text = hero.UltName.ToUpperInvariant();
            ult.color = player ? Art.Orange : new Color(1f, 0.35f, 0.3f);
            band.color = player ? new Color(0.08f, 0.05f, 0.02f, 0.92f) : new Color(0.12f, 0.02f, 0.02f, 0.92f);
            _flash.color = new Color(1, 1, 1, 0.55f);
            float t = 0, dur = 0.85f;
            var pr = (RectTransform)portrait.transform;
            while (t < dur)
            {
                t += Time.deltaTime;
                float k = t / dur;
                float slide = k < 0.2f ? Mathf.SmoothStep(-700, 0, k / 0.2f) : k > 0.8f ? Mathf.SmoothStep(0, 700, (k - 0.8f) / 0.2f) : Mathf.Lerp(0, 40, (k - 0.2f) / 0.6f);
                pr.anchoredPosition = new Vector2((player ? 1 : -1) * slide + (player ? -260 : 260), 0);
                _cutIn.localScale = new Vector3(1, k < 0.1f ? k / 0.1f : k > 0.9f ? (1 - k) / 0.1f : 1, 1);
                _flash.color = new Color(1, 1, 1, Mathf.Max(0, 0.55f - t * 2.5f));
                yield return null;
            }
            _cutIn.gameObject.SetActive(false);
        }

        // ---------------- HUD ----------------

        void BuildHud()
        {
            var root = GameBoot.I.UiRoot;
            var full = GameBoot.I.UiFull;

            // Top gradient + bar
            var topShade = UI.Img(full, Art.Gradient, new Color(0, 0, 0, 0.75f), "topShade");
            topShade.type = Image.Type.Simple; topShade.rectTransform.HStretch(1, 420);
            var botShade = UI.Img(full, Art.Gradient, new Color(0, 0, 0, 0.85f), "botShade");
            botShade.type = Image.Type.Simple; botShade.rectTransform.HStretch(0, 720); botShade.rectTransform.localScale = new Vector3(1, -1, 1);

            var title = UI.Title(root, _level.Name, 44, Color.white);
            title.rectTransform.HStretch(1, 60, -24, 40);
            _round = UI.Txt(root, "", 32, Art.TextDim, TextAlignmentOptions.Center, true);
            _round.rectTransform.HStretch(1, 44, -86, 40);

            _enemyBar = Bar(root, 1, -150, Art.Red, out _enemyTotal, "HORDE");

            // Hero cards
            var cardsRow = UI.Rect(root, "cards").HStretch(0, 400, 24, 24);
            var march = _sim.Of(Side.Player).ToList();
            for (int i = 0; i < march.Count; i++)
                _cards.Add(BuildCard(cardsRow, march[i], i, march.Count));

            _playerBar = Bar(root, 0, 450, Art.Teal, out _playerTotal, "YOUR MARCH");

            // Controls (right side above bar)
            var auto = UI.Btn(root, "", null, UI.Style.Secondary, 30);
            auto.GetComponent<RectTransform>().At(1, 0, 200, 84, -24, 540);
            var autoLbl = UI.Txt(auto.transform, "", 30, Color.white, TextAlignmentOptions.Center, true); autoLbl.rectTransform.Fill();
            void SetAuto() { autoLbl.text = SaveData.Current.autoUlts ? "AUTO <color=#ff9a3c>ON</color>" : "AUTO OFF"; _sim.AutoPlayerUlts = SaveData.Current.autoUlts; }
            auto.onClick.AddListener(() => { SaveData.Current.autoUlts = !SaveData.Current.autoUlts; SaveData.Current.Save(); SetAuto(); Sfx.I.Play("ui"); });
            SetAuto();

            var spd = UI.Btn(root, "", null, UI.Style.Secondary, 30);
            spd.GetComponent<RectTransform>().At(1, 0, 140, 84, -236, 540);
            var spdLbl = UI.Txt(spd.transform, "", 32, Color.white, TextAlignmentOptions.Center, true); spdLbl.rectTransform.Fill();
            void SetSpd() => spdLbl.text = $"{SaveData.Current.speed}x";
            spd.onClick.AddListener(() => { SaveData.Current.speed = SaveData.Current.speed == 1 ? 2 : SaveData.Current.speed == 2 ? 3 : 1; SaveData.Current.Save(); SetSpd(); Sfx.I.Play("ui"); });
            SetSpd();

            var skip = UI.Btn(root, "SKIP", () => { _skip = true; Sfx.I.Play("ui"); }, UI.Style.Ghost, 30);
            skip.GetComponent<RectTransform>().At(0, 0, 160, 84, 24, 540);


            // Cut-in band
            var band = UI.Img(full, Art.White, Color.black, "cutin");
            band.type = Image.Type.Simple;
            _cutIn = band.rectTransform; _cutIn.HStretch(0.55f, 340);
            _cutIn.gameObject.AddComponent<RectMask2D>();
            var pic = UI.Pic(_cutIn, null, "portrait"); pic.rectTransform.At(0.5f, 0.5f, 520, 520);
            var nm = UI.Title(_cutIn, "", 40, Color.white); nm.name = "name"; nm.rectTransform.At(0.5f, 0.5f, 900, 60, 200, 60);
            var ul = UI.Title(_cutIn, "", 96, Art.Orange); ul.name = "ult"; ul.rectTransform.At(0.5f, 0.5f, 1000, 120, 200, -30);
            ul.fontStyle = FontStyles.Bold | FontStyles.Italic;
            _cutIn.gameObject.SetActive(false);

            _flash = UI.Img(full, Art.White, new Color(1, 1, 1, 0), "flash"); _flash.type = Image.Type.Simple; _flash.rectTransform.Fill();

            _banner = UI.Title(full, "", 150, Art.Orange);
            _banner.rectTransform.HStretch(0.55f, 220);
            _banner.fontStyle = FontStyles.Bold | FontStyles.Italic;
            _banner.gameObject.SetActive(false);
        }

        Image Bar(RectTransform root, float ay, float y, Color c, out TextMeshProUGUI total, string label)
        {
            var bg = UI.Panel(root, new Color(0, 0, 0, 0.6f));
            bg.rectTransform.HStretch(ay, 34, y, 60);
            var fill = UI.Img(bg.transform, Art.Rounded, c, "fill");
            fill.rectTransform.Fill(3, 3, 3, 3);
            fill.type = Image.Type.Filled; fill.fillMethod = Image.FillMethod.Horizontal; fill.sprite = Art.White;
            var lbl = UI.Txt(bg.transform, label, 26, Color.white, TextAlignmentOptions.Left, true);
            lbl.rectTransform.At(0, 1, 500, 36, 4, 38);
            total = UI.Txt(bg.transform, "", 30, Color.white, TextAlignmentOptions.Right, true);
            total.rectTransform.At(1, 1, 500, 36, -4, 40);
            return fill;
        }

        HeroCard BuildCard(RectTransform row, Squad sq, int i, int n)
        {
            float w = 300, gap = 30;
            float x = (i - (n - 1) / 2f) * (w + gap);
            var frame = UI.Panel(row, Art.Panel, true);
            frame.rectTransform.At(0.5f, 0, w, 380, x, 0);
            var card = new HeroCard { Squad = sq, Frame = frame };
            var glow = UI.Img(frame.transform, Art.RoundedBorder, Art.Orange, "glow");
            glow.rectTransform.Fill(-8, -8, -8, -8); glow.gameObject.AddComponent<Pulse>().Amount = 0.02f;
            card.Glow = glow;
            if (sq.Hero != null)
            {
                var por = UI.Pic(frame.transform, Art.Get(Art.HeroSprite(sq.Hero.Id)), "portrait");
                por.rectTransform.At(0.5f, 1, w - 20, w - 20, 0, -10);
                por.preserveAspect = false;
                card.Portrait = por;
                var ebg = UI.Img(frame.transform, Art.White, new Color(0, 0, 0, 0.8f), "ebg"); ebg.type = Image.Type.Simple;
                ebg.rectTransform.At(0.5f, 1, w - 20, 16, 0, -w + 4);
                card.Energy = UI.Img(ebg.transform, Art.White, Art.Orange, "energy");
                card.Energy.type = Image.Type.Filled; card.Energy.fillMethod = Image.FillMethod.Horizontal; card.Energy.rectTransform.Fill();
                var nm = UI.Txt(frame.transform, sq.Hero.UltName.ToUpperInvariant(), 26, Color.white, TextAlignmentOptions.Center, true);
                nm.rectTransform.At(0.5f, 0, w, 32, 0, 50);
                card.Status = UI.Txt(frame.transform, "", 34, Art.Orange, TextAlignmentOptions.Center, true);
                card.Status.rectTransform.At(0.5f, 1, w, 50, 0, -140);
                card.Status.outlineWidth = 0.2f; card.Status.outlineColor = new Color32(0, 0, 0, 255);
                card.Btn = UI.Clickable(frame, () =>
                {
                    if (_sim.QueueUltimate(sq.Id)) { _wakeEarly = true; Sfx.I.Play("ui"); }
                });
            }
            else
            {
                var pic = UI.Pic(frame.transform, Art.Get(Art.UnitSprite(sq.Unit.Id)), "unit");
                pic.rectTransform.At(0.5f, 1, w - 40, w - 40, 0, -20);
                var nm = UI.Txt(frame.transform, "NO HERO", 26, Art.TextDim, TextAlignmentOptions.Center, true);
                nm.rectTransform.At(0.5f, 0, w, 32, 0, 50);
            }
            card.Count = UI.Txt(frame.transform, "", 30, Color.white, TextAlignmentOptions.Center, true);
            card.Count.rectTransform.At(0.5f, 0, w, 36, 0, 12);
            return card;
        }

        void UpdateHud()
        {
            if (_sim == null) return;
            _round.text = $"ROUND {Mathf.Max(1, _sim.Round)} / {BattleSim.MaxRounds}";
            float eNow = _views.Values.Where(v => !v.IsPlayer).Sum(v => Mathf.Max(0, v.ShownAlive) / v.Squad.Initial * Weight(v.Squad));
            float eMax = _views.Values.Where(v => !v.IsPlayer).Sum(v => Weight(v.Squad));
            float pNow = _views.Values.Where(v => v.IsPlayer).Sum(v => Mathf.Max(0, v.ShownAlive));
            float pMax = _views.Values.Where(v => v.IsPlayer).Sum(v => v.Squad.Initial);
            _enemyBar.fillAmount = Mathf.Lerp(_enemyBar.fillAmount, eNow / eMax, Time.deltaTime * 8);
            _playerBar.fillAmount = Mathf.Lerp(_playerBar.fillAmount, pNow / pMax, Time.deltaTime * 8);
            _enemyTotal.text = $"{Mathf.CeilToInt(eNow / eMax * 100)}%";
            _playerTotal.text = $"{UI.Num(pNow)} / {UI.Num(pMax)}";
            foreach (var c in _cards)
            {
                var v = _views[c.Squad.Id];
                bool alive = v.ShownAlive >= 0.5f;
                c.Count.text = $"T{c.Squad.Tier} {c.Squad.Unit.Name}  <color=#9adfe0>{UI.Num(Mathf.Max(0, v.ShownAlive))}</color>";
                if (c.Squad.Hero == null) { c.Glow.enabled = false; continue; }
                c.Energy.fillAmount = Mathf.Lerp(c.Energy.fillAmount, c.Squad.Energy / BattleSim.MaxEnergy, Time.deltaTime * 10);
                bool queued = _sim.IsQueued(c.Squad.Id);
                bool ready = alive && c.Squad.UltReady && !_sim.Finished;
                c.Glow.enabled = ready;
                c.Status.text = !alive ? "<color=#ff5544>DOWN</color>" : queued ? "QUEUED" : ready ? (_sim.AutoPlayerUlts ? "AUTO" : "TAP!") : "";
                c.Portrait.color = alive ? Color.white : new Color(0.3f, 0.3f, 0.3f);
            }
        }

        static float Weight(Squad s) => s.Initial * s.Stats.Hp;

        IEnumerator Banner(string text, Color c, float time)
        {
            _banner.gameObject.SetActive(true);
            _banner.text = text; _banner.color = c;
            float t = 0;
            while (t < time)
            {
                t += Time.deltaTime;
                float k = t / time;
                float s = k < 0.15f ? Mathf.Lerp(2.2f, 1f, Mathf.SmoothStep(0, 1, k / 0.15f)) : 1f + (k - 0.15f) * 0.06f;
                _banner.rectTransform.localScale = Vector3.one * s;
                _banner.alpha = k < 0.1f ? k / 0.1f : k > 0.85f ? (1 - k) / 0.15f : 1;
                yield return null;
            }
            _banner.gameObject.SetActive(false);
        }
    }

    public class Flicker : MonoBehaviour
    {
        SpriteRenderer _sr; Color _base; float _seed;
        void Awake() { _sr = GetComponent<SpriteRenderer>(); _base = _sr.color; _seed = Random.value * 100; }
        void Update() => _sr.color = _base * (0.75f + 0.4f * Mathf.PerlinNoise(Time.time * 6f, _seed));
    }
}
