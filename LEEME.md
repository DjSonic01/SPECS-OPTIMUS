# SPECS OPTIMUS 3.0 — Diagnóstico y Optimización del Sistema

Versión en español de [SPECS — System Insight](https://github.com/unupunct/SPECS) (MIT), con:

- Interfaz completamente traducida (pantallas, recomendaciones, atributos SMART, informes HTML/PDF/TXT/CSV).
- Panel nuevo con medidores circulares en vivo (CPU, RAM, GPU, temperatura y puntaje), donas de espacio en disco y tarjetas que llevan a cada sección.
- Monitor en vivo con gráfico combinado, mínimo/promedio/máximo, red y temperaturas; intervalo configurable y pausa.
- Puntaje del sistema con medidor y gráfico de radar.
- 7 temas (Medianoche, Grafito, Claro, Océano, Retro Neón, Bosque, Alto contraste) y 8 colores de acento, con preferencias guardadas.
- Menú agrupado y compactable, búsqueda con Ctrl+F, doble clic para copiar valores, botón "Ejecutar como administrador".
- Versión **instalable** (no portable): instalador NSIS con menú Inicio, escritorio y desinstalador.
- **Sistema → Windows → Inicio automático**: lista estilo Autoruns (registro Run, carpetas de Inicio y tareas programadas) con columnas Programa, Descripción, Publisher, Ruta de instalación y Última vez abierto; se activa o desactiva con una casilla, igual que el Administrador de tareas (no borra nada).
- **Sistema → Windows → Desinstalar programas**: abre el desinstalador original y después busca restos (carpetas, accesos directos, registro, inicio automático y tareas) con nivel de confianza. Los archivos van a la Papelera y el registro y las tareas se respaldan en `%APPDATA%\SPECS\respaldos` antes de borrarlos.
- Skins animadas nuevas: **Escritorio Clásico XP** y tres **Frutiger Aero** (Acuático, Naturaleza y Aurora).
- Skins animadas nuevas: tres variantes de **DJ Neón** (Láser, Vinilo y Pulso) y dos submarinas originales, **Ciudad Abisal** y **Fosa Bioluminiscente**.
- **Speed test** (Sistema → Red, pestaña «Speed test») con la red de Cloudflare: bajada, subida, latencia y jitter, latencia con la línea cargada (lo que se siente como lag al descargar), calificación para juegos, videollamadas, streaming y transmisiones, comparación con la velocidad contratada, avisos de Wi-Fi y de conexión de uso medido, prueba corta e historial. Sólo se conecta cuando la iniciás; si Cloudflare rechaza la prueba, ofrece abrir speed.cloudflare.com en el navegador.
- **Idiomas: español, inglés y portugués (Brasil).** El instalador pregunta el idioma y arranca marcado el que ya se usa en el programa (en una instalación nueva, el de Windows, o inglés si Windows está en otro idioma); después se cambia en **Configuración → Idioma**: al elegir otro, SPECS OPTIMUS ofrece reiniciarse y vuelve a abrirse en Configuración con todos los menús, ventanas, widget y bandeja en el idioma nuevo. Los textos están en `src/SPECS/Assets/Lang/strings.tsv` (columnas: español, inglés, portugués): para corregir o agregar una traducción alcanza con editar ese archivo. Si falta alguna, el programa la anota en `%LOCALAPPDATA%\SPECS\logs\traducciones-faltantes-xx.txt`.
- **Widget:** la hora se muestra como reloj (con fecha o reloj de agujas, nunca con barras) y el tamaño del texto se ajusta en general y por elemento.
- **Controladores → «Actualizar automáticamente»** (un botón por cada controlador): busca la versión nueva de ese controlador en Windows Update (API oficial de Microsoft) y, si existe, la descarga e instala creando antes un punto de restauración. Si no está en Windows Update, queda «Sitio de descarga».
- **Núcleos del procesador** (Panel, Monitor en vivo y widget), al estilo de SpeedFan: uso de cada núcleo y de cada hilo, y temperatura núcleo por núcleo en Intel (por CCD en AMD Ryzen). La temperatura necesita el driver PawnIO y abrir el programa como administrador; en el Panel aparece un aviso con un ícono para descargar el driver si falta. En el widget se activa con «Núcleos CPU».
- **Temperatura de la CPU sin PawnIO**: si el driver no se puede instalar (pasa en algunas notebooks), SPECS OPTIMUS lee la temperatura de cada núcleo desde **Core Temp** (gratuito, de ALCPU) mientras esté abierto, a través de su memoria compartida documentada. El botón «¿No se instala? Ver alternativa» del Panel (y «Opciones para la temperatura» en el Monitor en vivo y en Acerca de) abre una ventana con el estado del equipo, la descarga de PawnIO, el comando `winget install namazso.PawnIO -e` para instalarlo desde la terminal y la descarga de Core Temp portable (sin instalador).
- **Placa de video: temperatura por zona** (Monitor en vivo, Panel y widget), con GPU-Z como referencia: un mapa de la placa pinta cada zona según su temperatura (chip, punto caliente, memoria, reguladores de voltaje y más, según la marca y el modelo: NVIDIA, AMD Radeon o Intel Arc), con el máximo alcanzado, el uso de cada motor de la GPU (3D, video, copia…), ventilador, relojes, consumo y VRAM. Avisa qué no informa cada modelo (por ejemplo, el punto caliente bloqueado en las RTX 50). En los gráficos integrados se muestra sólo la temperatura general, y si hay placa dedicada se ocultan por defecto (su temperatura repite la del procesador); se pueden volver a mostrar desde Configuración o desde el Monitor en vivo. En el widget se activa con «Zonas GPU».

## Compilar

Requiere el SDK de .NET 8 y NSIS.

```powershell
dotnet publish src/SPECS/SPECS.csproj -c Release -r win-x64 --self-contained true -o publish
cd installer
makensis -DSRCDIR=..\publish SPECS.nsi   # → SPECS-OPTIMUS-3.0-Instalador.exe
```

Licencia MIT — © 2026 unupunct (original) · modificaciones © 2026 Dj Sonic (créditos).

## Firma digital (opcional)

Para que Windows SmartScreen y Defender muestren menos advertencias, el programa y el instalador se pueden firmar con un certificado de firma de código (se compra a una autoridad certificadora, por ejemplo Certum, Sectigo o DigiCert).

1. Instalá el Windows SDK (trae `signtool.exe`) y configurá `SPECS_PFX` y `SPECS_PFX_PASS` con la ruta y la contraseña del certificado.
2. Firmá el programa: `installer\firmar.cmd publish\SPECS.exe`
3. Generá el instalador firmado: `makensis -DSIGNCMD="firmar.cmd" -DSRCDIR=..\publish SPECS.nsi`
