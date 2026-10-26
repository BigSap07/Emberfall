#!/usr/bin/env python3
"""R76 ART IMPORT: copies the picked R74 and R75 icons and backdrops into Assets/Resources/Art/UIKit and writes
their .meta files by hand, the way Tools/uikit-import.py does, so the import settings are deterministic.

Every meta follows Tools/texture-import-policy.py: explicit Standalone BC7 and Android ASTC 4x4 entries (without them
DefaultTexturePlatform would ship the file as RGBA32), no mipmaps, bilinear, no power of two scaling. The icons are
256x256 and sit in the UIKit group (ceiling 2048, never resamples). The backdrops are 1024x576 and sit in
UIKit/bg (ceiling 1024, a group of its own in the policy script).

Inputs, outside the repo and only ever read: D:/Emberfall/ui-gen/picked_r74 and picked_r75. Never the raw folders:
the raw backdrops carry a watermark line in their last rows.

Re-runnable: it overwrites only what it wrote. Run:  python Tools/r76-art-import.py [--dry]
"""
import hashlib
import os
import re
import shutil
import struct
import sys

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
PICKED = r"D:\Emberfall\ui-gen"
DEST = os.path.join(ROOT, "Assets", "Resources", "Art", "UIKit")
TEMPLATE = os.path.join(DEST, "nav_relics.png.meta")
DRY = "--dry" in sys.argv

BC7 = 25
ASTC_4x4 = 48

# key (path under Resources/Art/UIKit without extension) -> source file. role_marksman comes from R75 (score 4),
# which beats the R74 pick (score 3); gale and tide keep their R74 picks (R75 found nothing better).
ICONS = {
    "plus_seat": "picked_r74/plus_seat.png",
    "order_idle": "picked_r74/order_idle.png",
    "offer_skin": "picked_r74/offer_skin.png",
    "offer_starter": "picked_r74/offer_starter.png",
    "road_banner": "picked_r74/road_banner.png",
    "portrait_frame": "picked_r74/portrait_frame.png",
    "role_marksman": "picked_r75/role_marksman.png",
}
BACKDROPS = {"bg/bg_" + a: "picked_r74/bg_%s.png" % a for a in ("ember", "tide", "verdant", "gale", "umbra", "lumen")}

FOLDER_META = """fileFormatVersion: 2
guid: {guid}
folderAsset: yes
DefaultImporter:
  externalObjects: {{}}
  userData:
  assetBundleName:
  assetBundleVariant:
"""


def guid_for(rel):
    return hashlib.md5(("emberfall/uikit/" + rel.replace("\\", "/")).encode("utf-8")).hexdigest()


def png_size(path):
    with open(path, "rb") as f:
        head = f.read(26)
    return struct.unpack(">II", head[16:24]), head[25]


def meta_for(template, guid, max_size, opaque):
    s = template
    s = re.sub(r"^guid: .*$", "guid: " + guid, s, count=1, flags=re.M)
    s = re.sub(r"maxTextureSize: \d+", "maxTextureSize: %d" % max_size, s)
    s = re.sub(r"(buildTarget: Android\n(?:    .*\n)*?    textureFormat: )\d+", r"\g<1>%d" % ASTC_4x4, s)
    s = re.sub(r"(buildTarget: Standalone\n(?:    .*\n)*?    textureFormat: )\d+", r"\g<1>%d" % BC7, s)
    if opaque:
        # A backdrop has no alpha channel: say so, so the importer does not look for one. alphaIsTransparency stays 1
        # like every other kit meta (UiKitChecks requires it; it does nothing to an image without alpha).
        s = re.sub(r"  alphaUsage: \d+", "  alphaUsage: 0", s)
    return s


def put(key, src_rel, max_size, opaque, template, expect):
    src = os.path.join(PICKED, src_rel.replace("/", os.sep))
    (w, h), ctype = png_size(src)
    if (w, h) != expect:
        raise SystemExit("%s is %dx%d, expected %dx%d" % (src, w, h, expect[0], expect[1]))
    if opaque and ctype != 2:
        raise SystemExit("%s has an alpha channel, expected RGB" % src)
    if not opaque and ctype != 6:
        raise SystemExit("%s has no alpha channel, expected RGBA" % src)
    dst = os.path.join(DEST, key.replace("/", os.sep) + ".png")
    print("%-22s %dx%d <- %s" % (key, w, h, src_rel))
    if DRY:
        return
    os.makedirs(os.path.dirname(dst), exist_ok=True)
    shutil.copyfile(src, dst)
    with open(dst + ".meta", "w", encoding="utf-8", newline="\n") as f:
        f.write(meta_for(template, guid_for(key + ".png"), max_size, opaque))


def main():
    with open(TEMPLATE, "r", encoding="utf-8") as f:
        template = f.read()
    for key, src in sorted(ICONS.items()):
        put(key, src, 2048, False, template, (256, 256))
    if not DRY:
        folder = os.path.join(DEST, "bg")
        os.makedirs(folder, exist_ok=True)
        with open(folder + ".meta", "w", encoding="utf-8", newline="\n") as f:
            f.write(FOLDER_META.format(guid=guid_for("bg")))
    for key, src in sorted(BACKDROPS.items()):
        put(key, src, 1024, True, template, (1024, 576))


if __name__ == "__main__":
    sys.exit(main())
