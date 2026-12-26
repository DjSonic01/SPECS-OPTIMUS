#!/usr/bin/env python3
"""Busca textos de las pantallas y de L.T/L.F que no tienen línea en strings.tsv. Sale con 1 si falta alguno."""
import glob, os, re, sys
os.chdir(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
# Iguales en los tres idiomas o solo para programadores.
IGUALES = {'IDIOMA · LANGUAGE', 'SPECS OPTIMUS', 'SPECS OPTIMUS · FPS', 'SPECS OPTIMUS · Widget', 'SKINS', 'WIDGET', 'Widgets', 'ADMIN', 'API: ', 'CPU', 'RAM', 'Normal',
           ' FPS', 'min', '5 min', '15 min', '30 min', 'github.com/', 'winget install namazso.PawnIO -e', 'Quedan {0} libres'}
claves = {l.split('\t')[0].replace('\\n', '\n') for l in open('src/SPECS/Assets/Lang/strings.tsv', encoding='utf-8') if l.strip() and not l.startswith('#')}
faltan = {}
def mirar(texto, archivo):
    if texto not in claves and texto not in IGUALES and re.search('[^\\W\\d_]{3}', re.sub(r'\{[^}]*\}', '', texto)):
        faltan.setdefault(texto, set()).add(os.path.basename(archivo))
for f in glob.glob('src/SPECS/**/*.*', recursive=True):
    if '/obj/' in f or '/bin/' in f or not f.endswith(('.cs', '.xaml')): continue
    s = open(f, encoding='utf-8-sig').read()
    if f.endswith('.cs'):
        for m in re.finditer(r'\bL\.[TF]\(\s*"((?:[^"\\]|\\.)*)"', s):
            mirar(re.sub(r'\\u([0-9A-Fa-f]{4})', lambda x: chr(int(x[1], 16)), m[1]).replace('\\n', '\n').replace('\\"', '"').replace('\\\\', '\\'), f)
    else:
        for m in re.finditer(r'\b(?:Text|Content|Header|ToolTip|Caption|Title|AutomationProperties\.(?:Name|HelpText))="([^"{&][^"]*)"', s):
            mirar(m[1].replace('&#x0a;', '\n').replace('&amp;', '&').replace('&quot;', '"'), f)
for t, fs in sorted(faltan.items()): print(f'FALTA {t!r} en {", ".join(sorted(fs))}')
print(f'{len(faltan)} textos sin traducir'); sys.exit(1 if faltan else 0)
