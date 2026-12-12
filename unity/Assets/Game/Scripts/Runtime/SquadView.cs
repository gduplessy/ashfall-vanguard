using System.Collections.Generic;
using System.Linq;
using Ashfall.Sim;
using TMPro;
using UnityEngine;

namespace Ashfall
{
    /// <summary>One animated soldier/zombie sprite.</summary>
    public class Figure : MonoBehaviour
    {
        public SpriteRenderer Sr, Shadow;
        public Vector2 Home;
        public float Height;
        public bool Dead;
        float _phase, _lungeT = -1, _lungeDur, _lungeDist, _recoil, _hit, _dieT = -1, _spawnT, _bobAmp;
        Vector2 _lungeDir, _marchFrom;
        float _marchT = 1, _marchDur = 1;
        Color _tint = Color.white;
        float _scale;

        public void Init(Sprite s, float scale, bool flip, Vector2 home, float bobAmp)
        {
            Sr = gameObject.AddComponent<SpriteRenderer>();
            Sr.sprite = s; Sr.flipX = flip; Sr.sharedMaterial = Art.Lit;
            _scale = scale;
            transform.localScale = Vector3.one * scale;
            Height = s.bounds.size.y * scale;
            var sh = new GameObject("shadow"); sh.transform.SetParent(transform, false);
            Shadow = sh.AddComponent<SpriteRenderer>();
            Shadow.sprite = Art.Shadow; Shadow.sharedMaterial = Art.Unlit; Shadow.color = new Color(0, 0, 0, 0.55f);
            float w = s.bounds.size.x * 0.75f;
            sh.transform.localScale = new Vector3(w, w * 0.32f, 1);
            Home = home; _phase = Random.value * 10f; _bobAmp = bobAmp;
            transform.position = home;
        }

        public void MarchIn(Vector2 from, float dur, float delay)
        {
            _marchFrom = from; _marchDur = dur; _marchT = -delay / dur;
        }

        public Vector2 Pos => transform.position;
        public Vector2 Muzzle => (Vector2)transform.position + new Vector2(0, Height * 0.62f);
        public Vector2 Chest => (Vector2)transform.position + new Vector2(0, Height * 0.5f);

        public void Lunge(Vector2 dir, float dist, float dur) { _lungeDir = dir.normalized; _lungeDist = dist; _lungeDur = dur; _lungeT = 0; }
        public void Recoil() => _recoil = 1f;
        public void Hit() { _hit = 1f; }
        public void Tint(Color c) => _tint = c;

        public void Die()
        {
            if (Dead) return;
            Dead = true; _dieT = 0;
        }

        public void Revive()
        {
            Dead = false; _dieT = -1; _spawnT = 1f;
            gameObject.SetActive(true);
            transform.rotation = Quaternion.identity;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            Vector2 pos = Home;
            if (_marchT < 1)
            {
                _marchT += dt / _marchDur;
                float k = Mathf.Clamp01(_marchT);
                k = 1 - (1 - k) * (1 - k);
                pos = Vector2.Lerp(_marchFrom, Home, k);
                pos.y += Mathf.Abs(Mathf.Sin(_marchT * 18f + _phase)) * 0.08f;
            }
            if (_dieT >= 0)
            {
                _dieT += dt;
                float k = Mathf.Clamp01(_dieT / 0.55f);
                transform.rotation = Quaternion.Euler(0, 0, (Sr.flipX ? -1 : 1) * 85f * k * k);
                var c = Sr.color; c.a = 1 - Mathf.Clamp01((_dieT - 0.35f) / 0.5f); Sr.color = c;
                Shadow.color = new Color(0, 0, 0, 0.55f * c.a);
                transform.position = pos + new Vector2(0, -0.15f * k);
                if (_dieT > 0.9f) gameObject.SetActive(false);
                return;
            }
            float t = Time.time;
            float bob = Mathf.Sin(t * 2.4f + _phase) * _bobAmp;
            float breathe = 1 + Mathf.Sin(t * 2.4f + _phase) * 0.012f;
            Vector2 lunge = Vector2.zero;
            if (_lungeT >= 0)
            {
                _lungeT += dt / _lungeDur;
                float k = _lungeT < 0.35f ? Mathf.SmoothStep(0, 1, _lungeT / 0.35f) : Mathf.SmoothStep(1, 0, (_lungeT - 0.35f) / 0.65f);
                lunge = _lungeDir * _lungeDist * k;
                if (_lungeT >= 1) _lungeT = -1;
            }
            _recoil = Mathf.Max(0, _recoil - dt * 9f);
            _hit = Mathf.Max(0, _hit - dt * 6f);
            _spawnT = Mathf.Max(0, _spawnT - dt * 2f);
            pos += lunge + new Vector2(0, bob - _recoil * 0.06f);
            transform.position = pos;
            transform.localScale = new Vector3(_scale * (1 + _recoil * 0.04f), _scale * breathe * (1 - _recoil * 0.03f), 1);
            var col = Color.Lerp(_tint, new Color(1f, 0.35f, 0.3f), _hit);
            col.a = 1 - _spawnT;
            Sr.color = col;
            Sr.sortingOrder = Mathf.RoundToInt(-pos.y * 100);
            Shadow.sortingOrder = Sr.sortingOrder - 1;
            Shadow.transform.position = new Vector3(pos.x, pos.y - lunge.y * 0f, 0);
        }
    }

    /// <summary>Visual cluster representing one sim squad.</summary>
    public class SquadView
    {
        public Squad Squad;
        public Vector2 Center;
        public readonly List<Figure> Figures = new List<Figure>();
        public float ShownAlive;
        public bool IsPlayer => Squad.Side == Side.Player;
        public Transform Root;
        int _max;
        TextMeshPro _label;
        SpriteRenderer _barFill, _barBg, _heroIcon, _aura;
        float _barW;

        static readonly Dictionary<string, (int count, int cols, float sx, float sy, float size, bool byWidth, int facing, float bob)> Layout = new Dictionary<string, (int, int, float, float, float, bool, int, float)>
        {
            ["brawler"] = (12, 4, 0.78f, 0.52f, 1.35f, false, 1, 0.02f),
            ["marksman"] = (10, 4, 0.82f, 0.55f, 1.2f, false, -1, 0.01f),
            ["rig"] = (4, 2, 2.0f, 1.0f, 2.1f, true, -1, 0.015f),
            ["shambler"] = (18, 5, 0.72f, 0.5f, 1.4f, false, 1, 0.04f),
            ["spitter"] = (12, 4, 0.85f, 0.55f, 1.35f, false, -1, 0.035f),
            ["brute"] = (5, 3, 1.4f, 0.9f, 2.15f, false, -1, 0.03f),
        };

        public SquadView(Squad squad, Vector2 center, Transform parent)
        {
            Squad = squad; Center = center; ShownAlive = squad.Alive;
            Root = new GameObject($"Squad{squad.Id}").transform; Root.SetParent(parent, false);
            var sprite = Art.Get(Art.UnitSprite(squad.Unit.Id));
            bool boss = squad.Unit.IsBoss;
            var L = boss ? (1, 1, 0f, 0f, 4.6f, false, 0, 0.05f) : Layout[squad.Unit.Id];
            _max = L.Item1;
            float size = L.Item5;
            var b = sprite.bounds.size;
            float scale = boss ? size / Mathf.Max(b.x, b.y) : L.Item6 ? size / b.x : size / b.y;
            int desired = center.x < -0.5f ? 1 : center.x > 0.5f ? -1 : 0;
            int rows = Mathf.CeilToInt(_max / (float)L.Item2);
            float dirY = IsPlayer ? -1 : 1; // rows extend away from the enemy
            for (int i = 0; i < _max; i++)
            {
                int r = i / L.Item2, c = i % L.Item2;
                int inRow = Mathf.Min(L.Item2, _max - r * L.Item2);
                float x = (c - (inRow - 1) / 2f) * L.Item3 + (r % 2 == 1 ? L.Item3 * 0.25f : 0) + Random.Range(-0.1f, 0.1f);
                float y = (r - (rows - 1) / 2f) * L.Item4 * dirY + Random.Range(-0.08f, 0.08f);
                var go = new GameObject("fig"); go.transform.SetParent(Root, false);
                var f = go.AddComponent<Figure>();
                int face = desired != 0 ? desired : (Random.value < 0.5f ? 1 : -1);
                bool flip = L.Item7 != 0 && face != L.Item7;
                f.Init(sprite, scale * Random.Range(0.96f, 1.04f), flip, center + new Vector2(x, y), L.Item8);
                Figures.Add(f);
            }
            BuildLabel(boss);
        }

        void BuildLabel(bool boss)
        {
            var go = new GameObject("label"); go.transform.SetParent(Root, false);
            float top = Figures.Max(f => f.Home.y + f.Height) + 0.25f;
            float bottom = Figures.Min(f => f.Home.y) - 0.55f;
            go.transform.position = new Vector3(Center.x, IsPlayer ? bottom : top, 0);
            _barW = boss ? 3.2f : 1.9f;
            _barBg = MakeBar(go.transform, new Color(0, 0, 0, 0.75f), _barW + 0.08f, 0.2f, 30010);
            _barFill = MakeBar(go.transform, IsPlayer ? Art.Teal : Art.Red, _barW, 0.13f, 30011);
            _barFill.transform.localPosition = new Vector3(-_barW / 2, 0, 0);
            _label = new GameObject("count").AddComponent<TextMeshPro>();
            _label.transform.SetParent(go.transform, false);
            _label.transform.localPosition = new Vector3(0, 0.32f, 0);
            _label.fontSize = 4.2f; _label.alignment = TextAlignmentOptions.Center; _label.fontStyle = FontStyles.Bold;
            _label.textWrappingMode = TextWrappingModes.NoWrap;
            _label.outlineWidth = 0.25f; _label.outlineColor = new Color32(0, 0, 0, 220);
            _label.sortingOrder = 30012;
            if (Squad.Hero != null && IsPlayer)
            {
                var hi = new GameObject("hero"); hi.transform.SetParent(go.transform, false);
                _heroIcon = hi.AddComponent<SpriteRenderer>();
                _heroIcon.sprite = Art.Get(Art.HeroSprite(Squad.Hero.Id));
                _heroIcon.sortingOrder = 30012;
                float s = 0.62f / _heroIcon.sprite.bounds.size.y;
                hi.transform.localScale = Vector3.one * s;
                hi.transform.localPosition = new Vector3(-_barW / 2 - 0.42f, 0.12f, 0);
            }
            var aura = new GameObject("aura"); aura.transform.SetParent(Root, false);
            aura.transform.position = Center;
            _aura = aura.AddComponent<SpriteRenderer>();
            _aura.sprite = Art.Glow; _aura.sharedMaterial = Art.Additive; _aura.sortingOrder = -28000;
            aura.transform.localScale = new Vector3(4.2f, 2.2f, 1);
            _aura.color = new Color(0, 0, 0, 0);
            Refresh();
        }

        static SpriteRenderer MakeBar(Transform parent, Color c, float w, float h, int order)
        {
            var go = new GameObject("bar"); go.transform.SetParent(parent, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = Art.White; sr.color = c; sr.sortingOrder = order;
            // White sprite is 8px @ 8ppu => 1 unit; pivot center. Shift so scale grows from the left edge.
            sr.drawMode = SpriteDrawMode.Simple;
            go.transform.localScale = new Vector3(w, h, 1);
            return sr;
        }

        public void Refresh()
        {
            float k = Squad.Initial > 0 ? Mathf.Clamp01(ShownAlive / Squad.Initial) : 0;
            _barFill.transform.localScale = new Vector3(_barW * k, 0.13f, 1);
            _barFill.transform.localPosition = new Vector3(-_barW / 2 + _barW * k / 2, 0, 0);
            string name = Squad.Unit.IsBoss ? Squad.Unit.Name.ToUpperInvariant() : $"T{Squad.Tier} {Squad.Unit.Name}";
            _label.text = Squad.Unit.IsBoss ? $"{name}  <color=#ffb070>{Mathf.CeilToInt(k * 100)}%</color>" : $"<size=70%>{name}</size>  {UI.Num(Mathf.Max(0, ShownAlive))}";
            bool alive = ShownAlive >= 0.5f;
            _label.alpha = alive ? 1 : 0.35f;

            // Buff aura: orange for atk up, blue for shield, purple for fear, red flicker for burning.
            Color a = new Color(0, 0, 0, 0);
            if (Squad.BuffSum("dmgTaken") > 0) a = new Color(0.3f, 0.6f, 1f, 0.5f);
            else if (Squad.BuffSum("atk") > 0) a = new Color(1f, 0.5f, 0.15f, 0.55f);
            else if (Squad.BuffSum("atk") < 0) a = new Color(0.6f, 0.25f, 1f, 0.5f);
            if (!alive) a.a = 0;
            _aura.color = a;
            _shield = Squad.BuffSum("dmgTaken") > 0;
            _burning = Squad.Buffs.Any(x => x.Kind == "dot") && alive;
        }

        bool _shield, _burning;
        float _fireAcc;

        public void Tick(float dt)
        {
            if (_burning)
            {
                _fireAcc += dt * 28f;
                while (_fireAcc > 1) { _fireAcc--; var f = RandomAlive(); if (f) Fx.I.Fire(f.Pos + new Vector2(0, f.Height * 0.3f), 0.3f); }
            }
            if (_aura.color.a > 0) { var c = _aura.color; c.a = c.a * 0.8f + 0.2f * (0.4f + 0.2f * Mathf.Sin(Time.time * 4)); _aura.color = c; }
        }

        public IEnumerable<Figure> Alive => Figures.Where(f => !f.Dead);
        public Figure RandomAlive()
        {
            var a = Figures.Where(f => !f.Dead).ToList();
            return a.Count == 0 ? null : a[Random.Range(0, a.Count)];
        }

        public Vector2 Front
        {
            get
            {
                var a = Alive.ToList();
                if (a.Count == 0) return Center;
                float y = IsPlayer ? a.Max(f => f.Home.y) : a.Min(f => f.Home.y);
                return new Vector2(Center.x, y);
            }
        }

        public Vector2 HitPoint()
        {
            var f = RandomAlive();
            return f ? f.Chest + Random.insideUnitCircle * 0.12f : Center;
        }

        /// <summary>Kill or revive figures so visible count matches troop share.</summary>
        public void SyncFigures(bool zombie)
        {
            int want = ShownAlive < 0.5f ? 0 : Mathf.Clamp(Mathf.CeilToInt(_max * ShownAlive / Squad.Initial), 1, _max);
            var alive = Figures.Where(f => !f.Dead).ToList();
            while (alive.Count > want)
            {
                // Front-most figures fall first.
                var f = IsPlayer ? alive.OrderByDescending(x => x.Home.y).Take(3).OrderBy(_ => Random.value).First()
                                 : alive.OrderBy(x => x.Home.y).Take(3).OrderBy(_ => Random.value).First();
                f.Die();
                alive.Remove(f);
                Fx.I.Blood(f.Chest, 8, zombie ? new Color(0.35f, 0.45f, 0.15f) : new Color(0.55f, 0.04f, 0.03f));
                Fx.I.Decal(f.Pos, zombie ? new Color(0.2f, 0.28f, 0.08f, 0.7f) : new Color(0.35f, 0.02f, 0.02f, 0.7f), Random.Range(0.5f, 0.9f));
            }
            if (alive.Count < want)
                foreach (var f in Figures.Where(f => f.Dead).Take(want - alive.Count)) f.Revive();
            Refresh();
        }
    }
}
