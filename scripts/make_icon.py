"""Generate app.ico and preview PNG for Neural Speak (black rounded tile, white ring, white mic capsule)."""
from PIL import Image, ImageDraw

SIZES = [16, 20, 24, 32, 40, 48, 64, 128, 256]
BLACK = (0, 0, 0, 255)
WHITE = (255, 255, 255, 255)


def draw_icon(size):
    ss = 8
    S = size * ss
    img = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    # black rounded square (rx = 112/512 of size)
    d.rounded_rectangle([0, 0, S - 1, S - 1], radius=int(round(S * 112 / 512.0)), fill=BLACK)
    u = S / 512.0
    cx = cy = 256 * u
    # white circle ring
    r = 150 * u
    ring_w = max(2, int(round(32 * u)))
    d.ellipse([cx - r, cy - r, cx + r, cy + r], outline=WHITE, width=ring_w)
    # solid white mic capsule (rounded rectangle) inside the ring
    rect_w = 104 * u
    rect_h = 224 * u
    d.rounded_rectangle(
        [cx - rect_w / 2, cy - rect_h / 2, cx + rect_w / 2, cy + rect_h / 2],
        radius=rect_w / 2,
        fill=WHITE,
    )
    return img.resize((size, size), Image.LANCZOS)


def main():
    icons = {s: draw_icon(s) for s in SIZES}
    icons[256].save(
        "app.ico",
        format="ICO",
        sizes=[(s, s) for s in SIZES],
        append_images=[icons[s] for s in SIZES if s != 256],
    )
    draw_icon(512).save("assets/neural-speak-logo.png")

    pad = 16
    w = sum(SIZES) + pad * (len(SIZES) + 1)
    h = 256 + pad * 2
    strip = Image.new("RGBA", (w, h * 2 + pad), (255, 255, 255, 255))
    sd = ImageDraw.Draw(strip)
    sd.rectangle([0, 0, w, h], fill=(255, 255, 255, 255))
    sd.rectangle([0, h + pad, w, h * 2 + pad], fill=(24, 28, 35, 255))
    for y0 in [pad, h + pad * 2]:
        x = pad
        for s in SIZES:
            strip.alpha_composite(icons[s], (x, y0 + (256 - s) // 2))
            x += s + pad
    strip.save("icon-preview.png")


if __name__ == "__main__":
    main()
