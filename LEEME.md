# SPECS 2.0 — Diagnóstico del sistema · Edición Dj Sonic

Versión en español de [SPECS — System Insight](https://github.com/unupunct/SPECS) (MIT), con:

- Interfaz completamente traducida (pantallas, recomendaciones, atributos SMART, informes HTML/PDF/TXT/CSV).
- Panel nuevo con medidores circulares en vivo (CPU, RAM, GPU, temperatura y puntaje), donas de espacio en disco y tarjetas que llevan a cada sección.
- Monitor en vivo con gráfico combinado, mínimo/promedio/máximo, red y temperaturas; intervalo configurable y pausa.
- Puntaje del sistema con medidor y gráfico de radar.
- 7 temas (Medianoche, Grafito, Claro, Océano, Retro Neón, Bosque, Alto contraste) y 8 colores de acento, con preferencias guardadas.
- Menú agrupado y compactable, búsqueda con Ctrl+F, doble clic para copiar valores, botón "Ejecutar como administrador".
- Versión **instalable** (no portable): instalador NSIS con menú Inicio, escritorio y desinstalador.

## Compilar

Requiere el SDK de .NET 8 y NSIS.

```powershell
dotnet publish src/SPECS/SPECS.csproj -c Release -r win-x64 --self-contained true -o publish
cd installer
makensis -DSRCDIR=..\publish SPECS.nsi   # → SPECS-2.0-Instalador-DjSonic.exe
```

Licencia MIT — © 2026 unupunct (original) · modificaciones © 2026 Dj Sonic.
