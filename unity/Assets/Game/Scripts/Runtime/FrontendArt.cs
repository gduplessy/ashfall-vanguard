using UnityEngine;

namespace Ashfall
{
    /// <summary>
    /// Procedural front-end art built once on first use (no APK cost, ~2 small RGBA textures).
    /// Campaign stage markers: a weathered riveted steel shield-pin (MarkerPlate) and the grimy painted recess
    /// inside it (MarkerInset). Both are grayscale so state colors come from Image tint; both share the same
    /// canvas so they align when given the same rect.
    /// </summary>
    public static class FrontendArt
    {
        public const int MarkerW = 160, MarkerH = 184;
        /// <summary>Height / width of the marker canvas; size marker rects as (w, w * MarkerAspect).</summary>
        public const float MarkerAspect = MarkerH / (float)MarkerW;
        const float InsetDepth = 17f;

        static Sprite _plate, _inset;
        public static Sprite MarkerPlate => _plate != null ? _plate : (_plate = BuildMarker(false));
        public static Sprite MarkerInset => _inset != null ? _inset : (_inset = BuildMarker(true));

        /// <summary>Signed distance (pixels, positive inside) to a shield with chamfered top corners and a pin point at the bottom.</summary>
        static float ShieldDist(float x, float y)
        {
            const float hw = MarkerW * 0.5f - 3f, top = MarkerH - 3f, tipY = 3f, chamfer = 20f;
            const float midY = MarkerH * 0.44f;
            float dx = Mathf.Abs(x - MarkerW * 0.5f);
            float side = hw - dx;
            float topD = top - y;
            float cham = (hw - chamfer - dx - (y - top)) * 0.7071f;
            if (y >= midY) return Mathf.Min(side, Mathf.Min(topD, cham));
            float h = midY - tipY;
            float slant = (hw * (y - tipY) - dx * h) / Mathf.Sqrt(hw * hw + h * h);
            return Mathf.Min(side, slant);
        }

        static Sprite BuildMarker(bool inset)
        {
            var t = new Texture2D(MarkerW, MarkerH, TextureFormat.RGBA32, true)
            { name = inset ? "fe_marker_inset" : "fe_marker_plate", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color[MarkerW * MarkerH];
            float hw = MarkerW * 0.5f - 3f, midY = MarkerH * 0.44f;
            // Rivets sit on the steel rim, clear of the recess.
            var rivets = new Vector2[]
            {
                new Vector2(MarkerW * 0.5f - hw + 13f, MarkerH - 24f), new Vector2(MarkerW * 0.5f + hw - 13f, MarkerH - 24f),
                new Vector2(MarkerW * 0.5f - hw + 10f, midY + 6f), new Vector2(MarkerW * 0.5f + hw - 10f, midY + 6f),
            };
            for (int py = 0; py < MarkerH; py++)
                for (int pxi = 0; pxi < MarkerW; pxi++)
                {
                    float x = pxi + 0.5f, y = py + 0.5f;
                    float d = ShieldDist(x, y);
                    float coarse = Mathf.PerlinNoise(x * 0.045f + 3.1f, y * 0.045f + 8.7f);
                    float fine = Mathf.PerlinNoise(x * 0.21f + 17f, y * 0.21f + 4f);
                    Color c;
                    if (!inset)
                    {
                        // Chipped rim: noise eats into the outer edge.
                        float chip = Mathf.Max(0f, Mathf.PerlinNoise(x * 0.11f + 40f, y * 0.11f + 12f) - 0.6f) * 22f;
                        float de = d - chip;
                        float a = Mathf.Clamp01(de + 0.5f);
                        float v = 0.8f * Mathf.Lerp(0.6f, 1f, coarse) * Mathf.Lerp(0.82f, 1f, fine);
                        // Brushed streaks.
                        v *= Mathf.Lerp(0.9f, 1.05f, Mathf.PerlinNoise(x * 0.6f, y * 0.04f));
                        // Bevel: lit from the top, shaded at the bottom.
                        if (de < 8f)
                        {
                            float k = 1f - de / 8f;
                            v += k * ((y / MarkerH) - 0.45f) * 0.55f;
                        }
                        // Dark silhouette outline so it separates from the busy city art.
                        if (de < 2.6f) v *= 0.22f;
                        // Groove around the recess.
                        if (d > InsetDepth - 4f && d < InsetDepth + 1f) v *= 0.35f;
                        else if (d >= InsetDepth - 7f && d <= InsetDepth - 4f) v = Mathf.Min(1f, v * 1.18f);
                        // Rivets.
                        for (int r = 0; r < rivets.Length; r++)
                        {
                            float rd = Vector2.Distance(new Vector2(x, y), rivets[r]);
                            if (rd < 7.5f)
                            {
                                if (rd > 5.8f) v *= 0.3f;
                                else v = Mathf.Lerp(1f, 0.55f, Mathf.Clamp01((y - rivets[r].y) * -0.12f + (x - rivets[r].x) * 0.08f + 0.35f));
                            }
                        }
                        c = new Color(Mathf.Clamp01(v), Mathf.Clamp01(v), Mathf.Clamp01(v), a);
                    }
                    else
                    {
                        float di = d - InsetDepth;
                        float a = Mathf.Clamp01(di + 0.5f);
                        // Worn paint: blotchy, with scuffs that lighten toward bare metal.
                        float v = Mathf.Lerp(0.62f, 1f, coarse) * Mathf.Lerp(0.85f, 1f, fine);
                        float scuff = Mathf.PerlinNoise(x * 0.09f + 70f, y * 0.09f + 31f);
                        if (scuff > 0.7f) v *= Mathf.Lerp(1f, 0.7f, (scuff - 0.7f) * 3.3f);
                        // Inner shadow: deeper under the top lip.
                        if (di < 10f) v *= Mathf.Lerp(0.45f, 1f, di / 10f);
                        v *= Mathf.Lerp(0.82f, 1f, Mathf.Clamp01(1f - (y / MarkerH - 0.55f) * 1.6f));
                        c = new Color(Mathf.Clamp01(v), Mathf.Clamp01(v), Mathf.Clamp01(v), a);
                    }
                    px[py * MarkerW + pxi] = c;
                }
            t.SetPixels(px); t.Apply(true, true);
            return Sprite.Create(t, new Rect(0, 0, MarkerW, MarkerH), new Vector2(0.5f, 0.5f), 100f);
        }
    }
}
