Remoices {version}
===============

Muestra en el PC la pantalla de un Android, por USB o por Wi-Fi, con su sonido, y deja manejarlo
y grabarlo desde el PC. No instala ninguna app en el móvil.

También se conecta a otro PC de la misma red. Eso está en "OTRO PC", más abajo. Y con la app para
Android, el móvil maneja un PC: está en "MANEJAR EL PC DESDE EL MÓVIL". Esa app también deja ver
el móvil sin cable: "VER EL MÓVIL EN EL PC SIN CABLE NI DEPURACIÓN USB".


QUÉ PUEDES PROBAR Y QUÉ HACE FALTA

   Los pasos de cada cosa están más abajo, en la sección que se indica.

   Con un PC y el móvil por cable (secciones 1 a 4):
   F01  Abrir la app. En Windows y en Linux se ve igual.
   F02  Conectar el móvil: aparece en la lista con su modelo y su versión de Android.
   F03  "Capturar pantalla" y "Guardar imagen".
   F04  "Ver en vivo". Gira el móvil: la imagen gira también.
   F05  Cambiar resolución, fluidez y calidad, y mirar las mediciones de debajo del video.
   F06  Ratón: tocar, deslizar y rueda.
   F07  Teclado: escribir con acentos y ñ. Botones Atrás, Inicio y Recientes.
   F08  Copiar en un lado y pegar en el otro.
   F09  Lo mismo sin cable, con "Conectar por Wi-Fi...". Android 11 o más nuevo.
   F10  Soltar una foto sobre la ventana. Soltar un .apk: vale el de Remoices.
   F11  Oír el móvil en el PC (Android 11 o más nuevo) y "Grabar video".

   Con dos PC en la misma red ("OTRO PC"):
   F12  Emparejar con el código, "Cortar" y el historial.
   F13  Ver un PC con Windows.
   F14  Manejar un PC con Windows.
   F15  Ver y manejar un Linux con sesión X11.
   F16  Ver y manejar un Linux con sesión Wayland. Probado en GNOME.
   F17  Copiar y pegar, y enviar archivos, entre los dos PC.
   Si solo tienes un PC, puedes abrir los dos programas en él y agregar la dirección 127.0.0.1. Sirve para
   F12 y para ver la imagen, pero no para manejar: el ratón actuaría sobre la misma pantalla.

   Con un PC y el móvil en la misma red Wi-Fi, y el APK instalado:
   F18  Manejar el PC desde el móvil ("MANEJAR EL PC DESDE EL MÓVIL"). Android 8 o más nuevo.
   F19  Ver el móvil en el PC sin cable ("VER EL MÓVIL EN EL PC SIN CABLE NI DEPURACIÓN USB").
        Para escribir en el móvil desde el PC, Android 13 o más nuevo.


1. PREPARAR EL MÓVIL (una sola vez, Android 13)

   a. Abre Ajustes > Acerca del teléfono y toca 7 veces "Número de compilación".
      En Samsung está dentro de "Información de software".
   b. Vuelve a Ajustes > Sistema > Opciones para desarrolladores.
      En Samsung están al final de Ajustes.
   c. Activa "Depuración por USB".


2. ABRIR LA APP

   Windows: extrae todo el zip y abre Remoices.exe.
            La app no está firmada todavía, así que Windows puede avisar.
            En ese aviso: "Más información" > "Ejecutar de todas formas".

   Linux:   extrae todo el zip y ejecuta ./Remoices
            Si dice "permiso denegado": chmod +x Remoices


3. CONECTAR

   a. Si la app dice "Falta adb", pulsa "Bajar adb de Google".
      Es la herramienta oficial para hablar con el móvil. Queda solo en la carpeta de la app.
   b. Conecta el móvil por USB y desbloquéalo.
   c. Acepta en el móvil el aviso "¿Permitir depuración por USB?".
   d. El móvil aparece en la lista como "Listo".

   Sin cable, por Wi-Fi (Android 11 o superior, con el PC y el móvil en la misma red):

   a. En el móvil: Opciones para desarrolladores > "Depuración inalámbrica". Actívala y entra.
   b. Toca la opción de vincular con un código, y deja abierta esa ventana.
   c. En la app: "Conectar por Wi-Fi...". Escribe el código. La dirección suele aparecer sola; si
      no, cópiala de la ventana del móvil.
   Las siguientes veces basta con activar la depuración inalámbrica.

   Si Windows pregunta si permite que adb use la red, acepta solo en redes privadas: lo usa para
   encontrar el móvil.
   SEGURIDAD: un PC emparejado puede manejar el móvil entero. Usa esto en tu casa u otra red de
   confianza, y apaga la depuración inalámbrica al terminar.
   Si el video va a saltos por Wi-Fi, baja la resolución o la calidad.


4. USAR

   Ver en vivo:       muestra la pantalla del móvil en movimiento. Gira sola si giras el móvil.
                      Al empezar, la pantalla del móvil se enciende.
   Ratón:             clic para tocar, clic sostenido para una pulsación larga, arrastrar para
                      deslizar y la rueda para subir y bajar.
   Teclado:           haz clic en la imagen y escribe, con acentos y ñ. Ctrl con una letra hace lo
                      mismo que en el móvil. Los signos ¿ ¡ € y los emojis se pegan, y eso cambia
                      lo que hubiera en el portapapeles del móvil.
   Copiar y pegar:    lo que copies en el móvil queda copiado en el PC, y Ctrl+V pega en el móvil
                      lo que copiaste en el PC. Eso incluye contraseñas, si las copias: se apaga
                      con "Compartir portapapeles", a la derecha de la imagen.
   Enviar archivos:   suéltalos sobre la ventana, o usa "Enviar archivos...". Quedan en Descargas del
                      móvil. Si ya hay uno con ese nombre, se conservan los dos.
   Instalar una app:  suelta el archivo .apk. La app pregunta antes de instalar. Instala solo apps de
                      un origen en el que confíes. En Xiaomi, Redmi y POCO suele hacer falta activar
                      "Instalar vía USB" en Opciones para desarrolladores.
   Sonido:            el sonido del móvil sale por el PC, y el móvil queda en silencio mientras el
                      video está encendido. Se apaga con "Oír el móvil en el PC". Algunas apps no
                      dejan capturar su sonido.
   Grabar video:      guarda lo que se ve y se oye, en Videos > Remoices. Pulsa "Detener
                      grabación" para terminar. Si giras el móvil, sigue en otro archivo.
                      CUIDADO: graba todo lo que salga en la pantalla, también contraseñas y mensajes.
   Botones:           Atrás, Inicio y Recientes están debajo de la imagen. Atrás también es Esc o
                      clic derecho, e Inicio es el botón central del ratón.
   Capturar pantalla: toma una imagen en el tamaño real del móvil.
   Guardar imagen:    guarda la última captura como PNG.

   Resolución:        tamaño del video. Más pequeño gasta menos.
   Fluidez:           imágenes por segundo, como máximo.
   Calidad:           datos por segundo. Más datos, imagen más nítida.
                      Si cambias algo con el video encendido, el video vuelve a arrancar.
                      La app recuerda lo que elegiste.

   Debajo del video se ven las mediciones: tamaño, imágenes por segundo, datos, retraso, y lo que
   gastan el PC y el móvil. Deja el ratón encima para ver qué es cada una. Con la pantalla quieta el
   móvil envía pocas imágenes, y eso es normal.

   Si el video sale negro o tarda, desbloquea el móvil. Las apps de banco y algunas de
   películas bloquean la captura, y se ven en negro.


OTRO PC

   Hay dos programas. Remoices va en el PC donde estás. El agente, en el PC que quieres
   manejar: copia allí la carpeta "agente" entera, la del zip de Windows o de Linux según ese PC.

   La primera vez:

   a. En el otro PC abre el agente.
      Windows: Remoices.Agent.exe. Tampoco está firmado, así que puede salir el mismo aviso.
      Linux:   ./Remoices.Agent   (si hace falta: chmod +x Remoices.Agent)
   b. Pulsa allí "Emparejar un equipo...". Muestra un código, que dura 2 minutos.
   c. En este PC pulsa "Agregar un equipo..." y escribe la dirección y el código que muestra el agente.
   d. Pulsa "Conectar".

   VER. Al conectar aparece la pantalla del otro PC.
   Pantalla:       si el otro PC tiene varias, elige cuál ver.
   Imagen ligera:  manda la imagen a la mitad de tamaño. Sirve si la red va lenta.
   Si allí sale la pantalla de bloqueo o el aviso que pide permisos de administrador, Windows no
   deja copiarla. Remoices lo dice, y la imagen vuelve sola cuando alguien la cierra allí.
   Una película protegida sale en negro.
   Pantalla completa: agranda la imagen. Para salir, vuelve a tocar la misma casilla.

   MANEJAR. El ratón actúa sobre la imagen como si estuvieras allí. Para escribir, haz clic en ella.
   - Las letras llegan como las escribes, con acentos y ñ, aunque el teclado de allí sea otro.
   - La tecla Windows, Alt+Tab, Ctrl+Mayús+Esc y Alt+F4 se las queda este PC. Usa los botones
     "Enviar", encima de la imagen.
   - Si solo quieres mirar, quita la marca de "Manejar con ratón y teclado".
   En un Windows, además:
   - Ctrl+Alt+Supr no se puede enviar: Windows lo reserva para quien está sentado allí.
   - Las ventanas que corren como administrador (el instalador de un programa, por ejemplo) se ven
     pero no responden, y la app lo avisa. Es una protección de Windows. Si de verdad lo necesitas,
     puedes abrir tú el agente allí con clic derecho > "Ejecutar como administrador". Quien se
     conecte manejaría entonces todo ese PC, así que hazlo solo mientras te haga falta.

   COPIAR Y PEGAR. Lo que copias en un PC queda copiado en el otro. Solo pasa texto, hasta 1 MB, y
   solo mientras manejas ese PC.
   CUIDADO: también pasan las contraseñas que copies. Se apaga quitando la marca de "Compartir
   portapapeles", encima de la imagen.
   Con X11, lo que copiaste aquí se borra allí al cerrar el agente, según el escritorio.

   ENVIAR ARCHIVOS al otro PC: suéltalos sobre la imagen o pulsa "Enviar archivos...".
   Quedan allí en Descargas, en la carpeta Remoices.
   TRAER ARCHIVOS del otro PC: en el aviso que hay allí arriba, pulsa "Enviar un archivo...". Lo
   puedes pulsar tú desde aquí. Este PC pregunta antes de guardarlo, en la misma carpeta.
   - Si ya hay uno con ese nombre, se conservan los dos.
   - Las carpetas no se envían. Comprímelas antes en un zip.
   - No abras un archivo que no esperabas. Remoices nunca abre lo que recibe.

   SI EL OTRO PC ES UN LINUX CON WAYLAND, que es lo normal en los Ubuntu y Fedora de hoy:
   - Al conectar, el escritorio de allí pregunta si compartes la pantalla. Alguien tiene que
     contestar allí, así que la primera vez hazlo con ese PC al lado.
   - En esa ventana elige la pantalla y activa "Permitir la interacción remota" (Allow Remote
     Interaction). Sin eso solo se puede mirar, y la próxima vez vuelve a preguntar.
   - Si activas también que lo recuerde, no vuelve a preguntar. Para que lo olvide, pulsa el botón
     de dejar de compartir, arriba en la barra de ese escritorio, mientras estés conectado.
   - Al escribir solo salen las letras que tenga el teclado de allí. Con un teclado inglés de
     Estados Unidos no salen los acentos, la ñ ni el signo ¿.
   - En esa ventana sale también el permiso para el portapapeles (Allow Clipboard Access). Sin él no
     se puede copiar y pegar entre los dos.
     Si ya diste el permiso sin eso, cierra el agente, borra el archivo "permission" de la carpeta
     ~/.local/share/Remoices/agent y vuelve a conectar: preguntará otra vez.
   - Se probó en GNOME, el escritorio de Ubuntu y Fedora, pero no en KDE ni en otros. En Sway solo
     se puede mirar.
   Si algo de esto falla, entra con una sesión X11: al poner tu usuario, el engranaje de la pantalla
   de inicio deja elegirla, si ese Linux todavía la trae. Suele llamarse "Xorg" o "X11".

   El agente de Linux necesita Ubuntu 22.04, Debian 12, Fedora 35 o más nuevos. Usa bibliotecas que
   casi todos los escritorios ya traen. Si dice que falta alguna, en Ubuntu o Debian son:
   sudo apt install libgtk-3-0 libxtst6 libxrandr2 libxdamage1 libpipewire-0.3-0
   En Ubuntu 24.04 o más nuevo la primera y la última se llaman libgtk-3-0t64 y libpipewire-0.3-0t64.

   Los dos programas tienen que ser de la misma versión: si cambias uno, cambia también el otro.
   (La 0.19.0, la 0.19.1 y la 0.19.2 sí se entienden entre ellas.)
   Las siguientes veces basta con abrir el agente allí y pulsar "Conectar" aquí.

   EL CORTAFUEGOS. El agente no lo toca: ese paso es tuyo, y solo hace falta una vez.
   Windows: al abrir el agente, Windows pregunta si lo deja usar la red. Acepta solo en redes
            privadas. Si dijiste que no, o no preguntó: Seguridad de Windows > Firewall y protección
            de red > Permitir una aplicación a través del firewall, y marca el agente en "Privada".
            Si tu red de casa figura como pública, cámbiala a privada en Configuración > Red.
   Linux:   muchos no bloquean nada. Si usas ufw:  sudo ufw allow 47821/tcp
            Para quitarlo después:                 sudo ufw delete allow 47821/tcp

   SEGURIDAD
   - Un PC emparejado puede entrar mientras el agente esté abierto. Ciérralo cuando no lo uses: al
     cerrar su ventana termina del todo. No se instala ni arranca con el sistema.
   - Todo viaja cifrado, y el agente solo deja entrar a los PC emparejados.
   - Mientras alguien está conectado, el otro PC muestra un aviso arriba con un botón "Cortar".
   - Para que un PC no vuelva a entrar, elígelo en la ventana del agente y pulsa "Olvidar el elegido".
   - Esa ventana tiene también el historial de quién se conectó y cuándo.
   - Mientras alguien está conectado, el agente no muestra códigos para emparejar otro PC: también
     los vería quien está conectado.
   - Un PC emparejado y conectado puede dejar archivos en el otro sin preguntar, siempre en esa
     carpeta. El historial dice que se enviaron, sin sus nombres.
   - No le des el código a nadie que te lo pida por teléfono o por mensaje.
   - No abras ese puerto hacia internet en el router. Solo es para la misma red.


MANEJAR EL PC DESDE EL MÓVIL (app para Android 8 o más nuevo)

   Es al revés que lo demás: el móvil ve y maneja un PC con Windows o Linux. No usa cable ni la
   depuración USB. El móvil y el PC tienen que estar en la misma red.

   INSTALARLA
   a. Pasa al móvil el archivo Remoices-{androidVersion}.apk, por ejemplo con "Enviar archivos...", y
      ábrelo desde Descargas.
   b. Android pregunta si dejas que esa app (Archivos, o el navegador) instale otras. Acéptalo solo
      para esta vez: después puedes volver a quitar ese permiso.
   La app lleva su propio número: la {androidVersion} es la que va con estos programas.
   También puedes soltar el .apk sobre la ventana de Remoices, que la instala por el cable.
   Si al actualizarla Android dice que no se puede instalar, puede ser que el APK esté firmado con otra
   clave. Desinstala la que tienes, instala la nueva y vuelve a emparejar los equipos.

   LA PRIMERA VEZ
   a. En el PC abre el agente, como en "OTRO PC", y pulsa "Emparejar un equipo...".
   b. En el móvil abre Remoices, toca "Agregar un PC" y escribe la dirección y el código.
   Después basta con abrir el agente en el PC y tocar su nombre en el móvil.

   LOS DEDOS
   Un toque:                  clic. Dos toques seguidos, doble clic.
   Dedo quieto y soltar:      clic derecho. También un toque con dos dedos.
   Dedo quieto y mover:       arrastra, para mover una ventana o seleccionar texto.
   Mover un dedo:             mueve el puntero. Con la imagen ampliada, mueve la imagen.
   Dos dedos arriba o abajo:  la rueda del ratón.
   Pellizcar:                 amplía la imagen, para leer y acertar mejor.
   Tres dedos:                botón central.

   EL TECLADO
   - Tócalo abajo a la izquierda. Escribe con acentos, ñ y emojis.
   - En la barra están las teclas que a un móvil le faltan. Ctrl, Alt y Mayús valen para la tecla
     siguiente. Si las tocas dos veces se quedan fijas, y con otra se sueltan.
   - Win abre el menú de inicio. Déjala pulsada para combinarla con otra tecla.
   - Escribes contraseñas del PC con el teclado del móvil, así que usa uno en el que confíes.

   En el botón de los tres puntos eliges la pantalla, si el PC tiene varias, y "Imagen ligera", para
   una red lenta. Al salir de la app se corta la conexión.
   La app no comparte el portapapeles ni recibe archivos. Lo que dice "OTRO PC" sobre Windows, Linux,
   el cortafuegos y la seguridad vale igual aquí.


VER EL MÓVIL EN EL PC SIN CABLE NI DEPURACIÓN USB

   Con la misma app. Es otra forma de ver el móvil: no hay que tocar las opciones para
   desarrolladores, pero no trae el sonido, no graba y no envía archivos.

   LA PRIMERA VEZ
   a. En el móvil abre Remoices y toca "Compartir esta pantalla". La primera vez pide permiso
      para las notificaciones: sin ese aviso no se comparte.
   b. Android pregunta si dejas ver la pantalla. Acéptalo si quieres compartirla.
   c. Toca "Emparejar un equipo...". Muestra un código, que dura 2 minutos.
   d. En Remoices del PC pulsa "Agregar un equipo..." y escribe la dirección y el código.
   Después basta con compartir en el móvil y pulsar "Conectar" en el PC. Android pregunta cada vez.

   PARAR. Baja las notificaciones y toca "Dejar de compartir", o hazlo en la app.

   MANEJARLO DESDE EL PC (opcional). Sin esto solo se puede mirar.
   a. En la app activa "Permitir que lo manejen". Lee lo que dice y toca "Abrir ajustes".
   b. En Accesibilidad busca Remoices, entre las apps instaladas, y enciéndelo.
   c. Si Android dice que es un ajuste restringido: Ajustes > Aplicaciones > Remoices, toca los
      tres puntos de arriba, "Permitir ajustes restringidos", y repite el paso b. Pasa con las apps
      que no vienen de una tienda.
   QUÉ DA ESE PERMISO: mientras compartes, quien esté conectado puede tocar y escribir en cualquier
   app del móvil, como si lo tuviera en la mano. Remoices no pide leer lo que hay en tus apps.
   Enciéndelo solo si lo vas a usar, y apágalo en la app con el mismo interruptor.

   Clic:             un toque. Mantén y mueve para arrastrar.
   Clic derecho:     Atrás. También Esc.
   Botón central:    Inicio.
   Rueda:            desliza la pantalla.
   Teclado:          toca antes un cuadro de texto. Necesita Android 13 o más nuevo.

   TEN EN CUENTA
   - El PC ve todo lo que salga en la pantalla, también las notificaciones y lo que escribas.
   - Las apps de banco y algunas de películas salen en negro.
   - Si el móvil se bloquea, algunos Android dejan de compartir. Hay que empezar otra vez allí.
   - No funciona con los datos móviles: el móvil y el PC tienen que estar en la misma red Wi-Fi.
   - Para que un PC no vuelva a entrar, tócale "Olvidar" en esa misma pantalla del móvil.


SI EL MÓVIL NO APARECE

   - Usa un cable de datos. Algunos cables solo cargan.
   - Windows: puede faltar el controlador USB de la marca.
     https://developer.android.com/studio/run/oem-usb
   - Linux (Ubuntu o Debian): sudo apt install android-sdk-platform-tools-common
     Luego desconecta y vuelve a conectar el cable.


SI SE VE LA PANTALLA PERO NO RESPONDE AL RATÓN NI AL TECLADO

   Pasa sobre todo en Xiaomi, Redmi y POCO, y la app lo avisa. En Opciones para desarrolladores
   activa también "Depuración USB (ajustes de seguridad)" y reinicia el móvil.


SI ALGO FALLA

   El registro de errores, con una medición del video cada 10 segundos, queda en un archivo de texto:
   Windows: %LOCALAPPDATA%\Remoices\logs
   Linux:   ~/.local/share/Remoices/logs
   El del agente está en la carpeta agent\logs, al lado de esa. Nunca guarda códigos ni lo que
   escribas o copies.


SI USASTE LA VERSIÓN 0.17.0 O UNA ANTERIOR

   La app se llamaba RemoteDevices. Una versión con el nombre viejo y una con el nuevo no se
   entienden, así que pon la nueva en los dos equipos y empareja otra vez tus PC. También tendrás
   que elegir de nuevo la calidad de video y, si la app te descargó adb, descargarlo otra vez.
   Lo que guardaba la app vieja sigue en su carpeta, y puedes borrarla:
   Windows: %LOCALAPPDATA%\RemoteDevices
   Linux:   ~/.local/share/RemoteDevices


EL CÓDIGO CON TODA SU HISTORIA

   El archivo remoices.bundle es el repositorio git completo, con sus ramas y etiquetas.
   Con git instalado, desde esta carpeta:

      git clone remoices.bundle remoices
      cd remoices
      git log --oneline --graph --all
      git switch --detach F01      (ver el proyecto como quedó en F01)
      git switch main              (volver a lo último)

   Para tener las ramas de cada feature como ramas locales:

      git switch feature/F02-detect-devices

   El README.md del repositorio explica cómo compilarlo y probarlo.


Licencia Apache 2.0. Los componentes de terceros están en THIRD-PARTY-NOTICES.md.
