#!/usr/bin/env python3
"""Falla si hay un catch vacío sin un comentario que diga por qué no importa. Sale con 1 si encuentra alguno."""
import glob, os, re, sys
os.chdir(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))

# Comentarios y textos, en una sola pasada: así un «//» dentro de un texto no cuenta como comentario.
PIEZAS = re.compile(r'//[^\n]*|/\*.*?\*/|"""[\s\S]*?"""|\$?@\$?"(?:""|[^"])*"|"(?:\\.|[^"\\\n])*"|\'(?:\\.|[^\'\\\n])+\'', re.S)
MARCA = '\x01'   # donde había un comentario
PARENTESIS = r'\((?:[^()]|\((?:[^()]|\((?:[^()]|\([^()]*\))*\))*\))*\)'
VACIO = re.compile(r'\bcatch\b\s*(?:\([^()]*\))?[\s\x01]*(?:when\s*' + PARENTESIS + r')?[\s\x01]*\{[\s\x01]*\}')

def limpiar(m):
    t = m.group(0)
    return (MARCA if t.startswith(('//', '/*')) else '_') + '\n' * t.count('\n')

mal = []
for f in sorted(glob.glob('src/SPECS/**/*.cs', recursive=True)):
    if '/obj/' in f or '/bin/' in f: continue
    s = PIEZAS.sub(limpiar, open(f, encoding='utf-8-sig').read())
    sueltos = []
    for m in VACIO.finditer(s):
        fin = s.find('\n', m.end())
        resto = s[m.end():len(s) if fin < 0 else fin]
        # vale el comentario dentro del bloque o al final de su línea
        if MARCA not in m.group(0) and not resto.strip(' \t\r}').startswith(MARCA):
            sueltos.append(s.count('\n', 0, m.start()) + 1)
    mal += [f'{f}:{n}' for n in sueltos]

for donde in mal: print(f'CATCH VACÍO SIN COMENTARIO {donde}')
print(f'{len(mal)} catch vacíos sin comentario'); sys.exit(1 if mal else 0)
