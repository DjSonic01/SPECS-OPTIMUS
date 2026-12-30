[English](README.md) · **Español**

# SPECS OPTIMUS 3.3 — Diagnóstico y Optimización del Sistema

<img src="docs/img/logo.png" alt="Logo de SPECS OPTIMUS" width="180" align="right">

Programa para Windows, de código abierto, que muestra qué tiene tu PC y cómo está funcionando, y te ayuda a mantenerla en forma: medidores en vivo, temperaturas, salud de los discos, limpieza, apagado programado y 37 skins. Está en español, inglés y portugués.

SPECS OPTIMUS es un proyecto gratuito y sin fines de lucro, hecho por afición y compartido como código abierto.

Es una edición de [SPECS — System Insight](https://github.com/unupunct/SPECS) (MIT), de unupunct.

**[Descargar](https://github.com/DjSonic01/SPECS-OPTIMUS/releases/latest)** · [Capturas](#capturas) · [Funciones](#funciones) · [Qué cambió](HISTORIAL.md)

<br clear="right">

## Capturas

<p align="center">
  <a href="docs/img/es/panel.png"><img src="docs/img/es/panel.png" alt="Panel con medidores de uso, temperatura y puntaje, y el detalle de cada núcleo"></a><br>
  <b>Panel</b><br>Tema: Medianoche
</p>

<table>
  <tr>
    <td width="50%" align="center" valign="top">
      <a href="docs/img/es/monitor.png"><img src="docs/img/es/monitor.png" alt="Monitor en vivo, con la skin Glaciar Perito Moreno"></a><br>
      <b>Monitor en vivo</b><br>Skin: Glaciar Perito Moreno
    </td>
    <td width="50%" align="center" valign="top">
      <a href="docs/img/es/puntaje.png"><img src="docs/img/es/puntaje.png" alt="Puntaje del sistema, con la skin Buenos Aires de Noche"></a><br>
      <b>Puntaje del sistema</b><br>Skin: Buenos Aires de Noche
    </td>
  </tr>
  <tr>
    <td width="50%" align="center" valign="top">
      <a href="docs/img/es/apagado.png"><img src="docs/img/es/apagado.png" alt="Apagado programado, con la skin Velocidad 16-Bit"></a><br>
      <b>Apagado programado</b><br>Skin: Velocidad 16-Bit
    </td>
    <td width="50%" align="center" valign="top">
      <a href="docs/img/es/apariencia.png"><img src="docs/img/es/apariencia.png" alt="Apariencia, con la skin Ciudad Abisal"></a><br>
      <b>Apariencia</b><br>Skin: Ciudad Abisal
    </td>
  </tr>
</table>

Capturas de la versión 3.2 con un equipo de ejemplo. Tocá una imagen para verla en grande.

## Funciones

- Interfaz completamente traducida (pantallas, recomendaciones, atributos SMART, informes HTML/PDF/TXT/CSV).
- Panel nuevo con medidores circulares en vivo (CPU, RAM, GPU, temperatura y puntaje), donas de espacio en disco y tarjetas que llevan a cada sección.
- Monitor en vivo con gráfico combinado, mínimo/promedio/máximo, red y temperaturas; intervalo configurable y pausa.
- Puntaje del sistema con medidor y gráfico de radar.
- 7 temas (Medianoche, Grafito, Claro, Océano, Retro Neón, Bosque, Alto contraste) y 8 colores de acento, con preferencias guardadas.
- Menú agrupado y compactable, búsqueda con Ctrl+F, doble clic para copiar valores, botón "Ejecutar como administrador".
- Versión **instalable** (no portable): instalador NSIS con menú Inicio, escritorio y desinstalador, que no deja una versión a medias.
- **Sistema → Windows → Inicio automático**: lista estilo Autoruns (registro Run, carpetas de Inicio y tareas programadas) con columnas Programa, Descripción, Publisher, Ruta de instalación y Última vez abierto; se activa o desactiva con una casilla, igual que el Administrador de tareas (no borra nada).
- **Sistema → Windows → Desinstalar programas**: abre el desinstalador original y después busca restos (carpetas, accesos directos, registro, inicio automático y tareas) con nivel de confianza. Los archivos van a la Papelera y el registro y las tareas se respaldan en `%APPDATA%\SPECS\respaldos` antes de borrarlos.
- Skins animadas nuevas: **Escritorio Clásico XP** y tres **Frutiger Aero** (Acuático, Naturaleza y Aurora).
- Skins animadas nuevas: tres variantes de **DJ Neón** (Láser, Vinilo y Pulso) y dos submarinas originales, **Ciudad Abisal** y **Fosa Bioluminiscente**.
- **Consumo por programa**: qué programa usa el procesador, la memoria, el disco, la placa de video y la red (la red, solo como administrador), con los procesos de un mismo programa juntos y un aviso en palabras simples cuando algo está al límite. No cierra programas: para eso tiene un botón que abre el Administrador de tareas. «Disco» cuenta todo lo que el programa lee y escribe.
- **Historial**: uso y temperaturas de hoy, 7 días, 30 días o un año, con los tres programas que más usaban la PC en cada momento, salud de los discos y capacidad de la batería. Guarda un dato por minuto mientras SPECS OPTIMUS está abierto, solo en tu PC (`%LOCALAPPDATA%\SPECS\historial`), y se apaga o se borra desde Configuración.
- **Sistema → Windows → Problemas**: lo que Windows anotó en los últimos 30 o 90 días sobre pantallazos azules, apagados inesperados, discos, controladores y programas que se cierran, explicado en palabras simples y con pasos para probar. Solo lee. Las causas son orientativas.
- **Sistema → Red → Diagnóstico**: prueba la conexión durante 1, 10 o 60 minutos contra tu router, 1.1.1.1 (Cloudflare) y tu servidor DNS; marca los cortes con su hora, dice en qué tramo parece estar la falla y guarda un informe para el proveedor.
- **Informe para compartir**: al exportar, «Ocultar mis datos personales» (activado de fábrica) quita nombres, números de serie, direcciones, red Wi-Fi y carpetas de usuario, y revisa el archivo antes de guardarlo.
- **Copia de preferencias** (Configuración): exporta e importa apariencia, widgets, FPS, alertas y atajos en un archivo `.specsoptimus`, con vuelta atrás. No lleva datos del equipo ni nada que haga actuar al programa.
- **Campana de avisos**, arriba a la derecha: los últimos 50 avisos. Sin ícono en la bandeja, los avisos se muestran en una ventana propia.
- **Reportar un problema** (Acerca de): arma el texto, lo muestra completo y abre GitHub para que lo envíes vos.
- **Speed test** (Sistema → Red, pestaña «Speed test») con la red de Cloudflare: bajada, subida, latencia y jitter, latencia con la línea cargada (lo que se siente como lag al descargar), calificación para juegos, videollamadas, streaming y transmisiones, comparación con la velocidad contratada, avisos de Wi-Fi y de conexión de uso medido, prueba corta e historial. Sólo se conecta cuando la iniciás; si Cloudflare rechaza la prueba, ofrece abrir speed.cloudflare.com en el navegador.
- **Idiomas: español, inglés y portugués (Brasil).** El instalador pregunta el idioma y arranca marcado el que ya se usa en el programa (en una instalación nueva, el de Windows, o inglés si Windows está en otro idioma); después se cambia en **Configuración → Idioma**: al elegir otro, SPECS OPTIMUS ofrece reiniciarse y vuelve a abrirse en Configuración con todos los menús, ventanas, widget y bandeja en el idioma nuevo. Los textos están en `src/SPECS/Assets/Lang/strings.tsv` (columnas: español, inglés, portugués): para corregir o agregar una traducción alcanza con editar ese archivo. Si falta alguna, el programa la anota en `%LOCALAPPDATA%\SPECS\logs\traducciones-faltantes-xx.txt`.
- **Widget:** la hora se muestra como reloj (con fecha o reloj de agujas, nunca con barras) y el tamaño del texto se ajusta en general y por elemento.
- **Controladores → «Actualizar automáticamente»** (un botón por cada controlador): busca la versión nueva de ese controlador en Windows Update (API oficial de Microsoft) y, si existe, la descarga e instala creando antes un punto de restauración. Si no está en Windows Update, queda «Sitio de descarga».
- **Núcleos del procesador** (Panel, Monitor en vivo y widget), al estilo de SpeedFan: uso de cada núcleo y de cada hilo, y temperatura núcleo por núcleo en Intel (por CCD en AMD Ryzen). La temperatura necesita el driver PawnIO y abrir el programa como administrador; en el Panel aparece un aviso con un ícono para descargar el driver si falta. En el widget se activa con «Núcleos CPU».
- **Temperatura de la CPU sin PawnIO**: si el driver no se puede instalar (pasa en algunas notebooks), SPECS OPTIMUS lee la temperatura de cada núcleo desde **Core Temp** (gratuito, de ALCPU) mientras esté abierto, a través de su memoria compartida documentada. El botón «¿No se instala? Ver alternativa» del Panel (y «Opciones para la temperatura» en el Monitor en vivo y en Acerca de) abre una ventana con el estado del equipo, la descarga de PawnIO, el comando `winget install namazso.PawnIO -e` para instalarlo desde la terminal y la descarga de Core Temp portable (sin instalador).
- **Placa de video: temperatura por zona** (Monitor en vivo, Panel y widget), con GPU-Z como referencia: un mapa de la placa pinta cada zona según su temperatura (chip, punto caliente, memoria, reguladores de voltaje y más, según la marca y el modelo: NVIDIA, AMD Radeon o Intel Arc), con el máximo alcanzado, el uso de cada motor de la GPU (3D, video, copia…), ventilador, relojes, consumo y VRAM. Avisa qué no informa cada modelo (por ejemplo, el punto caliente bloqueado en las RTX 50). En los gráficos integrados se muestra sólo la temperatura general, y si hay placa dedicada se ocultan por defecto (su temperatura repite la del procesador); se pueden volver a mostrar desde Configuración o desde el Monitor en vivo. En el widget se activa con «Zonas GPU».

## Descarga

Los instaladores están en [publicaciones del repositorio](https://github.com/DjSonic01/SPECS-OPTIMUS/releases).

- **Versión recomendada: 3.3.**
- Como versiones anteriores quedan disponibles la **3.2**, la **3.1**, la **3.0** y la **2.9**. La 3.2 se actualiza desde el programa; **las anteriores no tienen actualizaciones automáticas** y hay que instalar la nueva a mano.
- La 3.1 y la 3.0 traían un aviso opcional de versiones nuevas en el que había que escribir el repositorio a mano; no descargan ni instalan.

## Actualizaciones

En **Configuración → Actualizaciones** el botón **«Buscar actualizaciones»** consulta en el momento si salió una versión nueva. Además se puede elegir entre no buscar, solo avisar (de fábrica), descargar y preguntar, o actualizar automáticamente. La búsqueda automática es una consulta por día a GitHub, sin datos del equipo. Al actualizar, el instalador conserva el idioma, los accesos directos y las preferencias; si algo falla, queda la versión que ya estaba.

- Versiones y descargas: [repositorio de SPECS OPTIMUS](https://github.com/DjSonic01/SPECS-OPTIMUS) · [publicaciones](https://github.com/DjSonic01/SPECS-OPTIMUS/releases)
- Qué cambió en cada versión: [HISTORIAL.md](HISTORIAL.md)

## Apagado programado

- **Acciones:** apagar (con inicio rápido, si está activo), apagar por completo, reiniciar, suspender, hibernar, cerrar sesión, bloquear, apagar la pantalla, reiniciar en modo seguro (con o sin red), al menú de recuperación o a la BIOS/UEFI. Suspender e hibernar aparecen solo si el equipo los admite.
- **Cuándo:** en un rato, a una hora, días fijos o cuando pase algo: sin usar teclado ni mouse, procesador o red tranquilos, se cierra un programa, batería baja o temperatura alta. Las condiciones se combinan (todas o cualquiera) y tienen que sostenerse el tiempo elegido.
- **Aviso:** antes de actuar aparece una cuenta regresiva para **cancelar**, **posponer** 5, 15 o 30 minutos o hacerlo ya.
- **Trabajo sin guardar:** un programa con cambios sin guardar puede frenar el apagado. «Forzar el cierre de programas» (apagado por defecto) lo evita, pero **se pierde lo no guardado**.
- Lo programado a una hora funciona con SPECS cerrado (Programador de tareas de Windows); si se pasó la hora, no se ejecuta después. **Las condiciones necesitan SPECS abierto**, aunque sea en la bandeja.
- También hay accesos en la bandeja, un elemento «Apagado» en el widget, **Mantener despierto** e historial.

## Modo seguro

«Reiniciar en modo seguro» vale **para un solo arranque**: se crea una entrada de arranque temporal (con copia de respaldo previa) y la entrada normal no se toca. Pide permiso de administrador.

**Antes de confirmar:**
- Tené la **contraseña** de tu cuenta: en modo seguro el PIN suele no funcionar.
- Si el disco tiene **BitLocker**, tené a mano la **clave de recuperación**.

**Si algo sale mal:**
- ¿No podés iniciar sesión? **Reiniciá**: el arranque siguiente es el normal.
- ¿Windows vuelve siempre al modo seguro (marca permanente, por ejemplo puesta con msconfig)? Usá «Volver al modo normal» en SPECS; o Windows + R → `msconfig` → Arranque → destildar «Arranque a prueba de errores»; o, en una consola de administrador, `bcdedit /deletevalue {current} safeboot`.
- ¿Quedó la entrada «SPECS OPTIMUS - Modo seguro»? Abrí SPECS como administrador en modo normal: la borra.

Dentro del modo seguro funcionan la información del equipo, almacenamiento y SMART (lo que responda), inicio automático, desinstalar programas (los MSI no), limpieza, archivos grandes, informe, apagar, reiniciar y volver al modo normal. No se inician widgets, contador de FPS, controlador de sensores, alertas, tareas programadas ni animaciones; speed test y controladores solo con red.

## Skins de escenas

**Buenos Aires de Noche**, **Glaciar Perito Moreno**, **Noche de Campeones**, **Velocidad 16-Bit**, **Aventura 8-Bit** y, desde la 3.3, nueve que reaccionan al uso de la PC:

- **Crónicas 16-Bit:** combate por turnos; la ventana azul muestra el uso y la temperatura de cada componente.
- **Última Noche:** una calle en ruinas; cuanto más trabaja la PC, más gente camina por la vereda.
- **Mansión de Medianoche:** una casa vista en corte, con sus habitantes, tormenta y velas que se apagan.
- **Cómic Pop:** una página de historieta de los sesenta que comenta cómo anda tu equipo.
- **Sala de Máquinas:** steampunk, con relojes de bronce que marcan los datos reales y la hora.
- **Complejo Subterráneo**, **Laboratorio Imposible**, **Reino de Tinta** y **Escritorio Libre**.

Son escenas originales dibujadas por código, salvo la página de **Cómic Pop**, una ilustración generada con IA (Canva) sobre la que el programa anima viñetas, onomatopeyas y globos. Se eligen en Apariencia y se detienen al minimizar. Con **Animar los fondos** (también en Apariencia) se dejan quietas; si no la tocás, se respeta «Mostrar animaciones en Windows».

## Línea de comandos

```powershell
SPECS.exe --energia-ahora apagar --aviso 60                 # apaga tras 60 s de aviso
SPECS.exe --energia-ahora reiniciar --aviso 120 --forzar    # cierra los programas a la fuerza
SPECS.exe --energia-ahora suspender --abrir-specs
SPECS.exe --energia-ahora modo-seguro-red                   # pide permiso de administrador
SPECS.exe --energia-cancelar                                # cancela avisos y lo programado con hora
```

Acciones: `apagar`, `apagar-completo`, `reiniciar`, `suspender`, `hibernar`, `cerrar-sesion`, `bloquear`, `apagar-pantalla`, `modo-seguro`, `modo-seguro-red`, `recuperacion`, `bios`. `--aviso` va de 10 a 3600 segundos.

## Compilar

Más detalle en [COMPILAR.md](COMPILAR.md).

Requiere el SDK de .NET 10 y NSIS.

```powershell
dotnet publish src/SPECS/SPECS.csproj -c Release -r win-x64 --self-contained true -o publish
copy src\SPECS\Assets\Fonts\OFL-fuentes.txt publish\
cd installer
makensis -DSRCDIR=..\publish SPECS.nsi   # → SPECS-OPTIMUS-3.3-Instalador.exe
```

## Probar

```powershell
dotnet run --project tests/energia        # reglas de programación, arranque y argumentos
dotnet run --project tests/actualizacion  # versiones nuevas: datos publicados, notas y cuándo actualizar
dotnet run --project tests/borrado        # Papelera, limpieza, salud de discos, modo juego y registros
dotnet run --project tests/diagnostico    # problemas de Windows y diagnóstico de red
dotnet run --project tests/historial      # historial y consumo por programa
dotnet run --project tests/privacidad     # informe sin datos personales y copia de preferencias
dotnet run --project tests/traducciones   # tabla de idiomas
python3 tests/contraste.py                # contraste de temas y skins
bash tests/escenas/ver.sh bench           # escenas de las skins (Linux con Wine)
# instalador en Wine (ver el encabezado del script):
bash tests/instalador/probar.sh --pub <publicación> --prefix <prefijo wine>
# ciclo completo en Wine, con una publicación hecha con -p:Pruebas=true y un prefijo descartable:
python3 tests/extremo/probar.py --pub <publicación> --prefix <prefijo wine> --display 94
```

`-p:Pruebas=true` compila una versión **solo para pruebas**: con la variable `SPECS_ENERGIA_PRUEBA` las acciones de energía solo se anotan en el registro, y con `SPECS_MODO_SEGURO` (1 o 2) se simula el modo seguro. Nunca entregar esa compilación. Sin ella, **apagar, reiniciar y modo seguro actúan de verdad**.

## Riesgo conocido

Un programa .NET que corre como administrador puede cargar un *perfilador* indicado por variables de entorno del usuario. Alguien que ya ejecute código en tu sesión podría aprovecharlo para ganar permisos a través de SPECS. Se acepta porque exige ese acceso previo, afecta a cualquier programa .NET, Microsoft no considera a UAC una barrera de seguridad y evitarlo pediría un lanzador nativo o un servicio. Los ganchos de arranque de .NET (`DOTNET_STARTUP_HOOKS`) sí están desactivados.

## Firma digital (opcional)

Para que Windows SmartScreen y Defender muestren menos advertencias, el programa y el instalador se pueden firmar con un certificado de firma de código (se compra a una autoridad certificadora, por ejemplo Certum, Sectigo o DigiCert).

1. Instalá el Windows SDK (trae `signtool.exe`) y configurá `SPECS_PFX` y `SPECS_PFX_PASS` con la ruta y la contraseña del certificado.
2. Firmá el programa: `installer\firmar.cmd publish\SPECS.exe`
3. Generá el instalador firmado: `makensis -DSIGNCMD="firmar.cmd" -DSRCDIR=..\publish SPECS.nsi`

## Cómo se hizo

SPECS OPTIMUS es un proyecto de **Dj Sonic**, basado en [SPECS — System Insight](https://github.com/unupunct/SPECS) de unupunct. Las ideas y la dirección de esta edición son de Dj Sonic: define las funciones y el diseño, y toma las decisiones.

Se desarrolla con **programación asistida por IA**: Claude, de Anthropic, trabaja como asistente de programación y, bajo esa dirección, escribe código, pruebas y documentación. La ilustración de la skin Cómic Pop se generó con IA (Canva).

Desde la 3.1, cada versión pasa antes de publicarse por pruebas automáticas (apagado programado, instalador, traducciones, contraste, actualizaciones y, desde la 3.3, borrado, historial, diagnóstico y privacidad) y por revisiones de código y de seguridad, también asistidas por IA. Las pruebas están en `tests/`.

**Revisión humana del código:** [sawady](https://github.com/sawady), programador, revisó el código fuente de distintas versiones. Su aporte fue la revisión; no participó en la programación.

El código es abierto: cualquiera puede revisarlo, y lo que se encuentre se puede informar en [Issues](https://github.com/DjSonic01/SPECS-OPTIMUS/issues).

## Licencia

MIT ([LICENSE](LICENSE)) — Copyright (c) 2026 unupunct · Copyright (c) 2026 Dj Sonic (modificaciones)
