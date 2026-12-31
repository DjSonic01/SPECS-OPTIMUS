[English](README.md) · **Español**

# SPECS OPTIMUS 3.4 — Diagnóstico y Optimización del Sistema

<img src="docs/img/logo.png" alt="Logo de SPECS OPTIMUS" width="180" align="right">

Programa para Windows, de código abierto, que muestra qué tiene tu PC y cómo está funcionando, y te ayuda a mantenerla en forma: medidores en vivo, temperaturas, salud de los discos, limpieza, apagado programado y 42 skins. Está en español, inglés y portugués.

SPECS OPTIMUS es un proyecto gratuito y sin fines de lucro, hecho por afición y compartido como código abierto.

Es una edición de [SPECS — System Insight](https://github.com/unupunct/SPECS) (MIT), de unupunct.

**[Descargar](https://github.com/DjSonic01/SPECS-OPTIMUS/releases/latest)** · [Capturas](#capturas) · [Funciones](#funciones) · [Skins](#temas-y-skins) · [Qué cambió](HISTORIAL.md)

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

Capturas de la versión 3.4 con un equipo de ejemplo. Tocá una imagen para verla en grande.

## Funciones

### Conocer tu PC
- **Panel** con medidores en vivo de procesador, memoria, placa de video, temperatura y puntaje. Se puede ordenar y ocultar lo que no uses.
- **Hardware:** procesador, placa madre, memoria, gráficos, almacenamiento con salud SMART, sensores, red, USB, audio y controladores.
- **Puntaje del sistema** con recomendaciones, y **pruebas de rendimiento** de disco, procesador y memoria.
- **Antes y después:** guarda cómo está tu PC antes de un cambio (un controlador, un componente, una limpieza) y después compara temperaturas, rendimiento y espacio.
- **Informes** en HTML, PDF, TXT, CSV y JSON, con la opción de ocultar tus datos personales.

### Seguir cómo anda
- **Monitor en vivo:** procesador núcleo por núcleo, memoria, discos, red y placa de video con la temperatura de cada zona.
- **Consumo por programa:** qué está usando el procesador, la memoria, el disco, la placa de video y la red.
- **Historial** de hasta un año de uso, temperaturas, salud de los discos y batería, con un **resumen de cada mes** en palabras simples.
- **Alertas** de temperatura, espacio libre y salud de los discos, y una **campana** con los últimos avisos.
- **Problemas de Windows:** pantallazos azules, apagados inesperados, discos y programas que se cierran, explicados y con pasos para probar.
- **Red:** prueba de velocidad con Cloudflare y diagnóstico que marca los cortes y dice en qué tramo parece estar la falla.

### Cuidarla y optimizarla
- **Limpieza** de archivos temporales, cachés y navegadores, a mano o programada.
- **Archivos grandes y duplicados**, espacio en disco y liberación de memoria.
- **Inicio automático:** qué arranca con Windows, con una casilla para activarlo o desactivarlo.
- **Desinstalador** que después busca los restos y los respalda antes de borrarlos.
- **Controladores:** antigüedad, sitio oficial y actualización desde Windows Update, con punto de restauración.

### Juegos
- **Contador de FPS** sobre el juego, con tiempo de cuadro, 1 % más bajo, uso y temperaturas, e historial de partidas.
- **Modo juego:** al abrir un juego pasa a máximo rendimiento, puede cerrar los programas que elijas y al terminar vuelve a tu plan de energía.
- **Perfiles** de Juego, Trabajo y Noche, y los que crees vos: cambian skin, acento, widgets, contador de FPS, alertas y energía de una vez. Se activan a mano, por horario o al abrir un juego.

### Automatizar
- **[Apagado programado](#apagado-programado)** a una hora, en un rato, en días fijos o cuando pase algo, con cuenta regresiva y contraseña opcional.
- **[Modo seguro](#modo-seguro)** de una sola vez, y **mantener despierto** el equipo.

### A tu gusto
- **[42 skins](#temas-y-skins)** y 7 temas, además de un editor para armar el tuyo; favoritas, buscador y cambio automático según la hora.
- **Widgets** de escritorio: varios a la vez, en 11 estilos.
- **Menú** que se puede angostar, con secciones que se pliegan, y búsqueda con Ctrl+F.
- **Bandeja del sistema**, atajos de teclado e inicio con Windows.
- **Español, inglés y portugués de Brasil.** Se elige al instalar o en Configuración.

<details>
<summary><b>Detalles que conviene saber</b></summary>

- **Permisos:** funciona sin ser administrador, pero la temperatura del procesador, el contador de FPS, la red por programa y parte de la limpieza lo necesitan. Hay un botón para reabrirlo con permisos.
- **Temperatura del procesador:** usa el controlador PawnIO, que se instala aparte. Si no se puede instalar, SPECS OPTIMUS la lee de **Core Temp** mientras esté abierto. El botón «¿No se instala? Ver alternativa» explica las dos opciones.
- **Zonas de la placa de video:** cada marca y modelo informa datos distintos (chip, punto caliente, memoria, reguladores de voltaje). Si alguno falta, el programa lo aclara. Con placa dedicada, los gráficos integrados se ocultan; se cambia en Configuración.
- **Consumo por programa:** junta los procesos de un mismo programa. «Disco» cuenta todo lo que lee y escribe. No cierra programas: abre el Administrador de tareas.
- **Historial:** guarda un dato por minuto mientras SPECS OPTIMUS está abierto, en `%LOCALAPPDATA%\SPECS\historial`. Se apaga o se borra en Configuración.
- **Problemas de Windows:** solo lee lo que Windows anotó en los últimos 30 o 90 días. Las causas son orientativas.
- **Diagnóstico de red:** prueba 1, 10 o 60 minutos contra tu router, 1.1.1.1 (Cloudflare) y tu servidor DNS, y guarda un informe para el proveedor.
- **Prueba de velocidad:** solo se conecta cuando la iniciás. Si Cloudflare la rechaza, ofrece hacerla en su sitio.
- **Borrado:** los archivos van a la Papelera; lo que no entra no se borra sin preguntar. El registro y las tareas se respaldan en `%APPDATA%\SPECS\respaldos`.
- **Copia de preferencias:** un archivo `.specsoptimus` con apariencia, perfiles, widgets, FPS, alertas y atajos. No lleva datos del equipo ni nada que haga actuar al programa.
- **Skins y consumo:** en Apariencia, «Medir el consumo» compara cuánto gasta cada una en tu equipo.
- **Traducciones:** están en `src/SPECS/Assets/Lang/strings.tsv` (español, inglés, portugués). Para corregir una alcanza con editar ese archivo.

</details>

## Privacidad

- Todo queda en tu PC: SPECS OPTIMUS no tiene cuentas, publicidad ni estadísticas de uso.
- Se conecta a internet en estos casos: para ver en GitHub si hay una versión nueva (se puede apagar), para bajarla, y cuando iniciás la prueba de velocidad, el diagnóstico de red o la búsqueda de controladores.
- «Reportar un problema» arma el texto, te lo muestra completo y abre GitHub para que lo envíes vos.

## Descarga

Los instaladores están en [publicaciones del repositorio](https://github.com/DjSonic01/SPECS-OPTIMUS/releases). Windows 10 u 11 de 64 bits.

- **Versión recomendada: 3.4.**
- Desde la **3.2** se actualiza sin salir del programa. Las anteriores (**3.1**, **3.0** y **2.9**) no tienen actualizaciones automáticas: hay que instalar la nueva a mano, y se conservan las preferencias.

## Actualizaciones

SPECS OPTIMUS busca una versión nueva al abrirse y cada 6 horas. Si la hay, aparece una ventana chica con las novedades y cuatro opciones: **Actualizar ahora**, **Ver novedades**, **Más tarde** u **Omitir esta versión**.

En **Configuración → Actualizaciones** se elige entre no buscar, solo avisar (de fábrica), descargar y preguntar, o actualizar automáticamente. El botón **«Buscar actualizaciones»** consulta en el momento. Antes de instalar se comprueba el archivo; el instalador conserva idioma, accesos directos y preferencias y, si algo falla, queda la versión que ya estaba.

Qué cambió en cada versión: [HISTORIAL.md](HISTORIAL.md)

## Apagado programado

- **Acciones:** apagar (con inicio rápido, si está activo), apagar por completo, reiniciar, suspender, hibernar, cerrar sesión, bloquear, apagar la pantalla, reiniciar en modo seguro (con o sin red), al menú de recuperación o a la BIOS/UEFI. Suspender e hibernar aparecen solo si el equipo los admite.
- **Cuándo:** en un rato, a una hora, días fijos o cuando pase algo: sin usar teclado ni mouse, procesador o red tranquilos, se cierra un programa, batería baja o temperatura alta. Las condiciones se combinan (todas o cualquiera) y tienen que sostenerse el tiempo elegido.
- **Aviso:** antes de actuar aparece una cuenta regresiva para **cancelar**, **posponer** 5, 15 o 30 minutos o hacerlo ya.
- **Trabajo sin guardar:** un programa con cambios sin guardar puede frenar el apagado. «Forzar el cierre de programas» (apagado por defecto) lo evita, pero **se pierde lo no guardado**.
- Lo programado a una hora funciona con SPECS cerrado (Programador de tareas de Windows); si se pasó la hora, no se ejecuta después. **Las condiciones necesitan SPECS abierto**, aunque sea en la bandeja.
- **Contraseña opcional** (apagada de fábrica): si la activás, SPECS OPTIMUS la pide para programar, cambiar o quitar un apagado y, si querés, también para cancelar la cuenta regresiva. Evita cambios hechos desde el programa; no reemplaza a la contraseña de Windows: un administrador, o alguien con experiencia que use tu misma cuenta, puede quitarla.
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

## Temas y skins

**7 temas:** Medianoche, Grafito, Claro, Océano, Retro Neón, Bosque y Alto contraste, más un editor para armar el tuyo con imagen de fondo.

**42 skins**, 31 de ellas animadas:

| Categoría | Skins |
| --- | --- |
| Juegos | Biblioteca de Juegos\*, Crónicas 16-Bit\*, Última Noche\*, Mansión de Medianoche\*, Complejo Subterráneo\*, Laboratorio Imposible\*, Reino de Tinta\*, Velocidad 16-Bit, Aventura 8-Bit, Arcade 16 bits, Negro 16-BIT, 8-Bit Rojo y Crema, 8-Bit Gris, 32-Bit Gris |
| Cómic | Cómic Pop\*, Cómic Clásico\*, Cómic Moderno\* |
| PC y técnica | Equipo Verde\*, Equipo Rojo\*, Sala de Máquinas\*, Escritorio Libre\*, Terminal hacker, Gamer RGB |
| Argentina | Buenos Aires de Noche, Glaciar Perito Moreno, Noche de Campeones |
| DJ | DJ Neón, DJ Neón Negro, DJ Neón Láser, DJ Neón Vinilo, DJ Neón Pulso |
| Ciudades y neón | City Pop Atardecer, Tokio Neón Nocturno, Ciudad Pixel Nocturna, Atardecer Miami |
| Clásicos | Escritorio Clásico 98, Escritorio Clásico XP, Frutiger Aero Acuático, Frutiger Aero Naturaleza, Frutiger Aero Aurora |
| Mar | Ciudad Abisal, Fosa Bioluminiscente |

\* **Reaccionan a tu PC.** En Equipo Verde y Equipo Rojo los ventiladores giran según el uso real; en Última Noche, cuanto más trabaja la PC, más zombis andan por la calle; en los cómics, los personajes comentan cómo viene el uso del equipo.

Las animaciones se detienen al minimizar. Con **Animar los fondos**, en Apariencia, se dejan quietas; si no la tocás, se respeta «Mostrar animaciones en Windows». Son escenas originales dibujadas por código, salvo las páginas de los tres cómics, que son ilustraciones generadas con IA (Canva) sobre las que el programa anima viñetas, onomatopeyas y globos.

## Para desarrolladores

Cada cambio se compila y se prueba solo en GitHub, sobre Windows: [Compilar](https://github.com/DjSonic01/SPECS-OPTIMUS/actions).

<details>
<summary><b>Línea de comandos, compilar, probar, firma digital y riesgo conocido</b></summary>

### Línea de comandos

```powershell
SPECS.exe --energia-ahora apagar --aviso 60                 # apaga tras 60 s de aviso
SPECS.exe --energia-ahora reiniciar --aviso 120 --forzar    # cierra los programas a la fuerza
SPECS.exe --energia-ahora suspender --abrir-specs
SPECS.exe --energia-ahora modo-seguro-red                   # pide permiso de administrador
SPECS.exe --energia-cancelar                                # cancela avisos y lo programado con hora
```

Acciones: `apagar`, `apagar-completo`, `reiniciar`, `suspender`, `hibernar`, `cerrar-sesion`, `bloquear`, `apagar-pantalla`, `modo-seguro`, `modo-seguro-red`, `recuperacion`, `bios`. `--aviso` va de 10 a 3600 segundos.

### Compilar

Más detalle en [COMPILAR.md](COMPILAR.md).

Requiere el SDK de .NET 10 y NSIS.

```powershell
dotnet publish src/SPECS/SPECS.csproj -c Release -r win-x64 --self-contained true -o publish
copy src\SPECS\Assets\Fonts\OFL-fuentes.txt publish\
cd installer
makensis -DSRCDIR=..\publish SPECS.nsi   # → SPECS-OPTIMUS-3.4-Instalador.exe
```

### Probar

```powershell
dotnet run --project tests/energia        # reglas de programación, arranque y argumentos
dotnet run --project tests/actualizacion  # versiones nuevas: datos publicados, notas y cuándo actualizar
dotnet run --project tests/borrado        # Papelera, limpieza, salud de discos, modo juego y registros
dotnet run --project tests/diagnostico    # problemas de Windows y diagnóstico de red
dotnet run --project tests/historial      # historial y consumo por programa
dotnet run --project tests/datos          # Panel, resumen del mes y antes y después
dotnet run --project tests/perfiles       # perfiles, favoritas y cambio de skin según la hora
dotnet run --project tests/skins          # escenas y consumo de las skins
dotnet run --project tests/ventana        # menú plegable y bienvenida
dotnet run --project tests/privacidad     # informe sin datos personales y copia de preferencias
dotnet run --project tests/traducciones   # tabla de idiomas
python3 tests/contraste.py                # contraste de temas y skins
python3 tests/silencio.py                 # ningún error se descarta sin explicación
bash tests/escenas/ver.sh bench           # escenas de las skins (Linux con Wine)
# instalador en Wine (ver el encabezado del script):
bash tests/instalador/probar.sh --pub <publicación> --prefix <prefijo wine>
# ciclo completo en Wine, con una publicación hecha con -p:Pruebas=true y un prefijo descartable:
python3 tests/extremo/probar.py --pub <publicación> --prefix <prefijo wine> --display 94
```

`-p:Pruebas=true` compila una versión **solo para pruebas**: con la variable `SPECS_ENERGIA_PRUEBA` las acciones de energía solo se anotan en el registro, y con `SPECS_MODO_SEGURO` (1 o 2) se simula el modo seguro. Nunca entregar esa compilación. Sin ella, **apagar, reiniciar y modo seguro actúan de verdad**.

### Firma digital (opcional)

Para que Windows SmartScreen y Defender muestren menos advertencias, el programa y el instalador se pueden firmar con un certificado de firma de código (se compra a una autoridad certificadora, por ejemplo Certum, Sectigo o DigiCert).

1. Instalá el Windows SDK (trae `signtool.exe`) y configurá `SPECS_PFX` y `SPECS_PFX_PASS` con la ruta y la contraseña del certificado.
2. Firmá el programa: `installer\firmar.cmd publish\SPECS.exe`
3. Generá el instalador firmado: `makensis -DSIGNCMD="firmar.cmd" -DSRCDIR=..\publish SPECS.nsi`

### Riesgo conocido

Un programa .NET que corre como administrador puede cargar un *perfilador* indicado por variables de entorno del usuario. Alguien que ya ejecute código en tu sesión podría aprovecharlo para ganar permisos a través de SPECS. Se acepta porque exige ese acceso previo, afecta a cualquier programa .NET, Microsoft no considera a UAC una barrera de seguridad y evitarlo pediría un lanzador nativo o un servicio. Los ganchos de arranque de .NET (`DOTNET_STARTUP_HOOKS`) sí están desactivados.

</details>

## Cómo se hizo

SPECS OPTIMUS es un proyecto de **Dj Sonic**, basado en [SPECS — System Insight](https://github.com/unupunct/SPECS) de unupunct. Las ideas y la dirección de esta edición son de Dj Sonic: define las funciones y el diseño, y toma las decisiones.

Se desarrolla con **programación asistida por IA**: Claude, de Anthropic, trabaja como asistente de programación y, bajo esa dirección, escribe código, pruebas y documentación. Las ilustraciones de los tres cómics se generaron con IA (Canva).

Cada versión pasa antes de publicarse por pruebas automáticas (apagado programado, instalador, traducciones, contraste, actualizaciones, borrado, historial, diagnóstico, privacidad, perfiles y skins) y por revisiones de código y de seguridad, también asistidas por IA. Las pruebas están en `tests/`.

**Revisión humana del código:** [sawady](https://github.com/sawady), programador, revisó el código fuente de distintas versiones. Su aporte fue la revisión; no participó en la programación.

El código es abierto: cualquiera puede revisarlo, y lo que se encuentre se puede informar en [Issues](https://github.com/DjSonic01/SPECS-OPTIMUS/issues).

## Licencia

MIT ([LICENSE](LICENSE)) — Copyright (c) 2026 unupunct · Copyright (c) 2026 Dj Sonic (modificaciones)
