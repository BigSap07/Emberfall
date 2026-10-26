#!/usr/bin/env python3
"""Offline measure of every idle sheet's real figure (R73). Not run at game time.

For each Assets/Resources/Sprites/Units/<sprite>_idle.png with its <sprite>_idle.json sidecar, reads the frames of the
sidecar's defaultAnimation (start..end), takes the union of the pixels whose alpha is above a small threshold, and
writes the figure's top, bottom, left and right margins as fractions of the frame cell into one generated file,
Assets/Resources/Sprites/Units/idle-fit.json. HeroIdleView reads that file (Resources next to the sidecars, so the one
loader path and the one folder serve both, and the sidecars stay untouched). A sprite missing from the file keeps the
sizing it had before.

Usage:
  python Tools/hero-idle-fit.py                 write idle-fit.json and print the table
  python Tools/hero-idle-fit.py --check         print the table, write nothing, exit 1 if the file is stale
Options: --tile-heights 285,216 (the portrait tile heights the table is printed for, canvas units).

Fill is the opaque figure's height as a share of the tile height. BEFORE is the R71 layout (the cell above the foot line
fills the tile height less a 14 unit margin each side); AFTER is the fit layout (see HeroIdlePick.FitLayout).
"""
import argparse
import json
import os
import sys

from PIL import Image

ALPHA_THRESHOLD = 16
OLD_MARGIN = 14.0
TARGET_FILL = 0.85
FOOT_PAD = 0.06

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
UNITS = os.path.join(ROOT, "Assets", "Resources", "Sprites", "Units")
OUT = os.path.join(UNITS, "idle-fit.json")


def measure(png_path, sidecar):
    cw = int(sidecar["frameWidth"])
    ch = int(sidecar["frameHeight"])
    cols = int(sidecar["sheet"]["cols"])
    anim = sidecar["defaultAnimation"]
    start = int(anim.get("start", 0))
    end = int(anim.get("end", start))
    alpha = Image.open(png_path).convert("RGBA").getchannel("A")
    mask = alpha.point(lambda v: 255 if v > ALPHA_THRESHOLD else 0)
    top, bottom, left, right = ch, -1, cw, -1
    for f in range(start, end + 1):
        col, row = f % cols, f // cols
        box = mask.crop((col * cw, row * ch, (col + 1) * cw, (row + 1) * ch)).getbbox()
        if box is None:
            continue
        left = min(left, box[0])
        top = min(top, box[1])
        right = max(right, box[2] - 1)
        bottom = max(bottom, box[3] - 1)
    if bottom < 0:
        return None
    return {
        "top": round(top / ch, 4),
        "bottom": round((ch - 1 - bottom) / ch, 4),
        "left": round(left / cw, 4),
        "right": round((cw - 1 - right) / cw, 4),
        "cell": [cw, ch],
        "frames": [start, end],
    }


def fills(m, foot, tile_h):
    """(fill before, fill after) of the opaque figure as a share of the tile height."""
    fig = 1.0 - m["top"] - m["bottom"]
    above_foot = 1.0 - foot
    before = fig * (tile_h - 2 * OLD_MARGIN) / (above_foot * tile_h) if above_foot > 0.05 else 0.0
    base = min(foot, m["bottom"]) if foot > 0 else m["bottom"]
    after = TARGET_FILL * fig / max(0.05, 1.0 - m["top"] - base)
    return before, after


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--check", action="store_true")
    ap.add_argument("--tile-heights", default="285,216")
    args = ap.parse_args()
    heights = [float(h) for h in args.tile_heights.split(",")]

    sprites = {}
    feet = {}
    for name in sorted(os.listdir(UNITS)):
        if not name.endswith("_idle.json"):
            continue
        sprite = name[:-len("_idle.json")]
        png = os.path.join(UNITS, sprite + "_idle.png")
        if not os.path.exists(png):
            print("skip (no png): " + sprite, file=sys.stderr)
            continue
        with open(os.path.join(UNITS, name), "r", encoding="utf-8") as fh:
            sidecar = json.load(fh)
        m = measure(png, sidecar)
        if m is None:
            print("skip (empty): " + sprite, file=sys.stderr)
            continue
        sprites[sprite] = m
        feet[sprite] = float(sidecar["defaultAnimation"].get("footFraction", -1.0))

    doc = {"version": 1, "alphaThreshold": ALPHA_THRESHOLD, "sprites": sprites}
    text = json.dumps(doc, indent=1, sort_keys=True) + "\n"

    print("sprite".ljust(34) + "cell".ljust(10) + "top".rjust(7) + "bottom".rjust(8) + "left".rjust(7) + "right".rjust(7)
          + "foot".rjust(7) + "".join(("  fill@%d b/a" % h).rjust(17) for h in heights))
    for sprite, m in sprites.items():
        foot = feet[sprite] if feet[sprite] >= 0 else m["bottom"]
        row = sprite.ljust(34) + ("%dx%d" % tuple(m["cell"])).ljust(10) + ("%.3f" % m["top"]).rjust(7) + (
            "%.3f" % m["bottom"]).rjust(8) + ("%.3f" % m["left"]).rjust(7) + ("%.3f" % m["right"]).rjust(7) + (
            "%.3f" % foot).rjust(7)
        for h in heights:
            b, a = fills(m, foot, h)
            row += ("  %.2f / %.2f" % (b, a)).rjust(17)
        print(row)

    if args.check:
        current = open(OUT, "r", encoding="utf-8").read() if os.path.exists(OUT) else ""
        if current != text:
            print("idle-fit.json is stale", file=sys.stderr)
            return 1
        return 0
    with open(OUT, "w", encoding="utf-8", newline="\n") as fh:
        fh.write(text)
    print("wrote " + OUT + " (%d sprites)" % len(sprites))
    return 0


if __name__ == "__main__":
    sys.exit(main())
