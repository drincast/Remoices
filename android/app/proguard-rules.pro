# Quitar lo que no se usa, sin cambiar nombres: el código es abierto y así un fallo se puede leer.
-dontobfuscate
# BouncyCastle nombra partes de Java que Android no trae y que aquí no se usan.
-dontwarn javax.naming.**
