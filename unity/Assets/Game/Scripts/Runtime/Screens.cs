using System.Collections.Generic;
using System.Linq;
using Ashfall.Sim;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Ashfall
{
    // ============================ MENU ============================
    public class MenuScreen : MonoBehaviour
    {
        void Start()
        {
            var full = GameBoot.I.UiFull; var root = GameBoot.I.UiRoot;
            UI.Background(full, Art.Get("keyart"), Color.white);
            var top = UI.Img(full, Art.Gradient, new Color(0.025f, 0.035f, 0.045f, 0.75f), "sky");
            top.rectTransform.HStretch(1, 680);
            UI.BottomShade(full, 960, 0.98f);

            var title = UI.Title(root, "ASHFALL", 186, new Color(1f, 0.965f, 0.89f));
            title.rectTransform.HStretch(1, 220, -90, 32);
            title.fontStyle = FontStyles.Bold | FontStyles.Italic;
            title.characterSpacing = 7;
            title.textWrappingMode = TextWrappingModes.NoWrap;
            var subtitle = UI.Title(root, "VANGUARD", 78, Art.Orange);
            subtitle.rectTransform.HStretch(1, 104, -290);
            subtitle.characterSpacing = 26;
            foreach (int side in new[] { -1, 1 })
                UI.Img(root, Art.White, Art.Orange, "rule").rectTransform.At(0.5f, 1, 126, 6, side * 390, -340);

            var s = SaveData.Current;
            bool complete = s.cleared >= Campaign.LevelCount;
            int next = Mathf.Min(s.cleared + 1, Campaign.LevelCount);
            var level = Campaign.Get(next);
            string sector = Campaign.SectorNames[(next - 1) / 5].ToUpperInvariant();
            var mission = UI.Txt(root, complete ? "CAMPAIGN COMPLETE" : $"ZONE {next:00}    /    {sector}", 30,
                Art.Orange, TextAlignmentOptions.Center, true);
            mission.characterSpacing = 5;
            mission.rectTransform.HStretch(0, 46, 476);
            var place = UI.Title(root, complete ? "Endless Horde" : level.Name, 56, Color.white);
            place.rectTransform.HStretch(0, 78, 398, 36);
            place.enableAutoSizing = true; place.fontSizeMin = 36; place.fontSizeMax = 56;
            place.textWrappingMode = TextWrappingModes.NoWrap;

            var deploy = UI.Btn(root, complete ? "Play endless" : level.IsBoss ? "Prepare for boss" : "Prepare march", () =>
            {
                Sfx.I.Play("ui");
                Art.RerollStageMap();
                if (complete) GameBoot.I.ShowEndlessFormation();
                else GameBoot.I.ShowFormation(next);
            }, UI.Style.Primary, 50);
            deploy.GetComponent<RectTransform>().At(0.5f, 0, 832, 144, 0, 222);
            var glow = UI.Img(deploy.transform, Art.RoundedBorder, Art.Orange, "glow");
            glow.rectTransform.Fill(-8, -8, -8, -8);
            glow.gameObject.AddComponent<Pulse>().Amount = 0.012f;

            var map = UI.Btn(root, "Horde map", () => { Sfx.I.Play("ui"); GameBoot.I.ShowMap(); }, UI.Style.Secondary, 30);
            map.GetComponent<RectTransform>().At(0.5f, 0, 408, 96, -212, 100);
            var reset = UI.Btn(root, "New campaign", () => { Sfx.I.Play("ui"); ShowResetConfirm(root); }, UI.Style.Ghost, 27);
            reset.GetComponent<RectTransform>().At(0.5f, 0, 408, 96, 212, 100);
            UI.Txt(root, $"punchDev Studios     /     {s.cleared} of {Campaign.LevelCount} zones cleared", 24, Art.TextDim)
                .rectTransform.HStretch(0, 42, 24);
        }

        static void ShowResetConfirm(RectTransform root)
        {
            var dim = UI.Img(root, Art.White, new Color(0, 0, 0, 0.72f), "resetConfirm");
            dim.type = Image.Type.Simple; dim.rectTransform.Fill();
            UI.Clickable(dim, () => { Sfx.I.Play("ui"); Destroy(dim.gameObject); }, pressScale: false);
            var panel = UI.Panel(dim.transform, Art.Panel, true);
            panel.rectTransform.At(0.5f, 0.5f, 820, 420, 0, 0);
            panel.raycastTarget = true;
            panel.gameObject.AddComponent<Button>().transition = Selectable.Transition.None;
            UI.Title(panel.transform, "RESET CAMPAIGN?", 46, Art.Red).rectTransform.HStretch(1, 60, -40, 30);
            UI.Txt(panel.transform, "All cleared zones, troops, and hero XP will be lost.", 32, Color.white).rectTransform.HStretch(1, 110, -120, 40);
            var cancel = UI.Btn(panel.transform, "Cancel", () => { Sfx.I.Play("ui"); Destroy(dim.gameObject); }, UI.Style.Secondary, 40);
            cancel.GetComponent<RectTransform>().At(0.5f, 0, 320, 110, -180, 46);
            var confirm = UI.Btn(panel.transform, "Reset", () => { SaveData.Reset(); Sfx.I.Play("ui"); GameBoot.I.ShowMenu(); }, UI.Style.Danger, 40);
            confirm.GetComponent<RectTransform>().At(0.5f, 0, 320, 110, 180, 46);
        }
    }

    // ============================ HORDE MAP ============================
    public class MapScreen : MonoBehaviour
    {
        RectTransform _sheet;

        void Start()
        {
            var full = GameBoot.I.UiFull; var root = GameBoot.I.UiRoot;
            var s = SaveData.Current;
            var dark = UI.Img(full, Art.White, new Color(0.05f, 0.05f, 0.06f), "dark"); dark.type = Image.Type.Simple; dark.rectTransform.Fill();

            // Scrollable node path
            var scrollRt = UI.Rect(root, "scroll").Fill(0, s.cleared < Campaign.LevelCount ? 198 : 0, 0, 230);
            var scroll = scrollRt.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false; scroll.movementType = ScrollRect.MovementType.Elastic; scroll.decelerationRate = 0.12f;
            scrollRt.gameObject.AddComponent<RectMask2D>();
            scrollRt.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0.001f);
            var content = UI.Rect(scrollRt, "content");
            float step = 300, height = Campaign.LevelCount * step + 500;
            content.anchorMin = new Vector2(0, 0); content.anchorMax = new Vector2(1, 0); content.pivot = new Vector2(0.5f, 0);
            content.sizeDelta = new Vector2(0, height);
            scroll.content = content;

            Vector2 Pos(int lvl) => new Vector2(Mathf.Sin(lvl * 1.1f) * 300, 260 + (lvl - 1) * step);

            // Terrain scrolls with the route: map art is pre-processed to tile seamlessly up the content.
            var mapSpr = Art.Get("map_bg");
            float tileW = 1100, tileH = tileW * mapSpr.rect.height / mapSpr.rect.width;
            for (int i = 0; i * tileH < height; i++)
            {
                var tile = UI.Img(content, mapSpr, new Color(0.72f, 0.72f, 0.74f), "terrain");
                tile.type = Image.Type.Simple;
                var tr = tile.rectTransform;
                tr.anchorMin = tr.anchorMax = new Vector2(0.5f, 0); tr.pivot = new Vector2(0.5f, 0.5f);
                tr.sizeDelta = new Vector2(tileW, tileH + 2); tr.anchoredPosition = new Vector2(0, i * tileH + tileH / 2);
            }

            // The route is a real road: smooth curve through every zone, asphalt with a dashed center line (orange where you've been).
            Vector2 CR(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, float t)
            {
                float t2 = t * t, t3 = t2 * t;
                return 0.5f * (2 * p1 + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t2 + (-p0 + 3 * p1 - 3 * p2 + p3) * t3);
            }
            void Piece(Vector2 a, Vector2 b, float thick, Color c, float lenScale, string name)
            {
                var img = UI.Img(content, Art.White, c, name); img.type = Image.Type.Simple;
                var r = img.rectTransform; r.anchorMin = r.anchorMax = new Vector2(0.5f, 0); r.pivot = new Vector2(0.5f, 0.5f);
                var d = b - a; r.sizeDelta = new Vector2(d.magnitude * lenScale + (lenScale >= 1 ? thick * 0.5f : 0), thick);
                r.anchoredPosition = (a + b) / 2; r.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            }
            var path = new List<(Vector2 p, int seg)>();
            for (int l = 0; l < Campaign.LevelCount; l++)
            {
                Vector2 p0 = Pos(Mathf.Max(0, l - 1)), p1 = Pos(l), p2 = Pos(l + 1), p3 = Pos(Mathf.Min(Campaign.LevelCount, l + 2));
                if (l == 0) { p1 = new Vector2(0, 0); p0 = new Vector2(0, -200); }
                for (int k = 0; k < 5; k++) path.Add((CR(p0, p1, p2, p3, k / 5f), l));
            }
            path.Add((Pos(Campaign.LevelCount), Campaign.LevelCount));
            for (int i = 0; i + 1 < path.Count; i++) Piece(path[i].p, path[i + 1].p, 86, new Color(0.04f, 0.04f, 0.05f, 0.85f), 1, "roadEdge");
            for (int i = 0; i + 1 < path.Count; i++) Piece(path[i].p, path[i + 1].p, 64, new Color(0.17f, 0.16f, 0.15f, 0.95f), 1, "road");
            for (int i = 0; i + 1 < path.Count; i += 2)
            {
                Piece(path[i].p, path[i + 1].p, 8, path[i].seg <= s.cleared ? Art.Orange : new Color(1, 1, 1, 0.4f), 0.6f, "dash");
            }

            // Sector bands: 8 planned regions across 40 zones, each capped by a boss.
            var sectors = Campaign.SectorNames;
            for (int k = 0; k < sectors.Length; k++)
            {
                float y = k == 0 ? 74 : Pos(k * 5).y + 120;
                var band = UI.Img(content, Art.White, new Color(0.018f, 0.03f, 0.045f, 0.86f), "band"); band.type = Image.Type.Simple;
                band.rectTransform.anchorMin = new Vector2(0, 0); band.rectTransform.anchorMax = new Vector2(1, 0);
                band.rectTransform.sizeDelta = new Vector2(0, 68); band.rectTransform.anchoredPosition = new Vector2(0, y);
                var line = UI.Img(content, Art.White, new Color(1f, 0.56f, 0.16f, 0.45f), "line"); line.type = Image.Type.Simple;
                line.rectTransform.anchorMin = new Vector2(0, 0); line.rectTransform.anchorMax = new Vector2(1, 0);
                line.rectTransform.sizeDelta = new Vector2(-80, 3); line.rectTransform.anchoredPosition = new Vector2(0, y - 26);
                var lbl = UI.Txt(content, $"<color=#ff9a4a>SECTOR {k + 1}</color>  ·  {sectors[k].ToUpperInvariant()}", 30, Color.white, TextAlignmentOptions.Center, true, "sector");
                lbl.characterSpacing = 8; lbl.outlineWidth = 0.2f; lbl.outlineColor = new Color32(0, 0, 0, 255);
                var lr = lbl.rectTransform; lr.anchorMin = lr.anchorMax = new Vector2(0.5f, 0); lr.sizeDelta = new Vector2(900, 44); lr.anchoredPosition = new Vector2(0, y + 6);
            }

            for (int l = 1; l <= Campaign.LevelCount; l++) Node(content, l, Pos(l));
            // Position the next battle using the actual safe viewport, including on short phones.
            float viewport = scrollRt.rect.height;
            float focus = Pos(Mathf.Min(s.cleared + 1, Campaign.LevelCount)).y;
            scroll.verticalNormalizedPosition = Mathf.Clamp01((focus - viewport * 0.38f) / Mathf.Max(1, height - viewport));

            // Top bar
            var bar = UI.Panel(root, Art.Panel, true); bar.rectTransform.HStretch(1, 200, -16, 20);
            var back = UI.Btn(bar.transform, "<", () => { Sfx.I.Play("ui"); GameBoot.I.ShowMenu(); }, UI.Style.Ghost, 50);
            back.GetComponent<RectTransform>().At(0, 0.5f, 110, 110, 20, 0);
            UI.Title(bar.transform, "Horde Map", 40, Color.white, TextAlignmentOptions.Left).rectTransform.At(0, 1, 310, 80, 148, -16);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            var dev = UI.Btn(bar.transform, s.devUnlock ? "All zones: ON" : "All zones: OFF", () =>
            {
                s.devUnlock = !s.devUnlock; s.Save(); Sfx.I.Play("ui"); GameBoot.I.ShowMap();
            }, s.devUnlock ? UI.Style.Primary : UI.Style.Ghost, 18);
            dev.GetComponent<RectTransform>().At(1, 1, 166, 82, -16, -14);
            float btnRight = -192f;
#else
            float btnRight = -18f;
#endif
            string endlessLbl = s.bestEndlessSeconds > 0 ? $"Endless ({s.bestEndlessSeconds}s)" : "Endless";
            var endless = UI.Btn(bar.transform, endlessLbl, () => { Sfx.I.Play("ui"); GameBoot.I.ShowEndlessFormation(); }, UI.Style.Danger, 24);
            endless.GetComponent<RectTransform>().At(1, 1, 188, 82, btnRight, -14);
            var armoryBtn = UI.Btn(bar.transform, $"Armory · {UI.Num(s.scrap)}", () => { Sfx.I.Play("ui"); ShowArmory(); }, UI.Style.Primary, 23);
            armoryBtn.GetComponent<RectTransform>().At(1, 1, 216, 82, btnRight - 200f, -14);
            var troops = UI.Txt(bar.transform, $"T{s.tier}   Brawler <b>{UI.Num(s.brawler)}</b>   Marksman <b>{UI.Num(s.marksman)}</b>   Rig <b>{UI.Num(s.rig)}</b>   <color=#ffb070>Scrap <b>{UI.Num(s.scrap)}</b></color>", 26, Art.TextDim, TextAlignmentOptions.Left);
            troops.rectTransform.At(0, 0, 870, 52, 150, 26);
            troops.enableAutoSizing = true; troops.fontSizeMin = 18; troops.fontSizeMax = 26;
            troops.textWrappingMode = TextWrappingModes.NoWrap;
            if (s.cleared < Campaign.LevelCount)
            {
                var next = Campaign.Get(s.cleared + 1);
                var dock = UI.Panel(root, new Color(0.035f, 0.045f, 0.055f, 0.97f), true);
                dock.rectTransform.HStretch(0, 168, 16, 20);
                var caption = next.IsBoss ? "BOSS" : "NEXT ZONE";
                UI.Label(dock.transform, $"{caption}  /  {next.Level:00}", Art.Orange)
                    .rectTransform.At(0, 1, 580, 38, 36, -25);
                var name = UI.Txt(dock.transform, next.Name, 44, Color.white, TextAlignmentOptions.Left, true);
                name.rectTransform.At(0, 0, 586, 68, 34, 24);
                name.enableAutoSizing = true; name.fontSizeMin = 26; name.fontSizeMax = 44;
                name.textWrappingMode = TextWrappingModes.NoWrap;
                var intel = UI.Btn(dock.transform, "View intel", () => { Sfx.I.Play("ui"); ShowSheet(next); }, UI.Style.Primary, 36);
                intel.GetComponent<RectTransform>().At(1, 0.5f, 348, 116, -26);
            }
        }

        void Node(RectTransform content, int lvl, Vector2 pos)
        {
            var s = SaveData.Current;
            var def = Campaign.Get(lvl);
            bool cleared = lvl <= s.cleared, current = lvl == s.cleared + 1, locked = !s.IsDevUnlocked && lvl > s.cleared + 1;
            float size = def.IsBoss ? 220 : 150;
            var ring = UI.Img(content, Art.Circle, locked ? new Color(0.15f, 0.15f, 0.17f, 0.95f) : cleared ? new Color(0.1f, 0.3f, 0.3f, 0.95f) : new Color(0.25f, 0.12f, 0.03f, 0.95f), $"node{lvl}");
            var rt = ring.rectTransform; rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0); rt.sizeDelta = new Vector2(size, size); rt.anchoredPosition = pos;
            var edge = UI.Img(ring.transform, Art.Ring, locked ? new Color(1, 1, 1, 0.25f) : cleared ? Art.Teal : Art.Orange, "edge");
            edge.rectTransform.Fill(-6, -6, -6, -6);
            if (current) { var g = UI.Img(ring.transform, Art.Glow, Art.Orange, "glow"); g.rectTransform.Fill(-60, -60, -60, -60); g.gameObject.AddComponent<Pulse>(); g.transform.SetAsFirstSibling(); }
            if (def.IsBoss)
            {
                var bSpr = Art.BossSprite(def.Enemy[0].UnitId, out var bTint);
                var boss = UI.Pic(ring.transform, bSpr, "boss");
                boss.rectTransform.Fill(14, 14, 14, 14);
                boss.color = locked ? new Color(0.25f, 0.25f, 0.25f) : bTint;
            }
            else
            {
                var n = UI.Title(ring.transform, lvl.ToString(), 64, locked ? new Color(1, 1, 1, 0.35f) : Color.white);
                n.rectTransform.Fill();
            }
            var nm = UI.Txt(ring.transform, (def.IsBoss ? "<color=#ff6a50>BOSS</color>  " : "") + def.Name, 30, locked ? new Color(1, 1, 1, 0.4f) : Color.white, TextAlignmentOptions.Center, true);
            nm.rectTransform.At(0.5f, 0, 520, 40, 0, -46);
            nm.outlineWidth = 0.2f; nm.outlineColor = new Color32(0, 0, 0, 255);
            if (cleared)
            {
                var rec = s.GetRecord(lvl);
                if (rec != null && rec.stars > 0)
                {
                    var band = UI.Panel(ring.transform, Art.Panel);
                    band.rectTransform.At(0.5f, 1, 138, 42, 0, 30);
                    UI.Rating(band.transform, rec.stars, 36).Fill();
                }
                else UI.Txt(ring.transform, "CLEARED", 22, Art.Teal, TextAlignmentOptions.Center, true)
                    .rectTransform.At(0.5f, 1, 220, 34, 0, 32);
            }
            if (!locked) UI.Clickable(ring, () => { Sfx.I.Play("ui"); ShowSheet(def); });
        }

        void ShowSheet(LevelDef def)
        {
            if (_sheet) Destroy(_sheet.gameObject);
            var root = GameBoot.I.UiRoot;
            var dim = UI.Img(root, Art.White, new Color(0, 0, 0, 0.55f), "dim"); dim.type = Image.Type.Simple; dim.rectTransform.Fill();
            _sheet = dim.rectTransform;
            UI.Clickable(dim, () => { Destroy(_sheet.gameObject); });
            var p = UI.Panel(_sheet, Art.Panel, true); p.rectTransform.HStretch(0, 1060, 20, 20);
            p.raycastTarget = true;
            p.gameObject.AddComponent<Button>().transition = Selectable.Transition.None; // swallow taps so the sheet stays open
            UI.Title(p.transform, def.Name, 56, Color.white).rectTransform.HStretch(1, 70, -40, 40);
            UI.Txt(p.transform, def.IsBoss ? "<color=#ff6a50>BOSS ZONE</color>" : $"ZONE {def.Level}", 30, Art.TextDim, TextAlignmentOptions.Center, true).rectTransform.HStretch(1, 40, -110);

            UI.Txt(p.transform, "HOSTILES", 28, Art.Orange, TextAlignmentOptions.Left, true).rectTransform.HStretch(1, 40, -170, 50);
            for (int i = 0; i < def.Enemy.Count; i++)
                EnemyCard(p.transform, def.Enemy[i], i, def.Enemy.Count, -220);

            var (first, troops, xp) = SaveData.Current.VictoryRewards(def);
            UI.Txt(p.transform, first ? "FIRST CLEAR" : "REPLAY REWARDS", 28, Art.Orange, TextAlignmentOptions.Left, true).rectTransform.HStretch(1, 40, -640, 50);
            string unlock = first ? def.UnlockHeroId : null;
            string rw = $"+{troops} of each troop     +{xp} hero XP" + (first && def.RewardTier > SaveData.Current.tier ? $"\nTroop promotion to <color=#ffb070>Tier {def.RewardTier}</color>" : "")
                + (unlock != null && !SaveData.Current.Has(unlock) ? $"\nNew hero: <color=#ffb070>{Db.Heroes[unlock].Name}</color>" : "");
            UI.Txt(p.transform, rw, 32, Color.white, TextAlignmentOptions.TopLeft).rectTransform.HStretch(1, 140, -690, 50);

            var go = UI.Btn(p.transform, "Prepare March", () => { Sfx.I.Play("ui"); GameBoot.I.ShowFormation(def.Level); }, UI.Style.Primary, 52);
            go.GetComponent<RectTransform>().At(0.5f, 0, 700, 140, 0, 50);
        }

        void ShowArmory()
        {
            if (_sheet) Destroy(_sheet.gameObject);
            var s = SaveData.Current;
            var root = GameBoot.I.UiRoot;
            var dim = UI.Img(root, Art.White, new Color(0, 0, 0, 0.72f), "armoryDim"); dim.type = Image.Type.Simple; dim.rectTransform.Fill();
            _sheet = dim.rectTransform;
            UI.Clickable(dim, () => { Destroy(_sheet.gameObject); GameBoot.I.ShowMap(); }, pressScale: false);

            var p = UI.Panel(_sheet, Art.Panel, true); p.rectTransform.Fill(24, 90, 24, 90);
            p.raycastTarget = true;
            p.gameObject.AddComponent<Button>().transition = Selectable.Transition.None;
            UI.Title(p.transform, "Scrap Armory", 50, Color.white, TextAlignmentOptions.Left).rectTransform.At(0, 1, 520, 64, 34, -26);
            var scrapLbl = UI.Txt(p.transform, $"SCRAP  <b>{UI.Num(s.scrap)}</b>", 34, Art.Orange, TextAlignmentOptions.Right, true);
            scrapLbl.rectTransform.At(1, 1, 360, 50, -34, -34);

            var scrollRt = UI.Rect(p.transform, "armoryScroll").Fill(20, 140, 20, 110);
            var scroll = scrollRt.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false; scroll.movementType = ScrollRect.MovementType.Elastic; scroll.decelerationRate = 0.12f;
            scrollRt.gameObject.AddComponent<RectMask2D>();
            scrollRt.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0.001f);
            var content = UI.Rect(scrollRt, "content");
            content.anchorMin = new Vector2(0, 1); content.anchorMax = new Vector2(1, 1); content.pivot = new Vector2(0.5f, 1);
            content.sizeDelta = new Vector2(0, ArmoryUpgrades.Count * 206 + 16);
            scroll.content = content;

            for (int i = 0; i < ArmoryUpgrades.Count; i++)
            {
                int idx = i;
                var def = ArmoryUpgrades.Catalog[idx];
                int cur = ArmoryUpgrades.LevelOf(s.upgrades, def.Stat);
                int cost = ArmoryUpgrades.CostForNext(cur);
                bool maxed = cur >= ArmoryUpgrades.MaxLevel;
                bool canAfford = !maxed && s.scrap >= cost;

                var card = UI.Panel(content, Art.PanelLight, true);
                card.rectTransform.HStretch(1, 190, -8 - i * 206, 12);
                UI.Pic(card.transform, Art.Get(def.Icon), "ico").rectTransform.At(0, 0.5f, 116, 116, 20, 0);
                UI.Txt(card.transform, def.Name.ToUpperInvariant(), 30, Color.white, TextAlignmentOptions.Left, true).rectTransform.At(0, 1, 460, 38, 152, -22);
                UI.Txt(card.transform, def.PerLevelDesc, 23, Art.TextDim, TextAlignmentOptions.Left).rectTransform.At(0, 1, 480, 34, 152, -62);
                string pips = "";
                for (int k = 0; k < ArmoryUpgrades.MaxLevel; k++)
                    pips += k < cur ? "<color=#ff8f28>●</color> " : "<color=#555a60>○</color> ";
                UI.Txt(card.transform, $"{pips} <color=#9aa0a6>LV {cur}/{ArmoryUpgrades.MaxLevel}</color>", 26, Color.white, TextAlignmentOptions.Left, true).rectTransform.At(0, 0, 480, 36, 152, 24);

                string btnTxt = maxed ? "MAX" : $"UPGRADE\n{UI.Num(cost)}";
                var buy = UI.Btn(card.transform, btnTxt, () =>
                {
                    if (!s.TryBuyUpgrade(idx)) return;
                    s.Save();
                    Sfx.I.Play("combo", 0.7f, 0f);
                    ShowArmory();
                }, canAfford ? UI.Style.Primary : UI.Style.Secondary, 24);
                buy.interactable = canAfford;
                buy.GetComponent<RectTransform>().At(1, 0.5f, 230, 124, -20, 0);
            }

            var close = UI.Btn(p.transform, "Close", () => { Sfx.I.Play("ui"); Destroy(_sheet.gameObject); GameBoot.I.ShowMap(); }, UI.Style.Secondary, 40);
            close.GetComponent<RectTransform>().At(0.5f, 0, 400, 96, 0, 24);
        }

        public static void EnemyCard(Transform parent, SquadSetup e, int i, int n, float y)
        {
            var u = Db.Units[e.UnitId];
            float w = 300, gap = 20, x = (i - (n - 1) / 2f) * (w + gap);
            var c = UI.Panel(parent, Art.PanelLight, true);
            c.rectTransform.At(0.5f, 1, w, 400, x, y);
            var pic = UI.Pic(c.transform, Art.UnitPortrait(e.UnitId, out var pTint), "pic"); pic.color = pTint; pic.rectTransform.At(0.5f, 1, w - 40, 240, 0, -16);
            UI.Txt(c.transform, u.Name.ToUpperInvariant(), 28, Color.white, TextAlignmentOptions.Center, true).rectTransform.At(0.5f, 0, w, 36, 0, 100);
            UI.Txt(c.transform, u.IsBoss ? "BOSS" : UI.Num(e.Count), 36, Art.Red, TextAlignmentOptions.Center, true).rectTransform.At(0.5f, 0, w, 44, 0, 54);
            var cls = UI.Txt(c.transform, $"{Art.ClassName(u.Class)} · {(e.Row == Row.Front ? "FRONT" : "BACK")}", 22, Art.ClassColor(u.Class), TextAlignmentOptions.Center, true);
            cls.rectTransform.At(0.5f, 0, w, 30, 0, 18);
        }
    }

    // ============================ FORMATION ============================
    public class FormationScreen : MonoBehaviour
    {
        LevelDef _level;
        bool _endless;
        readonly List<System.Action> _refreshers = new List<System.Action>();
        TextMeshProUGUI _power, _verdict;
        Image _ratioFill;
        Button _march;

        public void Init(int level) { _endless = false; _level = Campaign.Get(level); Build(); }
        public void InitEndless()
        {
            _endless = true;
            _level = new LevelDef { Level = Mathf.Max(1, SaveData.Current.cleared), Name = "Endless Horde", Background = "lane_01" };
            _level.Enemy.Add(new SquadSetup { UnitId = "shambler", Count = 1000, Row = Row.Front, StatMult = 1.5f });
            _level.Enemy.Add(new SquadSetup { UnitId = "bloater", Count = 400, Row = Row.Front, StatMult = 1.5f });
            _level.Enemy.Add(new SquadSetup { UnitId = "spitter", Count = 600, Row = Row.Back, StatMult = 1.5f });
            Build();
        }

        void Build()
        {
            var full = GameBoot.I.UiFull; var root = GameBoot.I.UiRoot;
            var s = SaveData.Current;
            UI.Background(full, Art.StageMap(_level.Background), new Color(0.32f, 0.32f, 0.35f));
            var shade = UI.Img(full, Art.White, new Color(0.02f, 0.02f, 0.03f, 0.45f), "shade"); shade.type = Image.Type.Simple; shade.rectTransform.Fill();

            // ---- Header ----
            var back = UI.Btn(root, "<", () => { Sfx.I.Play("ui"); GameBoot.I.ShowMap(); }, UI.Style.Ghost, 46);
            back.GetComponent<RectTransform>().At(0, 1, 96, 96, 24, -24);
            UI.Title(root, _endless ? "Endless Horde" : "Prepare March", 50, _endless ? Art.Red : Color.white).rectTransform.HStretch(1, 64, -26, 130);
            UI.Txt(root, _endless ? $"<color=#ff9a4a>ENDLESS MODE  ·</color>  Best {s.bestEndlessSeconds}s / {s.bestEndlessKills} kills" : $"<color=#9aa0a6>ZONE {_level.Level}  ·</color>  {_level.Name}", 28, Color.white, TextAlignmentOptions.Center, true).rectTransform.HStretch(1, 36, -90, 130);

            // ---- Hostile intel ----
            UI.Label(root, "Hostile intel", new Color(1f, 0.55f, 0.5f)).rectTransform.HStretch(1, 28, -148, 32);
            var enemyRow = UI.Rect(root, "enemy").HStretch(1, 150, -182, 24);
            int n = _level.Enemy.Count;
            for (int i = 0; i < n; i++)
            {
                var e = _level.Enemy[i]; var u = Db.Units[e.UnitId];
                float gap = 16, w = (1032 - gap * (n - 1)) / n, x = -516 + w / 2 + i * (w + gap);
                var c = UI.Panel(enemyRow, new Color(0.16f, 0.05f, 0.04f, 0.92f), out var cBorder); c.rectTransform.At(0.5f, 1, w, 150, x, 0);
                cBorder.color = new Color(1f, 0.35f, 0.3f, 0.35f);
                var epPic = UI.Pic(c.transform, Art.UnitPortrait(e.UnitId, out var eTint), "pic"); epPic.color = eTint; epPic.rectTransform.At(0, 0.5f, 104, 136, 8, 0);
                var nm = UI.Txt(c.transform, u.Name.ToUpperInvariant(), 22, Color.white, TextAlignmentOptions.Left, true); nm.rectTransform.At(0, 1, w - 124, 28, 116, -14); nm.textWrappingMode = TextWrappingModes.NoWrap; nm.enableAutoSizing = true; nm.fontSizeMin = 14; nm.fontSizeMax = 22;
                UI.Txt(c.transform, u.IsBoss ? "BOSS" : UI.Num(e.Count), 38, UI.Bad, TextAlignmentOptions.Left, true).rectTransform.At(0, 1, w - 124, 44, 116, -44);
                UI.Txt(c.transform, $"<color=#{ColorUtility.ToHtmlStringRGB(Art.ClassColor(u.Class))}>{Art.ClassName(u.Class)}</color>  <color=#8a9096>{(e.Row == Row.Front ? "FRONT" : "BACK")}</color>", 19, Color.white, TextAlignmentOptions.Left, true).rectTransform.At(0, 1, w - 124, 26, 116, -100);
            }
            var hint = UI.Txt(root, "<color=#f3734a>MELEE</color> > <color=#59ccf2>RANGED</color> > <color=#f2cc4d>HEAVY</color> > <color=#f3734a>MELEE</color>   <color=#8a9096>counter = +25% damage</color>", 23, Color.white, TextAlignmentOptions.Center, true);
            hint.rectTransform.HStretch(1, 34, -344, 24);

            // ---- Squads (scrollable between header & footer for 16:9 / 18:9 / 20:9) ----
            var scrollRt = UI.Rect(root, "squadScroll").Fill(0, 224, 0, 384);
            var scroll = scrollRt.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false; scroll.movementType = ScrollRect.MovementType.Elastic; scroll.decelerationRate = 0.12f;
            scrollRt.gameObject.AddComponent<RectMask2D>();
            scrollRt.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0.001f);
            var content = UI.Rect(scrollRt, "content");
            content.anchorMin = new Vector2(0, 1); content.anchorMax = new Vector2(1, 1); content.pivot = new Vector2(0.5f, 1);
            content.sizeDelta = new Vector2(0, 3 * 446 + 16);
            scroll.content = content;
            for (int i = 0; i < 3; i++) SlotCard(content, i, -8 - i * 446);

            // ---- Footer: power comparison + CTA ----
            var bottom = UI.Panel(root, Art.Panel, true); bottom.rectTransform.HStretch(0, 196, 16, 24);
            UI.Label(bottom.transform, "March power").rectTransform.At(0, 1, 400, 28, 32, -26);
            _power = UI.Txt(bottom.transform, "", 44, Color.white, TextAlignmentOptions.Left, true); _power.rectTransform.At(0, 1, 560, 56, 32, -56);
            var rbg = UI.Img(bottom.transform, Art.Rounded, new Color(0, 0, 0, 0.6f), "ratio"); rbg.rectTransform.At(0, 0, 540, 12, 32, 40);
            _ratioFill = UI.Img(rbg.transform, Art.White, UI.Good, "fill"); _ratioFill.type = Image.Type.Filled; _ratioFill.fillMethod = Image.FillMethod.Horizontal; _ratioFill.rectTransform.Fill(2, 2, 2, 2);
            _verdict = UI.Txt(bottom.transform, "", 22, Color.white, TextAlignmentOptions.Left, true); _verdict.rectTransform.At(0, 0, 540, 28, 32, 58);
            _march = UI.Btn(bottom.transform, _endless ? "Survive!" : "March!", () =>
            {
                if (s.BuildMarch().Count == 0) return;
                s.Save(); Sfx.I.Play("ui");
                if (_endless) GameBoot.I.ShowEndlessBattle();
                else GameBoot.I.ShowBattle(_level.Level);
            }, _endless ? UI.Style.Danger : UI.Style.Primary, 54);
            _march.GetComponent<RectTransform>().At(1, 0.5f, 400, 140, -28, 0);
            var marchGlow = UI.Img(_march.transform, Art.RoundedBorder, Art.Orange, "glow"); marchGlow.rectTransform.Fill(-8, -8, -8, -8);
            marchGlow.gameObject.AddComponent<Pulse>().Amount = 0.03f;
            Refresh();
        }

        void Refresh()
        {
            var s = SaveData.Current;
            foreach (var r in _refreshers) r();
            float p = 0;
            for (int i = 0; i < 3; i++)
            {
                var sl = s.slots[i];
                p += SaveData.Power(sl.unitId, s.tier, sl.count, sl.heroId, sl.heroId != null ? s.HeroLevel(sl.heroId) : 1);
            }
            float ep = _level.Enemy.Sum(e => e.Count * (Db.Units[e.UnitId].Base.Atk * 2 + Db.Units[e.UnitId].Base.Def + Db.Units[e.UnitId].Base.Hp / 3) * e.StatMult / 10f);
            float ratio = p / Mathf.Max(1, ep);
            var vc = ratio > 1.4f ? UI.Good : ratio > 0.95f ? new Color(1f, 0.7f, 0.44f) : UI.Bad;
            string vt = ratio > 1.4f ? "FAVORABLE" : ratio > 0.95f ? "EVEN FIGHT" : "RISKY";
            _power.text = $"{UI.Num(p)} <size=55%><color=#8a9096>vs {UI.Num(ep)}</color></size>";
            _march.interactable = s.slots.Any(slot => slot.count > 0);
            _verdict.text = !_march.interactable ? "ASSIGN TROOPS TO MARCH" : $"<color=#{ColorUtility.ToHtmlStringRGB(vc)}>{vt}</color>";
            _ratioFill.color = vc;
            _ratioFill.fillAmount = Mathf.Clamp01(ratio / 2f);
        }

        void ShowHeroes(int slot)
        {
            Sfx.I.Play("ui");
            var s = SaveData.Current;
            var dim = UI.Img(GameBoot.I.UiRoot, Art.White, new Color(0, 0, 0, 0.78f), "heroPicker");
            dim.rectTransform.Fill();
            void Close() { dim.gameObject.SetActive(false); Destroy(dim.gameObject); }
            UI.Clickable(dim, Close, false);
            int rows = (s.heroes.Count + 1) / 2;
            var sheet = UI.Panel(dim.transform, new Color(0.06f, 0.07f, 0.08f, 1), true);
            sheet.rectTransform.At(0.5f, 0.5f, 1020, 300 + rows * 255);
            sheet.raycastTarget = true;
            sheet.gameObject.AddComponent<Button>().transition = Selectable.Transition.None;
            var unit = Db.Units[s.slots[slot].unitId];
            UI.Title(sheet.transform, SaveData.SlotNames[slot], 44, Art.Orange, TextAlignmentOptions.Left)
                .rectTransform.At(0, 1, 940, 54, 36, -24);
            UI.Txt(sheet.transform, $"Choose a hero for your {unit.Name} squad", 30, Color.white, TextAlignmentOptions.Left)
                .rectTransform.At(0, 1, 940, 44, 36, -80);

            void Select(string id)
            {
                if (s.AssignHero(slot, id)) { Sfx.I.Play("ui"); Refresh(); }
                Close();
            }
            for (int i = 0; i < s.heroes.Count; i++)
            {
                var hero = Db.Heroes[s.heroes[i].id];
                int owner = System.Array.FindIndex(s.slots, x => x.heroId == hero.Id);
                bool selected = owner == slot;
                var card = UI.Panel(sheet.transform, selected ? UI.Selected : Art.PanelLight, out var border);
                card.name = "pick_" + hero.Id;
                border.color = selected ? Art.Orange : UI.Hairline;
                card.rectTransform.At(0, 1, 470, 236, 30 + i % 2 * 490, -140 - i / 2 * 255);
                UI.Pic(card.transform, Art.HeroPortrait(hero.Id)).rectTransform.At(0, 0.5f, 160, 208, 12);
                void Line(string value, int offset, float size, Color color)
                {
                    var label = UI.Txt(card.transform, value, size, color, TextAlignmentOptions.Left, true);
                    label.rectTransform.At(0, 1, 272, 44, 184, -offset);
                    label.enableAutoSizing = true; label.fontSizeMin = 16; label.fontSizeMax = size;
                    label.textWrappingMode = TextWrappingModes.NoWrap;
                }
                Line(hero.Name, 18, 30, Color.white);
                Line($"Lv {s.HeroLevel(hero.Id)}   /   {hero.UltName}", 66, 24, Art.TextDim);
                Line(MarchModifiers.DescribePassive(hero, unit.Class), 110, 23, hero.Affinity == unit.Class ? UI.Good : Color.white);
                string action = owner < 0 ? "Assign" : selected ? "Assigned" :
                    (s.slots[slot].heroId == null ? "Move from " : "Swap with ") + SaveData.SlotNames[owner];
                Line(action, 172, 26, Art.Orange);
                UI.Clickable(card, () => Select(hero.Id));
            }
            var remove = UI.Btn(sheet.transform, "Unassign", () => Select(null), UI.Style.Ghost, 32);
            remove.GetComponent<RectTransform>().At(0, 0, 470, 104, 30, 30);
            remove.interactable = s.slots[slot].heroId != null;
            var cancel = UI.Btn(sheet.transform, "Cancel", Close, UI.Style.Secondary, 32);
            cancel.GetComponent<RectTransform>().At(1, 0, 470, 104, -30, 30);
        }

        void SlotCard(RectTransform root, int idx, float y)
        {
            var s = SaveData.Current;
            var card = UI.Panel(root, Art.Panel, true);
            card.rectTransform.HStretch(1, 430, y, 24);
            UI.Label(card.transform, SaveData.SlotNames[idx], Art.Orange).rectTransform.At(0, 1, 300, 28, 28, -20);
            var matchup = UI.Pill(card.transform, UI.Good, out var matchBg, out var matchBorder, 19);
            matchBg.rectTransform.At(1, 1, 420, 36, -24, -16);

            // Hero assignment
            var heroFrame = UI.Panel(card.transform, UI.Chip, out var heroBorder);
            heroFrame.name = $"heroSlot{idx}";
            heroFrame.rectTransform.At(0, 1, 236, 352, 24, -60);
            var heroPic = UI.Pic(heroFrame.transform, null, "hero"); heroPic.preserveAspect = false; heroPic.rectTransform.At(0.5f, 1, 220, 250, 0, -8);
            var heroEmpty = UI.Txt(heroFrame.transform, "+\n<size=40%>ASSIGN\nHERO</size>", 72, new Color(1, 1, 1, 0.35f), TextAlignmentOptions.Center, true); heroEmpty.rectTransform.At(0.5f, 1, 220, 250, 0, -8);
            var heroName = UI.Txt(heroFrame.transform, "", 24, Color.white, TextAlignmentOptions.Center, true); heroName.rectTransform.At(0.5f, 0, 224, 30, 0, 66);
            heroName.textWrappingMode = TextWrappingModes.NoWrap; heroName.enableAutoSizing = true; heroName.fontSizeMin = 14; heroName.fontSizeMax = 24;
            var heroSub = UI.Txt(heroFrame.transform, "", 18, new Color(1f, 0.69f, 0.44f), TextAlignmentOptions.Center, true); heroSub.rectTransform.At(0.5f, 0, 224, 24, 0, 38);
            heroSub.textWrappingMode = TextWrappingModes.NoWrap; heroSub.enableAutoSizing = true; heroSub.fontSizeMin = 12; heroSub.fontSizeMax = 18;
            var heroPassive = UI.Txt(heroFrame.transform, "", 16, Art.TextDim, TextAlignmentOptions.Center, true); heroPassive.rectTransform.At(0.5f, 0, 224, 24, 0, 12);
            heroPassive.textWrappingMode = TextWrappingModes.NoWrap; heroPassive.enableAutoSizing = true; heroPassive.fontSizeMin = 11; heroPassive.fontSizeMax = 16;
            UI.Clickable(heroFrame, () => ShowHeroes(idx));

            // Troop type
            const float colX = 280, colW = 1032 - 280 - 24;
            UI.Label(card.transform, "Troop type").rectTransform.At(0, 1, 300, 26, colX, -64);
            var types = new Dictionary<string, (Image bg, Image border, Image check)>();
            float chipW = (colW - 2 * 14) / 3;
            for (int t = 0; t < 3; t++)
            {
                string unit = Db.PlayerUnits[t];
                var u = Db.Units[unit];
                var b = UI.Panel(card.transform, UI.Chip, out var bBorder);
                b.rectTransform.At(0, 1, chipW, 156, colX + t * (chipW + 14), -96);
                UI.Pic(b.transform, Art.Get(Art.UnitSprite(unit)), "pic").rectTransform.Fill(16, 40, 16, 8);
                var nm = UI.Txt(b.transform, u.Name.ToUpperInvariant(), 20, Art.ClassColor(u.Class), TextAlignmentOptions.Center, true); nm.rectTransform.At(0.5f, 0, chipW - 8, 28, 0, 8);
                nm.textWrappingMode = TextWrappingModes.NoWrap; nm.characterSpacing = 3;
                var chk = UI.Img(b.transform, Art.Circle, Art.Orange, "check"); chk.rectTransform.At(1, 1, 30, 30, -8, -8);
                var dot = UI.Img(chk.transform, Art.Circle, new Color(0.08f, 0.05f, 0.02f), "dot"); dot.rectTransform.Fill(9, 9, 9, 9);
                types[unit] = (b, bBorder, chk);
                UI.Clickable(b, () =>
                {
                    s.slots[idx].unitId = unit;
                    s.slots[idx].count = Mathf.Min(s.Capacity, s.Available(unit, idx));
                    Sfx.I.Play("ui"); Refresh();
                });
            }

            // Squad size
            UI.Label(card.transform, "Squad size").rectTransform.At(0, 1, 300, 26, colX, -272);
            var countTxt = UI.Txt(card.transform, "", 30, Color.white, TextAlignmentOptions.Right, true);
            countTxt.rectTransform.At(0, 1, 330, 40, colX + colW - 130 - 330, -264); countTxt.textWrappingMode = TextWrappingModes.NoWrap;
            var maxBtn = UI.Btn(card.transform, "Max", null, UI.Style.Secondary, 22);
            maxBtn.GetComponent<RectTransform>().At(0, 1, 116, 48, colX + colW - 116, -260);
            var slider = UI.Slider(card.transform, Art.Orange, 64);
            slider.GetComponent<RectTransform>().At(0, 1, colW, 64, colX, -326);
            slider.wholeNumbers = true; slider.minValue = 0;
            bool suppress = false;
            slider.onValueChanged.AddListener(v => { if (suppress) return; s.slots[idx].count = (int)v; Refresh(); });
            maxBtn.onClick.AddListener(() => { s.slots[idx].count = Mathf.Min(s.Capacity, s.Available(s.slots[idx].unitId, idx)); Sfx.I.Play("ui"); Refresh(); });
            var tierTxt = UI.Txt(card.transform, "", 19, new Color(0.6f, 0.63f, 0.66f), TextAlignmentOptions.Left, true);
            tierTxt.rectTransform.At(0, 1, colW, 26, colX, -392); tierTxt.textWrappingMode = TextWrappingModes.NoWrap;

            _refreshers.Add(() =>
            {
                var sl = s.slots[idx];
                bool hasHero = sl.heroId != null;
                heroPic.sprite = hasHero ? Art.HeroPortrait(sl.heroId) : null;
                heroPic.color = hasHero ? Color.white : new Color(1, 1, 1, 0);
                heroEmpty.gameObject.SetActive(!hasHero);
                heroName.text = hasHero ? Db.Heroes[sl.heroId].Name : "No hero";
                heroName.color = hasHero ? Color.white : new Color(1, 1, 1, 0.4f);
                var u = Db.Units[sl.unitId];
                heroSub.text = hasHero ? $"LV {s.HeroLevel(sl.heroId)} · {Db.Heroes[sl.heroId].UltName.ToUpperInvariant()}" : "TAP TO ASSIGN";
                if (hasHero)
                {
                    var hDef = Db.Heroes[sl.heroId];
                    bool aff = hDef.Affinity.HasValue && hDef.Affinity.Value == u.Class;
                    heroPassive.text = MarchModifiers.DescribePassive(hDef, u.Class);
                    heroPassive.color = aff ? UI.Good : Art.TextDim;
                }
                else { heroPassive.text = ""; }
                heroBorder.color = hasHero ? new Color(1f, 0.56f, 0.16f, 0.5f) : UI.Hairline;
                foreach (var kv in types)
                {
                    bool on = kv.Key == sl.unitId;
                    kv.Value.bg.color = on ? UI.Selected : UI.Chip;
                    kv.Value.border.color = on ? Art.Orange : UI.Hairline;
                    kv.Value.check.gameObject.SetActive(on);
                }
                int max = Mathf.Min(s.Capacity, s.Available(sl.unitId, idx));
                sl.count = Mathf.Min(sl.count, max);
                suppress = true; slider.maxValue = Mathf.Max(1, max); slider.value = sl.count; slider.interactable = max > 0; suppress = false;
                countTxt.text = $"{sl.count:N0} <size=70%><color=#8a9096>/ {max:N0}</color></size>";
                tierTxt.text = $"TIER {s.tier} {u.Name.ToUpperInvariant()}  ·  CAPACITY {s.Capacity:N0}";
                var strong = _level.Enemy.Where(e => Counter.Beats(u.Class, Db.Units[e.UnitId].Class)).Select(e => Db.Units[e.UnitId].Name).Distinct().ToList();
                var weak = _level.Enemy.Where(e => Counter.Beats(Db.Units[e.UnitId].Class, u.Class)).Select(e => Db.Units[e.UnitId].Name).Distinct().ToList();
                Color mc; string mt;
                if (strong.Count > 0 && weak.Count == 0) { mc = UI.Good; mt = $"STRONG VS {string.Join(", ", strong).ToUpperInvariant()}"; }
                else if (weak.Count > 0 && strong.Count == 0) { mc = UI.Bad; mt = $"WEAK VS {string.Join(", ", weak).ToUpperInvariant()}"; }
                else if (weak.Count > 0) { mc = new Color(1f, 0.7f, 0.44f); mt = $"+{strong[0].ToUpperInvariant()}  -{weak[0].ToUpperInvariant()}"; }
                else { mc = new Color(0.6f, 0.63f, 0.66f); mt = "NEUTRAL MATCHUP"; }
                matchup.text = mt; matchup.color = mc;
                matchBg.color = new Color(mc.r, mc.g, mc.b, 0.16f);
                matchBorder.color = new Color(mc.r, mc.g, mc.b, 0.55f);
                matchBg.rectTransform.sizeDelta = new Vector2(Mathf.Min(560, matchup.GetPreferredValues(mt).x + 36), 36);
            });
        }
    }

    // ============================ REPORT ============================
    public class ReportScreen : MonoBehaviour
    {
        public void Init(BattleResult r, LevelDef level, List<string> notes)
        {
            var root = GameBoot.I.UiRoot;
            bool won = r.Winner == Side.Player;
            bool advance = won && !r.Endless && r.NextZone > 0;
            Color accent = won ? Art.Orange : Art.Red;
            UI.Background(GameBoot.I.UiFull, Art.Get("keyart"), new Color(0.54f, 0.54f, 0.58f));
            UI.BottomShade(GameBoot.I.UiFull, 2100, 0.85f);
            string duration = $"{r.Rounds / 60}:{r.Rounds % 60:00}";
            string zone = r.Endless ? "ENDLESS HORDE" : $"ZONE {level.Level}   /   {level.Name.ToUpperInvariant()}";
            UI.Txt(root, zone + "    ·    " + duration, 33, Color.white, TextAlignmentOptions.Center, true)
                .rectTransform.HStretch(1, 52, -26);
            var title = UI.Title(root, r.Endless ? "Survived" : won ? "Victory" : "Defeat", 112, accent);
            title.fontStyle = FontStyles.Bold | FontStyles.Italic;
            title.rectTransform.HStretch(1, 140, -72);
            if (r.Stars > 0) UI.Rating(root, r.Stars, 80).At(0.5f, 1, 300, 86, 0, -210);
            float header = r.Stars > 0 ? 322 : 238;

            var scrollRt = UI.Rect(root, "reportScroll").Fill(0, advance ? 262 : 198, 0, header);
            var scroll = scrollRt.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.decelerationRate = 0.12f;
            scrollRt.gameObject.AddComponent<RectMask2D>();
            scrollRt.gameObject.AddComponent<Image>().color = Color.clear;
            var content = UI.Rect(scrollRt, "content");
            content.anchorMin = new Vector2(0, 1);
            content.anchorMax = new Vector2(1, 1);
            content.pivot = new Vector2(0.5f, 1);
            scroll.content = content;

            var rewards = UI.Panel(content, Art.Panel, out var border);
            rewards.rectTransform.HStretch(1, 174, 0, 24);
            border.color = new Color(accent.r, accent.g, accent.b, 0.65f);
            Reward(rewards.transform, "SCRAP", r.Scrap, -332, Art.Orange);
            Reward(rewards.transform, "TROOPS / TYPE", r.TroopsPerType, 0, Art.Teal);
            Reward(rewards.transform, "HERO XP", r.HeroXp, 332, Color.white);
            foreach (int x in new[] { -166, 166 })
                UI.Img(rewards.transform, Art.White, new Color(1, 1, 1, 0.19f)).rectTransform.At(0.5f, 0.5f, 2, 98, x);

            float y = 192;
            void Paragraph(string text, Color color, float size = 32)
            {
                if (string.IsNullOrWhiteSpace(text)) return;
                var label = UI.Txt(content, text, size, color, TextAlignmentOptions.Center, true);
                float h = Mathf.Ceil(label.GetPreferredValues(text, 956, Mathf.Infinity).y) + 18;
                label.rectTransform.HStretch(1, h, -y, 60);
                y += h;
            }

            if (notes.Count > 0) Paragraph(notes[0], Color.white, 31);
            if (notes.Count > 1) Paragraph(string.Join("\n", notes.Skip(1)), Art.Teal);
            y += 14;
            var players = r.Squads.Where(s => s.Side == Side.Player).ToList();
            var mvp = level.IsBoss && won && !r.Endless ? r.Mvp : null;
            float damage = players.Sum(s => s.DamageDealt);
            foreach (var s in players)
            {
                bool best = mvp == s && damage > 0;
                var line = UI.Panel(content, Art.Panel, out var trim);
                line.rectTransform.HStretch(1, 232, -y, 24);
                if (best) trim.color = Art.Orange;
                var card = line.transform;
                var pic = UI.Pic(card, s.HeroId != null ? Art.HeroPortrait(s.HeroId) : Art.Get(Art.UnitSprite(s.UnitId)), "pic");
                pic.rectTransform.At(0, 0.5f, 192, 192, 20, 0);
                pic.preserveAspect = s.HeroId == null;
                string who = s.HeroId != null ? Db.Heroes[s.HeroId].Name : "No hero";
                UI.Txt(card, who, 37, Color.white, TextAlignmentOptions.Left, true).rectTransform.At(0, 1, 552, 54, 236, -16);
                UI.Txt(card, $"T{s.Tier}   /   {Db.Units[s.UnitId].Name.ToUpperInvariant()}", 25, Art.TextDim, TextAlignmentOptions.Left, true)
                    .rectTransform.At(0, 1, 465, 38, 236, -69);
                if (level.IsBoss && damage > 0)
                {
                    string share = (best ? "MVP   " : "") + $"{Mathf.RoundToInt(s.DamageDealt * 100f / damage)}% DMG";
                    UI.Txt(card, share, 27, best ? Art.Orange : Art.TextDim, TextAlignmentOptions.Right, true)
                        .rectTransform.At(1, 1, 275, 48, -26, -24);
                }
                Stat(card, "SURVIVED", s.Survivors, Art.Teal, 236);
                Stat(card, "TREATED", s.Wounded, Color.white, 500);
                Stat(card, "LOST", s.Dead, s.Dead > 0 ? Art.Red : Art.TextDim, 762);
                y += 248;
            }
            if (players.Any(s => s.Wounded > 0)) Paragraph("Treated troops have rejoined your reserves.", Art.TextDim, 29);
            var horde = r.Squads.Where(s => s.Side == Side.Enemy && !Db.Units[s.UnitId].IsBoss && s.Dead > 0)
                .OrderByDescending(s => s.Dead).Select(s => $"{Db.Units[s.UnitId].Name}  {s.Dead:N0}").ToList();
            if (r.AlphasSlain > 0) horde.Add($"Alpha  {r.AlphasSlain}");
            if (horde.Count > 0)
            {
                y += 20;
                Paragraph("HORDE KILLS", Art.Orange, 27);
                Paragraph(string.Join("    /    ", horde), Color.white, 30);
            }
            if (!r.Endless)
            {
                ShowSector(content, y + 24, r);
                y += 314;
            }
            content.sizeDelta = new Vector2(0, y + 28);

            if (advance)
            {
                var next = Campaign.Get(r.NextZone);
                UI.Txt(root, $"UP NEXT    /    {(next.IsBoss ? "BOSS   " : "")}{next.Name.ToUpperInvariant()}", 31, Color.white, TextAlignmentOptions.Center, true)
                    .rectTransform.HStretch(0, 64, 183);
            }
            var map = UI.Btn(root, "Map", () => { Sfx.I.Play("ui"); GameBoot.I.ShowMap(); }, UI.Style.Secondary, 36);
            map.GetComponent<RectTransform>().At(0, 0, 230, 140, 24, 32);
            var retry = UI.Btn(root, won ? "Replay" : "Retry", () =>
            {
                Sfx.I.Play("ui");
                Art.RerollStageMap();
                if (r.Endless) GameBoot.I.ShowEndlessFormation();
                else GameBoot.I.ShowFormation(level.Level);
            }, advance ? UI.Style.Secondary : UI.Style.Primary, 38);
            retry.GetComponent<RectTransform>().At(1, 0, advance ? 294 : 774, 140, advance ? -496 : -24, 32);
            if (advance)
            {
                var deploy = UI.Btn(root, $"Zone {r.NextZone}  >", () =>
                {
                    Sfx.I.Play("ui");
                    Art.RerollStageMap();
                    GameBoot.I.ShowFormation(r.NextZone);
                }, UI.Style.Primary, 42);
                deploy.name = "nextZone";
                deploy.GetComponent<RectTransform>().At(1, 0, 452, 140, -24, 32);
            }
        }

        static void ShowSector(RectTransform parent, float offset, BattleResult r)
        {
            var state = SaveData.Current;
            int goal = Mathf.Min(Campaign.LevelCount, (state.cleared / 5 + 1) * 5);
            var boss = Campaign.Get(goal);
            bool finished = state.cleared >= Campaign.LevelCount;
            bool onBoss = state.cleared == goal - 1;
            string bossId = boss.Enemy.First(s => Db.Units[s.UnitId].IsBoss).UnitId;
            string unlock = boss.UnlockHeroId;
            bool recruit = unlock != null && !state.Has(unlock);
            var panel = UI.Panel(parent, new Color(0.04f, 0.075f, 0.09f, 0.96f), true);
            panel.rectTransform.HStretch(1, 290, -offset, 24);
            var card = panel.transform;
            var glow = UI.Img(card, Art.Glow, new Color(0.9f, 0.23f, 0.08f, 0.45f));
            glow.rectTransform.At(1, 0.5f, 326, 286, 0);
            var sprite = Art.BossSprite(bossId, out var tint);
            var image = UI.Pic(card, sprite, "sectorBoss");
            image.color = tint;
            image.rectTransform.At(1, 0.5f, 270, 272, -10);
            var heading = finished ? "ALL 40 ZONES SECURED" : $"SECTOR {goal / 5}    /    {Campaign.SectorNames[goal / 5 - 1].ToUpperInvariant()}";
            UI.Txt(card, heading, 26, Art.Teal, TextAlignmentOptions.Left, true).rectTransform.At(0, 1, 722, 40, 36, -18);
            UI.Txt(card, $"Zone {goal}    {Db.Units[bossId].Name}", 43, Color.white, TextAlignmentOptions.Left, true)
                .rectTransform.At(0, 1, 736, 62, 34, -54);
            string hint = finished ? "Try Endless Horde from the map."
                : onBoss && r.Winner != Side.Player ? "Drag the marked squads out of danger."
                : recruit ? $"Defeat this boss to recruit {Db.Heroes[unlock].Name}."
                : $"Clear Zone {goal} for +{boss.RewardHeroXp:N0} hero XP.";
            UI.Txt(card, hint, 30, Color.white, TextAlignmentOptions.Left).rectTransform.At(0, 1, 716, 74, 36, -110);
            for (int i = 0; i < 5; i++)
            {
                int zone = goal - 4 + i;
                bool done = zone <= state.cleared;
                bool current = zone == state.cleared + 1;
                Color color = done ? Art.Teal : current ? Art.Orange : new Color(0.29f, 0.32f, 0.36f);
                float x = 36 + i * 148;
                if (i > 0) UI.Img(card, Art.White, done ? Art.Teal : new Color(0.22f, 0.26f, 0.28f))
                    .rectTransform.At(0, 0, 76, 6, x - 76, 57);
                var node = UI.Img(card, Art.Circle, color);
                node.rectTransform.At(0, 0, 72, 72, x, 24);
                UI.Txt(node.transform, zone.ToString(), 32, done || current ? Color.black : Color.white, TextAlignmentOptions.Center, true)
                    .rectTransform.Fill();
            }
        }

        static void Reward(Transform parent, string label, int value, float x, Color color)
        {
            UI.Txt(parent, $"+{value:N0}", 60, color, TextAlignmentOptions.Center, true)
                .rectTransform.At(0.5f, 1, 320, 82, x, -18);
            UI.Txt(parent, label, 26, Art.TextDim, TextAlignmentOptions.Center, true)
                .rectTransform.At(0.5f, 0, 320, 40, x, 26);
        }

        static void Stat(Transform parent, string label, int value, Color color, float x)
        {
            UI.Txt(parent, $"{value:N0}", 41, color, TextAlignmentOptions.Left, true).rectTransform.At(0, 0, 226, 54, x, 52);
            UI.Txt(parent, label, 23, Art.TextDim, TextAlignmentOptions.Left, true).rectTransform.At(0, 0, 226, 32, x, 22);
        }
    }
}
