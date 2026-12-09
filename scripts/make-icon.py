# Builds src/Afina.App/Assets/afina.ico from the vector in afina.svg (drawn by Gemini).
# Needs Pillow: python -m pip install pillow
from pathlib import Path
from PIL import Image, ImageDraw

MINT, INK = (0x3D, 0xDC, 0x97, 255), (0x05, 0x20, 0x0F, 255)
A = [(115, 54), (141, 54), (212, 202), (184, 202), (128, 84), (72, 202), (44, 202)]
PULSE = [(78, 154), (109, 154), (122, 126), (134, 176), (147, 154), (178, 154)]
SIZES = [16, 20, 24, 32, 40, 48, 64, 96, 128, 256]


def render(size: int, ss: int = 8) -> Image.Image:
    """Draws 8x larger and scales down, for clean edges. Small sizes get a thicker pulse so it stays visible."""
    big = size * ss
    k = big / 256
    im = Image.new("RGBA", (big, big), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    d.rounded_rectangle((12 * k, 12 * k, 244 * k, 244 * k), radius=52 * k, fill=MINT)
    d.polygon([(x * k, y * k) for x, y in A], fill=INK)
    d.line([(x * k, y * k) for x, y in PULSE], fill=INK, width=round((18 if size <= 32 else 14) * k), joint="curve")
    return im.resize((size, size), Image.LANCZOS)


if __name__ == "__main__":
    out = Path(__file__).resolve().parent.parent / "src" / "Afina.App" / "Assets" / "afina.ico"
    frames = [render(s) for s in SIZES]
    frames[-1].save(out, sizes=[(s, s) for s in SIZES], append_images=frames[:-1])
    print(f"saved {out}")
