using UnityEngine;

namespace Ashfall
{
    /// <summary>
    /// One-shot entry animation for front-end screens: fade + slide into the element's laid-out position, ease-out cubic.
    /// Uses unscaled time, allocates nothing per frame, and removes itself when done (the CanvasGroup stays at alpha 1).
    /// Call AFTER the element has been positioned.
    /// </summary>
    public class FrontendEntry : MonoBehaviour
    {
        RectTransform _rt;
        CanvasGroup _cg;
        Vector2 _from, _to;
        float _delay, _dur, _t;

        public static FrontendEntry Play(Component target, float delay, float dy = -50f, float duration = 0.42f)
        {
            if (target == null) return null;
            var rt = target.transform as RectTransform;
            if (rt == null) return null;
            var cg = rt.GetComponent<CanvasGroup>();
            if (cg == null) cg = rt.gameObject.AddComponent<CanvasGroup>();
            var e = rt.gameObject.AddComponent<FrontendEntry>();
            e._rt = rt; e._cg = cg;
            e._to = rt.anchoredPosition;
            e._from = e._to + new Vector2(0, dy);
            e._delay = Mathf.Max(0f, delay);
            e._dur = Mathf.Max(0.05f, duration);
            rt.anchoredPosition = e._from;
            cg.alpha = 0f;
            return e;
        }

        void Update()
        {
            if (_rt == null) { Destroy(this); return; }
            _t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01((_t - _delay) / _dur);
            float inv = 1f - k;
            float ease = 1f - inv * inv * inv;
            _rt.anchoredPosition = Vector2.LerpUnclamped(_from, _to, ease);
            if (_cg != null) _cg.alpha = Mathf.Clamp01(k * 1.6f);
            if (k >= 1f)
            {
                _rt.anchoredPosition = _to;
                if (_cg != null) _cg.alpha = 1f;
                Destroy(this);
            }
        }
    }
}
