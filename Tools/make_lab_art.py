"""Render the original DEADLOCK atlas. Requires Pillow."""
from pathlib import Path
from PIL import Image, ImageDraw

SIZE = 128
INK = "#10121c"
atlas = Image.new("RGBA", (SIZE * 8, SIZE * 8))


def frame(index, draw):
    img = Image.new("RGBA", (256, 256))
    draw(ImageDraw.Draw(img))
    atlas.paste(img.resize((SIZE, SIZE), Image.Resampling.LANCZOS),
                (index % 8 * SIZE, index // 8 * SIZE))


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
    palette = [("#62c9ee", "#3293c3", "#bff9ff"), ("#ffa356", "#c8663e", "#ffe3aa")]
    main, shade, shine = palette[player]
    for x, lift in ((77, stride * 10), (144, -stride * 10)):
        box(d, (x, 173+lift, x+39, 227+lift), 15, shade)
    box(d, (51, 112, 205, 206), 42, shade)
    box(d, (61, 108, 194, 190), 36, main)
    for x in (45, 176):
        box(d, (x, 127, x+36, 175), 16, main)
    box(d, (42, 28, 214, 153), 55, main)
    box(d, (56, 37, 197, 124), 41, shine, main, 4)
    cx = {0: 126, 1: 150, 2: 104, 3: 126}[facing]
    if facing != 3:
        box(d, (cx-49, 55, cx+49, 121), 26, "#2c5978")
        box(d, (cx-39, 62, cx+39, 100), 17, "#76bfda", "#467f9d", 4)
        line(d, [(cx-29, 81), (cx-8, 70), (cx+13, 70)], "#e1fcff", 6)
        ellipse(d, (cx-15, 93, cx-5, 104), "#172b47", width=2)
        ellipse(d, (cx+9, 93, cx+19, 104), "#172b47", width=2)
    else:
        box(d, (86, 55, 170, 114), 17, shade)
        for y in (71, 90):
            line(d, [(101, y), (155, y)], shine, 6)
    box(d, (105, 160, 151, 179), 7, shine, width=4)


def zombie(d, stride, attack):
    for x, lift in ((76, stride * 12), (145, -stride * 12)):
        box(d, (x, 161+lift, x+38, 228+lift), 16, "#645b79")
    d.polygon([(55, 112), (201, 111), (207, 181), (181, 206), (155, 190),
               (129, 208), (104, 191), (78, 203), (53, 185)], fill="#d1c6bb", outline=INK, width=8)
    line(d, [(124, 128), (121, 172), (145, 188)], "#e09b86", 9)
    for x, shift in ((40, -attack*11), (177, attack*11)):
        box(d, (x+shift, 122, x+41+shift, 164), 15, "#83b282")
    ellipse(d, (42, 28, 213, 145), "#81b47f")
    ellipse(d, (46, 32, 199, 120), "#add092", "#80b279", 5)
    line(d, [(99, 38), (95, 62), (114, 68)], "#66537b", 7)
    ellipse(d, (78, 72, 107, 97), "#f5d1a0", width=5)
    ellipse(d, (144, 67, 168, 94), "#f2dbb1", width=5)
    ellipse(d, (115, 103, 159, 127+attack*8), "#594254", width=5)
    box(d, (124, 105, 136, 118), 3, "#f2dfbd", width=2)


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

target = Path(__file__).resolve().parents[1] / "Assets" / "Resources" / "LabAtlas.png"
target.parent.mkdir(parents=True, exist_ok=True)
atlas.save(target, optimize=True)
