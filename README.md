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
| `src/RemoteDevices.Viewer` | La ventana (Avalonia, MVVM). |
| `tests/` | Pruebas automáticas; la ventana se prueba sin pantalla. |

El código está en inglés y los comentarios en español. La compilación trata las advertencias como errores.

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
