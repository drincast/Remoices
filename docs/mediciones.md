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

## Medidas con un móvil real

Todavía no hay.

## Cómo repetirlas

Con un móvil real: enciende el video, elige la calidad y espera 10 segundos. La app escribe una línea de medición cada
10 segundos en su registro (ver el README), con la calidad elegida.

Con el móvil simulado, y un video hecho con `ffmpeg`:

```bash
ffmpeg -f lavfi -i testsrc2=size=864x1920:rate=60:duration=4 -c:v libx264 -preset veryfast -tune zerolatency \
  -profile:v baseline -pix_fmt yuv420p -b:v 8M -g 600 \
  -x264-params sliced-threads=0 -f h264 prueba.h264
dotnet run -c Release --project tests/RemoteDevices.Benchmarks -- 864 1920 prueba.h264
dotnet run -c Release --project tests/RemoteDevices.Simulation -- server 5999 prueba.h264 864 1920
ANDROID_ADB_SERVER_PORT=5999 dotnet run -c Release --project src/RemoteDevices.Viewer
```

## Cómo se calcula el retraso

Cada imagen trae la hora del móvil en que se capturó, pero ese reloj no es el del PC. La app le pregunta la hora al
móvil varias veces por adb y mide cuánto tarda en contestar; con eso acota la diferencia entre los dos relojes. Ese
margen es el `±` que se muestra. El retraso termina cuando la app manda a dibujar la imagen: no incluye lo que tarden
la tarjeta gráfica y el monitor.
