using System;
using System.Collections;
using System.Collections.Generic;
using Ashfall.Sim;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Ashfall
{
    /// <summary>Shared UI raycast check used by LaneScreen and ArenaScreen.</summary>
    public static class UiInput
    {
        static readonly List<RaycastResult> Hits = new List<RaycastResult>();

        public static bool IsOverUi(Vector2 pos)
        {
            if (EventSystem.current == null) return false;
            var ed = new PointerEventData(EventSystem.current) { position = pos };
            Hits.Clear();
            EventSystem.current.RaycastAll(ed, Hits);
            for (int i = 0; i < Hits.Count; i++)
                if (Hits[i].gameObject.GetComponentInParent<Selectable>() != null)
                    return true;
            return false;
        }
    }

    /// <summary>Shared animated center-screen battle banner with generation cancellation.</summary>
    public class BattleBanner
    {
        readonly TextMeshProUGUI _banner;
        int _gen;
        public RectTransform Rect => _banner.rectTransform;

        public BattleBanner(Transform full, float fontSize = 110f)
        {
            _banner = UI.Title(full, "", fontSize, Art.Orange);
            _banner.rectTransform.HStretch(0.58f, 200, 0, 88);
            _banner.enableAutoSizing = true;
            _banner.fontSizeMin = 30;
            // Banners announce, they don't cover the fight: cap at ~88 px so they stay a headline, not a wall.
            _banner.fontSizeMax = Mathf.Min(fontSize, 88f);
            _banner.textWrappingMode = TextWrappingModes.NoWrap;
            UI.SubCanvas(_banner.rectTransform, raycast: false);
            _banner.fontStyle = FontStyles.Bold | FontStyles.Italic;
            _banner.gameObject.SetActive(false);
        }

        public IEnumerator Show(string text, Color c, float time)
        {
            int myGen = ++_gen;
            _banner.gameObject.SetActive(true);
            _banner.text = text;
            _banner.color = c;
            float t = 0;
            while (t < time && _gen == myGen)
            {
                t += Time.deltaTime;
                float k = t / time;
                _banner.rectTransform.localScale = Vector3.one * (k < 0.15f ? Mathf.Lerp(1.12f, 1f, k / 0.15f) : 1f + (k - 0.15f) * 0.05f);
                _banner.alpha = k < 0.1f ? k / 0.1f : k > 0.85f ? (1 - k) / 0.15f : 1;
                yield return null;
            }
            if (_gen == myGen) _banner.gameObject.SetActive(false);
        }
    }

    /// <summary>Shared bottom-row hero ultimate cards for LaneScreen and ArenaScreen.
    /// Charging: dimmed portrait with a full-colour "liquid fill" rising from the bottom, a hot fill line and a big %.
    /// Ready: full-colour portrait, white flash + ribbon pop, pulsing border and a periodic shine sweep.</summary>
    public class HeroUltBar
    {
        class Card
        {
            public HeroDef Hero;
            public float Energy;
            public Image Fill, Glow, Portrait, ChargedPortrait, FillLine, FillHalo, Flash, Shine;
            public RectTransform Ribbon, ChargeMask;
            public TextMeshProUGUI Pct;
            public float MaskH, MaskW, ShownH = -1f, Pop, ShineT;
            public int LastPct = -1;
            public bool WasReady;
        }

        // Dim but still identifiable (face must read at phone scale while charging); the fill is the full-colour copy.
        static readonly Color DimPortrait = new Color(0.50f, 0.52f, 0.58f);
        static readonly Color ChargedTint = new Color(1f, 0.94f, 0.86f);
        static string[] _pctStr;

        readonly List<Card> _cards = new List<Card>();
        readonly Action<HeroDef> _onUlt;
        bool _over = true;
        float _autoStagger;
        public RectTransform Root { get; }

        public HeroUltBar(Transform root, List<HeroDef> heroes, float startEnergy, Action<HeroDef> onUlt)
        {
            _onUlt = onUlt;
            if (_pctStr == null)
            {
                _pctStr = new string[101];
                for (int p = 0; p <= 100; p++) _pctStr[p] = p + "%";
            }
            Root = UI.Rect(root, "cards").HStretch(0, 270, 20, 20);
            UI.SubCanvas(Root, raycast: true);
            for (int i = 0; i < heroes.Count; i++)
            {
                float w = 236, x = (i - (heroes.Count - 1) / 2f) * (w + 20);
                const float mh = 196f;
                var f = UI.Panel(Root, new Color(0.05f, 0.06f, 0.07f, 0.92f), true);
                f.rectTransform.At(0.5f, 0, w, 270, x, 0);
                var card = new Card { Hero = heroes[i], Energy = startEnergy, MaskH = mh, MaskW = w - 16 };
                card.Glow = UI.Img(f.transform, Art.RoundedBorder, Art.Orange, "glow");
                card.Glow.rectTransform.Fill(-6, -6, -6, -6);
                card.Glow.gameObject.AddComponent<Pulse>().Amount = 0.04f;
                var maskRt = UI.Rect(f.transform, "mask").At(0.5f, 1, w - 16, mh, 0, -8);
                maskRt.gameObject.AddComponent<RectMask2D>();
                card.Portrait = UI.Pic(maskRt, Art.HeroPortrait(heroes[i].Id), "por");
                card.Portrait.preserveAspect = false;
                card.Portrait.rectTransform.Fill();
                card.Portrait.color = DimPortrait;

                // Bottom-anchored clip rect that grows with energy; holds a full-colour copy of the portrait.
                card.ChargeMask = UI.Rect(maskRt, "chargeMask");
                card.ChargeMask.anchorMin = new Vector2(0, 0); card.ChargeMask.anchorMax = new Vector2(1, 0);
                card.ChargeMask.pivot = new Vector2(0.5f, 0);
                card.ChargeMask.sizeDelta = new Vector2(0, 0); card.ChargeMask.anchoredPosition = Vector2.zero;
                card.ChargeMask.gameObject.AddComponent<RectMask2D>();
                card.ChargedPortrait = UI.Pic(card.ChargeMask, Art.HeroPortrait(heroes[i].Id), "porCharged");
                card.ChargedPortrait.preserveAspect = false;
                card.ChargedPortrait.rectTransform.At(0.5f, 0, w - 16, mh, 0, 0);
                card.ChargedPortrait.color = ChargedTint;
                var tint = UI.Img(card.ChargeMask, Art.Gradient, new Color(1f, 0.5f, 0.12f, 0.16f), "chargeTint");
                tint.type = Image.Type.Simple;
                tint.rectTransform.At(0.5f, 0, w - 16, mh, 0, mh);
                tint.rectTransform.localScale = new Vector3(1, -1, 1); // flipped about its bottom pivot: brighter at the bottom

                card.FillHalo = UI.Img(maskRt, Art.Glow, new Color(1f, 0.62f, 0.2f, 0.55f), "fillHalo");
                card.FillHalo.type = Image.Type.Simple;
                card.FillHalo.rectTransform.At(0.5f, 0, w + 40, 46, 0, 0);
                card.FillLine = UI.Img(maskRt, Art.White, new Color(1f, 0.86f, 0.5f, 1f), "fillLine");
                card.FillLine.type = Image.Type.Simple;
                card.FillLine.rectTransform.At(0.5f, 0, w - 16, 4, 0, 0);

                // % sits in the bottom band (over the torso), leaving the hero's face clear for identification.
                card.Pct = UI.Txt(maskRt, "", 44, Color.white, TextAlignmentOptions.Center, true, "pct");
                card.Pct.rectTransform.At(0.5f, 0, w - 16, 58, 0, 2);
                card.Pct.textWrappingMode = TextWrappingModes.NoWrap;
                card.Pct.fontStyle = FontStyles.Bold | FontStyles.Italic;
                card.Pct.outlineWidth = 0.28f; card.Pct.outlineColor = new Color32(10, 6, 2, 255);

                card.Shine = UI.Img(maskRt, Art.Streak, new Color(1f, 1f, 1f, 0.45f), "shine");
                card.Shine.type = Image.Type.Simple;
                card.Shine.rectTransform.At(0.5f, 0.5f, 70, 420, -w, 0);
                card.Shine.rectTransform.localRotation = Quaternion.Euler(0, 0, -28f);
                card.Shine.gameObject.SetActive(false);

                card.Flash = UI.Img(maskRt, Art.White, new Color(1f, 0.95f, 0.8f, 0f), "flash");
                card.Flash.type = Image.Type.Simple;
                card.Flash.rectTransform.Fill();
                card.Flash.enabled = false;

                var ebg = UI.Img(f.transform, Art.Rounded, new Color(0, 0, 0, 0.8f), "ebg");
                ebg.rectTransform.At(0.5f, 0, w - 16, 12, 0, 50);
                card.Fill = UI.Img(ebg.transform, Art.White, Art.Orange, "e");
                card.Fill.type = Image.Type.Filled;
                card.Fill.fillMethod = Image.FillMethod.Horizontal;
                card.Fill.rectTransform.Fill(2, 2, 2, 2);
                var un = UI.Txt(f.transform, heroes[i].UltName.ToUpperInvariant(), 21, Color.white, TextAlignmentOptions.Center, true);
                un.rectTransform.At(0.5f, 0, w - 12, 30, 0, 12);
                un.textWrappingMode = TextWrappingModes.NoWrap;
                un.enableAutoSizing = true;
                un.fontSizeMin = 14;
                un.fontSizeMax = 21;
                un.characterSpacing = 3;
                var rib = UI.Img(f.transform, Art.Rounded, Art.Orange, "ribbon");
                rib.rectTransform.At(0.5f, 1, 130, 44, 0, 18);
                card.Ribbon = rib.rectTransform;
                var st = UI.Txt(rib.transform, "READY", 24, new Color(0.08f, 0.05f, 0.02f), TextAlignmentOptions.Center, true);
                st.rectTransform.Fill();
                st.characterSpacing = 6;
                var cc = card;
                UI.Clickable(f, () => TryFire(cc));
                _cards.Add(card);
            }
        }

        public void AddEnergy(float amount)
        {
            for (int i = 0; i < _cards.Count; i++)
                _cards[i].Energy = Mathf.Min(100f, _cards[i].Energy + amount);
        }

        void TryFire(Card c)
        {
            if (c.Energy < 100f || _over || Time.timeScale == 0f) return;
            c.Energy = 0f;
            _onUlt?.Invoke(c.Hero);
        }

        public void Tick(float dt, bool over, float passivePerSecond = 0f, bool autoUlt = false)
        {
            _over = over;
            if (_autoStagger > 0f) _autoStagger -= dt;
            for (int i = 0; i < _cards.Count; i++)
            {
                var c = _cards[i];
                if (!over && passivePerSecond > 0f)
                    c.Energy = Mathf.Min(100f, c.Energy + dt * passivePerSecond);
                if (autoUlt && !over && c.Energy >= 100f && _autoStagger <= 0f)
                {
                    _autoStagger = 0.55f;
                    TryFire(c);
                }
                c.Fill.fillAmount = Mathf.Lerp(c.Fill.fillAmount, c.Energy / 100f, dt * 10f);
                bool ready = c.Energy >= 100f && !over;
                c.Glow.enabled = ready;
                if (ready && !c.WasReady)
                {
                    c.Pop = 1f;
                    c.ShineT = 0f;
                    if (!autoUlt) Sfx.I?.Play("ready", 0.7f, 0f, 0.6f);
                }
                c.WasReady = ready;

                // Liquid charge fill (only touches the RectTransform when it visibly moves).
                float frac = ready ? 0f : Mathf.Clamp01(c.Fill.fillAmount);
                float h = Mathf.Round(frac * c.MaskH);
                if (Mathf.Abs(h - c.ShownH) >= 1f)
                {
                    c.ShownH = h;
                    c.ChargeMask.sizeDelta = new Vector2(0, h);
                    bool line = h > 1f && h < c.MaskH - 1f;
                    c.FillLine.enabled = line;
                    c.FillHalo.enabled = line;
                    c.FillLine.rectTransform.anchoredPosition = new Vector2(0, h - 2f);
                    c.FillHalo.rectTransform.anchoredPosition = new Vector2(0, h - 23f);
                }
                c.Portrait.color = ready ? Color.white : DimPortrait;

                int pct = ready || over ? -1 : Mathf.Clamp(Mathf.FloorToInt(c.Energy), 0, 99);
                if (pct != c.LastPct)
                {
                    c.LastPct = pct;
                    c.Pct.enabled = pct >= 0;
                    if (pct >= 0) c.Pct.text = _pctStr[pct];
                }

                if (c.Ribbon.gameObject.activeSelf != ready)
                    c.Ribbon.gameObject.SetActive(ready);

                // Ready flash + ribbon pop.
                if (c.Pop > 0f)
                {
                    c.Pop = Mathf.Max(0f, c.Pop - dt * 3.2f);
                    c.Flash.enabled = c.Pop > 0f;
                    c.Flash.color = new Color(1f, 0.95f, 0.8f, c.Pop * c.Pop * 0.75f);
                    float e = c.Pop * c.Pop;
                    c.Ribbon.localScale = new Vector3(1f + e * 0.6f, 1f + e * 0.6f, 1f);
                }
                else if (c.Flash.enabled) c.Flash.enabled = false;

                // Periodic shine sweep across a ready portrait.
                if (ready)
                {
                    c.ShineT += dt;
                    const float sweep = 0.45f, period = 1.7f;
                    float st = c.ShineT % period;
                    bool on = st < sweep;
                    if (c.Shine.gameObject.activeSelf != on) c.Shine.gameObject.SetActive(on);
                    if (on)
                    {
                        float k = st / sweep;
                        c.Shine.rectTransform.anchoredPosition = new Vector2(Mathf.Lerp(-c.MaskW, c.MaskW, k), 0);
                    }
                }
                else if (c.Shine.gameObject.activeSelf) c.Shine.gameObject.SetActive(false);
            }
        }
    }

    /// <summary>Shared Pause / Mute / Auto-Ult / Confirmed Retreat overlay for LaneScreen and ArenaScreen.</summary>
    public class CombatPauseOverlay
    {
        readonly Transform _root;
        readonly Func<bool> _isOver;
        readonly Action _onRetreat;
        GameObject _modal;
        bool _retreatArmed;
        public bool IsOpen => _modal != null;

        public CombatPauseOverlay(Transform root, float btnOffsetY, Func<bool> isOver, Action onRetreat)
        {
            _root = root;
            _isOver = isOver;
            _onRetreat = onRetreat;
            var btn = UI.Btn(root, "||", Open, UI.Style.Ghost, 26);
            btn.GetComponent<RectTransform>().At(1, 1, 96, 56, -24, btnOffsetY);
        }

        public void Open()
        {
            if (_modal != null || (_isOver != null && _isOver())) return;
            Sfx.I?.Play("ui", 0.5f);
            Time.timeScale = 0f;
            _retreatArmed = false;
            BuildModal();
        }

        void BuildModal()
        {
            if (_modal != null) UnityEngine.Object.Destroy(_modal);
            var dim = UI.Img(_root, Art.White, new Color(0, 0, 0, 0.75f), "pauseModal");
            dim.raycastTarget = true;
            dim.type = Image.Type.Simple; dim.rectTransform.Fill();
            _modal = dim.gameObject;
            var p = UI.Panel(dim.transform, Art.Panel, true);
            p.rectTransform.At(0.5f, 0.5f, 760, 680, 0, 0);
            p.raycastTarget = true;
            p.gameObject.AddComponent<Button>().transition = Selectable.Transition.None;

            UI.Title(p.transform, "PAUSED", 54, Color.white).rectTransform.HStretch(1, 68, -38, 30);

            var resume = UI.Btn(p.transform, "Resume", Close, UI.Style.Primary, 44);
            resume.GetComponent<RectTransform>().At(0.5f, 1, 560, 110, 0, -135);

            var s = SaveData.Current;
            bool muted = s != null && s.muted;
            var muteBtn = UI.Btn(p.transform, muted ? "Sound: OFF" : "Sound: ON", () =>
            {
                if (s != null) { s.muted = !s.muted; s.Save(); if (Sfx.I) Sfx.I.Muted = s.muted; }
                Sfx.I?.Play("ui", 0.5f);
                BuildModal();
            }, UI.Style.Secondary, 36);
            muteBtn.GetComponent<RectTransform>().At(0.5f, 1, 560, 96, 0, -268);

            bool autoU = s != null && s.autoUlts;
            var autoBtn = UI.Btn(p.transform, autoU ? "Auto-Ults: ON" : "Auto-Ults: OFF", () =>
            {
                if (s != null) { s.autoUlts = !s.autoUlts; s.Save(); }
                Sfx.I?.Play("ui", 0.5f);
                BuildModal();
            }, autoU ? UI.Style.Primary : UI.Style.Secondary, 36);
            autoBtn.GetComponent<RectTransform>().At(0.5f, 1, 560, 96, 0, -384);

            var retreatBtn = UI.Btn(p.transform, _retreatArmed ? "Confirm Retreat?" : "Retreat", () =>
            {
                if (!_retreatArmed)
                {
                    _retreatArmed = true;
                    Sfx.I?.Play("ui", 0.5f);
                    BuildModal();
                    return;
                }
                Close();
                _onRetreat?.Invoke();
            }, _retreatArmed ? UI.Style.Danger : UI.Style.Ghost, 34);
            retreatBtn.GetComponent<RectTransform>().At(0.5f, 1, 560, 96, 0, -520);
        }

        public void Close()
        {
            if (_modal == null) return;
            UnityEngine.Object.Destroy(_modal);
            _modal = null;
            _retreatArmed = false;
            Time.timeScale = 1f;
        }

        public void Dispose() => Close();
    }
}
