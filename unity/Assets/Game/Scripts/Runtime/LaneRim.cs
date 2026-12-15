using UnityEngine;

namespace Ashfall
{
    /// <summary>
    /// Lane enemy readability: a solid-colour silhouette copy drawn just outside the sprite edge (rim)
    /// plus a dark contact shadow. Unlit/additive only (no Light2D). All rims share one material and one
    /// sorting band below every unit, so they batch together instead of interleaving with the horde.
    /// </summary>
    public static class LaneRim
    {
        public static readonly Color Cool = new Color(0.58f, 0.84f, 1f, 0.9f);
        public static readonly Color Hot = new Color(1f, 0.62f, 0.26f, 0.95f);
        public static readonly Color Boss = new Color(1f, 0.36f, 0.26f, 0.95f);
        public const float Thickness = 0.055f; // world units per side (~5 px on a 1080-wide phone)
        public const float BossThickness = 0.09f;
        const int RimOrder = -27950;   // above contact shadows (-28000), below every unit and gate
        const int FootOrder = -28000;

        static Material _mat;

        static Material Mat
        {
            get
            {
                if (_mat != null) return _mat;
                var sh = Resources.Load<Shader>("Shaders/LaneSilhouette");
                if (sh != null && sh.isSupported) { _mat = new Material(sh); _mat.SetFloat("_Intensity", 1.15f); }
                else _mat = Art.Additive; // texture-tinted fallback still reads as a glow edge
                return _mat;
            }
        }

        public static void Create(Transform parent, out SpriteRenderer rim, out SpriteRenderer foot)
        {
            rim = new GameObject("rim").AddComponent<SpriteRenderer>();
            rim.transform.SetParent(parent, false);
            rim.sharedMaterial = Mat; rim.sortingOrder = RimOrder;
            foot = new GameObject("foot").AddComponent<SpriteRenderer>();
            foot.transform.SetParent(parent, false);
            foot.sprite = Art.Shadow; foot.sharedMaterial = Art.Unlit; foot.sortingOrder = FootOrder;
        }

        /// <summary>Match the rim to the body sprite. parentScale = world units per sprite unit.</summary>
        public static void Fit(SpriteRenderer body, SpriteRenderer rim, SpriteRenderer foot, float parentScale, float footWidth, float thickness, Color col)
        {
            if (body == null || body.sprite == null) return;
            var b = body.sprite.bounds;
            float local = thickness / Mathf.Max(0.0001f, parentScale);
            float sx = 1f + 2f * local / Mathf.Max(0.01f, b.size.x);
            float sy = 1f + 2f * local / Mathf.Max(0.01f, b.size.y);
            float cx = body.flipX ? -b.center.x : b.center.x;
            if (rim != null)
            {
                rim.sprite = body.sprite;
                rim.flipX = body.flipX;
                rim.color = col;
                // Grow around the sprite centre, nudged up so the light edge favours head and shoulders.
                rim.transform.localPosition = new Vector3(cx * (1f - sx), b.center.y * (1f - sy) + local * 0.35f, 0f);
                rim.transform.localScale = new Vector3(sx, sy, 1f);
                rim.enabled = true;
            }
            if (foot != null)
            {
                foot.color = new Color(0f, 0f, 0f, 0.62f);
                foot.transform.localPosition = Vector3.zero;
                foot.transform.localScale = new Vector3(footWidth * 1.05f, footWidth * 0.32f, 1f);
                foot.enabled = true;
            }
        }

        /// <summary>Per-frame: rim flares white on hit so impacts read at arm's length. No allocations.</summary>
        public static void Tick(SpriteRenderer rim, Color col, float flash)
        {
            if (rim == null) return;
            rim.color = flash > 0f ? Color.Lerp(col, Color.white, flash) : col;
        }

        public static void Hide(SpriteRenderer rim, SpriteRenderer foot)
        {
            if (rim != null) rim.enabled = false;
            if (foot != null) foot.enabled = false;
        }
    }
}
