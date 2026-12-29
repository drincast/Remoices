# El protocolo entre equipos

Cómo se hablan el visor, el agente y la app Android. Hay dos programas que lo implementan, `RemoteDevices.Link` en C# y
`android/link` en Kotlin, y las pruebas los ponen a hablar entre ellos. Si algo de aquí cambia, cambian los dos.

Quien recibe la conexión y muestra su pantalla es **el agente**. Quien se conecta y la ve es **el visor**. Un móvil puede ser
cualquiera de los dos: visor cuando maneja un PC, y agente mientras comparte su pantalla.

## Capas

```text
mensajes (pantalla, ratón, teclado, portapapeles, archivos)
sesión    (saludos, reloj, despedida)
mensaje   (tipo, longitud, contenido)
TLS 1.3   (cifrado, y la clave de cada lado)
TCP 47821
```

## Identidad

Cada equipo crea una vez una clave Ed25519, que no sale de él. Su **huella** es el SHA-256 de la clave pública (DER,
SubjectPublicKeyInfo), en hexadecimal. El certificado se firma a sí mismo y no aporta nada más que la clave: no se miran sus
fechas ni su nombre.

| Sistema | Dónde queda la clave privada |
| --- | --- |
| Windows | En un archivo protegido con la cuenta de la persona (DPAPI) |
| Linux | En un archivo que solo la persona puede leer |
| Android | En un archivo privado de la app, cifrado con AES-GCM. Esa segunda clave vive en el almacén de Android y no se puede sacar |

## TLS

- Solo TLS 1.3. No hay forma de pedir una versión anterior.
- Los dos lados presentan certificado y firman con Ed25519.
- Cifrados: `TLS_AES_128_GCM_SHA256` y `TLS_CHACHA20_POLY1305_SHA256`.
- El acuerdo tiene 10 segundos, y ninguno de sus mensajes puede pasar de 4096 bytes.
- Los dos usan BouncyCastle. No hay cifrado propio en ningún sitio.

Las reglas son las mismas para el móvil: no hay un camino más débil para Android.

## Mensajes

Un byte con el tipo, cuatro con la longitud (sin signo, little endian) y el contenido. Hasta que se sabe quién es el otro, un
mensaje no puede pasar de 4096 bytes. Con la sesión abierta el límite es 16 MB.

| Campo | Forma |
| --- | --- |
| Entero | Little endian, de 1, 2, 4 u 8 bytes |
| Sí o no | Un byte, 0 o 1. Otro valor no vale |
| Texto | Longitud en 4 bytes y UTF-8 válido |
| Hora | Pasos de 100 ns del reloj de quien la manda |

Un mensaje al que le falte o le sobre algo, con un valor fuera de su rango o de un tipo desconocido, cierra la conexión. Por eso
los dos programas tienen que ser de la misma versión.

## Emparejar

```text
visor ── Hello(emparejar, nombre) ──> agente     solo si hay un código a la vista
visor <───────── Welcome ──────────── agente
visor <══ J-PAKE, tres pasos por lado ══> agente
visor <───── Welcome(nombre) ──────── agente     los dos guardan la huella del otro
```

El agente muestra 8 cifras durante 2 minutos y con 3 intentos. El acuerdo es J-PAKE (RFC 8236) con el grupo NIST de 3072 bits y
SHA-256. El código no viaja, y lo que se ve en la red no sirve para probar códigos por fuera.

Cada lado firma su parte con un nombre hecho del valor `EXPORTER-RemoteDevices-pairing-v1` de esa conexión TLS y de las dos
huellas. Quien se ponga en medio tiene dos conexiones con dos valores distintos, así que reenviar el código correcto no le sirve.

## Conectar

El visor comprueba **antes de decir nada** que la huella sea la del equipo que emparejó. Después manda `Hello(conectar, nombre)`, y
el agente contesta `Welcome` o `Refused` con el motivo.

| N.º | Motivo |
| --- | --- |
| 0 | No responde nadie |
| 1 | No habla este protocolo |
| 2 | Otra versión |
| 3 | No está emparejado |
| 4 | Es otro equipo |
| 5 | No muestra un código |
| 6 | El código no coincide |
| 7 | Ya atiende a alguien |
| 8 | No pudo mostrar su aviso |
| 9 | Se cerró |

`Hello` lleva la versión del protocolo, que hoy es la 2. Cambia solo cuando dos programas ya no se entienden.

## Sesión

Cada lado manda `Ping` con su hora cada 2 segundos, y el otro contesta con la suya. De ahí salen el tiempo de ida y vuelta y la
diferencia entre los relojes. Diez segundos de silencio son una conexión rota. `Goodbye` lleva el motivo de la despedida.

Los avisos, el ratón y el teclado salen antes que la imagen, y la imagen antes que los archivos.

| N.º | Mensaje | De | Qué lleva |
| --- | --- | --- | --- |
| 1 a 3 | Hello, Welcome, Refused | los dos | El saludo |
| 4 a 6 | Pasos del emparejamiento | los dos | Números de J-PAKE |
| 16 a 18 | Ping, Pong, Goodbye | los dos | Hora, dos horas, motivo |
| 19 | Qué clase de equipo es | agente | Un byte: 1 es un móvil. Un PC no lo manda |
| 32 | Lista de pantallas | agente | Nombre, tamaño y cuál es la principal |
| 33, 34 | Empezar a ver, dejar de ver | visor | Pantalla, si va a la mitad, imágenes por segundo |
| 35 | Estado de la pantalla | agente | Se ve, pregunta, protegida, dijo que no, falló |
| 36 | Imagen | agente | Si es completa, ancho, alto, hora y H.264 |
| 37 | Imagen mostrada | visor | La hora de esa imagen |
| 38, 39 | Forma y lugar del puntero | agente | Dibujo BGRA; posición en píxeles de la pantalla |
| 48 a 50 | Ratón: mover, botón, rueda | visor | Pantalla, lugar y teclas que se mantienen |
| 51, 52 | Tecla, texto | visor | Tecla o signo, si baja o sube; texto de hasta 1 KB |
| 53, 54 | Soltar todo, si se puede manejar | visor, agente | |
| 64 a 66 | Portapapeles | los dos | Texto de hasta 1 MB |
| 80 a 85 | Archivos | los dos | Trozos de 64 KB |

- **Video.** H.264 Annex B, perfil Constrained Baseline, sin imágenes que lleguen en otro orden. La primera es completa. El agente
  no manda más si hay varias sin confirmar, y por eso el visor tiene que contestar cada una, y en orden.
- **Lugar del ratón.** De 0 a 65535 de lado a lado de la pantalla: 65535 es el último píxel.
- **Teclas que se mantienen.** Van en cada mensaje (Mayús 1, Ctrl 2, Alt 4, Windows 8), así que ninguna se queda pegada.

## Un móvil que comparte su pantalla

Es un agente con las mismas reglas: mismo emparejamiento, mismo cifrado, uno a la vez y un aviso a la vista. Cambia esto:

- Solo escucha mientras la persona comparte, y nunca en la dirección de la red de datos.
- Lo primero que manda después de `Welcome` es el mensaje 19. El visor muestra entonces los botones del móvil.
- Tiene una sola pantalla. Al girar manda otra vez la lista, y la imagen siguiente es completa y del tamaño nuevo.
- El ratón se vuelve un dedo. Las teclas 50, 51 y 52 son Atrás, Inicio y Recientes; un PC no les hace caso.
- No hay portapapeles ni archivos: esos mensajes cierran la conexión.
- «Si se puede manejar» dice *solo ver* hasta que la persona lo permite en el móvil, y cambia en el momento si lo quita.

| En el visor | En el móvil |
| --- | --- |
| Botón izquierdo | El dedo: tocar, mantener y arrastrar |
| Botón derecho, botón de volver, Esc | Atrás |
| Botón central | Inicio |
| Un paso de la rueda | Desliza un octavo de la pantalla |

## Lo que nunca se registra

Códigos, claves, texto escrito, portapapeles y nombres de archivo. En ninguno de los tres programas.

## Cómo se prueba

`tests/protocol/vectors.txt` tiene cada mensaje en bytes. C# y Kotlin tienen que producirlo igual y leerlo igual. Además, las pruebas
de Kotlin arrancan el agente de verdad (`tests/RemoteDevices.Interop`) y lo emparejan, lo manejan y lo atacan: códigos malos, alguien
en medio, registros alterados, repetidos o perdidos, versiones viejas de TLS y mensajes rotos. Al revés también: el visor de
verdad se conecta con el lado del móvil, con una pantalla y unas manos de mentira.
