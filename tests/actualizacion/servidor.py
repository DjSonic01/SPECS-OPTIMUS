#!/usr/bin/env python3
"""Imita /repos/DjSonic01/SPECS-OPTIMUS/releases/latest y la descarga, para probar una compilación con -p:Pruebas=true:
    python3 tests/actualizacion/servidor.py --puerto 8765 --modo nueva
    SPECS_ACTUALIZAR_API=http://127.0.0.1:8765  SPECS_ACTUALIZAR_PRUEBA=1  SPECS_ENERGIA_PRUEBA=1
    (SPECS_ACTUALIZAR_SINADMIN=1 prueba el modo automático como si no hubiera permisos de administrador)
Modos: nueva, igual, 404, 403, huella (no coincide), lenta (descarga de a poco, para cancelar), sinresumen (sin digest).
Sin --archivo, el «instalador» que sirve son bytes sin contenido: no es un programa."""
import argparse, hashlib, json, time
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer

a = argparse.ArgumentParser()
a.add_argument('--puerto', type=int, default=8765)
a.add_argument('--modo', default='nueva', choices=['nueva', 'igual', '404', '403', 'huella', 'lenta', 'sinresumen'])
a.add_argument('--version', default='9.9.0')
a.add_argument('--archivo', help='servir este archivo como instalador (para probar el lanzamiento real)')
o = a.parse_args()

REPO = 'DjSonic01/SPECS-OPTIMUS'
NAME = f'SPECS-OPTIMUS-{o.version}-Instalador.exe'
DATA = open(o.archivo, 'rb').read() if o.archivo else bytes(range(256)) * 16384  # 4 MB
NOTES = """## Español
### Lo nuevo
- **Actualización** desde el programa, con [un enlace](http://example.invalid) que no se puede tocar.
- Segunda novedad de prueba, bastante larga para comprobar que el texto baja de renglón sin salirse del cuadro.

## English
### What's new
- **Updates** from inside the program, with [a link](http://example.invalid) that can't be clicked.
- Second test note, long enough to check that the text wraps inside the box.

## Português
### Novidades
- **Atualização** pelo programa, com [um link](http://example.invalid) que não dá para clicar.
- Segunda novidade de teste, longa o bastante para conferir a quebra de linha.
"""


class H(BaseHTTPRequestHandler):
    def do_GET(self):
        base = f'http://127.0.0.1:{o.puerto}/{REPO}/releases/download/v{o.version}/'
        if self.path == f'/repos/{REPO}/releases/latest':
            if o.modo in ('404', '403'):
                return self.send_error(int(o.modo))
            version = '1.0.0' if o.modo == 'igual' else o.version
            asset = {'name': NAME, 'size': len(DATA), 'browser_download_url': base + NAME}
            if o.modo != 'sinresumen':
                asset['digest'] = 'sha256:' + ('0' * 64 if o.modo == 'huella' else hashlib.sha256(DATA).hexdigest())
            body = json.dumps({'tag_name': 'v' + version, 'name': 'SPECS OPTIMUS ' + version, 'draft': False, 'prerelease': False,
                               'html_url': f'https://github.com/{REPO}/releases/tag/v{version}', 'body': NOTES, 'assets': [asset]}).encode()
            return self.reply(body, 'application/json')
        if self.path.endswith(NAME):
            return self.reply(DATA, 'application/octet-stream', slow=o.modo == 'lenta')
        self.send_error(404)

    def reply(self, body, kind, slow=False):
        self.send_response(200)
        self.send_header('Content-Type', kind)
        self.send_header('Content-Length', str(len(body)))
        self.end_headers()
        try:
            for i in range(0, len(body), 65536):
                self.wfile.write(body[i:i + 65536])
                if slow:
                    time.sleep(0.5)
        except OSError:
            pass  # el programa canceló


ThreadingHTTPServer(('127.0.0.1', o.puerto), H).serve_forever()
