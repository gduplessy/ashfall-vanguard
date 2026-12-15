using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Ashfall
{
    /// <summary>
    /// Kill-streak combo shared by lane and arena modes. Kills inside a short window chain;
    /// the streak scales kill rewards (airstrike charge, hero energy) via <see cref="Mult"/>.
    /// </summary>
    public class ComboCounter
    {
        public int Count { get; private set; }
        public int Best { get; private set; }
        /// <summary>Reward multiplier: +2.5% per chained kill, capped at x2.</summary>
        public float Mult => 1f + Mathf.Min(Count, 40) * 0.025f;
        readonly bool _boostsFireRate;
        readonly Image _boostPlate;
        readonly TextMeshProUGUI _boost;
        public float FireRateBonus => !_boostsFireRate ? 1f : Count >= 50 ? 1.35f : Count >= 25 ? 1.20f : 1f;

        const int ShowAt = 3;
        static readonly (int at, string name, Color col)[] Tiers =
        {
            (10, "SPREE", new Color(1f, 0.82f, 0.3f)),
            (25, "RAMPAGE", new Color(1f, 0.56f, 0.16f)),
            (50, "MASSACRE", new Color(1f, 0.3f, 0.22f)),
            (100, "APOCALYPSE", new Color(0.85f, 0.4f, 1f)),
        };

        readonly float _window;
        readonly RectTransform _rt;
        readonly CanvasGroup _group;
        readonly TextMeshProUGUI _num, _label, _bonus;
        readonly Image _timer;
        float _left, _pop, _alpha, _compact;
        int _tier = -1, _lastShownCount = -1, _lastShownTier = -2;

        public ComboCounter(Transform root, float window = 2.6f, bool boostsFireRate = false)
        {
            _window = window;
            _boostsFireRate = boostsFireRate;
            var box = new GameObject("combo", typeof(RectTransform), typeof(CanvasGroup));
            _rt = (RectTransform)box.transform; _rt.SetParent(root, false);
            _rt.At(0, 0.5f, 320, 190, 28, 250);
            _rt.pivot = new Vector2(0, 0.5f);
            UI.SubCanvas(_rt, raycast: false);
            _group = box.GetComponent<CanvasGroup>(); _group.alpha = 0; _group.blocksRaycasts = false;

            // Soft dark backplate keeps the streak legible over world damage numbers and bright VFX.
            var plate = UI.Img(_rt, Art.Glow, new Color(0, 0, 0, 0.6f), "plate");
            plate.type = Image.Type.Simple;
            plate.rectTransform.At(0, 0.5f, 460, 260, -70, 0);

            _num = UI.Txt(_rt, "", 104, Color.white, TextAlignmentOptions.Left, true);
            _num.rectTransform.At(0, 1, 320, 110, 0, 0); _num.rectTransform.pivot = new Vector2(0, 1);
            _num.fontStyle = FontStyles.Bold | FontStyles.Italic;
            _num.outlineWidth = 0.22f; _num.outlineColor = new Color32(0, 0, 0, 255);

            // Tier name is the payoff word: big enough to read at phone scale even in compact mode (x0.73).
            _label = UI.Txt(_rt, "COMBO", 40, Art.Orange, TextAlignmentOptions.Left, true);
            _label.rectTransform.At(0, 1, 330, 48, 6, -102); _label.rectTransform.pivot = new Vector2(0, 1);
            _label.textWrappingMode = TextWrappingModes.NoWrap;
            _label.enableAutoSizing = true; _label.fontSizeMin = 26; _label.fontSizeMax = 40;
            _label.characterSpacing = 5; _label.outlineWidth = 0.26f; _label.outlineColor = new Color32(0, 0, 0, 255);

            var track = UI.Img(_rt, Art.Rounded, new Color(0, 0, 0, 0.7f), "track");
            track.rectTransform.At(0, 1, 220, 12, 6, -154); track.rectTransform.pivot = new Vector2(0, 1);
            _timer = UI.Img(track.transform, Art.White, Art.Orange, "t");
            _timer.type = Image.Type.Filled; _timer.fillMethod = Image.FillMethod.Horizontal; _timer.rectTransform.Fill(2, 2, 2, 2);

            _bonus = UI.Txt(_rt, "", 20, new Color(1, 1, 1, 0.75f), TextAlignmentOptions.Left, true);
            _bonus.rectTransform.At(0, 1, 320, 26, 6, -170); _bonus.rectTransform.pivot = new Vector2(0, 1);
            _bonus.characterSpacing = 3;
            if (_boostsFireRate)
            {
                _boostPlate = UI.Img(_rt, Art.Rounded, Art.Orange, "overdrive");
                _boostPlate.rectTransform.At(0, 1, 256, 46, 4, -206);
                _boost = UI.Txt(_boostPlate.transform, "", 26, Color.black, TextAlignmentOptions.Center, true);
                _boost.rectTransform.Fill();
                _boostPlate.gameObject.SetActive(false);
            }
        }

        /// <summary>Register a kill; returns the reward multiplier to apply to it.</summary>
        public float Kill()
        {
            Count++; Best = Mathf.Max(Best, Count);
            _left = _window; _pop = 1;
            int t = -1;
            for (int i = 0; i < Tiers.Length; i++) if (Count >= Tiers[i].at) t = i;
            if (t > _tier)
            {
                _tier = t; _pop = 1.8f;
                Sfx.I.Play("combo", 0.7f, 0, 0.1f);
                CameraRig.I.Shake(0.15f + t * 0.08f);
            }
            else if (Count >= ShowAt && Count % 5 == 0) Sfx.I.Play("ui", 0.35f, 0.05f);
            return Mult;
        }

        public void Tick(float dt, bool over, bool compact = false)
        {
            if (Count > 0 && !over)
            {
                _left -= dt;
                if (_left <= 0) { Count = 0; _tier = -1; }
            }
            bool show = Count >= ShowAt && !over;
            _alpha = Mathf.MoveTowards(_alpha, show ? 1 : 0, dt * (show ? 8 : 2.5f));
            _group.alpha = _alpha;
            if (!show) return;

            var col = _tier >= 0 ? Tiers[_tier].col : Color.white;
            if (Count != _lastShownCount || _tier != _lastShownTier)
            {
                _lastShownCount = Count; _lastShownTier = _tier;
                _num.text = $"x{Count}";
                _num.color = col;
                _label.text = _boostsFireRate && _tier == 1 ? "OVERDRIVE" : _tier >= 0 ? Tiers[_tier].name : "COMBO";
                _label.color = _tier >= 0 ? col : Art.Orange;
                _bonus.text = $"KILL REWARDS x{Mult:0.0#}";
                if (_boostsFireRate)
                {
                    _boostPlate.gameObject.SetActive(FireRateBonus > 1f);
                    _boostPlate.color = col;
                    _boost.text = Count >= 50 ? "+35% FIRE RATE" : "+20% FIRE RATE";
                }
            }
            _timer.fillAmount = Mathf.Clamp01(_left / _window);
            _timer.color = _left < 0.8f ? Art.Red : col;
            _pop = Mathf.Max(0, _pop - dt * 5);
            float shake = _left < 0.8f ? Mathf.Sin(Time.time * 40) * 0.03f : 0;
            _compact = Mathf.MoveTowards(_compact, compact ? 1f : 0f, dt * 5f);
            _rt.localScale = Vector3.one * Mathf.Lerp(1 + _pop * 0.18f, 0.73f, _compact);
            _bonus.enabled = _compact < 0.5f;
            _rt.localRotation = Quaternion.Euler(0, 0, 4 + shake * 60);
        }
    }
}
