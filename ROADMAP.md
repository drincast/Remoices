# Lo que viene en Remoices

Remoices está empezando y va a ir creciendo. Aquí está lo que falta por probar, lo que se quiere incluir en próximas versiones y
lo que por ahora es solo una idea.

**No hay fechas, y es a propósito.** El orden y el contenido pueden cambiar, también por lo que cuenten quienes la prueben. Lo que
ya funciona hoy está en el [README](README.md#qué-está-probado).

- [Primero: probar lo que ya está hecho](#primero-probar-lo-que-ya-está-hecho)
- [Planeado](#planeado)
- [Ideas](#ideas)
- [Límites conocidos](#límites-conocidos)
- [Cómo participar](#cómo-participar)

## Primero: probar lo que ya está hecho

Esto ya está programado y pasa las pruebas automáticas, pero falta comprobarlo en equipos reales:

- Conectar el móvil por Wi-Fi.
- Instalar un APK desde el PC, por cable.
- Ver y manejar otro PC, con el portapapeles y los archivos.
- La app Android: manejar el PC desde el móvil, y compartir la pantalla del móvil sin cable.
- La app en un PC con Linux. Hasta ahora solo se ha usado con pantallas virtuales, y para manejar un Linux con Wayland solo se probó
  GNOME, no KDE ni Sway.
- Otros móviles y otras versiones de Android. El único móvil real ha sido un Samsung con Android 13.

También falta encontrar la causa de un fallo: con el equipo muy cargado a propósito, las pruebas automáticas de enviar archivos entre
dos PC fallan algunas veces.

## Planeado

Se quiere hacer, aunque todavía no se ha empezado:

| Qué | Para qué |
| --- | --- |
| **Grabaciones con giros en un solo video** | Hoy, cada vez que giras el móvil la grabación sigue en otro archivo. Al detenerla, un mensaje preguntará si quieres unirlos, y habrá una opción para hacerlo siempre |
| **Una interfaz más moderna** | Hoy se entiende y funciona. La idea es que además sea más llamativa |
| **Conectarse por internet** | Hoy los equipos tienen que estar en la misma red. Primero será sobre una red privada (VPN), y con un servidor propio solo si hace falta |
| **Menor consumo** | Gastar menos en el móvil y en el PC que se maneja, comparando con las [mediciones](docs/measurements.md) que ya hay |
| **Instaladores y actualizaciones** | Instalarla y ponerla al día con facilidad en Windows y en Linux |

## Ideas

Son interesantes, pero no hay nada decidido:

- **Varios dispositivos a la vez.** Hoy se ve uno, y para ver otro hay que cambiar en la lista.
- **Ajustes para cada dispositivo.** Hoy la calidad del video, el sonido y el portapapeles se eligen una vez y valen para todos.

## Límites conocidos

- **iPhone:** no se puede ver ni manejar con Remoices, y no está en los planes.
- **Compartir el móvil sin cable con la app:** Android pide permiso cada vez, así que alguien tiene que tener el móvil en la mano.
- **La app Android** no comparte el portapapeles ni recibe archivos.
- **Ventanas protegidas,** como las de algunos bancos: salen en negro al compartir el móvil con la app.

La [guía de desarrollo](docs/development.md) explica estos límites y otros con más detalle.

## Cómo participar

Probarla y contar cómo te fue es lo que más ayuda, y también sirve para decidir qué va primero. Si echas algo en falta o quieres
trabajar en un punto de esta lista, abre un *issue*. En el [README](README.md#cómo-ayudar) está qué conviene incluir.
