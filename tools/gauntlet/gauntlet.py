#!/usr/bin/env python3
"""
Gauntlet loop orchestrator for Ashfall Vanguard (after Matt Shumer's Claude of Duty / Gauntlet Loop).

Per lane: a persistent Codex builder thread (resumed every round) improves only the files it owns.
Each round: builders run in parallel in their own git worktrees, the integrator merges them, builds the
Windows shots player once, captures stable shot ids, and fresh-context Codex judges compare each lane's
shots BLIND against real reference frames (A/B order randomised, names stripped, same canvas).
A lane wins only when ours beats the reference for every shot in two independent judgements.
A per-lane regression gate (new vs previous round, also blind) reverts merges that made things worse.

Usage (from repo root):
  python tools/gauntlet/gauntlet.py capture --tag r000          # build + capture baseline
  python tools/gauntlet/gauntlet.py round                       # one full round (build->judge->build)
  python tools/gauntlet/gauntlet.py refs --id VIDEOID --tag battle --start 60 --end 120 --every 4
  python tools/gauntlet/gauntlet.py sheet --tag battle          # contact sheet for curating refs
"""
import argparse, concurrent.futures as cf, datetime as dt, json, os, random, re, shutil, subprocess, sys, time, uuid
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
HERE = Path(__file__).resolve().parent
RUNS = ROOT / "gauntlet-runs"
REFS = ROOT / "refs"
STATE = RUNS / "state.json"
UNITY = Path(os.environ.get("UNITY_EXE", r"C:\Program Files\Unity\Hub\Editor\6000.6.0f1\Editor\Unity.exe"))
SHOTS_EXE = ROOT / "Builds" / "shots" / "AshfallShots.exe"
MODEL = os.environ.get("GAUNTLET_MODEL", "gpt-6.3-astra")
CODEX = shutil.which("codex") or "codex"
CANVAS = (1080, 2412)
LANES = json.loads((HERE / "lanes.json").read_text(encoding="utf-8"))
JUDGES_PER_SHOT = 2

# ------------------------------------------------------------------ utils

def log(*a):
    line = f"[{dt.datetime.now():%H:%M:%S}] " + " ".join(str(x) for x in a)
    print(line, flush=True)
    RUNS.mkdir(exist_ok=True)
    with open(RUNS / "gauntlet.log", "a", encoding="utf-8") as f: f.write(line + "\n")

def sh(args, cwd=ROOT, check=True, timeout=None, **kw):
    r = subprocess.run(args, cwd=cwd, capture_output=True, text=True, encoding="utf-8", errors="replace", timeout=timeout, **kw)
    if check and r.returncode != 0:
        raise RuntimeError(f"{args[:3]} failed ({r.returncode}): {r.stderr[-2000:]}{r.stdout[-1000:]}")
    return r

def git(*a, cwd=ROOT, check=True): return sh(["git", *a], cwd=cwd, check=check).stdout.strip()

def load_state():
    if STATE.exists(): return json.loads(STATE.read_text(encoding="utf-8"))
    return {"round": 0, "lanes": {k: {"status": "running", "thread": None, "wins": 0, "history": []} for k in LANES["lanes"]}, "rounds": []}

def save_state(s):
    RUNS.mkdir(exist_ok=True)
    STATE.write_text(json.dumps(s, indent=2), encoding="utf-8")

# ------------------------------------------------------------------ build + capture

def build_shots(logname):
    logf = RUNS / logname
    log("unity build ->", logf.name)
    t = time.time()
    r = subprocess.run([str(UNITY), "-batchmode", "-quit", "-projectPath", str(ROOT / "unity"), "-buildTarget", "Win64",
                        "-executeMethod", "BuildTool.BuildShots", "-logFile", str(logf)], timeout=3600)
    text = logf.read_text(encoding="utf-8", errors="replace") if logf.exists() else ""
    errors = sorted(set(re.findall(r"^(Assets/[^\n]*error CS\d+[^\n]*)$", text, re.M)))
    ok = r.returncode == 0 and SHOTS_EXE.exists() and not errors
    log(f"build {'OK' if ok else 'FAILED'} in {time.time()-t:.0f}s, {len(errors)} compile errors")
    return ok, errors

def capture(tag):
    out = RUNS / "shots" / tag
    if out.exists(): shutil.rmtree(out)
    out.mkdir(parents=True)
    log("capturing ->", out)
    try:
        subprocess.run([str(SHOTS_EXE), "-shots", str(out), "-screen-width", "540", "-screen-height", "1206",
                        "-screen-fullscreen", "0", "-logFile", str(out / "player.log")], timeout=300)
    except subprocess.TimeoutExpired:
        log("capture timed out")
    shots = sorted(p.stem for p in out.glob("*.png"))
    log("captured:", ", ".join(shots))
    return out, shots

# ------------------------------------------------------------------ images

def fit_canvas(src, dst):
    from PIL import Image
    im = Image.open(src).convert("RGB")
    W, H = CANVAS
    s = min(W / im.width, H / im.height)
    im = im.resize((max(1, round(im.width * s)), max(1, round(im.height * s))), Image.LANCZOS)
    c = Image.new("RGB", CANVAS, (24, 24, 24))
    c.paste(im, ((W - im.width) // 2, (H - im.height) // 2))
    c.save(dst)

def ref_pool(tag):
    d = REFS / tag
    return sorted(d.glob("*.png")) + sorted(d.glob("*.jpg")) if d.exists() else []

# ------------------------------------------------------------------ codex

def codex(prompt, cwd, images=(), schema=None, out=None, ephemeral=False, resume=None, write=False, timeout=3600):
    args = [CODEX, "exec"]
    if resume: args += ["resume", resume]
    args += ["--json", "--skip-git-repo-check", "-m", MODEL]
    if not resume: args += ["-s", "workspace-write" if write else "read-only"]
    elif write: args += ["-c", 'sandbox_mode="workspace-write"']
    if ephemeral: args += ["--ephemeral"]
    if write: args += ["--enable", "goals"]
    for im in images: args += ["-i", str(im)]
    if schema: args += ["--output-schema", str(schema)]
    if out: args += ["-o", str(out)]
    args += ["-"]
    for attempt in range(12):
        r = subprocess.run(args, cwd=cwd, input=prompt, capture_output=True, text=True, encoding="utf-8", errors="replace", timeout=timeout)
        if "usage limit" not in r.stdout or '"turn.completed"' in r.stdout: break
        # Plan quota exhausted: sleep until the reset time Codex reports (fallback 15 min), then retry.
        wait = 900
        now = dt.datetime.now()
        m = re.search(r"try again at (?:([A-Z][a-z]{2}) (\d+)\w*, (\d{4}) )?(\d+):(\d+) (AM|PM)", r.stdout)
        if m:
            try:
                hh = int(m.group(4)) % 12 + (12 if m.group(6) == "PM" else 0)
                if m.group(1):
                    when = dt.datetime.strptime(f"{m.group(1)} {m.group(2)} {m.group(3)}", "%b %d %Y").replace(hour=hh, minute=int(m.group(5)))
                else:
                    when = now.replace(hour=hh, minute=int(m.group(5)), second=0, microsecond=0)
                    if when < now: when += dt.timedelta(days=1)
                wait = max(60, (when - now).total_seconds() + 90)
            except ValueError: pass
        log(f"codex usage limit hit; sleeping {wait/60:.0f} min (attempt {attempt+1})")
        time.sleep(wait)
    thread = None
    for line in r.stdout.splitlines():
        try: ev = json.loads(line)
        except Exception: continue
        if isinstance(ev, dict) and not thread:
            thread = ev.get("thread_id") or ev.get("session_id") or (ev.get("thread") or {}).get("id")
    return r.returncode, thread, r.stdout, r.stderr

JUDGE_PROMPT = """You are a ruthless senior art director at a top-grossing mobile games publisher, judging BLIND.
Image A and Image B are each one frame from a different portrait-orientation mobile game in the same genre
(squad of survivors vs. zombie hordes and mutant bosses; screen type: {kind}).
Both are letterboxed onto the same dark canvas: ignore the padding, resolution, compression, the language of any text,
and any video overlays (facecams, channel logos, subtitles, recording UI).
Judge each frame exactly as a player sees it on a ~6.3-inch Android phone held in portrait at arm's length:
text or icons too small to read at that size, cramped touch targets, UI under the status bar/notch or gesture bar,
and action too tiny to follow on a phone are real flaws.
Decide which frame looks like the higher-quality, more polished, more exciting mobile game that a player would rather
download from Google Play and keep playing. Weigh: art and rendering quality, lighting and depth, VFX and spectacle,
UI craft and hierarchy, readability of the action on a small screen, cohesion of art direction. You MUST pick one. Do not reward familiarity,
do not give ties, praise is useless. Then for EACH image name the single biggest concrete, fixable visual gap.
Respond only with the JSON schema."""

def judge_pair(img_x, img_y, kind, tag):
    """Blind A/B. Returns (x_won, gap_for_x, gap_for_y, verdict)."""
    d = RUNS / "judge" / tag / uuid.uuid4().hex[:10]
    d.mkdir(parents=True)
    swap = random.random() < 0.5
    a, b = (img_y, img_x) if swap else (img_x, img_y)
    fit_canvas(a, d / "A.png"); fit_canvas(b, d / "B.png")
    out = d / "verdict.json"
    rc, _, so, se = codex(JUDGE_PROMPT.format(kind=kind), cwd=d, images=[d / "A.png", d / "B.png"],
                          schema=HERE / "judge.schema.json", out=out, ephemeral=True, timeout=900)
    try: v = json.loads(out.read_text(encoding="utf-8"))
    except Exception:
        log("judge failed", tag, rc, se[-400:])
        return None
    x_label = "B" if swap else "A"
    y_label = "A" if swap else "B"
    v.update({"x": str(img_x), "y": str(img_y), "x_label": x_label})
    (d / "meta.json").write_text(json.dumps(v, indent=2), encoding="utf-8")
    return v["winner"] == x_label, v[f"gap_{x_label}"], v[f"gap_{y_label}"], v

KIND = {"battle": "real-time horde battle", "boss": "boss battle", "hud": "in-battle HUD and effects",
        "menu": "main menu / title", "map": "campaign map / level select", "formation": "squad formation / pre-battle lineup"}

def judge_lane(lane, shots_dir, prev_dir, rnd):
    cfg = LANES["lanes"][lane]
    res = {"shots": {}, "regress": None}
    jobs = []
    with cf.ThreadPoolExecutor(8) as ex:
        for shot, tag in cfg["shots"].items():
            ours = shots_dir / f"{shot}.png"
            pool = ref_pool(tag)
            if not ours.exists() or not pool: continue
            for ref in random.sample(pool, min(JUDGES_PER_SHOT, len(pool))):
                jobs.append((shot, "ref", ex.submit(judge_pair, ours, ref, KIND.get(tag, tag), f"r{rnd:03d}-{lane}-{shot}")))
            if prev_dir and (prev_dir / f"{shot}.png").exists():
                jobs.append((shot, "prev", ex.submit(judge_pair, ours, prev_dir / f"{shot}.png", KIND.get(tag, tag), f"r{rnd:03d}-{lane}-{shot}-reg")))
        wins_vs_prev = losses_vs_prev = 0
        for shot, kind, fut in jobs:
            v = fut.result()
            if v is None: continue
            won, gap_ours, gap_other, _ = v
            s = res["shots"].setdefault(shot, {"ref_wins": 0, "ref_total": 0, "gaps": [], "ref_gaps": []})
            if kind == "ref":
                s["ref_total"] += 1; s["ref_wins"] += int(won); s["gaps"].append(gap_ours); s["ref_gaps"].append(gap_other)
            else:
                wins_vs_prev += int(won); losses_vs_prev += int(not won)
                s["vs_prev"] = "better" if won else "worse"
    if wins_vs_prev + losses_vs_prev: res["regress"] = losses_vs_prev > wins_vs_prev
    res["beats_bar"] = bool(res["shots"]) and all(s["ref_total"] >= JUDGES_PER_SHOT and s["ref_wins"] == s["ref_total"] for s in res["shots"].values())
    return res

# ------------------------------------------------------------------ builders

def lane_wt(lane): return ROOT.parent / f"gauntlet-{lane}"

def ensure_worktree(lane, base):
    wt, br = lane_wt(lane), f"gauntlet/{lane}"
    if not wt.exists():
        git("worktree", "add", "-B", br, str(wt), base)
    else:
        git("checkout", "-B", br, cwd=wt)
        git("reset", "--hard", base, cwd=wt)
        git("clean", "-fd", cwd=wt)
    return wt

def builder_prompt(lane, first, shots_dir, feedback, compile_errors):
    cfg = LANES["lanes"][lane]
    owns = "\n".join(f"  - {p}" for p in cfg["owns"])
    locked = "\n".join(f"  - {p}" for p in LANES["locked"])
    shots = ", ".join(f"{s}.png" for s in cfg["shots"])
    intro = ""
    if first:
        intro = f"""You are the persistent lead builder for the "{cfg['title']}" lane of Ashfall Vanguard, an original Unity 6 URP
portrait mobile game (squad of survivors vs. zombie hordes and bosses, auto-battle with manual hero ultimates).
Read AGENTS.md first and obey its hardware/platform constraints exactly (Art.Lit stays aliased to Art.Unlit, no Light2D,
LDR color grading, Time.timeScale safety, SaveData field names never renamed). The game is code-first uGUI + 2D sprites.

MISSION (gauntlet loop): every round a separate blind critic compares screenshots of your lane against frames from
real top-grossing shipped mobile games in this genre and says which is better. You keep iterating until the critic
picks ours, blind, every time. The bar is their QUALITY LEVEL, never their content: do not copy characters, logos,
UI layouts, names or art from any reference. Ashfall must stay its own game.
Lane focus: {cfg['focus']}

OWNERSHIP (hard rule, enforced by the integrator; violating edits are discarded):
  You may edit only:
{owns}
  You may add NEW files only if their file name starts with "{lane}_" or "{lane.capitalize()}" (scripts in
  unity/Assets/Game/Scripts/Runtime/, sprites in unity/Assets/Game/Resources/ following how Art.cs loads them).
  Never touch:
{locked}
  and never edit files owned by other lanes. If you need a shared change, describe it in your final message under
  "INTEGRATOR REQUEST:".
You have image generation: you may create new transparent-PNG art (match the style prompts in art/gen_assets.sh).
You cannot run Unity here; write code that compiles against Unity 6 / C# 9 on the first try (no new packages).
THIS IS A PORTRAIT ANDROID PHONE GAME (target: Pixel 11 Pro, 1280x2856, Vulkan, IL2CPP ARM64, 120 Hz). The screenshots
come from a desktop capture build only for convenience; every decision must be right for a phone in hand:
  - legible at phone size (body text >= ~28 px at 1080-wide reference, key numbers bigger), touch targets >= 48dp,
    primary actions in the thumb zone, respect the safe area (notch, status bar, gesture bar);
  - 120 fps without thermal throttling: no per-frame allocations or LINQ in Update loops, pool what you spawn, cap
    overdraw from stacked additive/full-screen sprites, keep particle counts and canvas rebuilds low;
  - texture memory and APK size matter: reuse/atlas sprites, generate new art at the smallest size that stays crisp
    (ArtPostprocessor applies ASTC), never add uncompressed full-screen textures casually;
  - touch input only (EnhancedTouch / uGUI); no hover states, no keyboard/mouse assumptions.
Ship small: each round make the 1-3 highest-impact visible improvements, fully finished, not half-started epics.
If any tool, permission rule or hook blocks an action, STOP that action and report it in your final message. Never work
around a block (no alternate write paths, no scripts to get past it).
"""
    fb = ""
    if compile_errors:
        fb += "\nLAST INTEGRATION FAILED TO COMPILE because of your lane, so it was reverted. Fix these first:\n" + "\n".join(compile_errors[:30]) + "\n"
    if feedback:
        fb += "\nCRITIC FEEDBACK FROM THE LAST ROUND (blind, fresh-context judges; ours vs real shipped games):\n" + feedback + "\n"
    return intro + f"""
Current screenshots of your lane are attached and also on disk in {shots_dir} ({shots}).
Look at them carefully with your image viewer before changing anything.{fb}
Now make this round's improvements directly in the files. When done, reply with exactly one line
"CHANGELOG: <what visibly changed>" (optionally followed by an INTEGRATOR REQUEST: line)."""

def owned(lane, path):
    cfg = LANES["lanes"][lane]
    if any(path.startswith(l) for l in LANES["locked"]): return False
    if path in cfg["owns"]: return True
    name = Path(path).name
    meta_base = name[:-5] if name.endswith(".meta") else name
    if meta_base in {Path(p).name for p in cfg["owns"]}: return path[:-5] in cfg["owns"]
    new = git("ls-tree", "--name-only", "HEAD", path, cwd=lane_wt(lane), check=False) == ""
    return new and (meta_base.startswith(f"{lane}_") or meta_base.startswith(lane.capitalize())) and path.startswith("unity/Assets/Game/")

def lane_feedback(L):
    hist = L["history"][-1] if L["history"] else {}
    feedback = ""
    for shot, s in (hist.get("judge", {}).get("shots", {}) or {}).items():
        verdict = f"won {s['ref_wins']}/{s['ref_total']} vs references" + (f", {s.get('vs_prev')} than your previous round" if s.get("vs_prev") else "")
        feedback += f"- {shot}.png: {verdict}. Biggest gaps: " + " | ".join(dict.fromkeys(s["gaps"])) + "\n"
        if s.get("ref_gaps"): feedback += "  (what the critic disliked in the real games, i.e. where we can leapfrog them: " + " | ".join(dict.fromkeys(s["ref_gaps"])) + ")\n"
    if hist.get("regressed"): feedback += "Your previous round's change was judged WORSE than before and was reverted. Take a different approach.\n"
    return feedback, hist.get("compile_errors")

def finalize_lane(lane, rnd, msg):
    """Enforce file ownership in the lane worktree, then commit on the lane branch."""
    wt = lane_wt(lane)
    changed = [l[2:].strip().strip('"') for l in git("status", "--porcelain", "-uall", cwd=wt).splitlines()]
    dropped = []
    for p in changed:
        if not owned(lane, p):
            dropped.append(p)
            if git("ls-tree", "--name-only", "HEAD", p, cwd=wt, check=False): git("checkout", "HEAD", "--", p, cwd=wt)
            else: (wt / p).unlink(missing_ok=True)
    kept = [p for p in changed if p not in dropped]
    m = re.search(r"CHANGELOG:\s*(.+)", msg)
    changelog = m.group(1).strip() if m else ((msg.strip().splitlines() or ["(no changelog)"])[-1][:200])
    req = re.search(r"INTEGRATOR REQUEST:\s*(.+)", msg)
    if kept:
        git("add", "-A", cwd=wt)
        git("commit", "-m", f"gauntlet({lane}) r{rnd}: {changelog}"[:300], cwd=wt)
    log(f"lane {lane} kept={len(kept)} dropped={dropped} :: {changelog}")
    return {"changelog": changelog, "kept": kept, "dropped": dropped, "request": req.group(1).strip() if req else None}

def finalize_inplace(rnd, msgs):
    """Single-worktree mode: builders edited their own files directly in ROOT. Commit each lane's owned files
    separately (so a lane can be reverted alone); report and restore anything no lane owns."""
    changed = [l[2:].strip().strip('"') for l in git("status", "--porcelain", "-uall").splitlines()]
    changed = [p for p in changed if not p.startswith(("gauntlet-runs/", "refs/", "logs/", "Builds/"))]
    res, claimed = {}, set()
    for lane in LANES["lanes"]:
        mine = [p for p in changed if owned_inplace(lane, p)]
        claimed |= set(mine)
        msg = msgs.get(lane, "")
        m = re.search(r"CHANGELOG:\s*(.+)", msg); changelog = m.group(1).strip() if m else "(no changelog)"
        req = re.search(r"INTEGRATOR REQUEST:\s*(.+)", msg)
        sha = None
        if mine:
            git("add", "-A", "--", *mine)
            git("commit", "-m", f"gauntlet({lane}) r{rnd}: {changelog}"[:300], "--", *mine)
            sha = git("rev-parse", "HEAD")
        res[lane] = {"changelog": changelog, "kept": mine, "dropped": [], "request": req.group(1).strip() if req else None, "sha": sha}
        log(f"lane {lane} committed {len(mine)} files :: {changelog}")
    stray = [p for p in changed if p not in claimed]
    if stray: log("UNOWNED changes left uncommitted for review:", stray)
    return res

def owned_inplace(lane, path):
    cfg = LANES["lanes"][lane]
    if any(path.startswith(l) for l in LANES["locked"]): return False
    base = path[:-5] if path.endswith(".meta") else path
    if base in cfg["owns"]: return True
    name = Path(base).name
    return path.startswith("unity/Assets/Game/") and (name.startswith(f"{lane}_") or name.startswith(lane.capitalize()))

def run_builder(lane, st, shots_dir, rnd):
    """Codex builder: persistent thread per lane, resumed every round."""
    L = st["lanes"][lane]
    feedback, errs = lane_feedback(L)
    prompt = builder_prompt(lane, L["thread"] is None, shots_dir, feedback, errs)
    imgs = [shots_dir / f"{s}.png" for s in LANES["lanes"][lane]["shots"] if (shots_dir / f"{s}.png").exists()]
    out = RUNS / "builders" / f"r{rnd:03d}-{lane}.txt"; out.parent.mkdir(parents=True, exist_ok=True)
    log(f"builder {lane} start ({'resume' if L['thread'] else 'new thread'})")
    rc, thread, so, se = codex(prompt, cwd=lane_wt(lane), images=imgs, out=out, resume=L["thread"], write=True, timeout=5400)
    if thread and not L["thread"]: L["thread"] = thread
    (RUNS / "builders" / f"r{rnd:03d}-{lane}.jsonl").write_text(so, encoding="utf-8")
    msg = out.read_text(encoding="utf-8", errors="replace") if out.exists() else ""
    return finalize_lane(lane, rnd, msg) | {"rc": rc}

def cmd_prep(first, inplace=False):
    """External builders (e.g. Claude subagents): reset lane worktrees to HEAD and write each lane's prompt."""
    st = load_state(); rnd = st["round"] + 1
    prev = st["rounds"][-1] if st["rounds"] else None
    shots = Path(prev["shots"]) if prev else RUNS / "shots" / "r000"
    base = git("rev-parse", "HEAD")
    d = RUNS / "prompts"; d.mkdir(parents=True, exist_ok=True)
    for lane, L in st["lanes"].items():
        if L["status"] != "running": continue
        wt = ROOT if inplace else ensure_worktree(lane, base)
        feedback, errs = lane_feedback(L)
        body = builder_prompt(lane, first, shots, feedback, errs)
        body = body.replace("You cannot run Unity here", (f"Work directly in {ROOT}; other lanes edit their own files there in parallel, so touch ONLY your owned files. You cannot run Unity here" if inplace else f"Your git worktree is {wt} (edit files ONLY under that path, never under {ROOT}). You cannot run Unity here"))
        body += f"\nWrite that final CHANGELOG line also to {RUNS / 'builders' / f'r{rnd:03d}-{lane}.txt'}. Do not commit; the integrator commits."
        (d / f"r{rnd:03d}-{lane}.md").write_text(body, encoding="utf-8")
        print(d / f"r{rnd:03d}-{lane}.md")

# ------------------------------------------------------------------ round

def revert(sha, inplace):
    if inplace: git("revert", "--no-edit", sha)
    else: git("revert", "-m", "1", "--no-edit", sha)

def lane_of_error(err):
    for lane, cfg in LANES["lanes"].items():
        for p in cfg["owns"]:
            if p.replace("unity/", "") in err: return lane
        m = re.match(r"Assets/\S*?/([^/(]+)\(", err)
        if m and (m.group(1).startswith(lane + "_") or m.group(1).startswith(lane.capitalize())): return lane
    return None

def do_round(external=False, inplace=False):
    st = load_state()
    rnd = st["round"] + 1
    prev = st["rounds"][-1] if st["rounds"] else None
    base_shots = Path(prev["shots"]) if prev else RUNS / "shots" / "r000"
    if not base_shots.exists():
        ok, errs = build_shots("build-r000.log")
        if not ok: raise SystemExit("baseline build failed:\n" + "\n".join(errs))
        base_shots, _ = capture("r000")
    active = [l for l, v in st["lanes"].items() if v["status"] == "running"]
    if not active: log("all lanes beat the bar"); return
    base = git("rev-parse", "HEAD")
    log(f"=== ROUND {rnd} lanes={active} base={base[:8]}")
    if inplace:
        msgs = {}
        for lane in active:
            f = RUNS / "builders" / f"r{rnd:03d}-{lane}.txt"
            msgs[lane] = f.read_text(encoding="utf-8", errors="replace") if f.exists() else ""
        bres = finalize_inplace(rnd, msgs)
    elif external:
        # Builders already ran in the lane worktrees (prepared by `prep`); just enforce ownership + commit.
        bres = {}
        for lane in active:
            f = RUNS / "builders" / f"r{rnd:03d}-{lane}.txt"
            bres[lane] = finalize_lane(lane, rnd, f.read_text(encoding="utf-8", errors="replace") if f.exists() else "")
    else:
        for lane in active: ensure_worktree(lane, base)
        with cf.ThreadPoolExecutor(len(active)) as ex:
            bres = dict(zip(active, ex.map(lambda l: run_builder(l, st, base_shots, rnd), active)))
    save_state(st)

    merges = {}
    for lane in active:
        if inplace:
            if bres[lane].get("sha"): merges[lane] = bres[lane]["sha"]
            continue
        if not bres[lane]["kept"]: continue
        r = sh(["git", "merge", "--no-ff", "-m", f"gauntlet: merge {lane} r{rnd}", f"gauntlet/{lane}"], check=False)
        if r.returncode != 0:
            sh(["git", "merge", "--abort"], check=False); log("merge conflict, skipping", lane); continue
        merges[lane] = git("rev-parse", "HEAD")

    compile_errors = {}
    ok, errs = build_shots(f"build-r{rnd:03d}.log")
    attempts = 0
    while not ok and attempts < 3:
        attempts += 1
        guilty = {lane_of_error(e) for e in errs} - {None}
        if not guilty: guilty = set(merges)  # unattributable: back out everything this round
        for lane in guilty:
            compile_errors[lane] = [e for e in errs if lane_of_error(e) in (lane, None)]
            if lane in merges:
                revert(merges.pop(lane), inplace); log("reverted (compile)", lane)
        ok, errs = build_shots(f"build-r{rnd:03d}-retry{attempts}.log")
    if not ok: raise SystemExit("build still failing after reverts:\n" + "\n".join(errs))

    shots_dir, _ = capture(f"r{rnd:03d}")
    with cf.ThreadPoolExecutor(len(active)) as ex:
        jres = dict(zip(active, ex.map(lambda l: judge_lane(l, shots_dir, base_shots if l in merges else None, rnd), active)))

    summary = {"round": rnd, "shots": str(shots_dir), "base": base, "at": dt.datetime.now().isoformat(timespec="seconds"), "lanes": {}}
    for lane in active:
        j = jres[lane]
        regressed = bool(j.get("regress")) and lane in merges
        if regressed:
            revert(merges.pop(lane), inplace); log("reverted (regression)", lane)
        L = st["lanes"][lane]
        if j["beats_bar"] and not regressed:
            L["wins"] += 1
            L["status"] = "won"
        entry = {"round": rnd, "changelog": bres[lane]["changelog"], "merged": lane in merges, "regressed": regressed,
                 "compile_errors": compile_errors.get(lane), "dropped": bres[lane]["dropped"], "request": bres[lane]["request"], "judge": j}
        L["history"].append(entry)
        summary["lanes"][lane] = {k: entry[k] for k in ("changelog", "merged", "regressed")} | {
            "score": {s: f"{v['ref_wins']}/{v['ref_total']}" for s, v in j["shots"].items()}, "beats_bar": j["beats_bar"]}
        log(f"{lane}: {summary['lanes'][lane]}")
    st["round"] = rnd
    st["rounds"].append(summary)
    save_state(st)
    log(f"=== ROUND {rnd} done")

# ------------------------------------------------------------------ refs

def cmd_refs(a):
    raw = REFS / "raw"; raw.mkdir(parents=True, exist_ok=True)
    out = REFS / a.tag; out.mkdir(parents=True, exist_ok=True)
    vid = raw / f"{a.id}_{a.start}_{a.end}.mp4"
    if not vid.exists():
        sh(["yt-dlp", "-f", "bv*[height<=1080][ext=mp4]/bv*[height<=1080]/b", "--no-playlist", "--download-sections", f"*{a.start}-{a.end}",
            "--force-keyframes-at-cuts", "-o", str(vid), f"https://www.youtube.com/watch?v={a.id}"], timeout=900)
    crop = ""
    cd = sh(["ffmpeg", "-hide_banner", "-i", str(vid), "-vf", "cropdetect=24:2:0", "-frames:v", "240", "-f", "null", "-"], check=False).stderr
    m = re.findall(r"crop=(\d+:\d+:\d+:\d+)", cd)
    if m: crop = f"crop={m[-1]},"
    sh(["ffmpeg", "-hide_banner", "-y", "-i", str(vid), "-vf", f"{crop}fps=1/{a.every}", str(out / f"{a.id}_{a.start}_%03d.png")])
    print("frames ->", out)

def cmd_sheet(a):
    from PIL import Image, ImageDraw
    files = ref_pool(a.tag) if not a.dir else sorted(Path(a.dir).glob("*.png"))
    if not files: return print("no images")
    tw, th, cols = 240, 420, 8
    rows = (len(files) + cols - 1) // cols
    sheet = Image.new("RGB", (cols * tw, rows * (th + 18)), (10, 10, 10))
    d = ImageDraw.Draw(sheet)
    for i, f in enumerate(files):
        im = Image.open(f).convert("RGB"); im.thumbnail((tw, th))
        x, y = (i % cols) * tw, (i // cols) * (th + 18)
        sheet.paste(im, (x + (tw - im.width) // 2, y)); d.text((x + 3, y + th + 2), f"{i}:{f.stem[-22:]}", fill=(230, 230, 230))
    dst = RUNS / f"sheet-{a.tag or Path(a.dir).name}.jpg"; RUNS.mkdir(exist_ok=True)
    sheet.save(dst, quality=85); print(dst)

def main():
    p = argparse.ArgumentParser(); sp = p.add_subparsers(dest="cmd", required=True)
    c = sp.add_parser("capture"); c.add_argument("--tag", default="manual"); c.add_argument("--no-build", action="store_true")
    rr = sp.add_parser("round"); rr.add_argument("--external", action="store_true"); rr.add_argument("--inplace", action="store_true")
    pp = sp.add_parser("prep"); pp.add_argument("--first", action="store_true"); pp.add_argument("--inplace", action="store_true")
    r = sp.add_parser("refs"); r.add_argument("--id", required=True); r.add_argument("--tag", required=True)
    r.add_argument("--start", type=int, default=0); r.add_argument("--end", type=int, default=60); r.add_argument("--every", type=float, default=4)
    s = sp.add_parser("sheet"); s.add_argument("--tag"); s.add_argument("--dir")
    a = p.parse_args()
    if a.cmd == "capture":
        if not a.no_build:
            ok, errs = build_shots(f"build-{a.tag}.log")
            if not ok: raise SystemExit("\n".join(errs) or "build failed")
        capture(a.tag)
    elif a.cmd == "round": do_round(a.external, a.inplace)
    elif a.cmd == "prep": cmd_prep(a.first, a.inplace)
    elif a.cmd == "refs": cmd_refs(a)
    elif a.cmd == "sheet": cmd_sheet(a)

if __name__ == "__main__":
    main()
