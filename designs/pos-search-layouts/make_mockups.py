#!/usr/bin/env python3
"""Hand-drawn flat wireframes of the POS screen - 3 layout options x 3 states.
Not the app; a visual decision aid for the owner. English labels match the app UI."""
from PIL import Image, ImageDraw, ImageFont
import os

W, H = 1600, 1000
BOLD = '/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf'
REG = '/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf'

def F(sz, bold=False):
    return ImageFont.truetype(BOLD if bold else REG, sz)

# Palette (Poppy light theme tokens)
BRAND, SOFT = '#8A3324', '#F6EFEC'
BG, CARD = '#F4F1EE', '#FFFFFF'
LINE, TEXT, MUTED = '#E0DAD5', '#241F1D', '#6E6560'
RAIL, RAIL_ON = '#211C1B', '#8A3324'
OK, WARN = '#047857', '#B45309'
AMBER_BG = '#FBF3E4'

def canvas():
    im = Image.new('RGB', (W, H), BG)
    return im, ImageDraw.Draw(im)

def rrect(d, box, r, fill=None, outline=None, width=1):
    d.rounded_rectangle(box, radius=r, fill=fill, outline=outline, width=width)

def txt(d, xy, s, font, fill=TEXT, anchor='la'):
    d.text(xy, s, font=font, fill=fill, anchor=anchor)

def chrome(d, title='Area11 — Counter'):
    # OS title bar
    d.rectangle([0, 0, W, 36], fill='#FFFFFF')
    d.line([0, 36, W, 36], fill=LINE, width=1)
    d.ellipse([14, 10, 26, 26], fill=BRAND)
    txt(d, (34, 18), title, F(13, True), anchor='lm')
    for i, sym in enumerate(['–', '□', '×']):
        txt(d, (W - 96 + i * 32, 18), sym, F(15), fill=MUTED, anchor='mm')
    # Left dark rail
    d.rectangle([0, 36, 64, H], fill=RAIL)
    items = [('Counter', 'POS'), ('Items', 'IT'), ('Buy', 'BUY'), ('Khata', 'KH'), ('Reports', 'REP'), ('Settings', 'SET')]
    y = 58
    for label, code in items:
        active = code == 'POS'
        if active:
            rrect(d, [6, y - 26, 58, y + 20], 10, fill=RAIL_ON)
        txt(d, (32, y - 6), code, F(11, True), fill='#FFFFFF' if active else '#B9AFAa'.upper(), anchor='mm')
        txt(d, (32, y + 8), label, F(8), fill='#FFFFFF' if active else '#8D837F', anchor='mm')
        y += 88

def search_bar(d, x0, y0, x1, query='', unit='Tablet', qty='1', hint=None):
    rrect(d, [x0, y0, x1, y0 + 66], 10, fill=CARD, outline=LINE)
    rrect(d, [x0 + 10, y0 + 10, x1 - 236, y0 + 46], 8, fill='#FBFAF9', outline=LINE)
    txt(d, (x0 + 22, y0 + 24), query if query else 'Search or scan medicine…', F(15),
        fill=TEXT if query else '#A79C96', anchor='lm')
    if query:
        txt(d, (x1 - 246 - 12, y0 + 28), '×', F(16, True), fill=MUTED, anchor='mm')
    # Unit picker
    rrect(d, [x1 - 222, y0 + 10, x1 - 128, y0 + 46], 8, fill='#FFFFFF', outline=LINE)
    txt(d, (x1 - 175, y0 + 22), unit, F(12), anchor='mm')
    txt(d, (x1 - 175, y0 + 36), 'Unit ▾', F(8), fill=MUTED, anchor='mm')
    # Qty
    rrect(d, [x1 - 118, y0 + 10, x1 - 44, y0 + 46], 8, fill='#FFFFFF', outline=LINE)
    txt(d, (x1 - 81, y0 + 28), qty, F(13, True), anchor='mm')
    # Add button
    rrect(d, [x1 + 10, y0 + 10, x1 + 128, y0 + 46], 8, fill=BRAND)
    txt(d, (x1 + 69, y0 + 28), 'Add to cart', F(13, True), fill='#FFFFFF', anchor='mm')
    if hint:
        txt(d, (x0 + 12, y0 + 60), hint, F(10), fill=MUTED, anchor='la')  # unused spacing guard

CART_ROWS = [
    ('Laxen-D 10/500mg Strip 10', 'Strip', '20', '14.50', 'normal · 12% bill', 'Rs 290.00', '−Rs 34.80', 'Rs 255.20'),
    ('Augmentin 625mg Tablet', 'Tab', '2 (×10)', '85.00', 'manual rate', 'Rs 170.00', 'Rs 0.00', 'Rs 170.00'),
    ('ORS Sachet (Orange)', 'Sachet', '50', '10.00', 'normal · 12% bill', 'Rs 500.00', '−Rs 60.00', 'Rs 440.00'),
    ('CeraVe Moisturising Cream 340g', 'Tub', '1', '2,450.00', 'discount 12% retail', 'Rs 2,450.00', '−Rs 294.00', 'Rs 2,156.00'),
    ('Brufen 400mg Strip 30', 'Strip', '10', '65.00', 'manual rate', 'Rs 650.00', 'Rs 0.00', 'Rs 650.00'),
]

def cart_table(d, x0, y0, x1, y1, rows, highlight_last=False):
    rrect(d, [x0, y0, x1, y1], 10, fill=CARD, outline=LINE)
    txt(d, (x0 + 14, y0 + 22), 'Cart', F(14, True), anchor='lm')
    txt(d, (x1 - 14, y0 + 22), 'Remove      Clear', F(11), fill=MUTED, anchor='rm')
    h_y = y0 + 44
    cols = [('Item', 0.30, 'l'), ('Unit', 0.075, 'l'), ('Qty', 0.095, 'c'), ('Rate Rs', 0.085, 'r'),
            ('Pricing', 0.155, 'l'), ('Original', 0.095, 'r'), ('Discount', 0.095, 'r'), ('Final Rs', 0.10, 'r')]
    tw = x1 - x0 - 28
    xs = []
    cx = x0 + 14
    for name, frac, align in cols:
        w = tw * frac
        xs.append((cx, w, align))
        txt(d, (cx + (w - 6 if align == 'r' else (w / 2 if align == 'c' else 2)), h_y), name, F(10, True), fill=MUTED,
            anchor='rm' if align == 'r' else ('mm' if align == 'c' else 'lm'))
        cx += w
    d.line([x0 + 14, h_y + 16, x1 - 14, h_y + 16], fill=LINE, width=1)
    row_h = 44
    ry = h_y + 18
    if not rows:
        txt(d, ((x0 + x1) / 2, y1 - 60), 'The cart is empty. Scan or search a medicine to add it.', F(13), fill='#A79C96', anchor='mm')
        return
    for i, row in enumerate(rows):
        ryi = ry + i * row_h
        if i % 2 == 1:
            d.rectangle([x0 + 8, ryi, x1 - 8, ryi + row_h], fill='#FBFAF9')
        if highlight_last and i == len(rows) - 1:
            d.rectangle([x0 + 8, ryi, x1 - 8, ryi + row_h], outline=BRAND, width=2)
        for (cx, w, align), cell in zip(xs, row):
            if align == 'r':
                txt(d, (cx + w - 6, ryi + row_h / 2), cell, F(11), anchor='rm',
                    fill=(OK if cell.startswith('−') else TEXT) if cell else TEXT)
            elif align == 'c':
                txt(d, (cx + w / 2, ryi + row_h / 2), cell, F(11, True), anchor='mm')
            else:
                txt(d, (cx + 2, ryi + row_h / 2), cell, F(10 if len(cell) > 26 else 11, cell == row[0]), anchor='lm')

def checkout_footer(d, total='Rs 3,671.20', subtotal='Rs 4,060.00', discount='−Rs 388.80'):
    y0, y1 = H - 158, H - 12
    rrect(d, [74, y0, W - 10, y1], 10, fill=CARD, outline=LINE)
    x = 92
    txt(d, (x, y0 + 20), 'Customer', F(8, True), fill=MUTED)
    rrect(d, [x, y0 + 30, x + 300, y0 + 62], 7, outline=LINE, fill='#FBFAF9')
    txt(d, (x + 10, y0 + 46), 'Walk-in customer', F(12), anchor='lm')
    x += 320
    txt(d, (x, y0 + 20), 'Payment', F(8, True), fill=MUTED)
    rrect(d, [x, y0 + 30, x + 150, y0 + 62], 7, outline=LINE, fill='#FBFAF9')
    txt(d, (x + 10, y0 + 46), 'Cash ▾', F(12), anchor='lm')
    x += 170
    txt(d, (x, y0 + 20), 'Bill disc (profit) %', F(8, True), fill=MUTED)
    rrect(d, [x, y0 + 30, x + 120, y0 + 62], 7, outline=LINE, fill='#FBFAF9')
    txt(d, (x + 10, y0 + 46), '12', F(12), anchor='lm')
    x += 140
    txt(d, (x, y0 + 20), 'Subtotal', F(8, True), fill=MUTED)
    txt(d, (x, y0 + 46), subtotal, F(13), anchor='lm')
    x += 165
    txt(d, (x, y0 + 20), 'Discount', F(8, True), fill=MUTED)
    txt(d, (x, y0 + 46), discount, F(13), fill=OK, anchor='lm')
    # money row
    y2 = y0 + 76
    txt(d, (92, y2 + 2), 'TOTAL', F(9, True), fill=MUTED)
    txt(d, (92, y2 + 26), total, F(26, True), fill=BRAND, anchor='lm')
    txt(d, (420, y2 + 2), 'Cash received', F(9, True), fill=MUTED)
    rrect(d, [420, y2 + 12, 620, y2 + 46], 7, outline=LINE, fill='#FFFFFF')
    txt(d, (430, y2 + 29), '4,000', F(14, True), anchor='lm')
    txt(d, (660, y2 + 2), 'Give back', F(9, True), fill=MUTED)
    txt(d, (660, y2 + 29), 'Rs 328.80', F(20, True), fill=BRAND, anchor='lm')
    rrect(d, [W - 320, y2 + 4, W - 22, y2 + 52], 9, fill=BRAND)
    txt(d, ((W - 320 + W - 22) / 2, y2 + 28), 'Complete sale  (F4)', F(14, True), fill='#FFFFFF', anchor='mm')
    # actions row
    y3 = y0 + 122
    for a in ['Park cart', 'Save draft', 'Open drafts', 'Parked carts', 'Reprint', 'More / split', 'Refresh']:
        w = 20 + int(len(a) * 7.5)
        rrect(d, [x if False else 92, y3, 92, y3 + 26], 0, outline=None)  # placeholder (never drawn)
        break
    ax = 92
    for a in ['Park cart', 'Save draft', 'Open drafts', 'Parked carts', 'Reprint', 'More / split', 'Refresh']:
        w = 26 + int(len(a) * 7.6)
        rrect(d, [ax, y3, ax + w, y3 + 26], 7, fill=SOFT, outline=LINE)
        txt(d, (ax + w / 2, y3 + 13), a, F(10), fill=BRAND, anchor='mm')
        ax += w + 10
    txt(d, (ax + 6, y3 + 13), '☐ Print automatically', F(10), fill=MUTED, anchor='lm')

def stock_chip(d, x, y, label, color):
    w = 8 + int(len(label) * 6.6)
    rrect(d, [x, y, x + w, y + 18], 9, fill='#EAF5EF' if color == OK else '#FBF3E4', outline=color)
    txt(d, (x + w / 2, y + 9), label, F(10, True), fill=color, anchor='mm')
    return w

def photo(d, x, y, size, label='Rx'):
    rrect(d, [x, y, x + size, y + size], 8, fill=SOFT, outline=LINE)
    txt(d, (x + size / 2, y + size / 2 - 6), label, F(int(size * 0.32), True), fill=BRAND, anchor='mm')
    txt(d, (x + size / 2, y + size / 2 + size * 0.22), 'photo', F(8), fill=MUTED, anchor='mm')

PRODUCTS = [
    ('Laxen-D 10/500mg', 'Strip of 10', 'In stock: 140 (14 strips)', 'Rs 145.00 / strip', 'Paracetamol + Diclofenac', 'Rack B-12', OK),
    ('Laxen 500mg Tablet', 'Strip of 10', 'In stock: 96 (9 strips)', 'Rs 120.00 / strip', 'Diclofenac', 'Rack B-11', OK),
    ('Laxitone 200ml Syrup', 'Bottle 200ml', 'In stock: 34 bottles', 'Rs 210.00 / bottle', 'Liver tonic', 'Rack C-03', OK),
    ('Laxmi-D 5mg + 500mg', 'Strip of 15', 'Low: 28 (1 strip)', 'Rs 160.00 / strip', 'Cetirizine + Paracetamol', 'Rack B-13', WARN),
    ('Para-Laxen 650mg', 'Strip of 20', 'In stock: 400 (20 strips)', 'Rs 98.00 / strip', 'Paracetamol', 'Rack B-02', OK),
]

def save(im, name):
    out = f'/home/user/AREA11a/designs/pos-search-layouts/{name}.png'
    im.save(out)
    print('wrote', out)

# ---------------- Option 1 — current default: side search (reserved pane) ----------------
def opt1_state1():
    im, d = canvas(); chrome(d)
    search_bar(d, 84, 48, W - 150, '', 'Strip', '1')
    wy0 = 128
    # left pane
    px1 = 84 + 380
    rrect(d, [84, wy0, px1, H - 172], 10, fill=CARD, outline=LINE)
    txt(d, (98, wy0 + 22), 'Search matches', F(13, True), anchor='lm')
    txt(d, ((84 + px1) / 2, wy0 + 120), 'Type or edit the search above to\nshow matches here.\n\nPick the correct strength / pack,\nthen Add to cart.', F(12), fill='#A79C96', anchor='mm')
    # cart (empty)
    cart_table(d, px1 + 8, wy0, W - 10, H - 172, [])
    checkout_footer(d, total='Rs 0.00', subtotal='Rs 0.00', discount='Rs 0.00')
    save(im, 'option1-state1-blank')

def opt1_state2():
    im, d = canvas(); chrome(d)
    search_bar(d, 84, 48, W - 150, 'laxen', 'Strip', '1')
    wy0 = 128
    px1 = 84 + 380
    rrect(d, [84, wy0, px1, H - 172], 10, fill=CARD, outline=LINE)
    txt(d, (98, wy0 + 22), 'Search matches', F(13, True), anchor='lm')
    txt(d, (px1 - 14, wy0 + 22), 'Hide (Esc)', F(11, True), fill=BRAND, anchor='rm')
    txt(d, (98, wy0 + 42), 'Suggestions only — check before adding.', F(9, True), fill=WARN)
    cy = wy0 + 62
    for name, pack, stock, rate, salt, rack, state in PRODUCTS[:4]:
        rrect(d, [94, cy, px1 - 10, cy + 108], 9, fill='#FBFAF9', outline=LINE)
        photo(d, 104, cy + 10, 54)
        txt(d, (168, cy + 16), name, F(12, True))
        txt(d, (168, cy + 36), f'{pack}   ·   {rack}', F(10), fill=MUTED)
        stock_chip(d, 168, cy + 46, stock, state)
        txt(d, (168, cy + 76), rate, F(13, True), fill=BRAND)
        txt(d, (104, cy + 88), salt, F(9), fill=MUTED)
        cy += 118
    cart_table(d, px1 + 8, wy0, W - 10, H - 172, [])
    checkout_footer(d, total='Rs 0.00', subtotal='Rs 0.00', discount='Rs 0.00')
    save(im, 'option1-state2-search')

def opt1_state3():
    im, d = canvas(); chrome(d)
    search_bar(d, 84, 48, W - 150, '', 'Strip', '1')  # search cleared after Add
    wy0 = 128
    px1 = 84 + 380
    rrect(d, [84, wy0, px1, H - 172], 10, fill=CARD, outline=LINE)
    txt(d, (98, wy0 + 22), 'Search matches', F(13, True), anchor='lm')
    txt(d, ((84 + px1) / 2, wy0 + 120), 'Added ✓\n\nType or edit the search above to\nshow matches here.', F(12), fill=OK, anchor='mm')
    cart_table(d, px1 + 8, wy0, W - 10, H - 172, CART_ROWS, highlight_last=True)
    checkout_footer(d)
    save(im, 'option1-state3-cart')

# ---------------- Option 2 — full cart + top search dropdown (half-screen) ----------------
def opt2_state1():
    im, d = canvas(); chrome(d)
    search_bar(d, 84, 48, W - 138, '', 'Strip', '1')
    wy0 = 128
    cart_table(d, 84, wy0, W - 10, H - 172, [])
    checkout_footer(d, total='Rs 0.00', subtotal='Rs 0.00', discount='Rs 0.00')
    save(im, 'option2-state1-blank')

def opt2_state2():
    im, d = canvas(); chrome(d)
    search_bar(d, 84, 48, W - 138, 'laxen', 'Strip', '1')
    # dropdown overlay covering half the screen under the search bar
    oy0 = 122
    oh = 500
    rrect(d, [84, oy0, W - 10, oy0 + oh], 12, fill=CARD, outline=BRAND, width=2)
    txt(d, (100, oy0 + 22), '5 matches for "laxen"', F(13, True), anchor='lm')
    txt(d, (W - 24, oy0 + 22), 'Suggestions only — check before adding.   Esc to close', F(10, True), fill=WARN, anchor='rm')
    # table header
    hy = oy0 + 44
    cols = [('Photo', 84, 96, 'l'), ('Product', 190, 330, 'l'), ('Strength / Pack', 530, 190, 'l'),
            ('Formula / generic', 730, 250, 'l'), ('Stock (qty)', 990, 150, 'r'), ('Rate Rs', 1150, 110, 'r'),
            ('Rack', 1270, 90, 'l'), ('', 1370, 150, 'l')]
    for name, cx, w, align in cols:
        txt(d, (cx + (w if align == 'r' else 0), hy), name, F(10, True), fill=MUTED,
            anchor='rm' if align == 'r' else 'lm')
    d.line([100, hy + 16, W - 26, hy + 16], fill=LINE, width=1)
    ry = hy + 24
    row_h = 80
    for name, pack, stock, rate, salt, rack, state in PRODUCTS:
        if name.startswith('Para') or name.startswith('Laxitone'):
            pass
        photo(d, 92, ry + 4, 66)
        txt(d, (190, ry + 12), name, F(13, True))
        txt(d, (190, ry + 34), salt, F(10), fill=MUTED)
        txt(d, (530, ry + 12), f'{pack}', F(11))
        stock_chip(d, 530, ry + 32, stock, state)
        txt(d, (990 + 140, ry + 14), stock.split(':')[1].strip() if ':' in stock else '', F(12, True), anchor='rm', fill=state)
        txt(d, (990 + 140, ry + 36), 'in short' if state == WARN else 'available', F(9), fill=state, anchor='rm')
        txt(d, (1150 + 102, ry + 14), rate.split('/')[0].replace('Rs', '').strip(), F(13, True), fill=BRAND, anchor='rm')
        txt(d, (1150 + 102, ry + 36), 'per ' + rate.split('/')[1].strip(), F(9), fill=MUTED, anchor='rm')
        txt(d, (1270, ry + 14), rack, F(11))
        rrect(d, [1370, ry + 12, 1370 + 150, ry + 48], 8, fill=BRAND)
        txt(d, (1370 + 75, ry + 30), 'Add ⏎', F(12, True), fill='#FFFFFF', anchor='mm')
        ry += row_h + 2
    # bottom half: cart still visible with last added rows
    cart_table(d, 84, oy0 + oh + 8, W - 10, H - 172, CART_ROWS[:2])
    checkout_footer(d, total='Rs 1,165.00', subtotal='Rs 460.00', discount='−Rs 34.80')
    save(im, 'option2-state2-search')

def opt2_state3():
    im, d = canvas(); chrome(d)
    search_bar(d, 84, 48, W - 138, '', 'Strip', '1')
    wy0 = 128
    cart_table(d, 84, wy0, W - 10, H - 172, CART_ROWS)
    checkout_footer(d)
    save(im, 'option2-state3-cart')

# ---------------- Option 3 — full cart + top search full-screen grid ----------------
def opt3_state1():
    im, d = canvas(); chrome(d)
    search_bar(d, 84, 48, W - 138, '', 'Strip', '1')
    wy0 = 128
    cart_table(d, 84, wy0, W - 10, H - 172, [])
    checkout_footer(d, total='Rs 0.00', subtotal='Rs 0.00', discount='Rs 0.00')
    save(im, 'option3-state1-blank')

def opt3_state2():
    im, d = canvas(); chrome(d)
    search_bar(d, 84, 48, W - 138, 'laxen', 'Strip', '1')
    oy0 = 122
    # full-screen results: cart fully hidden behind the results surface
    rrect(d, [84, oy0, W - 10, H - 172], 12, fill=CARD, outline=BRAND, width=2)
    txt(d, (104, oy0 + 24), '8 results for "laxen"', F(15, True), anchor='lm')
    txt(d, (W - 24, oy0 + 24), 'Suggestions only — Enter adds highlighted ·  ↑↓←→ move ·  Esc closes', F(11, True), fill=WARN, anchor='rm')
    d.line([100, oy0 + 42, W - 26, oy0 + 42], fill=LINE, width=1)
    # 4 columns x 2 rows of big cards (plus a slim list below for the rest)
    gx, gy = 104, oy0 + 58
    cw, ch, gap = 330, 268, 14
    shown = PRODUCTS + [('Laxen-D 20/500 DS', 'Strip of 10', 'In stock: 150 (15 strips)', 'Rs 175.00 / strip', 'Diclofenac double strength', 'Rack B-14', OK),
                        ('Laxen Gel 30g', 'Tube 30g', 'In stock: 62 tubes', 'Rs 240.00 / tube', 'Diclofenac topical gel', 'Rack D-08', OK),
                        ('Laxen-D Quicklet', 'Strip of 10', 'Low: 18 (1 strip)', 'Rs 155.00 / strip', 'Mouth-dissolving', 'Rack B-15', WARN),
                        ('Laxmi-D 5mg+500mg Forte', 'Strip of 10', 'In stock: 210 (21 strips)', 'Rs 150.00 / strip', 'Cetirizine + Paracetamol', 'Rack B-13', OK)]
    for i, (name, pack, stock, rate, salt, rack, state) in enumerate(shown[:8]):
        col, row = i % 4, i // 4
        x, y = gx + col * (cw + gap), gy + row * (ch + gap)
        rrect(d, [x, y, x + cw, y + ch], 12, fill='#FBFAF9', outline=LINE)
        photo(d, x + 16, y + 16, 96)
        txt(d, (x + 16 + 108, y + 22), name, F(12, True))
        txt(d, (x + 16 + 108, y + 42), pack, F(10), fill=MUTED)
        stock_chip(d, x + 16 + 108, y + 52, stock, state)
        txt(d, (x + 16 + 108, y + 78), rate, F(15, True), fill=BRAND)
        txt(d, (x + 16 + 108, y + 102), salt, F(9), fill=MUTED)
        d.line([x + 14, y + 128, x + cw - 14, y + 128], fill=LINE, width=1)
        txt(d, (x + 16, y + 140), 'Formula / use', F(8, True), fill=MUTED)
        txt(d, (x + 16, y + 156), salt.split(' + ')[0] + (' · anti-inflammatory' if 'Diclo' in salt else ' · fever/pain'), F(10))
        txt(d, (x + 16, y + 178), rack, F(10), fill=MUTED)
        rrect(d, [x + 16, y + ch - 46, x + cw - 16, y + ch - 12], 9, fill=BRAND)
        txt(d, (x + cw / 2, y + ch - 29), 'Add to cart', F(13, True), fill='#FFFFFF', anchor='mm')
    checkout_footer(d, total='Rs 1,165.00', subtotal='Rs 460.00', discount='−Rs 34.80')
    save(im, 'option3-state2-search')

def opt3_state3():
    im, d = canvas(); chrome(d)
    search_bar(d, 84, 48, W - 138, '', 'Strip', '1')
    wy0 = 128
    cart_table(d, 84, wy0, W - 10, H - 172, CART_ROWS)
    checkout_footer(d)
    save(im, 'option3-state3-cart')

opt1_state1(); opt1_state2(); opt1_state3()
opt2_state1(); opt2_state2(); opt2_state3()
opt3_state1(); opt3_state2(); opt3_state3()
