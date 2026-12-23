#!/usr/bin/env python3
"""RetroMeter meter faces generator.
Creator: Sina Jahanbakhsh

Builds true-mm SVGs for the scale plate (38x25 mm) and label plate (38x15 mm + dome)
for CPU / GPU / RAM, in two colourways, plus an A4 print sheet and preview.
All text is converted to vector outlines (Barlow Condensed, OFL) so no fonts are needed.
Usage: python3 make_faces.py FONT_DIR OUT_DIR
"""
import math, os, sys
from fontTools.ttLib import TTFont
from fontTools.pens.svgPathPen import SVGPathPen
from fontTools.pens.transformPen import TransformPen

FONT_DIR, OUT = sys.argv[1], sys.argv[2]
FONTS = {k: TTFont(os.path.join(FONT_DIR, f)) for k, f in
         [("med", "BC-Medium.ttf"), ("semi", "BC-SemiBold.ttf"), ("bold", "BC-Bold.ttf")]}

# ---------------- geometry (mm, measured from Sina's photos) ----------------
W, H = 38.0, 25.0            # scale plate
PIV = (19.0, 28.5)           # needle pivot, in scale-plate coords (3.5 mm below its bottom edge)
SWEEP = 35.0                 # needle swing, degrees each side of vertical
R_ARC = 21.0                 # main scale arc radius
LH = 14.85                   # label plate rectangle height
DOME_C, DOME_R = (19.0, 4.5), 9.6   # label dome circle (label coords)
HOLE_D, HOLES = 2.3, [(3.5, 10.2), (34.5, 10.2)]
NOTCH_X, NOTCH_R = [6.0, 32.0], 1.7
BLEED = 1.0
CREATOR = "Sina Jahanbakhsh"

METERS = [
    ("CPU", "PROCESSOR LOAD"),
    ("GPU", "GRAPHICS LOAD"),
    ("RAM", "MEMORY USAGE"),
]
THEMES = {
    "classic": dict(bg="#F1E8D0", ink="#1B1B1B", soft="#6B6355", red="#C4262E", cut="#9A9A9A"),
    "navy":    dict(bg="#14235E", ink="#ECEEF3", soft="#AEB6CC", red="#E0503F", cut="#7F8AA8"),
}

def f(v): return f"{v:.3f}".rstrip("0").rstrip(".")

def text_path(txt, font, cap, x, y, anchor="middle", rot=0.0, track=0.0):
    """Outline text. cap = cap height in mm, (x,y) = baseline anchor; rot degrees clockwise;
    track = extra letter spacing in mm."""
    tt = FONTS[font]
    upm = tt["head"].unitsPerEm
    caph = getattr(tt["OS/2"], "sCapHeight", 0) or 0.7 * upm
    s = cap / caph
    cmap, gs, hmtx = tt.getBestCmap(), tt.getGlyphSet(), tt["hmtx"]
    names = [cmap[ord(c)] for c in txt]
    adv = [hmtx[n][0] * s + track for n in names]
    width = sum(adv) - track
    x0 = {"middle": -width / 2, "start": 0, "end": -width}[anchor]
    pen = SVGPathPen(gs)
    a = math.radians(rot); ca, sa = math.cos(a), math.sin(a)
    cx = x0
    for n, ad in zip(names, adv):
        # local glyph coords (font units, y up) -> mm, y down, rotate, translate
        # glyph (gx, gy-up) -> local (cx+s*gx, -s*gy) -> rotate clockwise by rot -> translate
        t = (s * ca, s * sa, s * sa, -s * ca, x + cx * ca, y + cx * sa)
        tp = TransformPen(pen, t)
        gs[n].draw(tp)
        cx += ad
    return pen.getCommands(), width

def P(r, deg, piv=PIV):
    a = math.radians(deg)
    return piv[0] + r * math.sin(a), piv[1] - r * math.cos(a)

def ang(v): return -SWEEP + 2 * SWEEP * v / 100.0

def arc(r, d0, d1, piv=PIV):
    x0, y0 = P(r, d0, piv); x1, y1 = P(r, d1, piv)
    large = 1 if abs(d1 - d0) > 180 else 0
    return f"M{f(x0)} {f(y0)} A{f(r)} {f(r)} 0 {large} 1 {f(x1)} {f(y1)}"

def band(r0, r1, d0, d1):
    a0, b0 = P(r1, d0), P(r1, d1); c0, e0 = P(r0, d1), P(r0, d0)
    return (f"M{f(a0[0])} {f(a0[1])} A{f(r1)} {f(r1)} 0 0 1 {f(b0[0])} {f(b0[1])} "
            f"L{f(c0[0])} {f(c0[1])} A{f(r0)} {f(r0)} 0 0 0 {f(e0[0])} {f(e0[1])} Z")

# ---------------- outlines ----------------
def scale_outline():
    r = 0.6
    nx0, nx1, ny = 11.0, 27.0, 21.8      # notch
    hx0, hx1, hr = 14.3, 23.7, 7.7       # hump in notch (peaks ~20.2)
    return (f"M{r} 0 H{W-r} A{r} {r} 0 0 1 {W} {r} V{H-r} A{r} {r} 0 0 1 {W-r} {H} "
            f"H{nx1} V{ny} H{hx1} A{hr} {hr} 0 0 0 {hx0} {ny} H{nx0} V{H} "
            f"H{r} A{r} {r} 0 0 1 0 {H-r} V{r} A{r} {r} 0 0 1 {r} 0 Z")

def label_outline():
    r, fr = 0.6, 1.0
    cx, cy = DOME_C
    dx = math.sqrt((DOME_R + fr) ** 2 - (cy + fr) ** 2)
    k = DOME_R / (DOME_R + fr)
    tlx, tly = cx - dx * k, cy - (cy + fr) * k
    d = (f"M{r} 0 H{f(cx-dx)} A{fr} {fr} 0 0 0 {f(tlx)} {f(tly)} "
         f"A{DOME_R} {DOME_R} 0 0 1 {f(2*cx-tlx)} {f(tly)} A{fr} {fr} 0 0 0 {f(cx+dx)} 0 "
         f"H{W-r} A{r} {r} 0 0 1 {W} {r} V{f(LH-r)} A{r} {r} 0 0 1 {W-r} {LH} ")
    for nx in sorted(NOTCH_X, reverse=True):
        d += f"H{f(nx+NOTCH_R)} A{NOTCH_R} {NOTCH_R} 0 0 0 {f(nx-NOTCH_R)} {LH} "
    d += f"H{r} A{r} {r} 0 0 1 0 {f(LH-r)} V{r} A{r} {r} 0 0 1 {r} 0 Z"
    for hx, hy in HOLES:
        hr = HOLE_D / 2
        d += f" M{f(hx-hr)} {hy} a{hr} {hr} 0 1 0 {HOLE_D} 0 a{hr} {hr} 0 1 0 {-HOLE_D} 0 Z"
    return d

# ---------------- artwork ----------------
def scale_art(meter, th):
    name, _ = meter
    g = []
    ink, red, soft = th["ink"], th["red"], th["soft"]
    # red zone 80-100, just outside the arc, under the ticks
    g.append(f'<path d="{band(R_ARC, R_ARC+1.0, ang(80), ang(100))}" fill="{red}"/>')
    # main arc + thin inner arc
    g.append(f'<path d="{arc(R_ARC, ang(0), ang(100))}" fill="none" stroke="{ink}" stroke-width="0.32"/>')
    g.append(f'<path d="{arc(R_ARC-0.7, ang(0), ang(100))}" fill="none" stroke="{soft}" stroke-width="0.1"/>')
    # ticks: major every 10 (also run inward to the thin arc), minor every 2
    for v in range(0, 101, 2):
        major = v % 10 == 0
        col = ink if v <= 80 else (th["bg"] if not major else ink)
        if v > 80 and not major: col = th["bg"]
        r0 = R_ARC - (0.7 if major else 0)
        r1 = R_ARC + (1.45 if major else 0.75)
        x0, y0 = P(r0, ang(v)); x1, y1 = P(r1, ang(v))
        sw = 0.28 if major else 0.14
        g.append(f'<line x1="{f(x0)}" y1="{f(y0)}" x2="{f(x1)}" y2="{f(y1)}" stroke="{col}" '
                 f'stroke-width="{sw}" stroke-linecap="butt"/>')
    # numbers outside the arc, turned with the needle
    for v in range(0, 101, 10):
        x, y = P(R_ARC + 1.85, ang(v))
        d, _ = text_path(str(v), "semi", 1.5, x, y, rot=ang(v))
        g.append(f'<path d="{d}" fill="{red if v > 80 else ink}"/>')
    # centre legend
    d, _ = text_path("%", "semi", 2.4, PIV[0], 14.6)
    g.append(f'<path d="{d}" fill="{ink}"/>')
    d, _ = text_path(name, "bold", 1.2, PIV[0], 16.9, track=0.4)
    g.append(f'<path d="{d}" fill="{soft}"/>')
    return "\n".join(g)

def label_art(meter, th):
    name, sub = meter
    ink, red, soft = th["ink"], th["red"], th["soft"]
    g = []
    d, wname = text_path(name, "bold", 4.6, 19.0, 6.9, track=0.9)
    g.append(f'<path d="{d}" fill="{ink}"/>')
    d, wsub = text_path(sub, "semi", 1.05, 19.0, 9.55, track=0.32)
    g.append(f'<path d="{d}" fill="{soft}"/>')
    # red rules either side of the subtitle
    yl = 9.55 - 0.52
    for s in (-1, 1):
        x0 = 19.0 + s * (wsub / 2 + 0.9); x1 = 19.0 + s * (wsub / 2 + 3.6)
        g.append(f'<line x1="{f(x0)}" y1="{f(yl)}" x2="{f(x1)}" y2="{f(yl)}" stroke="{red}" stroke-width="0.22"/>')
    # thin decorative line following the dome
    cx, cy = DOME_C; rr = DOME_R - 0.9
    dd = math.degrees(math.acos((cy - 0.9) / rr))
    p0 = (cx - rr * math.sin(math.radians(dd)), cy - rr * math.cos(math.radians(dd)))
    p1 = (2 * cx - p0[0], p0[1])
    g.append(f'<path d="M{f(p0[0])} {f(p0[1])} A{f(rr)} {f(rr)} 0 0 1 {f(p1[0])} {f(p1[1])}" '
             f'fill="none" stroke="{soft}" stroke-width="0.12"/>')
    return "\n".join(g)

def part_group(kind, meter, th, with_cut=True):
    outline = scale_outline() if kind == "scale" else label_outline()
    art = scale_art(meter, th) if kind == "scale" else label_art(meter, th)
    s = [f'<g id="artwork">',
         f'<path d="{outline}" fill="{th["bg"]}" stroke="{th["bg"]}" stroke-width="{2*BLEED}" '
         f'stroke-linejoin="round" fill-rule="evenodd"/>',
         art, '</g>']
    if with_cut:
        s.append(f'<g id="cut-line"><path d="{outline}" fill="none" stroke="{th["cut"]}" '
                 f'stroke-width="0.08" fill-rule="evenodd"/></g>')
    return "\n".join(s)

def bbox(kind):
    if kind == "scale": return (-BLEED, -BLEED, W + 2 * BLEED, H + 2 * BLEED)
    top = DOME_C[1] - DOME_R
    return (-BLEED, top - BLEED, W + 2 * BLEED, LH - top + 2 * BLEED)

def svg_doc(body, x, y, w, h, title):
    return (f'<?xml version="1.0" encoding="UTF-8"?>\n'
            f'<svg xmlns="http://www.w3.org/2000/svg" width="{f(w)}mm" height="{f(h)}mm" '
            f'viewBox="{f(x)} {f(y)} {f(w)} {f(h)}">\n<title>{title}</title>\n'
            f'<desc>Created by {CREATOR}</desc>\n'
            f'<metadata><rdf:RDF xmlns:rdf="http://www.w3.org/1999/02/22-rdf-syntax-ns#" '
            f'xmlns:dc="http://purl.org/dc/elements/1.1/"><rdf:Description rdf:about="">'
            f'<dc:creator>{CREATOR}</dc:creator></rdf:Description></rdf:RDF></metadata>\n{body}\n</svg>\n')

def needle(v, th):
    x0, y0 = PIV; x1, y1 = P(22.6, ang(v))
    return (f'<line x1="{f(x0)}" y1="{f(y0)}" x2="{f(x1)}" y2="{f(y1)}" stroke="#D41F1F" '
            f'stroke-width="0.28" stroke-linecap="round"/>')

def assembled(meter, th, v):
    x, y, w, h = -BLEED, -BLEED, W + 2 * BLEED, H + LH + 2 * BLEED
    body = (part_group("scale", meter, th, False) + needle(v, th) +
            f'<g transform="translate(0 {H})">' + part_group("label", meter, th, False) + '</g>')
    return body, (x, y, w, h)

def main():
    os.makedirs(OUT, exist_ok=True)
    files = []
    for tname, th in THEMES.items():
        d = os.path.join(OUT, tname); os.makedirs(d, exist_ok=True)
        for m in METERS:
            for kind in ("scale", "label"):
                bx = bbox(kind)
                p = os.path.join(d, f"{m[0].lower()}-{kind}.svg")
                open(p, "w").write(svg_doc(part_group(kind, m, th), *bx,
                                           f"RetroMeter {m[0]} {kind} plate ({tname})"))
                files.append(p)
    # ---------- A4 print sheets: one page per colourway, 3 copies of each meter ----------
    def crop_marks(x0, y0, x1, y1):
        o, L, out = 1.5, 4.0, []          # marks start 1.5 mm outside the cut box (past the bleed)
        for (cx, sx) in ((x0, -1), (x1, 1)):
            for (cy, sy) in ((y0, -1), (y1, 1)):
                out.append(f'<line x1="{f(cx+sx*o)}" y1="{f(cy)}" x2="{f(cx+sx*(o+L))}" y2="{f(cy)}" stroke="#000" stroke-width="0.12"/>')
                out.append(f'<line x1="{f(cx)}" y1="{f(cy+sy*o)}" x2="{f(cx)}" y2="{f(cy+sy*(o+L))}" stroke="#000" stroke-width="0.12"/>')
        return "\n".join(out)
    def txt(t_, font, cap, x, y, col, anchor="start", track=0.1):
        d_, _ = text_path(t_, font, cap, x, y, anchor=anchor, track=track)
        return f'<path d="{d_}" fill="{col}"/>'
    M = 12.0                               # page margin, inside every printer's printable area
    pages = []
    for tname, th in THEMES.items():
        s = ['<rect x="0" y="0" width="210" height="297" fill="#FFFFFF"/>']
        s.append(txt(f"RETROMETER METER FACES  -  {tname.upper()}", "semi", 3.2, M, M + 4, "#222", track=0.2))
        s.append(txt(f"DESIGN: {CREATOR.upper()}", "semi", 2.0, 210 - M, M + 4, "#444", anchor="end"))
        s.append(txt("PRINT AT 100% / ACTUAL SIZE  (TURN OFF FIT TO PAGE / SCALE TO FIT).  A4 PORTRAIT.", "med", 2.0, M, M + 9.5, "#444"))
        s.append(txt("CUT ON THE GREY LINE (CROP MARKS SHOW THE OUTER EDGE). 3 COPIES OF EACH, SO YOU HAVE SPARES.", "med", 2.0, M, M + 13.5, "#444"))
        # scale check bars
        bx0, by0 = M, M + 18
        s.append(f'<rect x="{bx0}" y="{by0}" width="50" height="3" fill="none" stroke="#000" stroke-width="0.15"/>')
        for i in range(51):
            hgt = 3 if i % 10 == 0 else (2 if i % 5 == 0 else 1.2)
            s.append(f'<line x1="{bx0+i}" y1="{by0}" x2="{bx0+i}" y2="{by0+hgt}" stroke="#000" stroke-width="0.1"/>')
        for i in (0, 10, 20, 30, 40, 50):
            s.append(txt(str(i), "med", 1.6, bx0 + i, by0 + 5.6, "#000", anchor="middle", track=0))
        s.append(txt("<- MUST MEASURE 50 MM", "semi", 2.0, bx0 + 53, by0 + 2.6, "#C4262E"))
        s.append(f'<rect x="{210-M-38}" y="{by0}" width="38" height="3" fill="#000"/>')
        s.append(txt("38 MM = PLATE WIDTH", "med", 1.6, 210 - M - 19, by0 + 5.6, "#000", anchor="middle", track=0))
        # grid: rows = meters, columns = copies
        top = M + 32
        pitch_x = (210 - 2 * M - W) / 2          # 3 columns spread over the usable width
        row_h = (297 - M - 6 - top) / 3
        dome_top = DOME_C[1] - DOME_R            # negative
        for r, m in enumerate(METERS):
            y = top + r * row_h + 4
            for c in range(3):
                x = M + c * pitch_x
                s.append(f'<g transform="translate({f(x)} {f(y)})">{part_group("scale", m, th)}</g>')
                s.append(crop_marks(x, y, x + W, y + H))
                ly = y + H + 6 - dome_top
                s.append(f'<g transform="translate({f(x)} {f(ly)})">{part_group("label", m, th)}</g>')
                s.append(crop_marks(x, ly + dome_top, x + W, ly + LH))
        s.append(txt("TIP: MATTE PHOTO PAPER OR WHITE VINYL STICKER. SHARP BLADE + RULER. 2.3 MM PUNCH OR DRILL FOR THE HOLES.", "med", 1.7, M, 297 - M, "#555"))
        sheet = os.path.join(OUT, f"retrometer-faces-A4-{tname}.svg")
        open(sheet, "w").write(svg_doc("\n".join(s), 0, 0, 210, 297, f"RetroMeter meter faces A4 {tname}"))
        files.append(sheet); pages.append(sheet)
    # ---------- combo sheet: 2 classic sets + LED-box, brand and ON/OFF labels ----------
    th = THEMES["classic"]
    def rrect(x, y, w, h, r):
        return (f"M{f(x+r)} {f(y)} H{f(x+w-r)} A{r} {r} 0 0 1 {f(x+w)} {f(y+r)} V{f(y+h-r)} "
                f"A{r} {r} 0 0 1 {f(x+w-r)} {f(y+h)} H{f(x+r)} A{r} {r} 0 0 1 {f(x)} {f(y+h-r)} "
                f"V{f(y+r)} A{r} {r} 0 0 1 {f(x+r)} {f(y)} Z")
    def small_label(x, y, w, h, art):
        o = rrect(x, y, w, h, 0.8)
        return "\n".join([
            f'<path d="{o}" fill="{th["bg"]}" stroke="{th["bg"]}" stroke-width="{2*BLEED}" stroke-linejoin="round"/>',
            f'<path d="{rrect(x+0.9, y+0.9, w-1.8, h-1.8, 0.5)}" fill="none" stroke="{th["ink"]}" stroke-width="0.18"/>',
            art,
            f'<path d="{o}" fill="none" stroke="{th["cut"]}" stroke-width="0.08"/>',
            crop_marks(x, y, x + w, y + h)])
    def word_label(x, y, w, h, word, cap, dot=False):
        d_, tw = text_path(word, "bold", cap, 0, 0, track=cap * 0.18)
        art = []
        if dot:   # small red LED-style dot before the word
            gap, dr = 1.1, cap * 0.28
            total = 2 * dr + gap + tw
            x0 = x + (w - total) / 2
            art.append(f'<circle cx="{f(x0+dr)}" cy="{f(y+h/2)}" r="{f(dr)}" fill="{th["red"]}"/>')
            tx = x0 + 2 * dr + gap + tw / 2
        else:
            tx = x + w / 2
        d_, _ = text_path(word, "bold", cap, tx, y + h / 2 + cap / 2, track=cap * 0.18)
        art.append(f'<path d="{d_}" fill="{th["ink"]}"/>')
        return small_label(x, y, w, h, "\n".join(art))
    def brand_label(x, y, w, h):
        art = []
        d_, _ = text_path("Sina", "semi", 2.3, x + w / 2, y + 4.4, track=0.6)
        art.append(f'<path d="{d_}" fill="{th["red"]}"/>')
        cap = 6.2
        _, w1 = text_path("Retro", "med", cap, 0, 0, track=0.25)
        _, w2 = text_path("METER", "bold", cap, 0, 0, track=0.25)
        gap = 0.25
        x0 = x + (w - (w1 + gap + w2)) / 2
        yb = y + h - 3.1
        d1, _ = text_path("Retro", "med", cap, x0, yb, anchor="start", track=0.25)
        d2, _ = text_path("METER", "bold", cap, x0 + w1 + gap, yb, anchor="start", track=0.25)
        art.append(f'<path d="{d1}" fill="{th["ink"]}"/><path d="{d2}" fill="{th["ink"]}"/>')
        # thin red rules beside "Sina"
        _, ws = text_path("Sina", "semi", 2.3, 0, 0, track=0.6)
        for sg in (-1, 1):
            xa = x + w / 2 + sg * (ws / 2 + 1.2); xb = x + w / 2 + sg * (ws / 2 + 8)
            art.append(f'<line x1="{f(xa)}" y1="{f(y+3.25)}" x2="{f(xb)}" y2="{f(y+3.25)}" stroke="{th["red"]}" stroke-width="0.2"/>')
        return small_label(x, y, w, h, "\n".join(art))

    s = ['<rect x="0" y="0" width="210" height="297" fill="#FFFFFF"/>']
    s.append(txt("RETROMETER  -  METER FACES + PANEL LABELS (CLASSIC)", "semi", 3.2, M, M + 4, "#222", track=0.2))
    s.append(txt(f"DESIGN: {CREATOR.upper()}", "semi", 2.0, 210 - M, M + 4, "#444", anchor="end"))
    s.append(txt("PRINT AT 100% / ACTUAL SIZE  (TURN OFF FIT TO PAGE / SCALE TO FIT).  A4 PORTRAIT.", "med", 2.0, M, M + 9.5, "#444"))
    s.append(txt("CUT ON THE GREY LINE. CROP MARKS SHOW THE OUTER EDGE OF EACH PART.", "med", 2.0, M, M + 13.5, "#444"))
    bx0, by0 = M, M + 18
    s.append(f'<rect x="{bx0}" y="{by0}" width="50" height="3" fill="none" stroke="#000" stroke-width="0.15"/>')
    for i in range(51):
        hgt = 3 if i % 10 == 0 else (2 if i % 5 == 0 else 1.2)
        s.append(f'<line x1="{bx0+i}" y1="{by0}" x2="{bx0+i}" y2="{by0+hgt}" stroke="#000" stroke-width="0.1"/>')
    for i in (0, 10, 20, 30, 40, 50):
        s.append(txt(str(i), "med", 1.6, bx0 + i, by0 + 5.6, "#000", anchor="middle", track=0))
    s.append(txt("<- MUST MEASURE 50 MM", "semi", 2.0, bx0 + 53, by0 + 2.6, "#C4262E"))
    s.append(f'<rect x="{210-M-38}" y="{by0}" width="38" height="3" fill="#000"/>')
    s.append(txt("38 MM = PLATE WIDTH", "med", 1.6, 210 - M - 19, by0 + 5.6, "#000", anchor="middle", track=0))
    pitch_x = (210 - 2 * M - W) / 2
    dome_top = DOME_C[1] - DOME_R
    top = M + 33
    s.append(txt("METER FACES  -  2 SETS", "semi", 2.4, M, top, "#222", track=0.2))
    for r in range(2):
        y = top + 6 + r * 62
        for c, m in enumerate(METERS):
            x = M + c * pitch_x
            s.append(f'<g transform="translate({f(x)} {f(y)})">{part_group("scale", m, th)}</g>')
            s.append(crop_marks(x, y, x + W, y + H))
            ly = y + H + 6 - dome_top
            s.append(f'<g transform="translate({f(x)} {f(ly)})">{part_group("label", m, th)}</g>')
            s.append(crop_marks(x, ly + dome_top, x + W, ly + LH))
    y = top + 6 + 2 * 62 + 4
    s.append(txt("LED BOX FRONTS 20 x 10 MM  (1 SPARE EACH)", "semi", 2.4, M, y, "#222", track=0.2))
    y += 8
    for i, wd in enumerate(["DISK", "PWR", "DISK", "PWR"]):
        s.append(word_label(M + 2 + i * 34, y, 20, 10, wd, 3.6))
    s.append(txt("ON / OFF  14 x 8 MM", "semi", 2.4, M + 2 + 4 * 34 - 2, y - 8, "#222", track=0.2))
    onoff = [("ON", 0, 0), ("OFF", 1, 0), ("ON", 0, 1), ("OFF", 1, 1)]
    for wd, col, row in onoff:
        s.append(word_label(M + 2 + 4 * 34 + col * 24, y + row * 19, 14, 8, wd, 3.2))
    y += 30
    s.append(txt("BRAND PLATE 56 x 16 MM", "semi", 2.4, M, y, "#222", track=0.2))
    y += 8
    for i in range(2):
        s.append(brand_label(M + 2 + i * 70, y, 56, 16))
    s.append(txt("TIP: MATTE PHOTO PAPER OR WHITE VINYL STICKER. SHARP BLADE + RULER. 2.3 MM PUNCH OR DRILL FOR THE HOLES.", "med", 1.7, M, 297 - M, "#555"))
    combo = os.path.join(OUT, "retrometer-A4-faces-and-labels.svg")
    open(combo, "w").write(svg_doc("\n".join(s), 0, 0, 210, 297, "RetroMeter A4 faces and labels"))
    files.append(combo)
    # ---------- preview (assembled) ----------
    vals = {"CPU": 47, "GPU": 88, "RAM": 63}
    pv = ['<rect x="0" y="0" width="140" height="96" fill="#2A2A2E"/>']
    for r, (tname, th) in enumerate(THEMES.items()):
        for i, m in enumerate(METERS):
            body, (bx, by, bw, bh) = assembled(m, th, vals[m[0]])
            pv.append(f'<g transform="translate({6 + i*45} {4 + r*47})">'
                      f'<rect x="-2" y="-2" width="{W+4}" height="{H+LH+4}" rx="2" fill="#C9CCD2"/>{body}</g>')
    prev = os.path.join(OUT, "preview-assembled.svg")
    open(prev, "w").write(svg_doc("\n".join(pv), 0, 0, 140, 96, "RetroMeter preview"))
    print("\n".join(files + [prev]))

main()
