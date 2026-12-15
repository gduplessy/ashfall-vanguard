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
            var shade = UI.Img(full, Art.Gradient, new Color(0, 0, 0, 0.9f), "shade");
            shade.type = Image.Type.Simple; shade.rectTransform.HStretch(0, 1100); shade.rectTransform.localScale = new Vector3(1, -1, 1);
            var top = UI.Img(full, Art.Gradient, new Color(0, 0, 0, 0.6f), "top"); top.type = Image.Type.Simple; top.rectTransform.HStretch(1, 700);

            var t1 = UI.Title(root, "ASHFALL", 170, Color.white); t1.rectTransform.HStretch(1, 200, -160);
            t1.fontStyle = FontStyles.Bold | FontStyles.Italic; t1.characterSpacing = 14;
            var t2 = UI.Title(root, "VANGUARD", 82, Art.Orange); t2.rectTransform.HStretch(1, 100, -340); t2.characterSpacing = 40;
            var tag = UI.Txt(root, "Hold the line. Burn the horde.", 40, new Color(0.86f, 0.87f, 0.88f)); tag.rectTransform.HStretch(1, 60, -450);
            tag.outlineWidth = 0.18f; tag.outlineColor = new Color32(0, 0, 0, 200);
            FrontendEntry.Play(t1, 0.05f, 70f, 0.5f);
            FrontendEntry.Play(t2, 0.15f, 60f, 0.5f);
            FrontendEntry.Play(tag, 0.25f, 40f, 0.45f);

            var s = SaveData.Current;
            int next = Mathf.Min(s.cleared + 1, Campaign.LevelCount);
            var nextDef = Campaign.Get(next);
            var sectors = Campaign.SectorNames;
            string sector = sectors[Mathf.Clamp((next - 1) / 5, 0, sectors.Length - 1)];

            // Campaign status plate: what you're about to play, how far you are, troop tier.
            var plate = UI.Panel(root, new Color(0.05f, 0.05f, 0.06f, 0.86f), out var plateBorder);
            plate.rectTransform.At(0.5f, 0, 900, 186, 0, 506);
            plateBorder.color = new Color(1f, 0.56f, 0.16f, 0.35f);
            var nextLbl = UI.Label(plate.transform, s.cleared >= Campaign.LevelCount ? "Campaign complete" : $"Next  ·  {sector}", Art.Orange, 26);
            nextLbl.rectTransform.At(0, 1, 600, 34, 34, -22);
            var nextName = UI.Txt(plate.transform, $"<color=#9aa0a6>ZONE {next}</color>  {nextDef.Name}", 40, Color.white, TextAlignmentOptions.Left, true);
            nextName.rectTransform.At(0, 1, 600, 52, 34, -60);
            nextName.textWrappingMode = TextWrappingModes.NoWrap; nextName.enableAutoSizing = true; nextName.fontSizeMin = 28; nextName.fontSizeMax = 40;
            var tierLbl = UI.Label(plate.transform, "Troops", null, 26); tierLbl.alignment = TextAlignmentOptions.Right;
            tierLbl.rectTransform.At(1, 1, 220, 34, -34, -22);
            var tierVal = UI.Txt(plate.transform, $"TIER {s.tier}", 40, new Color(1f, 0.78f, 0.5f), TextAlignmentOptions.Right, true);
            tierVal.rectTransform.At(1, 1, 220, 52, -34, -60);
            float prog = s.cleared / (float)Campaign.LevelCount;
            var track = UI.Img(plate.transform, Art.Rounded, new Color(0, 0, 0, 0.7f), "track"); track.rectTransform.At(0, 0, 580, 16, 34, 34);
            var fill = UI.Img(track.transform, Art.White, Art.Orange, "fill"); fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal; fill.fillAmount = Mathf.Max(0.015f, prog); fill.rectTransform.Fill(2, 2, 2, 2);
            var progTxt = UI.Txt(plate.transform, $"<b>{s.cleared}</b><color=#8a9096>/{Campaign.LevelCount} ZONES</color>", 30, Color.white, TextAlignmentOptions.Right, true);
            progTxt.rectTransform.At(1, 0, 220, 40, -34, 22); progTxt.textWrappingMode = TextWrappingModes.NoWrap;
            FrontendEntry.Play(plate, 0.2f, -60f);

            var deploy = UI.Btn(root, s.cleared == 0 ? "Deploy" : "Continue", () => { Sfx.I.Play("ui"); GameBoot.I.ShowMap(); }, UI.Style.Primary, 66);
            deploy.GetComponent<RectTransform>().At(0.5f, 0, 820, 176, 0, 300);
            var glow = UI.Img(deploy.transform, Art.RoundedBorder, Art.Orange, "glow"); glow.rectTransform.Fill(-10, -10, -10, -10);
            glow.gameObject.AddComponent<Pulse>();
            FrontendEntry.Play(deploy, 0.3f, -70f);

            var reset = UI.Btn(root, "New Campaign", () =>
            {
                Sfx.I.Play("ui");
                ShowResetConfirm(root);
            }, UI.Style.Ghost, 32);
            reset.GetComponent<RectTransform>().At(0.5f, 0, 460, 112, 0, 150);
            reset.GetComponent<Image>().color = new Color(0.04f, 0.04f, 0.05f, 0.62f);
            FrontendEntry.Play(reset, 0.4f, -50f);

            var brand = UI.Txt(root, "from <b>punchDev Studios</b>", 30, new Color(1, 1, 1, 0.65f));
            brand.characterSpacing = 3;
            brand.rectTransform.HStretch(0, 44, 70);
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

            // Sector headers sit ABOVE the road so the route never cuts through their names.
            for (int k = 0; k < sectors.Length; k++)
            {
                var st = UI.Plate(content, $"<color=#ff9a4a>SECTOR {k + 1}</color>   {sectors[k].ToUpperInvariant()}", 32, Color.white, 0.5f, 0.5f, 0, sectorY[k], out var sbg, 30);
                st.characterSpacing = 2;
                sbg.color = new Color(0.04f, 0.035f, 0.03f, 0.92f);
                var sb = UI.Img(sbg.transform, Art.RoundedBorder, new Color(1f, 0.56f, 0.16f, 0.6f), "border"); sb.rectTransform.Fill();
                var sr = sbg.rectTransform; sr.anchorMin = sr.anchorMax = new Vector2(0.5f, 0);
                sr.sizeDelta = new Vector2(sr.sizeDelta.x + 24, 60);
            }

            for (int l = 1; l <= Campaign.LevelCount; l++) Node(content, l, Pos(l));
            int nextLvl = Mathf.Min(s.cleared + 1, Campaign.LevelCount);
            float target = Mathf.Clamp01((Pos(nextLvl).y - 1050) / (height - 2350));
            scroll.verticalNormalizedPosition = target;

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
            // A stage is a map pin standing on the city: flattened ground ring (matches the art's oblique camera) + stem + badge with a big number.
            float bw = boss ? 176 : current ? 136 : 120;
            float lift = boss ? 14 : 54;
            float gy = -lift * 0.5f, by = lift * 0.5f;
            Color frameCol = boss && !cleared ? (locked ? new Color(0.55f, 0.2f, 0.18f) : Art.Red)
                : cleared ? Art.Teal : current ? new Color(1f, 0.86f, 0.6f) : locked ? new Color(0.42f, 0.44f, 0.48f) : Art.Orange;
            Color fillCol = boss ? new Color(0.12f, 0.035f, 0.03f, 0.97f)
                : current ? Art.Orange : cleared ? new Color(0.04f, 0.17f, 0.18f, 0.97f) : locked ? new Color(0.09f, 0.09f, 0.11f, 0.95f) : new Color(0.2f, 0.1f, 0.03f, 0.96f);
            Color numCol = current && !boss ? new Color(0.08f, 0.05f, 0.02f) : locked ? new Color(0.8f, 0.82f, 0.85f) : Color.white;

            var hit = UI.Img(content, Art.White, new Color(0, 0, 0, 0), $"node{lvl}"); hit.type = Image.Type.Simple;
            var rt = hit.rectTransform; rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0); rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(Mathf.Max(bw, 150) + 20, bw + lift + 60); rt.anchoredPosition = pos + new Vector2(0, lift * 0.5f);

            if (current)
            {
                var g = UI.Img(hit.transform, Art.Glow, Art.Orange, "glow"); g.type = Image.Type.Simple;
                g.rectTransform.At(0.5f, 0.5f, bw * 2.1f, bw * 0.95f, 0, gy); g.gameObject.AddComponent<Pulse>();
            }
            var gShadow = UI.Img(hit.transform, Art.Shadow, Color.white, "groundShadow"); gShadow.type = Image.Type.Simple;
            gShadow.rectTransform.At(0.5f, 0.5f, bw * 1.4f, bw * 0.52f, 0, gy);
            var gRing = UI.Img(hit.transform, Art.Ring, new Color(frameCol.r, frameCol.g, frameCol.b, locked ? 0.55f : 0.95f), "groundRing"); gRing.type = Image.Type.Simple;
            gRing.rectTransform.At(0.5f, 0.5f, bw * 1.12f, bw * 0.42f, 0, gy);
            var stem = UI.Img(hit.transform, Art.White, new Color(frameCol.r, frameCol.g, frameCol.b, 0.85f), "stem"); stem.type = Image.Type.Simple;
            stem.rectTransform.At(0.5f, 0.5f, 6, lift, 0, 0);
            var tip = UI.Img(hit.transform, Art.White, frameCol, "tip"); tip.type = Image.Type.Simple;
            tip.rectTransform.At(0.5f, 0.5f, 30, 30, 0, by - bw * 0.5f - 2); tip.rectTransform.localRotation = Quaternion.Euler(0, 0, 45);

            var frame = UI.Img(hit.transform, Art.Rounded, frameCol, "badge");
            frame.rectTransform.At(0.5f, 0.5f, bw, bw, 0, by);
            var fill = UI.Img(frame.transform, Art.Rounded, fillCol, "fill"); fill.rectTransform.Fill(6, 6, 6, 6);
            var shine = UI.Img(fill.transform, Art.Gradient, new Color(1, 1, 1, current && !boss ? 0.22f : 0.1f), "shine"); shine.type = Image.Type.Simple; shine.rectTransform.Fill();

            if (boss)
            {
                var bSpr = Art.BossSprite(def.Enemy[0].UnitId, out var bTint);
                var pic = UI.Pic(fill.transform, bSpr, "boss");
                pic.rectTransform.Fill(8, 8, 8, 8);
                // Locked bosses stay menacing (deep red shade) instead of a washed-out grey "disabled" look.
                pic.color = locked ? new Color(bTint.r * 0.55f, bTint.g * 0.32f, bTint.b * 0.3f, 1f) : bTint;
                var rib = UI.Img(frame.transform, Art.Rounded, Art.Red, "bossRibbon"); rib.rectTransform.At(0.5f, 1, 118, 40, 0, 14);
                var rbd = UI.Img(rib.transform, Art.RoundedBorder, new Color(1, 0.8f, 0.7f, 0.6f), "border"); rbd.rectTransform.Fill();
                var rt2 = UI.Txt(rib.transform, "BOSS", 26, Color.white, TextAlignmentOptions.Center, true); rt2.characterSpacing = 4; rt2.rectTransform.Fill();
                var nb = UI.Img(frame.transform, Art.Circle, frameCol, "numBadge"); nb.type = Image.Type.Simple; nb.rectTransform.At(1, 0, 76, 76, 18, -18);
                var nbf = UI.Img(nb.transform, Art.Circle, new Color(0.07f, 0.05f, 0.05f), "fill"); nbf.type = Image.Type.Simple; nbf.rectTransform.Fill(5, 5, 5, 5);
                var bn = UI.Title(nb.transform, lvl.ToString(), 40, Color.white); bn.characterSpacing = 0; bn.rectTransform.Fill();
            }
            else
            {
                var n = UI.Title(frame.transform, lvl.ToString(), current ? 84 : 72, numCol);
                n.characterSpacing = 0; n.textWrappingMode = TextWrappingModes.NoWrap; n.rectTransform.Fill(0, 2, 0, 0);
                if (current) n.outlineWidth = 0.08f;
            }

            string starStr = null;
            if (cleared)
            {
                var rec = s.GetRecord(lvl);
                bool stars = rec != null && rec.stars > 0;
                starStr = stars
                    ? $"<color=#ffd24d>{new string('★', rec.stars)}</color><color=#555a60>{new string('☆', 3 - rec.stars)}</color>"
                    : "<color=#43dbd6>CLEARED</color>";
                if (!boss) UI.Plate(frame.transform, starStr, 28, Color.white, 0.5f, 1, 0, 24, out _, 14);
            }
            else if (current && !boss)
            {
                var nx = UI.Plate(frame.transform, "NEXT", 24, Art.Orange, 0.5f, 1, 0, 22, out var nxBg, 16);
                nx.characterSpacing = 4;
                var nxb = UI.Img(nxBg.transform, Art.RoundedBorder, Art.Orange, "border"); nxb.rectTransform.Fill();
            }

            // Zone name on a dark plate just under the ground ring so it reads over the busy terrain at phone size.
            string nmText = boss && starStr != null ? def.Name + "  " + starStr : def.Name;
            var nm = UI.Plate(hit.transform, nmText, 30, locked ? new Color(1, 1, 1, 0.6f) : Color.white, 0.5f, 0.5f, 0, gy - bw * 0.2f - 30, out var nmBg);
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

            UI.Txt(p.transform, "REWARDS (FIRST CLEAR)", 28, Art.Orange, TextAlignmentOptions.Left, true).rectTransform.HStretch(1, 40, -640, 50);
            string unlock = def.UnlockHeroId;
            string rw = $"+{def.RewardTroops} of each troop     +{def.RewardHeroXp} hero XP" + (def.RewardTier > SaveData.Current.tier ? $"\nTroop promotion to <color=#ffb070>Tier {def.RewardTier}</color>" : "")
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
            const float cardStep = 536f;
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
            var march = UI.Btn(bottom.transform, _endless ? "Survive!" : "March!", () =>
            {
                if (s.BuildMarch().Count == 0) return;
                s.Save(); Sfx.I.Play("ui");
                if (_endless) GameBoot.I.ShowEndlessBattle();
                else GameBoot.I.ShowBattle(_level.Level);
            }, _endless ? UI.Style.Danger : UI.Style.Primary, 60);
            march.GetComponent<RectTransform>().At(1, 0.5f, 400, 164, -24, 0);
            var marchGlow = UI.Img(march.transform, Art.RoundedBorder, Art.Orange, "glow"); marchGlow.rectTransform.Fill(-8, -8, -8, -8);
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
            _verdict.text = $"<color=#{ColorUtility.ToHtmlStringRGB(vc)}>{vt}</color>";
            _ratioFill.color = vc;
            _ratioFill.fillAmount = Mathf.Clamp01(ratio / 2f);
        }

        void SlotCard(RectTransform root, int idx, float y)
        {
            var s = SaveData.Current;
            var card = UI.Panel(root, Art.Panel, true);
            card.rectTransform.HStretch(1, 520, y, 24);
            FrontendEntry.Play(card, 0.1f + idx * 0.07f, -50f, 0.4f);
            UI.Label(card.transform, SaveData.SlotNames[idx], Art.Orange, 28).rectTransform.At(0, 1, 340, 34, 28, -22);
            var matchup = UI.Pill(card.transform, UI.Good, out var matchBg, out var matchBorder, 24);
            matchBg.rectTransform.At(1, 1, 420, 48, -24, -14);

            // Hero (tap to cycle)
            var heroFrame = UI.Panel(card.transform, UI.Chip, out var heroBorder); heroFrame.rectTransform.At(0, 1, 256, 440, 24, -64);
            // Portrait on top, then a legible stack: name, ult, and the passive bonus as a big stat line (not squeezed fine print).
            var heroPic = UI.Pic(heroFrame.transform, null, "hero"); heroPic.preserveAspect = false; heroPic.rectTransform.At(0.5f, 1, 240, 262, 0, -8);
            var heroEmpty = UI.Txt(heroFrame.transform, "+\n<size=40%>ASSIGN\nHERO</size>", 72, new Color(1, 1, 1, 0.35f), TextAlignmentOptions.Center, true); heroEmpty.rectTransform.At(0.5f, 1, 240, 262, 0, -8);
            var lvBg = UI.Img(heroFrame.transform, Art.Rounded, new Color(0.03f, 0.03f, 0.04f, 0.86f), "lvBadge"); lvBg.rectTransform.At(0, 1, 92, 40, 14, -16);
            var lvBd = UI.Img(lvBg.transform, Art.RoundedBorder, new Color(1f, 0.56f, 0.16f, 0.7f), "border"); lvBd.rectTransform.Fill();
            var heroLv = UI.Txt(lvBg.transform, "", 26, new Color(1f, 0.78f, 0.5f), TextAlignmentOptions.Center, true); heroLv.rectTransform.Fill(); heroLv.textWrappingMode = TextWrappingModes.NoWrap;
            var heroName = UI.Txt(heroFrame.transform, "", 32, Color.white, TextAlignmentOptions.Center, true); heroName.rectTransform.At(0.5f, 1, 244, 38, 0, -274);
            heroName.textWrappingMode = TextWrappingModes.NoWrap; heroName.enableAutoSizing = true; heroName.fontSizeMin = 24; heroName.fontSizeMax = 32;
            var heroSub = UI.Txt(heroFrame.transform, "", 27, new Color(1f, 0.69f, 0.44f), TextAlignmentOptions.Center, true); heroSub.rectTransform.At(0.5f, 1, 244, 34, 0, -312);
            heroSub.textWrappingMode = TextWrappingModes.NoWrap; heroSub.enableAutoSizing = true; heroSub.fontSizeMin = 21; heroSub.fontSizeMax = 27; heroSub.characterSpacing = 1;
            var heroPassive = UI.Txt(heroFrame.transform, "", 36, UI.Good, TextAlignmentOptions.Center, true); heroPassive.rectTransform.At(0.5f, 1, 244, 44, 0, -346);
            heroPassive.textWrappingMode = TextWrappingModes.NoWrap; heroPassive.enableAutoSizing = true; heroPassive.fontSizeMin = 26; heroPassive.fontSizeMax = 36;
            heroPassive.outlineWidth = 0.15f; heroPassive.outlineColor = new Color32(0, 0, 0, 220);
            var heroAff = UI.Txt(heroFrame.transform, "", 23, Art.TextDim, TextAlignmentOptions.Center, true); heroAff.rectTransform.At(0.5f, 1, 244, 30, 0, -392);
            heroAff.textWrappingMode = TextWrappingModes.NoWrap; heroAff.enableAutoSizing = true; heroAff.fontSizeMin = 19; heroAff.fontSizeMax = 23;
            UI.Clickable(heroFrame, () =>
            {
                var opts = new List<string> { null };
                opts.AddRange(s.heroes.Select(h => h.id).Where(h => !s.slots.Where((sl, j) => j != idx).Any(sl => sl.heroId == h)));
                int cur = opts.IndexOf(s.slots[idx].heroId);
                s.slots[idx].heroId = opts[(cur + 1) % opts.Count];
                Sfx.I.Play("ui"); Refresh();
            });

            // Troop type
            const float colX = 300, colW = 1032 - 300 - 24;
            UI.Label(card.transform, "Troop type", null, 26).rectTransform.At(0, 1, 300, 30, colX, -70);
            var types = new Dictionary<string, (Image bg, Image border, Image check)>();
            float chipW = (colW - 2 * 14) / 3;
            for (int t = 0; t < 3; t++)
            {
                string unit = Db.PlayerUnits[t];
                var u = Db.Units[unit];
                var b = UI.Panel(card.transform, UI.Chip, out var bBorder);
                b.rectTransform.At(0, 1, chipW, 184, colX + t * (chipW + 14), -108);
                UI.Pic(b.transform, Art.Get(Art.UnitSprite(unit)), "pic").rectTransform.Fill(16, 50, 16, 10);
                var nm = UI.Txt(b.transform, u.Name.ToUpperInvariant(), 26, Art.ClassColor(u.Class), TextAlignmentOptions.Center, true); nm.rectTransform.At(0.5f, 0, chipW - 10, 34, 0, 10);
                nm.textWrappingMode = TextWrappingModes.NoWrap; nm.characterSpacing = 2; nm.enableAutoSizing = true; nm.fontSizeMin = 18; nm.fontSizeMax = 26;
                var chk = UI.Img(b.transform, Art.Circle, Art.Orange, "check"); chk.rectTransform.At(1, 1, 38, 38, -8, -8);
                var dot = UI.Img(chk.transform, Art.Circle, new Color(0.08f, 0.05f, 0.02f), "dot"); dot.rectTransform.Fill(11, 11, 11, 11);
                types[unit] = (b, bBorder, chk);
                UI.Clickable(b, () =>
                {
                    s.slots[idx].unitId = unit;
                    s.slots[idx].count = Mathf.Min(s.Capacity, s.Available(unit, idx));
                    Sfx.I.Play("ui"); Refresh();
                });
            }

            // Squad size
            UI.Label(card.transform, "Squad size", null, 26).rectTransform.At(0, 1, 300, 30, colX, -321);
            var countTxt = UI.Txt(card.transform, "", 42, Color.white, TextAlignmentOptions.Right, true);
            countTxt.rectTransform.At(0, 1, 330, 52, colX + colW - 156 - 330, -310); countTxt.textWrappingMode = TextWrappingModes.NoWrap;
            var maxBtn = UI.Btn(card.transform, "Max", null, UI.Style.Secondary, 28);
            maxBtn.GetComponent<RectTransform>().At(0, 1, 140, 72, colX + colW - 140, -300);
            var slider = UI.Slider(card.transform, Art.Orange, 84);
            slider.GetComponent<RectTransform>().At(0, 1, colW, 84, colX, -384);
            slider.wholeNumbers = true; slider.minValue = 0;
            bool suppress = false;
            slider.onValueChanged.AddListener(v => { if (suppress) return; s.slots[idx].count = (int)v; Refresh(); });
            maxBtn.onClick.AddListener(() => { s.slots[idx].count = Mathf.Min(s.Capacity, s.Available(s.slots[idx].unitId, idx)); Sfx.I.Play("ui"); Refresh(); });
            var tierTxt = UI.Txt(card.transform, "", 24, new Color(0.6f, 0.63f, 0.66f), TextAlignmentOptions.Left, true);
            tierTxt.rectTransform.At(0, 1, colW, 30, colX, -474); tierTxt.textWrappingMode = TextWrappingModes.NoWrap;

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
                matchBg.rectTransform.sizeDelta = new Vector2(Mathf.Min(620, matchup.GetPreferredValues(mt).x + 40), 48);
            });
        }
    }

    // ============================ REPORT ============================
    public class ReportScreen : MonoBehaviour
    {
        public void Init(BattleResult r, LevelDef level, List<string> notes)
        {
            var full = GameBoot.I.UiFull; var root = GameBoot.I.UiRoot;
            bool won = r.Winner == Side.Player;
            UI.Background(full, Art.StageMap(level.Background), new Color(0.25f, 0.25f, 0.28f));
            var glow = UI.Img(full, Art.Glow, won ? Art.Orange : Art.Red, "glow"); glow.rectTransform.HStretch(1, 900, 200); glow.color = new Color(glow.color.r, glow.color.g, glow.color.b, 0.35f);

            var title = UI.Title(root, won ? "Victory" : "Defeat", 140, won ? Art.Orange : Art.Red);
            title.rectTransform.HStretch(1, 170, -60); title.fontStyle = FontStyles.Bold | FontStyles.Italic;
            string dur = r.Rounds >= 60 ? $"{r.Rounds / 60}:{r.Rounds % 60:00}" : $"{r.Rounds}s";
            UI.Txt(root, $"{level.Name}  ·  {dur}", 34, Art.TextDim).rectTransform.HStretch(1, 50, -230);

            // Scrollable report body between header and bottom buttons
            var scrollRt = UI.Rect(root, "reportScroll").Fill(0, 220, 0, 290);
            var scroll = scrollRt.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false; scroll.movementType = ScrollRect.MovementType.Elastic; scroll.decelerationRate = 0.12f;
            scrollRt.gameObject.AddComponent<RectMask2D>();
            scrollRt.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0.001f);
            var content = UI.Rect(scrollRt, "content");
            content.anchorMin = new Vector2(0, 1); content.anchorMax = new Vector2(1, 1); content.pivot = new Vector2(0.5f, 1);
            scroll.content = content;

            var playerSquads = r.Squads.Where(s => s.Side == Side.Player).ToList();
            float panelH = 80 + playerSquads.Count * 250 + 180;
            var panel = UI.Panel(content, Art.Panel, true); panel.rectTransform.HStretch(1, panelH, -10, 20);
            UI.Txt(panel.transform, "YOUR MARCH", 28, Art.Orange, TextAlignmentOptions.Left, true).rectTransform.HStretch(1, 40, -24, 30);
            var mvp = r.Mvp;
            int row = 0;
            foreach (var s in playerSquads)
            {
                float y = -80 - row * 250; row++;
                var line = UI.Panel(panel.transform, Art.PanelLight, true); line.rectTransform.HStretch(1, 230, y, 20);
                var pic = UI.Pic(line.transform, s.HeroId != null ? Art.HeroPortrait(s.HeroId) : Art.Get(Art.UnitSprite(s.UnitId)), "pic");
                pic.rectTransform.At(0, 0.5f, 200, 200, 15, 0); pic.preserveAspect = s.HeroId == null;
                string who = s.HeroId != null ? Db.Heroes[s.HeroId].Name : "No hero";
                UI.Txt(line.transform, $"<b>{who}</b>  <color=#9a9ea2>T{s.Tier} {Db.Units[s.UnitId].Name}</color>" + (mvp == s && won ? "  <color=#ffb070>MVP</color>" : ""), 30, Color.white, TextAlignmentOptions.Left)
                    .rectTransform.At(0, 1, 760, 44, 235, -18);
                Stat(line.transform, "SURVIVED", s.Survivors, new Color(0.6f, 0.95f, 0.95f), 235);
                Stat(line.transform, "WOUNDED", s.Wounded, new Color(1f, 0.8f, 0.4f), 420);
                Stat(line.transform, "DEAD", s.Dead, Art.Red, 590);
                Stat(line.transform, "KILLS", s.Kills, Color.white, 760);
            }

            float ey = -80 - row * 250 - 20;
            UI.Txt(panel.transform, "HORDE", 28, Art.Red, TextAlignmentOptions.Left, true).rectTransform.HStretch(1, 40, ey, 30);
            string horde = string.Join("    ", r.Squads.Where(s => s.Side == Side.Enemy).Select(s =>
                Db.Units[s.UnitId].IsBoss ? $"{Db.Units[s.UnitId].Name} {(s.Survivors == 0 ? "<color=#6ee08a>SLAIN</color>" : $"{s.Survivors}%")}" : $"{Db.Units[s.UnitId].Name} <b>{s.Dead:N0}</b> killed"));
            UI.Txt(panel.transform, horde, 28, Color.white, TextAlignmentOptions.Left).rectTransform.HStretch(1, 100, ey - 44, 30);

            float rewH = Mathf.Max(340, 120 + notes.Count * 54);
            var rew = UI.Panel(content, Art.Panel, true); rew.rectTransform.HStretch(1, rewH, -(panelH + 30), 20);
            UI.Txt(rew.transform, won ? "REWARDS" : "AFTERMATH", 28, Art.Orange, TextAlignmentOptions.Left, true).rectTransform.HStretch(1, 40, -24, 30);
            UI.Txt(rew.transform, string.Join("\n", notes.Select(n => "· " + n)), 32, Color.white, TextAlignmentOptions.TopLeft).rectTransform.Fill(30, 20, 30, 80);
            content.sizeDelta = new Vector2(0, panelH + rewH + 50);

            var cont = UI.Btn(root, won ? "Continue" : "Regroup", () => { Sfx.I.Play("ui"); GameBoot.I.ShowMap(); }, UI.Style.Primary, 52);
            cont.GetComponent<RectTransform>().At(0.5f, 0, 520, 140, -280, 60);
            var retry = UI.Btn(root, "Retry", () =>
            {
                Sfx.I.Play("ui"); Art.RerollStageMap();
                if (level.Name == "Endless Horde") GameBoot.I.ShowEndlessFormation();
                else GameBoot.I.ShowFormation(level.Level);
            }, UI.Style.Secondary, 48);
            retry.GetComponent<RectTransform>().At(0.5f, 0, 440, 140, 270, 60);
        }

        static void Stat(Transform parent, string label, int v, Color c, float x)
        {
            UI.Txt(parent, UI.Num(v), 40, c, TextAlignmentOptions.Left, true).rectTransform.At(0, 0, 180, 50, x, 60);
            UI.Txt(parent, label, 20, Art.TextDim, TextAlignmentOptions.Left, true).rectTransform.At(0, 0, 180, 30, x, 28);
        }
    }
}
