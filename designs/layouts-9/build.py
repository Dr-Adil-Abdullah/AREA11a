#!/usr/bin/env python3
"""The nine pictures. Every function returns one 1600x1000 RGB image.

Rules shared by all nine (from the owner):
  top bar stays on top - icons only in the rail - Extend beside a bare arrow - no title on the
  money card - Rs only - white / slate / navy - no space left for show.
"""
import os

from PIL import Image

from kit import (DANGER, F, INK, LINE, S, MUTED, NAVY, OK, OUT, SLATE, SLATE_D, SOFT, WARN, WHITE,
                 activity_card, canvas, caption, card_drawer, card_low, card_money,
                 card_owner_guidelines, card_parked_due, card_today_4, card_weekmonth, filler_band,
                 explain_extend, i_chev, i_crown, i_pin, line, pin_alternatives, rail, rr,
                 t, topbar)

W, H = 1600, 1000
BOTTOM = 932          # above the 58px Urdu caption strip
TOP = 88              # below the 66px top bar, plus air


def save(im, name):
    im.resize((W, H), Image.LANCZOS).save(os.path.join(OUT, name))
    return os.path.join(OUT, name)


# ------------------------------------------------------------------ 01  CLEAN GRID
def s01():
    """White cards, one measure across - the neutral baseline."""
    im, d = canvas(W, H, '#F6F7F9')
    rail(d, 0, 0, H, w=66)
    topbar(d, W)
    X0, X1 = 92, W - 26
    money_w = 320
    L = X1 - money_w - 14
    y = TOP

    card_today_4(d, X0, y, L, h=108)
    card_money(d, X1 - money_w, y, X1, h=108)
    y += 108 + 14

    footer_h = 64
    tail_h = 178
    card_h = BOTTOM - y - 14 - tail_h - 14 - footer_h
    card_weekmonth(d, X0, y, L, h=card_h)

    drawer_h = 170
    card_drawer(d, X1 - money_w, y, X1, h=drawer_h)
    ry = y + drawer_h + 14
    rr(d, (X1 - money_w, ry, X1, y + card_h), 11, WHITE, LINE)
    t(d, (X1 - money_w + 18, ry + 16), 'OPEN ITEMS', 11.5, SLATE, True)
    rows = [('Stock minus', '0', SLATE), ('Expiry  0 / 0', '—', SLATE),
            ('Parked bills', '3', INK), ('Due today', 'Rs 15,000', DANGER), ('Shift', 'Open', OK)]
    for i, (k, v, c) in enumerate(rows):
        yy = ry + 46 + i * 30
        t(d, (X1 - money_w + 18, yy), k, 11, SLATE_D)
        t(d, (X1 - 18, yy - 1), v, 12.5, c, True, anchor='ra')
        if i < len(rows) - 1:
            line(d, [(X1 - money_w + 18, yy + 22), (X1 - 18, yy + 22)], '#F4F6F8', 1)
    y += card_h + 14

    card_low(d, X0, y, X0 + 420, h=tail_h, pad=18, tall=True)
    activity_card(d, X0 + 420 + 14, y, X1, h=tail_h, rows=5, footer=None)
    y += tail_h + 14
    card_owner_guidelines(d, X0, y, X1, h=footer_h)
    caption(d, W, H, 'سب سے سادہ اور محفوظ: سفید کارڈ، ایک ہی گرڈ، اوپر چار «Today»، نیچے ہفتہ/مہینہ پکا کھلا۔ جگہ ضائع نہیں — کارڈ آخر تک بھرے ہیں۔',
            '01  CLEAN GRID  ·  the neutral baseline')
    return im


# ------------------------------------------------------------------ 02  DARK HEAD
def s02():
    """A deep navy band holds the four figures: today reads before anything else."""
    im, d = canvas(W, H, '#F5F7F9')
    rail(d, 0, 0, H, w=66, bg='#0E2338', border=False, icon_c='#7E93A8', active_c=WHITE,
         pill_fill='#1B3A56')
    topbar(d, W, bg='#0E2338', brand=WHITE, arrow_c='#2E5B85', border=False,
           brand_text=WHITE, extend='toolbar', extend_dark=True)

    X0, X1 = 92, W - 26
    hb_h = 190
    d.rectangle([66 * 2, 66 * 2, X1 * 2, (66 + hb_h) * 2], fill='#10273D')
    cw = (X1 - X0 - 44 * 2 - 18 * 3) / 4
    for i, (label, value, color) in enumerate([('Today Profit', 'Rs 19,200', '#6FD3AE'),
                                               ('Today Bill', 'Rs 9,150', WHITE),
                                               ('Today Sale', 'Rs 12,480', WHITE),
                                               ('Today Expense', 'Rs 850', '#E8B27A')]):
        bx = X0 + 44 + i * (cw + 18)
        t(d, (bx, 66 + 38), label.upper(), 11, '#7E93A8', True)
        t(d, (bx, 66 + 66), value, 31, color, True)
        if i:
            line(d, [(bx - 9, 66 + 40), (bx - 9, 66 + 130)], '#22405C', 1)

    y = 66 + hb_h + 16
    B = BOTTOM - 64 - 14                     # baseline above the Owner/Guidelines row
    money_w = 326
    L = X1 - money_w - 14

    # right column: money, parked, drawer, then what came in - straight down to the baseline
    card_money(d, X1 - money_w, y, X1, h=104)
    rr(d, (X1 - money_w, y + 118, X1, y + 222), 11, WHITE, LINE)
    t(d, (X1 - money_w + 18, y + 134), 'PARKED  ·  DUE TODAY', 11, SLATE, True)
    t(d, (X1 - money_w + 18, y + 158), '3', 21, INK, True)
    t(d, (X1 - money_w + 44, y + 162), '·', 15, MUTED)
    t(d, (X1 - money_w + 58, y + 160), 'Rs 15,000', 18, DANGER, True)
    t(d, (X1 - money_w + 18, y + 190), 'shift open · drawer Rs 42,680', 10.5, SLATE)
    card_drawer(d, X1 - money_w, y + 236, X1, h=150)
    card_drawer(d, X1 - money_w, y + 400, X1, h=264) if False else None
    rr(d, (X1 - money_w, y + 400, X1, B), 11, WHITE, LINE)
    t(d, (X1 - money_w + 18, y + 416), 'BY PAYMENT', 11.5, SLATE, True)
    for i, (k, v) in enumerate([('Cash', 'Rs 28,400'), ('Easypaisa', 'Rs 4,500'),
                                ('JazzCash', 'Rs 3,780'), ('Bank', 'Rs 6,000'),
                                ('Total', 'Rs 42,680')]):
        yy = y + 450 + i * 40
        t(d, (X1 - money_w + 18, yy), k, 11.5, SLATE_D)
        t(d, (X1 - 18, yy - 1), v, 12.5, NAVY if i == 4 else INK, True, anchor='ra')
        line(d, [(X1 - money_w + 18, yy + 24), (X1 - 18, yy + 24)], '#F4F6F8', 1)

    # left: the pinned matrix, three state cards, then the last bills
    tall = B - y
    matrix_h = tall - 14 - 150 - 14 - 96
    card_weekmonth(d, X0, y, L, h=matrix_h)
    y2 = y + matrix_h + 14
    gap = 14
    cw3 = (L - X0 - gap * 2) / 3
    card_drawer(d, X0, y2, X0 + cw3, h=150)
    card_low(d, X0 + cw3 + gap, y2, X0 + cw3 * 2 + gap * 2, h=150, pad=16)
    t(d, (X0 + cw3 + gap + 16, y2 + 124), 'review the seven  →', 10.5, NAVY, True)
    rr(d, (X0 + (cw3 + gap) * 2, y2, L, y2 + 150), 11, WHITE, LINE)
    t(d, (X0 + (cw3 + gap) * 2 + 16, y2 + 16), 'SHIFT', 11.5, SLATE, True)
    t(d, (X0 + (cw3 + gap) * 2 + 16, y2 + 42), 'Open', 15, OK, True)
    t(d, (X0 + (cw3 + gap) * 2 + 16, y2 + 70), 'since 08:00', 10.5, SLATE)
    t(d, (X0 + (cw3 + gap) * 2 + 16, y2 + 94), 'closes 22:00', 10.5, SLATE)
    t(d, (X0 + (cw3 + gap) * 2 + 16, y2 + 124), 'open the drawer page  →', 10.5, NAVY, True)
    activity_card(d, X0, y2 + 164, L, h=B - (y2 + 164), rows=2, footer=None)
    card_owner_guidelines(d, X0, BOTTOM - 64, X1, h=64)
    caption(d, W, H, 'گہری نیوی پٹی اوپر: چار «Today» اعداد سب سے بڑے، ایک ہی نظر میں۔ صحن کے آخر تک رقم، پارک بل اور ادائیگیاں دائیں کالم میں — کوئی خالی گوشہ نہیں۔',
            '02  DARK HEAD  ·  today first, at a glance')
    return im


# ------------------------------------------------------------------ 03  SEGMENTED
def s03():
    """One sales card with Today | Week | Month tabs; the Extend chip shows both of its presses."""
    im, d = canvas(W, H, '#F7F8FA')
    rail(d, 0, 0, H, w=66)
    topbar(d, W, extend='split', note='right-click a tab to pin it')
    X0, X1 = 92, W - 26
    y = TOP
    sw = 520
    card_bottom = BOTTOM - 64 - 14

    rr(d, (X0, y, X0 + sw, card_bottom), 12, WHITE, LINE)
    t(d, (X0 + 26, y + 20), 'SALES', 12, SLATE, True)
    t(d, (X0 + 26, y + 44), 'Rs 19,200', 38, OK, True)
    wnum = d.textlength('Rs 19,200', font=F(38, True)) / S
    t(d, (X0 + 26 + wnum + 12, y + 64), 'profit today', 12, SLATE)

    tx, ty = X0 + 26, y + 110
    tw = 112
    d.rounded_rectangle([tx * 2, ty * 2, (tx + tw * 3 + 8) * 2, (ty + 34) * 2], radius=17, fill='#EFF2F6')
    d.rounded_rectangle([tx * 2, ty * 2, (tx + tw + 4) * 2, (ty + 34) * 2], radius=17,
                        fill=WHITE, outline='#DCE3EA', width=2)
    for i, lab in enumerate(['Today', 'This Week', 'This Month']):
        t(d, (tx + 16 + i * tw, ty + 10), lab, 11.5, NAVY if i == 0 else SLATE, i == 0)

    line(d, [(X0 + 26, ty + 58), (X0 + sw - 26, ty + 58)], LINE, 1)
    rows = [('Profit', 'Rs 19,200', OK, '+4.1% vs yesterday'), ('Bill', 'Rs 9,150', INK, '38 bills'),
            ('Sale', 'Rs 12,480', INK, '128 items'), ('Expense', 'Rs 850', WARN, '4 entries')]
    ry = ty + 76
    for name, value, color, note in rows:
        t(d, (X0 + 26, ry), name, 11.5, SLATE)
        t(d, (X0 + 26, ry + 18), value, 19, color, True)
        t(d, (X0 + sw - 26, ry + 10), note, 10.5, MUTED, anchor='ra')
        line(d, [(X0 + 26, ry + 56), (X0 + sw - 26, ry + 56)], '#F4F6F8', 1)
        ry += 66

    # by payment: honest content for the rest of the card
    t(d, (X0 + 26, ry + 6), 'BY PAYMENT', 9.5, MUTED, True)
    pay = [('Cash', 'Rs 28,400'), ('Easypaisa', 'Rs 4,500'), ('JazzCash', 'Rs 3,780'), ('Bank', 'Rs 6,000')]
    for i, (k, v) in enumerate(pay):
        col, row = i % 2, i // 2
        bx = X0 + 26 + col * ((sw - 52) / 2)
        by = ry + 30 + row * 26
        t(d, (bx, by), k, 11, SLATE_D)
        t(d, (bx + (sw - 52) / 2 - 20, by), v, 11.5, INK, True, anchor='ra')

    # top sellers fill the middle of the tall card with evidence, not air
    ty2 = ry + 82
    line(d, [(X0 + 26, ty2 - 14), (X0 + sw - 26, ty2 - 14)], '#E9EDF1', 1)
    t(d, (X0 + 26, ty2), 'TOP SELLERS TODAY', 9.5, MUTED, True)
    tops = [('Panadol 500mg', '40 strips', 'Rs 4,800'), ('Augmentin 625mg', '12 packs', 'Rs 3,240'),
            ('Brufen 400mg', '26 strips', 'Rs 1,820'), ('Glucophage 500mg', '18 packs', 'Rs 1,620')]
    for i, (a, b, c) in enumerate(tops):
        yy = ty2 + 24 + i * 30
        t(d, (X0 + 26, yy), a, 11, SLATE_D)
        t(d, (X0 + 220, yy), b, 10, MUTED)
        t(d, (X0 + sw - 26, yy - 1), c, 11.5, INK, True, anchor='ra')
        line(d, [(X0 + 26, yy + 22), (X0 + sw - 26, yy + 22)], '#F4F6F8', 1)

    ey = card_bottom - 66
    rr(d, (X0 + 26, ey, X0 + sw - 26, ey + 48), 10, '#FBFCFD', '#E3E8ED')
    i_pin(d, X0 + 40, ey + 16, 13, NAVY)
    t(d, (X0 + 62, ey + 13), 'press 1 = week + month pinned', 10.5, SLATE_D, True)
    t(d, (X0 + 62, ey + 28), 'press 2 = today only', 10.5, MUTED)

    # right: the four today figures in a 2 x 2, then drawer + stock sharing one pane below
    rx0 = X0 + sw + 16
    card_money(d, rx0, y, X1, h=104)
    cw = (X1 - rx0 - 14) / 2
    for i, (label, value, color) in enumerate([('Today Profit', 'Rs 19,200', OK), ('Today Bill', 'Rs 9,150', INK),
                                               ('Today Sale', 'Rs 12,480', INK), ('Today Expense', 'Rs 850', WARN)]):
        bx = rx0 + (i % 2) * (cw + 14)
        by = y + 118 + (i // 2) * 90
        rr(d, (bx, by, bx + cw, by + 76), 11, WHITE, LINE)
        t(d, (bx + 15, by + 13), label.upper(), 10, SLATE, True)
        t(d, (bx + 15, by + 42), value, 19, color, True)

    py = y + 118 + 180 + 14
    rr(d, (rx0, py, X1, card_bottom), 12, WHITE, LINE)
    t(d, (rx0 + 20, py + 18), 'DRAWER  Rs 42,680', 11, SLATE, True)
    t(d, (rx0 + 20, py + 40), 'cash 28,400  ·  EP 4,500  ·  JC 3,780  ·  bank 6,000', 10.5, SLATE_D)
    line(d, [(rx0 + 20, py + 66), (X1 - 20, py + 66)], '#E9EDF1', 1)
    t(d, (rx0 + 20, py + 80), 'STOCK', 11, SLATE, True)
    cwid = (X1 - rx0 - 40) / 4
    for i, (k, v, c) in enumerate([('Low product', '9', INK), ('Low stock', '7', WARN),
                                   ('Minus', '0', SLATE), ('Expiry', '0 / 0', SLATE)]):
        bx = rx0 + 20 + i * cwid
        t(d, (bx, py + 106), k, 10, SLATE)
        t(d, (bx, py + 122), v, 17, c, True)
    t(d, (rx0 + 20, py + 160), 'shift open  ·  08:00 – 22:00  ·  parked 3  ·  due today Rs 15,000', 10.5, SLATE)
    explain_extend(d, rx0, py + 190, X1, card_bottom - (py + 190))

    card_owner_guidelines(d, X0, BOTTOM - 64, X1, h=64)
    caption(d, W, H, 'ٹیب والا انداز: Today | Week | Month ایک ہی کارڈ میں۔ نیچے تصویر سے سمجھایا گیا ہے کہ «Extend» پہلی بار دبائیں تو ہفتہ/مہینہ پکے کھلتے ہیں، دوسری بار صرف Today۔',
            '03  SEGMENTED  ·  Extend as a two-press chip')
    return im


# ------------------------------------------------------------------ 04  LEDGER
def s04():
    """No cards at all: hairline rules, the calm of a well-kept ledger."""
    im, d = canvas(W, H, WHITE)
    rail(d, 0, 0, H, w=66)
    topbar(d, W, extend='toolbar')
    X0, X1 = 92, W - 26
    y = 96
    BOT = BOTTOM - 16

    t(d, (X0, y), 'TODAY', 12, INK, True)
    t(d, (X0 + 58, y + 1), 'the three periods are pinned open by Extend', 10.5, MUTED)
    y += 38
    cw = (X1 - X0 - 120) / 4
    for i, hh in enumerate(['PROFIT', 'BILL', 'SALE', 'EXPENSE']):
        t(d, (X0 + 120 + i * cw, y), hh, 9.5, MUTED, True)
    line(d, [(X0, y + 20), (X1, y + 20)], '#D9E0E7', 1)
    yy = y + 32
    for per in ['TODAY', 'THIS WEEK', 'THIS MONTH']:
        strong = per == 'TODAY'
        t(d, (X0, yy + 8), per, 9.5, SLATE, True)
        for i, v in enumerate(['Rs 19,200', 'Rs 9,150', 'Rs 12,480', 'Rs 850']):
            c = (OK if i == 0 else WARN if i == 3 else INK) if strong else SLATE_D
            t(d, (X0 + 120 + i * cw, yy), v, 20 if strong else 14, c, strong)
        line(d, [(X0, yy + 42), (X1, yy + 42)], '#EEF2F5', 1)
        yy += 56
    y = yy + 46

    cols = [
        ('STOCK', [('Low product', '9'), ('Low stock', '7'), ('Stock minus', '0'),
                   ('Expiry  soon / past', '0 / 0'), ('Products active', '312')]),
        ('CASH DRAWER', [('Total', 'Rs 42,680'), ('Cash', 'Rs 28,400'), ('Easypaisa', 'Rs 4,500'),
                         ('JazzCash', 'Rs 3,780'), ('Bank', 'Rs 6,000')]),
        ('OPEN', [('Supplier payable', 'Rs 64,500'), ('Customer credit', 'Rs 18,200'),
                  ('Parked bills', '3'), ('Due today', 'Rs 15,000'), ('Shift', 'open since 08:00')]),
    ]
    cw3 = (X1 - X0 - 2 * 30) / 3
    for ci, (title, items) in enumerate(cols):
        cx = X0 + ci * (cw3 + 30)
        t(d, (cx, y), title, 10, SLATE, True)
        line(d, [(cx, y + 18), (cx + cw3, y + 18)], '#D9E0E7', 1)
        ry = y + 32
        for k, v in items:
            t(d, (cx, ry + 3), k, 11.5, SLATE_D)
            t(d, (cx + cw3, ry), v, 13, INK, True, anchor='ra')
            line(d, [(cx, ry + 28), (cx + cw3, ry + 28)], '#F4F6F8', 1)
            ry += 40
    y += 32 + 5 * 40 + 34

    # two ruled lists side by side: traffic on the left, what sold on the right
    line(d, [(X0, y), (X1, y)], '#D9E0E7', 1)
    half = (X1 - X0 - 34) / 2
    t(d, (X0, y + 14), 'TODAY SO FAR', 9.5, MUTED, True)
    t(d, (X0 + half + 34, y + 14), 'TOP SELLING', 9.5, MUTED, True)
    left = [('Bill #2841  ·  cash', 'Rs 1,240', '09:42'), ('Bill #2840  ·  Easypaisa', 'Rs 3,860', '09:20'),
            ('Return · Paracetamol x2', '− Rs 180', '09:05'), ('Expense · tea, staff', 'Rs 120', '08:58')]
    right = [('Panadol 500mg  ·  40 strips', 'Rs 4,800'), ('Augmentin 625mg  ·  12', 'Rs 3,240'),
             ('Brufen 400mg  ·  26', 'Rs 1,820'), ('Glucophage 500mg  ·  18', 'Rs 1,620')]
    for i, (a, b, c) in enumerate(left):
        ay = y + 38 + i * 28
        t(d, (X0, ay), a, 11, SLATE_D)
        t(d, (X0 + half - 70, ay - 1), b, 11.5, INK, True, anchor='ra')
        t(d, (X0 + half, ay + 1), c, 9.5, MUTED, anchor='ra')
        line(d, [(X0, ay + 20), (X0 + half, ay + 20)], '#F7F8FA', 1)
    for i, (a, b) in enumerate(right):
        ay = y + 38 + i * 28
        rx = X0 + half + 34
        t(d, (rx, ay), a, 11, SLATE_D)
        t(d, (X1, ay - 1), b, 11.5, INK, True, anchor='ra')
        line(d, [(rx, ay + 20), (X1, ay + 20)], '#F7F8FA', 1)
    y += 38 + 4 * 28 + 40

    line(d, [(X0, y), (X1, y)], '#D9E0E7', 1)
    i_crown(d, X0 + 2, y + 22, 14)
    t(d, (X0 + 26, y + 20), 'Owner History', 12.5, SLATE_D, True)
    t(d, (X0 + 200, y + 20), 'Guidelines', 12.5, SLATE_D)
    t(d, (X1, y + 21), 'Area11 Pharmacy  ·  Rs only', 10, MUTED, anchor='ra')

    caption(d, W, H, 'بغیر کارڈ: صرف لکیریں اور قطاریں — کھاتے جیسا سنجیدہ انداز، جو سارا دن کھلا رہے۔ آج، ہفتہ، مہینہ، اسٹاک، ڈرائر، واجبات — سب ایک صفحے پر، بغیر سجاوٹ۔',
            '04  LEDGER  ·  density without clutter')
    return im


# ------------------------------------------------------------------ 05  HERO PAIR
def s05():
    """Profit and drawer as two big panels; the four measures become a quiet strip."""
    im, d = canvas(W, H, '#F4F6F8')
    rail(d, 0, 0, H, w=66)
    topbar(d, W, extend='pinned', note='one press opened it  ·  right-click pins a card')
    X0, X1 = 92, W - 26
    y = TOP
    hw = (X1 - X0 - 16) / 2

    rr(d, (X0, y, X0 + hw, y + 190), 12, NAVY, NAVY)
    t(d, (X0 + 26, y + 24), 'TODAY PROFIT', 11, '#8FA6BB', True)
    t(d, (X0 + 26, y + 46), 'Rs 19,200', 46, WHITE, True)
    t(d, (X0 + 28, y + 116), 'This week', 10.5, '#8FA6BB')
    t(d, (X0 + 28, y + 132), 'Rs 19,200', 16, '#C7D6E2', True)
    t(d, (X0 + 168, y + 116), 'This month', 10.5, '#8FA6BB')
    t(d, (X0 + 168, y + 132), 'Rs 19,200', 16, '#C7D6E2', True)
    t(d, (X0 + 308, y + 116), 'Shift', 10.5, '#8FA6BB')
    t(d, (X0 + 308, y + 132), 'Open', 16, '#6FD3AE', True)

    card_drawer(d, X0 + hw + 16, y, X1, h=224)
    y += 224 + 14

    money_w = 318
    L = X1 - money_w - 14
    cw = (L - X0 - 12 * 2) / 3
    for i, (lab, val, c) in enumerate([('TODAY BILL', 'Rs 9,150', INK), ('TODAY SALE', 'Rs 12,480', INK),
                                       ('TODAY EXPENSE', 'Rs 850', WARN)]):
        bx = X0 + i * (cw + 12)
        rr(d, (bx, y, bx + cw, y + 100), 11, WHITE, LINE)
        t(d, (bx + 16, y + 15), lab, 10.5, SLATE, True)
        t(d, (bx + 16, y + 54), val, 23, c, True)
    card_money(d, X1 - money_w, y, X1, h=100)
    y += 100 + 14

    tail_h = 176
    card_h = BOTTOM - y - 14 - 64 - tail_h - 14
    card_weekmonth(d, X0, y, L, h=card_h)
    rr(d, (X1 - money_w, y, X1, y + card_h), 11, WHITE, LINE)
    t(d, (X1 - money_w + 18, y + 16), 'STOCK', 11.5, SLATE, True)
    for i, (k, v, c) in enumerate([('Low product', '9', INK), ('Low stock', '7', WARN),
                                   ('Stock minus', '0', SLATE), ('Expiry', '0 / 0', SLATE),
                                   ('Parked bills', '3', INK), ('Due today', 'Rs 15,000', DANGER)]):
        t(d, (X1 - money_w + 18, y + 50 + i * 26), k, 11, SLATE_D)
        t(d, (X1 - 18, y + 49 + i * 26), v, 12.5, c, True, anchor='ra')
        if i < 5:
            line(d, [(X1 - money_w + 18, y + 68 + i * 26), (X1 - 18, y + 68 + i * 26)], '#F4F6F8', 1)
    line(d, [(X1 - money_w + 18, y + card_h - 44), (X1 - 18, y + card_h - 44)], '#EDF1F4', 1)
    t(d, (X1 - money_w + 18, y + card_h - 26), 'open stock  →', 10.5, NAVY, True)
    # keep the link below the last row, never on top of it
    y += card_h + 14
    activity_card(d, X0, y, X0 + (X1 - X0) * .58, h=tail_h, rows=5, footer=None)
    pin_alternatives(d, X0 + (X1 - X0) * .58 + 14, y, X1, h=tail_h)
    y += tail_h + 14
    card_owner_guidelines(d, X0, y, X1, h=64)
    caption(d, W, H, 'دو حصوں کا ہیرو: بائیں گہرا کارڈ منافع، دائیں ڈرائر۔ «Extend» یہاں پکا ہوا دکھایا ہے (Pinned چپ)، اور ہر کارڈ پر «پن» کا متبادل راستہ بھی دائیں طرف لکھا ہے۔',
            '05  HERO PAIR  ·  profit and drawer, side by side')
    return im


# ------------------------------------------------------------------ 06  INSET STRIP
def s06():
    """Today in one dark ribbon; week and month live in the drawer Extend pulled open."""
    im, d = canvas(W, H, '#F7F8FA')
    rail(d, 0, 0, H, w=66)
    topbar(d, W, extend='toolbar')
    X0, X1 = 92, W - 26
    y = TOP

    rr(d, (X0, y, X1, y + 92), 12, '#101F31', '#101F31')
    t(d, (X0 + 22, y + 14), 'TODAY', 9.5, '#7E93A8', True)
    cw = (X1 - X0 - 44) / 4
    for i, (label, value, color) in enumerate([('Profit', 'Rs 19,200', '#6FD3AE'), ('Bill', 'Rs 9,150', WHITE),
                                               ('Sale', 'Rs 12,480', WHITE), ('Expense', 'Rs 850', '#E8B27A')]):
        bx = X0 + 22 + i * cw
        t(d, (bx, y + 40), label.upper(), 9.5, '#7E93A8', True)
        t(d, (bx, y + 54), value, 18, color, True)
        if i:
            line(d, [(bx - 10, y + 40), (bx - 10, y + 78)], '#22405C', 1)
    y += 92 + 14

    money_w = 320
    L = X1 - money_w - 14
    drawer_h = 268
    rr(d, (X0, y, L, y + drawer_h), 12, WHITE, LINE)
    t(d, (X0 + 20, y + 16), 'THIS WEEK  ·  THIS MONTH', 10.5, SLATE, True)
    i_pin(d, L - 34, y + 18, 12, NAVY)
    t(d, (L - 44, y + 16), 'held open', 10, MUTED, anchor='ra')
    line(d, [(X0 + 20, y + 40), (L - 20, y + 40)], '#D9E0E7', 1)
    half = (L - X0 - 40) / 2
    for ci, period in enumerate(['THIS WEEK', 'THIS MONTH']):
        bx = X0 + 20 + ci * half
        t(d, (bx, y + 52), period, 9.5, MUTED, True)
        for j, (label, value, color) in enumerate([('Profit', 'Rs 19,200', OK), ('Bill', 'Rs 9,150', INK),
                                                   ('Sale', 'Rs 12,480', INK), ('Expense', 'Rs 850', WARN)]):
            yy = y + 78 + j * 42
            t(d, (bx, yy + 3), label, 11, SLATE)
            t(d, (bx + half - 26, yy), value, 15, color, True, anchor='ra')
            if j < 3:
                line(d, [(bx, yy + 30), (bx + half - 26, yy + 30)], '#F4F6F8', 1)

    card_money(d, X1 - money_w, y, X1, h=104)
    card_drawer(d, X1 - money_w, y + 118, X1, h=drawer_h - 118)
    y += drawer_h + 14

    gap = 14
    cw3 = (L - X0 - gap * 2) / 3
    row_h = 132
    card_low(d, X0, y, X0 + cw3, h=row_h, pad=16)
    rr(d, (X0 + cw3 + gap, y, X0 + cw3 * 2 + gap * 2, y + row_h), 11, WHITE, LINE)
    t(d, (X0 + cw3 + gap + 16, y + 15), 'WAITING', 11.5, SLATE, True)
    t(d, (X0 + cw3 + gap + 16, y + 42), '3 bills parked', 13, INK, True)
    t(d, (X0 + cw3 + gap + 16, y + 64), 'Due today Rs 15,000', 10.5, DANGER, True)
    t(d, (X0 + cw3 + gap + 16, y + row_h - 26), 'open parked  →', 10.5, NAVY, True)
    rr(d, (X0 + (cw3 + gap) * 2, y, L, y + row_h), 11, WHITE, LINE)
    t(d, (X0 + (cw3 + gap) * 2 + 16, y + 15), 'SHIFT', 11.5, SLATE, True)
    t(d, (X0 + (cw3 + gap) * 2 + 16, y + 40), 'Open', 14, OK, True)
    t(d, (X0 + (cw3 + gap) * 2 + 16, y + 64), 'since 08:00 · closes 22:00', 10, SLATE)
    t(d, (X0 + (cw3 + gap) * 2 + 16, y + row_h - 26), 'open the drawer page  →', 10.5, NAVY, True)
    y += row_h + 14
    activity_card(d, X0, y, X1, h=BOTTOM - 64 - 14 - y, rows=4, footer=None)
    card_owner_guidelines(d, X0, BOTTOM - 64, X1, h=64)
    caption(d, W, H, 'پتلی گہری پٹی میں آج کے اعداد؛ ہفتہ اور مہینہ الگ دراز میں جسے «Extend» کھولتا اور پن کرتا ہے۔ نیچے چھوٹے کارڈ اپنی اونچائی کے مطابق، پھر بلوں کی فہرست۔',
            '06  INSET STRIP  ·  today is a ribbon, week is a drawer')
    return im


# ------------------------------------------------------------------ 07  TILE MOSAIC
def s07():
    """Ten equal tiles - the shape the app already has, so nothing has to be relearned."""
    im, d = canvas(W, H, '#F5F7F9')
    rail(d, 0, 0, H, w=66)
    topbar(d, W)
    X0, X1 = 92, W - 26
    y = TOP
    gap = 13
    cw = (X1 - X0 - gap * 3) / 4

    tiles = [('TODAY PROFIT', 'Rs 19,200', OK), ('TODAY BILL', 'Rs 9,150', INK),
             ('TODAY SALE', 'Rs 12,480', INK), ('TODAY EXPENSE', 'Rs 850', WARN),
             ('LOW PRODUCT', '9', INK), ('LOW STOCK', '7', WARN),
             ('STOCK MINUS', '0', SLATE), ('EXPIRY', '0 / 0', SLATE)]
    th = 104
    for i, (lab, val, c) in enumerate(tiles):
        bx = X0 + (i % 4) * (cw + gap)
        by = y + (i // 4) * (th + gap)
        rr(d, (bx, by, bx + cw, by + th), 11, WHITE, LINE)
        t(d, (bx + 15, by + 15), lab, 10.5, SLATE, True)
        t(d, (bx + 15, by + 58), val, 23, c, True)
    y += 2 * (th + gap)

    row_h = 116
    card_money(d, X0, y, X0 + cw, h=row_h)
    card_drawer(d, X0 + (cw + gap), y, X0 + 2 * (cw + gap) - gap, h=row_h)
    rr(d, (X0 + 2 * (cw + gap), y, X0 + 3 * (cw + gap) - gap, y + row_h), 11, WHITE, LINE)
    t(d, (X0 + 2 * (cw + gap) + 15, y + 15), 'PARKED BILLS', 10.5, SLATE, True)
    t(d, (X0 + 2 * (cw + gap) + 15, y + 44), '3', 23, INK, True)
    t(d, (X0 + 2 * (cw + gap) + 15, y + 82), 'Due today Rs 15,000', 10.5, DANGER)
    rr(d, (X0 + 3 * (cw + gap), y, X1, y + row_h), 11, WHITE, LINE)
    t(d, (X0 + 3 * (cw + gap) + 15, y + 15), 'SHIFT', 10.5, SLATE, True)
    t(d, (X0 + 3 * (cw + gap) + 15, y + 44), 'Open', 17, OK, True)
    t(d, (X0 + 3 * (cw + gap) + 15, y + 80), 'drawer Rs 42,680', 10.5, SLATE)
    y += row_h + gap

    band_h = 108
    rr(d, (X0, y, X1, y + band_h), 11, WHITE, LINE)
    i_pin(d, X0 + 18, y + 17, 12, NAVY)
    t(d, (X0 + 36, y + 15), 'PINNED BY EXTEND', 9.5, NAVY, True)
    t(d, (X0 + 176, y + 15), 'today  ·  this week  ·  this month', 9.5, MUTED)
    cwid = (X1 - X0 - 36) / 4
    for i, (label, value, color) in enumerate([('Profit', 'Rs 19,200', OK), ('Bill', 'Rs 9,150', INK),
                                               ('Sale', 'Rs 12,480', INK), ('Expense', 'Rs 850', WARN)]):
        bx = X0 + 18 + i * cwid
        t(d, (bx, y + 44), label, 10, SLATE)
        t(d, (bx, y + 60), value, 15, color, True)
        t(d, (bx, y + 84), f'week {value[3:]}  ·  month {value[3:]}', 9.5, MUTED)
    y += band_h + 14

    footer_h = 64
    activity_card(d, X0, y, X1, h=BOTTOM - footer_h - 14 - y, rows=5, footer=None)
    card_owner_guidelines(d, X0, BOTTOM - footer_h, X1, h=footer_h)
    caption(d, W, H, 'دس برابر ٹائلیں — بالکل وہی شکل جو ایپ ابھی ہے، سو کچھ سیکھنے کی ضرورت نہیں۔ تبدیلی صرف رنگ، خاموش ترتیب اور «Extend» کی پکی پٹی ہے۔',
            '07  TILE MOSAIC  ·  the shape the app already has')
    return im


# ------------------------------------------------------------------ 08  STEEL BAND
def s08():
    """A soft slate band under the bar carries the tabs and the figures; the money card floats on it."""
    im, d = canvas(W, H, '#F3F5F8')
    rail(d, 0, 0, H, w=66)
    topbar(d, W, extend='split')
    X0, X1 = 92, W - 26
    band_y, band_h = 66, 216
    d.rectangle([66 * 2, band_y * 2, W * 2, (band_y + band_h) * 2], fill='#E9EEF4')
    line(d, [(66, band_y + band_h), (W, band_y + band_h)], '#D7E0E9', 1)
    y = band_y + 22
    money_w = 332
    L = X1 - money_w - 16

    tx = X0
    for i, lab in enumerate(['Today', 'This Week', 'This Month']):
        wtxt = 92 if i == 0 else 112
        if i == 0:
            d.rounded_rectangle([tx * 2, y * 2, (tx + wtxt) * 2, (y + 34) * 2], radius=18, fill=WHITE)
        t(d, (tx + 18, y + 9), lab, 12, NAVY if i == 0 else '#5B6E82', i == 0)
        tx += wtxt + 6
    i_pin(d, tx + 8, y + 11, 12, NAVY)
    t(d, (tx + 26, y + 9), 'pinned', 10.5, '#5B6E82', True)

    cw = (L - X0 - 30) / 4
    for i, (label, value, color) in enumerate([('Profit', 'Rs 19,200', OK), ('Bill', 'Rs 9,150', INK),
                                               ('Sale', 'Rs 12,480', INK), ('Expense', 'Rs 850', WARN)]):
        bx = X0 + i * cw
        t(d, (bx, y + 64), label.upper(), 9.5, '#5B6E82', True)
        t(d, (bx, y + 84), value, 26, color, True)
        if i:
            line(d, [(bx - 12, y + 66), (bx - 12, y + 130)], '#D2DBE4', 1)
    card_money(d, X1 - money_w, band_y + 56, X1, h=116)
    y = band_y + band_h + 16

    # three state cards, sized to their content
    gap = 14
    cw3 = (L - X0 - gap * 2) / 3
    top_h = 254
    card_drawer(d, X0, y, X0 + cw3, h=top_h)
    rr(d, (X0 + cw3 + gap, y, X0 + cw3 * 2 + gap * 2, y + top_h), 11, WHITE, LINE)
    t(d, (X0 + cw3 + gap + 18, y + 16), 'STOCK', 11.5, SLATE, True)
    for i, (k, v, c) in enumerate([('Low product', '9', INK), ('Low stock', '7', WARN),
                                   ('Stock minus', '0', SLATE), ('Expiry 0 / 0', '—', SLATE),
                                   ('Products active', '312', INK)]):
        t(d, (X0 + cw3 + gap + 18, y + 54 + i * 34), k, 11, SLATE_D)
        t(d, (X0 + cw3 * 2 + gap * 2 - 18, y + 53 + i * 34), v, 12.5, c, True, anchor='ra')
        if i < 4:
            line(d, [(X0 + cw3 + gap + 18, y + 76 + i * 34), (X0 + cw3 * 2 + gap * 2 - 18, y + 76 + i * 34)],
                 '#F4F6F8', 1)
    t(d, (X0 + cw3 + gap + 18, y + top_h - 30), 'low-stock list  →', 10.5, NAVY, True)

    rr(d, (X0 + (cw3 + gap) * 2, y, L, y + top_h), 11, WHITE, LINE)
    t(d, (X0 + (cw3 + gap) * 2 + 18, y + 16), 'OPEN ITEMS', 11.5, SLATE, True)
    for i, (k, v, c) in enumerate([('Parked bills', '3', INK), ('Due today', 'Rs 15,000', DANGER),
                                   ('Shift', 'Open · 08:00', OK), ('Supplier payable', 'Rs 64,500', INK),
                                   ('Customer credit', 'Rs 18,200', INK)]):
        t(d, (X0 + (cw3 + gap) * 2 + 18, y + 54 + i * 34), k, 11, SLATE_D)
        t(d, (L - 18, y + 53 + i * 34), v, 12.5, c, True, anchor='ra')
        if i < 4:
            line(d, [(X0 + (cw3 + gap) * 2 + 18, y + 76 + i * 34), (L - 18, y + 76 + i * 34)], '#F4F6F8', 1)

    # right column: what is owed to the shop, in a card of matching height
    rr(d, (X1 - money_w, y, X1, y + top_h), 11, WHITE, LINE)
    t(d, (X1 - money_w + 18, y + 16), 'CUSTOMER CREDIT', 11.5, SLATE, True)
    t(d, (X1 - money_w + 18, y + 40), 'Rs 18,200', 22, NAVY, True)
    line(d, [(X1 - money_w + 18, y + 78), (X1 - 18, y + 78)], '#EFF2F5', 1)
    for i, (k, v, c) in enumerate([('Walking in', 'Rs 11,400', INK), ('On old bills', 'Rs 6,800', INK),
                                   ('Over 30 days', 'Rs 2,150', DANGER), ('Recovered today', 'Rs 3,200', OK)]):
        t(d, (X1 - money_w + 18, y + 94 + i * 34), k, 10.5, SLATE_D)
        t(d, (X1 - 18, y + 93 + i * 34), v, 11.5, c, True, anchor='ra')
        if i < 3:
            line(d, [(X1 - money_w + 18, y + 116 + i * 34), (X1 - 18, y + 116 + i * 34)], '#F4F6F8', 1)
    t(d, (X1 - money_w + 18, y + top_h - 30), 'customer credit  →', 10.5, NAVY, True)
    y += top_h + 14

    footer_h = 64
    tail_h = BOTTOM - y - 14 - footer_h
    activity_card(d, X0, y, L, h=tail_h, rows=5)
    rr(d, (X1 - money_w, y, X1, y + tail_h), 11, WHITE, LINE)
    t(d, (X1 - money_w + 18, y + 16), 'MOST OWED', 11.5, SLATE, True)
    owed = [('Nabi Qasim  ·  64 days', 'Rs 21,400'), ('Sethi Traders  ·  41 days', 'Rs 18,900'),
            ('Mediplus  ·  35 days', 'Rs 14,200'), ('Ravi Surgicals  ·  12 days', 'Rs 10,000'),
            ('Al-Shifa  ·  9 days', 'Rs 6,600'), ('Hafeez Centre  ·  4 days', 'Rs 3,400')]
    for i, (k, v) in enumerate(owed):
        yy = y + 50 + i * 34
        t(d, (X1 - money_w + 18, yy), k, 10.5, SLATE_D)
        t(d, (X1 - 18, yy - 1), v, 11.5, INK, True, anchor='ra')
        if i < 3:
            line(d, [(X1 - money_w + 18, yy + 22), (X1 - 18, yy + 22)], '#F4F6F8', 1)
    t(d, (X1 - money_w + 18, y + tail_h - 34), 'all payables  →', 10.5, NAVY, True)
    y += tail_h + 14
    card_owner_guidelines(d, X0, y, X1, h=footer_h)
    caption(d, W, H, 'نرم سلیٹ بینڈ پر ٹیبیں اور چار بڑے اعداد؛ رقم کا کارڈ بینڈ پر تیرتا ہے۔ Stripe/QuickBooks جیسی نفیس کمپنی — نہ گولڈ، نہ رینبو۔',
            '08  STEEL BAND  ·  the refined corporate note')
    return im


# ------------------------------------------------------------------ 09  MINIMUM
def s09():
    """Almost nothing: four figures, two money lines, then one ruled breath to the floor."""
    im, d = canvas(W, H, WHITE)
    rail(d, 0, 0, H, w=66)
    topbar(d, W, extend='pinned')
    X0, X1 = 100, W - 40
    y = 132
    RULE = '#E1E6EB'

    t(d, (X0, y), 'TODAY', 10, MUTED, True)
    y += 38
    cw = (X1 - X0) / 4
    for i, (label, value, color) in enumerate([('Profit', 'Rs 19,200', OK), ('Bill', 'Rs 9,150', INK),
                                               ('Sale', 'Rs 12,480', INK), ('Expense', 'Rs 850', WARN)]):
        bx = X0 + i * cw
        t(d, (bx, y), label, 11.5, SLATE)
        t(d, (bx, y + 24), value, 34, color, True)
    y += 128
    line(d, [(X0, y), (X1, y)], RULE, 1)
    y += 52

    # money - one line each, no title, exactly as the owner corrected it
    t(d, (X0, y + 10), 'Supplier Payable', 12, SLATE)
    t(d, (X0 + 132, y), 'Rs 64,500', 28, NAVY, True)
    t(d, (X1, y + 10), 'Customer Credit', 12, SLATE, anchor='ra')
    t(d, (X1 - 124, y), 'Rs 18,200', 28, SLATE_D, True, anchor='ra')
    y += 92
    line(d, [(X0, y), (X1, y)], RULE, 1)
    y += 52

    half = (X1 - X0) / 2
    for i, per in enumerate(['THIS WEEK', 'THIS MONTH']):
        bx = X0 + i * half
        t(d, (bx, y), per, 9.5, MUTED, True)
        t(d, (bx, y + 26), 'Profit Rs 19,200   ·   Bill Rs 9,150', 14, SLATE_D)
        t(d, (bx, y + 54), 'Sale Rs 12,480   ·   Expense Rs 850', 14, SLATE_D)
    y += 116
    line(d, [(X0, y), (X1, y)], RULE, 1)
    y += 56

    three = (X1 - X0) / 3
    blocks = [('DRAWER', ['Total  Rs 42,680', 'Cash 28,400  ·  EP 4,500', 'JC 3,780  ·  Bank 6,000']),
              ('STOCK', ['Low product 9  ·  low stock 7', 'Minus 0  ·  expiry 0 / 0', 'Shift open']),
              ('OPEN', ['Parked 3  ·  due today Rs 15,000', 'Supplier payable Rs 64,500', 'Customer credit Rs 18,200'])]
    for i, (title, body) in enumerate(blocks):
        bx = X0 + i * three
        t(d, (bx, y), title, 9.5, MUTED, True)
        for j, ln in enumerate(body):
            t(d, (bx, y + 34 + j * 38), ln, 12, SLATE_D)
    y += 34 + 3 * 38 + 48
    line(d, [(X0, y), (X1, y)], RULE, 1)
    y += 34
    i_crown(d, X0, y - 1, 14)
    t(d, (X0 + 26, y - 3), 'Owner History', 12.5, SLATE_D, True)
    t(d, (X0 + 196, y - 3), 'Guidelines', 12.5, SLATE_D)
    t(d, (X1, y - 2), 'Area11 Pharmacy  ·  Rs only', 10, MUTED, anchor='ra')

    caption(d, W, H, 'سب سے کم: چار اعداد، دو رقم کی سطریں، پھر ہر چیز ایک ایک لکیر میں نیچے تک۔ سکون اور وقار — کچھ بھی اضافی نہیں، کہیں خالی جگہ نہیں۔',
            '09  MINIMUM  ·  almost nothing, and that is the point')
    return im


STYLES = [('01-clean-grid', s01), ('02-dark-head', s02), ('03-segmented', s03),
          ('04-ledger', s04), ('05-hero-pair', s05), ('06-inset-strip', s06),
          ('07-tile-mosaic', s07), ('08-steel-band', s08), ('09-minimum', s09)]

if __name__ == '__main__':
    import sys
    want = sys.argv[1:] or [n[:2] for n, _ in STYLES]
    only = set()
    for a in want:
        only.add(a[:2])
    for name, fn in STYLES:
        if name[:2] in only:
            p = save(fn(), 'mockup-' + name + '.png')
            print('wrote', os.path.basename(p))
