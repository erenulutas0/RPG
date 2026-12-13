"""Nix's bleed mark (docs/46 P5), packed from the owner's paintings (2026-12-13, image generation).

Tools/ArtReview/bleed_marks holds the seven paintings on one 128 x 128 canvas each: mark-1..3, one, two and three cuts
side by side, and drop-0..3, the droplet that leaves the mark at a tick - bud, release, fall, spark. This filters each
down to CELL texels, packs them on a sheet of their own, VFX_Skill_Bleed.png (the skill sheets' import), and writes the
two strips into SkillEffectArtSet.asset after _wardFlare, every other line kept (build_skill_vfx.write_fields).
BleedMarksView draws them.

Usage:
    python Tools/ArtReview/build_bleed_marks.py
"""
import os
from types import SimpleNamespace

import numpy as np
from PIL import Image

import build_skill_vfx as skill

SOURCE = os.path.join(os.path.dirname(os.path.abspath(__file__)), "bleed_marks")
NAME = "VFX_Skill_Bleed"
CELL = 48
# A canvas is .24 units: the three cuts some 31 pixels tall on a phone of 144 a unit, the single one 25.
TPU = CELL / 0.24


def cell(name):
    """A painting filtered down with its alpha premultiplied, a clear texel kept round it."""
    full = np.asarray(Image.open(os.path.join(SOURCE, name + ".png")).convert("RGBA"), np.float32) / 255.0
    full[..., :3] *= full[..., 3:]
    small = np.stack([np.asarray(Image.fromarray(full[..., c], "F").resize((CELL, CELL), Image.BOX)) for c in range(4)], -1)
    small[[0, -1], :] = 0
    small[:, [0, -1]] = 0
    return skill.to_image(small)


def main():
    # The mark stands on its pivot, under the cuts; the droplet hangs from its own, where the bud is.
    strips = [SimpleNamespace(name="bleedMarks", images=[cell(f"mark-{i}") for i in (1, 2, 3)], tpu=TPU, pivot=(0.5, 0.04)),
              SimpleNamespace(name="bleedDrop", images=[cell(f"drop-{i}") for i in range(4)], tpu=TPU, pivot=(0.5, 0.84))]
    sheet = skill.bleed(skill.pack(strips))
    png = os.path.join(skill.OUT_DIR, NAME + ".png")
    Image.fromarray(sheet, "RGBA").save(png, optimize=True)
    meta = png + ".meta"
    guid = skill.existing_guid(meta)
    skill.write(meta, skill.TEXTURE_META.format(guid=guid, sprite_id=skill.existing_sprite_id(meta), tpu=skill.number(TPU)))
    skill.write_fields(skill.ASSET_PATH, [(f"_{s.name}", f"  _{s.name}:\n" + skill.strip_yaml(s, guid, sheet, 4))
                                          for s in strips], after="_wardFlare")
    print(f"{NAME}.png {sheet.shape[1]}x{sheet.shape[0]}  ASTC 4x4 {skill.astc_bytes(sheet.shape[1], sheet.shape[0]) / 1024:.0f} KiB")


if __name__ == "__main__":
    main()
