#!/usr/bin/env bash
# Compila OpenH264, el compresor de video del agente, para Linux y para Windows:
#   eng/build-openh264.sh
#
# Los dos resultados están guardados en third_party/openh264, así que esto solo hace falta para cambiar de versión o para
# comprobar que salen de este código. Se compila aquí porque Cisco publica sus binarios con condiciones de reparto propias,
# y las compilaciones completas de FFmpeg que lo incluyen pesan más de 80 MB.
#
# Necesita, en Debian o Ubuntu: apt install make g++ nasm mingw-w64
set -euo pipefail

version=2.6.0
sha256=558544ad358283a7ab2930d69a9ceddf913f4a51ee9bf1bfb9e377322af81a69

root=$(cd "$(dirname "$0")/.." && pwd)
work=$(mktemp -d)
echo "Trabajando en $work"
curl -fsSL -o "$work/source.tar.gz" "https://github.com/cisco/openh264/archive/refs/tags/v$version.tar.gz"
echo "$sha256  $work/source.tar.gz" | sha256sum --check --quiet

build() {
    local system=$1
    shift
    mkdir -p "$work/$system" "$root/third_party/openh264/$system"
    tar -xzf "$work/source.tar.gz" -C "$work/$system" --strip-components=1
    make -C "$work/$system" -j"$(nproc)" ARCH=x86_64 BUILDTYPE=Release libraries "$@" >"$work/$system.log" 2>&1
}

build linux OS=linux LDFLAGS="-Wl,-z,relro,-z,now -s"
cp "$work/linux/libopenh264.so.$version" "$root/third_party/openh264/linux/libopenh264.so.8"

# Con las librerías de GCC dentro, para que no pida ningún otro archivo.
cross=x86_64-w64-mingw32
build windows OS=mingw_nt CC=$cross-gcc CXX=$cross-g++ AR=$cross-ar \
    LDFLAGS="-static-libgcc -static-libstdc++ -s $work/windows/openh264.def"
cp "$work/windows/libopenh264.dll" "$root/third_party/openh264/windows/openh264.dll"

cp "$work/linux/LICENSE" "$root/licenses/openh264.txt"
sha256sum "$root"/third_party/openh264/*/*openh264*
