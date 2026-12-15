#!/usr/bin/env python3
"""Builds the live gauntlet progress page (gauntlet-runs/site/) from state.json + captured shots.
Only our own frames are published; reference footage never leaves the machine."""
import html, json
from pathlib import Path
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
RUNS = ROOT / "gauntlet-runs"
SITE = RUNS / "site"
LANES = json.loads((Path(__file__).parent / "lanes.json").read_text(encoding="utf-8"))["lanes"]
ORDER = ["menu", "map", "formation", "lane_open", "lane_clash", "lane_late", "endless", "arena_open", "arena_fight"]

def thumbs(tag):
    src = RUNS / "shots" / tag
    out = SITE / "img" / tag
    out.mkdir(parents=True, exist_ok=True)
    have = []
    for s in ORDER:
        p = src / f"{s}.png"
        if not p.exists(): continue
        dst = out / f"{s}.jpg"
        if not dst.exists():
            im = Image.open(p).convert("RGB"); im.thumbnail((432, 966)); im.save(dst, quality=80, optimize=True)
        have.append(s)
    return have

def main():
    st = json.loads((RUNS / "state.json").read_text(encoding="utf-8")) if (RUNS / "state.json").exists() else {"round": 0, "lanes": {}, "rounds": []}
    rounds = ["r000"] + [Path(r["shots"]).name for r in st.get("rounds", [])]
    shots = {t: thumbs(t) for t in rounds if (RUNS / "shots" / t).exists()}
    lanes = []
    for k, cfg in LANES.items():
        L = st.get("lanes", {}).get(k, {})
        hist = []
        for h in L.get("history", []):
            hist.append({"round": h["round"], "changelog": h.get("changelog"), "merged": h.get("merged"), "regressed": h.get("regressed"),
                         "compile": bool(h.get("compile_errors")),
                         "shots": {s: {"w": v["ref_wins"], "n": v["ref_total"], "gap": (v["gaps"] or [""])[0], "prev": v.get("vs_prev")}
                                   for s, v in (h.get("judge") or {}).get("shots", {}).items()}})
        lanes.append({"id": k, "title": cfg["title"], "shots": list(cfg["shots"]), "status": L.get("status", "running"), "hist": hist})
    data = {"round": st.get("round", 0), "rounds": rounds, "shots": shots, "lanes": lanes,
            "log": [{"round": r["round"], "at": r.get("at", "")} for r in st.get("rounds", [])],
            "pending": (RUNS / "pending.txt").read_text(encoding="utf-8").strip() if (RUNS / "pending.txt").exists() else ""}
    tpl = (Path(__file__).parent / "report.html").read_text(encoding="utf-8")
    SITE.mkdir(parents=True, exist_ok=True)
    blob = json.dumps(data).replace("</", "<\\/")
    (SITE / "index.html").write_text(tpl.replace("/*DATA*/null", blob), encoding="utf-8")
    files = [{"as": "index.html", "path": str(SITE / "index.html")}]
    for t, ss in shots.items():
        files += [{"as": f"img/{t}/{s}.jpg", "path": str(SITE / "img" / t / f"{s}.jpg")} for s in ss]
    (SITE / "files.json").write_text(json.dumps(files, indent=1), encoding="utf-8")
    print(SITE / "index.html", len(files), "files")

if __name__ == "__main__":
    main()
