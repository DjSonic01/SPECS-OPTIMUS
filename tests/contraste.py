#!/usr/bin/env python3
"""Contraste WCAG de los temas. Falla si el texto del botón (OnAccent) no llega a 3,5:1 con algún acento (blanco mientras llegue a eso; si no, negro);
lista Texto y TextoTenue sobre Tarjeta y Panel que no llegan a 4,5 (o a 3).  python3 tests/contraste.py"""
import re, pathlib, sys
src = (pathlib.Path(__file__).parents[1] / 'src/SPECS/Services/ThemeService.cs').read_text(encoding='utf-8-sig')
NEW = {'buenosaires', 'glaciar', 'campeones', 'veloz16', 'aventura8',
       'complejo', 'laboratorio', 'tinta', 'libre',
       'comic', 'steampunk', 'comicclasico', 'comicmoderno', 'equipoverde', 'equiporojo', 'biblioteca', 'rpg', 'zombis', 'mansion'}

def rgba(h):
    h = h.lstrip('#'); a = int(h[:2], 16) / 255 if len(h) == 8 else 1.0
    return [int(h[-6:][i:i+2], 16) for i in (0, 2, 4)], a
def over(top, under):
    c, a = rgba(top); return [a * x + (1 - a) * y for x, y in zip(c, under)]
def lum(c):
    l = [v / 255 / 12.92 if v <= 10 else ((v / 255 + .055) / 1.055) ** 2.4 for v in c]
    return .2126 * l[0] + .7152 * l[1] + .0722 * l[2]
def ratio(a, b):
    x, y = sorted((lum(a), lum(b)), reverse=True); return (x + .05) / (y + .05)

themes = []
for block in src.split('public static readonly AccentOption')[0].split('new("')[1:]:
    strs = re.findall(r'"([^"]*)"', '"' + block)
    cols = [s for s in strs[2:] if s.startswith('#')]
    bg, panel, card, _, text, dim = cols[:6]
    grad = re.search(r'"#\w+",\s*("#\w+"|null)(?:,\s*[\d.]+)?\s*(?:\)|,\s*\n?\s*"(?:Segoe|Consolas|Bahnschrift|Tahoma|Microsoft|Cascadia))', block)
    deco = next((s for s in strs if s in NEW), '')
    themes.append(dict(name=strs[0], bg=bg, bg2=grad.group(1).strip('"') if grad and grad.group(1) != 'null' else bg,
                       panel=panel, card=card, text=text, dim=dim, deco=deco, fixed=cols[-1] if '", true, "#' in block else None))
accents = re.findall(r'new\("\w+",\s+"(#\w{6})"', src.split('AccentOption[] Accents')[1].split('};')[0])

fails = 0
def on(a):
    w = ratio(rgba(a)[0], [255]*3); return w if w >= 3.5 else ratio(rgba(a)[0], [0]*3)
worst_on = min((on(a), a) for a in accents + [t['fixed'] for t in themes if t['fixed']])
print(f'{len(themes)} temas y skins, {len(accents)} acentos. Texto del botón, peor caso: {worst_on[0]:.2f}:1 ({worst_on[1]})')
if worst_on[0] < 3.5: fails += 1
for t in themes:
    # Debajo de la tarjeta: el fondo del tema; en las skins con escena, además lo más claro y lo más oscuro del dibujo.
    under = [rgba(t['bg'])[0], rgba(t['bg2'])[0]] + ([[0]*3, [255]*3] if t['deco'] else [])
    for key, label, need in (('text', 'Texto', 4.5), ('dim', 'TextoTenue', 4.5)):
        for surface, sl in (('card', 'Tarjeta'), ('panel', 'Panel')):
            r = min(ratio(rgba(t[key])[0], over(t[surface], u)) for u in under)
            if r < need:
                print(f"{'NUEVA' if t['deco'] else 'vieja'}  {t['name']}: {label} sobre {sl} {r:.2f}:1" + ('  (ni 3:1)' if r < 3 else ''))
                if t['deco']: fails += 1
print('OK' if not fails else f'{fails} FALLAS'); sys.exit(1 if fails else 0)
