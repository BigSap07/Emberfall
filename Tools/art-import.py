#!/usr/bin/env python3
"""ART IMPORT: copies every approved row of D:/Emberfall/ui-gen/REQUESTS.csv from ui-gen/picked/<batch>/<key>.png to
the row's target path and writes the .meta the way Tools/uikit-import.py does.

A target that already has a .meta keeps it (same guid, same settings): only the picture changes. A new UI kit piece
takes the settings of nav_relics (Sprite, single, no mipmaps, bilinear, BC7 on Windows, ASTC 4x4 on Android); a new
backdrop takes the settings of the ember backdrop (the Backgrounds group of Tools/texture-import-policy.py). No piece
here is a panel or a frame, so none needs a nine-slice border.

Inputs live outside the repo and are only ever read. Re-runnable.  Run:  python Tools/art-import.py [--dry]
"""
import csv
import hashlib
import os
import re
import shutil
import struct
import sys

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
UIGEN = r"D:\Emberfall\ui-gen"
KIT_TEMPLATE = os.path.join(ROOT, "Assets", "Resources", "Art", "UIKit", "nav_relics.png.meta")
BACKDROP_TEMPLATE = os.path.join(ROOT, "Assets", "Resources", "Backgrounds", "ember.png.meta")
DRY = "--dry" in sys.argv


def read_text(path):
    with open(path, "r", encoding="utf-8") as f:
        return f.read()


def png_head(path):
    with open(path, "rb") as f:
        head = f.read(26)
    return struct.unpack(">II", head[16:24]), head[25]


def meta_for(template, guid):
    return re.sub(r"^guid: .*$", "guid: " + guid, template, count=1, flags=re.M)


def put(row):
    src = os.path.join(UIGEN, "picked", row["batch"], row["key"] + ".png")
    target = row["target"]
    dst = os.path.join(ROOT, target.replace("/", os.sep))
    backdrop = row["kind"] == "backdrop"
    want = tuple(int(v) for v in row["size"].split("x"))
    if len(want) == 1:
        want = want * 2
    size, ctype = png_head(src)
    if size != want:
        raise SystemExit("%s is %dx%d, the row asks for %dx%d" % (src, size[0], size[1], want[0], want[1]))
    if ctype != (2 if backdrop else 6):
        raise SystemExit("%s has PNG color type %d, expected %s" % (src, ctype, "RGB" if backdrop else "RGBA"))
    keep = os.path.exists(dst + ".meta")
    print("%-30s %-5s %s <- picked/%s" % (row["key"], "swap" if keep else "new", target, row["batch"]))
    if DRY:
        return
    os.makedirs(os.path.dirname(dst), exist_ok=True)
    shutil.copyfile(src, dst)
    if keep:
        return
    if backdrop:
        template = read_text(BACKDROP_TEMPLATE)
        guid = hashlib.md5(("emberfall/backgrounds/" + os.path.basename(target)).encode("utf-8")).hexdigest()
    else:
        template = read_text(KIT_TEMPLATE)
        guid = hashlib.md5(("emberfall/uikit/" + target.split("Art/UIKit/")[1]).encode("utf-8")).hexdigest()
    with open(dst + ".meta", "w", encoding="utf-8", newline="\n") as f:
        f.write(meta_for(template, guid))


def main():
    with open(os.path.join(UIGEN, "REQUESTS.csv"), "r", encoding="utf-8-sig", newline="") as f:
        rows = [r for r in csv.DictReader(f) if r["status"] in ("approved", "imported") and r["batch"]]
    approved = [r for r in rows if r["status"] == "approved"]
    if not approved:
        print("nothing to import")
        return
    for row in approved:
        put(row)
    print("%d rows" % len(approved))


if __name__ == "__main__":
    sys.exit(main())
