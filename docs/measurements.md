# Mediciones

Sirven para comparar versiones entre sí: si un cambio empeora estos números en el mismo equipo, algo salió mal.

## Medida base de F05 (2026-12-28, versión 0.5.0)

**No es un móvil real.** Se midió con el móvil simulado del repositorio, que envía un video de prueba ya comprimido, y
en un servidor sin tarjeta gráfica. En un PC normal la ventana la dibuja la tarjeta gráfica, así que se espera que
gaste menos y dibuje más imágenes por segundo. El retraso real del cable, de la captura y del codificador del móvil no
está incluido: el simulado siempre finge 15 ms.

Equipo: Intel Xeon a 2,1 GHz, 4 núcleos, Ubuntu 24.04, sin tarjeta gráfica (dibujo por software).

### La app completa

Ventana de 1000×700, después de 10 segundos de video.

| Video simulado | Recibidas por segundo | Dibujadas por segundo | Mbps | Retraso estimado | De ese, en el PC | Procesador (los 4 núcleos) | Memoria |
| --- | --- | --- | --- | --- | --- | --- | --- |
| 1080×2400 | 60 | 31 | 7,9 | 40 ± 9 ms | 17 ms | 37 % | 277 MB |
| 864×1920 | 60 | 31 | 8,0 | 38 ± 9 ms | 14 ms | 34 % | 254 MB |
| 720×1600 | 60 | 32 | 8,1 | 39 ± 10 ms | 14 ms | 33 % | 238 MB |
| 864×1920 | 30 | 30 | 4,1 | 30 ± 9 ms | 6 ms | 29 % | 252 MB |

Medir encontró un defecto: el decodificador esperaba a la ventana en cada dibujo y el retraso crecía sin parar (2,8
segundos después de 10 de video). Se corrigió en esta versión y hay una prueba que lo vigila.

### Lo mismo después de F06 (versión 0.6.0)

El control del móvil no cambió el consumo: las diferencias son las normales entre una medida y otra.

| Video simulado | Recibidas por segundo | Dibujadas por segundo | Mbps | Retraso estimado | De ese, en el PC | Procesador (los 4 núcleos) | Memoria |
| --- | --- | --- | --- | --- | --- | --- | --- |
| 1080×2400 | 60 | 29 | 8,1 | 39 ± 9 ms | 15 ms | 35 % | 285 MB |
| 864×1920 | 60 | 30 | 8,1 | 36 ± 9 ms | 12 ms | 32 % | 263 MB |

### Lo mismo después de F11 (versión 0.11.0), con el sonido encendido

El sonido y la grabación no cambian el procesador más que lo normal entre una medida y otra. La memoria sube unos
15 a 25 MB sobre F05. El servidor no tiene tarjeta de sonido: el sonido se decodificó y se entregó entero a SDL, pero a un
archivo en lugar de un altavoz.

| Video simulado | Grabando | Dibujadas por segundo | Mbps | Retraso estimado | De ese, en el PC | Procesador (los 4 núcleos) | Memoria |
| --- | --- | --- | --- | --- | --- | --- | --- |
| 1080×2400 | No | 28 | 8,1 | 38 ± 9 ms | 14 ms | 34 % | 291 MB |
| 1080×2400 | Sí | 26 a 28 | 8,1 | 37 ± 9 ms | 13 ms | 34 a 37 % | 301 MB |
| 864×1920 | No | 28 | 8,1 | 36 ± 10 ms | 12 ms | 32 % | 268 MB |
| 864×1920 | Sí | 28 a 29 | 8,1 | 37 a 39 ± 10 ms | 13 a 15 ms | 32 a 33 % | 278 MB |

### Solo decodificar y convertir los colores, en un hilo

A 60 imágenes por segundo hay 16,7 ms para cada una.

| Video | Decodificar, promedio | Convertir, promedio |
| --- | --- | --- |
| 1080×2400 | 5,0 ms | 1,8 ms |
| 864×1920 | 4,2 ms | 1,3 ms |
| 720×1600 | 3,5 ms | 1,0 ms |

## El agente

### Comprimir la pantalla (F13, versión 0.13.0)

En el mismo servidor, con 4 hilos y una pantalla de 1920×1080. Es el tiempo de una imagen y lo que ocupa.

| Qué cambia en la pantalla | Tiempo | Tamaño |
| --- | --- | --- |
| Se escribe texto | 3,0 ms | 0,3 KB |
| Se desplaza una página | 5,9 ms | 42 KB |
| Cambia la página entera | 12,8 ms | 484 KB |
| Un video que ocupa parte de la pantalla | 5,4 ms | según el video |

A eso se suma pasar los colores a los del video: 1,6 ms. Una pantalla quieta no comprime ni envía nada.

### El agente de Windows dentro de Wine

**No es un Windows real.** Wine imita Windows en Linux, no tiene la copia rápida y suma lo suyo a la memoria. Sirve para
saber que funciona, no para saber cuánto gasta. Pantalla de 1280×800, con el visor en el mismo equipo.

| Pantalla | Imágenes por segundo | Mbps | Retraso de cada imagen | Procesador, de un núcleo |
| --- | --- | --- | --- | --- |
| Quieta | 0 | 0 | | 9 %, contando los primeros segundos, en los que copia más seguido |
| Una terminal con texto que corre | 24 a 26 | 9 a 13 | 10 ms | sin medir |

### El agente en Linux con X11 (F15, versión 0.15.0)

El programa tal como se entrega, con una pantalla virtual de 1920×1080 y el visor en el mismo equipo. En un PC de verdad la
copia de la pantalla puede tardar distinto, porque aquí no hay tarjeta gráfica.

| Estado | Imágenes por segundo | Mbps | Retraso de cada imagen | Procesador, de un núcleo | Memoria |
| --- | --- | --- | --- | --- | --- |
| Sin nadie conectado | | | | 0 % | 91 MB, y 18 son solo suyos |
| Conectado, pantalla quieta | 0 | 0 | | 1 % | 144 MB, y 60 son solo suyos |
| Una terminal con texto que corre | 22 a 24 | 1,5 a 1,8 | 15 ms | 42 % | 161 MB, y 77 son solo suyos |

El resto de la memoria es sobre todo GTK, que se comparte con otros programas.

### El agente en Linux con Wayland (F16, versión 0.16.0)

El programa tal como se entrega, en GNOME 46 con una pantalla virtual de 1920×1080 y el visor en el mismo equipo. Tampoco hay
tarjeta gráfica. No incluye lo que gasten de más el escritorio y PipeWire por compartir la pantalla.

| Estado | Imágenes por segundo | Mbps | Retraso de cada imagen | Procesador, de un núcleo | Memoria |
| --- | --- | --- | --- | --- | --- |
| Sin nadie conectado | | | | 0 % | 44 MB, y 10 son solo suyos |
| Conectado, pantalla quieta | 0 | 0 | | 0,7 % | 129 MB, y 55 son solo suyos |
| Una terminal con texto que corre | 23 a 26 | 7 a 10,5 | 15 a 17 ms | 35 % | 141 MB, y 67 son solo suyos |

### Portapapeles y archivos, y menos memoria (F17, versión 0.17.0)

En el mismo servidor y con el programa tal como se entrega. La pantalla de X11 es de 1280×800, más pequeña que la de F15, así
que las dos tablas no se comparan directamente.

| Estado, en X11 | Procesador, de un núcleo | Memoria |
| --- | --- | --- |
| Sin nadie conectado | 0 % | 38 MB, y 8 son solo suyos |
| Conectado, pantalla quieta | 1 % | 70 MB, y 33 son solo suyos |
| Una terminal con texto que corre | 29 % | 74 MB, y 36 son solo suyos |
| Después de recibir un archivo de 300 MB | sin medir | 78 MB, y 40 son solo suyos |
| Al irse quien estaba conectado | 0 % | 43 MB, y 9 son solo suyos |

Dos cambios lo consiguen. Uno pone un tope de 4 MB a la memoria que .NET llena antes de limpiar: sin él, después de ese archivo
quedaban 168 MB solo suyos. El otro devuelve la memoria al sistema cuando se va quien estaba conectado: con Wayland, 17,5 MB
en vez de 70, medido después de varias conexiones seguidas.

El archivo de 300 MB tarda unos 2 segundos en el mismo equipo. Entre dos PC lo decide la red.

## La app para Android (F18 y F19, versión 0.19.0)

**Tampoco es un móvil real.** Es un Android 13 emulado en un servidor, sin aceleración y muchas veces más lento que un móvil, contra
el agente y el visor de Linux en una pantalla virtual. Sirve para saber que funciona, no para saber lo rápido que irá.

| Qué | Medida |
| --- | --- |
| Lo que ocupa el APK | 0,55 MB |
| Memoria de la app mientras comparte la pantalla | 32 MB |
| Memoria del visor mientras muestra ese móvil | 266 a 295 MB |
| Lo que se envía con la pantalla del móvil quieta | nada |

El emulador sirvió para encontrar fallos que las pruebas no ven. Un codificador lento acumulaba imágenes y el retraso crecía
hasta 21 segundos: ahora se le da la siguiente cuando devuelve las anteriores, y ahí se queda por debajo de 3. Al girar el móvil la
imagen podía quedarse de lado o parada. Ctrl y Alt de la barra no valían para un teclado físico. Y los iconos de la barra de estado
no se veían sobre el fondo claro.

## Medidas con un móvil real

Todavía no hay.

## Cómo repetirlas

Con un móvil real: enciende el video, elige la calidad y espera 10 segundos. La app escribe una línea de medición cada
10 segundos en su registro (ver la [guía de desarrollo](development.md#registro-de-errores)), con la calidad elegida.

Con el móvil simulado, y un video hecho con `ffmpeg`:

```bash
ffmpeg -f lavfi -i testsrc2=size=864x1920:rate=60:duration=4 -c:v libx264 -preset veryfast -tune zerolatency \
  -profile:v baseline -pix_fmt yuv420p -b:v 8M -g 600 \
  -x264-params sliced-threads=0 -f h264 prueba.h264
dotnet run -c Release --project tests/Remoices.Benchmarks -- 864 1920 prueba.h264
dotnet run -c Release --project tests/Remoices.Simulation -- server 5999 prueba.h264 864 1920
ANDROID_ADB_SERVER_PORT=5999 dotnet run -c Release --project src/Remoices.Viewer
```

## Cómo se calcula el retraso

Cada imagen trae la hora del móvil en que se capturó, pero ese reloj no es el del PC. La app le pregunta la hora al
móvil varias veces por adb y mide cuánto tarda en contestar; con eso acota la diferencia entre los dos relojes. Ese
margen es el `±` que se muestra. El retraso termina cuando la app manda a dibujar la imagen: no incluye lo que tarden
la tarjeta gráfica y el monitor.
