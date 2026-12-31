# Remoices

Visor de PC, para Windows y Linux, que muestra la pantalla de un Android y lo maneja con el ratón y el teclado, por USB o por Wi-Fi.
No instala ninguna app en el móvil. También se conecta a otro PC de la misma red, donde hay que abrir un programa pequeño:
el agente. A ese agente también se conecta una app Android, para manejar el PC desde el móvil. La misma app comparte la pantalla del móvil
con el visor sin depuración USB. En desarrollo: ver el plan y el seguimiento del proyecto.

## Compilar y probar

Hace falta el [SDK de .NET 10](https://dotnet.microsoft.com/download/dotnet/10.0).

```bash
dotnet run eng/fetch-dependencies.cs   # solo la primera vez: baja FFmpeg y scrcpy-server, y verifica su SHA-256
dotnet build
dotnet test
dotnet run --project src/Remoices.Viewer
dotnet run --project src/Remoices.Agent    # en el PC que se va a manejar
```

## Estructura

| Carpeta | Contenido |
| --- | --- |
| `src/Remoices.Core` | Rutas, versión, registro en archivo y consumo de la app. Sin interfaz. |
| `src/Remoices.Adb` | Cliente de adb: lista, comandos, copia de archivos, puertos y conexión por Wi-Fi. Sirve como librería suelta. |
| `src/Remoices.Android` | Los móviles conectados: modelo, versión, permiso, cambios en vivo, captura de pantalla, envío de archivos, instalación de apps, reloj y consumo. |
| `src/Remoices.Scrcpy` | Arranca scrcpy en el móvil, lee su video y su sonido, y le manda las órdenes. Sirve como librería suelta. |
| `src/Remoices.Video` | Decodifica el video y el sonido con FFmpeg, reproduce el sonido con SDL y graba la sesión en MP4. Lleva la cuenta del retraso. No sabe de dónde vienen el video ni el sonido. |
| `src/Remoices.Link` | Conexión cifrada entre dos PC: claves, emparejamiento con código y mensajes. La usan los dos lados. |
| `src/Remoices.Pc` | El lado del visor: se empareja y se conecta con el agente de otro PC. |
| `src/Remoices.ScreenEncoding` | Comprime la pantalla de un PC en H.264, con OpenH264. Solo lo usa el agente. |
| `src/Remoices.Agent.Core` | El lado del agente: a quién deja entrar, el aviso, el historial y lo que muestra su ventana. Sin nada propio de un sistema. |
| `src/Remoices.Agent.Windows`, `src/Remoices.Agent.Linux` | Lo que cambia de un sistema a otro. Las dos se compilan en cualquiera. |
| `src/Remoices.Agent` | El programa del agente. Solo une las partes. |
| `src/Remoices.Viewer` | La ventana del visor: vistas, dibujo, ratón, teclado y diálogos. Es lo único que usa Avalonia. |
| `src/Remoices.Viewer.Core` | Lo que hace cada pantalla del visor (MVVM), sin librería de interfaz. Para cambiar Avalonia por otra se reescribe `Remoices.Viewer` y esto queda igual; lo que pide está en `Toolkit/IUiToolkit.cs`. |
| `android/link`, `android/pc` | Lo mismo que `Link` y `Pc`, en Kotlin, más los gestos y el teclado del móvil. No usan nada de Android, así que se prueban en un PC. |
| `android/phone` | El lado del móvil que comparte su pantalla: a quién deja entrar, el ritmo de la imagen y cómo el ratón se vuelve un dedo. Tampoco usa nada de Android. |
| `android/app` | La app Android: pantallas, video, captura, avisos y clave protegida. |
| `docs/` | [El protocolo](docs/protocol.md), las [mediciones](docs/measurements.md) y la [guía de uso](docs/user-guide.txt), que va en los paquetes como `README.txt`. |
| `eng/` | Descarga de dependencias y creación de los paquetes. |
| `tests/` | Pruebas automáticas; la ventana se prueba sin pantalla. |
| `tests/Remoices.Simulation` | Móvil simulado, para las pruebas y para usar la app sin un Android. |
| `tests/Remoices.Interop` | El agente y el visor de verdad, sin ventana, para que las pruebas de Kotlin hablen con ellos. |
| `tests/Remoices.Benchmarks` | Mide cuánto tarda este PC en mostrar cada fotograma. |

El código está en inglés y los comentarios en español. La compilación trata las advertencias como errores.

## adb

La app habla con el móvil por medio de [adb](https://developer.android.com/tools/adb), de Google. Usa el que ya haya
en el PC. Si no hay, ofrece bajarlo de la página de Google; no lo baja sin que pulses el botón.

adb busca emuladores en los puertos 5555 a 5585 de este PC y da por uno a cualquier programa que escuche ahí: queda «sin
conexión», y si el programa le corta, desaparece y vuelve cada pocos segundos. La lista pone esos aparte, en un grupo plegable
que espera 5 segundos antes de olvidar a uno, para que no parpadee. Un móvil sin respuesta sigue en la lista.

Las pruebas usan el adb instalado, en un puerto aparte, contra un móvil simulado. Sin adb, esas pruebas se omiten.

## Conexión por Wi-Fi

Usa la depuración inalámbrica de Android 11 o superior. El móvil muestra un código de seis cifras, se escribe en
«Conectar por Wi-Fi…» y desde entonces los dos se reconocen. El móvil y el PC tienen que estar en la misma red.

```text
WirelessViewModel ─> WirelessConnector ─> AdbWireless ─> servidor adb ─TLS─> móvil
   (el panel)         (empareja y busca)   (protocolo)
```

El móvil se empareja en un puerto y se conecta en otro. La app encuentra los dos por los anuncios de la red (mDNS) que
recoge adb. Si la red o esa versión de adb no los dejan pasar, se escriben a mano las direcciones que muestra el móvil.

**Riesgos.** Un PC emparejado puede ver y manejar el móvil entero mientras la depuración inalámbrica esté activa.

- Actívala solo en redes de confianza y apágala al terminar. En una red pública, usa el cable.
- Para retirar un PC, tócalo en la pantalla «Depuración inalámbrica» del móvil y elige olvidarlo.
- La app no ofrece el modo antiguo (`adb tcpip 5555`), que deja un puerto abierto y sin cifrar.
- El código no se guarda ni va al registro.

## Conexión con otro PC

En el PC que se va a manejar se abre el agente. Escucha en el puerto TCP 47821 solo mientras su ventana está abierta: no se
instala, no arranca con el sistema, no toca el cortafuegos y no pide permisos de administrador.

```text
visor: PcConnector ─> SecureChannel ══ TLS 1.3 ══> AgentHost ─> LinkSession ─> lo que ofrezca cada feature
```

**Cada PC tiene su clave.** Es una Ed25519 que se crea la primera vez y no sale de ese PC. En Windows se guarda protegida con
la cuenta de la persona (DPAPI); en Linux, en un archivo que solo ella puede leer. Los dos lados presentan un certificado
hecho con esa clave, y lo que vale es la huella: no hace falta ninguna autoridad ni internet.

**Emparejar.** El agente muestra un código de 8 cifras durante 2 minutos y con 3 intentos. Los dos lados demuestran que lo
saben con J-PAKE, sin enviarlo: quien escuche o se ponga en medio no aprende nada con lo que pruebe a solas. El acuerdo
queda atado a esa conexión TLS y a las dos huellas, así que alguien en medio tampoco puede reenviarlo.

**Conectar.** El agente solo atiende a las huellas emparejadas, y el visor solo habla con la que emparejó aunque otro PC use su
dirección. TLS detecta lo que se altere o se repita, y la conexión se cierra.

- Mientras alguien está conectado hay un aviso siempre encima, con «Cortar». Si el aviso no se puede mostrar, no entra nadie.
- «Olvidar» en el agente quita a un PC y lo desconecta en el momento.
- El historial guarda quién entró, cuándo y desde qué dirección. Nunca lo que se hizo.
- Un PC a la vez. Los que saludan y no se identifican se descartan pronto, y no pueden llenar la memoria.

La criptografía es de [BouncyCastle](https://www.bouncycastle.org): aquí no hay cifrado propio. Se usa su TLS y no el del
sistema para que sea el mismo en Windows y Linux, y para poder probar entero el camino cifrado en los dos.

**Riesgos.** Un PC emparejado puede entrar cuando quiera mientras el agente esté abierto. Quien ya controle uno de los dos PC,
con la cuenta de la persona, puede leer su clave. No está pensado para abrir ese puerto a internet.

## Ver otro PC

```text
agente: IScreenSource ─BGRA─> ScreenEncoder ─H.264─> FlowControl ══ TLS ══> PcScreen ─> VideoDecoder ─> PcView
```

- **Captura.** En Windows se usa la copia rápida (DXGI Desktop Duplication), que solo avisa cuando algo cambia. Si no está
  disponible, el agente pasa a GDI, que copia y compara, y gasta más.
- **Compresión.** Cada imagen se comprime con calidad fija, no con datos por segundo fijos: una pantalla quieta no envía nada, y
  un cambio grande sale nítido desde la primera imagen. H.264 guarda el color a la mitad de resolución, así que el texto de color
  sobre fondo de color pierde algo de definición.
- **Ritmo.** El visor confirma cada imagen y el agente no manda la siguiente si hay varias sin confirmar. En una red lenta
  bajan las imágenes por segundo en vez de crecer el retraso.
- **Puntero.** Viaja aparte, con su forma, y el visor lo dibuja encima. Moverlo no obliga a comprimir la pantalla.
- **«Imagen ligera»** manda la pantalla a la mitad de ancho y de alto.
- **Pantalla completa** oculta la lista y agranda la ventana. Se sale con la misma casilla.

Límites en Windows: la pantalla de bloqueo, la de inicio de sesión y el aviso que pide permisos de administrador están en un
escritorio aparte que Windows no deja copiar a un programa normal. El visor lo dice y sigue solo cuando se cierra. El video con
protección de copia sale en negro. HDR no se ha probado.

### En Linux

Con X11 la copia va por memoria compartida (XShm) y solo cuando el servidor avisa de un cambio (XDamage). El puntero se lee
aparte, igual que en Windows.

Con Wayland un programa no puede mirar la pantalla por su cuenta: se le pide al portal del escritorio (`xdg-desktop-portal`), que
pregunta a la persona. La imagen llega por PipeWire y el ratón y el teclado vuelven por el mismo permiso.

- **El permiso.** Se pide cuando alguien quiere ver, y se comparte entre la imagen y el manejo. Si la persona deja que se
  recuerde, el escritorio da una clave de un solo uso, que se guarda en un archivo que solo ella puede leer. Parar desde el
  escritorio borra esa clave. Un permiso solo para ver no se recuerda, para que la próxima vez se pueda elegir manejar.
- **Las pantallas.** El portal no dice cuáles hay hasta que hay permiso. Hasta entonces la lista tiene una.
- **Pantalla ampliada en GNOME.** Con ampliación por fracciones, GNOME no acepta posiciones del ratón más allá del tamaño
  ampliado y además las divide. `ScaledPointer` llega al lugar con una posición y un avance.
- **La memoria** de PipeWire se copia, no se comparte con la tarjeta gráfica. Es lo que más gasta, y queda para la optimización.

Se probó en GNOME 46 con pantallas virtuales. KDE y Sway usan el mismo portal, pero no se han probado; Sway solo deja ver.

## Manejar otro PC

```text
visor: PcPointerInput ─┐
       PcKeyboardInput ┴─> PcInput ══ TLS ══> InputFeature ─> IInputDevice (SendInput en Windows, XTEST en X11, portal en Wayland)
```

- **Ratón.** La posición viaja como parte de la pantalla, no en píxeles, así que da igual a qué tamaño se vea. Si se mueve más
  rápido de lo que hace falta, solo cuenta la última posición. Los botones y la rueda dicen siempre dónde fueron.
- **Texto.** Llega la letra ya hecha, con su acento, y por eso los dos teclados pueden ser de idiomas distintos. Las letras sin
  acento y los números se pulsan con su tecla, para los programas que miran la tecla y no el texto.
- **Combinaciones.** Ctrl y Alt con otra tecla, las flechas y las teclas F viajan como teclas. Las que se queda el PC de este lado,
  como la de Windows o Alt+Tab, están en botones.
- **Nada queda apretado.** Cada mensaje dice qué teclas se mantienen, y el agente suelta todo cuando el visor cambia de ventana,
  se desconecta o se corta la red.
- **Quien está conectado no puede emparejar otro PC.** El agente no muestra códigos mientras hay alguien dentro.
- Lo que se pulsa o se escribe no va nunca al registro, en ninguno de los dos lados.

En X11, lo que el teclado del otro PC no puede escribir se pone un momento en una tecla que no exista, y se quita al terminar. Todo
lo que pide un texto se pone antes de pulsar su primera tecla, y el teclado no vuelve a cambiar hasta 150 ms después de la última:
un programa que esté leyendo el teclado en ese momento no se entera del cambio, y el signo no saldría. Una tecla sostenida la
repite el sistema de allí, así que el agente la suelta si el visor calla segundo y medio.

En Wayland no se puede prestar una tecla: solo se escribe lo que tenga el teclado del otro PC, también con acentos en dos pasos.
Un teclado inglés sin teclas de acento deja fuera `á` o `¿`, y esas letras se saltan.

Límites en Windows: un programa normal no puede manejar una ventana que corre como administrador. Windows ignora las teclas sin
decirlo, así que el agente mira qué ventana está activa y el visor lo explica. Tampoco puede mandar Ctrl+Alt+Supr. Un juego que lea
las teclas físicas mientras se escribe puede no enterarse de una tecla sostenida, porque las letras llegan como texto.

## Compartir portapapeles y archivos con otro PC

```text
visor: PcClipboardViewModel ─> PcSharedClipboard ══ TLS ══> ClipboardFeature ─> IClipboardDevice
       PcTransferViewModel ──> PcFiles ───────────══ TLS ══> FileFeature ─────> ReceivedFolder
```

**Portapapeles.** Pasa en los dos sentidos, solo texto y hasta 1 MB, mientras el visor maneja el otro PC. En modo de solo mirar, o
sin la marca «Compartir portapapeles», no se lee ninguno de los dos. Lo de este PC se manda al volver a la ventana del visor. Puede
llevar contraseñas: por eso se puede apagar, y no va nunca al registro.

- En X11 el agente es el dueño de lo que se pega, así que al cerrarlo se pierde si el escritorio no tiene un gestor que lo guarde.
- En Wayland va por el portal y hace falta que la persona marque ese permiso. Uno guardado de antes no lo incluye: hay que cerrar
  el agente, borrar su archivo `permission` y volver a conectar.

**Archivos.** Del visor al agente se sueltan sobre la imagen. Del agente al visor se eligen allí, en el aviso, y este PC pregunta antes
de guardar. Los dos lados guardan en `Remoices`, dentro de Descargas.

- **El nombre que llega no se cree.** `SafeFileName` quita rutas, signos que un disco no admite y nombres reservados de Windows, y
  nada sale de esa carpeta.
- **Nunca se reemplaza nada.** Si ya existe queda como `foto (1).jpg`. Mientras llega tiene otro nombre, y si se corta se borra.
- **No llena el disco**: se rechaza lo que no deje 64 MB libres. Lo recibido no se abre ni se marca como ejecutable.
- **No frena la pantalla.** Va en trozos de 64 KB, con 512 KB sin confirmar como mucho.
- El historial dice que hubo archivos, sin sus nombres. Un archivo que ya se aceptó solo se detiene cortando la conexión.
- No se envían carpetas ni imágenes copiadas.

## La app Android

Ve y maneja un PC que tenga el agente abierto. Usa el mismo [protocolo](docs/protocol.md), el mismo emparejamiento y el mismo
cifrado que el visor de PC. Está en Kotlin, sin bibliotecas de interfaz: pesa poco y se puede revisar entera. Funciona desde
Android 8.

```text
dedos ───> TouchGestures ─┐                                    ┌─> VideoPlayer ─> MediaCodec ─> pantalla
teclado ─> RemoteText ────┴─> PcInput ══ TLS ══ agente ══ PcScreen ─> CursorView
```

| En el móvil | En el PC |
| --- | --- |
| Un toque, dos toques | Clic, doble clic |
| Dedo quieto y soltar | Clic derecho. También un toque con dos dedos |
| Dedo quieto y mover | Arrastrar |
| Mover un dedo | Mover el puntero, o la imagen si está ampliada |
| Dos dedos a la vez | Rueda |
| Pellizcar | Ampliar la imagen, hasta 8 veces |
| Tres dedos | Botón central |
| Ctrl, Alt, Mayús, Win | Un toque vale para la siguiente tecla. Otro la deja fija |

- **La clave** del móvil se guarda cifrada con otra que no sale del almacén de claves de Android, y no entra en las copias de seguridad.
- **El teclado** no recibe permiso para aprender lo que se escribe, pero es otra app: usa uno en el que confíes.
- **La conexión** dura mientras la pantalla del PC esté a la vista. Al salir de la app se corta.
- Para manejar un PC pide un solo permiso, el de usar la red, que Android da sin preguntar.
- No comparte el portapapeles ni recibe archivos.

### Compartir la pantalla del móvil

El móvil hace de agente, sin cable, sin depuración USB y sin opciones para desarrolladores.

```text
MediaProjection ─> ProjectedScreen ─GL─> MediaCodec ─> ScreenFeature ══ TLS ══ visor ══ InputFeature ─> Finger ─> HandsService
```

| Permiso | Para qué | Cuándo |
| --- | --- | --- |
| Capturar la pantalla | Ver el móvil | Android lo pregunta cada vez, y no se puede guardar |
| Notificaciones | El aviso con «Dejar de compartir» | Una vez. Sin él no se comparte |
| Accesibilidad | Tocar y escribir desde el PC | Opcional. Se enciende a mano en los ajustes de Android |

- **Accesibilidad** es un permiso fuerte: quien esté conectado puede tocar en cualquier app como si tuviera el móvil en la mano. La app
  no pide leer la pantalla ni recibir eventos (`canRetrieveWindowContent` está apagado), y fuera de una conexión no lo usa.
- **La captura** pasa por la tarjeta gráfica al codificador del móvil solo cuando toca mandar una imagen. Con la pantalla quieta no
  comprime ni envía nada, y sin nadie conectado ni siquiera copia.
- **La red.** Escucha solo mientras se comparte, y no atiende lo que llegue por la red de datos.
- **El código** sale en una ventana que Android no deja capturar. Mientras alguien mira no se puede emparejar a otro.

Límites: las ventanas protegidas, como las de los bancos, salen en negro. Escribir desde el PC necesita Android 13. Los Android más
nuevos dejan de compartir al bloquear el móvil. En los que dejan elegir una sola app, Remoices pide la pantalla entera: con
una sola, los toques no caerían en su sitio.

### Compilarla

Hacen falta un JDK 17 o superior y el [SDK de Android](https://developer.android.com/studio), con su licencia aceptada por quien
compila. Sin el SDK, `./gradlew test` compila y prueba todo menos la app.

```bash
dotnet build -c Release                      # el agente con el que hablan las pruebas
cd android
./gradlew test                               # protocolo, gestos, teclado y el móvil como agente
ANDROID_HOME=~/Android/Sdk ./gradlew :app:lintRelease :app:assembleRelease
```

### Firmarla

Android solo instala apps firmadas, y solo deja actualizar una si la firma es la misma. La clave es de quien publica: **no está en
este repositorio ni en los paquetes, y no debe estarlo nunca**. Se crea una sola vez, y conviene guardar copia fuera del PC: si se
pierde, no hay forma de actualizar la app a quien ya la tenga.

```bash
keytool -genkeypair -keystore ~/claves/remoices.jks -alias remoices -keyalg RSA -keysize 4096 -validity 10000

export REMOICES_KEYSTORE=~/claves/remoices.jks
export REMOICES_KEY_ALIAS=remoices
read -rs REMOICES_KEYSTORE_PASSWORD && export REMOICES_KEYSTORE_PASSWORD
./gradlew :app:assembleRelease               # app/build/outputs/apk/release/app-release.apk
```

Sin esas variables sale un APK sin firmar, que Android no instala. Para probar en un móvil propio sirve `:app:assembleDebug`, que
firma con una clave de prueba de ese PC.

## Pantalla en vivo

La app copia al móvil el programa de [scrcpy](https://github.com/Genymobile/scrcpy) (sin instalarlo), lo arranca por adb
y recibe la pantalla comprimida en H.264. Al apagar el video, ese programa termina y se borra solo.

```text
móvil: scrcpy-server ─adb─> ScrcpySession ─paquetes─> VideoDecoder ─imagen─> VideoSurface ─> ventana
```

La ventana guarda solo la última imagen. Si el PC no alcanza a dibujarlas todas, se salta algunas en vez de
acumular retraso. Cuando el móvil gira, el video cambia de tamaño y la ventana se ajusta sola.

### Manejar el móvil

| En el PC | En el móvil |
| --- | --- |
| Clic | Toque. Si lo mantienes, pulsación larga |
| Arrastrar | Deslizar |
| Rueda | Desplazar la lista que esté bajo el puntero |
| Clic derecho o Esc | Atrás. Si la pantalla está apagada, la enciende |
| Botón central | Inicio |
| Botones de abajo | Atrás, Inicio y Recientes |
| Teclado | Escribe donde esté el cursor, después de hacer clic en la imagen |
| Ctrl con una letra | La misma combinación en el móvil: Ctrl+A, Ctrl+C, Ctrl+X, Ctrl+Z… |
| Ctrl+V | Pega en el móvil lo que copiaste en el PC |

Con pantalla táctil en el PC, cada dedo es un dedo en el móvil.

```text
ventana ─ratón───> PointerInput ──toques─┐
        └teclado─> KeyboardInput ─texto──┴─> ScrcpyControl ─adb─> scrcpy-server ─> Android
```

Las órdenes van por una segunda conexión, así que no esperan al video. Si el ratón se mueve más rápido de lo que se
alcanza a enviar, solo cuenta la última posición. El móvil descarta un toque hecho sobre una imagen que ya giró.

**Acentos.** Windows o Linux arman cada letra según el teclado del PC, y al móvil llega la letra ya hecha. Android sabe
convertir en teclas el inglés, la ñ, la ç y las vocales con tilde, diéresis o circunflejo. Para lo que no tiene tecla,
como `¿ ¡ €` o un emoji, la app lo pega: funciona igual, pero cambia lo que hubiera en el portapapeles del móvil.

**Portapapeles.** Lo que se copia en el móvil queda copiado en el PC en ese momento. Al revés solo pasa con Ctrl+V: así
lo copiado en el PC no llega al móvil sin pedirlo. Solo viaja texto, hasta 256 KB. Como puede llevar contraseñas, se
apaga con «Compartir portapapeles», y entonces el móvil ni siquiera lo envía.

**Privacidad.** Lo que se escribe o se copia no va nunca al registro. El programa del móvil avisa qué carácter no
pudo escribir, y ese aviso se guarda sin el carácter.

Algunos móviles (sobre todo Xiaomi, Redmi y POCO) no dejan simular toques hasta activar «Depuración USB (ajustes de
seguridad)» y reiniciar. La app lo detecta y lo explica. Al empezar el video, la pantalla del móvil se enciende.

### Enviar archivos e instalar apps

Los archivos se sueltan sobre la ventana, o se eligen con «Enviar archivos…», y quedan en Descargas del móvil. No hace
falta tener el video encendido.

- **Nunca se reemplaza nada.** El contenido sube con un nombre temporal y solo al final toma el suyo, con `mv -n`. Si ya
  existe ese nombre queda como `foto (1).jpg`, y la app lo dice. Si se cancela o falla, el temporal se borra.
- **Un `.apk` no se copia: se instala, y siempre después de preguntar en la ventana.** Va directo al instalador de Android
  (`cmd package install -r`), que actualiza la app si ya estaba y conserva sus datos. Si Android la rechaza, se explica
  por qué. La pregunta desaparece si cambia el móvil elegido, para no instalar en otro.
- Las carpetas no se envían.

### Sonido y grabación

Con Android 11 o superior, el sonido del móvil sale por el PC y el móvil queda en silencio mientras el video está
encendido. Se apaga con «Oír el móvil en el PC». Si el móvil no deja capturarlo, o el PC no tiene altavoz, el video sigue
sin sonido y la app dice por qué. En Android 11 el móvil tiene que estar desbloqueado al empezar.

```text
              ┌─> VideoDecoder ─> ventana
ScrcpySession ┼─> AacDecoder ─> SoundQueue ─> SDL ─> altavoz
              └─> SessionRecorder ─> video.mp4
```

El sonido guarda una reserva corta (60 ms, y hasta 200 si la conexión va a saltos) para no cortarse. Como el reloj del
móvil y el del PC nunca van iguales, corrige la diferencia cambiando la velocidad hasta un 1 %, que no se nota.

«Grabar video» guarda lo que envía el móvil, tal como llega y sin volver a comprimirlo: casi no gasta procesador y no pierde
calidad. Los videos quedan en la carpeta `Remoices` dentro de Videos.

- Se graba todo lo que se vea en la pantalla del móvil, también contraseñas, mensajes y notificaciones.
- Al girar el móvil empieza otro archivo, porque un MP4 así tiene un solo tamaño de imagen. Lo mismo al cambiar la calidad.
- Mientras se graba, el archivo termina en `.mp4.part`. Toma su nombre al detener la grabación o cerrar la app. Si el PC
  se apaga de golpe, ese archivo no se puede abrir.
- La grabación se detiene sola, y queda guardada, si al disco le quedan menos de 200 MB.
- Nunca se reemplaza un video anterior.

### Calidad y mediciones

Se puede elegir la resolución, las imágenes por segundo y el bitrate. Con el video encendido, un cambio lo vuelve a
arrancar, porque el móvil solo acepta esas opciones al empezar. La app recuerda la última elección.

Debajo del video se ven las mediciones de cada segundo, y cada 10 segundos queda una en el registro. En
[docs/measurements.md](docs/measurements.md) están la medida base, cómo repetirla y cómo se calcula el retraso.

## Crear los paquetes

```bash
dotnet run eng/package.cs
```

Deja en `artifacts/` un zip para Windows y otro para Linux, con .NET incluido, las instrucciones de uso y el
repositorio completo en `remoices.bundle`. El agente va dentro, en la carpeta `agente`. Si están puestas `ANDROID_HOME` y las
variables para [firmar la app](#firmarla), deja también el APK.

La app Android lleva su propia versión, `AndroidVersion` en `Directory.Build.props`, y sube solo cuando cambia algo en `android/`.

El agente se compila con Native AOT, que da un programa más ligero, pero .NET solo sabe hacerlo para el sistema en el que
se compila. El del otro sistema sale como un solo archivo con .NET dentro: hace lo mismo, y pesa y gasta algo más. Para tener
los dos nativos hay que crear los paquetes una vez en cada sistema.

## Usar la app con un móvil simulado

```bash
dotnet run --project tests/Remoices.Simulation -- server 5999
ANDROID_ADB_SERVER_PORT=5999 dotnet run --project src/Remoices.Viewer
```

En la primera ventana, `r` gira el móvil simulado y `c texto` copia algo en él. Ahí también se ve cada orden que recibe,
incluido el texto que escribas. También anota los archivos y las apps que recibe, y envía
un tono de prueba como sonido. Hay un segundo móvil para conectar por Wi-Fi con el código 123456; `w` vuelve a abrir su
ventana del código.

En PowerShell, la segunda línea es `$env:ANDROID_ADB_SERVER_PORT=5999; dotnet run --project src/Remoices.Viewer`.

## Probar los dos programas en un mismo PC

```bash
dotnet run --project src/Remoices.Agent -- --port 47999 --data /tmp/agente
dotnet run --project src/Remoices.Viewer    # y agregar 127.0.0.1:47999
```

## Registro de errores

- Windows: `%LOCALAPPDATA%\Remoices\logs`
- Linux: `~/.local/share/Remoices/logs`

El agente guarda lo suyo, incluido el historial, en la carpeta `agent` que está al lado de `logs`.

Para ver qué pasa con el agente de Windows sin tener un Windows sirve Wine, con sus límites: allí no existe la copia rápida, y
un clic no siempre pone delante la ventana de otro programa.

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
