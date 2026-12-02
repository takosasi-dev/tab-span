"""TabSpan のアイコンを作る(夜の青緑・画面が橋でつながる)。Pillow だけで描く。

  python tools/make_icons.py

出力(上書き):
  art/icon-1024.png                         元の絵(角丸の地つき)
  art/glyph-1024.png                        地なしの絵(起動画面用)
  pc/src/TabSpan.App/Assets/TabSpan.ico     exe と窓のアイコン(16〜256)
  pc/src/TabSpan.App/Assets/splash.png      PC の起動画面のロゴ(地なし、512)
  pc/src/TabSpan.App/Assets/splash-card.png PC の起動画面(角丸の暗いカードに絵と TabSpan、560x340)
  android/app/src/main/res/mipmap-*/ic_launcher.png
  android/app/src/main/res/drawable-nodpi/splash_logo.png
"""
import pathlib
from PIL import Image, ImageDraw

ROOT = pathlib.Path(__file__).resolve().parent.parent
S = 4  # 4 倍で描いて縮める(なめらかにする)
N = 1024 * S

BG_TOP = (0x15, 0x22, 0x2E)
BG_BOTTOM = (0x0B, 0x12, 0x1A)
TEAL = (0x2E, 0xC4, 0xB6)
INK = (0xE6, 0xED, 0xF3)


def s(v):
    return int(v * S)


def bezier(p0, p1, p2, p3, steps=200):
    pts = []
    for i in range(steps + 1):
        t = i / steps
        u = 1 - t
        x = u ** 3 * p0[0] + 3 * u * u * t * p1[0] + 3 * u * t * t * p2[0] + t ** 3 * p3[0]
        y = u ** 3 * p0[1] + 3 * u * u * t * p1[1] + 3 * u * t * t * p2[1] + t ** 3 * p3[1]
        pts.append((s(x), s(y)))
    return pts


DY = 40  # 全体を縦の真ん中へ寄せる


def box(x0, y0, x1, y1):
    return (s(x0), s(y0 + DY), s(x1), s(y1 + DY))


def glyph(img):
    d = ImageDraw.Draw(img)
    # 橋: PC の画面の上から端末の上へ、弓なりに渡す(画面より先に描き、足元を枠で隠す)
    a, b = (400, 420), (790, 560)
    arc = bezier((a[0], a[1] + DY), (410, 150 + DY), (790, 150 + DY), (b[0], b[1] + DY))
    d.line(arc, fill=TEAL + (255,), width=s(44), joint="curve")
    # PC の画面(青緑の枠、中はうっすら青緑)
    d.rounded_rectangle(box(96, 400, 576, 700), radius=s(40), fill=(0x14, 0x3A, 0x40, 255), outline=TEAL + (255,), width=s(44))
    # 台
    d.rounded_rectangle(box(306, 700, 366, 770), radius=s(8), fill=INK + (140,))
    d.rounded_rectangle(box(226, 760, 446, 800), radius=s(20), fill=INK + (140,))
    # 端末(白の枠、中は映った青緑)
    d.rounded_rectangle(box(640, 540, 940, 728), radius=s(34), fill=(0x1F, 0x7A, 0x74, 255), outline=INK + (255,), width=s(36))


def background():
    img = Image.new("RGBA", (N, N), (0, 0, 0, 0))
    grad = Image.new("RGBA", (N, N))
    gd = ImageDraw.Draw(grad)
    for y in range(N):
        t = y / (N - 1)
        c = tuple(int(BG_TOP[i] * (1 - t) + BG_BOTTOM[i] * t) for i in range(3))
        gd.line((0, y, N, y), fill=c + (255,))
    mask = Image.new("L", (N, N), 0)
    ImageDraw.Draw(mask).rounded_rectangle((0, 0, N - 1, N - 1), radius=s(224), fill=255)
    img.paste(grad, (0, 0), mask)
    return img


def layer(draw_fn):
    img = Image.new("RGBA", (N, N), (0, 0, 0, 0))
    draw_fn(img)
    return img


SURFACE = (0x18, 0x22, 0x2E)
BG = (0x0F, 0x17, 0x20)
LINE = (0x2A, 0x37, 0x46)
MUTED = (0x8F, 0xA3, 0xB5)


def splash_card(glyph_img):
    """PC の起動画面: 角丸の暗いカードに絵と「TabSpan」。角の外は透明(WPF の SplashScreen は透明を生かして出す)。"""
    from PIL import ImageFont
    k = 2  # 2 倍で描いて縮める
    w, h = 560 * k, 340 * k
    card = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    grad = Image.new("RGBA", (w, h))
    gd = ImageDraw.Draw(grad)
    for y in range(h):
        t = y / (h - 1)
        c = tuple(int(SURFACE[i] * (1 - t) + BG[i] * t) for i in range(3))
        gd.line((0, y, w, y), fill=c + (255,))
    mask = Image.new("L", (w, h), 0)
    ImageDraw.Draw(mask).rounded_rectangle((0, 0, w - 1, h - 1), radius=24 * k, fill=255)
    card.paste(grad, (0, 0), mask)
    d = ImageDraw.Draw(card)
    d.rounded_rectangle((0, 0, w - 1, h - 1), radius=24 * k, outline=LINE + (255,), width=2 * k)

    art = glyph_img.crop(glyph_img.getbbox())
    gw = 200 * k
    art = art.resize((gw, int(art.height * gw / art.width)), Image.LANCZOS)
    card.alpha_composite(art, ((w - gw) // 2, 52 * k))

    fonts = pathlib.Path("C:/Windows/Fonts")
    title = ImageFont.truetype(str(fonts / "segoeuib.ttf"), 40 * k)
    d.text((w // 2, 252 * k), "TabSpan", font=title, fill=INK + (255,), anchor="mm")
    # 差し色の短い線(読み込み中の印の代わり。動かない)
    d.rounded_rectangle((w // 2 - 20 * k, 290 * k, w // 2 + 20 * k, 293 * k), radius=2 * k, fill=TEAL + (255,))
    return card.resize((560, 340), Image.LANCZOS)


def main():
    g = layer(glyph)
    full = Image.alpha_composite(background(), g)
    icon = full.resize((1024, 1024), Image.LANCZOS)
    glyph_img = g.resize((1024, 1024), Image.LANCZOS)

    out = {
        "art/icon-1024.png": icon,
        "art/glyph-1024.png": glyph_img,
        "pc/src/TabSpan.App/Assets/splash.png": glyph_img.resize((512, 512), Image.LANCZOS),
        "pc/src/TabSpan.App/Assets/splash-card.png": splash_card(glyph_img),
        "android/app/src/main/res/drawable-nodpi/splash_logo.png": glyph_img.resize((384, 384), Image.LANCZOS),
    }
    for dpi, px in (("mdpi", 48), ("hdpi", 72), ("xhdpi", 96), ("xxhdpi", 144), ("xxxhdpi", 192)):
        out[f"android/app/src/main/res/mipmap-{dpi}/ic_launcher.png"] = icon.resize((px, px), Image.LANCZOS)
    for rel, im in out.items():
        p = ROOT / rel
        p.parent.mkdir(parents=True, exist_ok=True)
        im.save(p)
        print("書いた:", rel)

    ico = ROOT / "pc/src/TabSpan.App/Assets/TabSpan.ico"
    icon.save(ico, sizes=[(16, 16), (20, 20), (24, 24), (32, 32), (40, 40), (48, 48), (64, 64), (256, 256)])
    print("書いた:", ico.relative_to(ROOT))


if __name__ == "__main__":
    main()
