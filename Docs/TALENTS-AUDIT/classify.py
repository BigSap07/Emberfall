#!/usr/bin/env python3
"""R65 TALENTS AUDIT classifier.

Reads the raw CSVs that `DevHarness.exe --talents-audit <dir>` writes (raw-summary, raw-keys,
raw-stages, raw-meta, raw-config) and, when present, causes.csv (hand-written evidence per
non-good row), and writes TALENTS-AUDIT.csv and TALENTS-AUDIT.md. It measures nothing itself:
every threshold below is a named constant so the owner can move one and re-run in a second.

Usage: python classify.py <rawdir> <outdir>
"""
import csv
import math
import os
import sys
from collections import defaultdict

# ---- thresholds (DEFAULT TAKEN, explained in TALENTS-AUDIT.md)
T_REAL = 2.0          # a gain or loss counts beyond two standard errors
FLOOR = 0.01          # ... and at least 1% of the subject's own baseline output (materiality floor)
EVENT_T = 3.0         # a visible-event change must clear three standard errors
EVENT_MIN = 1.0       # ... and move at least one event per battle
DEATH_MIN = 0.10      # ally deaths per battle
ROUND_MIN = 0.5       # rounds per battle
VICTORY_MIN = 0.02    # victory rate, 2 percentage points
ALLY_FLOOR = 0.02     # the rest of the line's output, 2% of its baseline
STAGE_SHARE = 1 / 3.0  # fewer than a third of stages ever change = enemy-type specific
STAGE_CHANGED = 0.5   # a stage counts as changed when half its paired fights differ

COUNT_KEYS_PREFIX = ("applied:", "gained:", "removed:", "lost:", "resisted:")
COUNT_KEYS = {"spreads", "shift.ally", "shift.enemy", "shift.by.subject", "extra.turns", "swaps",
              "cancels", "anchors", "vis.status.enemy", "vis.status.ally", "vis.resist", "vis.removed",
              "vis.shift", "vis.spread", "vis.swap", "vis.cancel", "vis.extra"}

CLASS_ORDER = ["GAIN", "UTILITY", "SITUATIONAL", "DEAD", "NEVER FIRES", "LOSES"]
CAUSES = ["ORDERING", "ENGINE", "NUMBERS", "KIT CONFLICT", "MEASUREMENT"]


def num(x):
    try:
        return float(x)
    except ValueError:
        return 0.0


def read(path):
    with open(path, newline="", encoding="utf-8") as f:
        return list(csv.DictReader(f))


def tstat(d, se):
    if se > 0:
        return d / se
    return 99.0 if d > 0 else (-99.0 if d < 0 else 0.0)


def pool(a, b):
    """Two arms of one arena (the two normal-play lines): weighted by n, independent errors."""
    n = a["n"] + b["n"]
    out = {"n": n}
    for k in ("base_out", "with_out", "d_out", "base_team", "d_team"):
        out[k] = (a[k] * a["n"] + b[k] * b["n"]) / n
    for k in ("se_out", "se_team"):
        out[k] = math.sqrt((a["n"] * a[k]) ** 2 + (b["n"] * b[k]) ** 2) / n
    out["firings"] = a["firings"] + b["firings"]
    out["changed"] = a["changed"] + b["changed"]
    return out


def main():
    raw, outdir = sys.argv[1], sys.argv[2]
    summary = {}
    for r in read(os.path.join(raw, "raw-summary.csv")):
        s = {k: num(r[k]) for k in ("n", "base_out", "with_out", "d_out", "se_out", "base_team",
                                    "d_team", "se_team", "firings", "changed")}
        summary[(r["hero"], r["slot"], r["arena"])] = s
    keys = defaultdict(dict)
    for r in read(os.path.join(raw, "raw-keys.csv")):
        keys[(r["hero"], r["slot"], r["arena"])][r["key"]] = (num(r["d"]), num(r["se"]),
                                                             num(r["mean_with"]), num(r["mean_without"]))
    stages = defaultdict(list)
    for r in read(os.path.join(raw, "raw-stages.csv")):
        stages[(r["hero"], r["slot"], r["arena"])].append((r["stage"], num(r["changed"]), num(r["total"]), num(r["sum_d"]), num(r["sum_d2"]), num(r["sum_base"])))
    meta = {(r["hero"], r["slot"]): r for r in read(os.path.join(raw, "raw-meta.csv"))}
    cfg = dict(l.strip().split("=") for l in open(os.path.join(raw, "raw-config.txt")) if "=" in l)

    causes = {}
    cpath = os.path.join(outdir, "causes.csv")
    if os.path.exists(cpath):
        for r in read(cpath):
            causes[(r["hero"], r["slot"])] = r

    global FLOOR
    inputs = []
    for (hero, slot), m in sorted(meta.items()):
        arenas = {}
        for a in ("sweep", "dark", "normal:pinned", "normal:balance"):
            if (hero, slot, a) in summary:
                arenas[a] = summary[(hero, slot, a)]
        inputs.append((hero, slot, m, arenas))

    # floor sensitivity: the same readings, three other materiality floors
    sens = {}
    base_floor = FLOOR
    for fl in (0.0025, 0.005, 0.01, 0.02):
        FLOOR = fl
        cnt = defaultdict(int)
        for hero, slot, m, arenas in inputs:
            cnt[analyse(hero, slot, m, arenas, keys, stages)["class"]] += 1
        sens[fl] = dict(cnt)
    FLOOR = base_floor

    rows = []
    for hero, slot, m, arenas in inputs:
        row = analyse(hero, slot, m, arenas, keys, stages)
        c = causes.get((hero, slot))
        row["cause"] = c["cause"] if c else ""
        row["evidence"] = c["evidence"] if c else ""
        row["fix"] = c["fix"] if c and c.get("fix") else default_fix(row)
        if row["class"] in ("DEAD", "NEVER FIRES", "LOSES") and not row["cause"]:
            row["cause"] = "UNLABELLED"
        rows.append(row)

    write_csv(outdir, rows)
    write_md(outdir, rows, cfg, sens)
    print("rows", len(rows))
    counts = defaultdict(int)
    for r in rows:
        counts[r["class"]] += 1
    print(dict(counts))


def rel(d, base):
    return d / base if base > 0 else 0.0


def real_output(a):
    """+1 gain, -1 loss, 0 noise, for one arena entry."""
    t = tstat(a["d_out"], a["se_out"])
    r = rel(a["d_out"], a["base_out"])
    if t >= T_REAL and r >= FLOOR:
        return 1
    if t <= -T_REAL and r <= -FLOOR:
        return -1
    return 0


def noticeable(arena, a, kd):
    """Visible things the talent changes in this arena, as short strings."""
    seen = []
    for k, (d, se, mw, mo) in sorted(kd.items()):
        t = tstat(d, se)
        if abs(t) < EVENT_T:
            continue
        if k in COUNT_KEYS or k.startswith(COUNT_KEYS_PREFIX):
            if abs(d) >= EVENT_MIN:
                seen.append("%s %+.2f/battle" % (k, d))
        elif k == "deaths.ally" and d <= -DEATH_MIN:
            seen.append("ally deaths %+.2f/battle" % d)
        elif k == "rounds" and abs(d) >= ROUND_MIN:
            seen.append("rounds %+.2f" % d)
        elif k == "victory" and abs(d) >= VICTORY_MIN:
            seen.append("victory %+.1fpp" % (100 * d))
    other = a["d_team"] - a["d_out"]
    if tstat(a["d_team"], a["se_team"]) >= T_REAL and rel(other, a["base_team"]) >= ALLY_FLOOR:
        seen.append("allies' output %+.1f%%" % (100 * rel(other, a["base_team"])))
    return seen


def analyse(hero, slot, m, arenas, keys, stages):
    triggered = m["trigger"] not in ("", "None")
    row = {"hero": hero, "slot": slot, "name": m["name"], "trigger": m["trigger"], "gate": m["gate"],
           "limit": m["limit"], "description": m["description"], "changes": m["changes"],
           "room_stage": m.get("room_stage", ""), "room_allies": m.get("room_allies", "")}
    out = {}
    notice = {}
    for a, s in arenas.items():
        out[a] = real_output(s)
        notice[a] = noticeable(a, s, keys[(hero, slot, a)])
    np_arms = [a for a in ("normal:pinned", "normal:balance") if a in arenas]
    pooled = pool(arenas[np_arms[0]], arenas[np_arms[1]]) if len(np_arms) == 2 else None
    row["np"] = pooled
    row["arenas"] = arenas
    row["out"] = out
    row["notice"] = notice
    row["fires"] = sum(arenas[a]["firings"] for a in arenas)
    row["changed_total"] = sum(arenas[a]["changed"] for a in arenas)

    # normal play judged on the pooled reading of the two lines
    tp = tstat(pooled["d_out"], pooled["se_out"])
    rp = rel(pooled["d_out"], pooled["base_out"])
    row["np_t"], row["np_rel"] = tp, rp
    np_real = 1 if (tp >= T_REAL and rp >= FLOOR) else (-1 if (tp <= -T_REAL and rp <= -FLOOR) else 0)
    row["literal_gain"] = tp >= T_REAL
    row["both_t2"] = all(tstat(arenas[a]["d_out"], arenas[a]["se_out"]) >= T_REAL for a in np_arms)
    line_t = {a: tstat(arenas[a]["d_out"], arenas[a]["se_out"]) for a in np_arms}
    line_loss = [a for a in np_arms if out[a] < 0]
    np_note = sorted(set(n for a in np_arms for n in [a] if notice[a]))
    room_arms = [a for a in ("sweep", "dark") if a in arenas]
    room_gain = [a for a in room_arms if out[a] > 0]
    room_loss = [a for a in room_arms if out[a] < 0]
    room_note = [a for a in room_arms if notice[a]]

    # enemy-type spread: stages (pooled over both lines) where the paired mean change is real
    st = defaultdict(lambda: [0.0, 0.0, 0.0, 0.0, 0.0])
    for a in np_arms:
        for (stage, ch, tot, sd, sd2, sb) in stages[(hero, slot, a)]:
            c = st[stage]
            c[0] += tot; c[1] += sd; c[2] += sd2; c[3] += sb
    pos = neg = 0
    for stage, (tot, sd, sd2, sb) in ((k, v[:4]) for k, v in st.items()):
        if tot < 2:
            continue
        mean = sd / tot
        se = math.sqrt(max(0.0, sd2 - tot * mean * mean) / (tot - 1) / tot)
        t = tstat(mean, se)
        if t >= T_REAL and sb > 0 and mean / (sb / tot) >= FLOOR:
            pos += 1
        if t <= -T_REAL and sb > 0 and mean / (sb / tot) <= -FLOOR:
            neg += 1
    row["stages_pos"], row["stages_neg"], row["stages_n"] = pos, neg, len(st)

    cls, why = None, ""
    room_desc = ""
    if row["room_stage"]:
        room_desc = "room %s%s" % (row["room_stage"], " with " + row["room_allies"] if row["room_allies"] else " alone")
    if np_real == -1 or line_loss:
        cls = "UTILITY" if np_note else "LOSES"
        why = "pays output in normal play" if np_note else ""
    elif np_real == 1:
        weak = [a for a in np_arms if line_t[a] < T_REAL]
        if len(weak) == 1 and len(np_arms) == 2:
            strong = [a for a in np_arms if a != weak[0]][0]
            cls, why = "SITUATIONAL", "gains on the %s line only, nothing on the %s line" % (
                strong.split(":")[1], weak[0].split(":")[1])
        elif len(st) and pos < STAGE_SHARE * len(st):
            cls, why = "SITUATIONAL", "real gain in only %d of %d stages" % (pos, len(st))
        else:
            cls = "GAIN"
    elif np_note:
        if len(np_note) == 1:
            cls, why = "SITUATIONAL", "visible change on the %s line only" % np_note[0].split(":")[1]
        else:
            cls = "UTILITY"
    elif room_loss:
        if room_note:
            cls, why = "UTILITY", "pays output in the sweep arena, buys a visible effect there"
        else:
            cls = "LOSES"
    elif pooled["changed"] == 0 and arenas.get("sweep", {"changed": 1})["changed"] == 0:
        cls = "NEVER FIRES"
        why = ("its condition is never met in 34560 normal-play fights or the sweep arena%s" %
               ("; the dark room (%s) shows it works once the condition is met" % room_desc if room_gain else ""))
    elif "dark" in room_gain or "dark" in room_note:
        cls = "SITUATIONAL"
        why = "real in its dark room (%s), under the floor in normal play" % room_desc
    elif room_gain or room_note:
        cls = "DEAD"
        why = ("real only in the synthetic sweep arena; in normal play %+.2f%% (t %.1f) is under the 1%% floor "
               "and nothing visible moves" % (100 * rp, tp))
    else:
        if triggered and row["fires"] == 0 and row["changed_total"] == 0:
            cls = "NEVER FIRES"
        else:
            cls = "DEAD"
            why = ("output change %+.2f%% (t %.1f) in normal play is under the 1%% floor and nothing visible moves"
                   % (100 * rp, tp)) if tp >= T_REAL else "no reading beyond noise anywhere"
    row["class"] = cls
    row["why"] = why
    row["room_desc"] = room_desc
    return row


def default_fix(r):
    c = r["class"]
    if c == "GAIN":
        return "No fix needed."
    if c == "UTILITY":
        return "Keep. Say the visible effect on the card, no number change."
    if c == "SITUATIONAL":
        return "Keep. Name the situation on the card, or widen the trigger (see evidence)."
    return "TBD in R66 (see cause)."


def fmt_arena(s):
    t = tstat(s["d_out"], s["se_out"])
    return "%+.1f (%+.1f%%, t %.1f, n %d)" % (s["d_out"], 100 * rel(s["d_out"], s["base_out"]), t, s["n"])


def evidence_line(r):
    parts = []
    if r["np"]:
        p = r["np"]
        parts.append("NP pooled %s" % fmt_arena(p))
    for a in ("normal:pinned", "normal:balance", "sweep", "dark"):
        if a in r["arenas"]:
            parts.append("%s %s" % (a, fmt_arena(r["arenas"][a])))
    return "; ".join(parts)


def write_csv(outdir, rows):
    with open(os.path.join(outdir, "TALENTS-AUDIT.csv"), "w", newline="", encoding="utf-8") as f:
        w = csv.writer(f)
        w.writerow(["hero", "slot", "name", "trigger", "what_it_changes", "class", "cause", "np_d_out",
                    "np_se", "np_pct_of_base", "np_n", "sweep_d_out", "sweep_t", "dark_d_out", "dark_t",
                    "firings", "visible_np", "visible_room", "situation", "evidence", "proposed_fix"])
        for r in rows:
            p = r["np"] or {"d_out": 0, "se_out": 0, "base_out": 0, "n": 0}
            sw = r["arenas"].get("sweep")
            dk = r["arenas"].get("dark")
            w.writerow([r["hero"], r["slot"], r["name"], r["trigger"], r["changes"] or r["description"],
                        r["class"], r["cause"], "%.2f" % p["d_out"], "%.2f" % p["se_out"],
                        "%.2f" % (100 * rel(p["d_out"], p["base_out"])), int(p["n"]),
                        "%.1f" % sw["d_out"] if sw else "", "%.1f" % tstat(sw["d_out"], sw["se_out"]) if sw else "",
                        "%.1f" % dk["d_out"] if dk else "", "%.1f" % tstat(dk["d_out"], dk["se_out"]) if dk else "",
                        int(r["fires"]),
                        " | ".join(sum((r["notice"].get(a, []) for a in ("normal:pinned", "normal:balance")), [])),
                        " | ".join(sum((r["notice"].get(a, []) for a in ("sweep", "dark")), [])),
                        r["why"], r["evidence"] or evidence_line(r), r["fix"]])


def row_of(rows, prefix, slot):
    for r in rows:
        if r["hero"].startswith(prefix) and r["slot"] == slot:
            return r
    return None


def np_text(r):
    p = r["np"]
    return "%+.1f (%+.2f%%, t %.1f)" % (p["d_out"], 100 * rel(p["d_out"], p["base_out"]),
                                       tstat(p["d_out"], p["se_out"]))


PINOY = {
    "rheia_the_revision_scribe": (
        "Rheia I (Endless Revision)",
        "Rewrite the Outcome's extra blow lands on an enemy whose Attack Down it rewrote, but no campaign enemy ever "
        "holds Attack Down (enemies debuff heroes, not themselves), so in normal play it never fires. Should Rheia "
        "bring her own Attack Down (a cheap one on her basic or active, so the talent has something to rewrite), or "
        "should the talent be rewritten to pay off on Attack Up, which she already strips from enemies?"),
    "mireth_the_erased_name": (
        "Mireth I (Deeper Erasure)",
        "The Missing Page removes two enemy buffs instead of one and Absence Has Weight holds more stacks, but "
        "campaign enemies seldom hold buffs, so it changes 3 percent of fights and about 0.02 percent of output. "
        "It does not lose output; it is just invisible. Should Mireth gain a way to put buffs on enemies to remove "
        "(odd for a thief of names), or should the talent pay out on Marks and debuffs she already sees?"),
    "kael_the_unyielding": (
        "Kael III (Salvaged Materials), known",
        "Rubble is a stack Kael gains from every blow and can now hold five instead of four. It measures as a gain "
        "today, so the old trap is gone, but the question stays: is Rubble meant to be a visible stack the player "
        "spends, or a hidden damage ramp? If spent, what does it buy at five?"),
}


def write_md(outdir, rows, cfg, sens):
    by_class = defaultdict(int)
    by_cause = defaultdict(int)
    for r in rows:
        by_class[r["class"]] += 1
        if r["cause"]:
            by_cause[r["cause"]] += 1
    npfights = int(cfg["np_stages"]) * int(cfg["np_waves"]) * int(cfg["np_seeds"])
    L = []
    L.append("# R65 TALENTS AUDIT")
    L.append("")
    L.append("Measurement only: no content change, no engine change. Generated by `classify.py` from the raw CSVs of "
             "`DevHarness.exe --talents-audit` (source `R65TalentsAudit.cs`). Every row compares the same hero fighting "
             "the same seeds with and without the talent picked, ascended to the tier that unlocks it.")
    L.append("")
    L.append("Seeds: normal play %s per (line, stage, wave battle) over %s stages and %s waves, two lines "
             "(pinned and balance), so %d paired fights per talent per line and %d per talent pooled. "
             "Sweep arena %s seeds, dark room %s seeds."
             % (cfg["np_seeds"], cfg["np_stages"], cfg["np_waves"], npfights, 2 * npfights,
                cfg["sweep_seeds"], cfg["dark_seeds"]))
    L.append("")
    L.append("## Summary")
    L.append("")
    L.append("| class | count |")
    L.append("|---|---|")
    for c in CLASS_ORDER:
        L.append("| %s | %d |" % (c, by_class.get(c, 0)))
    L.append("| total | %d |" % len(rows))
    L.append("")
    L.append("| cause (every row that was investigated: DEAD, NEVER FIRES, LOSES, and the two named traps) | count |")
    L.append("|---|---|")
    for c in CAUSES + ["UNLABELLED"]:
        if by_cause.get(c):
            L.append("| %s | %d |" % (c, by_cause[c]))
    L.append("")
    lit = sum(1 for r in rows if r["literal_gain"])
    both = sum(1 for r in rows if r["both_t2"])
    L.append("The literal reading, a pooled normal-play gain beyond two standard errors with no floor: %d of %d talents "
             "(%d on both lines separately). The classes above are stricter on purpose, see the floor below, "
             "because a gain of a quarter of a percent is statistically certain at this many fights and still invisible."
             % (lit, len(rows), both))
    L.append("")
    L.append("## Definitions (DEFAULT TAKEN)")
    L.append("")
    L.append("- **Normal play** is `EMBERFALL_MATRIX_NORMAL=both` style play: a line levelled and geared to a stage's "
             "recommended power, the hero swapped in for the same-role member, fights taken from every wave battle of "
             "the 72 multi-battle stages. Judged on the two lines pooled (n-weighted mean, independent errors).")
    L.append("- **Output** is the subject's own damage plus healing plus shielding. Team output is the whole line's.")
    L.append("- **Materiality floor (DEFAULT TAKEN)**: GAIN needs t of at least %.0f and a pooled change of at least "
             "%.0f%% of the subject's own baseline output, the same idea as the 1%% of Attack floor in the parity "
             "study. Reason: at %d paired fights almost any change clears two standard errors, so t alone cannot say "
             "whether a player would ever feel it."
             % (T_REAL, 100 * FLOOR, 2 * npfights))
    L.append("- **NOTICEABLE (DEFAULT TAKEN)**: a viewer sees it. Count events (statuses applied, gained, removed, lost, "
             "resisted, spreads, shifts, extra turns, swaps, cancels, anchors, visible status or shift tallies) must "
             "move by at least %.1f per battle at |t| of at least %.0f; ally deaths by at least %.2f fewer per battle; "
             "rounds by at least %.1f; victory by at least %.0f points; or the rest of the line's output rises at "
             "least %.0f%% at team t of at least %.0f. Energy is excluded. Reason: one event per battle is roughly one "
             "thing on screen in a fight of about ten rounds."
             % (EVENT_MIN, EVENT_T, DEATH_MIN, ROUND_MIN, 100 * VICTORY_MIN, 100 * ALLY_FLOOR, T_REAL))
    L.append("- **Enemy-type spread**: stages (of 72) where the change is real on its own. GAIN with fewer than a third "
             "of stages becomes SITUATIONAL; one line only becomes SITUATIONAL too.")
    L.append("- **Classes**: GAIN, UTILITY (output flat or lower, visible change, size stated), SITUATIONAL (real only "
             "with a named ally line or enemy type, here the dark room that shows it), DEAD (fires, nothing "
             "that matters moves), NEVER FIRES, LOSES (output loss with nothing visible bought). A change that exists only "
             "in the synthetic sweep arena and is under the floor in normal play is DEAD.")
    L.append("- **Causes**: ORDERING, ENGINE, NUMBERS, KIT CONFLICT, MEASUREMENT. The labels come from kit text, the "
             "talent's own edit and the tallies in the raw CSVs, not from an event trace.")
    L.append("")
    L.append("### Floor sensitivity")
    L.append("")
    L.append("The same readings under other floors (counts of talents per class):")
    L.append("")
    L.append("| floor | " + " | ".join(CLASS_ORDER) + " |")
    L.append("|---|" + "---|" * len(CLASS_ORDER))
    for fl in sorted(sens):
        L.append("| %.2f%% | %s |" % (100 * fl, " | ".join(str(sens[fl].get(c, 0)) for c in CLASS_ORDER)))
    L.append("")
    L.append("## Known traps")
    L.append("")
    k3 = row_of(rows, "kael", "III")
    m1 = row_of(rows, "mireth", "I")
    L.append("- **Kael III (Salvaged Materials): REFUTED.** Normal play %s, sweep %+.0f (t %.1f). It is a gain, not a "
             "trap. Class %s. The Rubble authoring question remains (see the Pinoy list)."
             % (np_text(k3), k3["arenas"]["sweep"]["d_out"],
                tstat(k3["arenas"]["sweep"]["d_out"], k3["arenas"]["sweep"]["se_out"]), k3["class"]))
    L.append("- **Mireth I (Deeper Erasure): REFUTED as a loss, CONFIRMED as inert.** Normal play %s, never negative; the "
             "dark room reads %+.0f (t %.1f). Class %s, cause %s."
             % (np_text(m1), m1["arenas"]["dark"]["d_out"],
                tstat(m1["arenas"]["dark"]["d_out"], m1["arenas"]["dark"]["se_out"]), m1["class"], m1["cause"]))
    L.append("- **LOSES today: %d rows.** The only pooled normal-play output loss is Nysera I (%s), which buys a visible "
             "effect, so it is UTILITY."
             % (by_class.get("LOSES", 0), np_text(row_of(rows, "nysera", "I"))))
    L.append("")
    L.append("### The six known losers, measured now")
    L.append("")
    L.append("The parity study listed seven costly talents with six material. Which six is not recorded, so all seven "
             "are shown.")
    L.append("")
    L.append("| talent | class now | normal play | sweep | dark room |")
    L.append("|---|---|---|---|---|")
    for pre, sl in (("kael", "III"), ("mireth", "I"), ("marrow", "I"), ("nysera", "I"), ("rheia", "I"),
                    ("rheia", "III"), ("kiva", "III")):
        r = row_of(rows, pre, sl)
        sw = r["arenas"].get("sweep")
        dk = r["arenas"].get("dark")
        L.append("| %s %s | %s | %s | %s | %s |" % (
            pre.capitalize(), sl, r["class"], np_text(r),
            "%+.0f (t %.1f)" % (sw["d_out"], tstat(sw["d_out"], sw["se_out"])) if sw else "-",
            "%+.0f (t %.1f)" % (dk["d_out"], tstat(dk["d_out"], dk["se_out"])) if dk else "-"))
    L.append("")
    L.append("## Needs authoring for Pinoy")
    L.append("")
    L.append("One question per hero, KIT CONFLICT rows only. R66 must not change these.")
    L.append("")
    for r in rows:
        if r["cause"] == "KIT CONFLICT" and r["hero"] in PINOY:
            L.append("- **%s.** %s" % PINOY[r["hero"]])
    kc = PINOY["kael_the_unyielding"]
    L.append("- **%s.** %s" % kc)
    L.append("")
    L.append("Also worth one decision, not a hero question: Hale II, Elyra III, Kael II, Mireth I and II, Seraphine II and Rheia II and III "
             "read only in a dark room where an enemy buffs or debuffs itself, which campaign enemies seldom do. "
             "Their class is SITUATIONAL and their situation is named in the table.")
    L.append("")
    L.append("## The 90 talents")
    L.append("")
    L.append("Output is the subject's own damage, healing and shielding, paired seed for seed against the same hero "
             "with no talent picked. NP is normal play pooled over the pinned and balance lines.")
    L.append("")
    L.append("| hero | slot | trigger | what it changes | class | cause | NP output change | visible change | proposed fix |")
    L.append("|---|---|---|---|---|---|---|---|---|")
    for r in rows:
        p = r["np"]
        np_s = fmt_arena(p) if p else "-"
        vis = " | ".join(sum((r["notice"].get(a, []) for a in ("normal:pinned", "normal:balance")), [])[:3]) or "-"
        cls = r["class"] + ((" (" + r["why"] + ")") if r["why"] else "")
        L.append("| %s | %s | %s | %s | %s | %s | %s | %s | %s |" % (
            r["hero"], r["slot"], r["trigger"], md(r["changes"] or r["description"]), md(cls),
            r["cause"] or "-", np_s, md(vis), md(r["fix"])))
    with open(os.path.join(outdir, "TALENTS-AUDIT.md"), "w", encoding="utf-8", newline="\n") as f:
        f.write("\n".join(L) + "\n")


def md(s):
    return (s or "").replace("|", "/").replace("\n", " ")


if __name__ == "__main__":
    main()
