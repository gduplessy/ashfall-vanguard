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
            var mission = UI.Txt(root, complete ? "CAMPAIGN COMPLETE" : $"ZONE {next:00}    /    {sector}", 32,
                new Color(1f, 0.74f, 0.45f), TextAlignmentOptions.Center, true);
            mission.characterSpacing = 5;
            // Outline keeps the orange kicker readable over the bright key art at phone scale.
            mission.outlineWidth = 0.22f; mission.outlineColor = new Color32(0, 0, 0, 230);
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
            var credit = UI.Txt(root, $"from <b>punchDev Studios</b>     /     {s.cleared} of {Campaign.LevelCount} zones cleared", 26, new Color(0.78f, 0.8f, 0.83f));
            credit.rectTransform.HStretch(0, 42, 24);
            credit.outlineWidth = 0.2f; credit.outlineColor = new Color32(0, 0, 0, 200);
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
            // Full-bleed: the map scrolls under the translucent top bar and bottom dock; content is padded so no node hides under them.
            var scrollRt = UI.Rect(root, "scroll").Fill(0, 0, 0, 0);
            var scroll = scrollRt.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false; scroll.movementType = ScrollRect.MovementType.Elastic; scroll.decelerationRate = 0.12f;
            scrollRt.gameObject.AddComponent<RectMask2D>();
            scrollRt.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0.001f);
            var content = UI.Rect(scrollRt, "content");
            const float baseY = 520f;
            float step = 300, height = Campaign.LevelCount * step + 760;
            content.anchorMin = new Vector2(0, 0); content.anchorMax = new Vector2(1, 0); content.pivot = new Vector2(0.5f, 0);
            content.sizeDelta = new Vector2(0, height);
            scroll.content = content;

            Vector2 Pos(int lvl) => new Vector2(Mathf.Sin(lvl * 1.1f) * 300, baseY + (lvl - 1) * step);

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

            // Sector bands: 8 planned regions across 40 zones, each capped by a boss.
            var sectors = Campaign.SectorNames;
            var sectorY = new float[sectors.Length];
            for (int k = 0; k < sectors.Length; k++)
            {
                float y = k == 0 ? baseY - 250 : (Pos(k * 5).y + Pos(k * 5 + 1).y) / 2;
                sectorY[k] = y;
                var band = UI.Img(content, Art.Gradient, new Color(0, 0, 0, 0.55f), "band"); band.type = Image.Type.Simple;
                band.rectTransform.anchorMin = new Vector2(0, 0); band.rectTransform.anchorMax = new Vector2(1, 0);
                band.rectTransform.sizeDelta = new Vector2(0, 110); band.rectTransform.anchoredPosition = new Vector2(0, y);
                var line = UI.Img(content, Art.White, new Color(1f, 0.56f, 0.16f, 0.45f), "line"); line.type = Image.Type.Simple;
                line.rectTransform.anchorMin = new Vector2(0, 0); line.rectTransform.anchorMax = new Vector2(1, 0);
                line.rectTransform.sizeDelta = new Vector2(-80, 3); line.rectTransform.anchoredPosition = new Vector2(0, y);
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
            // Route is a thin march trail drawn ON the city (scale-matched to the art's own streets), not a flat road pasted over it:
            // soft dark trench, solid lit line where you've marched, evenly spaced waypoint dots for the road ahead.
            for (int i = 0; i + 1 < path.Count; i++) Piece(path[i].p, path[i + 1].p, 30, new Color(0f, 0f, 0f, 0.5f), 1, "trench");
            for (int i = 0; i + 1 < path.Count; i++)
                if (path[i].seg <= s.cleared) Piece(path[i].p, path[i + 1].p, 16, new Color(1f, 0.56f, 0.16f, 0.28f), 1, "trailGlow");
            const float dotGap = 34f;
            float carry = 0f;
            var aheadDot = new Color(0.92f, 0.9f, 0.86f, 0.62f);
            for (int i = 0; i + 1 < path.Count; i++)
            {
                Vector2 a = path[i].p, b = path[i + 1].p;
                float len = (b - a).magnitude;
                if (path[i].seg <= s.cleared) { Piece(a, b, 9, Art.Orange, 1, "trail"); carry = 0f; continue; }
                float d = carry;
                while (d < len)
                {
                    var dot = UI.Img(content, Art.Dot, aheadDot, "wp"); dot.type = Image.Type.Simple;
                    var dr = dot.rectTransform; dr.anchorMin = dr.anchorMax = new Vector2(0.5f, 0); dr.pivot = new Vector2(0.5f, 0.5f);
                    dr.sizeDelta = new Vector2(17, 17); dr.anchoredPosition = Vector2.Lerp(a, b, d / Mathf.Max(0.001f, len));
                    d += dotGap;
                }
                carry = d - len;
            }

            // Sector headers sit ABOVE the road so the route never cuts through their names. Each one is a compact stacked
            // tag ("SECTOR n" over the region name) placed in the clear lane BESIDE the boss pin that caps the previous sector,
            // so the boss marker (pin, BOSS ribbon, number medallion) never overlaps the heading.
            for (int k = 0; k < sectors.Length; k++)
            {
                float hx = 0f;
                if (k > 0)
                {
                    float bx = Pos(k * 5).x;
                    // Boss footprint: plate half-width 86 + number medallion poking 30 px out on the left; plus breathing room.
                    float exL = bx - 122f - 30f, exR = bx + 92f + 30f;
                    float lo = -515f, hi = 515f;
                    if (hi - exR >= exL - lo) lo = exR; else hi = exL;
                    hx = (lo + hi) * 0.5f;
                }
                var sTag = UI.Img(content, Art.Rounded, new Color(0.04f, 0.035f, 0.03f, 0.94f), "sectorTag");
                var tagNum = UI.Txt(sTag.transform, $"SECTOR {k + 1}", 24, new Color(1f, 0.6f, 0.29f), TextAlignmentOptions.Center, true, "num");
                tagNum.characterSpacing = 8; tagNum.textWrappingMode = TextWrappingModes.NoWrap;
                var tagName = UI.Txt(sTag.transform, sectors[k].ToUpperInvariant(), 34, Color.white, TextAlignmentOptions.Center, true, "name");
                tagName.characterSpacing = 2; tagName.textWrappingMode = TextWrappingModes.NoWrap;
                tagName.outlineWidth = 0.15f; tagName.outlineColor = new Color32(0, 0, 0, 220);
                float tw = Mathf.Max(tagNum.GetPreferredValues(tagNum.text).x, tagName.GetPreferredValues(tagName.text).x) + 56f;
                hx = Mathf.Clamp(hx, -530f + tw * 0.5f, 530f - tw * 0.5f);
                var tr = sTag.rectTransform; tr.anchorMin = tr.anchorMax = new Vector2(0.5f, 0); tr.pivot = new Vector2(0.5f, 0.5f);
                tr.sizeDelta = new Vector2(tw, 96); tr.anchoredPosition = new Vector2(hx, sectorY[k]);
                var tb = UI.Img(sTag.transform, Art.RoundedBorder, new Color(1f, 0.56f, 0.16f, 0.65f), "border"); tb.rectTransform.Fill();
                var tbar = UI.Img(sTag.transform, Art.White, new Color(1f, 0.56f, 0.16f, 0.5f), "rule"); tbar.type = Image.Type.Simple;
                tbar.rectTransform.At(0.5f, 1f, tw * 0.42f, 2, 0, -42);
                tagNum.rectTransform.At(0.5f, 1f, tw, 30, 0, -10);
                tagName.rectTransform.At(0.5f, 0f, tw, 44, 0, 8);
            }

            for (int l = 1; l <= Campaign.LevelCount; l++) Node(content, l, Pos(l));
            // Position the next battle using the actual safe viewport, including on short phones.
            int nextLvl = Mathf.Min(s.cleared + 1, Campaign.LevelCount);
            float viewport = scrollRt.rect.height;
            float focus = Pos(nextLvl).y;
            scroll.verticalNormalizedPosition = Mathf.Clamp01((focus - viewport * 0.42f) / Mathf.Max(1, height - viewport));

            // ---- Top bar: back, title, current sector, troop tier ----
            var bar = UI.Panel(root, new Color(0.04f, 0.045f, 0.05f, 0.96f), out var barBorder); bar.rectTransform.HStretch(1, 150, -16, 20);
            barBorder.color = new Color(1, 1, 1, 0.14f);
            var back = UI.Btn(bar.transform, "<", () => { Sfx.I.Play("ui"); GameBoot.I.ShowMenu(); }, UI.Style.Ghost, 56);
            back.GetComponent<RectTransform>().At(0, 0.5f, 122, 122, 14, 0);
            UI.Title(bar.transform, "Horde Map", 50, Color.white, TextAlignmentOptions.Left).rectTransform.At(0, 1, 460, 62, 156, -16);
            string curSector = sectors[Mathf.Clamp((nextLvl - 1) / 5, 0, sectors.Length - 1)];
            UI.Label(bar.transform, $"Sector {Mathf.Clamp((nextLvl - 1) / 5, 0, sectors.Length - 1) + 1}  ·  {curSector}", Art.Orange, 26).rectTransform.At(0, 0, 520, 34, 158, 22);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            var dev = UI.Btn(bar.transform, s.devUnlock ? "All: ON" : "All: OFF", () =>
            {
                s.devUnlock = !s.devUnlock; s.Save(); Sfx.I.Play("ui"); GameBoot.I.ShowMap();
            }, s.devUnlock ? UI.Style.Primary : UI.Style.Ghost, 22);
            dev.GetComponent<RectTransform>().At(1, 1, 170, 56, -18, -12);
            const float tierY = 14f; const float tierAy = 0f;
#else
            const float tierY = 0f; const float tierAy = 0.5f;
#endif
            var tierPill = UI.Pill(bar.transform, new Color(1f, 0.78f, 0.5f), out var tierBg, 28);
            tierPill.text = $"TIER {s.tier}";
            tierBg.rectTransform.At(1, tierAy, 170, 64, -18, tierY);
            FrontendEntry.Play(bar, 0f, 60f, 0.36f);

            // ---- Resource strip: troop reserves + scrap, icon + big number ----
            var strip = UI.Panel(root, new Color(0.03f, 0.035f, 0.04f, 0.95f), out var stripBorder); strip.rectTransform.HStretch(1, 104, -176, 20);
            stripBorder.color = new Color(1, 1, 1, 0.08f);
            float cellW = (1040f - 24f) / 4f;
            for (int i = 0; i < 4; i++)
            {
                bool isScrap = i == 3;
                string unit = isScrap ? null : Db.PlayerUnits[i];
                Sprite ico = isScrap ? Art.Get("crate_supply", true) : Art.Get(Art.UnitSprite(unit), true);
                string lbl = isScrap ? "SCRAP" : Db.Units[unit].Name.ToUpperInvariant();
                int val = isScrap ? s.scrap : s.Troops(unit);
                Color lc = isScrap ? new Color(1f, 0.69f, 0.44f) : Art.ClassColor(Db.Units[unit].Class);
                var cell = UI.Rect(strip.transform, "cell").At(0, 0.5f, cellW, 96, 12 + i * cellW, 0);
                if (i > 0) { var sep = UI.Img(cell, Art.White, new Color(1, 1, 1, 0.08f), "sep"); sep.type = Image.Type.Simple; sep.rectTransform.At(0, 0.5f, 2, 64, 0, 0); }
                if (ico != null) UI.Pic(cell, ico, "ico").rectTransform.At(0, 0.5f, 76, 84, 10, 0);
                var cl = UI.Txt(cell, lbl, 22, lc, TextAlignmentOptions.Left, true, "lbl");
                cl.rectTransform.At(0, 1, cellW - 98, 28, 92, -10);
                cl.textWrappingMode = TextWrappingModes.NoWrap; cl.enableAutoSizing = true; cl.fontSizeMin = 16; cl.fontSizeMax = 22; cl.characterSpacing = 2;
                var cv = UI.Txt(cell, UI.Num(val), 40, Color.white, TextAlignmentOptions.Left, true, "val");
                cv.rectTransform.At(0, 0, cellW - 98, 50, 92, 8); cv.textWrappingMode = TextWrappingModes.NoWrap;
            }
            FrontendEntry.Play(strip, 0.08f, 50f, 0.36f);

            // ---- Bottom dock (thumb zone): Armory | BATTLE next zone | Endless ----
            var dock = UI.Panel(root, new Color(0.04f, 0.045f, 0.05f, 0.92f), out var dockBorder); dock.rectTransform.HStretch(0, 214, 16, 20);
            dockBorder.color = new Color(1, 1, 1, 0.14f);

            var armoryBtn = UI.Btn(dock.transform, "", () => { Sfx.I.Play("ui"); ShowArmory(); }, UI.Style.Secondary);
            armoryBtn.GetComponent<RectTransform>().At(0, 0.5f, 232, 174, 18, 0);
            UI.Txt(armoryBtn.transform, "ARMORY", 34, Color.white, TextAlignmentOptions.Center, true).rectTransform.At(0.5f, 1, 220, 44, 0, -34);
            UI.Txt(armoryBtn.transform, $"<color=#8a9096>SCRAP</color> {UI.Num(s.scrap)}", 28, new Color(1f, 0.69f, 0.44f), TextAlignmentOptions.Center, true).rectTransform.At(0.5f, 0, 220, 38, 0, 34);

            var def = Campaign.Get(nextLvl);
            var battle = UI.Btn(dock.transform, "", () => { Sfx.I.Play("ui"); ShowSheet(def); }, UI.Style.Primary);
            battle.GetComponent<RectTransform>().At(0.5f, 0.5f, 508, 174, 0, 0);
            var ink = new Color(0.08f, 0.05f, 0.02f);
            var bt = UI.Txt(battle.transform, s.cleared >= Campaign.LevelCount ? "REPLAY" : "BATTLE", 58, ink, TextAlignmentOptions.Center, true);
            bt.characterSpacing = 6; bt.rectTransform.At(0.5f, 1, 480, 70, 0, -22);
            var bs = UI.Txt(battle.transform, $"ZONE {def.Level}  ·  {def.Name.ToUpperInvariant()}", 28, new Color(0.24f, 0.11f, 0.02f), TextAlignmentOptions.Center, true);
            bs.rectTransform.At(0.5f, 0, 470, 38, 0, 30);
            bs.textWrappingMode = TextWrappingModes.NoWrap; bs.enableAutoSizing = true; bs.fontSizeMin = 20; bs.fontSizeMax = 28;
            var bGlow = UI.Img(battle.transform, Art.RoundedBorder, Art.Orange, "glow"); bGlow.rectTransform.Fill(-8, -8, -8, -8);
            bGlow.gameObject.AddComponent<Pulse>().Amount = 0.03f;

            var endless = UI.Btn(dock.transform, "", () => { Sfx.I.Play("ui"); GameBoot.I.ShowEndlessFormation(); }, UI.Style.Danger);
            endless.GetComponent<RectTransform>().At(1, 0.5f, 232, 174, -18, 0);
            UI.Txt(endless.transform, "ENDLESS", 34, Color.white, TextAlignmentOptions.Center, true).rectTransform.At(0.5f, 1, 220, 44, 0, -34);
            UI.Txt(endless.transform, s.bestEndlessSeconds > 0 ? $"BEST {s.bestEndlessSeconds}s" : "SURVIVAL", 28, new Color(1f, 0.86f, 0.82f), TextAlignmentOptions.Center, true).rectTransform.At(0.5f, 0, 220, 38, 0, 34);
            FrontendEntry.Play(dock, 0.12f, -70f, 0.4f);
        }

        void Node(RectTransform content, int lvl, Vector2 pos)
        {
            var s = SaveData.Current;
            var def = Campaign.Get(lvl);
            bool cleared = lvl <= s.cleared, current = lvl == s.cleared + 1, locked = !s.IsDevUnlocked && lvl > s.cleared + 1;
            bool boss = def.IsBoss;
            // A stage is a weathered riveted steel shield-pin planted in the city: flattened ground ring (matches the art's
            // oblique camera) + stem + procedural metal plate with a grimy painted recess carrying a big stencil numeral.
            float bw = boss ? 172 : current ? 150 : 128;
            float bh = bw * FrontendArt.MarkerAspect;
            float lift = boss ? 18 : 34;
            Color frameCol = boss && !cleared ? (locked ? new Color(0.55f, 0.2f, 0.18f) : Art.Red)
                : cleared ? Art.Teal : current ? new Color(1f, 0.86f, 0.6f) : locked ? new Color(0.42f, 0.44f, 0.48f) : Art.Orange;
            // Metal tint (the plate) and paint tint (the recess) per state.
            Color metalCol = boss ? (locked ? new Color(0.62f, 0.42f, 0.4f) : new Color(0.9f, 0.5f, 0.42f))
                : current ? new Color(1f, 0.83f, 0.58f) : cleared ? new Color(0.66f, 0.86f, 0.84f)
                : locked ? new Color(0.6f, 0.62f, 0.66f) : new Color(0.92f, 0.66f, 0.46f);
            Color paintCol = boss ? new Color(0.3f, 0.06f, 0.05f)
                : current ? new Color(1f, 0.5f, 0.1f) : cleared ? new Color(0.09f, 0.36f, 0.37f)
                : locked ? new Color(0.17f, 0.18f, 0.2f) : new Color(0.42f, 0.2f, 0.07f);
            Color numCol = locked ? new Color(0.78f, 0.8f, 0.83f) : current ? new Color(1f, 0.98f, 0.94f) : Color.white;

            // Layout relative to the ground point (pos): name plate below, pin above.
            float nmGround = -bw * 0.21f - 28f;
            float tipY = lift, badgeY = lift + bh * 0.5f;
            float hitBottom = nmGround - 30f, hitTop = badgeY + bh * 0.5f + 8f;
            float hc = (hitBottom + hitTop) * 0.5f;
            float gy = -hc, by = badgeY - hc;

            var hit = UI.Img(content, Art.White, new Color(0, 0, 0, 0), $"node{lvl}"); hit.type = Image.Type.Simple;
            var rt = hit.rectTransform; rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0); rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(Mathf.Max(bw, 150) + 20, hitTop - hitBottom); rt.anchoredPosition = pos + new Vector2(0, hc);

            if (current)
            {
                var g = UI.Img(hit.transform, Art.Glow, Art.Orange, "glow"); g.type = Image.Type.Simple;
                g.rectTransform.At(0.5f, 0.5f, bw * 2.1f, bw * 0.95f, 0, gy); g.gameObject.AddComponent<Pulse>();
                var halo = UI.Img(hit.transform, Art.Glow, new Color(1f, 0.6f, 0.2f, 0.55f), "halo"); halo.type = Image.Type.Simple;
                halo.rectTransform.At(0.5f, 0.5f, bw * 1.9f, bh * 1.6f, 0, by);
            }
            var gShadow = UI.Img(hit.transform, Art.Shadow, Color.white, "groundShadow"); gShadow.type = Image.Type.Simple;
            gShadow.rectTransform.At(0.5f, 0.5f, bw * 1.4f, bw * 0.52f, 0, gy);
            var gRing = UI.Img(hit.transform, Art.Ring, new Color(frameCol.r, frameCol.g, frameCol.b, locked ? 0.55f : 0.95f), "groundRing"); gRing.type = Image.Type.Simple;
            gRing.rectTransform.At(0.5f, 0.5f, bw * 1.12f, bw * 0.42f, 0, gy);
            var stem = UI.Img(hit.transform, Art.White, new Color(0.08f, 0.07f, 0.06f, 0.95f), "stem"); stem.type = Image.Type.Simple;
            stem.rectTransform.At(0.5f, 0.5f, 10, tipY + 10, 0, gy + (tipY + 10) * 0.5f);
            var stemLit = UI.Img(stem.transform, Art.White, new Color(metalCol.r, metalCol.g, metalCol.b, 0.7f), "lit"); stemLit.type = Image.Type.Simple;
            stemLit.rectTransform.Fill(2, 0, 4, 0);
            // Soft drop shadow so the plate lifts off the busy terrain.
            var dropSh = UI.Img(hit.transform, Art.Shadow, new Color(1, 1, 1, 0.85f), "dropShadow"); dropSh.type = Image.Type.Simple;
            dropSh.rectTransform.At(0.5f, 0.5f, bw * 1.3f, bh * 1.15f, 6, by - 8);

            var frame = UI.Img(hit.transform, FrontendArt.MarkerPlate, metalCol, "badge"); frame.type = Image.Type.Simple;
            frame.rectTransform.At(0.5f, 0.5f, bw, bh, 0, by);
            var fill = UI.Img(frame.transform, FrontendArt.MarkerInset, paintCol, "fill"); fill.type = Image.Type.Simple;
            fill.rectTransform.Fill();
            if (!locked)
            {
                // Painted stripe across the top lip in the state color: reads as a sprayed field marking.
                var stripe = UI.Img(frame.transform, Art.White, new Color(frameCol.r, frameCol.g, frameCol.b, 0.75f), "stripe"); stripe.type = Image.Type.Simple;
                stripe.rectTransform.At(0.5f, 1f, bw * 0.5f, 5, 0, -bh * 0.1f);
            }

            if (boss)
            {
                var bSpr = Art.BossSprite(def.Enemy[0].UnitId, out var bTint);
                var pic = UI.Pic(fill.transform, bSpr, "boss");
                pic.rectTransform.Fill(bw * 0.14f, bh * 0.26f, bw * 0.14f, bh * 0.12f);
                // Locked bosses stay menacing (deep red shade) instead of a washed-out grey "disabled" look.
                pic.color = locked ? new Color(bTint.r * 0.55f, bTint.g * 0.32f, bTint.b * 0.3f, 1f) : bTint;
                var rib = UI.Img(frame.transform, Art.Rounded, Art.Red, "bossRibbon"); rib.rectTransform.At(0.5f, 1, 118, 40, 0, 14);
                var rbd = UI.Img(rib.transform, Art.RoundedBorder, new Color(1, 0.8f, 0.7f, 0.6f), "border"); rbd.rectTransform.Fill();
                var rt2 = UI.Txt(rib.transform, "BOSS", 26, Color.white, TextAlignmentOptions.Center, true); rt2.characterSpacing = 4; rt2.rectTransform.Fill();
                // Stage number on its own high-contrast medallion on the left flank: clear of the BOSS ribbon and the name plate.
                var nb = UI.Img(frame.transform, Art.Circle, frameCol, "numBadge"); nb.type = Image.Type.Simple; nb.rectTransform.At(0, 0.5f, 84, 84, -30, 0);
                var nbf = UI.Img(nb.transform, Art.Circle, new Color(0.07f, 0.05f, 0.05f), "fill"); nbf.type = Image.Type.Simple; nbf.rectTransform.Fill(6, 6, 6, 6);
                var bn = UI.Title(nb.transform, lvl.ToString(), 46, Color.white); bn.characterSpacing = 0; bn.textWrappingMode = TextWrappingModes.NoWrap; bn.rectTransform.Fill();
            }
            else
            {
                // Big stencil numeral centered in the shield's upper body (the pin point carries no weight visually).
                var n = UI.Title(frame.transform, lvl.ToString(), current ? 86 : 76, numCol);
                n.characterSpacing = 0; n.textWrappingMode = TextWrappingModes.NoWrap; n.rectTransform.Fill(0, bh * 0.2f, 0, bh * 0.06f);
                n.outlineWidth = 0.24f; n.outlineColor = new Color32(10, 6, 3, 235);
            }

            string starStr = null;
            if (cleared)
            {
                int stars = s.GetRecord(lvl)?.stars ?? 0;
                if (stars > 0)
                {
                    // The mobile TMP atlas lacks star glyphs. Reuse the report's sprite rating.
                    var plate = UI.Img(frame.transform, Art.Rounded, new Color(0.03f, 0.03f, 0.04f, 0.9f), "ratingPlate");
                    plate.rectTransform.At(0.5f, boss ? 0f : 1f, 128, 44, 0, boss ? 31 : 24);
                    UI.Rating(plate.transform, stars, 32).Fill();
                }
                else
                {
                    starStr = "<color=#43dbd6>CLEARED</color>";
                    if (!boss) UI.Plate(frame.transform, starStr, 28, Color.white, 0.5f, 1, 0, 24, out _, 14);
                }
            }
            else if (current && !boss)
            {
                var nx = UI.Plate(frame.transform, "NEXT", 24, Art.Orange, 0.5f, 1, 0, 22, out var nxBg, 16);
                nx.characterSpacing = 4;
                var nxb = UI.Img(nxBg.transform, Art.RoundedBorder, Art.Orange, "border"); nxb.rectTransform.Fill();
            }

            // Zone name on a dark plate just under the ground ring so it reads over the busy terrain at phone size.
            string nmText = boss && starStr != null ? def.Name + "  " + starStr : def.Name;
            float nmY = gy + nmGround;
            var nm = UI.Plate(hit.transform, nmText, 30, locked ? new Color(1, 1, 1, 0.6f) : Color.white, 0.5f, 0.5f, 0, nmY, out var nmBg);
            if (locked) nmBg.color = new Color(0.03f, 0.03f, 0.04f, 0.66f);
            else if (current) { var nb2 = UI.Img(nmBg.transform, Art.RoundedBorder, Art.Orange, "border"); nb2.rectTransform.Fill(); }
            if (!locked) UI.Clickable(hit, () => { Sfx.I.Play("ui"); ShowSheet(def); });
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
            var cls = UI.Txt(c.transform, $"{Art.ClassName(u.Class)} · {(e.Row == Row.Front ? "FRONT" : "BACK")}", 26, Art.ClassColor(u.Class), TextAlignmentOptions.Center, true);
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
            var back = UI.Btn(root, "<", () => { Sfx.I.Play("ui"); GameBoot.I.ShowMap(); }, UI.Style.Ghost, 56);
            back.GetComponent<RectTransform>().At(0, 1, 120, 120, 20, -20);
            var title = UI.Title(root, _endless ? "Endless Horde" : "Prepare March", 56, _endless ? Art.Red : Color.white); title.rectTransform.HStretch(1, 66, -24, 150);
            var sub = UI.Txt(root, _endless ? $"<color=#ff9a4a>ENDLESS  ·</color>  Best {s.bestEndlessSeconds}s / {s.bestEndlessKills} kills" : $"<color=#9aa0a6>ZONE {_level.Level}  ·</color>  {_level.Name}", 34, Color.white, TextAlignmentOptions.Center, true);
            sub.rectTransform.HStretch(1, 44, -92, 150); sub.textWrappingMode = TextWrappingModes.NoWrap; sub.enableAutoSizing = true; sub.fontSizeMin = 24; sub.fontSizeMax = 34;
            FrontendEntry.Play(title, 0f, 40f, 0.35f);
            FrontendEntry.Play(sub, 0.05f, 40f, 0.35f);

            // ---- Hostile intel ----
            UI.Label(root, "Hostile intel", new Color(1f, 0.55f, 0.5f), 28).rectTransform.HStretch(1, 34, -156, 32);
            var enemyRow = UI.Rect(root, "enemy").HStretch(1, 176, -194, 24);
            int n = _level.Enemy.Count;
            for (int i = 0; i < n; i++)
            {
                var e = _level.Enemy[i]; var u = Db.Units[e.UnitId];
                float gap = 16, w = (1032 - gap * (n - 1)) / n, x = -516 + w / 2 + i * (w + gap);
                var c = UI.Panel(enemyRow, new Color(0.16f, 0.05f, 0.04f, 0.94f), out var cBorder); c.rectTransform.At(0.5f, 1, w, 176, x, 0);
                cBorder.color = new Color(1f, 0.35f, 0.3f, 0.45f);
                var epPic = UI.Pic(c.transform, Art.UnitPortrait(e.UnitId, out var eTint), "pic"); epPic.color = eTint; epPic.rectTransform.At(0, 0.5f, 120, 160, 8, 0);
                float tx = 134, tw = w - tx - 10;
                var nm = UI.Txt(c.transform, u.Name.ToUpperInvariant(), 28, Color.white, TextAlignmentOptions.Left, true); nm.rectTransform.At(0, 1, tw, 34, tx, -14); nm.textWrappingMode = TextWrappingModes.NoWrap; nm.enableAutoSizing = true; nm.fontSizeMin = 20; nm.fontSizeMax = 28;
                UI.Txt(c.transform, u.IsBoss ? "BOSS" : UI.Num(e.Count), 50, UI.Bad, TextAlignmentOptions.Left, true).rectTransform.At(0, 1, tw, 58, tx, -50);
                var cls = UI.Txt(c.transform, $"<color=#{ColorUtility.ToHtmlStringRGB(Art.ClassColor(u.Class))}>{Art.ClassName(u.Class)}</color>  <color=#8a9096>{(e.Row == Row.Front ? "FRONT" : "BACK")}</color>", 26, Color.white, TextAlignmentOptions.Left, true);
                cls.rectTransform.At(0, 1, tw, 32, tx, -118); cls.textWrappingMode = TextWrappingModes.NoWrap; cls.enableAutoSizing = true; cls.fontSizeMin = 18; cls.fontSizeMax = 26;
                FrontendEntry.Play(c, 0.08f + i * 0.06f, 40f, 0.35f);
            }
            var hint = UI.Txt(root, "<color=#f3734a>MELEE</color> > <color=#59ccf2>RANGED</color> > <color=#f2cc4d>HEAVY</color> > <color=#f3734a>MELEE</color>   <color=#8a9096>counter +25% dmg</color>", 28, Color.white, TextAlignmentOptions.Center, true);
            hint.rectTransform.HStretch(1, 40, -382, 24); hint.textWrappingMode = TextWrappingModes.NoWrap; hint.enableAutoSizing = true; hint.fontSizeMin = 20; hint.fontSizeMax = 28;

            // ---- Squads (scrollable between header & footer for 16:9 / 18:9 / 20:9) ----
            const float cardStep = 564f;
            var scrollRt = UI.Rect(root, "squadScroll").Fill(0, 246, 0, 432);
            var scroll = scrollRt.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false; scroll.movementType = ScrollRect.MovementType.Elastic; scroll.decelerationRate = 0.12f;
            scrollRt.gameObject.AddComponent<RectMask2D>();
            scrollRt.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0.001f);
            var content = UI.Rect(scrollRt, "content");
            content.anchorMin = new Vector2(0, 1); content.anchorMax = new Vector2(1, 1); content.pivot = new Vector2(0.5f, 1);
            content.sizeDelta = new Vector2(0, 3 * cardStep + 16);
            scroll.content = content;
            for (int i = 0; i < 3; i++) SlotCard(content, i, -8 - i * cardStep);

            // ---- Footer: power comparison + CTA (thumb zone) ----
            var bottom = UI.Panel(root, new Color(0.04f, 0.045f, 0.05f, 0.94f), true); bottom.rectTransform.HStretch(0, 214, 16, 24);
            UI.Label(bottom.transform, "March power", null, 26).rectTransform.At(0, 1, 420, 32, 32, -22);
            _power = UI.Txt(bottom.transform, "", 58, Color.white, TextAlignmentOptions.Left, true); _power.rectTransform.At(0, 1, 560, 68, 32, -54);
            _power.textWrappingMode = TextWrappingModes.NoWrap;
            var rbg = UI.Img(bottom.transform, Art.Rounded, new Color(0, 0, 0, 0.6f), "ratio"); rbg.rectTransform.At(0, 0, 540, 14, 32, 26);
            _ratioFill = UI.Img(rbg.transform, Art.White, UI.Good, "fill"); _ratioFill.type = Image.Type.Filled; _ratioFill.fillMethod = Image.FillMethod.Horizontal; _ratioFill.rectTransform.Fill(2, 2, 2, 2);
            _verdict = UI.Txt(bottom.transform, "", 30, Color.white, TextAlignmentOptions.Left, true); _verdict.rectTransform.At(0, 0, 540, 38, 32, 48);
            _verdict.characterSpacing = 4;
            _march = UI.Btn(bottom.transform, _endless ? "Survive!" : "March!", () =>
            {
                if (s.BuildMarch().Count == 0) return;
                s.Save(); Sfx.I.Play("ui");
                if (_endless) GameBoot.I.ShowEndlessBattle();
                else GameBoot.I.ShowBattle(_level.Level);
            }, _endless ? UI.Style.Danger : UI.Style.Primary, 60);
            _march.GetComponent<RectTransform>().At(1, 0.5f, 400, 164, -24, 0);
            var marchGlow = UI.Img(_march.transform, Art.RoundedBorder, Art.Orange, "glow"); marchGlow.rectTransform.Fill(-8, -8, -8, -8);
            marchGlow.gameObject.AddComponent<Pulse>().Amount = 0.03f;
            FrontendEntry.Play(bottom, 0.15f, -70f, 0.4f);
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
                TextMeshProUGUI Line(string value, int offset, float size, Color color, float minSize = 20)
                {
                    var label = UI.Txt(card.transform, value, size, color, TextAlignmentOptions.Left, true);
                    label.rectTransform.At(0, 1, 272, 44, 184, -offset);
                    label.enableAutoSizing = true; label.fontSizeMin = minSize; label.fontSizeMax = size;
                    label.textWrappingMode = TextWrappingModes.NoWrap;
                    return label;
                }
                // Same legible stack as the slot cards: name, the passive as a big stat line, then ult/level, affinity, action.
                bool aff = hero.Affinity.HasValue && hero.Affinity.Value == unit.Class;
                string passive = MarchModifiers.DescribePassive(hero, unit.Class);
                int cut = passive.IndexOf(" · ");
                Line(hero.Name, 12, 32, Color.white, 22);
                var stat = Line(cut >= 0 ? passive.Substring(0, cut) : passive, 54, 38, aff ? UI.Good : new Color(0.92f, 0.93f, 0.95f), 26);
                stat.outlineWidth = 0.15f; stat.outlineColor = new Color32(0, 0, 0, 220);
                Line($"LV {s.HeroLevel(hero.Id)}  ·  {hero.UltName.ToUpperInvariant()}", 100, 25, new Color(1f, 0.69f, 0.44f));
                Line(aff ? "AFFINITY +50%" : hero.Affinity.HasValue ? $"AFFINITY: {Art.ClassName(hero.Affinity.Value)}" : "", 136, 23, aff ? UI.Good : Art.TextDim, 18);
                string action = owner < 0 ? "Assign" : selected ? "Assigned" :
                    (s.slots[slot].heroId == null ? "Move from " : "Swap with ") + SaveData.SlotNames[owner];
                Line(action.ToUpperInvariant(), 180, 26, Art.Orange);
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
            card.rectTransform.HStretch(1, 548, y, 24);
            FrontendEntry.Play(card, 0.1f + idx * 0.07f, -50f, 0.4f);
            UI.Label(card.transform, SaveData.SlotNames[idx], Art.Orange, 28).rectTransform.At(0, 1, 340, 34, 28, -22);
            var matchup = UI.Pill(card.transform, UI.Good, out var matchBg, out var matchBorder, 24);
            matchBg.rectTransform.At(1, 1, 420, 48, -24, -14);

            // Hero assignment
            var heroFrame = UI.Panel(card.transform, UI.Chip, out var heroBorder);
            heroFrame.name = $"heroSlot{idx}";
            heroFrame.rectTransform.At(0, 1, 256, 462, 24, -64);
            // Portrait on top, then a legible stack: name, ult, and the passive bonus as a big stat line (not squeezed fine print).
            // Taller portrait window (crop-to-fill via mask + envelope fitter) so the hero reads at arm's length without distortion.
            var heroWin = UI.Rect(heroFrame.transform, "heroWindow").At(0.5f, 1, 240, 292, 0, -8);
            heroWin.gameObject.AddComponent<RectMask2D>();
            var heroPic = UI.Pic(heroWin, null, "hero"); heroPic.preserveAspect = false; heroPic.rectTransform.Fill();
            var heroFit = heroPic.gameObject.AddComponent<AspectRatioFitter>(); heroFit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent; heroFit.aspectRatio = 1f;
            var heroEmpty = UI.Txt(heroFrame.transform, "+\n<size=40%>ASSIGN\nHERO</size>", 72, new Color(1, 1, 1, 0.35f), TextAlignmentOptions.Center, true); heroEmpty.rectTransform.At(0.5f, 1, 240, 292, 0, -8);
            var lvBg = UI.Img(heroFrame.transform, Art.Rounded, new Color(0.03f, 0.03f, 0.04f, 0.86f), "lvBadge"); lvBg.rectTransform.At(0, 1, 92, 40, 14, -16);
            var lvBd = UI.Img(lvBg.transform, Art.RoundedBorder, new Color(1f, 0.56f, 0.16f, 0.7f), "border"); lvBd.rectTransform.Fill();
            var heroLv = UI.Txt(lvBg.transform, "", 26, new Color(1f, 0.78f, 0.5f), TextAlignmentOptions.Center, true); heroLv.rectTransform.Fill(); heroLv.textWrappingMode = TextWrappingModes.NoWrap;
            var heroName = UI.Txt(heroFrame.transform, "", 32, Color.white, TextAlignmentOptions.Center, true); heroName.rectTransform.At(0.5f, 1, 244, 38, 0, -304);
            heroName.textWrappingMode = TextWrappingModes.NoWrap; heroName.enableAutoSizing = true; heroName.fontSizeMin = 24; heroName.fontSizeMax = 32;
            var heroSub = UI.Txt(heroFrame.transform, "", 27, new Color(1f, 0.69f, 0.44f), TextAlignmentOptions.Center, true); heroSub.rectTransform.At(0.5f, 1, 244, 34, 0, -342);
            heroSub.textWrappingMode = TextWrappingModes.NoWrap; heroSub.enableAutoSizing = true; heroSub.fontSizeMin = 21; heroSub.fontSizeMax = 27; heroSub.characterSpacing = 1;
            var heroPassive = UI.Txt(heroFrame.transform, "", 36, UI.Good, TextAlignmentOptions.Center, true); heroPassive.rectTransform.At(0.5f, 1, 244, 44, 0, -374);
            heroPassive.textWrappingMode = TextWrappingModes.NoWrap; heroPassive.enableAutoSizing = true; heroPassive.fontSizeMin = 26; heroPassive.fontSizeMax = 36;
            heroPassive.outlineWidth = 0.15f; heroPassive.outlineColor = new Color32(0, 0, 0, 220);
            var heroAff = UI.Txt(heroFrame.transform, "", 23, Art.TextDim, TextAlignmentOptions.Center, true); heroAff.rectTransform.At(0.5f, 1, 244, 30, 0, -420);
            heroAff.textWrappingMode = TextWrappingModes.NoWrap; heroAff.enableAutoSizing = true; heroAff.fontSizeMin = 19; heroAff.fontSizeMax = 23;
            UI.Clickable(heroFrame, () => ShowHeroes(idx));

            // ---- Selected troop showcase: the chosen unit is the hero of the card (big, lit by its class color) ----
            const float colX = 300, colW = 1032 - 300 - 24, showH = 266;
            var show = UI.Panel(card.transform, new Color(0.035f, 0.04f, 0.045f, 0.97f), out var showBorder);
            show.rectTransform.At(0, 1, colW, showH, colX, -64);
            var showGlow = UI.Img(show.transform, Art.Glow, Color.white, "classGlow"); showGlow.type = Image.Type.Simple;
            showGlow.rectTransform.At(0, 0.5f, 330, 290, -10, -4);
            var showSheen = UI.Img(show.transform, Art.Gradient, new Color(1, 1, 1, 0.05f), "sheen"); showSheen.type = Image.Type.Simple;
            showSheen.rectTransform.Fill(4, showH * 0.5f, 4, 4);
            var floorSh = UI.Img(show.transform, Art.Shadow, Color.white, "floor"); floorSh.type = Image.Type.Simple;
            floorSh.rectTransform.At(0, 0, 240, 56, 18, 4);
            var floorRing = UI.Img(show.transform, Art.Ring, Color.white, "floorRing"); floorRing.type = Image.Type.Simple;
            floorRing.rectTransform.At(0, 0, 220, 50, 28, 8);
            var troopPic = UI.Pic(show.transform, null, "troop");
            var tpr = troopPic.rectTransform; tpr.anchorMin = tpr.anchorMax = Vector2.zero; tpr.pivot = new Vector2(0.5f, 0f);
            tpr.sizeDelta = new Vector2(256, 258); tpr.anchoredPosition = new Vector2(138, 10);

            const float infoX = 272, infoW = colW - infoX - 16;
            var troopName = UI.Txt(show.transform, "", 46, Color.white, TextAlignmentOptions.Left, true, "troopName");
            troopName.rectTransform.At(0, 1, infoW, 54, infoX, -14);
            troopName.textWrappingMode = TextWrappingModes.NoWrap; troopName.enableAutoSizing = true; troopName.fontSizeMin = 30; troopName.fontSizeMax = 46;
            troopName.characterSpacing = 3; troopName.outlineWidth = 0.15f; troopName.outlineColor = new Color32(0, 0, 0, 220);
            var classTxt = UI.Txt(show.transform, "", 24, new Color(0.62f, 0.65f, 0.68f), TextAlignmentOptions.Left, true, "troopClass");
            classTxt.rectTransform.At(0, 1, infoW, 30, infoX, -70);
            classTxt.textWrappingMode = TextWrappingModes.NoWrap; classTxt.enableAutoSizing = true; classTxt.fontSizeMin = 18; classTxt.fontSizeMax = 24; classTxt.characterSpacing = 2;
            var countTxt = UI.Txt(show.transform, "", 64, Color.white, TextAlignmentOptions.Left, true, "count");
            countTxt.rectTransform.At(0, 1, infoW - 140, 74, infoX, -104); countTxt.textWrappingMode = TextWrappingModes.NoWrap;
            countTxt.enableAutoSizing = true; countTxt.fontSizeMin = 40; countTxt.fontSizeMax = 64;
            var maxBtn = UI.Btn(show.transform, "Max", null, UI.Style.Secondary, 28);
            maxBtn.GetComponent<RectTransform>().At(1, 1, 128, 72, -16, -106);
            // Squad size: compact slim slider (full-height touch area, small knob) tucked under the count.
            var slider = UI.Slider(show.transform, Art.Orange, 72, 44, 12);
            slider.GetComponent<RectTransform>().At(0, 0, infoW, 72, infoX, 10);
            slider.wholeNumbers = true; slider.minValue = 0;
            bool suppress = false;
            slider.onValueChanged.AddListener(v => { if (suppress) return; s.slots[idx].count = (int)v; Refresh(); });
            maxBtn.onClick.AddListener(() => { s.slots[idx].count = Mathf.Min(s.Capacity, s.Available(s.slots[idx].unitId, idx)); Sfx.I.Play("ui"); Refresh(); });

            // ---- Troop type: three big, full-color unit tiles under the showcase (class glow, floor shadow, class-colored name) ----
            var types = new Dictionary<string, (Image bg, Image border, Image check, Image icon, TextMeshProUGUI name, Image glow)>();
            const float chipGap = 12, chipH = 180;
            float chipW = (colW - 2 * chipGap) / 3;
            for (int t = 0; t < 3; t++)
            {
                string unit = Db.PlayerUnits[t];
                var u = Db.Units[unit];
                var cc0 = Art.ClassColor(u.Class);
                var b = UI.Panel(card.transform, UI.Chip, out var bBorder);
                b.rectTransform.At(0, 1, chipW, chipH, colX + t * (chipW + chipGap), -64 - showH - 12);
                var cg = UI.Img(b.transform, Art.Glow, new Color(cc0.r, cc0.g, cc0.b, 0.32f), "classGlow"); cg.type = Image.Type.Simple;
                cg.rectTransform.At(0.5f, 1, chipW * 0.92f, 150, 0, -4);
                var fsh = UI.Img(b.transform, Art.Shadow, new Color(1, 1, 1, 0.8f), "floor"); fsh.type = Image.Type.Simple;
                fsh.rectTransform.At(0.5f, 0, 132, 28, 0, 40);
                var ico = UI.Pic(b.transform, Art.Get(Art.UnitSprite(unit)), "pic"); ico.rectTransform.At(0.5f, 0, chipW - 36, 130, 0, 46);
                var strip = UI.Img(b.transform, Art.White, new Color(cc0.r, cc0.g, cc0.b, 0.16f), "nameStrip"); strip.type = Image.Type.Simple;
                strip.rectTransform.HStretch(0, 44, 4, 4);
                var nm = UI.Txt(b.transform, u.Name.ToUpperInvariant(), 28, cc0, TextAlignmentOptions.Center, true);
                nm.rectTransform.At(0.5f, 0, chipW - 16, 40, 0, 6);
                nm.textWrappingMode = TextWrappingModes.NoWrap; nm.characterSpacing = 2; nm.enableAutoSizing = true; nm.fontSizeMin = 22; nm.fontSizeMax = 28;
                nm.outlineWidth = 0.15f; nm.outlineColor = new Color32(0, 0, 0, 220);
                var chk = UI.Img(b.transform, Art.Circle, Art.Orange, "check"); chk.rectTransform.At(1, 1, 36, 36, -8, -8);
                var dot = UI.Img(chk.transform, Art.Circle, new Color(0.08f, 0.05f, 0.02f), "dot"); dot.rectTransform.Fill(11, 11, 11, 11);
                types[unit] = (b, bBorder, chk, ico, nm, cg);
                UI.Clickable(b, () =>
                {
                    s.slots[idx].unitId = unit;
                    s.slots[idx].count = Mathf.Min(s.Capacity, s.Available(unit, idx));
                    Sfx.I.Play("ui"); Refresh();
                });
            }
            string shownUnit = null;

            _refreshers.Add(() =>
            {
                var sl = s.slots[idx];
                bool hasHero = sl.heroId != null;
                heroPic.sprite = hasHero ? Art.HeroPortrait(sl.heroId) : null;
                if (heroPic.sprite != null) heroFit.aspectRatio = heroPic.sprite.rect.width / Mathf.Max(1f, heroPic.sprite.rect.height);
                heroPic.color = hasHero ? Color.white : new Color(1, 1, 1, 0);
                heroEmpty.gameObject.SetActive(!hasHero);
                heroName.text = hasHero ? Db.Heroes[sl.heroId].Name : "No hero";
                heroName.color = hasHero ? Color.white : new Color(1, 1, 1, 0.4f);
                var u = Db.Units[sl.unitId];
                heroSub.text = hasHero ? Db.Heroes[sl.heroId].UltName.ToUpperInvariant() : "TAP TO ASSIGN";
                lvBg.gameObject.SetActive(hasHero);
                if (hasHero)
                {
                    var hDef = Db.Heroes[sl.heroId];
                    heroLv.text = $"LV {s.HeroLevel(sl.heroId)}";
                    bool aff = hDef.Affinity.HasValue && hDef.Affinity.Value == u.Class;
                    string desc = MarchModifiers.DescribePassive(hDef, u.Class);
                    int cut = desc.IndexOf(" · ");
                    heroPassive.text = cut >= 0 ? desc.Substring(0, cut) : desc;
                    heroPassive.color = aff ? UI.Good : new Color(0.92f, 0.93f, 0.95f);
                    heroAff.text = aff ? "AFFINITY +50%"
                        : hDef.Affinity.HasValue ? $"AFFINITY: {Art.ClassName(hDef.Affinity.Value)}" : "";
                    heroAff.color = aff ? UI.Good : Art.TextDim;
                }
                else { heroPassive.text = ""; heroAff.text = ""; }
                heroBorder.color = hasHero ? new Color(1f, 0.56f, 0.16f, 0.5f) : UI.Hairline;
                foreach (var kv in types)
                {
                    bool on = kv.Key == sl.unitId;
                    kv.Value.bg.color = on ? UI.Selected : UI.Chip;
                    kv.Value.border.color = on ? Art.Orange : UI.Hairline;
                    kv.Value.check.gameObject.SetActive(on);
                    // Unselected tiles stay in full color (slightly dimmed), never greyed out: the roster always looks alive.
                    kv.Value.icon.color = on ? Color.white : new Color(0.86f, 0.86f, 0.88f, 1f);
                    var nc = kv.Value.name.color; nc.a = on ? 1f : 0.82f; kv.Value.name.color = nc;
                    var gc = kv.Value.glow.color; gc.a = on ? 0.55f : 0.26f; kv.Value.glow.color = gc;
                }
                var cc = Art.ClassColor(u.Class);
                troopPic.sprite = Art.Get(Art.UnitSprite(sl.unitId));
                showGlow.color = new Color(cc.r, cc.g, cc.b, 0.5f);
                floorRing.color = new Color(cc.r, cc.g, cc.b, 0.7f);
                showBorder.color = new Color(cc.r, cc.g, cc.b, 0.5f);
                troopName.text = u.Name.ToUpperInvariant(); troopName.color = cc;
                classTxt.text = $"{Art.ClassName(u.Class)}  ·  TIER {s.tier}  ·  CAP {s.Capacity:N0}";
                if (shownUnit != null && shownUnit != sl.unitId) FrontendPop.Play(troopPic, 0.16f, 0.32f);
                shownUnit = sl.unitId;
                int max = Mathf.Min(s.Capacity, s.Available(sl.unitId, idx));
                sl.count = Mathf.Min(sl.count, max);
                suppress = true; slider.maxValue = Mathf.Max(1, max); slider.value = sl.count; slider.interactable = max > 0; suppress = false;
                countTxt.text = $"{sl.count:N0}<size=50%><color=#8a9096> / {max:N0}</color></size>";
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
                matchBg.rectTransform.sizeDelta = new Vector2(Mathf.Min(620, matchup.GetPreferredValues(mt).x + 40), 48);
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
