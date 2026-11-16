"""Regenerates docs/img/*.svg from data/figures.db (stdlib only). Run: python -I docs/make_charts.py"""
import sqlite3, statistics as st, random, os
random.seed(1)
ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
c = sqlite3.connect(os.path.join(ROOT, 'data', 'figures.db'))
# real creatures only: all stats > 5 (drops traps/portals/spell effects), levels with enough samples
rows = [r for r in c.execute(
    "select level,hp,armorClass,fortitude,reflex,will,championRating from figures "
    "where fortitude is not null and min(hp,armorClass,fortitude,reflex,will)>5 and level<=22")]
W, H, ML, MR, MT, MB = 760, 440, 56, 20, 40, 48
COL = dict(pt='#7a8ca5', med='#1f2937', a='#2563eb', b='#dc2626', g='#16a34a', band='#cbd5e1')

def chart(fn, title, ylab, ymax, pts, series, band=None, extra=None):
    X = lambda l: ML + (l - .5) / 22 * (W - ML - MR)
    Y = lambda v: H - MB - v / ymax * (H - MB - MT)
    o = [f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {W} {H}" font-family="Segoe UI,Arial,sans-serif" font-size="12">',
         f'<rect width="{W}" height="{H}" fill="#fff"/>',
         f'<text x="{ML}" y="22" font-size="15" font-weight="600" fill="#111">{title}</text>']
    step = 10 if ymax <= 60 else 25 if ymax <= 150 else 50
    for v in range(0, int(ymax) + 1, step):
        o.append(f'<line x1="{ML}" x2="{W-MR}" y1="{Y(v)}" y2="{Y(v)}" stroke="#e5e7eb"/><text x="{ML-6}" y="{Y(v)+4}" text-anchor="end" fill="#555">{v}</text>')
    for l in range(1, 23):
        o.append(f'<text x="{X(l)}" y="{H-MB+16}" text-anchor="middle" fill="#555">{l}</text>')
    o.append(f'<text x="{(ML+W-MR)/2}" y="{H-10}" text-anchor="middle" fill="#333">level</text>')
    o.append(f'<text transform="translate(14 {(MT+H-MB)/2}) rotate(-90)" text-anchor="middle" fill="#333">{ylab}</text>')
    if band:  # p10-p90 per level
        lo = [(l, st.quantiles(v, n=10)[0]) for l, v in band if len(v) >= 5]
        hi = [(l, st.quantiles(v, n=10)[-1]) for l, v in band if len(v) >= 5]
        poly = ' '.join(f'{X(l):.1f},{Y(v):.1f}' for l, v in lo + hi[::-1])
        o.append(f'<polygon points="{poly}" fill="{COL["band"]}" opacity=".45"/>')
    for l, v in pts:
        o.append(f'<circle cx="{X(l)+random.uniform(-6,6):.1f}" cy="{Y(v):.1f}" r="2" fill="{COL["pt"]}" opacity=".28"/>')
    ly = MT + 4
    for name, color, dash, f in series:
        d = ' '.join(f'{"M" if i==0 else "L"}{X(l):.1f},{Y(f(l)):.1f}' for i, l in enumerate(range(1, 23)) if f(l) is not None)
        o.append(f'<path d="{d}" fill="none" stroke="{color}" stroke-width="2.2" {"stroke-dasharray=%s" % chr(34)+dash+chr(34) if dash else ""}/>')
        o.append(f'<line x1="{ML+10}" x2="{ML+34}" y1="{ly}" y2="{ly}" stroke="{color}" stroke-width="2.2" {"stroke-dasharray=%s" % chr(34)+dash+chr(34) if dash else ""}/><text x="{ML+40}" y="{ly+4}" fill="#222">{name}</text>')
        ly += 16
    o.append(f'<text x="{W-MR}" y="{MT-8}" text-anchor="end" fill="#666">grey dots = figures, band = 10th-90th percentile</text></svg>')
    open(os.path.join(ROOT, 'docs', 'img', fn), 'w', encoding='utf-8').write('\n'.join(o))

byL = lambda f: [(l, [f(r) for r in rows if r[0] == l]) for l in range(1, 23)]
med = lambda f: (lambda d: (lambda l: st.median(d[l]) if d.get(l) else None))(dict(byL(f)))
savg = lambda r: (r[3] + r[4] + r[5]) / 3
chart('saves.svg', 'Saves (fortitude / reflex / will, averaged): median follows 12 + level', 'average of the 3 saves', 40,
      [(r[0], savg(r)) for r in rows], [('median per level', COL['med'], '', med(savg)), ('12 + level', COL['a'], '6 4', lambda l: 12 + l)], byL(savg))
chart('ac.svg', 'Armor class: about 13 + level (0.9 x level slope from base 14)', 'armorClass', 40,
      [(r[0], r[2]) for r in rows], [('median per level', COL['med'], '', med(lambda r: r[2])), ('13 + level', COL['a'], '6 4', lambda l: 13 + l),
      ('14 + 0.9 x level', COL['b'], '2 3', lambda l: 14 + .9 * l)], byL(lambda r: r[2]))
chart('hp.svg', 'Hit points: 15 + 5 x level up to level 16, then it breaks away', 'hp', 260,
      [(r[0], r[1]) for r in rows], [('median per level', COL['med'], '', med(lambda r: r[1])), ('15 + 5 x level', COL['a'], '6 4', lambda l: 15 + 5 * l),
      ('single line 5 + 6.5 x level', COL['b'], '2 3', lambda l: 5 + 6.5 * l),
      ('level 17+: 15 x level - 145', COL['g'], '6 4', lambda l: 15 * l - 145 if l >= 17 else None)], byL(lambda r: r[1]))
# champion vs not (median hp), levels with >=5 of each
def mh(ch): return lambda l: (lambda g: st.median(g) if len(g) >= 5 else None)([r[1] for r in rows if r[0] == l and bool(r[6]) == ch])
chart('hp-champion.svg', 'Champion rating does not make creatures beefier (median hp, levels with 5+ of each)', 'median hp', 260,
      [], [('no champion block', COL['a'], '', mh(False)), ('has champion block', COL['b'], '', mh(True))])

# ---- attacks ----
atk = c.execute("""select f.level,a.attackType,a.isBasic,a.bonus,a.versusDefense,a.damage,a.ongoingDamage
  from attacks a join figures f on f.id=a.figureId
  where f.fortitude is not null and min(f.hp,f.armorClass,f.fortitude,f.reflex,f.will)>5 and f.level<=22 and a.bonus>0""").fetchall()
ac = [r for r in atk if r[4] == 'AC' and r[1] in ('Melee', 'Ranged')]
nad = [r for r in atk if r[4] in ('Fortitude', 'Reflex', 'Will')]
mb = lambda g: (lambda d: (lambda l: st.median(d[l]) if len(d.get(l, [])) >= 5 else None))(
    {l: [r[3] for r in g if r[0] == l] for l in range(1, 23)})
chart('attack-bonus.svg', 'Attack bonus: level + 5 vs AC, level + 4 vs a save', 'attack bonus', 40,
      [(r[0], r[3]) for r in ac], [('median vs AC (melee+ranged)', COL['a'], '', mb(ac)), ('level + 5', COL['a'], '6 4', lambda l: l + 5),
      ('median vs Fort/Ref/Will', COL['b'], '', mb(nad)), ('level + 4', COL['b'], '6 4', lambda l: l + 4)], byL(lambda r: r[3]) if False else None)
bm = [r for r in atk if r[1] == 'Melee' and r[2] == 1 and r[5] > 0 and not r[6]]
step = lambda l: 10 if l <= 5 else 15 if l <= 10 else 20 if l <= 14 else 25 if l <= 19 else 30
chart('attack-damage.svg', 'Basic melee damage: steps of 5 every ~5 levels', 'damage', 60,
      [(r[0], r[5]) for r in bm], [('median per level', COL['med'], '', lambda l: st.median([r[5] for r in bm if r[0] == l]) if sum(1 for r in bm if r[0] == l) >= 5 else None),
      ('step rule 10/15/20/25/30', COL['a'], '6 4', step), ('line 5.5 + 1.2 x level', COL['b'], '2 3', lambda l: 5.5 + 1.17 * l)],
      [(l, [r[5] for r in bm if r[0] == l]) for l in range(1, 23)])
print('charts written', len(rows), 'figures')
