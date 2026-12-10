#!/bin/sh
# Compila la libtesseract que lleva Tai (src/Tai.Ocr/runtimes) para linux-x64 y win-x64.
#
# Se hace con zig como compilador cruzado para que el resultado no dependa de nada del
# equipo del usuario: leptonica va dentro y estática, sin libpng ni las demás bibliotecas
# de imagen (la imagen entra ya decodificada desde memoria), sin libarchive, libcurl ni
# OpenMP, sin el motor antiguo (el modelo de tessdata_fast es solo LSTM) y sin ScrollView.
# En Linux pide glibc 2.17 o posterior y nada más; en Windows solo la CRT universal, que
# está en Windows 10 y 11.
#
# Uso: tools/build-tesseract.sh [carpeta de trabajo]
# Hace falta curl, cmake, ninja y tar. Zig se descarga dentro de la carpeta de trabajo.
set -eu

TESSERACT_VERSION=5.5.1
LEPTONICA_VERSION=1.85.0
ZIG_VERSION=0.14.1

repo=$(cd "$(dirname "$0")/.." && pwd)
work=${1:-"$repo/artifacts/tesseract"}
mkdir -p "$work"
cd "$work"

if [ ! -x zig/zig ]; then
  curl -fsSL -o zig.tar.xz "https://ziglang.org/download/$ZIG_VERSION/zig-x86_64-linux-$ZIG_VERSION.tar.xz"
  mkdir -p zig && tar xJf zig.tar.xz -C zig --strip-components=1
fi
if [ ! -d "leptonica-$LEPTONICA_VERSION" ]; then
  curl -fsSL -o leptonica.tar.gz "https://github.com/DanBloomberg/leptonica/releases/download/$LEPTONICA_VERSION/leptonica-$LEPTONICA_VERSION.tar.gz"
  tar xzf leptonica.tar.gz
fi
if [ ! -d "tesseract-$TESSERACT_VERSION" ]; then
  curl -fsSL -o tesseract.tar.gz "https://github.com/tesseract-ocr/tesseract/archive/refs/tags/$TESSERACT_VERSION.tar.gz"
  tar xzf tesseract.tar.gz
fi

zig=$work/zig/zig
mkdir -p bin
for target in linux:x86_64-linux-gnu.2.17 win:x86_64-windows-gnu; do
  name=${target%%:*}
  triple=${target#*:}
  printf '#!/bin/sh\nexec %s cc -target %s "$@"\n' "$zig" "$triple" > "bin/cc-$name"
  printf '#!/bin/sh\nexec %s c++ -target %s "$@"\n' "$zig" "$triple" > "bin/cxx-$name"
done
printf '#!/bin/sh\nexec %s ar "$@"\n' "$zig" > bin/ar
printf '#!/bin/sh\nexec %s ranlib "$@"\n' "$zig" > bin/ranlib
chmod +x bin/*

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
    system=""
    cflags="-fPIC"
  else
    system="-DCMAKE_SYSTEM_NAME=Windows -DCMAKE_RC_COMPILER=/bin/true"
    cflags="-D_CRT_SECURE_NO_WARNINGS -DWIN32_LEAN_AND_MEAN -DNOMINMAX"
  fi

  # shellcheck disable=SC2086
  cmake -S "$work/leptonica-$LEPTONICA_VERSION" -B "$out/leptonica" -G Ninja $system \
    -DCMAKE_BUILD_TYPE=Release -DCMAKE_C_COMPILER="$work/bin/cc-$name" \
    -DCMAKE_AR="$work/bin/ar" -DCMAKE_RANLIB="$work/bin/ranlib" \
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

  CXX=$work/bin/cxx-$name
  export CXX flags out
  xargs -P "$(nproc)" -I{} sh -c '
    file="{}"; base=$(basename "$file" .cpp)
    case $base in
      dotproductavx) extra=-mavx;; dotproductavx512) extra="-mavx512f -mevex512";; dotproductfma) extra=-mfma;;
      dotproductsse|intsimdmatrixsse) extra=-msse4.1;; intsimdmatrixavx2) extra=-mavx2;; *) extra=;;
    esac
    $CXX $flags $extra -c "$file" -o "$out/obj/$base.o"
  ' < "$out/sources.txt"

  if [ "$name" = linux ]; then
    "$CXX" -shared -o "$out/libtesseract.so" "$out"/obj/*.o "$lept/lib/libleptonica.a" -lpthread -lm -Wl,--gc-sections -s
    install -m 644 "$out/libtesseract.so" "$repo/src/Tai.Ocr/runtimes/linux-x64/native/libtesseract.so"
  else
    "$CXX" -shared -static -o "$out/tesseract.dll" "$out"/obj/*.o "$lept/lib/libleptonica.a" -Wl,--gc-sections -s
    install -m 644 "$out/tesseract.dll" "$repo/src/Tai.Ocr/runtimes/win-x64/native/tesseract.dll"
  fi
}

build linux
build win
sha256sum "$repo"/src/Tai.Ocr/runtimes/*/native/*
