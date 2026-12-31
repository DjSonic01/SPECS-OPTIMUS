[English](CHANGELOG.md) · **Español**

# Historial de versiones de SPECS OPTIMUS

SPECS OPTIMUS se basa en [SPECS — System Insight](https://github.com/unupunct/SPECS) de unupunct (licencia MIT). Hasta la 2.9 el programa se llamó SPECS, «Edición Dj Sonic».

## 3.4 — 31/12/2026

### Nuevo
- **Aviso de versión nueva en su propia ventana:** aparece al abrir el programa, con las novedades y las opciones de actualizar, verlas, dejarlo para más tarde u omitir esa versión.
- **Perfiles** de Juego, Trabajo y Noche, y los que crees vos: cambian skin, acento, widgets, contador de FPS, alertas y energía de una vez, a mano, por horario o al abrir un juego.
- **Resumen del mes** en palabras simples, dentro del Historial.
- **Antes y después** (Pruebas de rendimiento): compara cómo estaba y cómo quedó tu PC tras un cambio.
- **Panel a gusto:** elegí qué se ve y en qué orden.
- **Menú que se pliega:** un clic en GENERAL, HARDWARE, SISTEMA o HERRAMIENTAS esconde sus opciones. Se puede apagar en Configuración.
- **Contraseña opcional** para Apagado programado.
- **Bienvenida** de tres pasos en instalaciones nuevas.
- **Cinco skins animadas** (42 en total): Equipo Verde, Equipo Rojo, Biblioteca de Juegos, Cómic Clásico y Cómic Moderno.
- **Skins por categorías**, con buscador, favoritas y cambio automático según la hora.
- **Medir el consumo** de las skins, para saber cuánto gasta cada una en tu equipo.

### Mejoras
- El programa busca versiones nuevas al abrirse y cada 6 horas; antes, una vez por día.
- Más seguridad: las páginas web se abren sin permisos de administrador, la limpieza comprueba la ubicación real de cada archivo antes de borrarlo y la carpeta del programa queda protegida aunque se instale fuera de «Archivos de programa».
- Los errores internos que antes no dejaban rastro ahora se anotan en el registro.

### Corregido
- Última Noche y Mansión de Medianoche: los personajes ya no aparecen ni desaparecen en medio de la escena.
- En equipos lentos, las skins animadas ya no demoran la lectura de datos ni los avisos.
- En las skins de historieta, el botón de las opciones apagadas ahora se distingue.

## 3.3 — 30/12/2026

### Nuevo
- **Consumo por programa:** qué programa usa el procesador, la memoria, el disco, la placa de video y la red, con un aviso en palabras simples.
- **Historial:** uso y temperaturas de hoy, 7 días, 30 días o un año, con los programas que más usaban la PC en cada momento, y la salud de los discos y de la batería a lo largo del tiempo. Se guarda solo en tu PC.
- **Problemas** (Sistema → Windows): lo que Windows anotó sobre pantallazos azules, apagados inesperados, discos y programas que se cierran, explicado y con pasos para probar.
- **Diagnóstico de red** (Sistema → Red): prueba la conexión durante 1, 10 o 60 minutos, marca los cortes, dice en qué tramo parece estar la falla y guarda un informe.
- **Campana de avisos:** los últimos avisos quedan guardados y también se ven sin el ícono de la bandeja.
- **Informe para compartir:** opción para ocultar tus datos personales.
- **Copia de preferencias:** llevá tu configuración a otra PC.
- **Reportar un problema**, en Acerca de: muestra el texto exacto antes de abrir GitHub.
- **Nueve skins animadas que reaccionan al uso de la PC** (37 en total): Crónicas 16-Bit, Última Noche, Mansión de Medianoche, Cómic Pop, Sala de Máquinas, Complejo Subterráneo, Laboratorio Imposible, Reino de Tinta y Escritorio Libre.

### Mejoras
- Borrado más seguro: lo que no entra en la Papelera no se borra sin preguntar, la limpieza no toca una carpeta temporal mal configurada y no marca duplicados de programas.
- Menos consumo cuando la ventana está cerrada o minimizada.
- Los registros del programa se renuevan solos y no crecen sin límite.
- Base actualizada a .NET 10.

### Corregido
- Avisos de salud de los discos: dos discos iguales ya no se confunden y una caída lenta también avisa.
- El plan de energía vuelve al original aunque el programa se cierre de golpe durante el modo juego.

## 3.2 — 28/12/2026

### Nuevo
- Aviso de versiones nuevas con sus novedades.
- Botón «Buscar actualizaciones» en Configuración.
- Actualización desde el programa, en tres modos: solo avisar, descargar y preguntar, o automática.
- Enlace al repositorio de SPECS OPTIMUS y derechos de autor en «Acerca de».
- Historial de versiones.

### Mejoras
- El instalador no deja una versión a medias: si algo falla, queda la que ya estaba.

## 3.1 — 26/12/2026

### Nuevo
- Apagado programado: apagar, reiniciar, suspender y más, en un rato, a una hora, en días fijos o cuando se cumplan condiciones, con aviso para cancelar o posponer.
- Mantener el equipo despierto e historial de apagados.
- Accesos de apagado en la bandeja y en el widget, y línea de comandos.
- Reinicio en modo seguro para un solo arranque, con o sin red.
- SPECS OPTIMUS funciona dentro del modo seguro, con funciones limitadas.
- Cinco skins animadas: Buenos Aires de Noche, Glaciar Perito Moreno, Noche de Campeones, Velocidad 16-Bit y Aventura 8-Bit (28 en total).

### Mejoras
- Foco de teclado visible en todas las skins y avisos para lectores de pantalla en las funciones nuevas.
- Opción «Animar los fondos» para dejar quietas las skins animadas.

### Correcciones
- El programa ya no puede arrancar dos veces con Windows.
- El registro ya no se llena de avisos de sensores lentos.

## 3.0 — 19/12/2026

### Nuevo
- El programa pasa a llamarse SPECS OPTIMUS, con ícono nuevo.
- Idiomas: español, inglés y portugués (Brasil), a elegir al instalar o en Configuración.
- Gestor de inicio automático de Windows.
- Desinstalador de programas con búsqueda de restos y respaldo.
- Speed test con la red de Cloudflare, con calificación según el uso e historial.
- Actualización automática de controladores desde Windows Update, con punto de restauración.
- Uso y temperatura por núcleo del procesador.
- Temperatura de la placa de video por zona, sobre un mapa de la placa.
- Lectura de la temperatura del procesador desde Core Temp cuando no se puede instalar PawnIO.
- Varios widgets de escritorio a la vez y reloj de agujas.
- Editor de temas con imagen de fondo.
- Skins animadas: Escritorio Clásico XP, tres Frutiger Aero, tres variantes de DJ Neón y dos submarinas (23 skins en total).
- Alertas, modo juego, limpieza programada y buscador de archivos grandes y duplicados.
- Historial de partidas del contador de FPS y de las pruebas de rendimiento.
- Aviso opcional de versiones nuevas, escribiendo el repositorio a mano.

### Mejoras
- Al actualizar desde las versiones 2.x se conservan las preferencias.

## 2.9 — 15/12/2026

### Nuevo
- Orden a mano de los elementos del widget, arrastrando o con flechas.
- Opciones para apagar por separado los sensores, la velocidad de red y la actividad de discos.

### Mejoras
- El monitoreo en vivo exige menos al equipo.
- Las skins animadas se detienen con la ventana minimizada u oculta.
- El contador de FPS escucha solo los eventos que necesita.

### Correcciones
- Al abrir, se cierra la sesión de medición de FPS que hubiera quedado abierta.
- El uso de la placa de video leído de los contadores de Windows ya no queda en cero.

## 2.8 — 15/12/2026

### Nuevo
- Contador de FPS superpuesto sobre los juegos, configurable, con el atajo Ctrl + Shift + F y acceso en la bandeja.
- Inicio con Windows mediante el Programador de tareas, también con permisos de administrador.
- Aviso en la bandeja cuando el programa arranca con Windows.

### Mejoras
- El widget siempre vuelve como quedó en la sesión anterior.
- Los fondos de las skins de ciudad se dibujan más nítidos.
- Si una parte del equipo no se puede leer, el resto se muestra igual.

### Correcciones
- Las preferencias ya se guardan cuando la posición del widget no está definida.
- «Ejecutar como administrador» ya no cierra el programa sin volver a abrirlo.
- Un mismo error ya no muestra varios cuadros de aviso.

## 2.7 — 14/12/2026

### Nuevo
- Optimización del sistema: limpieza de archivos y navegadores, espacio en disco y memoria RAM.
- Sección Widget propia, con cinco formas nuevas de mostrar los datos.
- Uso de disco por unidad, en el programa y en el widget, con orden por letra, tamaño o salud.
- 15 fuentes más, y fuente propia para los menús, las partes del widget y los nombres del equipo y del usuario.
- Skins City Pop Atardecer, Tokio Neón Nocturno y Ciudad Pixel Nocturna.

## 2.6 — sin fecha registrada

### Nuevo
- Personalización del widget: límites, bloqueo, agarradera, permanencia y restauración.
- Tres skins nuevas.

## 2.5 — sin fecha registrada

### Nuevo
- Temperatura del procesador.
- Gráficos y tamaño en el widget.
- Sección Configuración.
- Ícono propio.
- Skin 16-BIT.
- Transparencia general.

## 2.0 a 2.4 — sin fecha registrada

### Nuevo
- Interfaz en español.
- Rediseño con gráficos y temas.
- Instalador.
- Cinco skins: DJ Neón, Arcade 16 bits, Terminal, Gamer RGB y Atardecer Miami.
- Widget flotante de escritorio.
