#!/usr/bin/env python3
"""
Generates VlcUpdater/Assets/app.ico and app-logo.png.
Style: fully flat. No gradient, shadow or gloss.

    pip install pillow numpy
    python tools/make_icons.py

All design knobs are the constants in the DESIGN block. Colors must match Theme/Tokens.xaml (brand orange).
Small sizes (<= 32 px) are drawn simpler (bolder arrow, no moon) so they stay readable.
"""
import io, struct, sys
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageChops

# ------------------------------ DESIGN ------------------------------
BG_TOP, BG_BOTTOM = (255, 136, 0), (255, 136, 0)       # one flat brand orange
GLYPH_TOP, GLYPH_BOTTOM = (255, 255, 255), (255, 255, 255)
SQUIRCLE_POWER = 4.0                                  # 2 = circle, higher = squarer
SIZES = [16, 20, 24, 32, 40, 48, 64, 128, 256]
HI = 2048                                             # supersampled working canvas
OUT = Path(__file__).resolve().parent.parent / "VlcUpdater" / "Assets"
# --------------------------------------------------------------------

def vgrad(top, bottom, size):
    t = np.linspace(0, 1, size)[:, None, None]
    a = np.array(top, float)[None, None, :]; b = np.array(bottom, float)[None, None, :]
    row = a * (1 - t) + b * t
    return np.repeat(row, size, axis=1)

def squircle_mask(size, scale):
    ys, xs = np.mgrid[0:size, 0:size].astype(float)
    c = (size - 1) / 2; r = size / 2 * scale
    v = (np.abs(xs - c) / r) ** SQUIRCLE_POWER + (np.abs(ys - c) / r) ** SQUIRCLE_POWER
    # soft edge of ~1.2 px at HI res, so downsampling gives clean anti-aliasing
    return Image.fromarray((np.clip((1 - v) * r * 0.9, 0, 1) * 255).astype(np.uint8), "L")

def rounded(mask, radius):
    """Round the corners of a hard mask: blur then threshold."""
    m = mask.filter(ImageFilter.GaussianBlur(radius))
    return m.point(lambda p: 255 if p > 127 else 0)

def glyph_mask(size, simple):
    m = Image.new("L", (size, size), 0); d = ImageDraw.Draw(m)
    s = size / 1024
    if simple:   # bolder, fills more of the tile
        shaft = (512 - 120, 190, 512 + 120, 520); head = [(512 - 290, 480), (512 + 290, 480), (512, 760)]; tray = (222, 815, 802, 905)
    else:
        shaft = (512 - 92, 215, 512 + 92, 520); head = [(512 - 245, 490), (512 + 245, 490), (512, 715)]; tray = (262, 775, 762, 840)
    d.rectangle([v * s for v in shaft], fill=255)
    d.polygon([(x * s, y * s) for x, y in head], fill=255)
    arrow = rounded(m, 20 * s)
    t = Image.new("L", (size, size), 0)
    ImageDraw.Draw(t).rounded_rectangle([v * s for v in tray], radius=(tray[3] - tray[1]) / 2 * s, fill=255)
    return ImageChops.lighter(arrow, t)

def moon_mask(size):
    s = size / 1024
    m = Image.new("L", (size, size), 0); d = ImageDraw.Draw(m)
    cx, cy, r = 790, 232, 58
    d.ellipse([(cx - r) * s, (cy - r) * s, (cx + r) * s, (cy + r) * s], fill=255)
    cut = Image.new("L", (size, size), 0)
    ImageDraw.Draw(cut).ellipse([(cx + 22 - r * .86) * s, (cy - 14 - r * .86) * s, (cx + 22 + r * .86) * s, (cy - 14 + r * .86) * s], fill=255)
    return ImageChops.subtract(m, cut)

def paint(layer_mask, top, bottom, size):
    rgb = Image.fromarray(vgrad(top, bottom, size).astype(np.uint8), "RGB")
    out = rgb.convert("RGBA"); out.putalpha(layer_mask); return out

def master(size_px):
    """One finished icon at HI resolution, then reduced to size_px."""
    simple = size_px <= 32
    full_bleed = size_px <= 48
    scale = 0.985 if full_bleed else 0.90
    N = HI
    canvas = Image.new("RGBA", (N, N), (0, 0, 0, 0))
    body = squircle_mask(N, scale)

    tile = paint(body, BG_TOP, BG_BOTTOM, N)
    canvas.alpha_composite(tile)

    # glyph with soft shadow (scaled to the tile)
    g = glyph_mask(N, simple)
    k = scale / 0.985
    if k != 1:
        g = g.resize((int(N * k), int(N * k)), Image.LANCZOS)
        pad = Image.new("L", (N, N), 0); o = (N - g.width) // 2; pad.paste(g, (o, o)); g = pad
    canvas.alpha_composite(paint(g, GLYPH_TOP, GLYPH_BOTTOM, N))

    if size_px >= 64:       # crescent moon = "nightly" (too small to read below 64 px)
        mm = moon_mask(N)
        if k != 1:
            mm = mm.resize((int(N * k), int(N * k)), Image.LANCZOS)
            pad = Image.new("L", (N, N), 0); o = (N - mm.width) // 2; pad.paste(mm, (o, o)); mm = pad
        canvas.alpha_composite(paint(mm.point(lambda p: int(p * .92)), (255, 255, 255), (255, 236, 205), N))

    return canvas.resize((size_px, size_px), Image.LANCZOS)

# ---- ICO writer: BMP frames for small sizes (max compatibility), PNG for >= 64 ----
def bmp_frame(img):
    w, h = img.size
    px = img.tobytes("raw", "BGRA", 0, -1)           # bottom-up rows
    mask_row = ((w + 31) // 32) * 4
    header = struct.pack("<IiiHHIIiiII", 40, w, h * 2, 1, 32, 0, len(px), 0, 0, 0, 0)
    return header + px + b"\x00" * (mask_row * h)    # AND mask unused with 32-bit alpha

def png_frame(img):
    b = io.BytesIO(); img.save(b, "PNG", optimize=True); return b.getvalue()

def write_ico(path, frames):
    data = [png_frame(im) if im.width >= 64 else bmp_frame(im) for im in frames]
    out = bytearray(struct.pack("<HHH", 0, 1, len(frames)))
    off = 6 + 16 * len(frames)
    for im, d in zip(frames, data):
        w = 0 if im.width >= 256 else im.width
        out += struct.pack("<BBBBHHII", w, w, 0, 0, 1, 32, len(d), off); off += len(d)
    for d in data: out += d
    Path(path).write_bytes(bytes(out))

if __name__ == "__main__":
    OUT.mkdir(parents=True, exist_ok=True)
    write_ico(OUT / "app.ico", [master(s) for s in SIZES])
    # In-app logo (title bar)
    master(256).save(OUT / "app-logo.png")
    print("wrote", OUT / "app-logo.png")
