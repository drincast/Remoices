# Componentes de terceros

Lista de lo que usan la app y el agente, y su licencia. Se actualiza cada vez que entra o sale un componente.
Los textos completos están en [licenses/](licenses/) y viajan con cada paquete.

| Componente | Versión | Licencia | Para qué |
| --- | --- | --- | --- |
| [Avalonia](https://github.com/AvaloniaUI/Avalonia) | 12.2.2 | MIT | Interfaz en Windows y Linux |
| [Inter](https://github.com/rsms/inter) (paquete Avalonia.Fonts.Inter) | 12.2.2 | SIL OFL 1.1 | Tipografía |
| [CommunityToolkit.Mvvm](https://github.com/CommunityToolkit/dotnet) | 8.4.2 | MIT | Modelos de vista |
| [BouncyCastle.Cryptography](https://github.com/bcgit/bc-csharp) | 2.7.0 | MIT | TLS 1.3 y emparejamiento entre dos PC |
| [Microsoft.Extensions.Logging.Abstractions](https://github.com/dotnet/dotnet) | 10.0.16 | MIT | Registro de errores |
| [.NET](https://github.com/dotnet/runtime) | 10 | MIT | Viene dentro del paquete, para no tener que instalarlo |
| [SkiaSharp](https://github.com/mono/SkiaSharp) y Skia | 3.119.4 | MIT y BSD | Dibujo de la interfaz |
| [HarfBuzzSharp](https://github.com/mono/SkiaSharp) y HarfBuzz | 8.3.1.3 | MIT | Texto de la interfaz |
| [ANGLE](https://chromium.googlesource.com/angle/angle) | 2.1.27548 | BSD | Gráficos en Windows |
| [Tmds.DBus.Protocol](https://github.com/tmds/Tmds.DBus) | 0.95.2 en el agente y 0.94.1 en el visor | MIT | Escritorio en Linux, y el permiso de Wayland en el agente |
| [scrcpy-server](https://github.com/Genymobile/scrcpy) | 5.1 | Apache 2.0 | Captura y comprime la pantalla dentro del móvil |
| [FFmpeg](https://ffmpeg.org) (avcodec, avutil, swresample) | 9.1 | LGPL 2.1 o posterior en Windows; LGPL 3 en Linux | Decodifica el video y el sonido |
| [dav1d](https://code.videolan.org/videolan/dav1d) (dentro de avcodec) | 1.5.5 en Windows | BSD de 2 cláusulas | Decodifica video AV1 |
| [OpenH264](https://github.com/cisco/openh264) | 2.6.0 | BSD de 2 cláusulas | El agente comprime la pantalla |
| [FFmpeg.AutoGen](https://github.com/Ruslan-B/FFmpeg.AutoGen) | 9.0.1.1 | MIT | Llamadas a FFmpeg desde C# |
| [SDL](https://github.com/libsdl-org/SDL) | 3.5.0 (b733aef) | zlib | Reproduce el sonido |
| [SDL3-CS](https://github.com/ppy/SDL3-CS) (paquete ppy.SDL3-CS, trae SDL compilada) | 2026.1217.0 | MIT | Llamadas a SDL desde C# |
| [MicroCom](https://github.com/kekekeks/MicroCom) | 0.11.7 | MIT | Llamadas a Windows |

La app Android es aparte y lleva solo esto. Sus textos están en [licenses/android/](licenses/android/) y van dentro del APK.

| Componente | Versión | Licencia | Para qué |
| --- | --- | --- | --- |
| [Biblioteca estándar de Kotlin](https://github.com/JetBrains/kotlin) | 2.5.0 | Apache 2.0 | El lenguaje de la app |
| [Bouncy Castle para Java](https://github.com/bcgit/bc-java) (bctls, bcpkix, bcutil, bcprov) | 1.87 | MIT | TLS 1.3 y emparejamiento |

## FFmpeg

Este programa usa librerías del proyecto FFmpeg bajo la licencia LGPL. No se modificaron. Son archivos sueltos en la
carpeta `native/`: se pueden cambiar por otra compilación compatible de FFmpeg 9 con los mismos nombres.

| Sistema | De dónde salen | Código fuente y forma de compilarlas |
| --- | --- | --- |
| Windows | [scrcpy 5.1 para Windows](https://github.com/Genymobile/scrcpy/releases/tag/v5.1) | [FFmpeg 9.1](https://ffmpeg.org/releases/ffmpeg-9.1.tar.xz), [scripts de scrcpy](https://github.com/Genymobile/scrcpy/tree/v5.1/app/deps) |
| Linux | [BtbN/FFmpeg-Builds, 2026-11-30, variante LGPL](https://github.com/BtbN/FFmpeg-Builds/releases/tag/autobuild-2026-11-30-12-45) | [FFmpeg b19b76de55](https://github.com/FFmpeg/FFmpeg/commit/b19b76de55), [scripts de BtbN](https://github.com/BtbN/FFmpeg-Builds) |

La compilación para Linux trae dentro otras librerías libres que la app no usa. Sus versiones y licencias están en los
scripts de BtbN.

## OpenH264

El agente comprime la pantalla en H.264 con OpenH264, de Cisco, sin modificar. Se compila de su código con
[eng/build-openh264.sh](eng/build-openh264.sh). No es el binario que Cisco publica, que tiene condiciones propias.

La licencia es la del código. H.264 tiene además patentes, según el país, y la licencia que paga Cisco cubre solo su propio
binario. Quien distribuya este programa a gran escala o lo venda debe revisar eso por su cuenta.

## Lo que no viene con la app

El agente para Linux usa GTK 3 (LGPL 2.1 o posterior) y PipeWire (MIT), que ya traen casi todos los escritorios. No se
redistribuyen.

Lo baja el usuario si lo necesita: [Android SDK Platform-Tools](https://developer.android.com/tools/releases/platform-tools)
(adb) 37.0.4, de Google, bajo los términos del SDK de Android. Esos términos no permiten redistribuirla.

Solo para pruebas, no se entrega con la app: [xUnit](https://github.com/xunit/xunit) (Apache 2.0),
Microsoft.NET.Test.Sdk (MIT), Avalonia.Headless (MIT) y [JUnit](https://github.com/junit-team/junit-framework) (EPL 2.0).

El repositorio incluye el [Gradle Wrapper](https://github.com/gradle/gradle) (Apache 2.0), que baja Gradle para compilar la app Android.
