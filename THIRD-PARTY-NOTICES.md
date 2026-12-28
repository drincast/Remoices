# Componentes de terceros

Lista de lo que usa la app y su licencia. Se actualiza cada vez que entra o sale un componente.
Los textos completos están en [licenses/](licenses/) y viajan con cada paquete.

| Componente | Versión | Licencia | Para qué |
| --- | --- | --- | --- |
| [Avalonia](https://github.com/AvaloniaUI/Avalonia) | 12.2.2 | MIT | Interfaz en Windows y Linux |
| [Inter](https://github.com/rsms/inter) (paquete Avalonia.Fonts.Inter) | 12.2.2 | SIL OFL 1.1 | Tipografía |
| [CommunityToolkit.Mvvm](https://github.com/CommunityToolkit/dotnet) | 8.4.2 | MIT | Modelos de vista |
| [Microsoft.Extensions.Logging.Abstractions](https://github.com/dotnet/dotnet) | 10.0.16 | MIT | Registro de errores |
| [.NET](https://github.com/dotnet/runtime) | 10 | MIT | Viene dentro del paquete, para no tener que instalarlo |
| [SkiaSharp](https://github.com/mono/SkiaSharp) y Skia | 3.119.4 | MIT y BSD | Dibujo de la interfaz |
| [HarfBuzzSharp](https://github.com/mono/SkiaSharp) y HarfBuzz | 8.3.1.3 | MIT | Texto de la interfaz |
| [ANGLE](https://chromium.googlesource.com/angle/angle) | 2.1.27548 | BSD | Gráficos en Windows |
| [Tmds.DBus.Protocol](https://github.com/tmds/Tmds.DBus) | 0.94.1 | MIT | Escritorio en Linux |
| [MicroCom](https://github.com/kekekeks/MicroCom) | 0.11.7 | MIT | Llamadas a Windows |

No viene con la app, la baja el usuario si la necesita: [Android SDK Platform-Tools](https://developer.android.com/tools/releases/platform-tools)
(adb) 37.0.4, de Google, bajo los términos del SDK de Android. Esos términos no permiten redistribuirla.

Solo para pruebas, no se entrega con la app: [xUnit](https://github.com/xunit/xunit) (Apache 2.0),
Microsoft.NET.Test.Sdk (MIT) y Avalonia.Headless (MIT).
