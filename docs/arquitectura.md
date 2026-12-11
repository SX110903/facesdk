# Arquitectura

Tai tiene cuatro proyectos, sus tests y una herramienta:

- `src/Tai.Core` (netstandard2.0, sin dependencias). Todo lo que se puede probar sin pantalla ni motor: el modelo de la página de OCR, la lectura de la ficha, la generación de los mensajes y los textos del informe. No sabe nada de imágenes ni de ventanas.
- `src/Tai.Ocr` (net10.0). El OCR incluido: Tesseract compilado a medida, con el modelo de español y la preparación de imagen en SkiaSharp. Ver la decisión 2.
- `src/Tai.App` (net10.0, Avalonia, genera `Tai`). La ventana, la carga de imágenes, el portapapeles, los ajustes, el informe TI y el modo `--diagnostico`. `tests/Tai.App.Tests` prueba los ViewModels, los ajustes y el dibujo del informe sin pantalla, y `tools/Tai.Capturas` genera las capturas de la documentación.
- `tests/Tai.Core.Tests` (xUnit v3, net10.0). Solo prueba `Tai.Core`.
- `src/Tai.Updates` (net10.0). Las actualizaciones con Velopack: `Updater` busca, descarga y deja la versión nueva para aplicarla al cerrar, e `Installer` dice qué versión hay instalada. La llamada a `VelopackApp` va en el `Main` de la app, porque `vpk` comprueba que esté ahí al empaquetar. `tests/Tai.Updates.Tests` prueba la política de esperas y reintentos con un Velopack de mentira.
- `tests/Tai.Ocr.Tests` (xUnit v3, net10.0). Dibuja fichas con SkiaSharp y datos inventados, las pasa por `CaptureReader` con el motor incluido y comprueba los nueve campos; también lee `docs/img/ficha-ejemplo.png`. Con `TAI_CAPTURAS` apuntando a una carpeta de capturas reales, que no están en el repositorio, las comprueba también.
- La página de descarga y ayuda está en otro repositorio, [facesdk-page](https://github.com/SX110903/facesdk-page), en HTML y CSS sin dependencias; Vercel la sirve tal cual. La versión y la huella del instalador que muestra las lee de la última release de este repositorio, así que las notas de cada release tienen que seguir llevando las sumas SHA-256.

Dentro de `Tai.Core` hay tres carpetas:

- `Ocr/`: `OcrPage`, `OcrWord` y `Box` (lo que devuelve un motor de OCR, reducido a palabras con su rectángulo), `ITextRecognizer`, y las piezas internas `PhraseGrouper` y `TextKey`.
- `Fichas/`: `Ficha`, `FichaReader`, `FichaReading`, `CaptureReader`, `RowStitcher` y `OcrValues`.
- `Roles/`: `RoleGenerator`, `RoleTemplate`, `RoleLine` y `ChatText`.
- `Informes/`: `TiReport`, los textos del informe TI que salen de la ficha y los valores de partida de la plantilla.

Y dentro de `Tai`:

- `Input/`: de dónde sale la imagen (archivo o portapapeles), los límites de tamaño y el recorte de la foto de la ficha para el informe.
- `Ocr/`: `WindowsOcr`, que implementa `ITextRecognizer`, y `OcrImage`, que prepara la imagen.
- `ViewModels/`: el estado de la ventana. `MainWindow.xaml` solo enlaza con esto.
- `Settings/`: la plantilla guardada en `ajustes.json`.
- `Interop/`: las pocas llamadas a Win32 (vigilar el portapapeles y la barra de título oscura).

Los nombres del código están en inglés, salvo la palabra del dominio, *ficha*, que no tiene buena traducción. Los textos de la interfaz, los mensajes de error y las claves de los recursos XAML están en español.

## Flujo de datos

```
imagen (bytes)
  -> motor de OCR (ITextRecognizer, Tai.Ocr)                  -> OcrPage
  -> FichaReader                                             -> FichaReading (Ficha + notas)
  -> ventana: el usuario revisa y corrige                    -> Ficha
  -> RoleGenerator (con RoleTemplate)                        -> 4 RoleLine
  -> portapapeles                                            -> chat del juego, pegado a mano
```

1. La imagen llega como bytes desde el portapapeles, el recorte de Windows, un archivo arrastrado o el diálogo de abrir. Se rechaza si pasa de 20 MB, de 40 megapíxeles o de una proporción de 20 a 1. El tamaño se mira leyendo solo la cabecera, antes de decodificar nada.
2. El adaptador de OCR la decodifica con `Windows.Graphics.Imaging.BitmapDecoder`, que usa el componente de imágenes de Windows (WIC), y la amplía al doble para que la letra pequeña tenga tamaño, sin pasar de `OcrEngine.MaxImageDimension` ni de 6000 píxeles por lado. Para la pasada de alto contraste se pasa a escala de grises invertida, porque la ficha es texto claro sobre fondo oscuro y el OCR lee mejor al revés, y se borra el rojo (la franja y el icono de alerta, que el OCR toma por un 2). El resultado es un `OcrPage`: cada palabra con su rectángulo en píxeles de la imagen original.
3. `FichaReader.Read` saca de la página una `Ficha` y una lista de `ReadingNote` con lo que conviene revisar. `FichaReading` junta las dos cosas y calcula qué campos faltan.
4. La ventana enseña los campos, resalta los de `FieldsToReview` y deja editarlos.
5. `RoleGenerator` escribe los cuatro mensajes. Cada `RoleLine` sabe qué campos le faltan (`Missing`); si falta alguno, el texto lleva un hueco como `[código]` e `IsReady` es falso, y la ventana desactiva su botón Copiar.
6. Copiar pone `RoleLine.ChatMessage` en el portapapeles como texto. Tai no toca el juego: el usuario pega cada mensaje.

Todo valor que entra en un mensaje pasa por `ChatText.Clean`, y el nombre del programa y el alcance de `RoleTemplate` también, con un máximo de 30 caracteres. Así ningún campo puede meter un salto de línea y convertir un pegado en dos comandos.

## Por qué el lector usa posiciones y no el orden del texto

La ficha tiene dos columnas. A la izquierda, la foto con el nombre en grande y el código en pequeño debajo. A la derecha, una tabla de etiqueta y valor, con las etiquetas alineadas a la izquierda y los valores pegados al borde derecho.

El OCR devuelve líneas, pero no se puede confiar en cómo las agrupa: según la resolución y el hueco entre columnas, una etiqueta y su valor pueden salir en la misma línea o en dos, y el orden de las líneas tampoco está garantizado. Lo que no cambia es la geometría. Por eso `FichaReader` trabaja con rectángulos:

- `PhraseGrouper` junta palabras del mismo renglón cuando el hueco entre ellas es de un espacio normal como mucho (1,2 veces la altura del texto). Una etiqueta y su valor, que están en extremos opuestos del renglón, quedan separados.
- Las etiquetas se buscan con `TextKey`, que pasa el texto a minúsculas, quita tildes y deja solo letras y dígitos, y con distancia de Levenshtein, con más tolerancia cuanto más larga es la palabra. "Genero", "Género" y "Gënero" valen igual.
- Las etiquetas de verdad están en una columna. Se toma la mediana de su X y, si algo más se parece a una etiqueta (un apellido como Polo), se descarta por no estar en esa columna. Tampoco vale una etiqueta a más de cuatro alturas de letra de la columna, aunque sea la única candidata.
- Los números y el código se toman de la frase de su mismo renglón que está más a la derecha. Los textos (residencia, raza, género) juntan todo lo que hay a la derecha de la etiqueta, por si el OCR parte el valor en dos.
- La columna izquierda es lo que queda antes de la tabla, sin los títulos. El código bajo la foto es una frase de una sola palabra con forma de código; si hay varias, gana la que lleva almohadilla y, si no, la más baja. El nombre es el texto con forma de nombre que está justo encima y centrado con él; si no se ha leído el código, se toma el texto de mayor tamaño de la columna, que en la ficha siempre es el nombre.
- El código se lee en la tabla y bajo la foto. Si no coinciden, o si tiene dígitos que pueden ser letras (0 y O, 1 e I, 8 y B), se añade una nota.
- También se anotan una edad fuera de 1 a 119 (y se descarta) y un género que no se reconoce. Si en cualquier parte sale "Editar ficha", la foto no ha cargado y cambia el tercer mensaje.

Una ventaja de esto es que el lector no depende del motor: cualquier `ITextRecognizer` que devuelva palabras con rectángulo sirve, y los tests construyen páginas a mano con `MdcCapture` a partir de las posiciones medidas en una captura real.

## Tres pasadas

`CaptureReader` lee primero la imagen en alto contraste, que es la que mejor sale casi siempre. Si la lectura está completa, termina ahí.

Lo que más se pierde son los números sueltos de ByC, BOLO y arrestos: un dígito solo, lejos de su etiqueta, que el OCR descarta como ruido. Para eso está la segunda pasada. `FichaReader` dice dónde está la etiqueta de cada número que falta y dónde debería estar el valor (el borde derecho se saca de los valores que sí se leyeron). `RowStitcher` recorta los dos trozos de cada fila y los pega uno al lado del otro en una imagen nueva, una fila debajo de otra, ampliada al triple.

Lo probamos en un Windows real: el OCR de Windows descarta un dígito suelto aunque esté en la misma línea que su etiqueta si los separa mucho hueco, y tampoco lo lee recortado aparte. Por eso del trozo del valor solo se copia el último grupo de trazos (las cifras, sin el icono rojo ni el hueco; lo calcula `InkColumns`) y se pega a la etiqueta con el espacio de una palabra normal. Así el OCR lee «ByC Activos 0» como una línea más.

Si aún falta algo, la tercera pasada lee la imagen original y llama a `FichaReading.CompleteWith`. Solo se rellenan los campos que faltaban; lo ya leído no se toca. Si cualquiera de las lecturas vio "Editar ficha", se da la foto por no cargada.

Todo lo que sale de la segunda o la tercera pasada lleva la nota "Leído en otra pasada; compruébalo.", y la ventana lo marca en ámbar. Cada pasada cuesta otra llamada al OCR, así que solo se hace la siguiente cuando falta algo.

## Decisiones

### 1. De .NET Framework 4.8 y WPF a .NET 10 autocontenido y Avalonia

Quien usa Tai es un jugador, no un desarrollador. La descarga tenía que ser pequeña y funcionar sin instalar nada. La 1.x lo resolvió con .NET Framework 4.8 y WPF; la 2.0 tiene que correr también en Linux y llevar su propio OCR, así que pasa a .NET 10 autocontenido con Avalonia, y el tamaño y la instalación se cuidan con las decisiones 6 y 7. El núcleo sigue en netstandard2.0: no cuesta nada mantenerlo así y deja claro que no depende de nada.

Lo que se midió para la 1.x:

- .NET 10 autocontenido en un solo archivo: unos 85 MB.
- .NET 10 dependiente del runtime: obliga a instalar el Desktop Runtime y además lleva unos 25 MB de proyección de WinRT para poder usar el OCR.
- .NET Framework 4.8: unos 120 KB de exe (casi todo es el icono) más 55 KB de `Tai.Core.dll`.

.NET Framework 4.8 viene con Windows 10 desde la versión 1903 y con Windows 11, y se actualiza con Windows Update. Las APIs de WinRT se usan con los contratos de `Microsoft.Windows.SDK.Contracts`, que solo hacen falta al compilar.

El núcleo en netstandard2.0 se escribe con C# moderno, pero le faltan cosas de la biblioteca estándar (por ejemplo `IsExternalInit`, que se define a mano).

### 2. Tesseract dentro de la app, no el OCR de Windows

La 1.x usaba `Windows.Media.Ocr`, que ya está en Windows y lee bien el texto de pantalla, a cambio de pedir al usuario un idioma de Windows con OCR y de no poder ajustar nada. Como el lector es tolerante a errores, marca lo dudoso y deja corregir, cambiar de motor es solo otra implementación de `ITextRecognizer`.

La 2.0 corre también en Linux y no puede pedir al usuario que instale idiomas de Windows, así que el OCR va dentro: `src/Tai.Ocr` implementa `ITextRecognizer` con Tesseract 5.5.1 y el modelo `spa` de tessdata_fast (2,3 MB, incrustado en la DLL y cargado desde memoria), y la preparación de imagen de `OcrImage` está portada a SkiaSharp, que Avalonia ya trae. La imagen compuesta de la segunda pasada y `LastInkGroup` son los mismos. El punto de entrada es `OcrEngine.Load()`, que lanza `OcrUnavailableException` con un mensaje para el usuario si la biblioteca no carga. La instancia devuelta hace cada lectura en el pool de hilos y las pasa de una en una por el motor, así que vale una para toda la app.

Se midieron dos motores con las capturas reales y la de ejemplo. Tesseract a 2x con texto disperso (`--psm 11`) y la compuesta a 3x como bloque (`--psm 6`) lee los nueve campos, incluidos los dígitos sueltos, que es lo que fallaba. PP-OCR sobre ONNX Runtime habría obligado a escribir aquí la detección de líneas y el troceado en palabras, con un runtime de más de 20 MB por sistema y sin ventaja clara en texto de pantalla. Dentro de Tesseract, ningún paquete de NuGet valía tal cual: `Tesseract` solo trae nativos de Windows, y `TesseractOCR` 5.5.x los trae de Linux pero dependen de libarchive, libcurl y las bibliotecas de imagen del sistema, y en Windows del runtime de Visual C++. Por eso `libtesseract.so` y `tesseract.dll` se compilan con `tools/build-tesseract.sh`: zig como compilador cruzado, leptonica estática y sin bibliotecas de imagen (la imagen entra ya decodificada), sin motor antiguo, sin OpenMP y sin ScrollView. En Linux solo piden glibc 2.17; en Windows, la CRT universal que trae el sistema. La DLL lleva ficha de versión (`tools/tesseract.rc`), para que Windows muestre qué es y de qué versión, y el script comprueba la suma SHA-256 de zig, leptonica y tesseract antes de usar lo que descarga. Pesan unos 3 MB cada una y están en `src/Tai.Ocr/runtimes`; al publicar con un RID va solo la que toca.

Medido aquí en Linux, una ficha tarda entre 0,4 y 0,8 s con las dos pasadas y el proceso no pasa de 160 MB. Lo que peor lleva Tesseract es la Q de 13 píxeles del código, que a veces sale como O; por eso el código queda marcado para revisar cuando la tabla y el pie de la foto no coinciden o solo se ha podido leer bajo la foto.

### 3. Ninguna dependencia de terceros en tiempo de ejecución

La app publicada lleva el runtime de .NET, Avalonia con SkiaSharp, el Tesseract compilado a medida con su modelo y Velopack, y nada más: ninguno de ellos manda datos a ningún sitio y todos van fijados por versión y lock file. El resto de paquetes son de tests.

Menos código ajeno que vigilar, una descarga pequeña y nada que actualizar en el equipo del usuario. El precio es escribir a mano cosas pequeñas: la distancia de Levenshtein, la base del MVVM o la lectura de los ajustes con `DataContractJsonSerializer`.

### 4. MVVM sin frameworks

La ventana sigue MVVM con lo que ya traen .NET y Avalonia (`INotifyPropertyChanged`, `ICommand` y bindings) y un par de clases base propias de pocas líneas. Un framework como CommunityToolkit.Mvvm ahorraría algo de código repetido, pero sería una dependencia más para un par de ventanas, y va en contra de la decisión 3.

### 5. El informe TI se dibuja en Tai con la plantilla de la web

La primera versión abría fiscalia-documento con los datos en el enlace, pero obligaba a pasar por el navegador y a pegar la foto a mano. Ahora la plantilla está en `Informes/ReportPage.axaml`, con los mismos campos, colores y valores de partida que `TiFacialTemplate.tsx` en la web; si uno cambia hay que cambiar el otro. Los textos que salen de la ficha (`TiReport` en el núcleo) son `DerivedText`: siguen a la ficha hasta que el usuario los toca, y una captura nueva los repone.

La misma página sirve para la ventana del informe y para la imagen: `ReportImage` la mide fuera de pantalla y la pinta en un `RenderTargetBitmap` al doble de resolución, con `IsExport` para que no salgan las pistas de los campos vacíos. `ReportPdf` mete esa misma imagen en un PDF de una página con SkiaSharp, de modo que el PNG y el PDF son idénticos; un PDF vectorial exigiría pintar los controles de Avalonia sobre un lienzo de Skia, que Avalonia no expone. La foto de la ficha se recorta con la posición aproximada que da `FichaReader`, ajustada mirando los píxeles (`FacePhoto`): la estimación es cuadrada, pero la búsqueda llega bastante más arriba porque hay fotos más altas que anchas, y se para en la franja de fondo que separa la foto de la cabecera.

Antes de copiar o guardar, `ReportViewModel` pide lo que falte a través de una función que le da `MainViewModel`, que es quien conoce la ficha y el informe: junta en `ReportDatum` cada dato vacío (ticket, coincidencia, quién firma, quién pide y los campos de la ficha sin leer) y `MainWindow` los muestra en `ReportDataWindow`. Lo escrito solo se aplica al aceptar; si el usuario lo deja para luego, no se genera nada.

### 6. Velopack para instalar y actualizar

La 2.0 tenía que instalarse con un doble clic, sin permisos de administrador, actualizarse sola y no dejar versiones viejas por el equipo. Las opciones eran seguir con el zip (nada de eso), MSIX (firma obligatoria, y Microsoft Store o un certificado propio), Squirrel (abandonado) o Velopack, su sucesor: se mantiene (1.2.161, de septiembre de 2026), tiene biblioteca para .NET 8 a 10 y herramienta de línea de comandos (`vpk`), y hace lo que hace falta en los dos sistemas:

- Windows: `Tai-win-Setup.exe` instala en `%LocalAppData%\Tai` sin pedir permisos, con acceso directo en el escritorio y en el menú Inicio y entrada en Aplicaciones instaladas. La app vive en `current\`; al actualizar se sustituye la carpeta entera y la versión anterior desaparece. `Tai-win-Portable.zip` es lo mismo sin instalar, y se actualiza igual.
- Linux: un `Tai.AppImage` que se ejecuta sin instalar. Al actualizar, el actualizador sustituye el propio archivo.
- Actualizaciones desde GitHub Releases, sin servidor propio: la app lee `releases.{canal}.json` de la última release y baja el paquete delta (solo lo que cambió, comprimido con zstd) o, si no puede, el completo.

Lo que no hace: firmar (ver el [plan SSDLC](seguridad/plan-ssdlc.md#publicación)) ni comprobar firmas. Comprueba el SHA-256 de cada paquete contra el feed, y el feed llega por TLS desde GitHub.

Lo probamos con una app Avalonia mínima: dos versiones empaquetadas con `vpk pack` en una carpeta, la 2.0.0 ejecutándose como AppImage y la carpeta como fuente de actualizaciones. A los 164 ms la app avisó «Tai se actualizará a la 2.0.1 al cerrar.»; al cerrar, el actualizador sustituyó el AppImage y la siguiente ejecución ya era la 2.0.1. El delta entre dos versiones con un cambio trivial ocupó 46 KB, frente a los 31 MB del paquete completo.

Cómo encaja en la app: `VelopackApp.Build().Run()` es la primera línea de `Main`, porque Velopack relanza el ejecutable con argumentos propios al instalar, actualizar y desinstalar y termina el proceso ahí mismo. `Updater` comprueba una vez por arranque, 15 segundos después de abrir para no competir con la carga del OCR, con 30 segundos de plazo para la comprobación y 10 minutos para la descarga, con un reintento. Si Tai no está instalado (al ejecutarlo desde la carpeta de compilación) no toca la red. Nunca se aplica nada con la app abierta: al cerrar, `ApplyOnExit` deja al actualizador esperando a que el proceso termine. Velopack guarda una copia del paquete instalado para los deltas y un registro: en Windows en `%LocalAppData%\Tai\packages` y `%LocalAppData%\Tai\velopack.log`; en Linux en `/var/tmp/velopack/Tai/packages` y `/tmp/velopack_Tai.log`.

### 7. Publicación autocontenida, compilada de antemano y recortada

La decisión 1 (nada de .NET autocontenido por sus 85 MB) deja de valer con Avalonia, que no existe para .NET Framework. Lo que sigue es la idea: que la descarga, el disco y el arranque pesen lo menos posible. Se midió con una app Avalonia mínima (Avalonia 12.2.1, .NET 10.0.16, linux-x64, autocontenida; el arranque es hasta que la ventana se abre, media de tres ejecuciones bajo Xvfb):

| Publicación | Carpeta | AppImage | Arranque | Memoria |
| --- | --- | --- | --- | --- |
| Tal cual | 102 MB, 220 archivos | 49,7 MB | 560 ms | 150 MB |
| ReadyToRun | 117 MB | 56,3 MB | 335 ms | 143 MB |
| ReadyToRun y recorte parcial | 61 MB, 80 archivos | 31,6 MB | 315 ms | 125 MB |
| ReadyToRun en un solo archivo | 137 MB, 1 archivo | — | 240 ms | 156 MB |

Lo que se decidió, en `src/Tai.App/publicacion.props`:

- `PublishReadyToRun`: arranca en la mitad de tiempo. El 15 % más de disco se recupera de sobra con el recorte.
- `PublishTrimmed` en modo `partial`: solo se recorta lo que se declara recortable (el runtime, Avalonia y `Tai.Updates`); una biblioteca que no lo declare va entera. En la app mínima el modo `full` recortaba exactamente lo mismo, así que no compensa su riesgo con el motor de OCR. Avalonia aguantó el recorte sin avisos ni fallos. `BuiltInComInteropSupport`, que traen las plantillas de Avalonia, no es compatible con el recorte (aviso IL2026, y aquí los avisos son errores) y Avalonia no lo necesita.
- `InvariantGlobalization`: Tai habla solo español y no formatea nada según la región. Sin ICU arranca algo antes y usa 4 MB menos.
- Nada de un solo archivo: arranca antes, pero cada actualización sería el archivo entero (los deltas comparan archivo a archivo), Velopack no puede inspeccionar el ejecutable y las bibliotecas nativas se extraen a una carpeta temporal en cada versión.
- `UseSystemResourceKeys` se descartó: no se midió ningún ahorro y convierte los mensajes de error de .NET en claves ilegibles, que acabarían en la ventana de error y en el informe de diagnóstico.
- Sin pdb en la publicación (`DebugType` none en Release y fuera los símbolos nativos de SkiaSharp, 100 MB en Windows). Velopack ya los dejaba fuera del paquete, así que al usuario no le cambia nada; a la CI le ahorra subirlos.
- `TieredCompilation` se queda como viene.

En el equipo del usuario quedan la carpeta de la app (unos 60 MB en la app mínima, más lo que pese el OCR) y la copia comprimida del paquete instalado que Velopack guarda para los deltas (unos 30 MB).
