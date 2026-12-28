# RemoteDevices (nombre provisional)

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
| `src/RemoteDevices.Viewer` | La ventana (Avalonia, MVVM). |
| `tests/` | Pruebas automáticas; la ventana se prueba sin pantalla. |
| `eng/` | Tareas del proyecto, como cambiar el nombre: `dotnet run eng/rename.cs -- NombreNuevo`. |

El código está en inglés y los comentarios en español. La compilación trata las advertencias como errores.

## Registro de errores

- Windows: `%LOCALAPPDATA%\RemoteDevices\logs`
- Linux: `~/.local/share/RemoteDevices/logs`

## Licencia

Por definir. Componentes de terceros: [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
