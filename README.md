# Remoices

Remoices muestra en el PC la pantalla de un móvil Android y deja manejarlo con el ratón y el teclado. Es para Windows y
Linux, y para conectar el móvil por cable USB no hay que instalarle ninguna app.

Con un segundo programa, el agente, también permite ver y manejar otro PC de la misma red, desde un PC o desde el móvil.

Es gratis y de código abierto. No necesita cuenta, no tiene anuncios y no pasa por ningún servidor: los equipos se conectan
directamente entre sí.

![Ventana de Remoices con la lista de dispositivos, la imagen del móvil y los ajustes de video](docs/images/live-view.png)

*La imagen es de un móvil simulado, el que usan las pruebas. Con uno real, ahí se ve su pantalla.*

- [Qué está probado](#qué-está-probado)
- [Requisitos](#requisitos)
- [Cómo ejecutarla](#cómo-ejecutarla)
- [Guía básica](#guía-básica)
- [Seguridad](#seguridad)
- [Tecnologías](#tecnologías)
- [Cómo ayudar](#cómo-ayudar)
- [Lo que viene](ROADMAP.md)

## Qué está probado

La versión actual es la 0.19.3 y el proyecto sigue en desarrollo. **La conexión por cable USB funciona. La conexión por Wi-Fi está
implementada, pero todavía no se ha probado en dispositivos reales.**

| Función | Estado |
| --- | --- |
| Ver el móvil **por cable USB** y manejarlo con el ratón y el teclado, con ñ y tildes | **Funciona**, probado en un móvil real |
| Sonido del móvil en los parlantes del PC, por cable | **Funciona**, probado en un móvil real |
| Grabar video con sonido y girar la pantalla, por cable | **Funciona**, probado en un móvil real |
| Portapapeles compartido y enviar archivos al móvil, por cable | **Funciona**, probado en un móvil real |
| Instalar un APK desde el PC, por cable | Implementado, sin probar en un móvil real |
| Conectar el móvil **por Wi-Fi** | Implementado, sin probar en dispositivos reales |
| Ver y manejar otro PC, con portapapeles y archivos | Implementado, sin probar entre dos PC reales |
| App Android: manejar el PC desde el móvil, y compartir la pantalla del móvil sin cable | Implementado, sin probar en un móvil real |

Las pruebas reales se hicieron en un PC con Windows 10 y un Samsung con Android 13. En Linux, la app se ha probado solo con
pantallas virtuales. Todo lo de la tabla tiene además pruebas automáticas, con un móvil simulado o con los dos programas
conectados entre sí.

Si la usas con otro móvil u otro sistema, [cuéntanos cómo te fue](#cómo-ayudar). Lo que falta y lo que se quiere incluir en próximas
versiones está en [Lo que viene](ROADMAP.md).

## Requisitos

| Para | Hace falta |
| --- | --- |
| El PC | Windows 10 o más nuevo, o un Linux con escritorio. De 64 bits (x64) |
| El móvil por cable | Un cable USB de datos y la depuración USB activada. Solo se ha probado con Android 13; scrcpy, que hace la captura, pide Android 5 o más nuevo |
| El móvil por Wi-Fi | Android 11 o más nuevo, en la misma red que el PC |
| Oír el móvil en el PC | Android 11 o más nuevo |
| Manejar otro PC | Los dos en la misma red. Si es un Linux: Ubuntu 22.04, Debian 12, Fedora 35 o más nuevos |
| La app Android | Android 8 o más nuevo. Para escribir en el móvil desde el PC, Android 13 |

Para hablar con el móvil, la app usa [adb](https://developer.android.com/tools/adb), la herramienta oficial de Google. Si no la
tienes, la app ofrece descargarla.

## Cómo ejecutarla

### Con un paquete ya compilado

Es lo más fácil, porque no hay que instalar nada. Mira si hay un paquete para tu sistema en la sección *Releases* de este
repositorio. Si todavía no hay ninguno, usa el código, como se explica más abajo.

1. Descarga el zip de Windows o el de Linux, y extráelo entero.
2. Abre el programa:
   - **Windows:** `Remoices.exe`. No está firmado, así que Windows puede avisar. En ese aviso: *Más información* >
     *Ejecutar de todas formas*.
   - **Linux:** `./Remoices`. Si dice «permiso denegado», ejecuta antes `chmod +x Remoices`.

Dentro va también `README.txt`, con la guía de uso completa.

### Desde el código

Hacen falta [git](https://git-scm.com) y el [SDK de .NET 10](https://dotnet.microsoft.com/download/dotnet/10.0). La dirección para
clonar está en el botón *Code* o *Clonar* de esta página.

```bash
git clone <dirección de este repositorio> remoices
cd remoices
dotnet run eng/fetch-dependencies.cs
dotnet run --project src/Remoices.Viewer
```

La tercera línea solo hace falta la primera vez: baja FFmpeg y scrcpy-server de sus publicaciones oficiales y comprueba que
estén intactos. La primera compilación tarda un poco más que las siguientes.

El agente, que solo se usa para manejar otro PC, se abre allí así:

```bash
dotnet run --project src/Remoices.Agent
```

### Sin un móvil a mano

El repositorio trae un móvil simulado, y con él no hace falta ni tener adb. En una terminal:

```bash
dotnet run --project tests/Remoices.Simulation -- server 5999
```

Y en otra:

```bash
ANDROID_ADB_SERVER_PORT=5999 dotnet run --project src/Remoices.Viewer
```

En PowerShell, la segunda es `$env:ANDROID_ADB_SERVER_PORT=5999; dotnet run --project src/Remoices.Viewer`.

## Guía básica

### 1. Prepara el móvil, una sola vez

1. Abre *Ajustes* > *Acerca del teléfono* y toca 7 veces *Número de compilación*. En Samsung está dentro de *Información de
   software*.
2. En *Opciones para desarrolladores*, activa *Depuración por USB*. Ese menú está en *Ajustes* > *Sistema*, y en Samsung al
   final de *Ajustes*.

### 2. Conéctalo por cable

1. Abre Remoices. Si dice «Falta adb», pulsa **Bajar adb de Google**.
2. Conecta el móvil por USB y desbloquéalo.
3. Acepta en el móvil el aviso *¿Permitir depuración por USB?*
4. Cuando aparezca en la lista como «Listo», elígelo y pulsa **Ver en vivo**.

### 3. Úsalo

| Para | Haz esto en el PC |
| --- | --- |
| Tocar, mantener pulsado o deslizar | Clic, clic sostenido o arrastrar. La rueda sube y baja |
| Escribir | Haz clic en la imagen y usa el teclado, con acentos y ñ |
| Ir atrás | **Atrás**, la tecla Esc o clic derecho |
| Ir al inicio | **Inicio** o el botón central del ratón |
| Copiar y pegar entre los dos | Copia en uno y pega en el otro. Se apaga con **Compartir portapapeles** |
| Enviar un archivo | Suéltalo sobre la ventana. Queda en Descargas del móvil |
| Instalar una app | Suelta el archivo `.apk`. Pregunta antes de instalar |
| Grabar | **Grabar video**. Queda en *Videos* > *Remoices*. Si giras el móvil, la grabación sigue en otro archivo |
| Guardar una imagen | **Capturar pantalla** y después **Guardar imagen…** |

Si el video va a saltos, baja la resolución o la calidad, a la derecha de la imagen.

### Conectar el móvil por Wi-Fi

*Implementado, sin probar en dispositivos reales.*

1. En el móvil, abre *Opciones para desarrolladores* > *Depuración inalámbrica*, actívala y entra.
2. Toca la opción de vincular con un código y deja abierta esa ventana.
3. En Remoices, pulsa **Conectar por Wi-Fi…**, escribe el código y pulsa **Emparejar y conectar**. La dirección
   suele aparecer sola; si no, cópiala del móvil.

Las siguientes veces basta con activar la depuración inalámbrica.

### Ver y manejar otro PC

*Implementado, sin probar entre dos PC reales.*

1. En el otro PC abre el agente: `Remoices.Agent`, en la carpeta `agente` del paquete.
2. Pulsa allí **Emparejar un equipo…**. Muestra su dirección y un código que dura 2 minutos.
3. En este PC pulsa **Agregar un equipo…**, escribe los dos y pulsa **Emparejar**. Después, **Conectar**.

Los dos programas tienen que ser de la misma versión. Si Windows pregunta si el agente puede usar la red, acepta solo en redes
privadas.

### La app Android

*Implementada, sin probar en un móvil real.*

Permite manejar el PC desde el móvil, y también compartir la pantalla del móvil sin cable ni depuración USB. Por ahora hay que
[compilarla](docs/development.md#compilarla) y [firmarla](docs/development.md#firmarla).

### Si el móvil no aparece

- Usa un cable de datos, porque algunos solo cargan.
- **Windows:** puede faltar el [controlador USB de la marca](https://developer.android.com/studio/run/oem-usb).
- **Ubuntu o Debian:** `sudo apt install android-sdk-platform-tools-common`, y vuelve a conectar el cable.
- **Xiaomi, Redmi y POCO:** si se ve la pantalla pero no responde, activa también *Depuración USB (ajustes de seguridad)*.

La [guía completa](docs/user-guide.txt) explica cada función, el cortafuegos y Linux con Wayland.

## Seguridad

- Un PC con permiso puede ver y manejar el móvil entero. Activa la depuración USB o inalámbrica solo mientras la uses, y la
  inalámbrica solo en redes de confianza.
- La grabación guarda todo lo que sale en la pantalla, también contraseñas y mensajes.
- La conexión entre equipos va cifrada, y solo entran los que se emparejaron con el código. No abras su puerto a internet.
- El registro de errores se queda en tu PC y no guarda lo que escribes ni lo que copias.

## Tecnologías

Remoices está escrita en C# con .NET 10, y su app Android en Kotlin. Se apoya en estos proyectos de código abierto:

| Proyecto | Para qué se usa | Licencia |
| --- | --- | --- |
| [.NET](https://github.com/dotnet/runtime) | La plataforma de los programas de PC | MIT |
| [Avalonia](https://github.com/AvaloniaUI/Avalonia) | La interfaz en Windows y Linux. Dibuja con [SkiaSharp](https://github.com/mono/SkiaSharp) | MIT |
| [scrcpy](https://github.com/Genymobile/scrcpy) | Su servidor captura la pantalla y el sonido dentro del móvil, y recibe el ratón y el teclado | Apache 2.0 |
| [FFmpeg](https://ffmpeg.org) | Decodifica el video y el sonido. Se llama con [FFmpeg.AutoGen](https://github.com/Ruslan-B/FFmpeg.AutoGen) | LGPL |
| [SDL](https://github.com/libsdl-org/SDL) | Reproduce el sonido. Se llama con [SDL3-CS](https://github.com/ppy/SDL3-CS) | zlib |
| [OpenH264](https://github.com/cisco/openh264) | El agente comprime con él la pantalla del PC | BSD |
| [Bouncy Castle](https://www.bouncycastle.org) ([C#](https://github.com/bcgit/bc-csharp), [Java](https://github.com/bcgit/bc-java)) | El cifrado y el emparejamiento entre equipos | MIT |
| [CommunityToolkit.Mvvm](https://github.com/CommunityToolkit/dotnet) | Une la interfaz con la lógica | MIT |
| [Tmds.DBus](https://github.com/tmds/Tmds.DBus) | Habla con el escritorio en Linux | MIT |
| [Kotlin](https://github.com/JetBrains/kotlin) | El lenguaje de la app Android | Apache 2.0 |
| [Inter](https://github.com/rsms/inter) | La tipografía | SIL OFL 1.1 |

En Linux, el agente usa además [GTK](https://www.gtk.org) y [PipeWire](https://pipewire.org), que ya vienen con casi todos los
escritorios. Las pruebas usan [xUnit](https://github.com/xunit/xunit) y [JUnit](https://github.com/junit-team/junit-framework).

La lista completa, con versiones y licencias, está en [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md). Remoices es un proyecto
independiente: ninguno de estos proyectos lo respalda ni lo mantiene.

## Cómo ayudar

Lo que más ayuda ahora es que la pruebes y cuentes qué pasó, también si todo funcionó. Abre un *issue* en este repositorio con:

- El sistema del PC, y la marca, el modelo y la versión de Android del móvil.
- Si lo conectaste por cable USB o por Wi-Fi.
- Qué hiciste, qué esperabas y qué pasó.
- Si hubo un error, la parte del registro donde sale. Está en `%LOCALAPPDATA%\Remoices\logs` en Windows y en
  `~/.local/share/Remoices/logs` en Linux.

Los *issues* son públicos. Antes de enviar una captura o el registro, revisa que no haya nada personal: notificaciones, nombres,
direcciones de red o el número de serie del móvil.

Para trabajar en el código, empieza por la [guía de desarrollo](docs/development.md): cómo compilar y probar, la estructura y
las decisiones de diseño. También están [el protocolo](docs/protocol.md) y las [mediciones](docs/measurements.md).

## Licencia

[Apache 2.0](LICENSE).
