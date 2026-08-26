from PIL import Image, ImageDraw

# One source of truth for the shape, in a 0..100 space, so the raster exports and
# the SVG cannot drift apart.
BG     = (18, 22, 30)
ACCENT = (52, 169, 232)
INK    = (255, 255, 255)
# Blended flat rather than drawn with alpha: ImageDraw replaces pixels instead of
# compositing, so a translucent stroke would shift colour with whatever page the
# icon is shown on.
EDGE   = tuple(round(a * 0.27 + b * 0.73) for a, b in zip(ACCENT, BG))

# The same accent cube as Smart Slot Filter and Smart Handlers, so the three read
# as a set. There it drops into a funnel and gets shared out; here it is in
# transit -- a tall supply cabinet on the left, a station on the right, and the
# cube on its way across. That is the whole mod in one picture, and it survives
# being shrunk: two colours, straight edges, no small detail.
CABINET      = (8, 24, 36, 88)     # tall: stock
CABINET_FILL = (13, 36, 31, 83)
CUBE         = (42, 30, 60, 48)    # in transit, between the two
STATION      = (64, 50, 94, 88)    # wide and low: the workbench
STATION_FILL = (69, 64, 89, 83)

CUBE_R  = 4
BOX_R   = 5
FILL_R  = 2.5

S = 8  # supersample factor


def render(px):
    n = px * S
    k = n / 100.0
    img = Image.new("RGBA", (n, n), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)

    d.rounded_rectangle((0, 0, n - 1, n - 1), radius=int(23 * k), fill=BG + (255,))
    d.rounded_rectangle((int(2.5 * k), int(2.5 * k), n - 1 - int(2.5 * k), n - 1 - int(2.5 * k)),
                        radius=int(20 * k), outline=EDGE + (255,), width=max(1, int(1.2 * k)))

    for box, fill, radius in ((CABINET, CABINET_FILL, BOX_R), (STATION, STATION_FILL, BOX_R)):
        d.rounded_rectangle(tuple(v * k for v in box), radius=int(radius * k), fill=INK + (255,))
        d.rounded_rectangle(tuple(v * k for v in fill), radius=int(FILL_R * k), fill=ACCENT + (255,))

    d.rounded_rectangle(tuple(v * k for v in CUBE), radius=int(CUBE_R * k), fill=ACCENT + (255,))

    return img.resize((px, px), Image.LANCZOS)


def svg():
    parts = []
    for box, fill, radius in ((CABINET, CABINET_FILL, BOX_R), (STATION, STATION_FILL, BOX_R)):
        parts.append(f'  <rect x="{box[0]}" y="{box[1]}" width="{box[2]-box[0]}" '
                     f'height="{box[3]-box[1]}" rx="{radius}" fill="rgb{INK}"/>')
        parts.append(f'  <rect x="{fill[0]}" y="{fill[1]}" width="{fill[2]-fill[0]}" '
                     f'height="{fill[3]-fill[1]}" rx="{FILL_R}" fill="rgb{ACCENT}"/>')
    parts.append(f'  <rect x="{CUBE[0]}" y="{CUBE[1]}" width="{CUBE[2]-CUBE[0]}" '
                 f'height="{CUBE[3]-CUBE[1]}" rx="{CUBE_R}" fill="rgb{ACCENT}"/>')
    shapes = "\n".join(parts)
    return f'''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 100 100" width="512" height="512">
  <rect width="100" height="100" rx="23" fill="rgb{BG}"/>
  <rect x="2.5" y="2.5" width="95" height="95" rx="20" fill="none"
        stroke="rgb{EDGE}" stroke-width="1.2"/>
{shapes}
</svg>
'''


if __name__ == "__main__":
    import io, os
    out = os.path.dirname(os.path.abspath(__file__))
    for px in (512, 256, 128, 64):
        render(px).save(os.path.join(out, f"logo-{px}.png"))
    io.open(os.path.join(out, "logo.svg"), "w", encoding="utf-8", newline="\n").write(svg())

    # Light and dark side by side: an icon that only works on one of them is an
    # icon that will look wrong somewhere.
    sheet = Image.new("RGB", (760, 200), (245, 246, 248))
    x = 24
    for px in (128, 64, 32):
        sheet.paste(render(px), (x, (200 - px) // 2), render(px)); x += px + 28
    sheet.paste(Image.new("RGB", (360, 200), (24, 27, 33)), (400, 0))
    x = 424
    for px in (128, 64, 32):
        sheet.paste(render(px), (x, (200 - px) // 2), render(px)); x += px + 28
    sheet.save(os.path.join(out, "logo-sheet.png"))
    print("ok")
