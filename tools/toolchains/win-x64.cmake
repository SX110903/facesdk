# Windows x64 con la CRT universal.
set(CMAKE_SYSTEM_NAME Windows)
set(zig_target x86_64-windows-gnu)
# Leptonica no lleva recursos de Windows; el de versión lo enlaza tesseract.dll.
set(CMAKE_RC_COMPILER /bin/true)
include(${CMAKE_CURRENT_LIST_DIR}/zig.cmake)
