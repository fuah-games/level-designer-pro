"""Draws the toolbar icons (both editor skins) and the engine icon, as smooth flat shapes on a 20-unit grid, next to this folder.

Run from this folder:  uv run --with pillow python make_icons.py
"""
import math
from pathlib import Path

from PIL import Image, ImageDraw

SIZE = 40          # twice the 20 px the toolbar draws them at
ENGINE_SIZE = 64   # the Hierarchy and component headers scale it down
UNIT = 32          # supersampling per grid unit
SKINS = {
    "d_": {"main": (232, 232, 232), "dim": (164, 164, 164), "pink": (227, 194, 216)},  # dark skin
    "": {"main": (60, 60, 60), "dim": (110, 110, 110), "pink": (168, 86, 140)},        # light skin
}


class Canvas:
    def __init__(self):
        self.image = Image.new("RGBA", (20 * UNIT, 20 * UNIT), (0, 0, 0, 0))
        self.draw = ImageDraw.Draw(self.image)

    def circle(self, x, y, r, color):
        self.draw.ellipse([(x - r) * UNIT, (y - r) * UNIT, (x + r) * UNIT, (y + r) * UNIT], fill=color)

    def stroke(self, a, b, width, color):
        """A line with round ends."""
        dx, dy = b[0] - a[0], b[1] - a[1]
        length = math.hypot(dx, dy)
        if length == 0:
            self.circle(*a, width / 2, color)
            return
        nx, ny = -dy / length * width / 2, dx / length * width / 2
        corners = [(a[0] + nx, a[1] + ny), (b[0] + nx, b[1] + ny), (b[0] - nx, b[1] - ny), (a[0] - nx, a[1] - ny)]
        self.draw.polygon([(x * UNIT, y * UNIT) for x, y in corners], fill=color)
        self.circle(*a, width / 2, color)
        self.circle(*b, width / 2, color)

    def shape(self, points, color, round_by=0.5):
        """A filled polygon with rounded corners; round_by is how far it grows beyond the points, times two."""
        self.draw.polygon([(x * UNIT, y * UNIT) for x, y in points], fill=color)
        if round_by > 0:
            for a, b in zip(points, points[1:] + points[:1]):
                self.stroke(a, b, round_by, color)


def curve(start, control, end, steps=16):
    return [tuple((1 - t) ** 2 * start[i] + 2 * (1 - t) * t * control[i] + t ** 2 * end[i] for i in (0, 1))
            for t in (n / steps for n in range(steps + 1))]


def prefab_generation(c, p):
    c.shape([(10, 2), (17.5, 5.7), (10, 9.4), (2.5, 5.7)], p["pink"])
    c.shape([(2.4, 7.7), (9.35, 11.15), (9.35, 18), (2.4, 14.5)], p["main"])
    c.shape([(10.65, 11.15), (17.6, 7.7), (17.6, 14.5), (10.65, 18)], p["dim"])


def terrain_generation(c, p):
    c.shape([(1.2, 14), (7, 5.2), (12.8, 14)], p["main"], 0.8)
    c.shape([(8.6, 14), (13.6, 8.8), (18.8, 14)], (0, 0, 0, 0), 2.8)  # a gap around the front mountain
    c.shape([(8.6, 14), (13.6, 8.8), (18.8, 14)], p["dim"], 0.8)
    c.circle(15.5, 3.8, 2.5, p["pink"])
    c.stroke((1.7, 17.4), (18.3, 17.4), 1.8, p["pink"])


def texture_painting(c, p):
    c.stroke((17.9, 2.1), (12, 8), 3, p["main"])
    c.shape([(10.3, 7.1), (12.9, 9.7), (11, 11.6), (8.4, 9)], p["dim"], 0.5)
    bristles = (curve((7.7, 10), (9.2, 10.3), (10, 12.3))
                + curve((10, 12.3), (9.8, 17.4), (1.6, 17.8))
                + curve((1.6, 17.8), (4, 15.6), (3.7, 13.4))
                + curve((3.7, 13.4), (4.8, 10.2), (7.7, 10)))
    c.shape(bristles, p["pink"], 0.3)
    c.stroke((9.5, 18.1), (18.3, 18.1), 1.4, p["pink"])


def blocked_areas(c, p):
    c.circle(10, 10, 8.8, p["main"])
    c.circle(10, 10, 5.8, (0, 0, 0, 0))
    c.stroke((5.6, 5.6), (14.4, 14.4), 2.6, p["pink"])


def settings(c, p):
    for i in range(8):
        a = i * math.pi / 4
        c.stroke((10 + 5.2 * math.cos(a), 10 + 5.2 * math.sin(a)),
                 (10 + 7.5 * math.cos(a), 10 + 7.5 * math.sin(a)), 3, p["main"])
    c.circle(10, 10, 6.5, p["main"])
    c.circle(10, 10, 3.7, (0, 0, 0, 0))
    c.circle(10, 10, 2, p["pink"])


def engine(c):
    """The component's icon: the logo's colors on its own dark tile, so one file serves both skins."""
    c.draw.rounded_rectangle([0, 0, 20 * UNIT - 1, 20 * UNIT - 1], radius=4.2 * UNIT, fill=(20, 18, 24))
    c.shape([(2.6, 16.2), (7.4, 7.4), (12.2, 16.2)], (255, 255, 255), 1.0)
    c.shape([(8.6, 16.2), (10.9, 12.2), (13.2, 16.2)], (189, 183, 189), 1.0)
    pink = SKINS["d_"]["pink"]
    c.stroke((16.1, 4.4), (16.1, 11.4), 2.8, pink)
    c.circle(16.1, 15.8, 1.7, pink)


def save(canvas, size, path):
    # Premultiplied while shrinking, so transparent pixels don't darken the edges.
    canvas.image.convert("RGBa").resize((size, size), Image.BOX).convert("RGBA").save(path)


ICONS = {
    "PrefabGeneration": prefab_generation,
    "TerrainGeneration": terrain_generation,
    "TexturePainting": texture_painting,
    "BlockedAreas": blocked_areas,
    "Settings": settings,
}

folder = Path(__file__).resolve().parent.parent
for prefix, palette in SKINS.items():
    for name, paint in ICONS.items():
        canvas = Canvas()
        paint(canvas, palette)
        save(canvas, SIZE, folder / f"{prefix}{name}.png")

engine_canvas = Canvas()
engine(engine_canvas)
save(engine_canvas, ENGINE_SIZE, folder / "LevelDesignerEngine.png")
