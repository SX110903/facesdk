# Arquitectura

Tai tiene dos proyectos y uno de tests:

- `src/Tai.Core` (netstandard2.0, sin dependencias). Todo lo que se puede probar sin Windows: el modelo de la página de OCR, la lectura de la ficha y la generación de los mensajes. No sabe nada de imágenes, de WPF ni de WinRT.
- `src/Tai.Ocr` (net10.0). El OCR de la 2.0: Tesseract incluido, con el modelo de español y la preparación de imagen en SkiaSharp. Ver la decisión 2 bis.
- `src/Tai` (WPF sobre .NET Framework 4.8, genera `Tai.exe`). La ventana, la carga de imágenes, el adaptador de OCR con `Windows.Media.Ocr`, el portapapeles, los ajustes y el modo `--diagnostico`.
- `tests/Tai.Core.Tests` (xUnit v3, net10.0 y net48). Solo prueba `Tai.Core`. La ventana no tiene tests automáticos; la CI solo comprueba que abre con `--diagnostico`.
- `tests/Tai.Ocr.Tests` (xUnit v3, net10.0). Dibuja fichas con SkiaSharp y datos inventados, las pasa por `CaptureReader` con el motor incluido y comprueba los nueve campos; también lee `docs/img/ficha-ejemplo.png`. Con `TAI_CAPTURAS` apuntando a una carpeta de capturas reales, que no están en el repositorio, las comprueba también.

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
  -> adaptador de OCR (ITextRecognizer, Windows.Media.Ocr)   -> OcrPage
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

### 1. .NET Framework 4.8 y WPF, no .NET 10 autocontenido

Quien usa Tai es un jugador, no un desarrollador. La descarga tenía que ser pequeña y funcionar sin instalar nada.

Lo medimos antes de decidir:

- .NET 10 autocontenido en un solo archivo: unos 85 MB.
- .NET 10 dependiente del runtime: obliga a instalar el Desktop Runtime y además lleva unos 25 MB de proyección de WinRT para poder usar el OCR.
- .NET Framework 4.8: unos 120 KB de exe (casi todo es el icono) más 55 KB de `Tai.Core.dll`.

.NET Framework 4.8 viene con Windows 10 desde la versión 1903 y con Windows 11, y se actualiza con Windows Update. Las APIs de WinRT se usan con los contratos de `Microsoft.Windows.SDK.Contracts`, que solo hacen falta al compilar.

A cambio, el núcleo tiene que ser netstandard2.0. Se escribe con C# moderno, pero faltan cosas de la biblioteca estándar (por ejemplo `IsExternalInit`, que se define a mano) y hay que tener cuidado con APIs que solo existen en .NET moderno. Por eso los tests se pasan también en net48.

### 2. Windows.Media.Ocr, no Tesseract incluido

Tesseract habría supuesto llevar sus modelos de idioma (más de 30 MB para español e inglés) y bibliotecas nativas de terceros que habría que mantener al día. `Windows.Media.Ocr` ya está en Windows, funciona sin conexión y para texto de pantalla limpio como el del MDC lee bien.

El coste: el usuario necesita un idioma de Windows con OCR (español o inglés), la calidad depende de Microsoft y no se puede ajustar el motor. Por eso el lector es tolerante a errores, marca lo dudoso y deja corregir. Si algún día hay que cambiar de motor, basta con otra implementación de `ITextRecognizer`.

### 2 bis. En la 2.0, Tesseract dentro de la app

La 2.0 corre también en Linux y no puede pedir al usuario que instale idiomas de Windows, así que el OCR va dentro: `src/Tai.Ocr` implementa `ITextRecognizer` con Tesseract 5.5.1 y el modelo `spa` de tessdata_fast (2,3 MB, incrustado en la DLL y cargado desde memoria), y la preparación de imagen de `OcrImage` está portada a SkiaSharp, que Avalonia ya trae. La imagen compuesta de la segunda pasada y `LastInkGroup` son los mismos. El punto de entrada es `OcrEngine.Load()`, que lanza `OcrUnavailableException` con un mensaje para el usuario si la biblioteca no carga. La instancia devuelta hace cada lectura en el pool de hilos y las pasa de una en una por el motor, así que vale una para toda la app.

Se midieron dos motores con las capturas reales y la de ejemplo. Tesseract a 2x con texto disperso (`--psm 11`) y la compuesta a 3x como bloque (`--psm 6`) lee los nueve campos, incluidos los dígitos sueltos, que es lo que fallaba. PP-OCR sobre ONNX Runtime habría obligado a escribir aquí la detección de líneas y el troceado en palabras, con un runtime de más de 20 MB por sistema y sin ventaja clara en texto de pantalla. Dentro de Tesseract, ningún paquete de NuGet valía tal cual: `Tesseract` solo trae nativos de Windows, y `TesseractOCR` 5.5.x los trae de Linux pero dependen de libarchive, libcurl y las bibliotecas de imagen del sistema, y en Windows del runtime de Visual C++. Por eso `libtesseract.so` y `tesseract.dll` se compilan con `tools/build-tesseract.sh`: zig como compilador cruzado, leptonica estática y sin bibliotecas de imagen (la imagen entra ya decodificada), sin motor antiguo, sin OpenMP y sin ScrollView. En Linux solo piden glibc 2.17; en Windows, la CRT universal que trae el sistema. Pesan unos 3 MB cada una y están en `src/Tai.Ocr/runtimes`; al publicar con un RID va solo la que toca.

Medido aquí en Linux, una ficha tarda entre 0,4 y 0,8 s con las dos pasadas y el proceso no pasa de 160 MB. Lo que peor lleva Tesseract es la Q de 13 píxeles del código, que a veces sale como O; por eso el código queda marcado para revisar cuando la tabla y el pie de la foto no coinciden o solo se ha podido leer bajo la foto.

### 3. Ninguna dependencia de terceros en tiempo de ejecución

El zip lleva `Tai.exe`, `Tai.Core.dll` y `Tai.exe.config`, y nada más. Los únicos paquetes son de compilación (`Microsoft.NETFramework.ReferenceAssemblies` y `Microsoft.Windows.SDK.Contracts`) y de tests (`xunit.v3`).

Menos código ajeno que vigilar, una descarga pequeña y nada que actualizar en el equipo del usuario. El precio es escribir a mano cosas pequeñas: la distancia de Levenshtein, la base del MVVM o la lectura de los ajustes con `DataContractJsonSerializer`.

### 4. MVVM sin frameworks

La ventana sigue MVVM con lo que ya trae WPF (`INotifyPropertyChanged`, `ICommand` y bindings) y un par de clases base propias de pocas líneas. Un framework como CommunityToolkit.Mvvm ahorraría algo de código repetido, pero sería una dependencia más dentro del zip para una sola ventana, y va en contra de la decisión 3.

### 5. El informe TI se dibuja en Tai con la plantilla de la web

La primera versión abría fiscalia-documento con los datos en el enlace, pero obligaba a pasar por el navegador y a pegar la foto a mano. Ahora la plantilla está en `Informes/ReportPage.xaml`, con los mismos campos, colores y valores de partida que `TiFacialTemplate.tsx` en la web; si uno cambia hay que cambiar el otro. Los textos que salen de la ficha (`TiReport` en el núcleo) son `DerivedText`: siguen a la ficha hasta que el usuario los toca, y una captura nueva los repone.

La misma página sirve para la ventana del informe y para la imagen: `ReportImage` la mide fuera de pantalla y la pinta en un `RenderTargetBitmap` al doble de resolución, con `IsExport` para que no salgan las pistas de los campos vacíos. La foto de la ficha se recorta con la posición aproximada que da `FichaReader`, ajustada mirando los píxeles (`FacePhoto`).
