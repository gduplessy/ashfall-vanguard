using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Ashfall
{
    /// <summary>
    /// Commander airstrike: a player-triggered panic button shared by lane and arena modes.
    /// Charges over time and from kills; the owning screen supplies the strike itself.
    /// </summary>
    public class AirstrikeButton
    {
        public float Charge;
        public bool Ready => Charge >= 100;

        readonly float _perSecond;
        readonly System.Action _onFire;
        Image _fill, _glow, _icon, _ring;
        TextMeshProUGUI _state;
        RectTransform _rt;
        float _pop;
        bool _over = true;
        int _lastPct = -1;
        bool _lastReady;

        public AirstrikeButton(Transform root, float start, float secondsToCharge, System.Action onFire)
        {
            Charge = start; _perSecond = 100f / secondsToCharge; _onFire = onFire;
            var bg = UI.Img(root, Art.Circle, new Color(0.06f, 0.05f, 0.05f, 0.94f), "airstrike");
            _rt = bg.rectTransform; _rt.At(1, 0, 196, 196, -28, 318);
            UI.SubCanvas(_rt, raycast: true);
            _glow = UI.Img(bg.transform, Art.Glow, Art.Orange, "glow"); _glow.rectTransform.Fill(-70, -70, -70, -70);
            _glow.transform.SetAsFirstSibling(); _glow.gameObject.AddComponent<Pulse>();
            _fill = UI.Img(bg.transform, Art.Ring, Art.Orange, "fill");
            _fill.type = Image.Type.Filled; _fill.fillMethod = Image.FillMethod.Radial360; _fill.fillOrigin = 2; _fill.fillClockwise = true;
            _fill.rectTransform.Fill(-4, -4, -4, -4);
            _ring = UI.Img(bg.transform, Art.Ring, new Color(1, 1, 1, 0.12f), "track"); _ring.rectTransform.Fill(-4, -4, -4, -4);
            _icon = UI.Pic(bg.transform, Art.Get("icon_rocket"), "icon"); _icon.rectTransform.Fill(34, 40, 34, 28);
            var name = UI.Txt(bg.transform, "AIRSTRIKE", 24, Color.white, TextAlignmentOptions.Center, true);
            name.rectTransform.At(0.5f, 0, 260, 32, 0, -30); name.characterSpacing = 5;
            name.outlineWidth = 0.2f; name.outlineColor = new Color32(0, 0, 0, 255);
            var tag = UI.Img(bg.transform, Art.Rounded, Art.Orange, "tag"); tag.rectTransform.At(0.5f, 1, 120, 40, 0, 14);
            _state = UI.Txt(tag.transform, "", 22, new Color(0.08f, 0.05f, 0.02f), TextAlignmentOptions.Center, true);
            _state.rectTransform.Fill(); _state.characterSpacing = 4;
            UI.Clickable(bg, Fire, pressScale: false);
        }

        public void AddKill(float amount) { if (!Ready) Charge = Mathf.Min(100, Charge + amount); }

        void Fire()
        {
            if (Time.timeScale == 0f) return;
            if (_over || !Ready) { Sfx.I.Play("ui", 0.4f); return; }
            Charge = 0; _pop = 1;
            _onFire();
        }

        public void Tick(float dt, bool over)
        {
            _over = over;
            if (!over) Charge = Mathf.Min(100, Charge + dt * _perSecond);
            bool ready = Ready && !over;
            _fill.fillAmount = Mathf.Lerp(_fill.fillAmount, Charge / 100f, dt * 10);
            _fill.color = ready ? Art.Orange : new Color(1f, 0.56f, 0.16f, 0.6f);
            _glow.enabled = ready;
            _icon.color = ready ? Color.white : new Color(0.4f, 0.4f, 0.42f);
            int pct = Mathf.FloorToInt(Charge);
            if (ready != _lastReady || pct != _lastPct)
            {
                _lastReady = ready; _lastPct = pct;
                _state.text = ready ? "TAP!" : $"{pct}%";
            }
            _pop = Mathf.Max(0, _pop - dt * 3);
            float s = 1 + (ready ? 0.04f * Mathf.Sin(Time.time * 6) : 0) + _pop * 0.25f;
            _rt.localScale = Vector3.one * s;
        }
    }
}
