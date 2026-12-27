import pathlib
import subprocess
import sys
import tempfile

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = pathlib.Path(__file__).resolve().parents[2]
OUTPUT = ROOT / "store" / "art"
FONT = ROOT / "Assets/DustHunters/Resources/Fonts/ChakraPetch-SemiBold.ttf"
CYAN = (46, 242, 219)
AMBER = (255, 173, 46)


def cut_out(path):
    pixels = np.asarray(Image.open(path)).astype(int)
    background = (pixels[..., 0] > 250) & (pixels[..., 1] < 5) & (pixels[..., 2] > 250)
    rgba = np.dstack([pixels, np.where(background, 0, 255)]).astype(np.uint8)
    rgba[background, :3] = 20
    image = Image.fromarray(rgba, "RGBA")
    image = image.resize((image.width // 2, image.height // 2), Image.LANCZOS)
    return image.crop(image.getbbox())


def backdrop(width, height, center):
    y, x = np.mgrid[0:height, 0:width].astype(np.float32)
    dx, dy = x - center[0] * width, (y - center[1] * height) * 1.5
    radius = np.hypot(dx, dy) / min(width, height)
    glow = np.exp(-(radius * 1.55) ** 2)
    swirl = 0.5 + 0.5 * np.sin(np.arctan2(dy, dx) * 3 + np.log(radius + 0.05) * 9)
    swirl = swirl ** 5 * np.exp(-((radius - 0.45) / 0.3) ** 2)
    base = np.array([5, 17, 24], np.float32)
    color = base + glow[..., None] * np.array([12, 78, 84], np.float32) + swirl[..., None] * np.array([18, 130, 120], np.float32)
    return Image.fromarray(np.clip(color, 0, 255).astype(np.uint8), "RGB")


def sparks(image, seed, count):
    random = np.random.default_rng(seed)
    layer = Image.new("RGBA", image.size, (0, 0, 0, 0))
    draw = ImageDraw.Draw(layer)
    unit = min(image.size)
    for _ in range(count):
        x, y = random.uniform(0, image.width), random.uniform(0, image.height)
        size = random.uniform(0.002, 0.008) * unit
        color = AMBER if random.random() < 0.45 else CYAN
        draw.ellipse((x - size, y - size, x + size, y + size), fill=(*color, int(random.uniform(90, 230))))
    image.paste(Image.alpha_composite(layer.filter(ImageFilter.GaussianBlur(unit * 0.006)), layer), (0, 0), layer.filter(ImageFilter.GaussianBlur(unit * 0.002)))


def place(image, creature, x, bottom, height):
    size = (round(creature.width * height / creature.height), round(height))
    figure = creature.resize(size, Image.LANCZOS)
    left, top = round(x - size[0] / 2), round(bottom - size[1])
    shadow = Image.new("L", image.size, 0)
    ImageDraw.Draw(shadow).ellipse((left + size[0] * 0.08, bottom - size[1] * 0.12, left + size[0] * 0.92, bottom + size[1] * 0.05), fill=170)
    image.paste((0, 6, 9), (0, 0), shadow.filter(ImageFilter.GaussianBlur(size[1] * 0.03)))
    halo = Image.new("L", image.size, 0)
    halo.paste(figure.getchannel("A"), (left, top))
    image.paste(CYAN, (0, 0), halo.filter(ImageFilter.GaussianBlur(size[1] * 0.035)).point(lambda value: value * 0.45))
    image.paste(figure, (left, top), figure)


def title(image, x, y, size, anchor="mm", stacked=False):
    font = ImageFont.truetype(str(FONT), round(size))
    text = "DUST\nHUNTERS" if stacked else "DUST HUNTERS"
    draw = ImageDraw.Draw(image)
    options = {"font": font, "anchor": anchor, "spacing": size * 0.05, "align": "left" if anchor[0] == "l" else "center"}
    glow = Image.new("L", image.size, 0)
    ImageDraw.Draw(glow).multiline_text((x, y), text, fill=255, **options)
    image.paste(CYAN, (0, 0), glow.filter(ImageFilter.GaussianBlur(size * 0.12)).point(lambda value: value * 0.6))
    draw.multiline_text((x, y), text, fill=(238, 252, 250), **options)


def main():
    OUTPUT.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory() as folder:
        subprocess.run(["dotnet", "run", "--project", str(ROOT / "dotnet/Preview"), "--", folder, "portraits"], check=True)
        dust, spore, glimmer = (cut_out(pathlib.Path(folder) / f"{name}.ppm") for name in ("dustling", "sporewalker", "glimmer"))

    icon = backdrop(1024, 1024, (0.5, 0.55))
    sparks(icon, 4, 26)
    place(icon, dust, 512, 925, 790)
    icon = icon.resize((512, 512), Image.LANCZOS)
    icon.save(OUTPUT / "icon-512.png")
    icon.save(ROOT / "Assets/DustHunters/Editor/Icon.png")

    badge = Image.new("RGBA", (1024, 1024), (0, 0, 0, 0))
    figure = dust.resize((round(dust.width * 960 / dust.height), 960), Image.LANCZOS)
    badge.alpha_composite(figure, ((1024 - figure.width) // 2, 32))
    badge.resize((180, 180), Image.LANCZOS).save(OUTPUT / "icon-spatial-180.png")

    for name, width, height, scale, wide in (
            ("cover-landscape-2560x1440", 2560, 1440, 0.5, False),
            ("cover-square-1440x1440", 1440, 1440, 0.36, False),
            ("cover-portrait-1008x1440", 1008, 1440, 0.27, False),
            ("cover-hero-3000x900", 3000, 900, 0.68, True),
            ("cover-mini-1080x360", 1080, 360, 0.6, True)):
        image = backdrop(width, height, (0.68, 0.62) if wide else (0.5, 0.68))
        sparks(image, width, 60)
        size = height * scale
        middle = width * (0.74 if width < 2000 else 0.7) if wide else width * 0.5
        spread = min(size * 0.98, width * (0.18 if wide else 0.31))
        bottom = height * (0.88 if wide else 0.93)
        place(image, glimmer, middle + spread, bottom - size * 0.08, size * 0.78)
        place(image, spore, middle - spread, bottom - size * 0.08, size * 0.88)
        place(image, dust, middle, bottom, size)
        if wide:
            title(image, width * 0.05, height * 0.5, height * 0.25, "lm", True)
        else:
            title(image, width * 0.5, height * 0.2, min(width * 0.118, height * 0.17))
        image.save(OUTPUT / f"{name}.png", optimize=True)

    logo = Image.new("RGBA", (9000, 1440), (0, 0, 0, 0))
    font = ImageFont.truetype(str(FONT), 1180)
    ImageDraw.Draw(logo).text((4500, 700), "DUST HUNTERS", font=font, anchor="mm", fill=(238, 252, 250, 255))
    logo.save(OUTPUT / "logo-9000x1440.png", optimize=True)
    return 0


if __name__ == "__main__":
    sys.exit(main())
