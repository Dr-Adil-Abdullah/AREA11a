#!/usr/bin/env python3
"""
NINE dashboard visual directions for the owner - 2026-11-30. Pictures only, no app code.

Fixed by the owner (the same in all nine):
    * the "Area11 Pharmacy Dashboard" bar stays on TOP
    * the side rail carries ICONS ONLY - home, list, wallet, calendar, bookmark, settings
    * the four today figures are Profit 19,200 / Bill 9,150 / Sale 12,480 / Expense 850,
      each with This Week and This Month underneath
    * an Extend button beside the top-right arrow PINS the week/month rows open;
      pressing it again folds them back to Today only
    * the top-right arrow is an arrow only, and goes straight to New Bill
    * the right money card has NO heading - just
      "Supplier Payable Rs 64,500 | Customer Credit Rs 18,200"
    * Cash drawer Rs 42,680 (Cash 28,400 / EP 4,500 / JC 3,780 / Bank 6,000)
    * Low Product 9 / Low Stock 7 / Minus 0 / Expiry 0/0
    * Parked bills 3 / Due today Rs 15,000
    * Owner History (small crown) and Guidelines
    * Rs only. Never $. Premium = white, slate grey, dark navy. No gold plating, no rainbow.

What is NOT fixed: the layout, the rhythm, the density, the way Extend is shown.
That is the whole point of nine pictures.

Each picture carries an Urdu line underneath saying what is special about it.
"""
import math
import os

import arabic_reshaper
from bidi.algorithm import get_display
from PIL import Image, ImageDraw, ImageFont

OUT = os.path.dirname(os.path.abspath(__file__))
FONT_LATIN = '/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf'
FONT_LATIN_B = '/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf'
FONT_URDU = os.path.join(OUT, 'fonts', 'NotoNaskhArabic.ttf')

S = 2  # supersample; downscale at the end so 2px rules stay crisp


# --------------------------------------------------------------------------- type
_fonts = {}


def F(size, bold=False):
    key = (round(size, 2), bold)
    if key not in _fonts:
        _fonts[key] = ImageFont.truetype(FONT_LATIN_B if bold else FONT_LATIN, int(size * S))
    return _fonts[key]


def Fu(size, weight=400):
    key = ('ur', round(size, 2), weight)
    if key not in _fonts:
        f = ImageFont.truetype(FONT_URDU, int(size * S))
        if weight != 400:
            try:
                f.set_variation_by_axes([weight])
            except Exception:
                pass
        _fonts[key] = f
    return _fonts[key]


def urdu(text, size, weight=400):
    # reshape joins the letters, bidi puts them in visual order: real Urdu in the PNG
    return get_display(arabic_reshaper.reshape(text)), Fu(size, weight)


# --------------------------------------------------------------------------- palette
INK     = '#0F1D2E'
NAVY    = '#132C44'
NAVY_2  = '#1E3A5F'
SLATE   = '#6B7A8C'
SLATE_D = '#33475B'
LINE    = '#E6EAEE'
BG      = '#F7F8FA'
WHITE   = '#FFFFFF'
SOFT    = '#F1F4F7'
OK      = '#17795E'
WARN    = '#A65B08'
DANGER  = '#B03A2E'
GOLD    = '#8A6D3B'
MUTED   = '#93A1B0'


def canvas(w=1600, h=1000, bg=BG):
    im = Image.new('RGB', (w * S, h * S), bg)
    return im, ImageDraw.Draw(im)


def rr(d, box, r=10, fill=WHITE, outline=LINE, width=1):
    d.rounded_rectangle([v * S for v in box], radius=int(r * S),
                        fill=fill, outline=outline, width=max(1, int(width * S)))


def line(d, pts, fill=LINE, w=1):
    d.line([(x * S, y * S) for x, y in pts], fill=fill, width=max(1, int(w * S)))


def t(d, xy, s, size, fill=INK, bold=False, anchor='la'):
    d.text((xy[0] * S, xy[1] * S), s, font=F(size, bold), fill=fill, anchor=anchor)


def tu(d, xy, text, size, fill=INK, weight=400, anchor='ra'):
    shaped, font = urdu(text, size, weight)
    d.text((xy[0] * S, xy[1] * S), shaped, font=font, fill=fill, anchor=anchor)


# --------------------------------------------------------------------------- icons
def i_home(d, x, y, s=18, c=SLATE, fill=False):
    if fill:
        d.polygon([(x * S, (y + s * .45) * S), ((x + s / 2) * S, y * S), ((x + s) * S, (y + s * .45) * S)], fill=c)
        d.rectangle([(x + s * .2) * S, (y + s * .42) * S, (x + s * .8) * S, (y + s) * S], fill=c)
    else:
        d.polygon([(x * S, (y + s * .47) * S), ((x + s / 2) * S, (y + s * .04) * S),
                   ((x + s) * S, (y + s * .47) * S)], outline=c, width=max(1, int(1.5 * S)))
        d.rectangle([(x + s * .2) * S, (y + s * .42) * S, (x + s * .8) * S, (y + s) * S],
                    outline=c, width=max(1, int(1.5 * S)))


def i_list(d, x, y, s=18, c=SLATE):
    for i in range(3):
        yy = y + i * s * .38
        d.ellipse([x * S, yy * S, (x + 2.8) * S, (yy + 2.8) * S], fill=c)
        d.rectangle([(x + s * .33) * S, (yy + .7) * S, (x + s) * S, (yy + 2.1) * S], fill=c)


def i_wallet(d, x, y, s=18, c=SLATE):
    d.rounded_rectangle([x * S, (y + s * .2) * S, (x + s) * S, (y + s * .94) * S],
                        radius=int(2.6 * S), fill=c)
    d.rounded_rectangle([(x + s * .52) * S, (y + s * .42) * S, (x + s * 1.02) * S, (y + s * .71) * S],
                        radius=int(1.8 * S), fill=WHITE)
    d.ellipse([(x + s * .76) * S, (y + s * .52) * S, (x + s * .86) * S, (y + s * .62) * S], fill=c)


def i_calendar(d, x, y, s=18, c=SLATE):
    d.rounded_rectangle([x * S, (y + s * .2) * S, (x + s) * S, (y + s) * S],
                        radius=int(2 * S), outline=c, width=max(1, int(1.5 * S)))
    d.rectangle([x * S, (y + s * .2) * S, (x + s) * S, (y + s * .42) * S], fill=c)
    for i in range(2):
        d.rectangle([(x + s * .28 + i * .28 * s) * S, (y + s * .56) * S,
                     (x + s * .42 + i * .28 * s) * S, (y + s * .70) * S], fill=c)


def i_bookmark(d, x, y, s=18, c=SLATE):
    d.polygon([(x * S, (y + s * .06) * S), ((x + s) * S, (y + s * .06) * S),
               ((x + s) * S, (y + s) * S), ((x + s / 2) * S, (y + s * .7) * S),
               (x * S, (y + s) * S)], fill=c)


def i_gear(d, x, y, s=18, c=SLATE):
    cx, cy = x + s / 2, y + s / 2
    d.ellipse([(cx - s * .2) * S, (cy - s * .2) * S, (cx + s * .2) * S, (cy + s * .2) * S],
              outline=c, width=max(1, int(1.8 * S)))
    for i in range(8):
        a = i * math.pi / 4
        d.line([((cx + math.cos(a) * s * .33) * S, (cy + math.sin(a) * s * .33) * S),
                ((cx + math.cos(a) * s * .48) * S, (cy + math.sin(a) * s * .48) * S)],
               fill=c, width=max(1, int(1.8 * S)))


def i_crown(d, x, y, s=15, c=GOLD):
    d.polygon([(x * S, (y + s * .8) * S), ((x + s * .18) * S, (y + s * .28) * S),
               ((x + s * .38) * S, (y + s * .56) * S), ((x + s * .5) * S, (y + s * .12) * S),
               ((x + s * .62) * S, (y + s * .56) * S), ((x + s * .82) * S, (y + s * .28) * S),
               ((x + s) * S, (y + s * .8) * S)], fill=c)
    d.rectangle([x * S, (y + s * .84) * S, (x + s) * S, (y + s * .96) * S], fill=c)


def i_arrow(d, x, y, s=18, c=WHITE, box=True):
    """arrow leaving a corner = 'go straight to a new bill'; no text next to it."""
    if box:
        d.line([(x * S, (y + s * .98) * S), (x * S, (y + s * .56) * S)], fill=c, width=max(1, int(2 * S)))
        d.line([(x * S, (y + s * .56) * S), ((x + s * .44) * S, (y + s * .56) * S)],
               fill=c, width=max(1, int(2 * S)))
    d.line([((x + s * .5) * S, (y + s * .5) * S), ((x + s) * S, y * S)], fill=c, width=max(1, int(2.2 * S)))
    d.polygon([((x + s * .66) * S, y * S), ((x + s) * S, y * S), ((x + s) * S, (y + s * .34) * S)], fill=c)


def i_pin(d, x, y, s=14, c=SLATE_D):
    d.polygon([((x + s * .3) * S, y * S), ((x + s * .7) * S, y * S),
               ((x + s * .62) * S, (y + s * .6) * S), ((x + s * .38) * S, (y + s * .6) * S)], fill=c)
    d.line([((x + s * .5) * S, (y + s * .6) * S), ((x + s * .5) * S, (y + s) * S)],
           fill=c, width=max(1, int(1.6 * S)))


def i_chev(d, x, y, s=10, c=SLATE, down=True):
    if down:
        d.line([(x * S, (y + s * .3) * S), ((x + s / 2) * S, (y + s * .7) * S), ((x + s) * S, (y + s * .3) * S)],
               fill=c, width=max(1, int(1.6 * S)))
    else:
        d.line([(x * S, (y + s * .7) * S), ((x + s / 2) * S, (y + s * .3) * S), ((x + s) * S, (y + s * .7) * S)],
               fill=c, width=max(1, int(1.6 * S)))


def i_check(d, x, y, s=12, c=WHITE):
    d.line([(x * S, (y + s * .55) * S), ((x + s * .38) * S, (y + s) * S), ((x + s) * S, (y + s * .1) * S)],
           fill=c, width=max(1, int(2.2 * S)))


# --------------------------------------------------------------------------- content (the owner's numbers, verbatim)
TODAY = [('Profit', 'Rs 19,200', OK), ('Bill', 'Rs 9,150', INK),
         ('Sale', 'Rs 12,480', INK), ('Expense', 'Rs 850', WARN)]
WEEK = ['Rs 19,200', 'Rs 9,150', 'Rs 12,480', 'Rs 850']  # same figures, week view is empty in the sample
MONTH = WEEK
DRAWER = [('Cash', 'Rs 28,400'), ('EP', 'Rs 4,500'), ('JC', 'Rs 3,780'), ('Bank', 'Rs 6,000')]
DRAWER_TOTAL = 'Rs 42,680'
PAYABLE = 'Rs 64,500'
CREDIT = 'Rs 18,200'


# --------------------------------------------------------------------------- chrome
def rail(d, x0, y0, y1, w=66, bg=WHITE, active=0, border=True, icon_c=SLATE, active_c=NAVY,
         pill=True, step=54, start=112, pill_fill=SOFT):
    d.rectangle([x0 * S, y0 * S, (x0 + w) * S, y1 * S], fill=bg)
    if border:
        line(d, [(x0 + w, y0), (x0 + w, y1)], LINE, 1)
    fns = [i_home, i_list, i_wallet, i_calendar, i_bookmark, i_gear]
    y = y0 + start
    for i, fn in enumerate(fns):
        if pill and i == active:
            d.rounded_rectangle([(x0 + 11) * S, (y - 13) * S, (x0 + w - 11) * S, (y + 13) * S],
                                radius=int(8 * S), fill=pill_fill)
        fn(d, x0 + 12 + (w - 42) / 2, y - 9, 18, active_c if i == active else icon_c)
        y += step


def topbar(d, w, h=66, bg=WHITE, brand=NAVY, arrow_c=None, extend='toolbar', note=None,
           border=True, brand_text=INK, extend_dark=False):
    d.rectangle([0, 0, w * S, h * S], fill=bg)
    if border:
        line(d, [(0, h), (w, h)], LINE, 1)

    # brand: a drawn mortar disc - no clip art, no gold
    cx, cy = 42, h / 2
    d.ellipse([(cx - 13) * S, (cy - 13) * S, (cx + 13) * S, (cy + 13) * S], fill=brand)
    cut = '#0E2338' if extend_dark else WHITE      # the mortar reads as a cut-out, not a white disc
    d.rounded_rectangle([(cx - 6.5) * S, (cy - 4) * S, (cx + 3) * S, (cy + 6.5) * S],
                        radius=int(2 * S), fill=cut)
    d.line([((cx + 1) * S, (cy - 5) * S), ((cx + 8) * S, (cy - 11) * S)], fill=cut, width=int(2 * S))

    t(d, (68, cy - 9), 'Area11', 16.5, brand_text, True, anchor='lm')
    word_w = d.textlength('Area11', font=F(16.5, True)) / S
    t(d, (68 + word_w + 9, cy - 8), 'Pharmacy Dashboard', 12.5, SLATE, anchor='lm')

    x = w - 26
    if arrow_c != 'none':
        d.ellipse([(x - 37) * S, (cy - 18.5) * S, x * S, (cy + 18.5) * S], fill=arrow_c or NAVY)
        i_arrow(d, x - 28, cy - 9, 18, WHITE)
        x -= 51

    if extend == 'toolbar':
        # a small bordered box. Two stacked rows of the calendar icon = "row view" (open):
        # one row = folded. The picture shows what the press does, not a paragraph.
        bw, bh = 88, 30
        chip_fg = '#C7D6E2' if extend_dark else SLATE_D
        rr(d, (x - bw, cy - bh / 2, x, cy + bh / 2), 8,
           '#17344E' if extend_dark else '#FBFCFD', '#2A4A66' if extend_dark else '#D8DFE6')
        t(d, (x - bw + 12, cy - 7), 'Extend', 12, chip_fg, True, anchor='la')
        i_chev(d, x - 22, cy - 3, 10, '#8FA6BB' if extend_dark else SLATE, down=True)
        x -= bw + 10
    elif extend == 'split':
        # two-part control: the word on the left, the pin on the right, a hairline between
        bw, bh = 96, 30
        rr(d, (x - bw, cy - bh / 2, x, cy + bh / 2), 8, '#FBFCFD', '#D8DFE6')
        line(d, [(x - 30, cy - bh / 2 + 5), (x - 30, cy + bh / 2 - 5)], '#D8DFE6', 1)
        t(d, (x - bw + 12, cy - 7), 'Extend', 12, '#3A4D63', True, anchor='la')
        i_pin(d, x - 21, cy - 8, 13, NAVY)
        x -= bw + 10
    elif extend == 'pinned':
        # already open: the chip itself says it, and shows the pin as pressed
        bw, bh = 106, 30
        rr(d, (x - bw, cy - bh / 2, x, cy + bh / 2), 8, SOFT, '#C9D4DE')
        i_pin(d, x - bw + 11, cy - 8, 13, NAVY)
        t(d, (x - bw + 30, cy - 7), 'Pinned', 12, NAVY, True, anchor='la')
        x -= bw + 10

    if note:
        t(d, (x, cy - 7), note, 12, SLATE, anchor='ra')
    return h


# --------------------------------------------------------------------------- cards
def card_today_4(d, x0, y0, x1, gap=13, h=100, dotted=False, big=True):
    cw = (x1 - x0 - gap * 3) / 4
    for i, (label, value, color) in enumerate(TODAY):
        bx = x0 + i * (cw + gap)
        rr(d, (bx, y0, bx + cw, y0 + h), 11, WHITE, LINE)
        t(d, (bx + 15, y0 + 15), ('Today ' + label).upper(), 11.5, SLATE, True)
        t(d, (bx + 15, y0 + h - 34), value, 22 if big else 19, color, True)
    return y0 + h


def card_weekmonth(d, x0, y0, x1, h=208, chip=False, title='SALES'):
    """Profit / Bill / Sale / Expense x Today / This Week / This Month, pinned open by Extend."""
    rr(d, (x0, y0, x1, y0 + h), 11, WHITE, LINE)
    pad = 18
    if chip:
        rr(d, (x0 + pad, y0 + 14, x0 + pad + 112, y0 + 38), 8, SOFT, SOFT)
        i_pin(d, x0 + pad + 10, y0 + 20, 12, NAVY)
        t(d, (x0 + pad + 28, y0 + 19), 'PINNED OPEN', 9, NAVY, True)
    else:
        t(d, (x0 + pad, y0 + 17), title, 11.5, SLATE, True)

    cols, label_w = 3, 78
    left = x0 + pad
    cw = (x1 - left - pad - label_w) / cols
    hdr_y = y0 + 50
    for i, lab in enumerate(['TODAY', 'THIS WEEK', 'THIS MONTH']):
        t(d, (left + label_w + i * cw + cw / 2, hdr_y), lab, 9.5, MUTED, True, anchor='ma')
    line(d, [(left, hdr_y + 20), (x1 - pad, hdr_y + 20)], '#E2E8EE', 1)
    top = hdr_y + 30
    rh = (y0 + h - pad - top) / 4
    for j, (label, value, color) in enumerate(TODAY):
        yy = top + j * rh
        if j:
            line(d, [(left, yy), (x1 - pad, yy)], '#F1F4F7', 1)
        t(d, (left, yy + rh / 2 - 8), label, 12, SLATE_D, True)
        for i, v in enumerate([value, WEEK[j], MONTH[j]]):
            xx = left + label_w + i * cw + cw / 2
            t(d, (xx, yy + rh / 2 - 9), v, 15, (color if i == 0 else INK), True, anchor='ma')
    return y0 + h


def card_money(d, x0, y0, x1, h=100, pad=16):
    """NO title. Just the two sentences, exactly as the owner corrected it."""
    rr(d, (x0, y0, x1, y0 + h), 11, WHITE, LINE)
    half = h / 2
    t(d, (x0 + pad, y0 + 14), 'Supplier Payable', 12, SLATE)
    t(d, (x1 - pad, y0 + 11), PAYABLE, 19, NAVY, True, anchor='ra')
    line(d, [(x0 + pad, y0 + half), (x1 - pad, y0 + half)], '#EEF1F4', 1)
    t(d, (x0 + pad, y0 + half + 10), 'Customer Credit', 12, SLATE)
    t(d, (x1 - pad, y0 + half + 7), CREDIT, 19, SLATE_D, True, anchor='ra')


def card_drawer(d, x0, y0, x1, h=208, pad=16, layout='auto'):
    """Cash drawer: the total is the headline, the four channels follow. Adapts to its height."""
    rr(d, (x0, y0, x1, y0 + h), 11, WHITE, LINE)

    if h < 132:                        # one band: title, total, channels joined
        t(d, (x0 + pad, y0 + 15), 'CASH DRAWER', 11.5, SLATE, True)
        t(d, (x1 - pad, y0 + 12), DRAWER_TOTAL, 18, NAVY, True, anchor='ra')
        line(d, [(x0 + pad, y0 + 42), (x1 - pad, y0 + 42)], '#EFF2F5', 1)
        t(d, (x0 + pad, y0 + 54), 'Cash 28,400  ·  EP 4,500  ·  JC 3,780  ·  Bank 6,000', 10.5, SLATE_D)
        return

    if h < 212:                        # title + total on one baseline, then a 2 x 2
        t(d, (x0 + pad, y0 + 15), 'CASH DRAWER', 11.5, SLATE, True)
        t(d, (x0 + pad, y0 + 34), DRAWER_TOTAL, 23, NAVY, True)
        line(d, [(x0 + pad, y0 + 72), (x1 - pad, y0 + 72)], '#EFF2F5', 1)
        gw = (x1 - x0 - pad * 2) / 2
        for i, (k, v) in enumerate(DRAWER):
            col, row = i % 2, i // 2
            xx = x0 + pad + col * gw
            yy = y0 + 84 + row * 32
            t(d, (xx, yy), k, 10, SLATE)
            t(d, (xx, yy + 14), v, 12, INK, True)
        return

    # tall: the total is the headline, the four channels get ruled rows, flush right
    t(d, (x0 + pad, y0 + 16), 'CASH DRAWER', 11.5, SLATE, True)
    t(d, (x0 + pad, y0 + 38), DRAWER_TOTAL, 26, NAVY, True)
    line(d, [(x0 + pad, y0 + 84), (x1 - pad, y0 + 84)], '#EFF2F5', 1)
    step = min(46, (h - 100) / 4)
    for i, (k, v) in enumerate(DRAWER):
        yy = y0 + 100 + i * step
        t(d, (x0 + pad, yy), k, 11, SLATE)
        t(d, (x1 - pad, yy - 1), v, 12, INK, True, anchor='ra')
        if i < 3:
            line(d, [(x0 + pad, yy + step * .66), (x1 - pad, yy + step * .66)], '#F4F6F8', 1)


def activity_card(d, x0, y0, x1, h, pad=18, rows=5, title='LATEST TODAY', footer='See all bills'):
    """Real traffic, so an empty corner of a dashboard does an honest job."""
    rr(d, (x0, y0, x1, y0 + h), 11, WHITE, LINE)
    t(d, (x0 + pad, y0 + 16), title, 11.5, SLATE, True)
    t(d, (x1 - pad, y0 + 17), 'live', 10, MUTED, anchor='ra')
    acts = [('Bill #2841  ·  cash', 'Rs 1,240', '09:42'),
            ('Bill #2840  ·  Easypaisa', 'Rs 3,860', '09:20'),
            ('Return · Paracetamol x2', '− Rs 180', '09:05'),
            ('Expense · tea, staff', 'Rs 120', '08:58'),
            ('Bill #2839  ·  JazzCash', 'Rs 2,300', '08:41')][:rows]
    top = y0 + 40
    foot_h = 30 if footer else 0
    rh = min(38, (h - 40 - foot_h - 6) / len(acts))   # never stretch rows into ribbons
    for i, (a, b, c) in enumerate(acts):
        yy = top + i * rh
        if i:
            line(d, [(x0 + pad, yy), (x1 - pad, yy)], '#F4F6F8', 1)
        t(d, (x0 + pad, yy + rh / 2 - 7), a, 11.5, SLATE_D)
        t(d, (x1 - 52, yy + rh / 2 - 8), b, 11.5, INK, True, anchor='ra')
        t(d, (x1 - pad, yy + rh / 2 - 6), c, 10.5, MUTED, anchor='ra')
    if footer:
        fy = y0 + 40 + rh * len(acts) + 10
        line(d, [(x0 + pad, fy), (x1 - pad, fy)], '#EDF1F4', 1)
        t(d, (x1 - pad, fy + 8), footer + '  →', 10.5, NAVY, True, anchor='ra')
        t(d, (x0 + pad, fy + 8), 'cash, Easypaisa, JazzCash and bank move all day', 10, MUTED)


def card_low(d, x0, y0, x1, h=98, pad=16, inline=False, tall=False):
    """Low product / low stock / stock minus / expiry - the shop's health in four figures."""
    rr(d, (x0, y0, x1, y0 + h), 11, WHITE, LINE)
    items = [('Low product', '9', INK), ('Low stock', '7', WARN),
             ('Stock minus', '0', SLATE), ('Expiry  0 / 0', '—', SLATE)]
    if tall:
        # fill the card: 2 x 2, label above a big figure, hairline between
        t(d, (x0 + pad, y0 + 16), 'STOCK', 11.5, SLATE, True)
        t(d, (x1 - pad, y0 + 17), 'review', 10, MUTED, anchor='ra')
        gw = (x1 - x0 - pad * 2) / 2
        gh = min(96, (h - 52) / 2)      # cluster the figures; never stretch them apart
        for i, (k, v, c) in enumerate(items):
            bx = x0 + pad + (i % 2) * gw
            by = y0 + 44 + (i // 2) * gh
            t(d, (bx, by), k, 10.5, SLATE)
            t(d, (bx, by + 16), v, 20, c, True)
            if i % 2 == 0:
                line(d, [(bx + gw - 6, by + 4), (bx + gw - 6, by + gh - 6)], '#F1F4F7', 1)
            if i < 2:
                line(d, [(bx, by + gh - 16), (bx + gw - 14, by + gh - 16)], '#F1F4F7', 1)
        return
    if inline:
        t(d, (x0 + pad, y0 + 16), 'STOCK HEALTH', 11.5, SLATE, True)
        x = x0 + pad
        for k, v, c in items:
            t(d, (x, y0 + 48), k, 10.5, SLATE)
            t(d, (x, y0 + 64), v, 17, c, True)
            x += (x1 - x0 - pad * 2) / 4
        return
    t(d, (x0 + pad, y0 + 15), 'LOW STOCK', 11.5, SLATE, True)
    w = (x1 - x0 - pad * 2) / 4
    for i, (k, v, c) in enumerate(items):
        xx = x0 + pad + i * w
        t(d, (xx, y0 + 38), k, 10, SLATE)
        t(d, (xx, y0 + 52), v, 16.5, c, True)


def card_parked_due(d, x0, y0, x1, h=98, pad=16, split=True):
    rr(d, (x0, y0, x1, y0 + h), 11, WHITE, LINE)
    if split:
        mid = (x0 + x1) / 2
        line(d, [(mid, y0 + 14), (mid, y0 + h - 14)], '#EEF1F4', 1)
        t(d, (x0 + pad, y0 + 16), 'Parked bills', 11.5, SLATE)
        t(d, (x0 + pad, y0 + 40), '3', 22, INK, True)
        t(d, (mid + 16, y0 + 16), 'Due today', 11.5, SLATE)
        t(d, (mid + 16, y0 + 40), 'Rs 15,000', 19, DANGER, True)
    else:
        t(d, (x0 + pad, y0 + 16), 'PARKED 3  ·  DUE TODAY Rs 15,000', 12.5, INK, True)


def card_owner_guidelines(d, x0, y0, x1, h=64, gap=10, filled=False):
    w = (x1 - x0 - gap) / 2
    for i, lab in enumerate(['Owner History', 'Guidelines']):
        bx = x0 + i * (w + gap)
        rr(d, (bx, y0, bx + w, y0 + h), 10, SOFT if filled and i == 0 else WHITE, '#DCE3EA')
        if i == 0:
            i_crown(d, bx + 15, y0 + h / 2 - 7.5, 15)
            t(d, (bx + 39, y0 + h / 2 - 8), lab, 12.5, SLATE_D, True)
        else:
            t(d, (bx + 16, y0 + h / 2 - 8), lab, 12.5, SLATE_D, True)


def caption(d, w, h, urdu_line, style_note, accent=NAVY):
    """The Urdu line under every picture: what is special about this one."""
    d.rectangle([0, (h - 58) * S, w * S, h * S], fill=WHITE)
    line(d, [(0, h - 58), (w, h - 58)], LINE, 1)
    d.rectangle([0, (h - 58) * S, 6 * S, h * S], fill=accent)
    tu(d, (w - 26, h - 45), urdu_line, 18, INK, 400)
    t(d, (26, h - 38), style_note, 12.5, SLATE)


def filler_band(d, x0, y0, x1, h, title='TODAY AT A GLANCE', lines=None):
    """When a page has leftover height, spend it on evidence rather than on air."""
    if h < 46:
        return
    rr(d, (x0, y0, x1, y0 + h), 11, WHITE, LINE)
    t(d, (x0 + 18, y0 + 14), title, 11.5, SLATE, True)
    rows = lines or [('Profit Rs 19,200', 'Bill Rs 9,150', 'Sale Rs 12,480', 'Expense Rs 850')]
    step = min(34, (h - 42) / max(1, len(rows)))   # clustered, never stretched
    for i, row in enumerate(rows):
        yy = y0 + 40 + i * step
        if i:
            line(d, [(x0 + 18, yy - step * .35), (x1 - 18, yy - step * .35)], '#F4F6F8', 1)
        cw = (x1 - x0 - 36) / 4
        for j, cell in enumerate(row[:4]):
            t(d, (x0 + 18 + j * cw, yy), cell, 11.5, SLATE_D)


def brand_disc(d, cx, cy, r=13, bg=NAVY, cut=WHITE):
    d.ellipse([(cx - r) * S, (cy - r) * S, (cx + r) * S, (cy + r) * S], fill=bg)
    d.rounded_rectangle([(cx - r * .5) * S, (cy - r * .3) * S, (cx + r * .23) * S, (cy + r * .5) * S],
                        radius=int((r * .22) * S), fill=cut)
    d.line([((cx + r * .08) * S, (cy - r * .38) * S), ((cx + r * .62) * S, (cy - r * .85) * S)],
           fill=cut, width=max(1, int((r * .2) * S)))


def explain_extend(d, x0, y0, x1, h):
    """A drawn explainer: what the Extend chip does on each press, and the two alternatives."""
    rr(d, (x0, y0, x1, y0 + h), 12, '#FBFCFD', '#E3E8ED')
    t(d, (x0 + 22, y0 + 18), 'HOW THE EXTEND CHIP BEHAVES', 10, SLATE, True)
    t(d, (x1 - 22, y0 + 18), 'drawn, not described', 10, MUTED, anchor='ra')

    gap = 22
    pw = (x1 - x0 - 22 * 2 - gap) / 2
    ph = h - 40 - 78
    for k in range(2):
        bx = x0 + 22 + k * (pw + gap)
        by = y0 + 44
        rr(d, (bx, by, bx + pw, by + ph), 9, WHITE, '#DCE3EA')
        # the mini card with its chip
        chip_w = 78
        if k == 0:      # pressed: chip filled, three rows visible
            rr(d, (bx + pw - chip_w - 14, by + 14, bx + pw - 14, by + 38), 7, SOFT, '#C4D0DC')
            i_pin(d, bx + pw - chip_w - 2, by + 21, 11, NAVY)
            t(d, (bx + pw - chip_w + 14, by + 19), 'Extend', 9, NAVY, True)
            rows = [('Today', True), ('This week', True), ('This month', True)]
        else:           # released: chip outlined, one row
            rr(d, (bx + pw - chip_w - 14, by + 14, bx + pw - 14, by + 38), 7, WHITE, '#D8DFE6')
            t(d, (bx + pw - chip_w + 8, by + 19), 'Extend', 9, '#3A4D63', True)
            rows = [('Today', True), ('This week', False), ('This month', False)]
        ry = by + 52
        for label, on in rows:
            if not on:
                continue
            t(d, (bx + 16, ry), label, 9, SLATE)
            t(d, (bx + 92, ry), 'Rs 19,200', 9, INK, True)
            if k == 0 and label != 'Today':
                i_pin(d, bx + pw - 26, ry + 1, 9, NAVY)
            ry += 20
        if k == 1:
            t(d, (bx + 16, ry + 6), 'week and month folded away', 8.5, MUTED)
        t(d, (bx, by + ph + 10), 'press 1' if k == 0 else 'press 2', 9.5, NAVY, True)
        t(d, (bx + 50, by + ph + 10),
          'week + month stay pinned open' if k == 0 else 'back to today only', 9.5, SLATE)

    t(d, (x0 + 22, y0 + h - 46), 'same end, two other ways', 9.5, MUTED, True)
    t(d, (x0 + 22, y0 + h - 30), 'right-click a card  →  Pin this card', 10, SLATE_D)
    t(d, (x0 + 300, y0 + h - 30), 'a small pin on each card', 10, SLATE_D)


def pin_alternatives(d, x0, y0, x1, h):
    """The two alternatives, drawn: right-click a card, or press the pin on the card itself."""
    rr(d, (x0, y0, x1, y0 + h), 11, WHITE, LINE)
    t(d, (x0 + 18, y0 + 15), 'TWO OTHER WAYS TO PIN', 10.5, SLATE, True)
    t(d, (x1 - 18, y0 + 15), 'same result as Extend', 9.5, MUTED, anchor='ra')

    colw = (x1 - x0 - 36 - 18) / 2
    # A: a card with the right-click menu drawn open
    ax = x0 + 18
    ay = y0 + 40
    rr(d, (ax, ay, ax + colw, ay + h - 78), 8, '#FBFCFD', '#E2E7EC')
    cwid = colw * .52
    rr(d, (ax + 12, ay + 12, ax + 12 + cwid, ay + 62), 6, WHITE, '#DCE3EA')
    t(d, (ax + 20, ay + 20), 'Today profit', 7.5, SLATE)
    t(d, (ax + 20, ay + 36), 'Rs 19,200', 10, INK, True)
    mx = ax + 16 + cwid
    my = ay + 24
    rr(d, (mx, my, mx + colw * .40, my + 46), 5, WHITE, '#C9D4DE')
    t(d, (mx + 7, my + 6), 'Open', 7.5, SLATE_D)
    line(d, [(mx + 4, my + 21), (mx + colw * .40 - 4, my + 21)], '#EDF1F4', 1)
    t(d, (mx + 7, my + 26), 'Pin this card', 7.5, NAVY, True)
    i_pin(d, mx + colw * .40 - 16, my + 27, 7, NAVY)
    t(d, (ax, y0 + h - 34), 'right-click a card  →  Pin', 9.5, SLATE_D, True)

    # B: a card with its own pin, pressed
    bx = x0 + 18 + colw + 18
    rr(d, (bx, ay, bx + colw, ay + h - 78), 8, '#FBFCFD', '#E2E7EC')
    rr(d, (bx + 12, ay + 12, bx + colw - 12, ay + 62), 6, WHITE, '#DCE3EA')
    t(d, (bx + 20, ay + 20), 'Today profit', 7.5, SLATE)
    t(d, (bx + 20, ay + 36), 'Rs 19,200', 10, INK, True)
    d.rounded_rectangle([(bx + colw - 32) * S, (ay + 18) * S, (bx + colw - 16) * S, (ay + 34) * S],
                        radius=int(4 * S), fill=SOFT)
    i_pin(d, bx + colw - 27, ay + 22, 9, NAVY)
    t(d, (bx, y0 + h - 34), 'a pin on the card itself', 9.5, SLATE_D, True)
