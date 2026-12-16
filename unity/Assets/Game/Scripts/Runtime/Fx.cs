using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Ashfall
{
    /// <summary>Pooled sprite-particle system, flash lights, decals and floating combat text.</summary>
    public class Fx : MonoBehaviour
    {
        public static Fx I { get; private set; }

        class P
        {
            public Transform T; public SpriteRenderer Sr;
            public Vector2 Pos, Vel; public float Life, Max, Grav, Drag, RotVel, S0, S1;
            public Color C0, C1; public bool Active; public bool Stretch; public bool CustomScale;
            public int ActiveIdx = -1;
        }

        class Txt
        {
            public TextMeshPro T; public float Life, Max; public Vector3 Vel; public bool Active; public float Scale; public bool Crit; public float Tilt;
            // Word callouts ("SMG!", "+20% DAMAGE!", ult names) get their own reserved, non-overlapping slots.
            public bool Callout; public float HalfW, HalfH;
        }

        // Combat text never enters the top HUD band (zone title, loadout, boss bar) or the bottom card/airstrike band.
        // World units at ortho size 11.5 (~105 px per unit on a 2400-tall reference).
        const float TopReserve = 2.75f, BottomReserve = 5.3f, SideMargin = 0.2f;
        float _yMin = -1e6f, _yMax = 1e6f, _xMin = -1e6f, _xMax = 1e6f;

        const int PoolSize = 900;
        const int DecalPoolSize = 160;
        readonly List<P> _ps = new List<P>(PoolSize);
        readonly List<P> _activePs = new List<P>(PoolSize);
        readonly List<Txt> _ts = new List<Txt>();
        readonly SpriteRenderer[] _decals = new SpriteRenderer[DecalPoolSize];
        int _next, _decalCursor, _txtSeq;
        Transform _root;
        public bool Ambient;

        void Awake()
        {
            I = this;
            _root = new GameObject("FxRoot").transform;
            for (int i = 0; i < PoolSize; i++)
            {
                var go = new GameObject("p"); go.transform.SetParent(_root, false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.enabled = false;
                _ps.Add(new P { T = go.transform, Sr = sr });
            }
            for (int i = 0; i < DecalPoolSize; i++)
            {
                var go = new GameObject("d"); go.transform.SetParent(_root, false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sharedMaterial = Art.Lit; sr.sortingOrder = -29000; sr.enabled = false;
                _decals[i] = sr;
            }
            for (int i = 0; i < 40; i++)
            {
                var go = new GameObject("dmg"); go.transform.SetParent(_root, false);
                var t = go.AddComponent<TextMeshPro>();
                t.alignment = TextAlignmentOptions.Center; t.fontStyle = FontStyles.Bold;
                t.textWrappingMode = TextWrappingModes.NoWrap;
                t.outlineWidth = 0.3f; t.outlineColor = new Color32(14, 6, 2, 255);
                t.enableVertexGradient = true;
                t.sortingOrder = 30000;
                // Soft drop shadow so numbers read over bright additive VFX and busy floors.
                var m = t.fontMaterial;
                if (m != null && m.HasProperty(ShaderUtilities.ID_UnderlayColor))
                {
                    m.EnableKeyword(ShaderUtilities.Keyword_Underlay);
                    m.SetColor(ShaderUtilities.ID_UnderlayColor, new Color(0, 0, 0, 0.65f));
                    m.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, 0.35f);
                    m.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -0.45f);
                    m.SetFloat(ShaderUtilities.ID_UnderlayDilate, 0.3f);
                    m.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0.25f);
                }
                go.SetActive(false);
                _ts.Add(new Txt { T = t });
            }
        }

        public void ClearAll()
        {
            for (int i = 0; i < _activePs.Count; i++) { var p = _activePs[i]; p.Active = false; p.ActiveIdx = -1; p.Sr.enabled = false; }
            _activePs.Clear();
            foreach (var t in _ts) { t.Active = false; t.T.gameObject.SetActive(false); }
            for (int i = 0; i < DecalPoolSize; i++) if (_decals[i]) _decals[i].enabled = false;
            _decalCursor = 0;
            _muzzleCount = 0;
            Ambient = false;
        }

        P Spawn(Sprite s, Material m, Vector2 pos, Vector2 vel, float life, Color c0, Color c1, float s0, float s1, int order, float grav = 0, float drag = 0, float rot = 0, float rotVel = 0)
        {
            P p = null;
            for (int i = 0; i < PoolSize; i++)
            {
                var c = _ps[(_next + i) % PoolSize];
                if (!c.Active) { p = c; _next = (_next + i + 1) % PoolSize; break; }
            }
            if (p == null) { p = _ps[_next]; _next = (_next + 1) % PoolSize; } // steal oldest-ish
            if (!p.Active)
            {
                p.Active = true;
                p.ActiveIdx = _activePs.Count;
                _activePs.Add(p);
                p.Sr.enabled = true;
            }
            p.Stretch = false; p.CustomScale = false;
            p.Pos = pos;
            p.T.position = new Vector3(pos.x, pos.y, 0);
            p.T.rotation = Quaternion.Euler(0, 0, rot);
            p.Sr.sprite = s; p.Sr.sharedMaterial = m; p.Sr.sortingOrder = order; p.Sr.color = c0;
            p.Vel = vel; p.Life = 0; p.Max = life; p.C0 = c0; p.C1 = c1; p.S0 = s0; p.S1 = s1; p.Grav = grav; p.Drag = drag; p.RotVel = rotVel;
            p.T.localScale = Vector3.one * s0;
            return p;
        }

        static int Order(float y, int bias = 0) => Mathf.RoundToInt(-y * 100) + bias;

        void Update()
        {
            float dt = Time.deltaTime;
            TickMuzzles(dt);
            for (int i = _activePs.Count - 1; i >= 0; i--)
            {
                var p = _activePs[i];
                p.Life += dt;
                float k = p.Life / p.Max;
                if (k >= 1f)
                {
                    p.Active = false;
                    p.Sr.enabled = false;
                    int last = _activePs.Count - 1;
                    if (i != last) { var tail = _activePs[last]; _activePs[i] = tail; tail.ActiveIdx = i; }
                    _activePs.RemoveAt(last);
                    p.ActiveIdx = -1;
                    continue;
                }
                p.Vel.y -= p.Grav * dt;
                p.Vel *= 1f / (1f + p.Drag * dt);
                p.Pos += p.Vel * dt;
                p.T.position = new Vector3(p.Pos.x, p.Pos.y, 0);
                if (p.Stretch)
                {
                    float sp = p.Vel.magnitude;
                    p.T.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(p.Vel.y, p.Vel.x) * Mathf.Rad2Deg);
                    float s = Mathf.Lerp(p.S0, p.S1, k);
                    p.T.localScale = new Vector3(s * (1 + sp * 0.12f), s, 1);
                }
                else
                {
                    if (p.RotVel != 0) p.T.Rotate(0, 0, p.RotVel * dt);
                    if (!p.CustomScale) p.T.localScale = Vector3.one * Mathf.Lerp(p.S0, p.S1, k);
                }
                p.Sr.color = Color.Lerp(p.C0, p.C1, k);
            }
            UpdateTextBounds();
            for (int i = 0; i < _ts.Count; i++)
            {
                var t = _ts[i];
                if (!t.Active) continue;
                t.Life += dt;
                float k = t.Life / t.Max;
                if (k >= 1) { t.Active = false; t.T.gameObject.SetActive(false); continue; }
                t.T.transform.position = ClampToView(t, t.T.transform.position + t.Vel * dt);
                t.Vel *= 1f / (1f + 4.5f * dt);
                if (!t.Callout) t.Vel.y -= 1.2f * dt; // callouts hold their slot instead of sagging into the next one
                // Punch in (overshoot), settle, hold, then shrink + fade on the way out.
                // Overshoot is modest so a fresh number never balloons over the impact flash it labels.
                float peak = t.Crit ? 1.45f : t.Callout ? 1.15f : 1.3f;
                float pop;
                if (k < 0.07f) pop = Mathf.Lerp(0.3f, peak, k / 0.07f);
                else if (k < 0.2f) pop = Mathf.Lerp(peak, 1f, (k - 0.07f) / 0.13f);
                else if (k > 0.72f) pop = Mathf.Lerp(1f, 0.72f, (k - 0.72f) / 0.28f);
                else pop = 1f;
                t.T.transform.localScale = Vector3.one * t.Scale * pop;
                if (t.Crit && k < 0.25f)
                    t.T.transform.localRotation = Quaternion.Euler(0, 0, t.Tilt + Mathf.Sin(t.Life * 70f) * 6f * (1f - k / 0.25f));
                var c = t.T.color; c.a = k > 0.72f ? 1 - (k - 0.72f) / 0.28f : 1; t.T.color = c;
            }
            if (Ambient) AmbientTick(dt);
        }

        float _emberAcc, _smokeAcc, _weatherAcc;
        void AmbientTick(float dt)
        {
            var cam = GameBoot.I.Cam;
            float h = cam.orthographicSize, w = h * cam.aspect;
            if (Art.CurrentVariant == Art.StageVariant.NightRain)
            {
                _weatherAcc += dt * 42f;
                while (_weatherAcc > 1)
                {
                    _weatherAcc--;
                    var pos = new Vector2(Random.Range(-w - 1f, w + 2f), h + 1f);
                    var vel = new Vector2(-3.5f, -24f);
                    var p = Spawn(Art.Streak, Art.Additive, pos, vel, Random.Range(0.7f, 1.1f),
                        new Color(0.65f, 0.82f, 1f, 0.32f), new Color(0.5f, 0.7f, 1f, 0.1f), 0.14f, 0.12f, 31900);
                    p.Stretch = true;
                }
            }
            else if (Art.CurrentVariant == Art.StageVariant.FoggyDawn)
            {
                _weatherAcc += dt * 18f;
                while (_weatherAcc > 1)
                {
                    _weatherAcc--;
                    var pos = new Vector2(Random.Range(-w - 1f, w + 1f), h + 0.5f);
                    Spawn(Art.Dot, Art.Unlit, pos, new Vector2(Random.Range(-0.9f, -0.2f), Random.Range(-1.8f, -0.9f)), Random.Range(5f, 9f),
                        new Color(0.85f, 0.84f, 0.82f, 0.45f), new Color(0.8f, 0.8f, 0.8f, 0f), Random.Range(0.06f, 0.13f), 0.04f, 31900);
                }
            }
            _emberAcc += dt * 14f;
            while (_emberAcc > 1)
            {
                _emberAcc--;
                var pos = new Vector2(Random.Range(-w, w), -h - 0.5f);
                var c = Color.Lerp(Art.Orange, new Color(1, 0.85f, 0.4f), Random.value);
                Spawn(Art.Dot, Art.AdditiveHot, pos, new Vector2(Random.Range(-0.6f, 0.6f), Random.Range(1.4f, 3.2f)), Random.Range(5f, 9f),
                    c, new Color(c.r, c.g * 0.4f, 0, 0), Random.Range(0.05f, 0.12f), 0.02f, 32000, -0.05f, 0.1f);
            }
            _smokeAcc += dt * 2.2f;
            while (_smokeAcc > 1)
            {
                _smokeAcc--;
                float side = Random.value < 0.5f ? -1 : 1;
                var pos = new Vector2(side * Random.Range(w * 0.6f, w * 1.1f), Random.Range(-h, h));
                Spawn(Art.Smoke, Art.Unlit, pos, new Vector2(-side * Random.Range(0.1f, 0.3f), Random.Range(0.1f, 0.4f)), Random.Range(6f, 10f),
                    new Color(0.15f, 0.14f, 0.13f, 0.35f), new Color(0.1f, 0.1f, 0.1f, 0f), Random.Range(3f, 5f), Random.Range(6f, 9f), -30000, 0, 0, Random.Range(0, 360), Random.Range(-8, 8));
            }
        }

        // ---------- Public effects ----------

        public void Flash(Vector2 pos, Color c, float intensity, float radius, float life = 0.18f)
        {
            // Fake light: a soft additive glow instead of a Light2D.
            Glow(pos, c * Mathf.Clamp01(0.25f + intensity * 0.18f), radius * 1.4f, life * 1.3f);
        }

        // Muzzle flashes are staggered over a few frames (a ripple of fire, not one synchronized white strobe)
        // and capped per frame so a full squad volley never blankets the troops it comes from.
        struct PendingMuzzle { public Vector2 Pos, Dir; public float T; }
        const int MuzzleQueueSize = 48, MuzzlePerFrame = 4;
        readonly PendingMuzzle[] _muzzleQ = new PendingMuzzle[MuzzleQueueSize];
        int _muzzleCount, _muzzleThisFrame;

        public void MuzzleFlash(Vector2 pos, Vector2 dir)
        {
            float delay = Random.Range(0f, 0.09f);
            if (delay < 0.015f || _muzzleCount >= MuzzleQueueSize) { EmitMuzzle(pos, dir); return; }
            _muzzleQ[_muzzleCount++] = new PendingMuzzle { Pos = pos, Dir = dir, T = delay };
        }

        void TickMuzzles(float dt)
        {
            _muzzleThisFrame = 0;
            for (int i = _muzzleCount - 1; i >= 0; i--)
            {
                _muzzleQ[i].T -= dt;
                if (_muzzleQ[i].T > 0f) continue;
                var m = _muzzleQ[i];
                _muzzleQ[i] = _muzzleQ[--_muzzleCount];
                EmitMuzzle(m.Pos, m.Dir);
            }
        }

        void EmitMuzzle(Vector2 pos, Vector2 dir)
        {
            if (_muzzleThisFrame >= MuzzlePerFrame) return; // overdraw cap: the volley still reads through tracers
            _muzzleThisFrame++;
            float ang = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
            float s = Random.Range(0.8f, 1.1f);
            // Small warm amber tongue pushed ahead of the barrel so it never covers the shooter's silhouette.
            var p = Spawn(Art.Streak, Art.Additive, pos + dir * 0.24f, Vector2.zero, 0.05f, new Color(1f, 0.7f, 0.3f, 0.85f), new Color(1f, 0.35f, 0.05f, 0), 1f, 1f, 31000, 0, 0, ang);
            p.CustomScale = true;
            p.T.localScale = new Vector3(0.42f * s, 0.13f * s, 1);
            // Pinpoint hot core (only this tiny dot drives bloom) and a faint, small warm halo.
            Spawn(Art.Dot, Art.AdditiveHot, pos + dir * 0.12f, Vector2.zero, 0.04f, new Color(1f, 0.88f, 0.6f), new Color(1f, 0.5f, 0.1f, 0), 0.15f * s, 0.07f, 31001);
            Spawn(Art.Glow, Art.Additive, pos + dir * 0.12f, Vector2.zero, 0.06f, new Color(1f, 0.55f, 0.2f, 0.4f), new Color(1f, 0.3f, 0f, 0), 0.42f * s, 0.26f, 30990);
        }

        public void Tracer(Vector2 from, Vector2 to, Color c, float speed = 38f)
        {
            var d = to - from; float dist = d.magnitude;
            if (dist < 0.01f || speed <= 0f) return;
            var dirn = d / dist;
            if (dist > 14f)
            {
                // Long screen-crossing passes (airstrike jets) keep their bold contrail look.
                var jet = Spawn(Art.Streak, Art.AdditiveHot, from, dirn * speed, dist / speed, c, c, 0.22f, 0.22f, 31000);
                jet.Stretch = true;
                return;
            }
            // Gun rounds: slim fixed-length needles (no speed-stretched blobs), so individual shots read as
            // bullets travelling to a target instead of fat glowing bars over the squad.
            float ang = Mathf.Atan2(dirn.y, dirn.x) * Mathf.Rad2Deg;
            float len = Mathf.Min(0.95f, 0.3f + dist * 0.07f);
            float life = Mathf.Max(0.03f, (dist - len * 0.5f) / speed);
            var start = from + dirn * (len * 0.5f);
            var body = Spawn(Art.Streak, Art.Additive, start, dirn * speed, life, new Color(c.r, c.g * 0.92f, c.b * 0.75f, 0.85f), new Color(c.r, c.g * 0.8f, c.b * 0.5f, 0.55f), 1f, 1f, 31000, 0, 0, ang);
            body.CustomScale = true;
            body.T.localScale = new Vector3(len, 0.1f, 1);
            var core = Spawn(Art.Streak, Art.AdditiveHot, start + dirn * (len * 0.2f), dirn * speed, life, new Color(1f, 0.95f, 0.82f, 0.9f), new Color(1f, 0.9f, 0.7f, 0.6f), 1f, 1f, 31001, 0, 0, ang);
            core.CustomScale = true;
            core.T.localScale = new Vector3(len * 0.45f, 0.04f, 1);
        }

        public void Sparks(Vector2 pos, int n, Color c)
        {
            // Small-count sparks are bullet impacts: a crisp, tiny, sub-bloom hit pop marks exactly where the round landed.
            if (n <= 4)
            {
                Spawn(Art.Glow, Art.Additive, pos, Vector2.zero, 0.08f, new Color(c.r, c.g, c.b, 0.6f), new Color(c.r, c.g * 0.5f, 0f, 0), 0.5f, 0.22f, 31020);
                Spawn(Art.Dot, Art.Additive, pos, Vector2.zero, 0.05f, new Color(1f, 0.97f, 0.88f, 0.95f), new Color(1f, 0.8f, 0.5f, 0), 0.2f, 0.08f, 31021);
            }
            for (int i = 0; i < n; i++)
            {
                var v = Random.insideUnitCircle.normalized * Random.Range(2f, 7f) + Vector2.up * 1.5f;
                var p = Spawn(Art.Streak, Art.AdditiveHot, pos, v, Random.Range(0.15f, 0.35f), c, new Color(c.r, c.g * 0.3f, 0, 0), 0.12f, 0.05f, 31000, 9f, 2f);
                p.Stretch = true;
            }
        }

        public void Blood(Vector2 pos, int n, Color c)
        {
            for (int i = 0; i < n; i++)
            {
                var v = Random.insideUnitCircle * 3f + Vector2.up * Random.Range(1f, 3f);
                Spawn(Art.Dot, Art.Lit, pos, v, Random.Range(0.3f, 0.6f), c, new Color(c.r, c.g, c.b, 0), Random.Range(0.12f, 0.22f), 0.06f, Order(pos.y, 50), 10f, 1f);
            }
        }

        public void Decal(Vector2 pos, Color c, float size, Sprite s = null)
        {
            var sr = _decals[_decalCursor];
            _decalCursor = (_decalCursor + 1) % DecalPoolSize;
            var t = sr.transform;
            t.position = pos;
            t.rotation = Quaternion.Euler(0, 0, Random.Range(0, 360));
            t.localScale = new Vector3(size, size * 0.55f, 1);
            sr.sprite = s ?? Art.Splat;
            sr.color = c;
            sr.enabled = true;
        }

        public void Explosion(Vector2 pos, float scale, Color tint)
        {
            Flash(pos, tint, 4f * scale, 5f * scale, 0.35f);
            Spawn(Art.Glow, Art.AdditiveHot, pos, Vector2.zero, 0.25f, Color.white, new Color(tint.r, tint.g * 0.5f, 0, 0), 1.5f * scale, 3.5f * scale, 31500);
            Spawn(Art.Ring, Art.Additive, pos, Vector2.zero, 0.35f, new Color(1, 0.8f, 0.5f), new Color(1, 0.4f, 0.1f, 0), 0.5f * scale, 4f * scale, 31400);
            // Hot white core + 4-point flare sells the first frame of the blast.
            Spawn(Art.Glow, Art.AdditiveHot, pos, Vector2.zero, 0.09f, new Color(1f, 1f, 0.9f), new Color(1f, 0.8f, 0.4f, 0), 1.1f * scale, 2.2f * scale, 31600);
            float fa = Random.Range(0f, 45f);
            for (int i = 0; i < 2; i++)
            {
                var fl = Spawn(Art.Streak, Art.AdditiveHot, pos, Vector2.zero, 0.14f, new Color(1f, 0.95f, 0.75f), new Color(1f, 0.5f, 0.1f, 0), 1f, 1f, 31610, 0, 0, fa + i * 90f);
                fl.CustomScale = true;
                fl.T.localScale = new Vector3(4.2f * scale, 0.32f * scale, 1);
            }
            // Delayed secondary shockwave ring (starts larger, thinner, faster fade).
            Spawn(Art.Ring, Art.Additive, pos, Vector2.zero, 0.22f, new Color(1f, 0.95f, 0.8f, 0.7f), new Color(1f, 0.6f, 0.2f, 0), 1.2f * scale, 5.5f * scale, 31410);
            // Heavy ember chunks that arc out and fall.
            for (int i = 0; i < 6; i++)
            {
                var v = new Vector2(Random.Range(-5f, 5f), Random.Range(3f, 7.5f)) * Mathf.Sqrt(scale);
                Spawn(Art.Dot, Art.AdditiveHot, pos, v, Random.Range(0.5f, 0.85f), new Color(1f, 0.85f, 0.45f), new Color(1f, 0.25f, 0f, 0), 0.16f * scale, 0.06f, 31500, 14f, 0.8f);
            }
            for (int i = 0; i < 10; i++)
            {
                var v = Random.insideUnitCircle * 2.5f * scale + Vector2.up * scale;
                Spawn(Art.Smoke, Art.AdditiveHot, pos, v, Random.Range(0.3f, 0.5f), new Color(1, 0.6f, 0.2f), new Color(0.6f, 0.1f, 0, 0), 0.6f * scale, 1.6f * scale, 31300, 0, 3f, Random.Range(0, 360), Random.Range(-90, 90));
            }
            for (int i = 0; i < 8; i++)
            {
                var v = Random.insideUnitCircle * 1.2f * scale + Vector2.up * 0.8f;
                Spawn(Art.Smoke, Art.Unlit, pos, v, Random.Range(1.2f, 2.2f), new Color(0.12f, 0.11f, 0.1f, 0.8f), new Color(0.1f, 0.1f, 0.1f, 0), 0.8f * scale, 2.6f * scale, Order(pos.y, 200), -0.4f, 1.5f, Random.Range(0, 360), Random.Range(-30, 30));
            }
            Sparks(pos, (int)(14 * scale), new Color(1, 0.75f, 0.35f));
            Decal(pos, new Color(0, 0, 0, 0.55f), 1.6f * scale, Art.Crack);
        }

        public void Ring(Vector2 pos, Color c, float from, float to, float life = 0.5f)
            => Spawn(Art.Ring, Art.Additive, pos, Vector2.zero, life, c, new Color(c.r, c.g, c.b, 0), from, to, 31200);

        public void Glow(Vector2 pos, Color c, float size, float life)
            => Spawn(Art.Glow, Art.Additive, pos, Vector2.zero, life, c, new Color(c.r, c.g, c.b, 0), size, size * 1.3f, 31100);

        public void Rising(Vector2 pos, Sprite s, Color c, int n, float spread)
        {
            for (int i = 0; i < n; i++)
            {
                var o = Random.insideUnitCircle * spread;
                Spawn(s, Art.Additive, pos + o, new Vector2(0, Random.Range(1.5f, 3f)), Random.Range(0.6f, 1.1f), c, new Color(c.r, c.g, c.b, 0), Random.Range(0.2f, 0.4f), 0.1f, 31000);
            }
        }

        public void Fire(Vector2 pos, float spread)
        {
            var o = new Vector2(Random.Range(-spread, spread), Random.Range(-spread * 0.4f, spread * 0.4f));
            var c = Color.Lerp(new Color(1, 0.5f, 0.1f), new Color(1, 0.85f, 0.3f), Random.value);
            Spawn(Art.Smoke, Art.AdditiveHot, pos + o, new Vector2(Random.Range(-0.2f, 0.2f), Random.Range(1.2f, 2.2f)), Random.Range(0.4f, 0.7f), c, new Color(0.6f, 0.05f, 0, 0), 0.4f, 0.1f, Order(pos.y + o.y, 300), 0, 0, Random.Range(0, 360), 120);
        }

        public void FlameJet(Vector2 from, Vector2 to)
        {
            float life = Random.Range(0.28f, 0.4f);
            var c = Color.Lerp(new Color(1, 0.55f, 0.15f), new Color(1, 0.9f, 0.45f), Random.value);
            Spawn(Art.Smoke, Art.AdditiveHot, from, (to - from) / life, life, c, new Color(0.7f, 0.08f, 0, 0), 0.25f, 0.9f, 31000, -1.5f, 0.6f, Random.Range(0, 360), Random.Range(-200, 200));
        }

        public void LightningArc(Vector2 from, Vector2 to, Color c)
        {
            const int segs = 4;
            Vector2 prev = from;
            Vector2 dir = to - from;
            Vector2 perp = dir.sqrMagnitude > 0.001f ? new Vector2(-dir.y, dir.x).normalized : Vector2.right;
            for (int i = 1; i <= segs; i++)
            {
                float t = i / (float)segs;
                Vector2 next = i == segs ? to : Vector2.Lerp(from, to, t) + perp * Random.Range(-0.35f, 0.35f);
                Vector2 d = next - prev;
                float len = Mathf.Max(0.05f, d.magnitude);
                float ang = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
                var p = Spawn(Art.Streak, Art.AdditiveHot, (prev + next) * 0.5f, Vector2.zero, 0.12f, c, new Color(c.r, c.g, c.b, 0), 1f, 1f, 31400, 0, 0, ang);
                p.CustomScale = true;
                p.T.localScale = new Vector3(len * 1.15f, 0.22f, 1);
                prev = next;
            }
            Glow(to, c, 0.9f, 0.14f);
        }

        public void Beam(Vector2 from, float height, float width, Color c)
        {
            var center = from + new Vector2(0, height * 0.5f);
            var p = Spawn(Art.Streak, Art.AdditiveHot, center, Vector2.zero, 0.08f, c, new Color(c.r, c.g, c.b, 0), 1f, 1f, 31350, 0, 0, 90f);
            p.CustomScale = true;
            p.T.localScale = new Vector3(height, width, 1);
            var core = Spawn(Art.Streak, Art.AdditiveHot, center, Vector2.zero, 0.06f, Color.white, new Color(1, 1, 1, 0), 1f, 1f, 31360, 0, 0, 90f);
            core.CustomScale = true;
            core.T.localScale = new Vector3(height, width * 0.38f, 1);
        }

        public void Debris(Vector2 pos, Color c)
        {
            var v = new Vector2(Random.Range(-4f, 4f), Random.Range(3f, 8f));
            Spawn(Art.White, Art.Lit, pos, v, Random.Range(0.6f, 1f), c, new Color(c.r, c.g, c.b, 0), Random.Range(0.12f, 0.25f), 0.1f, Order(pos.y, 400), 16f, 0.5f, Random.Range(0, 360), Random.Range(-600, 600));
        }

        /// <summary>Lobbed glowing projectile (acid spit, firebomb). Returns flight time.</summary>
        public float Lob(Vector2 from, Vector2 to, Color c, float time = 0.45f)
        {
            var d = to - from;
            float g = 14f;
            var v = new Vector2(d.x / time, d.y / time + 0.5f * g * time);
            Spawn(Art.Glow, Art.AdditiveHot, from, v, time, c, c, 0.55f, 0.45f, 31000, g);
            Spawn(Art.Dot, Art.AdditiveHot, from, v, time, Color.white, c, 0.22f, 0.18f, 31001, g);
            return time;
        }

        void UpdateTextBounds()
        {
            var gb = GameBoot.I;
            var cam = gb != null ? gb.Cam : null;
            if (cam == null) { _yMin = _xMin = -1e6f; _yMax = _xMax = 1e6f; return; }
            float h = cam.orthographicSize, w = h * cam.aspect;
            var c = cam.transform.position;
            _yMax = c.y + h - TopReserve;
            _yMin = c.y - h + BottomReserve;
            _xMin = c.x - w + SideMargin;
            _xMax = c.x + w - SideMargin;
        }

        /// <summary>Keeps a text's whole box on screen, below the top HUD band and above the bottom HUD band.</summary>
        Vector3 ClampToView(Txt t, Vector3 p)
        {
            float x0 = _xMin + t.HalfW, x1 = _xMax - t.HalfW;
            p.x = x0 > x1 ? (_xMin + _xMax) * 0.5f : Mathf.Clamp(p.x, x0, x1);
            float y0 = _yMin + t.HalfH, y1 = _yMax - t.HalfH;
            if (y0 < y1) p.y = Mathf.Clamp(p.y, y0, y1);
            return p;
        }

        /// <summary>Moves a new text up (dir 1) or down (dir -1) until its box clears every obstacle box.
        /// Callouts block everything for their whole life; young numbers block other numbers. Allocation-free.</summary>
        Vector3 Sweep(Txt self, Vector3 p, float dir)
        {
            for (int pass = 0; pass < 8; pass++)
            {
                bool moved = false;
                for (int i = 0; i < _ts.Count; i++)
                {
                    var o = _ts[i];
                    if (o == self || !o.Active) continue;
                    if (!o.Callout && (self.Callout || o.Life > 0.5f)) continue;
                    var op = o.T.transform.position;
                    float gapY = self.HalfH + o.HalfH + 0.05f;
                    if (Mathf.Abs(p.x - op.x) < self.HalfW + o.HalfW && Mathf.Abs(p.y - op.y) < gapY)
                    {
                        p.y = op.y + dir * gapY;
                        moved = true;
                    }
                }
                if (!moved) break;
            }
            return p;
        }

        /// <summary>Finds a free slot: stack upward first; if that would run into the top HUD band, stack downward.</summary>
        Vector3 Place(Txt self, Vector3 p)
        {
            p = ClampToView(self, p);
            float y0 = p.y;
            // Bound a number's travel so a big burst never throws it far from its target.
            float maxMove = self.Callout ? 1e6f : 1.6f * Mathf.Max(0.5f, self.Scale);
            var up = Sweep(self, p, 1f);
            if (up.y + self.HalfH <= _yMax && up.y - y0 <= maxMove) return up;
            var down = Sweep(self, p, -1f);
            if (down.y - self.HalfH >= _yMin && y0 - down.y <= maxMove) return down;
            up.y = Mathf.Min(up.y, y0 + maxMove);
            return ClampToView(self, up);
        }

        static bool HasLetter(string s)
        {
            for (int i = 0; i < s.Length; i++) if (char.IsLetter(s[i])) return true;
            return false;
        }

        public void Number(Vector3 pos, string text, Color c, float scale = 1f)
        {
            if (string.IsNullOrEmpty(text) || _ts.Count == 0) return;
            Txt t = null;
            float oldest = -1f;
            Txt oldestT = null;
            for (int i = 0; i < _ts.Count; i++)
            {
                var cand = _ts[i];
                if (!cand.Active) { t = cand; break; }
                float age = cand.Life / cand.Max;
                if (age > oldest) { oldest = age; oldestT = cand; }
            }
            if (t == null) t = oldestT; // recycle the most-faded number instead of dropping the new one

            bool crit = text.StartsWith("CRIT", System.StringComparison.Ordinal);
            int numLen = 0;
            if (crit && text.Length > 5 && text[4] == ' ')
            {
                numLen = text.Length - 5;
                text = "<size=55%><cspace=0.08em>CRIT!</cspace></size>\n" + text.Substring(5);
            }
            // Word callouts (weapon pickups, buffs, ult names, status) are a separate, calmer class than numbers.
            bool callout = !crit && HasLetter(text);

            t.Active = true; t.Life = 0; t.Crit = crit; t.Callout = callout;
            t.Max = crit ? 1.1f : callout ? 1.35f : 1.0f;
            // Size caps: callouts ~42-54 px, numbers <= ~78 px, crits <= ~76 px at a 1080-wide reference.
            t.Scale = crit ? Mathf.Min(scale, 1f) * 1.12f
                : callout ? Mathf.Clamp(scale * 0.7f, 0.62f, 0.8f)
                : Mathf.Min(scale, 1.15f);
            t.Tilt = crit ? Random.Range(-7f, 7f) : 0f;
            int len = crit ? Mathf.Max(numLen, 3) : text.Length;
            t.HalfW = 0.5f * len * 0.38f * t.Scale + 0.1f;
            t.HalfH = (crit ? 0.46f : 0.3f) * t.Scale + 0.03f;
            t.T.gameObject.SetActive(true);
            t.T.text = text;
            t.T.fontSize = 6.5f;
            t.T.fontStyle = crit ? (FontStyles.Bold | FontStyles.Italic) : FontStyles.Bold;
            t.T.lineSpacing = crit ? -22f : 0f;
            t.T.characterSpacing = callout ? 3f : 0f;
            // Bright top -> saturated bottom gradient reads as "hot" and stays legible on any floor.
            Color top, bot;
            if (crit) { top = new Color(1f, 1f, 0.82f); bot = new Color(1f, 0.42f, 0.08f); }
            else { top = Color.Lerp(c, Color.white, 0.6f); bot = new Color(c.r * 0.92f, c.g * 0.78f, c.b * 0.7f); }
            top.a = 1f; bot.a = 1f;
            t.T.colorGradient = new VertexGradient(top, top, bot, bot);
            t.T.color = Color.white;
            // Above all world VFX (max 32767); callouts sit above numbers so a word is never cut by a digit.
            t.T.sortingOrder = 32100 + (callout ? 256 : 0) + (_txtSeq++ & 255);
            t.T.transform.localRotation = Quaternion.Euler(0, 0, t.Tilt);
            if (callout)
            {
                // Stable slot just above the event, no sideways scatter: stacked callouts read as a tidy column.
                t.T.transform.position = Place(t, pos + new Vector3(0, 0.35f, 0));
                t.Vel = new Vector3(0, 0.7f, 0);
            }
            else
            {
                float side = Random.value < 0.5f ? -1f : 1f;
                t.T.transform.position = Place(t, pos + new Vector3(side * Random.Range(0.1f, 0.45f), Random.Range(-0.1f, 0.2f), 0));
                t.Vel = new Vector3(side * Random.Range(0.6f, 1.4f), crit ? 3.6f : 3.0f, 0);
            }
            t.T.transform.localScale = Vector3.one * t.Scale * 0.3f;
        }
    }

    /// <summary>Camera shake, slow cinematic drift, and pause-safe hit-stop.</summary>
    public class CameraRig : MonoBehaviour
    {
        public static CameraRig I { get; private set; }
        float _trauma; Vector3 _base; public bool Drift;
        bool _inHitStop; Coroutine _hitStopCo;
        void Awake() { I = this; _base = transform.position; }
        void OnDisable() { if (_inHitStop) { _inHitStop = false; if (Time.timeScale > 0.01f) Time.timeScale = 1f; } }
        public void Shake(float amount) => _trauma = Mathf.Min(1f, _trauma + amount);
        public void ResetPos() { transform.position = _base; _trauma = 0; }
        public void HitStop(float unscaledSeconds = 0.045f)
        {
            if (Time.timeScale <= 0.01f) return; // NEVER unpause a paused game
            if (_hitStopCo != null) StopCoroutine(_hitStopCo);
            _hitStopCo = StartCoroutine(HitStopRoutine(unscaledSeconds));
        }
        IEnumerator HitStopRoutine(float sec)
        {
            _inHitStop = true;
            Time.timeScale = 0.08f;
            try
            {
#if ASHFALL_PREVIEW && UNITY_STANDALONE_WIN
                // Frame capture can be slower or faster than real time. Don't let disk I/O
                // change how many simulated ticks are spent in hit-stop.
                if (PreviewReplay.Recording)
                {
                    int frames = Mathf.Max(1, Mathf.CeilToInt(sec * Time.captureFramerate));
                    for (int i = 0; i < frames; i++) yield return null;
                }
                else
#endif
                    yield return new WaitForSecondsRealtime(sec);
            }
            finally
            {
                _inHitStop = false;
                if (Time.timeScale > 0.01f) Time.timeScale = 1f;
                _hitStopCo = null;
            }
        }
        void LateUpdate()
        {
            float t = Time.time;
            var drift = Drift ? new Vector3(Mathf.Sin(t * 0.13f) * 0.15f, Mathf.Sin(t * 0.09f) * 0.12f, 0) : Vector3.zero;
            float s = _trauma * _trauma;
            var shake = new Vector3((Mathf.PerlinNoise(t * 25, 1) - 0.5f) * 1.2f * s, (Mathf.PerlinNoise(1, t * 25) - 0.5f) * 1.2f * s, 0);
            transform.position = _base + drift + shake;
            transform.rotation = Quaternion.Euler(0, 0, (Mathf.PerlinNoise(t * 20, 5) - 0.5f) * 3f * s);
            _trauma = Mathf.Max(0, _trauma - Time.unscaledDeltaTime * 1.6f);
        }
    }
}
