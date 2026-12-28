# RemoteDevices

Visor de PC, para Windows y Linux, que muestra la pantalla de un Android conectado por USB.
No instala ninguna app en el móvil. En desarrollo: ver el plan y el seguimiento del proyecto.

## Compilar y probar

Hace falta el [SDK de .NET 10](https://dotnet.microsoft.com/download/dotnet/10.0).

```bash
dotnet build
dotnet test
dotnet run --project src/RemoteDevices.Viewer
```

## Estructura

| Carpeta | Contenido |
| --- | --- |
| `src/RemoteDevices.Core` | Rutas, versión y registro en archivo. Sin interfaz. |
| `src/RemoteDevices.Adb` | Cliente de adb: lista, comandos, copia de archivos y puertos. Sirve como librería suelta. |
| `src/RemoteDevices.Android` | Los móviles conectados: modelo, versión, permiso, cambios en vivo y captura de pantalla. |
| `src/RemoteDevices.Viewer` | La ventana (Avalonia, MVVM). |
| `eng/` | Creación de los paquetes. |
| `tests/` | Pruebas automáticas; la ventana se prueba sin pantalla. |
| `tests/RemoteDevices.Simulation` | Móvil simulado, para las pruebas y para usar la app sin un Android. |

El código está en inglés y los comentarios en español. La compilación trata las advertencias como errores.

## adb

La app habla con el móvil por medio de [adb](https://developer.android.com/tools/adb), de Google. Usa el que ya haya
en el PC. Si no hay, ofrece bajarlo de la página de Google; no lo baja sin que pulses el botón.

Las pruebas usan el adb instalado, en un puerto aparte, contra un móvil simulado. Sin adb, esas pruebas se omiten.

## Crear los paquetes

```bash
dotnet run eng/package.cs
```

Deja en `artifacts/` un zip para Windows y otro para Linux, con .NET incluido, las instrucciones de uso y el
repositorio completo en `remote-devices.bundle`.

## Usar la app con un móvil simulado

```bash
dotnet run --project tests/RemoteDevices.Simulation -- server 5999
ANDROID_ADB_SERVER_PORT=5999 dotnet run --project src/RemoteDevices.Viewer
```

En PowerShell, la segunda línea es `$env:ANDROID_ADB_SERVER_PORT=5999; dotnet run --project src/RemoteDevices.Viewer`.

## Registro de errores

- Windows: `%LOCALAPPDATA%\RemoteDevices\logs`
- Linux: `~/.local/share/RemoteDevices/logs`

## Ramas y versiones

- `main` solo recibe features terminadas, con sus pruebas en verde.
- Cada feature se desarrolla en su rama (`feature/F02-detect-devices`), entra con un commit de unión y deja una
  etiqueta (`F02`). Las ramas no se borran, así que siempre se puede volver a cualquier punto.

```bash
git log --oneline --graph --all   # ver la historia
git switch --detach F01           # mirar el proyecto como quedó en F01
git switch main                   # volver a lo último
```

## Licencia

[Apache 2.0](LICENSE). Componentes de terceros: [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
