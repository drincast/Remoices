# Componentes de terceros

Lista de lo que usa la app y su licencia. Se actualiza cada vez que entra o sale un componente.

| Componente | Versión | Licencia | Para qué |
| --- | --- | --- | --- |
| [Avalonia](https://github.com/AvaloniaUI/Avalonia) | 12.2.2 | MIT | Interfaz en Windows y Linux |
| [Inter](https://github.com/rsms/inter) (paquete Avalonia.Fonts.Inter) | 12.2.2 | SIL OFL 1.1 | Tipografía |
| [CommunityToolkit.Mvvm](https://github.com/CommunityToolkit/dotnet) | 8.4.2 | MIT | Modelos de vista |
| [Microsoft.Extensions.Logging.Abstractions](https://github.com/dotnet/dotnet) | 10.0.16 | MIT | Registro de errores |

No viene con la app, la baja el usuario si la necesita: [Android SDK Platform-Tools](https://developer.android.com/tools/releases/platform-tools)
(adb) 37.0.4, de Google, bajo los términos del SDK de Android. Esos términos no permiten redistribuirla.

Solo para pruebas, no se entrega con la app: [xUnit](https://github.com/xunit/xunit) (Apache 2.0),
Microsoft.NET.Test.Sdk (MIT) y Avalonia.Headless (MIT).
