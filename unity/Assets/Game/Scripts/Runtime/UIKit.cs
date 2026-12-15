using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Ashfall
{
    /// <summary>Tiny code-first uGUI builder. All screens are constructed through these helpers.</summary>
    public static class UI
    {
        public static RectTransform Rect(Transform parent, string name = "rect")
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        public static RectTransform Fill(this RectTransform r, float l = 0, float b = 0, float rt = 0, float t = 0)
        {
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
            r.offsetMin = new Vector2(l, b); r.offsetMax = new Vector2(-rt, -t);
            return r;
        }

        /// <summary>Anchor at (ax, ay) in parent [0..1], pivot same, positioned by offset with given size.</summary>
        public static RectTransform At(this RectTransform r, float ax, float ay, float w, float h, float x = 0, float y = 0)
        {
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(ax, ay);
            r.sizeDelta = new Vector2(w, h);
            r.anchoredPosition = new Vector2(x, y);
            return r;
        }

        /// <summary>Stretch horizontally with margins, anchored to a vertical position.</summary>
        public static RectTransform HStretch(this RectTransform r, float ay, float h, float y = 0, float margin = 0)
        {
            r.anchorMin = new Vector2(0, ay); r.anchorMax = new Vector2(1, ay); r.pivot = new Vector2(0.5f, ay);
            r.sizeDelta = new Vector2(-margin * 2, h);
            r.anchoredPosition = new Vector2(0, y);
            return r;
        }

        public static Image Img(Transform parent, Sprite s, Color c, string name = "img")
        {
            var r = Rect(parent, name);
            var img = r.gameObject.AddComponent<Image>();
            img.sprite = s; img.color = c;
            if (s != null && s.border != Vector4.zero) img.type = Image.Type.Sliced;
            img.raycastTarget = false;
            return img;
        }

        public static void BottomShade(Transform parent, float height, float opacity)
        {
            var shade = Img(parent, Art.Gradient, new Color(0.015f, 0.02f, 0.03f, opacity), "bottomShade");
            var rt = shade.rectTransform.HStretch(0, height, height * 0.5f);
            // Flip around the center so the gradient stays above the bottom edge.
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.localScale = new Vector3(1, -1, 1);
        }

        public static RectTransform Rating(Transform parent, int stars, float size)
        {
            var group = Rect(parent, "rating");
            for (int i = 0; i < 3; i++)
            {
                var star = Img(group, Art.Star, i < stars ? new Color(1f, 0.79f, 0.25f) : new Color(0.32f, 0.34f, 0.36f));
                star.rectTransform.At(0.5f, 0.5f, size, size, (i - 1) * size * 1.1f);
            }
            return group;
        }

        public static Image Panel(Transform parent, Color c, bool border = false)
        {
            if (border) return Panel(parent, c, out _);
            return Img(parent, Art.Rounded, c, "panel");
        }

        public static Image Panel(Transform parent, Color c, out Image border)
        {
            var img = Img(parent, Art.Rounded, c, "panel");
            border = Img(img.transform, Art.RoundedBorder, new Color(1, 1, 1, 0.12f), "border");
            border.rectTransform.Fill();
            return img;
        }

        public static TextMeshProUGUI Pill(Transform parent, Color c, out Image bg, out Image border, float size = 20)
        {
            bg = Img(parent, Art.Rounded, new Color(c.r, c.g, c.b, 0.16f), "pill");
            border = Img(bg.transform, Art.RoundedBorder, new Color(c.r, c.g, c.b, 0.55f), "border");
            border.rectTransform.Fill();
            var t = Txt(bg.transform, "", size, c, TextAlignmentOptions.Center, true);
            t.characterSpacing = 4; t.textWrappingMode = TextWrappingModes.NoWrap;
            t.rectTransform.Fill(14, 0, 14, 0);
            return t;
        }

        /// <summary>Preserve-aspect sprite image (portraits, unit sprites).</summary>
        public static Image Pic(Transform parent, Sprite s, string name = "pic")
        {
            var img = Img(parent, s, Color.white, name);
            img.preserveAspect = true;
            img.type = Image.Type.Simple;
            return img;
        }

        /// <summary>Cover-fit full-bleed background.</summary>
        public static Image Background(Transform parent, Sprite s, Color tint)
        {
            var img = Img(parent, s, tint, "bg");
            img.type = Image.Type.Simple;
            var r = img.rectTransform; r.Fill();
            var f = img.gameObject.AddComponent<AspectRatioFitter>();
            f.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            f.aspectRatio = s != null ? s.rect.width / s.rect.height : 0.5f;
            return img;
        }

        public static TextMeshProUGUI Txt(Transform parent, string text, float size, Color c,
            TextAlignmentOptions align = TextAlignmentOptions.Center, bool bold = false, string name = "txt")
        {
            var r = Rect(parent, name);
            var t = r.gameObject.AddComponent<TextMeshProUGUI>();
            t.text = text; t.fontSize = size; t.color = c; t.alignment = align;
            t.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            t.raycastTarget = false;
            t.textWrappingMode = TextWrappingModes.Normal;
            t.overflowMode = TextOverflowModes.Overflow;
            return t;
        }

        public static TextMeshProUGUI Title(Transform parent, string text, float size, Color c, TextAlignmentOptions align = TextAlignmentOptions.Center)
        {
            var t = Txt(parent, text.ToUpperInvariant(), size, c, align, true, "title");
            t.characterSpacing = 6;
            t.outlineWidth = 0.18f;
            t.outlineColor = new Color32(0, 0, 0, 200);
            return t;
        }

        public enum Style { Primary, Secondary, Ghost, Danger }

        public static Button Btn(Transform parent, string label, Action onClick, Style style = Style.Primary, float size = 46)
        {
            Color bg = style == Style.Primary ? Art.Orange : style == Style.Danger ? Art.Red
                : style == Style.Secondary ? new Color(0.2f, 0.22f, 0.25f, 0.95f) : new Color(1, 1, 1, 0.06f);
            var img = Img(parent, Art.Rounded, bg, "btn");
            img.raycastTarget = true;
            var shine = Img(img.transform, Art.Gradient, new Color(1, 1, 1, style == Style.Primary ? 0.25f : 0.08f), "shine");
            shine.rectTransform.Fill(); shine.type = Image.Type.Simple;
            var bdr = Img(img.transform, Art.RoundedBorder, new Color(1, 1, 1, 0.18f), "border"); bdr.rectTransform.Fill();
            var b = img.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            var cols = b.colors; cols.pressedColor = new Color(0.75f, 0.75f, 0.75f); cols.disabledColor = new Color(0.4f, 0.4f, 0.4f, 0.6f); b.colors = cols;
            if (onClick != null) b.onClick.AddListener(() => onClick());
            img.gameObject.AddComponent<PressScale>();
            if (!string.IsNullOrEmpty(label))
            {
                var t = Txt(img.transform, label.ToUpperInvariant(), size, style == Style.Primary ? new Color(0.08f, 0.05f, 0.02f) : Color.white, TextAlignmentOptions.Center, true, "label");
                t.characterSpacing = 4;
                t.rectTransform.Fill(12, 4, 12, 4);
            }
            return b;
        }

        /// <summary>Makes any graphic clickable.</summary>
        public static Button Clickable(Graphic g, Action onClick, bool pressScale = true)
        {
            g.raycastTarget = true;
            var b = g.gameObject.AddComponent<Button>();
            b.transition = Selectable.Transition.None;
            b.onClick.AddListener(() => onClick());
            if (pressScale) g.gameObject.AddComponent<PressScale>();
            return b;
        }

        // ---------- Design tokens ----------
        public static readonly Color Good = new Color(0.43f, 0.88f, 0.54f);
        public static readonly Color Bad = new Color(1f, 0.36f, 0.3f);
        public static readonly Color Selected = new Color(0.32f, 0.19f, 0.07f, 0.96f);
        public static readonly Color Chip = new Color(0.11f, 0.12f, 0.14f, 0.96f);
        public static readonly Color Hairline = new Color(1, 1, 1, 0.1f);

        /// <summary>Small caps section label (e.g. "TROOP TYPE").</summary>
        public static TextMeshProUGUI Label(Transform parent, string text, Color? c = null, float size = 20)
        {
            var t = Txt(parent, text.ToUpperInvariant(), size, c ?? new Color(0.6f, 0.63f, 0.66f), TextAlignmentOptions.Left, true, "label");
            t.characterSpacing = size > 22 ? 5 : 8;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            return t;
        }

        /// <summary>Bold text on a dark rounded plate sized to fit the text; keeps labels legible over busy art.</summary>
        public static TextMeshProUGUI Plate(Transform parent, string text, float size, Color c, float ax, float ay, float x, float y, out Image bg, float padX = 22)
        {
            bg = Img(parent, Art.Rounded, new Color(0.03f, 0.03f, 0.04f, 0.84f), "plate");
            var t = Txt(bg.transform, text, size, c, TextAlignmentOptions.Center, true);
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.rectTransform.Fill(padX, 0, padX, 0);
            float w = t.GetPreferredValues(text).x + padX * 2;
            bg.rectTransform.At(ax, ay, w, Mathf.Round(size * 1.6f), x, y);
            return t;
        }

        /// <summary>Rounded tag with tinted fill and colored text.</summary>
        public static TextMeshProUGUI Pill(Transform parent, Color c, out Image bg, float size = 20)
        {
            bg = Img(parent, Art.Rounded, new Color(c.r, c.g, c.b, 0.16f), "pill");
            var b = Img(bg.transform, Art.RoundedBorder, new Color(c.r, c.g, c.b, 0.55f), "border"); b.rectTransform.Fill();
            var t = Txt(bg.transform, "", size, c, TextAlignmentOptions.Center, true);
            t.characterSpacing = 4; t.textWrappingMode = TextWrappingModes.NoWrap;
            t.rectTransform.Fill(14, 0, 14, 0);
            return t;
        }

        /// <summary>Styled slider: slim track, accent fill, ringed thumb; the whole height is the hit area.</summary>
        public static Slider Slider(Transform parent, Color accent, float height = 64, float thumb = 0f, float track = 16f)
        {
            var root = Rect(parent, "slider");
            var hit = Img(root, Art.White, new Color(0, 0, 0, 0), "hit"); hit.rectTransform.Fill(); hit.raycastTarget = true; hit.type = Image.Type.Simple;
            float pad = height / 2;
            // Optional compact thumb: keeps the full-height touch area but draws a smaller knob.
            float thumbD = thumb > 0f ? Mathf.Min(thumb, height) : height * 0.78f;
            float thumbInset = (height - thumbD) * 0.5f;
            var bg = Img(root, Art.Rounded, new Color(0, 0, 0, 0.65f), "track");
            bg.rectTransform.anchorMin = new Vector2(0, 0.5f); bg.rectTransform.anchorMax = new Vector2(1, 0.5f);
            bg.rectTransform.sizeDelta = new Vector2(-pad * 0.5f, track); bg.rectTransform.anchoredPosition = Vector2.zero;
            var fillArea = Rect(root, "fillArea");
            fillArea.anchorMin = new Vector2(0, 0.5f); fillArea.anchorMax = new Vector2(1, 0.5f);
            fillArea.sizeDelta = new Vector2(-pad * 0.5f, track); fillArea.anchoredPosition = Vector2.zero;
            var fill = Img(fillArea, Art.Rounded, accent, "fill");
            fill.rectTransform.sizeDelta = Vector2.zero;
            var glow = Img(fill.transform, Art.Gradient, new Color(1, 1, 1, 0.28f), "shine"); glow.type = Image.Type.Simple; glow.rectTransform.Fill();
            var handleArea = Rect(root, "handleArea"); handleArea.Fill(pad * 0.5f, 0, pad * 0.5f, 0);
            var handle = Img(handleArea, Art.Circle, Color.white, "thumb");
            handle.rectTransform.sizeDelta = new Vector2(thumbD, 0); // height follows the area via anchors
            handle.rectTransform.offsetMin = new Vector2(handle.rectTransform.offsetMin.x, thumbInset);
            handle.rectTransform.offsetMax = new Vector2(handle.rectTransform.offsetMax.x, -thumbInset);
            var ring = Img(handle.transform, Art.Ring, accent, "ring"); ring.rectTransform.Fill(-3, -3, -3, -3);
            var s = root.gameObject.AddComponent<UnityEngine.UI.Slider>();
            s.fillRect = fill.rectTransform; s.handleRect = handle.rectTransform; s.targetGraphic = handle;
            s.transition = Selectable.Transition.None;
            handle.raycastTarget = true;
            return s;
        }

        public static void SafeArea(RectTransform r)
        {
            var sa = Screen.safeArea;
            var min = sa.position; var max = sa.position + sa.size;
            min.x /= Screen.width; min.y /= Screen.height; max.x /= Screen.width; max.y /= Screen.height;
            r.anchorMin = min; r.anchorMax = max; r.offsetMin = r.offsetMax = Vector2.zero;
        }

        public static Canvas SubCanvas(RectTransform rt, bool raycast = false)
        {
            var c = rt.GetComponent<Canvas>() ?? rt.gameObject.AddComponent<Canvas>();
            if (raycast && rt.GetComponent<GraphicRaycaster>() == null) rt.gameObject.AddComponent<GraphicRaycaster>();
            return c;
        }

        public static string Num(float v)
        {
            if (v >= 1_000_000) return (v / 1_000_000f).ToString("0.0") + "M";
            if (v >= 10_000) return (v / 1000f).ToString("0.0") + "K";
            return Mathf.RoundToInt(v).ToString("N0");
        }
    }

    /// <summary>Tactile press feedback for buttons.</summary>
    public class PressScale : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        float _target = 1f;
        bool _pressed, _active;
        public void OnPointerDown(PointerEventData e) { _pressed = true; _active = true; _target = 0.94f; }
        public void OnPointerUp(PointerEventData e) { _pressed = false; _active = true; _target = 1f; }
        public void OnPointerExit(PointerEventData e) { _pressed = false; _active = true; _target = 1f; }
        void Update()
        {
            if (!_active) return;
            float s = Mathf.Lerp(transform.localScale.x, _target, 1 - Mathf.Exp(-Time.unscaledDeltaTime * 25f));
            if (!_pressed && Mathf.Abs(s - 1f) < 0.001f) { transform.localScale = Vector3.one; _active = false; return; }
            transform.localScale = new Vector3(s, s, 1);
        }
    }

    /// <summary>Simple looping pulse (alpha + scale) for call-to-action elements.</summary>
    public class Pulse : MonoBehaviour
    {
        public float Speed = 3f, Amount = 0.06f;
        Graphic _g; float _a;
        void Awake() { _g = GetComponent<Graphic>(); if (_g) _a = _g.color.a; }
        void Update()
        {
            if (_g != null && !_g.enabled) return;
            float k = (Mathf.Sin(Time.unscaledTime * Speed) + 1) * 0.5f;
            transform.localScale = Vector3.one * (1 + Amount * k);
            if (_g) { var c = _g.color; c.a = _a * Mathf.Lerp(0.55f, 1f, k); _g.color = c; }
        }
    }

    /// <summary>Keeps a RectTransform matched to Screen.safeArea across orientation/cutout/bar changes.</summary>
    public class SafeAreaFitter : MonoBehaviour
    {
        Rect _lastSa;
        int _lastW, _lastH;
        void Awake() => Apply();
        void Update()
        {
            if (Screen.safeArea != _lastSa || Screen.width != _lastW || Screen.height != _lastH)
                Apply();
        }
        void Apply()
        {
            _lastSa = Screen.safeArea;
            _lastW = Screen.width;
            _lastH = Screen.height;
            if (_lastW > 0 && _lastH > 0) UI.SafeArea((RectTransform)transform);
        }
    }
}
