"""Writes docs/attack-special-effects.md: attacks flagged SPECIAL by data/extract_attack_effects.py, grouped by theme.
Run after extract_attack_effects.py:  python -I docs/make_special_list.py"""
import os, re, sqlite3, collections
ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
c = sqlite3.connect(os.path.join(ROOT, 'data', 'figures.db'))
rows = c.execute("""select a.attackId, f.id, f.name, f.level, a.name, a.attackType, a.literalText, e.detail
  from attackEffects e join attacks a using(attackId) join figures f on f.id=a.figureId
  where e.category='SPECIAL' order by f.level, f.name""").fetchall()
THEMES = [
    ('Lasts until the end of the battle / permanent changes', r'\bbattle\b|\bpermanent'),
    ('Victory points, scoring and the warband game', r'\bvictory\b|\bvp\b|\bscor|\bwarband\b|\bactivate'),
    ('Instant kill, death and HP thresholds', r'\bdeath\b|\bdisintegrat|\bcurrent hp\b|\bmax(?:imum)? hp\b|\bdestroy|\bsuffers? \d'),
    ('Movement rules: speed, spaces, shifting, ignoring rules', r'\bspeed\b|\bmove\b|\bmoves\b|\bspace\b|\boccup|\bshifts?\b|\bposition|\bfarther|\bcloser|\bwalls?\b'),
    ('Terrain and area effects', r'\bterrain\b|\bsquare\b|\barea\b|\bzone\b|\bcloud\b|\briver\b'),
    ('Rolls, random results and choices', r'\broll|\brandom|\bchoose|\bresult|\bdifferent\b|\bhighest\b|\bsee\b'),
    ('Follow-up and chained attacks', r'\bfollowup|\bagain\b|\binstead\b|\balready\b|\bsecond\b|\bextra\b'),
    ('Conditional bonuses and penalties', r'\bbelow\b|\bgreater\b|\blower\b|\bwhenever\b|\badditional\b|\bgains?\b|\bloses\b|\btreats?\b|\bgrants?\b'),
]
def theme(det, txt):
    s = (det + ' ' + txt).lower()
    for name, rx in THEMES:
        if re.search(rx, det.lower()) or re.search(rx, s):
            return name
    return 'Other (one-off wording)'
groups = collections.defaultdict(list)
for r in rows:
    groups[theme(r[7], r[6])].append(r)
out = ['# Attacks that could not be split into primitives', '',
       f'{len(rows)} of 5,048 attacks (3.7 %) keep 3 or more words of text that no primitive pattern explains.',
       'They are listed here by theme and are **not part of the primitive ranking** in [data-crunch.md](data-crunch.md).',
       'Source: `attackEffects` rows with `category = SPECIAL` (`detail` = the unexplained words). Level shown is the creature\'s level.', '']
order = [t[0] for t in THEMES] + ['Other (one-off wording)']
for name in order:
    g = groups.get(name, [])
    if not g: continue
    out += [f'## {name} ({len(g)})', '', '| Creature | Lvl | Attack | Type | Text | Unexplained words |', '|---|---|---|---|---|---|']
    for aid, fid, fname, lvl, aname, atype, txt, det in g:
        t = re.sub(r'\s+', ' ', txt).replace('|', '/')
        out.append(f'| {fname} (#{fid}) | {lvl} | {aname} | {atype} | {t[:230]}{"…" if len(t) > 230 else ""} | {det[:70]} |')
    out.append('')
open(os.path.join(ROOT, 'docs', 'attack-special-effects.md'), 'w', encoding='utf-8').write('\n'.join(out))
print({k: len(v) for k, v in groups.items()}, len(rows))
