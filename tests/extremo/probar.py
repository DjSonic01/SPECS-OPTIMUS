#!/usr/bin/env python3
"""Ciclo completo del apagado programado en el programa real sobre Wine.
   probar.py --pub <publicado> --prefix <prefijo wine descartable> --display 94 [--solo nombre,...]
Comprueba por el registro y por energia.json/settings.json, nunca por capturas.
SIEMPRE corre con SPECS_ENERGIA_PRUEBA=1: ninguna acción llega al sistema."""
import argparse, base64, datetime as dt, glob, hashlib, json, os, subprocess, sys, time

a = argparse.ArgumentParser()
a.add_argument('--pub', required=True); a.add_argument('--prefix', required=True); a.add_argument('--viejo', default='', help='SPECS.exe de la versión anterior, para probar la actualización')
a.add_argument('--display', default='94'); a.add_argument('--solo', default=''); o = a.parse_args()
W = '/usr/lib/wine/wine64'
USER = o.prefix + '/drive_c/users/root/AppData'
CFG, ENE = USER + '/Roaming/SPECS/settings.json', USER + '/Roaming/SPECS/energia.json'
CLA = USER + '/Roaming/SPECS/energia-clave.json'
EXE = 'Z:' + os.path.abspath(o.pub).replace('/', '\\') + '\\SPECS.exe'
ENV = dict(os.environ, DISPLAY=':' + o.display, WINEPREFIX=o.prefix, WINEARCH='win64', USER='root', LANG='C.UTF-8',
           WINEDEBUG='-all', SPECS_ENERGIA_PRUEBA='1')
ENV.pop('TMPDIR', None); ENV.pop('SPECS_MODO_SEGURO', None); ENV.pop('SPECS_SIN_PANTALLA', None)
FALLAS, TOTAL, PROCS = [], 0, []

def check(ok, que, extra=''):
    global TOTAL
    TOTAL += 1
    print(('OK   ' if ok else 'FAIL ') + que + ('' if ok or not extra else f'\n       {extra[-1500:]}'), flush=True)
    if not ok: FALLAS.append(que)

def registro():
    return ''.join(open(f, encoding='utf-8', errors='replace').read() for f in sorted(glob.glob(USER + '/Local/SPECS/logs/*.log')))

class Marca:
    """Lo que se escribió en el registro desde que se creó."""
    def __init__(s): s.n = len(registro())
    def texto(s): return registro()[s.n:]
    def espera(s, que, t=60):
        fin = time.time() + t
        while time.time() < fin:
            if que in s.texto(): return True
            time.sleep(.3)
        return False

def lanzar(*args, env=None):
    e = dict(ENV, **(env or {}))
    assert e.get('SPECS_ENERGIA_PRUEBA') == '1'
    p = subprocess.Popen([W, EXE, *args], env=e, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL); PROCS.append(p); return p

def salio(p, t=60):
    try: return p.wait(t)
    except subprocess.TimeoutExpired: return None

def matar():
    subprocess.run([W, 'taskkill', '/F', '/IM', 'SPECS.exe'], env=ENV, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
    for p in PROCS:
        if salio(p, 15) is None: p.kill()
    PROCS.clear(); time.sleep(1)

def xdo(*x): return subprocess.run(['xdotool', *x], env=ENV, capture_output=True, text=True).stdout.split()

def ventanas(t=60, n=1, titulo='Apagado programado'):
    fin = time.time() + t
    while time.time() < fin:
        v = xdo('search', '--onlyvisible', '--name', '^' + titulo + '$')
        if len(v) >= n: return v
        time.sleep(.3)
    return []

def tecla(*teclas):
    v = ventanas()
    if not v: return False
    time.sleep(1); xdo('windowfocus', '--sync', v[0]); time.sleep(.3)
    for k in teclas: xdo('key', k); time.sleep(.2)
    return True

def ahora(seg=0): return dt.datetime.now() + dt.timedelta(seconds=seg)
def iso(d): return d.strftime('%Y-%m-%dT%H:%M:%S')

def plan(id, accion=2, cuando=1, en=30, aviso=10, tarea=False, activo=True, **x):
    d = dict(Id=id, Action=accion, When=cuando, At=iso(ahora(en)), Time='00:00:00', Days=[], Conditions=[], MatchAll=False,
             WarnSeconds=aviso, Force=False, WakeToRun=False, RunBefore='', Enabled=activo, TaskRegistered=tarea, LastResult='')
    d.update(x); return d

def semanal(id, en=40, **x):
    t = ahora(en)
    return plan(id, cuando=2, Time=t.strftime('%H:%M:%S'), Days=[(t.weekday() + 1) % 7], **x)

def guardar(*planes):
    os.makedirs(os.path.dirname(ENE), exist_ok=True)
    json.dump(dict(Plans=list(planes), History=[]), open(ENE, 'w'))

def datos(): return json.load(open(ENE, encoding='utf-8-sig'))
def p_(id): return next(p for p in datos()['Plans'] if p['Id'] == id)
def preferencias(**x):
    os.makedirs(os.path.dirname(CFG), exist_ok=True)
    json.dump(dict(Theme='Medianoche', Language='es', StartPage='Panel', InstallerLanguageStamp=0, TrayIcon=False, **x), open(CFG, 'w'))
def huella(): return hashlib.sha256(open(CFG, 'rb').read()).hexdigest()

def sin_errores(m, que): check('[ERROR]' not in m.texto(), que + ': sin errores en el registro', m.texto())
def acciones(texto): return [l.split('PRUEBA: Energía: ', 1)[1] for l in texto.splitlines() if 'PRUEBA: Energía: ' in l]

ACCIONES = [('apagar', 'shutdown /s /hybrid /t 0'), ('apagar-completo', 'shutdown /s /t 0'), ('reiniciar', 'shutdown /r /t 0'),
    ('suspender', None), ('hibernar', None), ('cerrar-sesion', 'shutdown /l'), ('bloquear', None), ('apagar-pantalla', None),
    ('modo-seguro', 'shutdown /r /t 0'), ('modo-seguro-red', 'shutdown /r /t 0'), ('recuperacion', 'shutdown /r /o /t 0'), ('bios', 'shutdown /r /fw /t 0')]

# ---------------- escenarios ----------------

def doce():
    preferencias(); h = huella()
    for i, (palabra, cmd) in enumerate(ACCIONES):
        guardar(); m = Marca(); t0 = time.time()
        p = lanzar('--energia-ahora', palabra, '--aviso', '10')
        rc = salio(p, 90); dur = time.time() - t0; txt = m.texto()
        quiero = f'{palabra} (forzar: False)' + (' · ' + cmd if cmd else '')
        check(rc == 0 and acciones(txt) == [quiero] and dur >= 10, f'{palabra}: aviso llega a cero y hace «{quiero}» (salida {rc}, {dur:.0f} s)', txt)
        if palabra.startswith('modo-seguro'):
            check(f'PRUEBA: armar modo seguro (red: {palabra.endswith("red")}, abrir SPECS: False)' in txt, f'{palabra}: arma el modo seguro', txt)
        hist = datos()['History']
        check([(x['Action'], x['Result'], x['Origin']) for x in hist] == [(i, 'prueba', 'Línea de comandos')], f'{palabra}: historial', str(hist))
    guardar(); m = Marca(); p = lanzar('--energia-ahora', 'apagar', '--aviso', '10', '--forzar')
    salio(p, 90); check(acciones(m.texto()) == ['apagar (forzar: True) · shutdown /s /hybrid /t 0 /f'], '--forzar agrega /f', m.texto())
    check(huella() == h, 'settings.json intacto tras las 13 ejecuciones')

def teclas():
    preferencias(); h = huella()
    guardar(); m = Marca(); p = lanzar('--energia-ahora', 'apagar', '--aviso', '600')
    check(tecla('Escape') and salio(p, 30) == 0 and 'aviso terminado (cancelado)' in m.texto() and not acciones(m.texto()), 'Escape cancela sin hacer nada', m.texto())
    check([x['Result'] for x in datos()['History']] == ['cancelado'], 'Escape: historial')
    for que, accion in (('de una vez', dict(cuando=1)), ('semanal', None)):
        guardar(plan('aaaa0001', en=600) if accion else semanal('aaaa0001', en=40, aviso=30)); m = Marca()
        p = lanzar('--energia', 'aaaa0001'); ok = tecla('Escape'); rc = salio(p, 30); x = p_('aaaa0001')
        check(ok and rc == 0 and x['LastResult'] == 'cancelado' and x['Enabled'] == (accion is None) and not acciones(m.texto()),
              f'Escape en un plan {que}: {"queda activo" if accion is None else "se desactiva"}', f'{x} {m.texto()}')
    guardar(); m = Marca(); t0 = time.time(); p = lanzar('--energia-ahora', 'bloquear', '--aviso', '600')
    ok = tecla('Tab', 'Tab', 'Tab', 'Tab', 'space'); rc = salio(p, 30)
    check(ok and rc == 0 and acciones(m.texto()) == ['bloquear (forzar: False)'] and time.time() - t0 < 120, 'Hacerlo ahora actúa sin esperar', m.texto())
    check(huella() == h, 'settings.json intacto')

def posponer():
    preferencias(); h = huella()
    guardar(plan('aaaa0002', en=120)); m = Marca(); p = lanzar('--energia', 'aaaa0002')
    ok = tecla('Tab', 'space')
    check(ok and m.espera('pospuesto 5 min', 20), 'Posponer 5 min', m.texto())
    rc = salio(p, 30); x = p_('aaaa0002')
    check(rc == 0 and not acciones(m.texto()) and not x['Enabled'] and x['LastResult'] == 'pospuesto', f'pospuesto: el proceso termina sin actuar y cierra el plan viejo (salida {rc})', m.texto())
    nuevo = [y for y in datos()['Plans'] if y['Enabled']]
    delta = (dt.datetime.fromisoformat(nuevo[0]['At'][:19]) - ahora()).total_seconds() if len(nuevo) == 1 else 0
    check(len(nuevo) == 1 and nuevo[0]['Action'] == 2 and nuevo[0]['WarnSeconds'] == 10 and 290 <= delta <= 312 and nuevo[0]['TaskRegistered'],
          f'pospuesto: plan nuevo, visible y con su tarea, a los 5 min ({delta:.0f} s)', str(nuevo))
    if len(nuevo) != 1: return
    # Lo que hace la tarea de Windows al llegar la hora.
    d = datos(); q = next(y for y in d['Plans'] if y['Enabled']); q['At'] = iso(ahora(12)); json.dump(d, open(ENE, 'w'))
    m = Marca(); rc = salio(lanzar('--energia', q['Id']), 60)
    check(rc == 0 and acciones(m.texto()) == ['reiniciar (forzar: False) · shutdown /r /t 0'] and not p_(q['Id'])['Enabled'], 'pospuesto: al llegar la hora cuenta otra vez y actúa', m.texto())
    check([y['Result'] for y in datos()['History']] == ['prueba', 'pospuesto'], 'pospuesto: historial')
    check(huella() == h, 'settings.json intacto')

def modo_energia():
    preferencias(); h = huella()
    guardar(plan('bbbb0001', en=30, tarea=True)); m = Marca(); rc = salio(lanzar('--energia', 'bbbb0001'), 90); x = p_('bbbb0001')
    check(rc == 0 and acciones(m.texto()) == ['reiniciar (forzar: False) · shutdown /r /t 0'] and not x['Enabled'] and x['LastResult'] == 'prueba', '--energia válido', m.texto())
    check('PRUEBA: schtasks /Delete /TN "SPECS-Energia-bbbb0001" /F' in m.texto(), '--energia válido: borra su tarea', m.texto())
    guardar(plan('bbbb0002', en=-3600)); m = Marca(); rc = salio(lanzar('--energia', 'bbbb0002'), 40); x = p_('bbbb0002')
    check(rc == 0 and 'llegó tarde' in m.texto() and not acciones(m.texto()) and x['LastResult'] == 'tarde' and not x['Enabled'], '--energia tarde no actúa', m.texto())
    guardar(plan('bbbb0003', activo=False)); antes = open(ENE, 'rb').read(); m = Marca(); rc = salio(lanzar('--energia', 'bbbb0003'), 40)
    check(rc == 0 and 'está desactivado' in m.texto() and not acciones(m.texto()) and open(ENE, 'rb').read() == antes, '--energia desactivado no toca nada', m.texto())
    m = Marca(); rc = salio(lanzar('--energia', 'ffffffff'), 40)
    check(rc == 0 and 'el plan ffffffff no existe' in m.texto() and not acciones(m.texto()), '--energia inexistente', m.texto())
    for args in (['--energia', '..\\..\\..'], ['--energia', 'bbbb0001" & calc'], ['--energia', 'bbbb0001', '--accion', 'format c:'], ['--energia'], ['--energia-admin', 'formatear']):
        m = Marca(); rc = salio(lanzar(*args), 40)
        check(rc == 1 and 'argumentos no válidos' in m.texto() and not acciones(m.texto()) and 'schtasks' not in m.texto(), f'rechaza {args} (salida {rc})', m.texto())
    check(huella() == h and open(ENE, 'rb').read() == antes, 'settings.json y energia.json intactos')

def cancelar():
    preferencias(); h = huella()
    guardar(plan('cccc0001', en=900, tarea=True), semanal('cccc0002', en=600, aviso=600),
            plan('cccc0003', cuando=3, Conditions=[dict(Kind=0, Value=0, Minutes=30, Process='')]))
    m = Marca(); ps = [lanzar('--energia', 'cccc0001'), lanzar('--energia', 'cccc0002'), lanzar('--energia-ahora', 'apagar', '--aviso', '900')]
    check(len(ventanas(90, 3)) >= 3, 'tres avisos abiertos')
    rc = salio(lanzar('--energia-cancelar'), 60); rcs = [salio(p, 30) for p in ps]
    check(rc == 0 and rcs == [0, 0, 0], f'--energia-cancelar los cierra todos (salidas {rc}, {rcs})', m.texto())
    check(not acciones(m.texto()), 'cancelar: ninguna acción', m.texto())
    check([p_(i)['Enabled'] for i in ('cccc0001', 'cccc0002', 'cccc0003')] == [False, False, True], 'cancelar: desactiva los de hora y deja el de condiciones')
    hist = sorted((x['Action'], x['Origin'], x['Result']) for x in datos()['History'])
    check(hist == [(0, 'Línea de comandos', 'cancelado'), (2, 'Programado', 'cancelado'), (2, 'Programado', 'cancelado')], 'cancelar: una línea de historial por aviso', str(hist))
    guardar(); m = Marca(); p = lanzar('--energia-ahora', 'bloquear', '--aviso', '10'); rc = salio(p, 90)
    check(rc == 0 and acciones(m.texto()) == ['bloquear (forzar: False)'], 'después de cancelar, un aviso nuevo no nace cancelado', m.texto())
    check(huella() == h, 'settings.json intacto')

def principal(planes, env=None):
    matar(); preferencias(); guardar(*planes); m = Marca(); p = lanzar(env=env)
    check(m.espera('SPECS starting', 60), 'instancia principal arranca', m.texto()); return p, m

def condicion():
    c = plan('dddd0001', accion=5, cuando=3, Conditions=[dict(Kind=3, Value=0, Minutes=0, Process='notepad.exe')])
    p, m = principal([c]); time.sleep(20)
    check(p_('dddd0001')['Enabled'] and not acciones(m.texto()), 'condición: sin haber visto el programa no dispara')
    n = subprocess.Popen([W, 'notepad.exe'], env=ENV, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL); time.sleep(20)
    check(p_('dddd0001')['Enabled'], 'condición: con el programa abierto no dispara')
    subprocess.run([W, 'taskkill', '/F', '/IM', 'notepad.exe'], env=ENV, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL); salio(n, 15)
    check(m.espera('se cumplieron las condiciones del plan dddd0001', 40), 'condición: al cerrar el programa se cumple', m.texto())
    check(m.espera('PRUEBA: Energía: cerrar-sesion', 60), 'condición: aviso y acción', m.texto())
    time.sleep(12); x = p_('dddd0001')
    check(acciones(m.texto()) == ['cerrar-sesion (forzar: False) · shutdown /l'] and not x['Enabled'] and datos()['History'][0]['Origin'] == 'Condición', 'condición: una sola vez, plan desactivado', str(x))
    sin_errores(m, 'condición'); matar()

def sin_tarea():
    p, m = principal([plan('eeee0001', en=45), semanal('eeee0002', en=75, accion=6), plan('eeee0003', accion=7, en=40, tarea=True)])
    check(m.espera('PRUEBA: Energía: reiniciar', 90), 'plan sin tarea de una vez: lo atiende la instancia principal', m.texto())
    check(m.espera('PRUEBA: Energía: bloquear', 90), 'plan semanal sin tarea: lo atiende', m.texto())
    time.sleep(15)
    check(acciones(m.texto()) == ['reiniciar (forzar: False) · shutdown /r /t 0', 'bloquear (forzar: False)'], 'una vez cada uno; el que tiene tarea no se duplica', m.texto())
    check(not p_('eeee0001')['Enabled'] and p_('eeee0002')['Enabled'] and p_('eeee0003')['Enabled'], 'una vez queda desactivado, semanal activo')
    sin_errores(m, 'sin tarea'); matar()

def plan_hostil():
    """Un plan dañado (JSON válido) no puede dejar sin atender a los demás."""
    for que, malo in (('At imposible', plan('abab0001', en=0, At='0001-01-01T00:00:00')),
                      ('At máximo', plan('abab0001', en=0, At='9999-12-31T23:59:59')),
                      ('Minutes = -1', plan('abab0001', cuando=3, Conditions=[dict(Kind=1, Value=50, Minutes=-1, Process='')]))):
        otro = plan('abab0002', accion=6, en=40) if 'Minutes' not in que else plan('abab0002', accion=6, cuando=3, Conditions=[dict(Kind=0, Value=0, Minutes=1, Process='')])
        p, m = principal([malo, otro])
        ok = m.espera('PRUEBA: Energía: bloquear', 110)
        err = [l for l in m.texto().splitlines() if 'Exception' in l][:2]
        check(ok, f'plan con {que}: el otro plan igual se atiende', ' / '.join(err) + f' · vivo: {p.poll() is None}')
        matar()

def modo_seguro():
    for n in ('1', '2'):
        env = dict(SPECS_MODO_SEGURO=n)
        p, m = principal([plan('ffff0001', en=25)], env); time.sleep(35)
        check(p.poll() is None and f'Safe mode (network: {n == "2"})' in m.texto(), f'modo seguro {n}: abre', m.texto())
        check(not acciones(m.texto()) and p_('ffff0001')['Enabled'], f'modo seguro {n}: no atiende planes en segundo plano', m.texto())
        sin_errores(m, f'modo seguro {n}'); matar()
        guardar(); h = huella(); m = Marca(); rc = salio(lanzar('--energia-ahora', 'reiniciar', '--aviso', '10', env=env), 90)
        check(rc == 0 and len(acciones(m.texto())) == 1 and huella() == h, f'modo seguro {n}: reiniciar funciona', m.texto())
        guardar(); m = Marca(); p = lanzar('--energia-ahora', 'modo-seguro', '--aviso', '10', env=env)
        check(m.espera('aviso terminado', 90), f'modo seguro {n}: aviso de modo seguro', m.texto()); time.sleep(3)
        r = [x['Result'] for x in datos()['History']]
        check('armar modo seguro' not in m.texto() and 'no se completó' in r, f'modo seguro {n}: no vuelve a armar', f'{r} {m.texto()}'); matar()

def arranque():
    def abre(que, t=25):
        m = Marca(); p = lanzar(); time.sleep(t)
        check(p.poll() is None and 'SPECS starting' in m.texto(), f'arranca con {que}', m.texto()); sin_errores(m, que); matar(); return m
    matar()
    if os.path.exists(ENE): os.remove(ENE)
    if os.path.exists(CFG): os.remove(CFG)
    viejo = o.viejo
    if viejo:
        q = subprocess.Popen([W, viejo], env=ENV, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL); time.sleep(20)
        subprocess.run([W, 'taskkill', '/IM', 'SPECS.exe'], env=ENV, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL); salio(q, 20); matar()
    if os.path.exists(CFG):
        s = json.load(open(CFG, encoding='utf-8-sig')); s.update(Theme='Claro', Language='es', TrayIcon=False); json.dump(s, open(CFG, 'w'))
        abre('settings.json escrito por la 3.0')
        check(json.load(open(CFG, encoding='utf-8-sig'))['Theme'] == 'Claro', '3.0: conserva el tema')
    else:
        preferencias(); abre('settings.json mínimo estilo 3.0 (la 3.0 no escribió el suyo)')
    for que, texto in (('settings.json vacío', ''), ('settings.json dañado', '{"Theme": "Cla'), ('settings.json null', 'null')):
        open(CFG, 'w').write(texto); abre(que)
    for que, texto in (('energia.json vacío', ''), ('energia.json dañado', '{"Plans":[{'), ('energia.json null', 'null')):
        preferencias(); open(ENE, 'w').write(texto)
        if os.path.exists(ENE + '.danado'): os.remove(ENE + '.danado')
        abre(que)
        if 'dañado' in que: check(os.path.exists(ENE + '.danado') and open(ENE + '.danado').read() == texto, 'energia.json dañado: queda la copia')

def dos():
    matar(); preferencias(); guardar(plan('abcd0001', en=45)); m = Marca()
    ps = [lanzar(), lanzar()]; time.sleep(30)
    vivos = [p for p in ps if p.poll() is None]
    check(len(vivos) == 1 and 'Another instance is running' in m.texto(), f'dos instancias a la vez: queda una ({len(vivos)})', m.texto())
    m.espera('PRUEBA: Energía: reiniciar', 60); time.sleep(12)
    check(len(acciones(m.texto())) == 1, 'dos instancias: el plan se hace una sola vez', m.texto())
    sin_errores(m, 'dos instancias'); matar()

# ---------------- contraseña ----------------

def poner_clave(clave='clave-de-prueba', **x):
    sal = os.urandom(16)
    d = dict(Iterations=600000, Salt=base64.b64encode(sal).decode(),
             Hash=base64.b64encode(hashlib.pbkdf2_hmac('sha256', clave.encode(), sal, 600000, 32)).decode(), AlsoCountdown=False, Failures=0)
    d.update(x); os.makedirs(os.path.dirname(CLA), exist_ok=True); json.dump(d, open(CLA, 'w'))

def datos_clave(): return json.load(open(CLA, encoding='utf-8-sig'))

def cuadro(*teclas, texto='', t=60):
    """Espera el cuadro de contraseña, escribe y manda teclas. False si no apareció."""
    v = ventanas(t, titulo='Contraseña')
    if not v: return False
    time.sleep(1.5); xdo('windowfocus', '--sync', v[0]); time.sleep(.3)
    if texto: xdo('type', '--delay', '40', texto); time.sleep(.3)
    for k in teclas: xdo('key', k); time.sleep(.3)
    return True

def sin_cuadro(t=4):
    time.sleep(t); return not xdo('search', '--onlyvisible', '--name', '^Contraseña$')

def clave():
    preferencias(); h = huella()
    BIEN = 'clave-de-prueba'
    # órdenes por línea de comandos
    poner_clave(); guardar(plan('aaab0001', en=900)); antes = open(ENE, 'rb').read(); m = Marca()
    p = lanzar('--energia-cancelar'); ok = cuadro('Escape'); rc = salio(p, 30)
    check(ok and rc == 5 and open(ENE, 'rb').read() == antes, f'cancelar por línea de comandos pide contraseña; cerrando el cuadro no hace nada (salida {rc})', m.texto())
    p = lanzar('--energia-cancelar'); ok = cuadro('Return', texto='otra-cosa'); time.sleep(5)
    check(ok and p.poll() is None and datos_clave()['Failures'] == 1 and open(ENE, 'rb').read() == antes, 'contraseña mala: no hace nada y anota el error', m.texto())
    ok = cuadro('Return', texto=BIEN); rc = salio(p, 30)
    check(ok and rc == 0 and not p_('aaab0001')['Enabled'] and datos_clave()['Failures'] == 0, f'contraseña buena: cancela (salida {rc})', m.texto())
    check(BIEN not in m.texto() and 'otra-cosa' not in m.texto(), 'la contraseña no va al registro', m.texto())
    m = Marca(); rc = salio(lanzar('--energia-cancelar', 'secreto-en-argumento'), 40)
    check(rc == 1 and 'secreto-en-argumento' not in m.texto(), 'como argumento no se acepta ni se anota', m.texto())
    for args in (['--energia-cancelar'], ['--energia-ahora', 'apagar', '--aviso', '10']):
        guardar(plan('aaab0001', en=900)); antes = open(ENE, 'rb').read(); m = Marca()
        rc = salio(lanzar(*args, env=dict(SPECS_SIN_PANTALLA='1')), 60)
        check(rc == 5 and not acciones(m.texto()) and open(ENE, 'rb').read() == antes, f'sin pantalla, {args[0]}: sale con error y no hace nada (salida {rc})', m.texto())
    guardar(); m = Marca(); p = lanzar('--energia-ahora', 'bloquear', '--aviso', '10'); ok = cuadro(); t = m.texto()
    check(ok and not ventanas(3) and not acciones(t), 'hacer ahora: primero la contraseña, sin cuenta regresiva', t)
    cuadro('Return', texto=BIEN); rc = salio(p, 90)
    check(rc == 0 and acciones(m.texto()) == ['bloquear (forzar: False)'], 'con la contraseña, se hace', m.texto())
    # lo programado se cumple igual
    for que, interruptor in (('sin', False), ('con', True)):
        poner_clave(AlsoCountdown=interruptor); guardar(plan('aaab0002', accion=6, en=12)); m = Marca()
        p = lanzar('--energia', 'aaab0002'); nada = sin_cuadro(); rc = salio(p, 90)
        check(nada and rc == 0 and acciones(m.texto()) == ['bloquear (forzar: False)'], f'plan a su hora, {que} el interruptor: se cumple sin pedir nada (salida {rc})', m.texto())
    # adelantado a mano sí es una orden
    poner_clave(); guardar(plan('aaab0003', en=600)); antes = open(ENE, 'rb').read(); m = Marca()
    p = lanzar('--energia', 'aaab0003'); ok = cuadro('Escape'); rc = salio(p, 30)
    check(ok and rc == 5 and open(ENE, 'rb').read() == antes and not acciones(m.texto()), f'--energia antes de hora pide contraseña (salida {rc})', m.texto())
    # cuenta regresiva sin el interruptor: cancelar es libre
    guardar(plan('aaab0004', en=600, aviso=600)); m = Marca(); p = lanzar('--energia', 'aaab0004'); ok = tecla('Escape'); rc = salio(p, 30)
    check(ok and rc == 0 and p_('aaab0004')['LastResult'] == 'cancelado' and not acciones(m.texto()), 'sin el interruptor, «Cancelar» no pide nada', m.texto())
    matar()
    # con el interruptor
    poner_clave(AlsoCountdown=True); guardar(plan('aaab0005', en=600, aviso=600)); m = Marca(); p = lanzar('--energia', 'aaab0005')
    ok = tecla('Escape') and cuadro('Escape')
    check(ok and p.poll() is None and ventanas(3) and p_('aaab0005')['Enabled'], 'con el interruptor, «Cancelar» pide y la cuenta sigue', m.texto())
    ok = tecla('Tab', 'space') and cuadro('Escape')
    check(ok and p.poll() is None and len(datos()['Plans']) == 1 and p_('aaab0005')['Enabled'], 'con el interruptor, «Posponer» pide', m.texto())
    v = ventanas(); xdo('windowfocus', '--sync', v[0]) if v else None; xdo('key', 'alt+F4')
    check(cuadro('Escape') and p.poll() is None and p_('aaab0005')['Enabled'], 'con el interruptor, Alt+F4 también pide', m.texto())
    # Con clic: sin administrador de ventanas, Xvfb no devuelve el teclado después de cerrar un cuadro.
    v = ventanas(); xdo('mousemove', '--window', v[0], '237', '262', 'click', '1')
    ok = cuadro('Return', texto=BIEN); rc = salio(p, 30)
    check(ok and rc == 0 and p_('aaab0005')['LastResult'] == 'cancelado' and not acciones(m.texto()), f'con la contraseña, cancela (salida {rc})', m.texto())
    matar()
    poner_clave(AlsoCountdown=True); guardar(plan('aaab0006', en=600, aviso=600)); m = Marca(); p = lanzar('--energia', 'aaab0006')
    ok = tecla('Tab', 'space') and cuadro('Return', texto=BIEN); rc = salio(p, 30)
    check(ok and rc == 0 and p_('aaab0006')['LastResult'] == 'pospuesto' and len([y for y in datos()['Plans'] if y['Enabled']]) == 1, 'con la contraseña, pospone', m.texto())
    matar()
    guardar(plan('aaab0007', accion=6, en=25, aviso=25)); m = Marca(); p = lanzar('--energia', 'aaab0007')
    ok = tecla('Escape') and ventanas(20, titulo='Contraseña'); rc = salio(p, 60)
    check(ok and rc == 0 and acciones(m.texto()) == ['bloquear (forzar: False)'], f'con el cuadro abierto la cuenta llega a cero y actúa (salida {rc})', m.texto())
    matar()
    # espera por errores y archivo dañado
    poner_clave(Failures=7, BlockedUntil=(dt.datetime.now(dt.timezone.utc) + dt.timedelta(seconds=240)).strftime('%Y-%m-%dT%H:%M:%SZ'))
    guardar(plan('aaab0008', en=900)); antes = open(ENE, 'rb').read(); m = Marca(); p = lanzar('--energia-cancelar')
    ok = cuadro('Return', texto=BIEN); time.sleep(4)
    check(ok and p.poll() is None and open(ENE, 'rb').read() == antes, 'bloqueada por errores: ni la buena entra, aun al volver a abrir', m.texto())
    cuadro('Escape'); check(salio(p, 30) == 5, 'bloqueada: se puede cerrar')
    open(CLA, 'w').write('{"Iterations":'); m = Marca(); p = lanzar('--energia-cancelar'); ok = cuadro('Return', texto=BIEN); time.sleep(3)
    check(ok and p.poll() is None and open(ENE, 'rb').read() == antes and open(CLA).read() == '{"Iterations":', 'archivo dañado: como contraseña olvidada, sin pisarlo', m.texto())
    cuadro('Escape'); salio(p, 30)
    check(huella() == h, 'settings.json intacto tras todos los procesos cortos')
    # la instancia principal cumple lo programado
    poner_clave(AlsoCountdown=True); p, m = principal([plan('aaab0009', accion=6, en=40)])
    check(m.espera('PRUEBA: Energía: bloquear', 90), 'instancia principal con contraseña: cumple el plan', m.texto())
    check(sin_cuadro(1), 'y no pide nada')
    matar()

def quitar_clave():
    if os.path.exists(CLA): os.remove(CLA)

ESCENARIOS = [doce, teclas, modo_energia, cancelar, condicion, sin_tarea, plan_hostil, modo_seguro, arranque, dos, posponer, clave]

x = None
try:
    if not os.path.exists(f'/tmp/.X11-unix/X{o.display}'):
        x = subprocess.Popen(['Xvfb', ':' + o.display, '-screen', '0', '1440x900x24'], stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL); time.sleep(1)
    preferencias()
    for f in ESCENARIOS:
        if o.solo and f.__name__ not in o.solo.split(','): continue
        print(f'--- {f.__name__}', flush=True)
        quitar_clave()
        try: f()
        except Exception as ex: check(False, f'{f.__name__}: el escenario se cortó: {ex!r}')
        finally: matar(); quitar_clave()
finally:
    subprocess.run(['/usr/lib/wine/wineserver', '-k'] if os.path.exists('/usr/lib/wine/wineserver') else ['wineserver', '-k'], env=ENV)
    if x: x.terminate()
print(f'\n{TOTAL - len(FALLAS)}/{TOTAL} comprobaciones OK'); sys.exit(1 if FALLAS else 0)
