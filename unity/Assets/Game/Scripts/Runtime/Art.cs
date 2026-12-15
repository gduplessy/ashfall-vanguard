using System.Collections.Generic;
using UnityEngine;

namespace Ashfall
{
    /// <summary>Loads generated sprites and builds procedural FX/UI textures at boot.</summary>
    public static class Art
    {
        static readonly Dictionary<string, Sprite> _cache = new Dictionary<string, Sprite>();

        public static Material Additive, AdditiveHot, Unlit, Lit;
        public static Sprite Glow, Dot, Smoke, Streak, Ring, Shadow, Splat, White, Rounded, RoundedBorder, Gradient, Circle, Crack, Hex, Star;

        public static readonly Color Orange = new Color(1f, 0.56f, 0.16f);
        public static readonly Color Teal = new Color(0.26f, 0.86f, 0.84f);
        public static readonly Color Red = new Color(0.92f, 0.22f, 0.2f);
        public static readonly Color Acid = new Color(0.55f, 1f, 0.25f);
        public static readonly Color Panel = new Color(0.06f, 0.07f, 0.08f, 0.9f);
        public static readonly Color PanelLight = new Color(0.13f, 0.14f, 0.16f, 0.95f);
        public static readonly Color TextDim = new Color(0.7f, 0.72f, 0.74f);

        public static void Init()
        {
            Additive = new Material(Resources.Load<Material>("Materials/Additive"));
            AdditiveHot = new Material(Additive); AdditiveHot.SetFloat("_Intensity", 6f);
            Unlit = Resources.Load<Material>("Materials/Unlit");
            // Light2D-lit sprites render magenta on some mobile GPUs (seen on Tensor G5 / PowerVR).
            // World sprites are unlit; lighting is faked with additive glow sprites.
            Lit = Unlit;

            Glow = Make("glow", 128, (x, y) => { float d = R(x, y); return new Color(1, 1, 1, Mathf.Pow(Mathf.Clamp01(1 - d), 2.2f)); });
            Dot = Make("dot", 64, (x, y) => { float d = R(x, y); return new Color(1, 1, 1, Mathf.Clamp01((1 - d) * 4f)); });
            Circle = Make("circle", 256, (x, y) => { float d = R(x, y); return new Color(1, 1, 1, Mathf.Clamp01((1 - d) * 60f)); });
            // Fold the angle into one half-point, then test against its straight edge.
            // The Android TMP atlas doesn't include the rating glyphs.
            Star = Make("rating", 96, (x, y) =>
            {
                const float step = Mathf.PI / 5f;
                float a = Mathf.Abs(Mathf.Repeat(Mathf.Atan2(x - 0.5f, y - 0.5f) + step, 2f * step) - step);
                float d = R(x, y);
                float edge = 0.97f - d * (Mathf.Cos(a) + 2.37f * Mathf.Sin(a));
                return new Color(1, 1, 1, Mathf.Clamp01(edge * 21f + 0.5f));
            });
            Smoke = Make("smoke", 128, (x, y) =>
            {
                float d = R(x, y);
                float n = Mathf.PerlinNoise(x * 4.1f + 3, y * 4.1f + 7) * 0.6f + Mathf.PerlinNoise(x * 9f, y * 9f) * 0.4f;
                return new Color(1, 1, 1, Mathf.Clamp01((1 - d) * 1.6f - 0.25f) * Mathf.Lerp(0.4f, 1f, n));
            });
            Streak = Make("streak", 64, (x, y) =>
            {
                float dx = Mathf.Abs(x - 0.5f) * 2f, dy = Mathf.Abs(y - 0.5f) * 2f;
                return new Color(1, 1, 1, Mathf.Clamp01(1 - dy) * Mathf.Pow(Mathf.Clamp01(1 - dx), 0.6f));
            });
            Ring = Make("ring", 256, (x, y) => { float d = R(x, y); return new Color(1, 1, 1, Mathf.Clamp01(1 - Mathf.Abs(d - 0.85f) * 12f)); });
            Shadow = Make("shadow", 128, (x, y) => { float d = R(x, y); return new Color(0, 0, 0, Mathf.Clamp01(1 - d) * 0.9f); });
            Splat = Make("splat", 128, (x, y) =>
            {
                float d = R(x, y);
                float n = Mathf.PerlinNoise(x * 6 + 11, y * 6 + 5);
                return new Color(1, 1, 1, Mathf.Clamp01((0.75f - d + (n - 0.5f) * 0.7f) * 6f));
            });
            Crack = Make("crack", 128, (x, y) =>
            {
                float a = Mathf.Atan2(y - 0.5f, x - 0.5f) * 3f;
                float d = R(x, y);
                float lines = Mathf.Abs(Mathf.Sin(a + Mathf.PerlinNoise(x * 5, y * 5) * 4f));
                return new Color(0, 0, 0, Mathf.Clamp01((0.06f - lines * 0.4f) * 20f) * Mathf.Clamp01(1 - d) * 0.8f);
            });
            Hex = Make("hex", 128, (x, y) =>
            {
                float d = R(x, y);
                float edge = Mathf.Clamp01(1 - Mathf.Abs(d - 0.9f) * 10f);
                float fill = Mathf.Clamp01(1 - d) * 0.25f;
                return new Color(1, 1, 1, Mathf.Max(edge, fill));
            });
            White = Make("white", 8, (x, y) => Color.white);
            Gradient = Make("gradient", 64, (x, y) => new Color(1, 1, 1, y));
            Rounded = RoundedRect(64, 22, 0f);
            RoundedBorder = RoundedRect(64, 22, 3f);
        }

        static float R(float x, float y) => Mathf.Sqrt((x - 0.5f) * (x - 0.5f) + (y - 0.5f) * (y - 0.5f)) * 2f;

        static Sprite Make(string name, int size, System.Func<float, float, Color> f)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    px[y * size + x] = f((x + 0.5f) / size, (y + 0.5f) / size);
            t.SetPixels(px); t.Apply(true, true);
            return Sprite.Create(t, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        }

        /// <summary>9-sliced rounded rect; border > 0 gives an outline-only sprite.</summary>
        static Sprite RoundedRect(int size, float radius, float border)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color[size * size];
            float h = size / 2f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float qx = Mathf.Abs(x + 0.5f - h) - (h - radius), qy = Mathf.Abs(y + 0.5f - h) - (h - radius);
                    float outside = new Vector2(Mathf.Max(qx, 0), Mathf.Max(qy, 0)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0) - radius;
                    float a = Mathf.Clamp01(0.5f - outside);
                    if (border > 0) a *= Mathf.Clamp01(outside + border + 0.5f);
                    px[y * size + x] = new Color(1, 1, 1, a);
                }
            t.SetPixels(px); t.Apply(false, true);
            float b = radius + 2;
            return Sprite.Create(t, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
        }

        public enum StageVariant { Dusk, NightRain, FoggyDawn }
        public static StageVariant CurrentVariant { get; private set; }
        public static Color StageTint { get; private set; } = Color.white;

        static Sprite _loadedStageSprite;

        /// <summary>Stage map for this run: base, _b (night rain) or _c (foggy dawn), rolled when the stage is opened.</summary>
        public static Sprite StageMap(string baseName)
        {
            if (_mapRoll.Key != baseName || _loadedStageSprite == null)
            {
                StageTint = Color.white;
                int v = Random.Range(0, 3);
                string pick = v == 0 ? baseName : baseName + (v == 1 ? "_b" : "_c");
                Sprite loaded = Resources.Load<Sprite>("Art/" + pick);
                if (loaded == null)
                {
                    loaded = Resources.Load<Sprite>("Art/" + baseName);
                    if (loaded != null)
                        pick = baseName;
                    else
                    {
                        // Sector 5-8 fallback: first try this sector's own bespoke base lane (e.g. lane_21/26/31/36),
                        // otherwise wrap deterministically to Sectors 1-4 with a biome tint.
                        bool isArena = baseName.StartsWith("arena_");
                        int lvl = 1;
                        int idx = baseName.IndexOf('_');
                        if (idx >= 0) int.TryParse(baseName.Substring(idx + 1), out lvl);
                        int sector = (Mathf.Max(1, lvl) - 1) / 5;
                        int sectorBaseLvl = sector * 5 + 1;
                        string sectorBase = (isArena ? "arena_" : "lane_") + (isArena ? (sector + 1) * 5 : sectorBaseLvl).ToString("00");
                        string sectorPick = v == 0 ? sectorBase : sectorBase + (v == 1 ? "_b" : "_c");
                        loaded = Resources.Load<Sprite>("Art/" + sectorPick);
                        if (loaded != null) pick = sectorPick;
                        else { loaded = Resources.Load<Sprite>("Art/" + sectorBase); if (loaded != null) pick = sectorBase; }
                        if (loaded == null)
                        {
                            int wrapped = ((Mathf.Max(1, lvl) - 1) % 20) + 1;
                            if (isArena && wrapped % 5 != 0) wrapped = ((wrapped - 1) / 5 + 1) * 5;
                            if (!isArena && wrapped % 5 == 0) wrapped = Mathf.Max(1, wrapped - 1);
                            string fbBase = (isArena ? "arena_" : "lane_") + wrapped.ToString("00");
                            string fbPick = v == 0 ? fbBase : fbBase + (v == 1 ? "_b" : "_c");
                            loaded = Resources.Load<Sprite>("Art/" + fbPick);
                            if (loaded != null) pick = fbPick;
                            else { pick = fbBase; loaded = Resources.Load<Sprite>("Art/" + fbBase); }
                            StageTint = sector == 4 ? new Color(0.75f, 0.9f, 1f) :
                                        sector == 5 ? new Color(0.72f, 0.85f, 0.88f) :
                                        sector == 6 ? new Color(1f, 0.85f, 0.68f) :
                                        sector >= 7 ? new Color(1f, 0.72f, 0.72f) : Color.white;
                        }
                    }
                }
                if (_loadedStageSprite != null && _loadedStageSprite != loaded)
                    UnloadStageMap();
                _loadedStageSprite = loaded;
                CurrentVariant = pick.EndsWith("_b") ? StageVariant.NightRain : pick.EndsWith("_c") ? StageVariant.FoggyDawn : StageVariant.Dusk;
                _mapRoll = new KeyValuePair<string, string>(baseName, pick);
            }
            return _loadedStageSprite;
        }

        /// <summary>Unload the currently resident stage map texture from VRAM/RAM when leaving combat/formation.</summary>
        public static void UnloadStageMap()
        {
            if (_loadedStageSprite != null)
            {
                var tex = _loadedStageSprite.texture;
                Resources.UnloadAsset(_loadedStageSprite);
                if (tex != null) Resources.UnloadAsset(tex);
                _loadedStageSprite = null;
            }
        }
        /// <summary>Forget the rolled variant so the next run of any stage rolls again.</summary>
        public static void RerollStageMap() => _mapRoll = default;
        static KeyValuePair<string, string> _mapRoll;

        public static Sprite Get(string name, bool silent = false)
        {
            if (string.IsNullOrEmpty(name)) return null;
            if (_cache.TryGetValue(name, out var s)) return s;
            s = Resources.Load<Sprite>("Art/" + name);
            if (s == null && !silent) Debug.LogWarning($"[Art] missing sprite {name}");
            _cache[name] = s;
            return s;
        }

        public static Sprite GetWithFallback(string name, string fallback)
        {
            var s = Get(name, silent: true);
            return s != null ? s : Get(fallback);
        }

        public static Sprite ZombieSprite(string kind, out Color tint)
        {
            var bespoke = Get("zombie_" + kind, silent: true);
            if (bespoke != null) { tint = Color.white; return bespoke; }
            switch (kind)
            {
                case "runner": tint = new Color(1f, 0.72f, 0.55f); return Get("zombie_shambler");
                case "bloater": tint = new Color(0.72f, 1f, 0.35f); return Get("zombie_spitter");
                case "shielder": tint = new Color(0.65f, 0.82f, 1f); return Get("zombie_brute");
                case "howler": tint = new Color(0.88f, 0.52f, 1f); return Get("zombie_spitter");
                case "stalker": tint = new Color(1f, 0.45f, 0.45f); return Get("zombie_shambler");
                default: tint = Color.white; return Get("zombie_shambler");
            }
        }

        public static Sprite BarrelSprite(out Color tint)
        {
            var bespoke = Get("prop_barrel", silent: true);
            if (bespoke != null) { tint = Color.white; return bespoke; }
            tint = new Color(1f, 0.32f, 0.22f);
            return Get("crate_supply") ?? Rounded;
        }

        public static Sprite BossSprite(string bossId, out Color tint)
        {
            var bespoke = Get(bossId, silent: true);
            if (bespoke != null) { tint = Color.white; return bespoke; }
            switch (bossId)
            {
                case "boss_frostjaw": tint = new Color(0.65f, 0.92f, 1f); return Get("boss_matriarch");
                case "boss_wyrm": tint = new Color(0.75f, 0.88f, 0.78f); return Get("boss_leviathan");
                case "boss_helios": tint = new Color(1f, 0.82f, 0.45f); return Get("boss_choir");
                case "boss_sovereign": tint = new Color(1f, 0.55f, 0.55f); return Get("boss_ironhide");
                default: tint = Color.white; return Get("boss_matriarch");
            }
        }

        public static Sprite HeroPortrait(string heroId)
        {
            string fallback = heroId == "volt" ? "hero_juno" : heroId == "kestrel" ? "hero_brick" : "hero_vex";
            return GetWithFallback(HeroSprite(heroId), fallback);
        }

        public static Sprite UnitPortrait(string unitId, out Color tint)
        {
            if (unitId.StartsWith("boss_")) return BossSprite(unitId, out tint);
            if (unitId == "brawler" || unitId == "marksman" || unitId == "rig") { tint = Color.white; return Get("troop_" + unitId); }
            return ZombieSprite(unitId, out tint);
        }

        public static string UnitSprite(string unitId) => unitId.StartsWith("boss_") ? unitId :
            (unitId == "brawler" || unitId == "marksman" || unitId == "rig") ? "troop_" + unitId : "zombie_" + unitId;

        public static string HeroSprite(string heroId) => "hero_" + heroId;

        public static Color ClassColor(Sim.UnitClass c) => c == Sim.UnitClass.Melee ? new Color(0.95f, 0.45f, 0.25f)
            : c == Sim.UnitClass.Ranged ? new Color(0.35f, 0.8f, 0.95f) : new Color(0.95f, 0.8f, 0.3f);

        public static string ClassName(Sim.UnitClass c) => c == Sim.UnitClass.Melee ? "MELEE" : c == Sim.UnitClass.Ranged ? "RANGED" : "HEAVY";
    }
}
