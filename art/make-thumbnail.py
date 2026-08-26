from PIL import Image, ImageDraw, ImageFilter, ImageFont

SRC = r"C:\Users\drwko\Downloads\Game Mods\Schedule 1\Chemist mod\Schermafbeelding 2026-08-25 204001.png"
OUT = r"C:\Users\drwko\SmartChemist\art\thumbnail-1280x720.png"

W, H = 1280, 720
ACCENT = (52, 169, 232)          # shared with Smart Slot Filter and Smart Handlers
INK = (255, 255, 255)
MUTED = (198, 210, 222)

def font(name, size):
    return ImageFont.truetype(rf"C:\Windows\Fonts\{name}", size)

src = Image.open(SRC).convert("RGB")

# Backdrop: the same shot blown up, blurred and darkened, so the cutout sits in
# the game's own colours rather than on a flat rectangle.
scale = max(W / src.width, H / src.height) * 1.7
bg = src.resize((int(src.width * scale), int(src.height * scale)), Image.LANCZOS)
bg = bg.crop(((bg.width - W) // 2, (bg.height - H) // 2,
              (bg.width - W) // 2 + W, (bg.height - H) // 2 + H))
bg = bg.filter(ImageFilter.GaussianBlur(30))
bg = Image.blend(bg, Image.new("RGB", (W, H), (11, 15, 23)), 0.80)

# The clipboard fills most of the source, so the blur alone comes out an even
# grey. A vignette gives the flat field somewhere to fall away to, which is what
# keeps the white card from reading as the only thing on the page.
vign = Image.new("L", (W, H), 0)
ImageDraw.Draw(vign).ellipse((-W // 3, -H // 2, W + W // 3, H + H // 2), fill=255)
bg = Image.composite(bg, Image.new("RGB", (W, H), (6, 8, 13)),
                     vign.filter(ImageFilter.GaussianBlur(160)))

canvas = bg
d = ImageDraw.Draw(canvas)

# From just above the Locker row to below the station list. The Supplies row is
# the only thing on this clipboard that the mod adds; everything around it is
# vanilla, and showing it in place is what makes the tile legible.
crop = src.crop((85, 275, 620, 685))
cs = 1.35
card = crop.resize((int(crop.width * cs), int(crop.height * cs)), Image.LANCZOS)

cx, cy = W - card.width - 58, (H - card.height) // 2

shadow = Image.new("RGBA", (card.width + 80, card.height + 80), (0, 0, 0, 0))
ImageDraw.Draw(shadow).rounded_rectangle(
    (40, 40, 40 + card.width, 40 + card.height), radius=14, fill=(0, 0, 0, 190))
shadow = shadow.filter(ImageFilter.GaussianBlur(22))
canvas.paste(shadow, (cx - 40, cy - 40), shadow)
canvas.paste(card, (cx, cy))

def ring(box, pad=6, radius=10):
    """Box in crop coordinates. Drawn twice: a blurred copy for the glow, then a
    hard line on top, because a single translucent stroke changes colour with
    whatever sits behind it."""
    x0, y0, x1, y1 = box
    r = [cx + int(x0 * cs) - pad, cy + int(y0 * cs) - pad,
         cx + int(x1 * cs) + pad, cy + int(y1 * cs) + pad]
    glow = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    ImageDraw.Draw(glow).rounded_rectangle(r, radius=radius, outline=ACCENT + (255,), width=4)
    blurred = glow.filter(ImageFilter.GaussianBlur(7))
    canvas.paste(blurred, (0, 0), blurred)
    d.rounded_rectangle(r, radius=radius, outline=ACCENT, width=3)

ring((18, 58, 505, 122))     # the Supplies row: label, rack and clear button

x = 60
d.text((x, 232), "SMART", font=font("seguibl.ttf", 76), fill=INK)
d.text((x, 310), "CHEMISTS", font=font("seguibl.ttf", 76), fill=ACCENT)

d.rectangle((x, 416, x + 72, 420), fill=ACCENT)

for i, line in enumerate([
        "They stock their own stations,",
        "so your handlers don't have to.",
]):
    d.text((x, 448 + i * 34), line, font=font("segoeui.ttf", 27), fill=MUTED)

d.text((x, 548), "Mixing stations. Chemistry. Cauldrons.",
       font=font("segoeuii.ttf", 20), fill=(140, 154, 170))

d.text((x, 636), "COOLCRAFTBUILDS", font=font("segoeuib.ttf", 17), fill=(112, 126, 142))

canvas.save(OUT)
print("wrote", OUT, canvas.size)
