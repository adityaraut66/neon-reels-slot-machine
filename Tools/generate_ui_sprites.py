"""Generates the small set of supplementary UI sprites used by the slot game.

All sprites are original, procedurally drawn art (PIL + numpy) so the project has
no extra third-party dependencies. The provided assignment art lives untouched
in Assets/Art and Assets/UI/Sprites/Provided.

Usage:  python Tools/generate_ui_sprites.py
"""
from __future__ import annotations

import os

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "Assets", "UI", "Sprites", "Generated")
SS = 4  # supersampling factor for crisp anti-aliased edges
os.makedirs(OUT, exist_ok=True)

rng = np.random.default_rng(20261225)


def save(img: Image.Image, name: str) -> None:
    path = os.path.join(OUT, name)
    img.save(path)
    print("wrote", os.path.relpath(path, ROOT), img.size)


def rounded_mask(size: int, box: tuple[float, float, float, float], radius: float) -> Image.Image:
    """Anti-aliased rounded-rectangle mask drawn at SSx then downsampled."""
    big = Image.new("L", (size * SS, size * SS), 0)
    d = ImageDraw.Draw(big)
    x0, y0, x1, y1 = [v * SS for v in box]
    d.rounded_rectangle((x0, y0, x1, y1), radius=radius * SS, fill=255)
    return big.resize((size, size), Image.LANCZOS)


def v_gradient(size: int, top: tuple[int, int, int], bottom: tuple[int, int, int]) -> Image.Image:
    h = size
    t = np.linspace(0.0, 1.0, h)[:, None, None]
    arr = np.array(top, dtype=np.float32) * (1 - t) + np.array(bottom, dtype=np.float32) * t
    arr = np.repeat(arr, size, axis=1).astype(np.uint8)
    return Image.fromarray(arr, "RGB")


def stroke_mask(size: int, box, radius: float, width: float) -> Image.Image:
    outer = rounded_mask(size, box, radius)
    inner = rounded_mask(size, (box[0] + width, box[1] + width, box[2] - width, box[3] - width), max(radius - width, 0))
    return Image.fromarray(np.clip(np.array(outer, dtype=np.int16) - np.array(inner, dtype=np.int16), 0, 255).astype(np.uint8), "L")


def glass_panel(name: str, size: int, margin: float, radius: float, top, bottom, edge_top, edge_bottom):
    """Dark navy glass card with soft drop shadow, vertical gradient and light border."""
    w = h = size
    # shadow
    shadow = Image.new("L", (w, h), 0)
    sd = ImageDraw.Draw(shadow)
    sd.rounded_rectangle((margin, margin + 3, w - margin, h - margin + 3), radius=radius, fill=150)
    shadow = shadow.filter(ImageFilter.GaussianBlur(5))

    fill_mask = rounded_mask(size, (margin, margin, w - margin, h - margin), radius)
    grad = v_gradient(size, top, bottom)

    # border (top bright -> bottom dim)
    border = stroke_mask(size, (margin, margin, w - margin, h - margin), radius, 2.0)
    edge_top_img = Image.new("RGB", (size, size), edge_top)
    edge_bottom_img = Image.new("RGB", (size, size), edge_bottom)
    edge_grad = Image.composite(edge_top_img, edge_bottom_img, v_gradient(size, (255, 255, 255), (0, 0, 0)).convert("L"))

    out = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    # compose shadow (black, alpha)
    sh = Image.new("RGBA", (size, size), (0, 0, 0, 255))
    sh.putalpha(Image.fromarray((np.array(shadow, dtype=np.float32) * 0.55).astype(np.uint8), "L"))
    out = Image.alpha_composite(out, sh)
    # fill
    fill = grad.convert("RGBA")
    fill.putalpha(fill_mask)
    out = Image.alpha_composite(out, fill)
    # inner top sheen: a thin white line just below the top edge
    sheen = Image.new("L", (size * SS, size * SS), 0)
    d = ImageDraw.Draw(sheen)
    inset = margin + 5
    d.rounded_rectangle((inset * SS, inset * SS, (w - inset) * SS, (h - inset) * SS), radius=max(radius - 5, 2) * SS, outline=255, width=2 * SS)
    sheen_small = sheen.resize((size, size), Image.LANCZOS)
    # fade sheen quickly with depth
    fade = np.linspace(1.0, 0.0, size)[:, None] ** 2.2
    sheen_arr = (np.array(sheen_small, dtype=np.float32) * fade * 0.28 * np.array(fill_mask, dtype=np.float32) / 255).astype(np.uint8)
    sheen_rgba = Image.new("RGBA", (size, size), (210, 220, 255, 0))
    sheen_rgba.putalpha(Image.fromarray(sheen_arr, "L"))
    out = Image.alpha_composite(out, sheen_rgba)
    # border
    b = edge_grad.convert("RGBA")
    b.putalpha(border)
    out = Image.alpha_composite(out, b)
    save(out, name)


# 1. Panels -------------------------------------------------------------------
glass_panel("panel_glass.png", 160, 8, 26, (46, 48, 124), (15, 16, 50), (186, 194, 255), (92, 98, 190))
glass_panel("pill_glass.png", 128, 4, 27, (58, 60, 142), (23, 24, 68), (196, 204, 255), (105, 112, 205))


# 2. White tintable chip pill (9-sliced) --------------------------------------
def chip_pill():
    size = 96
    big = Image.new("L", (size * SS, size * SS), 0)
    d = ImageDraw.Draw(big)
    d.rounded_rectangle((0, 0, size * SS - 1, size * SS - 1), radius=28 * SS, fill=255)
    mask = big.resize((size, size), Image.LANCZOS)
    shade = np.linspace(1.0, 0.90, size)[:, None]
    rgb = np.repeat((np.ones((size, size)) * 255 * shade)[..., None], 3, axis=2).astype(np.uint8)
    img = Image.fromarray(rgb, "RGB").convert("RGBA")
    img.putalpha(mask)
    save(img.resize((96, 60), Image.LANCZOS), "chip_pill.png")


# The source shape is square-first; regenerate directly at 96x60 for cleaner corners.
def chip_pill_rect(w=96, h=60, radius=28):
    big = Image.new("L", (w * SS, h * SS), 0)
    d = ImageDraw.Draw(big)
    d.rounded_rectangle((0, 0, w * SS - 1, h * SS - 1), radius=radius * SS, fill=255)
    mask = big.resize((w, h), Image.LANCZOS)
    shade = np.linspace(1.0, 0.88, h)[:, None]
    rgb = np.repeat((np.stack([np.ones((h, w)) * 255, np.ones((h, w)) * 255, np.ones((h, w)) * 255]) * shade[None]).transpose(1, 2, 0), 1, axis=2).astype(np.uint8)
    img = Image.fromarray(rgb, "RGB").convert("RGBA")
    img.putalpha(mask)
    save(img, "chip_pill.png")


chip_pill_rect()


# 3. Payline bar (tinted by code) --------------------------------------------
def payline_bar():
    w, h = 128, 56
    mask = rounded_mask(w, (2, 2, w - 2, h - 2), 24).resize((w, h), Image.LANCZOS) if w == h else None
    # rounded_mask is square-sized; draw at real aspect instead
    big = Image.new("L", (w * SS, h * SS), 0)
    d = ImageDraw.Draw(big)
    d.rounded_rectangle((3 * SS, 3 * SS, (w - 3) * SS, (h - 3) * SS), radius=24 * SS, fill=255)
    fill = big.resize((w, h), Image.LANCZOS)
    big2 = Image.new("L", (w * SS, h * SS), 0)
    d2 = ImageDraw.Draw(big2)
    d2.rounded_rectangle((3 * SS, 3 * SS, (w - 3) * SS, (h - 3) * SS), radius=24 * SS, outline=255, width=int(3.2 * SS))
    stroke = big2.resize((w, h), Image.LANCZOS)
    fill_a = np.array(fill, dtype=np.float32) * 0.34
    stroke_a = np.array(stroke, dtype=np.float32) * 0.98
    alpha = np.clip(fill_a + stroke_a * (1 - fill_a / 255.0), 0, 255).astype(np.uint8)
    img = Image.new("RGBA", (w, h), (255, 255, 255, 0))
    img.putalpha(Image.fromarray(alpha, "L"))
    save(img, "payline_bar.png")


payline_bar()


# 4. Radial glow ---------------------------------------------------------------
def glow_radial():
    n = 256
    y, x = np.mgrid[0:n, 0:n].astype(np.float32)
    dx = (x - (n - 1) / 2) / ((n - 1) / 2)
    dy = (y - (n - 1) / 2) / ((n - 1) / 2)
    r = np.sqrt(dx * dx + dy * dy)
    a = np.clip(1 - r, 0, 1) ** 2.3
    img = np.zeros((n, n, 4), dtype=np.uint8)
    img[..., :3] = 255
    img[..., 3] = (a * 255).astype(np.uint8)
    save(Image.fromarray(img, "RGBA"), "glow_radial.png")


glow_radial()


# 5. Screen vignette -----------------------------------------------------------
def vignette():
    n = 512
    y, x = np.mgrid[0:n, 0:n].astype(np.float32)
    dx = (x - (n - 1) / 2) / ((n - 1) / 2)
    dy = (y - (n - 1) / 2) / ((n - 1) / 2)
    r = np.sqrt(dx * dx + dy * dy) / np.sqrt(2.0)
    a = np.clip((r - 0.42) / (0.98 - 0.42), 0, 1) ** 1.9 * 0.82
    img = np.zeros((n, n, 4), dtype=np.uint8)
    img[..., 3] = (a * 255).astype(np.uint8)
    save(Image.fromarray(img, "RGBA"), "vignette.png")


vignette()


# 6. Reel motion blur streaks ---------------------------------------------------
def reel_blur():
    w, h = 96, 192
    alpha = np.zeros((h, w), dtype=np.float32)
    for _ in range(260):
        row = int(rng.integers(0, h))
        x0 = int(rng.integers(-10, w))
        length = int(rng.integers(25, 120))
        a = float(rng.uniform(0.04, 0.34))
        xs = np.arange(max(x0, 0), min(x0 + length, w))
        if len(xs) == 0:
            continue
        # soft horizontal ends
        t = (xs - x0) / max(length - 1, 1)
        env = np.sin(np.pi * np.clip(t, 0, 1)) ** 0.6
        # fade near the left/right viewport edges
        edge = np.clip(np.minimum(xs, w - 1 - xs) / 10.0, 0, 1)
        alpha[row, xs] += a * env * edge
    alpha = np.clip(alpha, 0, 0.5)
    # slight vertical smear so the streaks feel like motion blur, not scanlines
    k = np.array([0.25, 0.5, 0.25], dtype=np.float32)
    for c in range(3):
        alpha[:, c:-2 + c] = alpha[:, c:-2 + c]  # no-op, keeps shape explicit
    alpha = 0.5 * alpha + 0.25 * np.roll(alpha, 1, axis=0) + 0.25 * np.roll(alpha, -1, axis=0)
    img = np.zeros((h, w, 4), dtype=np.uint8)
    img[..., :3] = 255
    img[..., 3] = (np.clip(alpha, 0, 1) * 255).astype(np.uint8)
    save(Image.fromarray(img, "RGBA"), "reel_blur.png")


reel_blur()


# 7. Coin ----------------------------------------------------------------------
def coin():
    n = 96
    big = n * SS
    img = Image.new("RGBA", (big, big), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    c = big / 2

    def circle(r, **kw):
        d.ellipse((c - r, c - r, c + r, c + r), **kw)

    # drop shadow
    circle(45 * SS, fill=(10, 8, 30, 120))
    # coin body
    circle(42 * SS, fill=(122, 70, 6, 255))
    circle(39.5 * SS, fill=(255, 196, 54, 255))
    # lighter upper-left disc for a metallic look
    hi = Image.new("RGBA", (big, big), (0, 0, 0, 0))
    hd = ImageDraw.Draw(hi)
    hd.ellipse((c - 37 * SS, c - 37 * SS, c + 37 * SS, c + 37 * SS), fill=(255, 228, 120, 255))
    grad_mask = Image.new("L", (big, big), 0)
    gd = ImageDraw.Draw(grad_mask)
    gd.ellipse((c - 37 * SS, c - 37 * SS, c + 37 * SS, c + 37 * SS), fill=255)
    shade = np.linspace(0, 1, big)[:, None] * 0.75 + np.linspace(0, 1, big)[None, :] * 0.25
    shade_img = Image.fromarray((np.clip(shade, 0, 1) * 255).astype(np.uint8), "L")
    hi = Image.composite(hi, Image.new("RGBA", (big, big), (246, 168, 26, 255)), shade_img)
    hi.putalpha(grad_mask)
    img = Image.alpha_composite(img, hi)
    d = ImageDraw.Draw(img)
    # inner ring
    d.ellipse((c - 31 * SS, c - 31 * SS, c + 31 * SS, c + 31 * SS), outline=(255, 238, 163, 235), width=int(2.4 * SS))
    d.ellipse((c - 28 * SS, c - 28 * SS, c + 28 * SS, c + 28 * SS), outline=(168, 100, 8, 150), width=int(1.4 * SS))
    # glossy highlight arc
    d.arc((c - 31 * SS, c - 31 * SS, c + 31 * SS, c + 31 * SS), start=196, end=262, fill=(255, 252, 235, 230), width=int(4.2 * SS))
    # letter G
    font = None
    for fp in (r"C:\Windows\Fonts\arialbd.ttf", r"C:\Windows\Fonts\segoeuib.ttf", r"C:\Windows\Fonts\DejaVuSans-Bold.ttf"):
        if os.path.exists(fp):
            font = ImageFont.truetype(fp, int(46 * SS))
            break
    if font is not None:
        label = "G"
        box = d.textbbox((0, 0), label, font=font)
        tw, th = box[2] - box[0], box[3] - box[1]
        tx, ty = c - tw / 2 - box[0], c - th / 2 - box[1]
        # offset dark shadow then the letter
        d.text((tx + 1.6 * SS, ty + 2.4 * SS), label, font=font, fill=(122, 64, 6, 190))
        d.text((tx, ty), label, font=font, fill=(124, 62, 4, 255))
        d.text((tx - 0.4 * SS, ty - 0.6 * SS), label, font=font, fill=(158, 86, 10, 255))
    small = img.resize((n, n), Image.LANCZOS)
    save(small, "coin.png")


coin()


# 8. Sparkle -------------------------------------------------------------------
def sparkle():
    n = 64
    y, x = np.mgrid[0:n, 0:n].astype(np.float32)
    dx = (x - (n - 1) / 2) / ((n - 1) / 2)
    dy = (y - (n - 1) / 2) / ((n - 1) / 2)
    r = np.sqrt(dx * dx + dy * dy)
    astroid = np.abs(dx) ** 0.55 + np.abs(dy) ** 0.55
    star = np.clip(1 - astroid, 0, 1) ** 1.6
    halo = np.clip(1 - r, 0, 1) ** 3.0 * 0.35
    a = np.clip(star + halo, 0, 1)
    img = np.zeros((n, n, 4), dtype=np.uint8)
    img[..., :3] = 255
    img[..., 3] = (a * 255).astype(np.uint8)
    save(Image.fromarray(img, "RGBA"), "sparkle.png")


sparkle()


# 9. Banner ribbon (dark 9-sliced plate with a gold rim, behind announcement text) ---
def banner_ribbon():
    w, h = 192, 128
    big = w * SS, h * SS
    # soft outer glow
    glow = Image.new("L", big, 0)
    gd = ImageDraw.Draw(glow)
    pad = 6 * SS
    gd.rounded_rectangle((pad, pad, big[0] - pad, big[1] - pad), radius=44 * SS, fill=255)
    glow = glow.filter(ImageFilter.GaussianBlur(5 * SS))
    body_mask = Image.new("L", big, 0)
    bd = ImageDraw.Draw(body_mask)
    inset = 10 * SS
    bd.rounded_rectangle((inset, inset, big[0] - inset, big[1] - inset), radius=40 * SS, fill=255)
    # vertical gradient: deep indigo at the top fading to near-black at the bottom
    top = np.array([38, 30, 104], dtype=np.float32)
    bottom = np.array([10, 8, 34], dtype=np.float32)
    t = np.linspace(0, 1, big[1], dtype=np.float32)[:, None, None]
    grad = (top[None, None, :] * (1 - t) + bottom[None, None, :] * t) * np.ones((big[1], big[0], 1), dtype=np.float32)
    fill = Image.fromarray(grad.astype(np.uint8), "RGB").convert("RGBA")
    fill.putalpha(body_mask.point(lambda v: int(v * 0.93)))
    out = Image.new("RGBA", big, (0, 0, 0, 0))
    # gold glow halo
    halo = Image.new("RGBA", big, (255, 196, 80, 0))
    halo.putalpha(glow.point(lambda v: int(v * 0.55)))
    out = Image.alpha_composite(out, halo)
    out = Image.alpha_composite(out, fill)
    d = ImageDraw.Draw(out)
    # gold rim + faint inner highlight
    d.rounded_rectangle((inset, inset, big[0] - inset, big[1] - inset), radius=40 * SS, outline=(255, 208, 104, 255), width=int(3.2 * SS))
    d.rounded_rectangle((inset + 5 * SS, inset + 5 * SS, big[0] - inset - 5 * SS, big[1] - inset - 5 * SS), radius=35 * SS, outline=(255, 240, 190, 90), width=int(1.4 * SS))
    save(out.resize((w, h), Image.LANCZOS), "banner_ribbon.png")


banner_ribbon()
print("UI sprite generation complete.")
