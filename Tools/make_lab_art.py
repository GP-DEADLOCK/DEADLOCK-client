"""Render the original DEADLOCK atlas. Requires Pillow."""
from pathlib import Path
from PIL import Image, ImageDraw

SIZE = 256
PADDING = 4
PITCH = SIZE + PADDING * 2
SUPERSAMPLE = 3
INK = "#121a29"
atlas = Image.new("RGBA", (PITCH * 8, PITCH * 8))


class VectorDraw:
    """Rasterize the 256-unit drawing on a supersampled canvas."""

    def __init__(self, image):
        self.draw = ImageDraw.Draw(image)

    def shape(self, operation, points, **style):
        coordinates = [tuple(round(v * SUPERSAMPLE) for v in point) for point in points]
        if "width" in style:
            style["width"] = round(style["width"] * SUPERSAMPLE)
        operation(coordinates, **style)

    def rounded_rectangle(self, bounds, radius, **style):
        self.shape(self.draw.rounded_rectangle, [bounds[:2], bounds[2:]], radius=radius * SUPERSAMPLE, **style)

    def ellipse(self, bounds, **style):
        self.shape(self.draw.ellipse, [bounds[:2], bounds[2:]], **style)

    def rectangle(self, bounds, **style):
        self.shape(self.draw.rectangle, [bounds[:2], bounds[2:]], **style)

    def line(self, points, **style):
        self.shape(self.draw.line, points, **style)

    def polygon(self, points, **style):
        self.shape(self.draw.polygon, points, **style)


def frame(index, draw):
    img = Image.new("RGBA", (SIZE * SUPERSAMPLE, SIZE * SUPERSAMPLE))
    draw(VectorDraw(img))
    img = img.resize((SIZE, SIZE), Image.Resampling.LANCZOS)
    x, y = index % 8 * PITCH + PADDING, index // 8 * PITCH + PADDING
    atlas.paste(img, (x, y))
    # Copy the frame boundary into its gutter for filtered edge samples.
    for left, top, right, bottom, dx, dy in (
        (0, 0, 1, SIZE, -PADDING, 0), (SIZE - 1, 0, SIZE, SIZE, SIZE, 0),
        (0, 0, SIZE, 1, 0, -PADDING), (0, SIZE - 1, SIZE, SIZE, 0, SIZE),
    ):
        strip = img.crop((left, top, right, bottom))
        width = PADDING if dx else SIZE
        height = PADDING if dy else SIZE
        atlas.paste(strip.resize((width, height), Image.Resampling.BILINEAR), (x + dx, y + dy))

def box(d, bounds, radius, color, edge=INK, width=8):
    d.rounded_rectangle(bounds, radius, fill=color, outline=edge, width=width)


def ellipse(d, bounds, color, edge=INK, width=8):
    d.ellipse(bounds, fill=color, outline=edge, width=width)


def line(d, points, fill, width):
    d.line(points, fill=fill, width=width, joint="curve")


def floor(d, variant):
    colors = ["#303b4c", "#344458", "#324654", "#394359", "#3f4155", "#334a4c"]
    c = colors[variant]
    d.rectangle((0, 0, 255, 255), fill="#1c2535")
    box(d, (4, 4, 251, 251), 16, c, "#1a2332", 4)
    d.polygon([(15, 25), (23, 11), (241, 11), (224, 25)], fill="#546275")
    d.polygon([(18, 232), (240, 232), (240, 247), (20, 247)], fill="#283242")
    for x in (24, 231):
        for y in (38, 218):
            ellipse(d, (x-5, y-5, x+5, y+5), "#8997a6", "#252e3e", 3)
    for x in (63, 84, 105, 126):
        line(d, [(x, 208), (x+16, 199)], "#3b495d", 4)


def wall(d):
    d.rectangle((0, 0, 255, 255), fill="#131b29")
    box(d, (3, 3, 253, 240), 17, "#282e44", "#101622", 7)
    box(d, (9, 8, 247, 170), 12, "#596577", "#252c3d", 7)
    box(d, (18, 17, 236, 118), 9, "#758299", "#515d70", 4)
    box(d, (28, 34, 222, 99), 9, "#606d84", "#66758b", 3)
    line(d, [(18, 138), (237, 138)], "#9daab4", 8)
    line(d, [(21, 193), (234, 193)], "#3f4a61", 8)
    for x in (31, 221):
        ellipse(d, (x-8, 55, x+8, 71), "#bbc9d5", "#3b475e", 4)


def cargo(d, kind):
    if kind in ("desk", "shelf", "lab"):
        box(d, (18, 54, 237, 221), 24, "#34384f")
        box(d, (18, 39, 237, 185), 21, "#89716b")
        box(d, (28, 47, 222, 80), 13, "#b19482", "#b19482", 2)
        if kind == "desk":
            box(d, (56, 57, 170, 129), 11, "#222d45")
            box(d, (66, 65, 161, 113), 7, "#75ddd5", "#2f7791", 5)
            line(d, [(79, 99), (105, 80), (131, 96), (146, 78)], "#d8fff0", 5)
            box(d, (73, 135, 162, 155), 6, "#555e77", width=5)
        elif kind == "shelf":
            for y in (91, 139):
                box(d, (39, y, 217, y+36), 6, "#43364a", width=5)
                for x, col in zip((50, 82, 114, 146, 178), ("#7bb1bc", "#c8a87a", "#a5aa78", "#a58ab2", "#cf8277")):
                    box(d, (x, y-9, x+24, y+26), 4, col, width=4)
        else:
            for x, col in ((66, "#8fe5ae"), (114, "#de93de"), (162, "#f8c67a")):
                box(d, (x, 77, x+32, 151), 11, col, width=6)
                line(d, [(x+8, 89), (x+8, 127)], "#f2f4d5", 5)
                box(d, (x-2, 59, x+34, 79), 6, "#495275", width=4)
    else:
        palette = {"ammo": ("#3e807d", "#9ae7c5"), "supply": ("#645661", "#f8c975"),
                   "heal": ("#ebe4df", "#f46d79"), "barrier": ("#7d512f", "#ffc55e"),
                   "generator": ("#4e536f", "#ffd878"), "crate": ("#495972", "#8b9cb2")}
        base, bright = palette[kind]
        box(d, (20, 56, 236, 225), 24, "#262b40")
        box(d, (20, 38, 236, 198), 21, base)
        box(d, (31, 48, 224, 85), 12, bright, width=5)
        if kind in ("barrier", "supply"):
            for x in (41, 89, 137, 185):
                line(d, [(x, 177), (x+28, 111)], bright, 16)
        elif kind == "heal":
            box(d, (95, 88, 160, 168), 9, bright, width=5)
            box(d, (84, 105, 171, 152), 8, bright, edge=bright, width=1)
        elif kind == "ammo":
            for x in (78, 118, 158):
                box(d, (x, 98, x+24, 171), 10, bright, width=5)
        elif kind == "generator":
            box(d, (47, 94, 154, 165), 11, "#1e2942")
            d.polygon([(110, 98), (78, 134), (99, 134), (88, 161),
                       (127, 124), (106, 124)], fill=bright)
            for y in (108, 140):
                ellipse(d, (177, y, 199, y+22), "#a5f0c2", width=5)
        else:
            line(d, [(64, 110), (192, 162)], bright, 10)
            line(d, [(192, 110), (64, 162)], bright, 10)


def power_unit(d, state):
    lamp = ("#f37177", "#ffcc72", "#90f2ae")[state]
    line(d, [(2, 193), (27, 193), (43, 157)], "#252635", 18)
    line(d, [(212, 158), (235, 195), (254, 195)], "#252635", 18)
    line(d, [(2, 193), (27, 193), (43, 157)], "#cf9c61", 7)
    line(d, [(212, 158), (235, 195), (254, 195)], "#79a6b0", 7)
    box(d, (13, 45, 243, 211), 17, "#343a4c")
    box(d, (21, 35, 235, 185), 15, "#65758a")
    box(d, (40, 53, 131, 165), 10, "#1b2534")
    d.polygon([(91, 65), (61, 113), (83, 113), (73, 151),
               (114, 100), (91, 100)], fill=("#727c87", lamp, lamp)[state])
    for y in (68, 91, 114):
        line(d, [(153, y), (211, y)], "#323b4d", 9)
    ellipse(d, (169, 132, 194, 157), lamp, width=4)
    line(d, [(34, 190), (221, 190)], "#929baa", 5)


def interior(d, kind):
    if kind in ("writing_desk", "files", "cabinet"):
        box(d, (19, 41, 237, 210), 16, "#414751")
        if kind == "writing_desk":
            box(d, (21, 42, 235, 155), 16, "#927e75")
            box(d, (50, 66, 109, 117), 5, "#d0c8b5", width=4)
            line(d, [(134, 113), (185, 74)], "#4b566c", 7)
        else:
            box(d, (31, 46, 225, 187), 12, "#788694" if kind == "files" else "#646f83")
            if kind == "files":
                for y in (71, 114, 157):
                    line(d, [(41, y+12), (215, y+12)], "#465063", 5)
                    box(d, (108, y-8, 147, y+2), 3, "#c3baa6", width=3)
            else:
                line(d, [(128, 53), (128, 177)], "#404a5d", 6)
                for x in (109, 147):
                    line(d, [(x, 104), (x, 127)], "#b4b9bc", 6)
    elif kind == "chair":
        box(d, (58, 32, 198, 91), 19, "#617184")
        box(d, (61, 78, 195, 167), 20, "#8594a5")
        line(d, [(87, 166), (75, 215)], "#516176", 15)
        line(d, [(172, 166), (184, 215)], "#516176", 15)
    elif kind == "cart":
        box(d, (24, 52, 232, 184), 20, "#829ca4")
        box(d, (39, 62, 219, 132), 12, "#c2d7d4")
        for x, color in ((64, "#bc7685"), (119, "#6998a4"), (178, "#cfb47f")):
            box(d, (x, 73, x+24, 112), 7, color, width=4)
        for x in (45, 176):
            ellipse(d, (x, 176, x+32, 208), "#364254")
    elif kind == "wood":
        box(d, (36, 48, 220, 204), 11, "#876747")
        for y in (79, 119, 159):
            line(d, [(43, y), (213, y)], "#634a39", 6)
        line(d, [(52, 186), (202, 67)], "#b1895e", 15)
    elif kind == "battery":
        box(d, (29, 61, 227, 199), 15, "#55605e")
        box(d, (49, 42, 83, 70), 6, "#bf7470")
        box(d, (167, 42, 202, 70), 6, "#8fabb4")
        for x in (68, 110, 152):
            box(d, (x, 102, x+31, 158), 6, "#788b7a")
    else:
        box(d, (88, 38, 169, 83), 10, "#7e8a98")
        box(d, (22, 67, 234, 185), 18, "#805c51")
        line(d, [(30, 116), (226, 116)], "#533c3d", 8)
        for x in (63, 164):
            box(d, (x, 105, x+30, 135), 5, "#c3a777", width=4)


def door(d, state):
    box(d, (14, 29, 241, 229), 19, "#28304a")
    box(d, (28, 64, 227, 206), 10, "#151e2c")
    offset = state * 30
    for x1, x2 in ((37, 126-offset), (130+offset, 218)):
        if x2 > x1:
            box(d, (x1, 82, x2, 197), 6, "#65768c", width=5)
    light = "#e76779" if state == 0 else "#8df5b4"
    box(d, (65, 40, 191, 65), 9, light, width=5)
    line(d, [(42, 213), (213, 213)], light, 6)


def laboratory_fixture(d, kind):
    if kind == "bed":
        box(d, (21, 37, 235, 217), 27, "#52647b")
        box(d, (35, 48, 222, 191), 21, "#c0e5df")
        box(d, (44, 59, 113, 176), 18, "#f0e8e3")
        box(d, (119, 49, 218, 187), 15, "#62a5a8")
        line(d, [(165, 90), (165, 142)], "#dafff0", 10)
        line(d, [(139, 116), (191, 116)], "#dafff0", 10)
    else:
        shell = "#775e72" if kind == "medicine" else "#4c6077"
        box(d, (23, 33, 233, 218), 23, shell)
        box(d, (36, 48, 222, 99), 12, "#8196a6")
        box(d, (46, 113, 211, 187), 10, "#252c46")
        if kind == "medicine":
            line(d, [(128, 126), (128, 172)], "#ffd0cb", 12)
            line(d, [(103, 149), (153, 149)], "#ffd0cb", 12)
        else:
            for x, color in ((65, "#b3e8c8"), (102, "#ffd584"), (138, "#de9d97")):
                ellipse(d, (x, 132, x+24, 156), color, width=4)
            line(d, [(55, 171), (190, 171)], "#718db2", 6)


def suit(d, player, facing, stride):
    main, shade, light = (
        ("#51c6de", "#25708d", "#a5f1ee"),
        ("#ee9e5c", "#a54d42", "#ffd398"),
    )[player]
    cx = (128, 156, 100, 128)[facing]
    # Pressure boots, utility backpack, and a separate high-collared jacket.
    for x, lift in ((69, stride * 13), (143, -stride * 13)):
        box(d, (x, 162 + lift, x + 45, 233 + lift), 19, "#313d55", width=9)
        box(d, (x + 10, 199 + lift, x + 35, 219 + lift), 8, "#607a8f", edge=None)
    pack = 37 if facing == 1 else 170
    box(d, (pack, 91, pack + 51, 186), 19, shade, width=9)
    box(d, (55, 106, 202, 208), 40, shade, width=10)
    box(d, (65, 111, 192, 181), 34, main, edge=None)
    for x in (40, 175):
        box(d, (x, 130, x + 38, 180), 17, main, width=7)
        line(d, [(x + 10, 164), (x + 28, 164)], light, 4)
    box(d, (49, 24, 206, 144), 47, main, width=10)
    box(d, (62, 34, 193, 106), 34, light, edge=None)
    if facing != 3:
        box(d, (cx - 42, 49, cx + 42, 119), 25, "#233f5b", width=8)
        box(d, (cx - 33, 59, cx + 33, 88), 14, "#6eb5c6", edge=None)
        line(d, [(cx - 22, 76), (cx - 10, 66), (cx + 9, 66)], "#d9fff9", 6)
        for eye in (-14, 12):
            ellipse(d, (cx + eye, 87, cx + eye + 7, 99), "#def9ec", edge=None)
    else:
        box(d, (89, 51, 167, 112), 15, shade, width=7)
        for y in (69, 89):
            line(d, [(103, y), (152, y)], light, 6)
    box(d, (102, 153, 154, 183), 10, "#26364b", width=5)
    ellipse(d, (116, 159, 137, 177), light, edge=None)
    line(d, [(126, 162), (126, 174)], shade, 4)


def zombie(d, stride, attack):
    for x, lift in ((70, stride * 12), (145, -stride * 12)):
        box(d, (x, 166 + lift, x + 43, 232 + lift), 17, "#514762", width=9)
        line(d, [(x + 10, 212 + lift), (x + 32, 212 + lift)], "#847086", 5)
    box(d, (53, 105, 202, 204), 39, "#bca59e", width=10)
    box(d, (63, 111, 190, 165), 27, "#e0cfc1", edge=None)
    line(d, [(104, 139), (119, 165), (113, 186)], "#8e5867", 8)
    for x, shift in ((35, -attack * 14), (177, attack * 14)):
        box(d, (x + shift, 127, x + 46 + shift, 171), 16, "#81a77d", width=8)
    ellipse(d, (45, 22, 209, 147), "#73a278", width=10)
    ellipse(d, (57, 31, 195, 116), "#adcc8d", edge=None)
    line(d, [(96, 40), (89, 58), (112, 70)], "#664a69", 7)
    ellipse(d, (76, 74, 113, 107), "#fbd19a", width=6)
    ellipse(d, (145, 64, 177, 94), "#fff0bd", width=6)
    ellipse(d, (94, 83, 101, 96), "#372c42", edge=None)
    ellipse(d, (159, 72, 166, 84), "#372c42", edge=None)
    box(d, (119, 101, 173, 130 + attack * 9), 12, "#543a50", width=6)
    box(d, (128, 106, 141, 118), 4, "#fff0ce", edge=None)


def effect(d, kind):
    if kind == "shadow":
        ellipse(d, (14, 87, 242, 169), (5, 10, 20, 154), edge=None)
    elif kind in ("spark", "blast"):
        points = [(128, 13), (151, 93), (235, 127), (151, 151), (128, 243),
                  (102, 153), (18, 127), (102, 102)]
        d.polygon(points, fill="#ffe194", outline="#6c492e", width=9)
        d.polygon([(128, 57), (148, 118), (199, 127), (146, 139),
                   (128, 199), (114, 141), (57, 128), (114, 114)], fill="#fff7cb")
    elif kind == "fuse":
        box(d, (61, 43, 196, 212), 35, "#8ce9da")
        for y in (36, 170):
            box(d, (51, y, 205, y+44), 15, "#ffce73")
        line(d, [(85, 118), (105, 92), (151, 151), (175, 119)], "#eaffee", 8)
    elif kind == "pipe":
        line(d, [(0, 136), (152, 136), (152, 22)], INK, 36)
        line(d, [(0, 132), (152, 132), (152, 22)], "#6b8193", 20)
        line(d, [(0, 128), (146, 128), (146, 22)], "#b2c1cc", 6)
        box(d, (128, 82, 171, 113), 7, "#ad8572", width=5)
    elif kind == "light":
        box(d, (16, 95, 240, 155), 21, "#405369")
        box(d, (33, 105, 223, 145), 12, "#adf6e4", "#6f9fae", 5)
    elif kind == "stripe":
        box(d, (9, 173, 247, 220), 9, "#252631", width=4)
        for x in (30, 80, 130, 180):
            line(d, [(x, 210), (x+20, 182)], "#be985d", 15)
    elif kind == "gun":
        box(d, (55, 123, 110, 187), 12, "#484f69")
        box(d, (22, 73, 212, 148), 16, "#62738b")
        box(d, (180, 87, 246, 130), 10, "#30384d")
        line(d, [(43, 91), (157, 91)], "#add6e1", 11)


for i in range(6):
    frame(i, lambda d, i=i: floor(d, i))
frame(6, wall)
for i, prop in enumerate(("desk", "shelf", "lab", "generator", "ammo", "supply", "heal", "barrier", "crate"), 7):
    frame(i, lambda d, prop=prop: cargo(d, prop))
for i in range(4):
    frame(16+i, lambda d, i=i: door(d, i))
for player in range(2):
    for facing in range(4):
        for stride in range(3):
            frame(20+player*12+facing*3+stride, lambda d, p=player, f=facing, s=stride: suit(d, p, f, s-1))
for i in range(3):
    frame(44+i, lambda d, i=i: zombie(d, i-1, 0))
frame(47, lambda d: zombie(d, 0, 1))
for i, kind in enumerate(("shadow", "spark", "blast", "fuse", "pipe", "light", "stripe", "gun"), 48):
    frame(i, lambda d, kind=kind: effect(d, kind))
for i, kind in enumerate(("bed", "medicine", "controls"), 56):
    frame(i, lambda d, kind=kind: laboratory_fixture(d, kind))
for i, kind in enumerate(("chair", "cart", "wood", "battery", "toolbox"), 59):
    frame(i, lambda d, kind=kind: interior(d, kind))
# Architecture is rendered by Unity. Reuse unused wall/floor frames for power states.
for i in range(3):
    frame(i, lambda d, state=i: power_unit(d, state))
for i, kind in enumerate(("writing_desk", "files", "cabinet"), 3):
    frame(i, lambda d, kind=kind: interior(d, kind))

target = Path(__file__).resolve().parents[1] / "Assets" / "Resources" / "LabAtlas.png"
target.parent.mkdir(parents=True, exist_ok=True)
atlas.save(target, optimize=True)
