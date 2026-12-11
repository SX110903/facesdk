# Cambios

Aquí se apuntan los cambios de cada versión. El formato sigue [Keep a Changelog](https://keepachangelog.com/es-ES/1.1.0/) y las versiones siguen [Semantic Versioning](https://semver.org/lang/es/).

## [Sin publicar]

## [2.1.0] - 2026-12-11

### Añadido

- Solicitud de Orden de Busca y Captura con la plantilla de Fiscalía, edición sobre la hoja, firma del fiscal y resolución reservada al tribunal. El buscador incluye los 153 artículos del Código Penal del servidor.
- «Guardar los dos PDF…» reúne los datos pendientes y guarda el Informe TI y la solicitud en la carpeta elegida. Tai avisa si los documentos difieren en el nombre o el código, o si el reconocimiento facial es la única prueba.
- «Añadir observaciones» incorpora un párrafo del analista al Informe TI y conserva las notas automáticas de la ficha.
- «Nuevo documento» (Ctrl+N) abre otro caso, conserva los datos habituales y pregunta si queda trabajo pendiente.

### Cambiado

- La lectura OCR amplía solo las zonas necesarias en la segunda pasada. Pegar capturas y escribir el PDF requiere menos conversiones de imagen.
- La publicación de Windows ocupa 5,4 MB menos al omitir la biblioteca gráfica ANGLE.

## [2.0.2] - 2026-12-11

### Añadido

- Antes de copiar o guardar el Informe TI, Tai pide en una ventana lo que falte: el ticket, la coincidencia, el agente resolutor y el solicitante si no están, y los datos de la ficha que no haya leído. Hasta que no está todo, el informe no se genera, así que ya no sale con huecos ni con «[género]».

### Cambiado

- El informe lleva fecha y hora en UTC, las del momento en que se copia o se guarda, en vez de solo la fecha de la captura.
- La biblioteca del OCR para Windows lleva ficha de versión y descripción, y la compilación comprueba las sumas de lo que descarga.

### Corregido

- La foto del informe salía cortada por arriba cuando la de la ficha era más alta que ancha: se buscaba dentro de un cuadrado. Ahora se recorta entera.

## [2.0.1] - 2026-12-11

### Añadido

- El Informe TI se guarda también en PDF, desde «Guardar PDF…» en la ventana principal y en la ventana del informe. Es un PDF de una página del tamaño del informe, con la misma imagen que se copia, así que lo entregado es idéntico en los dos formatos.

### Corregido

- El README decía que se admitían capturas TIFF; los formatos son PNG, JPG, BMP, GIF y WEBP.

## [2.0.0] - 2026-12-11

### Añadido

- Instalador para Windows (`Tai-win-Setup.exe`, sin permisos de administrador) y versión portable, y AppImage para Linux, hechos con Velopack.
- Tai se actualiza solo: al arrancar comprueba en segundo plano si hay una versión nueva en las releases de GitHub, la descarga en silencio y la instala al cerrar, avisándolo antes en la barra de estado. La versión anterior desaparece. Es la única conexión de red de Tai.
- Las releases llevan los paquetes completos y delta de las actualizaciones, `SHA256SUMS.txt`, el SBOM y las atestaciones de los instaladores y los paquetes.
- `Tai.Ocr`: el OCR va dentro de la app, con Tesseract 5.5.1 y el modelo de español de tessdata_fast, para Windows y Linux x64. Ya no hace falta instalar ningún idioma de Windows.
- Nueva app de escritorio `Tai.App` en Avalonia y .NET 10, con la misma funcionalidad que la de WPF: pegar, abrir, arrastrar o recortar la captura, ficha corregible con los campos dudosos en ámbar, los cuatro mensajes con su botón de copiar, la plantilla, el Informe TI y el modo `--diagnostico`.
- Tema claro y oscuro según el sistema, tarjeta de bienvenida que pide el agente resolutor una sola vez y botón «Informar de un problema» que copia el diagnóstico y abre el issue.
- Tests de la app (`tests/Tai.App.Tests`) y una herramienta (`tools/Tai.Capturas`) que genera las capturas de la documentación sin pantalla.

### Cambiado

- La CI compila, prueba y publica en Linux y en Windows. Las herramientas de empaquetado (`vpk` y CycloneDX) van fijadas en `.config/dotnet-tools.json`.
- El código se reconoce también cuando el OCR lee la almohadilla como "F" o "FH".
- El código queda marcado para revisar cuando solo se ha podido leer bajo la foto.
- Las imágenes admitidas son PNG, JPG, BMP, GIF y WEBP; TIFF ya no.
- El archivo de ajustes conserva las mismas claves que la versión 1.1 y los acentos se guardan sin escapar.

### Eliminado

- La app de WPF sobre .NET Framework 4.8 y, con ella, la dependencia del OCR y los idiomas de Windows.

## [1.1.0] - 2026-12-10

### Añadido

- El Informe TI se rellena y se dibuja dentro de Tai, con la plantilla de fiscalia-documento: Copiar informe lo deja como imagen en el portapapeles y Ver informe lo abre para corregir cualquier campo, cambiar la foto y guardarlo en PNG. Ya no hace falta abrir la web.
- Ctrl+5 copia el informe.
- Se recuerda también el departamento del solicitante.

### Cambiado

- La fecha del informe la pone Tai en UTC, como hacía la web.
- El modo diagnóstico guarda además el informe TI de la captura en un PNG al lado del informe de texto.

### Eliminado

- El botón Abrir informe y el enlace a la web con los datos en el fragmento.

## [1.0.0] - 2026-12-10

Primera versión.

### Añadido

- Lectura de la Ficha Gubernamental del MDC con el OCR de Windows (`Windows.Media.Ocr`), sin conexión: nombre, código, género, edad, raza, residencia, ByC activos, BOLO y arrestos.
- Lectura en tres pasadas: la imagen en alto contraste; si faltan números, cada fila recortada junto a su etiqueta; y si aún falta algo, la imagen original. Lo que sale de la segunda o la tercera queda marcado para revisar.
- Comprobación cruzada del código de la tabla con el que sale bajo la foto, y aviso cuando no coinciden o tienen números que pueden ser letras.
- Cuatro formas de cargar la captura: Ctrl+V, el botón Recortar (recorte de pantalla de Windows), arrastrar un archivo y el botón Abrir…. PNG, JPG, BMP, GIF y TIFF de hasta 20 MB.
- Campos editables, con los dudosos resaltados.
- Los cuatro mensajes del reconocimiento facial (/me, /do, /me, /do), cada uno con su botón Copiar y su contador de caracteres. Atajos Ctrl+1 a Ctrl+4.
- Variantes para sujeta, para ficha sin foto ("Editar ficha") y singulares para un ByC, un arresto o un año.
- Huecos como `[código]` cuando falta un dato, con el botón de copiar desactivado hasta rellenarlo.
- Nombre del programa y alcance configurables, guardados en `%AppData%\Tai\ajustes.json`.
- Modo `Tai.exe --diagnostico informe.txt [captura.png]` para informes de fallos.
- Informe TI: el botón Abrir informe abre fiscalia-documento con la plantilla de reconocimiento facial rellenada (nombre, apellido, ID, observaciones) y deja copiada la foto de la ficha. Agente resolutor y solicitante se recuerdan.

### Seguridad

- Todo lo que acaba en el chat pasa por `ChatText.Clean`: sin saltos de línea, caracteres de control ni de ancho cero, sin `/` inicial y con 60 caracteres como mucho por campo. Una captura preparada no puede partir un pegado en varios comandos.
- Sin acceso a red, sin telemetría y sin guardar las capturas en disco. El informe TI viaja en el fragmento de la dirección, que no llega al servidor.
- `ajustes.json` se lee con un tipo fijo y, ante cualquier error, se usan los valores por defecto.
- Releases con `SHA256SUMS.txt`, SBOM CycloneDX y atestaciones de GitHub. El ejecutable aún no está firmado.

[Sin publicar]: https://github.com/SX110903/facesdk/compare/v2.1.0...HEAD
[2.1.0]: https://github.com/SX110903/facesdk/compare/v2.0.2...v2.1.0
[2.0.2]: https://github.com/SX110903/facesdk/compare/v2.0.1...v2.0.2
[2.0.1]: https://github.com/SX110903/facesdk/compare/v2.0.0...v2.0.1
[2.0.0]: https://github.com/SX110903/facesdk/compare/v1.1.0...v2.0.0
[1.1.0]: https://github.com/SX110903/facesdk/compare/v1.0.0...v1.1.0
[1.0.0]: https://github.com/SX110903/facesdk/releases/tag/v1.0.0
