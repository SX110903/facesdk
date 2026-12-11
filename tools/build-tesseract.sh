#!/bin/sh
# Compila la libtesseract que lleva Tai (src/Tai.Ocr/runtimes) para linux-x64 y win-x64.
#
# Se hace con zig como compilador cruzado para que el resultado no dependa de nada del
# equipo del usuario: leptonica va dentro y estática, sin libpng ni las demás bibliotecas
# de imagen (la imagen entra ya decodificada desde memoria), sin libarchive, libcurl ni
# OpenMP, sin el motor antiguo (el modelo de tessdata_fast es solo LSTM) y sin ScrollView.
# En Linux pide glibc 2.17 o posterior y nada más; en Windows solo la CRT universal, que
# está en Windows 10 y 11. La DLL lleva la ficha de versión de tools/tesseract.rc.
#
# Uso: tools/build-tesseract.sh [carpeta de trabajo]
# Hace falta curl, cmake 3.19 o posterior, ninja y tar. Zig se descarga dentro de la carpeta
# de trabajo, salvo que ZIG apunte a un ejecutable de zig ya instalado. Todo lo descargado se
# comprueba contra las sumas SHA-256 de abajo antes de usarlo.
set -eu

TESSERACT_VERSION=5.5.1
TESSERACT_SHA256=a7a3f2a7420cb6a6a94d80c24163e183cf1d2f1bed2df3bbc397c81808a57237
LEPTONICA_VERSION=1.85.0
LEPTONICA_SHA256=3745ae3bf271a6801a2292eead83ac926e3a9bc1bf622e9cd4dd0f3786e17205
ZIG_VERSION=0.14.1
ZIG_SHA256=24aeeec8af16c381934a6cd7d95c807a8cb2cf7df9fa40d359aa884195c4716c

repo=$(cd "$(dirname "$0")/.." && pwd)
work=${1:-"$repo/artifacts/tesseract"}
mkdir -p "$work"
work=$(cd "$work" && pwd)
# ZIG puede venir relativa a la carpeta desde la que se llama al script.
if [ -n "${ZIG:-}" ]; then
  ZIG=$(realpath "$ZIG")
fi
cd "$work"

# Descarga una URL y rechaza el archivo si su SHA-256 no es el esperado.
download() {
  curl -fsSL -o "$2" "$1"
  if ! printf '%s  %s\n' "$3" "$2" | sha256sum -c --status; then
    echo "La suma SHA-256 de $2 no es la esperada." >&2
    rm -f "$2"
    exit 1
  fi
}

if [ -z "${ZIG:-}" ]; then
  ZIG=$work/zig/zig
  if [ ! -x "$ZIG" ]; then
    download "https://ziglang.org/download/$ZIG_VERSION/zig-x86_64-linux-$ZIG_VERSION.tar.xz" zig.tar.xz "$ZIG_SHA256"
    mkdir -p zig && tar xJf zig.tar.xz -C zig --strip-components=1
  fi
fi
if [ ! -d "leptonica-$LEPTONICA_VERSION" ]; then
  download "https://github.com/DanBloomberg/leptonica/releases/download/$LEPTONICA_VERSION/leptonica-$LEPTONICA_VERSION.tar.gz" leptonica.tar.gz "$LEPTONICA_SHA256"
  tar xzf leptonica.tar.gz
fi
if [ ! -d "tesseract-$TESSERACT_VERSION" ]; then
  download "https://github.com/tesseract-ocr/tesseract/archive/refs/tags/$TESSERACT_VERSION.tar.gz" tesseract.tar.gz "$TESSERACT_SHA256"
  tar xzf tesseract.tar.gz
fi

# Los archivos de toolchain de tools/toolchains leen ZIG del entorno.
export ZIG

src=$work/tesseract-$TESSERACT_VERSION
major=${TESSERACT_VERSION%%.*}
minor=${TESSERACT_VERSION#*.}; minor=${minor%%.*}
micro=${TESSERACT_VERSION##*.}
sed -e "s/@GENERIC_MAJOR_VERSION@/$major/" -e "s/@GENERIC_MINOR_VERSION@/$minor/" \
    -e "s/@GENERIC_MICRO_VERSION@/$micro/" -e "s/@PACKAGE_VERSION@/$TESSERACT_VERSION/" \
    "$src/include/tesseract/version.h.in" > "$src/include/tesseract/version.h"

# Fuentes del motor antiguo, que CMake quita cuando DISABLED_LEGACY_ENGINE está activo.
legacy=$(sed -n '/set(TESSERACT_SRC_LEGACY/,/)/p' "$src/CMakeLists.txt" | grep -o 'src/[a-z]*/[a-z_0-9]*\.cpp' | sed 's|.*/||; s|\.cpp$||' | paste -sd '|')

build() {
  name=$1
  out=$work/build-$name
  rm -rf "$out"
  mkdir -p "$out/obj" "$out/leptonica"

  if [ "$name" = linux ]; then
    triple=x86_64-linux-gnu.2.17
    cflags="-fPIC"
  else
    triple=x86_64-windows-gnu
    cflags="-D_CRT_SECURE_NO_WARNINGS -DWIN32_LEAN_AND_MEAN -DNOMINMAX"
  fi

  cmake -S "$work/leptonica-$LEPTONICA_VERSION" -B "$out/leptonica" -G Ninja \
    -DCMAKE_TOOLCHAIN_FILE="$repo/tools/toolchains/$name-x64.cmake" -DCMAKE_BUILD_TYPE=Release \
    -DBUILD_SHARED_LIBS=OFF -DBUILD_PROG=OFF -DSW_BUILD=OFF \
    -DENABLE_PNG=OFF -DENABLE_JPEG=OFF -DENABLE_TIFF=OFF -DENABLE_WEBP=OFF \
    -DENABLE_OPENJPEG=OFF -DENABLE_GIF=OFF -DENABLE_ZLIB=OFF \
    -DCMAKE_C_FLAGS="-O2 $cflags -DNO_CONSOLE_IO -fvisibility=hidden -ffunction-sections -fdata-sections" \
    -DCMAKE_INSTALL_PREFIX="$out/leptonica/install" > /dev/null
  ninja -C "$out/leptonica" install > /dev/null
  lept=$out/leptonica/install

  flags="-std=c++17 -O2 -DNDEBUG -DTESS_EXPORTS -DGRAPHICS_DISABLED -DDISABLED_LEGACY_ENGINE -DFAST_FLOAT
    -DHAVE_AVX -DHAVE_AVX2 -DHAVE_AVX512F -DHAVE_FMA -DHAVE_SSE4_1 -DCMAKE_BUILD $cflags
    -fvisibility=hidden -fvisibility-inlines-hidden -ffunction-sections -fdata-sections
    -I$src/include -I$lept/include -I$lept/include/leptonica"
  for dir in api arch ccmain ccstruct ccutil classify cutil dict lstm textord viewer wordrec; do
    flags="$flags -I$src/src/$dir"
  done

  find "$src/src/api" "$src/src/arch" "$src/src/ccmain" "$src/src/ccstruct" "$src/src/ccutil" "$src/src/classify" \
       "$src/src/cutil" "$src/src/dict" "$src/src/lstm" "$src/src/textord" "$src/src/viewer" "$src/src/wordrec" -name '*.cpp' \
    | grep -v 'neon\|rvv' | grep -v -E "/($legacy)\.cpp$" | sort > "$out/sources.txt"

  # Cada archivo se compila en un sh propio, que es quien expande las variables.
  export triple flags out
  # shellcheck disable=SC2016
  xargs -P "$(nproc)" -I{} sh -c '
    file="{}"; base=$(basename "$file" .cpp)
    case $base in
      dotproductavx) extra=-mavx;; dotproductavx512) extra="-mavx512f -mevex512";; dotproductfma) extra=-mfma;;
      dotproductsse|intsimdmatrixsse) extra=-msse4.1;; intsimdmatrixavx2) extra=-mavx2;; *) extra=;;
    esac
    "$ZIG" c++ -target "$triple" $flags $extra -c "$file" -o "$out/obj/$base.o"
  ' < "$out/sources.txt"

  if [ "$name" = linux ]; then
    "$ZIG" c++ -target "$triple" -shared -o "$out/libtesseract.so" "$out"/obj/*.o "$lept/lib/libleptonica.a" -lpthread -lm -Wl,--gc-sections -s
    install -m 644 "$out/libtesseract.so" "$repo/src/Tai.Ocr/runtimes/linux-x64/native/libtesseract.so"
  else
    "$ZIG" c++ -target "$triple" -shared -static -o "$out/tesseract.dll" "$out"/obj/*.o "$lept/lib/libleptonica.a" "$repo/tools/tesseract.rc" -Wl,--gc-sections -s
    install -m 644 "$out/tesseract.dll" "$repo/src/Tai.Ocr/runtimes/win-x64/native/tesseract.dll"
  fi
}

build linux
build win
sha256sum "$repo"/src/Tai.Ocr/runtimes/*/native/*
