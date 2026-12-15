using UnityEngine;
using UnityEngine.UI;

namespace Ashfall
{
    public class Follow : MonoBehaviour
    {
        Transform _t; Vector3 _off; bool _bob;
        public void Init(Transform t, Vector3 off, bool bob = false) { _t = t; _off = off; _bob = bob; }
        void LateUpdate() { if (_t) transform.position = _t.position + _off + (_bob ? Vector3.up * Mathf.Sin(Time.time * 3) * 0.12f : Vector3.zero); }
    }

    public class DeathFade : MonoBehaviour
    {
        float _t; SpriteRenderer _sr; float _rot;
        void Awake() { _sr = GetComponent<SpriteRenderer>(); _rot = Random.value < 0.5f ? -1 : 1; }
        void Update()
        {
            _t += Time.deltaTime;
            transform.rotation = Quaternion.Euler(0, 0, _rot * 80 * Mathf.Clamp01(_t / 0.4f));
            if (_sr) { var c = _sr.color; c.a = 1 - Mathf.Clamp01((_t - 0.3f) / 0.4f); _sr.color = c; }
            if (_t > 0.8f) Destroy(gameObject);
        }
    }

    public class FadeOut : MonoBehaviour
    {
        public float Delay = 3f; float _t; Graphic _g;
        void Awake() => _g = GetComponent<Graphic>();
        void Update()
        {
            _t += Time.deltaTime;
            if (_t > Delay && _g)
            {
                var c = _g.color;
                c.a = Mathf.Max(0, c.a - Time.deltaTime);
                _g.color = c;
                if (c.a <= 0f) enabled = false;
            }
        }
    }
}
