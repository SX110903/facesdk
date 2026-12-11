# Compila con zig para el destino zig_target, que fija cada archivo de toolchain. ZIG es
# la ruta al ejecutable de zig y la exporta tools/build-tesseract.sh. Un compilador con
# argumentos se admite desde CMake 3.19; ar y ranlib no, así que van en las reglas de
# archivado.
set(zig "$ENV{ZIG}")
set(CMAKE_C_COMPILER "${zig}" cc -target ${zig_target})
set(CMAKE_CXX_COMPILER "${zig}" c++ -target ${zig_target})
foreach(lang C CXX)
  set(CMAKE_${lang}_ARCHIVE_CREATE "\"${zig}\" ar qc <TARGET> <LINK_FLAGS> <OBJECTS>")
  set(CMAKE_${lang}_ARCHIVE_APPEND "\"${zig}\" ar q <TARGET> <LINK_FLAGS> <OBJECTS>")
  set(CMAKE_${lang}_ARCHIVE_FINISH "\"${zig}\" ranlib <TARGET>")
endforeach()
