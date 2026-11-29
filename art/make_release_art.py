#!/usr/bin/env python3
"""Build the CRACK Rave release art: Thunderstore icon + GitHub banner.

Takes the hall/egg base image and turns it into the rave scene:
  * the room is darkened into a blackout,
  * a glowing necklace is draped over the egg's crown,
  * a cyan glowstick lies on the floor in the circle in front of the egg.

Outputs (relative to the repo root):
  thunderstore/icon.png                         256x256
  thunderstore/candidates/crack-rave-banner-1920.png
  docs/images/crack-rave-banner.webp            1920x1080
  docs/images/crack-rave-cover.png              1024x1024 master

The glowstick is a real 3D render (art/render_floor_stick.py, Blender) so it
keeps its foreshortening on the floor. Regenerate it first if it is missing:

    blender -b -P art/render_floor_stick.py
    python3 art/make_release_art.py
"""

from __future__ import annotations

import math
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageEnhance, ImageFilter, ImageFont

ROOT = Path(__file__).resolve().parent.parent
BASE = ROOT / "art" / "base" / "rave-hall-base.png"
STICK = ROOT / "art" / "renders" / "glowstick-green-floor.png"
FONT_BOLD = "/usr/share/fonts/TTF/DejaVuSans-Bold.ttf"
FONT = "/usr/share/fonts/TTF/DejaVuSans.ttf"

# Palette shared with the plugin (RavePalette.Colors).
PALETTE = [
    (0, 217, 255),    # cyan
    (255, 13, 191),   # magenta
    (64, 255, 13),    # lime
    (255, 64, 5),     # orange
    (255, 217, 5),    # yellow
    (255, 5, 8),      # red
    (13, 64, 255),    # blue
    (140, 13, 255),   # violet
]

GREEN = (64, 255, 13)          # lime, the glowstick/necklace colour
LASER = (120, 255, 150)

EGG = (511, 448, 122, 148)      # cx, cy, rx, ry
NECKLACE = (511, 371, 71, 17)   # cx, cy, rx, ry (rx = egg half-width at that latitude)
STICK_CENTER = (511, 646)
STICK_WIDTH = 224

SS = 4  # supersample factor for vector layers


def srgb(arr: np.ndarray) -> Image.Image:
    return Image.fromarray(np.clip(arr * 255.0, 0, 255).astype(np.uint8), "RGB")


def to_float(image: Image.Image) -> np.ndarray:
    return np.asarray(image.convert("RGB"), np.float32) / 255.0


def feathered_ellipse(size, cx, cy, rx, ry, feather):
    """Float mask 0..1 of an ellipse with a soft edge."""
    w, h = size
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    d = np.sqrt(((xx - cx) / rx) ** 2 + ((yy - cy) / ry) ** 2)
    return np.clip((1.0 - d) * (min(rx, ry) / max(feather, 1.0)) + 0.0, 0.0, 1.0)


def radial(size, cx, cy, rx, ry, color, strength):
    """Additive radial gradient layer."""
    w, h = size
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    d = np.sqrt(((xx - cx) / rx) ** 2 + ((yy - cy) / ry) ** 2)
    falloff = np.clip(1.0 - d, 0.0, 1.0) ** 2
    layer = np.zeros((h, w, 3), np.float32)
    for c in range(3):
        layer[..., c] = falloff * (color[c] / 255.0) * strength
    return layer


def bloom_layer(rgb: np.ndarray, threshold=0.5, radius=18, strength=0.75):
    lum = rgb.max(axis=2)
    mask = np.clip((lum - threshold) / max(1e-5, 1.0 - threshold), 0.0, 1.0)[..., None]
    bright = rgb * mask
    img = srgb(bright).filter(ImageFilter.GaussianBlur(radius))
    return to_float(img) * strength


def draw_necklace(size):
    """Segmented glowing torus draped over the crown.

    The camera sits below the crown, so the near (bottom) arc is fully visible
    while the far (top) arc disappears over the egg's apex.
    """
    w, h = size
    big = Image.new("RGBA", (w * SS, h * SS), (0, 0, 0, 0))
    draw = ImageDraw.Draw(big)
    cx, cy, rx, ry = [v * SS for v in NECKLACE]
    segments = 32
    thickness = 3.8 * SS
    box = (cx - rx, cy - ry, cx + rx, cy + ry)

    def visibility(center_deg):
        # PIL arcs: 0 = east, 90 = south (near side), 270 = north (far side).
        # The egg's bulge hides the far arc, so only the front half is drawn.
        s = math.sin(math.radians(center_deg))
        return 0.0 if s <= 0.0 else 0.45 + 0.55 * s

    for i in range(segments):
        a0 = 360.0 * i / segments
        a1 = 360.0 * (i + 1) / segments
        vis = visibility((a0 + a1) * 0.5)
        draw.arc(box, a0, a1 + 1.2, fill=GREEN + (int(80 * vis),),
                 width=int(thickness * 2.6))
    for i in range(segments):
        a0 = 360.0 * i / segments
        a1 = 360.0 * (i + 1) / segments
        vis = visibility((a0 + a1) * 0.5)
        draw.arc(box, a0, a1 + 1.2, fill=GREEN + (int(255 * vis),),
                 width=int(thickness))
    draw.arc(box, 2, 178, fill=(255, 250, 238, 120), width=int(thickness * 0.22))
    # Slight off-level tilt so it reads as draped, not printed on.
    big = big.rotate(-4.0, resample=Image.BICUBIC, center=(cx, cy))
    big = big.resize((w, h), Image.LANCZOS)
    return to_float(big), np.asarray(big.split()[-1], np.float32) / 255.0


def necklace_shadow(size):
    """Soft contact shadow just under the necklace's front arc."""
    w, h = size
    mask = Image.new("L", (w, h), 0)
    draw = ImageDraw.Draw(mask)
    cx, cy, rx, ry = NECKLACE
    draw.arc((cx - rx, cy - ry + 7, cx + rx, cy + ry + 7), 0, 180,
             fill=150, width=7)
    mask = mask.filter(ImageFilter.GaussianBlur(5))
    return np.asarray(mask, np.float32) / 255.0


def fog_layer(size, seed=7):
    """Soft fractal haze, denser toward the floor."""
    w, h = size
    rng = np.random.default_rng(seed)
    base = np.zeros((h, w), np.float32)
    for scale, weight in ((90, 0.55), (38, 0.30), (15, 0.15)):
        small = rng.random((max(2, h // scale), max(2, w // scale))).astype(np.float32)
        img = Image.fromarray((small * 255).astype(np.uint8)).resize((w, h), Image.BICUBIC)
        base += (np.asarray(img, np.float32) / 255.0) * weight
    base -= base.min()
    base /= max(1e-6, base.max())
    yy = np.mgrid[0:h, 0:w][0] / float(h)
    density = 0.25 + 0.75 * yy ** 1.5
    return np.clip(base, 0.0, 1.0) * density


def draw_lasers(size):
    """Two wall projectors throwing a thin green fan above the egg.

    Beams run past the frame edge, so no fade or end-cap is needed.
    """
    w, h = size
    ss = 4
    layer = Image.new("RGBA", (w * ss, h * ss), (0, 0, 0, 0))
    draw = ImageDraw.Draw(layer)
    emitters = [(95, 330), (930, 330)]
    beams = []
    for ex, ey in emitters:
        direction = 1.0 if ex < w / 2 else -1.0
        for i in range(5):
            angle = math.radians(-56.0 + i * 11.0)
            reach = 1300.0
            x2 = ex + direction * math.cos(angle) * reach
            y2 = ey + math.sin(angle) * reach
            beams.append(((ex, ey), (x2, y2)))

    def line(a, b, color, width):
        draw.line([a[0] * ss, a[1] * ss, b[0] * ss, b[1] * ss],
                  fill=color, width=width * ss)

    for a, b in beams:
        line(a, b, LASER + (46,), 7)
    for a, b in beams:
        line(a, b, LASER + (170,), 2)
        line(a, b, (236, 255, 240, 210), 1)
    for ex, ey in emitters:
        r = 7 * ss
        draw.ellipse((ex * ss - r, ey * ss - r, ex * ss + r, ey * ss + r),
                     fill=(240, 255, 245, 255))
    layer = layer.resize((w, h), Image.LANCZOS)
    alpha = np.asarray(layer.split()[-1], np.float32) / 255.0
    return to_float(layer), alpha


def smoke_layer(size, seed=31):
    """Billowing smoke: low-res noise, lifted, with a band across the hall."""
    w, h = size
    rng = np.random.default_rng(seed)
    small = rng.random((22, 22)).astype(np.float32)
    img = Image.fromarray((small * 255).astype(np.uint8)).resize((w, h), Image.BICUBIC)
    img = img.filter(ImageFilter.GaussianBlur(26))
    a = np.asarray(img, np.float32) / 255.0
    a = np.clip((a - 0.30) / 0.70, 0.0, 1.0)
    yy = np.mgrid[0:h, 0:w][0] / float(h)
    band = np.clip(1.25 - np.abs(yy - 0.60) * 2.1, 0.0, 1.0) ** 1.2
    return a * band


def load_stick(width):
    with Image.open(STICK) as im:
        im = im.convert("RGBA")
    alpha = np.asarray(im)[..., 3]
    ys, xs = np.nonzero(alpha > 8)
    im = im.crop((xs.min(), ys.min(), xs.max() + 1, ys.max() + 1))
    scale = width / im.width
    return im.resize((width, max(1, round(im.height * scale))), Image.LANCZOS)


def build_master():
    base = Image.open(BASE).convert("RGB").resize((1024, 1024), Image.LANCZOS)
    arr = to_float(base)

    # --- blackout ------------------------------------------------------
    dark = arr * 0.24
    dark[..., 0] *= 0.84
    dark[..., 1] *= 0.90
    dark[..., 2] *= 1.15
    dark += np.array([0.006, 0.008, 0.020], np.float32)

    egg_mask = feathered_ellipse((1024, 1024), *EGG, feather=30.0)
    egg_visible = arr * 0.46
    egg_visible[..., 0] *= 1.05
    egg_visible[..., 1] *= 0.98
    egg_visible[..., 2] *= 0.94
    yy_grid = np.mgrid[0:1024, 0:1024][0].astype(np.float32)
    # Blackout: the crown is only lit by the necklace, not the room lights.
    crown_dim = 1.0 - 0.62 * np.clip((372.0 - yy_grid) / 55.0, 0.0, 1.0)
    egg_visible *= crown_dim[..., None]
    room = dark * (1 - egg_mask[..., None]) + egg_visible * egg_mask[..., None]

    # Haze fills the hall; the laser fan and necklace then light it from inside.
    haze = fog_layer((1024, 1024))
    room += haze[..., None] * np.array([0.055, 0.095, 0.072], np.float32)
    smoke = smoke_layer((1024, 1024))
    room += smoke[..., None] * np.array([0.055, 0.090, 0.072], np.float32)

    # --- emissive layers ----------------------------------------------
    emissive = np.zeros_like(room)

    necklace_shade = necklace_shadow((1024, 1024))
    room *= (1.0 - necklace_shade[..., None] * 0.55)
    necklace, n_alpha = draw_necklace((1024, 1024))
    emissive += necklace * 0.85

    # Soft light from the necklace falling down the crown, biased below the ring.
    spill = radial((1024, 1024), 511, 400, 200, 150, (170, 255, 140), 0.40)
    fall = np.clip((470.0 - yy_grid) / 110.0, 0.0, 1.0) ** 1.4
    room += spill * egg_mask[..., None] * fall[..., None]

    # Laser fan from the walls, plus its glow in the haze.
    lasers, laser_alpha = draw_lasers((1024, 1024))
    emissive += lasers * 0.75
    laser_haze = srgb(lasers).filter(ImageFilter.GaussianBlur(14))
    haze_alpha = np.asarray(laser_haze.split()[-1], np.float32) / 255.0
    emissive += to_float(laser_haze) * haze_alpha[..., None] * 0.42
    wide_haze = srgb(lasers).filter(ImageFilter.GaussianBlur(46))
    wide_alpha = np.asarray(wide_haze.split()[-1], np.float32) / 255.0
    emissive += to_float(wide_haze) * wide_alpha[..., None] * 0.30
    emissive += radial((1024, 1024), 511, 235, 300, 120, (150, 255, 170), 0.05)

    # Floor light pool under the glowstick.
    emissive += radial((1024, 1024), 511, 652, 300, 84, GREEN, 0.30)
    emissive += radial((1024, 1024), 511, 644, 140, 40, (170, 255, 170), 0.22)

    # Faint rave washes on the floor either side of the egg, plus a magenta
    # uplight under the platform so the egg's base is not floating in the dark.
    emissive += radial((1024, 1024), 290, 650, 230, 80, (255, 20, 170), 0.07)
    emissive += radial((1024, 1024), 740, 650, 230, 80, (0, 120, 255), 0.06)
    emissive += radial((1024, 1024), 511, 600, 230, 60, (60, 255, 90), 0.10)
    # Low smoke banks drifting across the floor.
    emissive += radial((1024, 1024), 300, 640, 300, 120, (120, 200, 150), 0.045)
    emissive += radial((1024, 1024), 720, 660, 320, 130, (120, 210, 160), 0.045)
    emissive += radial((1024, 1024), 511, 560, 340, 130, (140, 230, 170), 0.05)

    # --- glowstick ------------------------------------------------------
    # Rendered in Blender at a floor-level camera angle, so it keeps its real
    # foreshortening and round cross-section instead of looking like a sticker.
    stick = load_stick(STICK_WIDTH)
    flat = stick.rotate(-18, expand=True, resample=Image.BICUBIC)

    # Contact shadow hugging the stick.
    shadow = Image.new("L", (1024, 1024), 0)
    sd = ImageDraw.Draw(shadow)
    sd.ellipse((511 - 150, 646 - 20, 511 + 150, 646 + 24), fill=210)
    shadow = shadow.filter(ImageFilter.GaussianBlur(14))
    room *= (1.0 - (np.asarray(shadow, np.float32) / 255.0) * 0.7)[..., None]

    stick_glow = flat.filter(ImageFilter.GaussianBlur(34))
    ga = np.asarray(stick_glow, np.float32)[..., 3:4] / 255.0
    emissive = add_over(emissive, to_float(stick_glow) * ga, STICK_CENTER, 0.52)

    # Faint glow smear on the floor instead of a mirror reflection.
    smear = flat.transpose(Image.FLIP_TOP_BOTTOM).filter(ImageFilter.GaussianBlur(16))
    sa = np.asarray(smear, np.float32) / 255.0
    sa[..., 3] *= 0.10
    emissive = add_over(emissive, sa[..., :3].copy(),
                        (STICK_CENTER[0], STICK_CENTER[1] + flat.height // 2 + 6),
                        0.7, alpha=sa[..., 3])

    core = np.asarray(flat, np.float32) / 255.0
    core[..., :3] *= 0.62  # keep the tube's own shading readable
    room = add_over(room, core[..., :3].copy(), STICK_CENTER, 1.0, alpha=core[..., 3])

    # --- compose --------------------------------------------------------
    glow = bloom_layer(emissive, threshold=0.35, radius=20, strength=0.9)
    glow += bloom_layer(emissive, threshold=0.35, radius=60, strength=0.45)
    out = room + emissive + glow

    # Vignette.
    yy, xx = np.mgrid[0:1024, 0:1024].astype(np.float32)
    d = np.sqrt(((xx - 511) / 620) ** 2 + ((yy - 500) / 620) ** 2)
    vig = np.clip(1.0 - 0.5 * np.clip(d - 0.45, 0, 2) ** 1.4, 0, 1)[..., None]
    out *= vig

    return srgb(out)


def add_over(canvas, sprite_rgb, center, strength=1.0, alpha=None):
    """Additively place an RGB sprite at center."""
    h, w = sprite_rgb.shape[:2]
    x0 = int(center[0] - w / 2)
    y0 = int(center[1] - h / 2)
    ch, cw = canvas.shape[:2]
    sx0, sy0 = max(0, -x0), max(0, -y0)
    dx0, dy0 = max(0, x0), max(0, y0)
    dx1, dy1 = min(cw, x0 + w), min(ch, y0 + h)
    if dx1 <= dx0 or dy1 <= dy0:
        return canvas
    patch = sprite_rgb[sy0:sy0 + (dy1 - dy0), sx0:sx0 + (dx1 - dx0)]
    if alpha is not None:
        a = alpha[sy0:sy0 + (dy1 - dy0), sx0:sx0 + (dx1 - dx0)][..., None]
        patch = patch * a
    canvas[dy0:dy1, dx0:dx1] += patch * strength
    return canvas


def make_icon(master: Image.Image):
    crop = master.crop((196, 236, 836, 876))
    icon = crop.resize((256, 256), Image.LANCZOS)
    # Listings render small; lift the scene a touch so it does not read as black.
    icon = ImageEnhance.Brightness(icon).enhance(1.18)
    icon = ImageEnhance.Contrast(icon).enhance(1.05)
    path = ROOT / "thunderstore" / "icon.png"
    path.parent.mkdir(parents=True, exist_ok=True)
    icon.convert("RGB").save(path, optimize=True)
    return path


def make_banner(master: Image.Image):
    big = master.resize((1920, 1920), Image.LANCZOS)
    crop = big.crop((0, 300, 1920, 1380)).convert("RGBA")

    # Soft top/bottom gradients for text legibility.
    grad = Image.new("RGBA", crop.size, (0, 0, 0, 0))
    gd = ImageDraw.Draw(grad)
    for y in range(300):
        gd.rectangle((0, y, 1920, y + 1), fill=(2, 3, 8, int(150 * (1 - y / 300) ** 1.5)))
    for y in range(160):
        gd.rectangle((0, 1080 - y - 1, 1920, 1080 - y), fill=(2, 3, 8, int(90 * (1 - y / 160))))
    crop = Image.alpha_composite(crop, grad)

    draw = ImageDraw.Draw(crop)
    title_font = ImageFont.truetype(FONT_BOLD, 176)
    sub_font = ImageFont.truetype(FONT_BOLD, 52)

    def fit(text, font, max_width):
        while draw.textlength(text, font=font) > max_width:
            size = font.size - 4
            font = ImageFont.truetype(FONT_BOLD, size)
        return font

    title_font = fit("CRACK RAVE", title_font, 1500)
    title = "CRACK RAVE"
    tw = draw.textlength(title, font=title_font)
    tx = (1920 - tw) / 2
    ty = 44
    # Shadow + outline + cream fill, matching the other Orbit banners.
    for off, alpha in ((10, 120), (6, 170)):
        for dx, dy in ((-off, off), (off, off)):
            draw.text((tx + dx, ty + dy), title, font=title_font, fill=(0, 0, 0, alpha))
    draw.text((tx, ty), title, font=title_font, fill=(244, 236, 218, 255),
              stroke_width=16, stroke_fill=(16, 12, 20, 255))

    sub = "DANCE BREAK EVENT"
    spacing = 14
    total = sum(draw.textlength(ch, font=sub_font) + spacing for ch in sub) - spacing
    sx = (1920 - total) / 2
    sy = ty + title_font.size + 26
    for ch in sub:
        draw.text((sx, sy), ch, font=sub_font, fill=(210, 220, 240, 255),
                  stroke_width=7, stroke_fill=(10, 10, 16, 235))
        sx += draw.textlength(ch, font=sub_font) + spacing

    png = ROOT / "thunderstore" / "candidates" / "crack-rave-banner-1920.png"
    png.parent.mkdir(parents=True, exist_ok=True)
    crop.convert("RGB").save(png, optimize=True)
    webp = ROOT / "docs" / "images" / "crack-rave-banner.webp"
    webp.parent.mkdir(parents=True, exist_ok=True)
    crop.convert("RGB").save(webp, format="WEBP", quality=90, method=6)
    return png, webp


def main():
    master = build_master()
    cover = ROOT / "docs" / "images" / "crack-rave-cover.png"
    cover.parent.mkdir(parents=True, exist_ok=True)
    master.save(cover, optimize=True)
    icon = make_icon(master)
    banner, webp = make_banner(master)
    print("wrote", cover)
    print("wrote", icon)
    print("wrote", banner)
    print("wrote", webp)


if __name__ == "__main__":
    main()
