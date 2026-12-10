# Plan de desarrollo seguro (SSDLC)

Cómo se trata la seguridad en Tai en cada fase, desde los requisitos hasta el mantenimiento. Es un proyecto pequeño con un mantenedor, así que el plan se limita a lo que de verdad se hace o está previsto. Lo que falta está al final, en Pendiente.

Última revisión: 10 de diciembre de 2026, versión 1.0.0.

## Requisitos de seguridad

Cada requisito dice cómo se comprueba hoy.

- R1. Tai no abre conexiones de red: ni telemetría, ni comprobación de actualizaciones, ni cuentas. Se comprueba en la revisión de código. `Directory.Build.props` quita además `System.Net.Http` de los usings implícitos, para que usar la red tenga que ser algo explícito.
- R2. Las imágenes se procesan en memoria y nunca se escriben a disco, ni como temporales. Revisión de código.
- R3. El único archivo que Tai escribe es `%AppData%\Tai\ajustes.json`, con dos cadenas: el nombre del programa y el alcance. El modo `--diagnostico` escribe además el informe en la ruta que le indica el usuario. Revisión de código.
- R4. Una imagen de más de 20 MB, de más de 40 megapíxeles o más alargada de 20 a 1 se rechaza antes de decodificarla (el tamaño se lee de la cabecera). Solo se aceptan PNG, JPG, BMP, GIF y TIFF, se decodifican con WIC y nunca a más de `OcrEngine.MaxImageDimension` ni de 6000 píxeles por lado. Un archivo que no se puede decodificar da un aviso en la ventana, no un cierre. Prueba manual antes de cada release.
- R5. Todo texto que acaba en un mensaje pasa por `ChatText.Clean`: sin saltos de línea, caracteres de control ni de formato (los de ancho cero, por ejemplo), sin `/` al principio y con 60 caracteres como mucho por campo. El nombre del programa y el alcance, con 30 como mucho. Tests de `ChatTextTests` y `RoleGeneratorTests.Never_splits_a_message_even_if_a_field_tries_to`.
- R6. Cada mensaje es una sola línea que empieza por `/me` o `/do`, fijado en el código. Tai no pega ni envía nada al juego: el usuario ve el mensaje y lo pega a mano. Tests de `RoleGeneratorTests`.
- R7. Un mensaje con un campo vacío lleva un hueco visible (`[código]`) y no se puede copiar. Los campos dudosos se resaltan. Tests de `RoleGeneratorTests` y `FichaReaderTests`; el resaltado, prueba manual.
- R8. El portapapeles solo se lee cuando el usuario pulsa Ctrl+V o después de pulsar Recortar, y solo se aceptan formatos de imagen o una ruta de archivo. Solo se escribe al copiar un mensaje. Revisión de código y prueba manual.
- R9. `ajustes.json` se lee con un tipo `DataContract` fijo de dos cadenas. Los valores se limpian y se recortan como en R5, y ante cualquier error (archivo corrupto, tipos que no cuadran, valores vacíos) se usan los valores por defecto. `RoleGeneratorTests.An_empty_template_falls_back_to_FaceSDK` cubre la parte del núcleo.
- R10. Sin dependencias de terceros en tiempo de ejecución. Las de compilación y tests, con versión centralizada y lock files. Revisión de cada PR que toque `Directory.Packages.props`.
- R11. Las releases solo salen de `release.yml` a partir de una etiqueta, con hashes, SBOM y atestaciones. Nunca se sube un binario compilado a mano.
- R12. Tai no interactúa con el juego: no lee su memoria, no inyecta nada y no envía pulsaciones de teclado.

## Diseño

El análisis de amenazas está en [modelo-de-amenazas.md](modelo-de-amenazas.md). Se revisa cuando cambia alguna de estas cosas:

- Una entrada nueva (otro formato de imagen, otra forma de cargar capturas, otro archivo que se lea).
- Un archivo nuevo que se escriba.
- Una dependencia nueva, de cualquier tipo.
- Un cambio en los workflows de `.github/`.

Dos decisiones de diseño reducen la superficie de ataque. La lógica que interpreta datos no fiables (el texto del OCR) vive en `Tai.Core`, sin acceso a Windows, disco ni red, y se prueba sola. Y la imagen la decodifica Windows, no código nuestro ni de terceros. Los motivos están en [arquitectura.md](../arquitectura.md#decisiones).

## Implementación

Lo que impone el build (`Directory.Build.props` y `.editorconfig`):

- `Nullable` activado y `TreatWarningsAsErrors`: un posible null sin tratar no compila.
- `AnalysisLevel=latest-recommended`: el conjunto recomendado de reglas de los analizadores de .NET (diseño, fiabilidad, rendimiento y parte de las de seguridad), también como errores.
- `EnforceCodeStyleInBuild` con las reglas de `.editorconfig`.
- Builds deterministas y `ContinuousIntegrationBuild` en la CI.
- Gestión central de paquetes con `CentralPackageTransitivePinningEnabled` y `packages.lock.json` en cada proyecto.

Reglas de código propias de Tai, que se comprueban en la revisión:

- Nada de APIs de red: `HttpClient`, `WebClient`, sockets ni `Windows.Web`.
- Los bytes de la imagen no salen de memoria. Nada de archivos temporales.
- El único proceso o URI que lanza Tai es la URI fija `ms-screenclip:`. Nunca se pasa al lanzador de Windows ni a `Process.Start` algo construido con datos de entrada.
- Para leer `ajustes.json`, solo el tipo fijo de ajustes. Nada de `BinaryFormatter`, tipos polimórficos ni nombres de tipo dentro del JSON.
- Ningún valor llega a un mensaje sin pasar por `ChatText.Clean` (en `RoleGenerator`, a través de `Slots`).
- Cualquier texto nuevo configurable va en `RoleTemplate`, limpio, con longitud máxima y con valor por defecto.

Reglas para `.github/`:

- Cada workflow declara `permissions` con lo mínimo que necesita. Solo `release.yml` pide escritura.
- Los workflows que se lanzan con PR no usan secretos.

Todo cambio entra por PR con la CI en verde y lo revisa el mantenedor. Se mira con más cuidado cualquier PR que toque `ChatText`, la carga de imágenes, el portapapeles, los ajustes, `Directory.Packages.props`, los lock files o `.github/`.

## Verificación

En cada PR y en cada push a `main` (`ci.yml`, en `windows-latest`):

- Restauración con `--locked-mode`: si un paquete no coincide con el lock file, falla.
- Build en Release con los avisos como errores.
- Tests en net10.0 y net48.
- `dotnet format --verify-no-changes`.
- `dotnet list package --vulnerable --include-transitive`, que busca paquetes con vulnerabilidades conocidas, incluidas las dependencias transitivas.
- Prueba de humo del ejecutable: `Tai.exe --diagnostico` con `docs/img/ficha-ejemplo.png`, una captura sintética con datos inventados. Tiene que devolver 0. Es lo único que ejecuta el OCR real de Windows en la CI.

Además:

- `codeql.yml`: CodeQL para C# con el conjunto `security-and-quality`, en cada push, en cada PR y una vez a la semana.
- `dependency-review.yml`: en cada PR revisa las dependencias que se añaden o cambian y avisa de las que tienen vulnerabilidades conocidas.

La ventana no tiene tests automáticos. Antes de cada release se prueba a mano en Windows con el build de `dotnet publish`:

- Las cuatro formas de cargar una captura: Ctrl+V, Recortar, arrastrar y Abrir….
- Un archivo de más de 20 MB y un archivo que no es una imagen con extensión `.png`: aviso en la ventana, sin cierre.
- Una ficha con un campo vacío: hueco visible y botón Copiar desactivado.
- Copiar con los botones y con Ctrl+1 a Ctrl+4, y pegar en un editor de texto para ver que cada mensaje es una línea.
- Cambiar el nombre del programa y el alcance, cerrar y volver a abrir. Luego estropear `ajustes.json` a mano y comprobar que vuelven los valores por defecto.
- Windows sin idiomas de OCR (una máquina virtual sirve): aviso claro.

## Publicación

Pasos para sacar una versión:

1. Subir `<Version>` en `Directory.Build.props` y pasar las entradas de "Sin publicar" del `CHANGELOG.md` a la nueva versión, en un PR.
2. Con el PR fusionado y la CI en verde, hacer la prueba manual de la sección anterior.
3. Crear la etiqueta `vX.Y.Z` sobre ese commit de `main` y subirla, o lanzar `release.yml` a mano desde Actions sobre `main` (Run workflow), que crea la etiqueta con la versión de `Directory.Build.props`.
4. `release.yml` compila, empaqueta `Tai-X.Y.Z-win.zip`, genera `SHA256SUMS.txt` y un SBOM en formato CycloneDX, crea las atestaciones de GitHub de procedencia del build y del SBOM, y publica la release.
5. El mantenedor baja el zip de la release y lo verifica como lo haría un usuario: `Get-FileHash` contra `SHA256SUMS.txt` y `gh attestation verify Tai-X.Y.Z-win.zip --repo SX110903/facesdk`.

Lo que el usuario puede comprobar hoy es que el zip no ha cambiado desde que se publicó (hash) y que lo construyó el workflow de este repositorio a partir de un commit concreto (atestación). Lo que no tiene todavía es firma Authenticode, así que Windows no puede atribuir el ejecutable a nadie y SmartScreen avisa.

Plan para la firma:

1. Solicitar el programa gratuito para código abierto de SignPath Foundation.
2. Añadir a `release.yml` la firma de `Tai.exe` y `Tai.Core.dll` antes de empaquetar, de forma que los hashes y las atestaciones se calculen sobre los archivos firmados.
3. Documentar en el README cómo ver la firma (Propiedades > Firmas digitales, o `Get-AuthenticodeSignature`).

La firma no quita el aviso de SmartScreen desde el primer día: la reputación se gana con descargas. Pero sí deja comprobar quién firmó el ejecutable y añade un control fuera de GitHub.

## Respuesta a incidentes

Los fallos llegan por el aviso privado de GitHub descrito en [SECURITY.md](../../SECURITY.md), o por las alertas de Dependabot y CodeQL.

1. Confirmar la recepción en 72 horas como mucho.
2. Reproducirlo y valorar la gravedad con CVSS en el propio advisory.
3. Corregir en el fork privado temporal que crea el advisory. Primero un test que reproduzca el problema; luego la corrección.
4. Sacar una versión de parche por el proceso normal de publicación, con la entrada en la sección "Seguridad" del `CHANGELOG.md`. Objetivo: 30 días para gravedad alta o crítica.
5. Publicar el advisory el mismo día que la versión, pedir CVE a GitHub si corresponde y dar crédito a quien lo reportó si quiere.

Si el problema es un artefacto publicado o el propio pipeline (un zip que no cuadra con su hash, una acción o un paquete comprometidos, un token filtrado):

1. Retirar los archivos de la release afectada y avisar en el repositorio y en un advisory.
2. Revisar los logs de Actions y los permisos, y revocar los tokens que pudieran estar expuestos.
3. Volver a construir desde un commit revisado con una versión nueva. Nunca se reutiliza un número de versión.

Después de cada incidente se añade la amenaza al modelo si no estaba y se revisa qué regla de este plan lo habría evitado.

## Mantenimiento

- Dependabot abre PR una vez a la semana para los paquetes NuGet y para las acciones de GitHub. Se revisan a mano: notas de la versión, lock files actualizados y CI en verde. Ninguno de esos paquetes acaba en el zip, pero un paquete de compilación comprometido sí podría alterar el binario.
- SDK de .NET: .NET 10 es LTS, con soporte hasta noviembre de 2028. `global.json` fija la versión mínima y se sube cuando sale un parche del SDK con correcciones de seguridad (Microsoft los publica el segundo martes de cada mes).
- .NET Framework 4.8 es un componente de Windows y recibe parches por Windows Update. Su soporte va ligado al de la versión de Windows donde está instalado. En cada versión mayor de Tai se revisa si Microsoft ha anunciado cambios.
- Windows 10 dejó de tener soporte general el 14 de octubre de 2025. Tai sigue funcionando ahí, pero en un Windows sin parches el decodificador de imágenes y el OCR tampoco se parchean. Está en los riesgos residuales del modelo de amenazas.
- Este plan y el modelo de amenazas se revisan con cada versión mayor, cuando cambian los workflows y, como mínimo, una vez al año.

## Pendiente

- Fijar las acciones de GitHub a un SHA de commit en lugar de a la etiqueta de versión mayor. Dependabot sabe actualizar los SHA, así que no cuesta mantenimiento.
- Firma Authenticode con SignPath Foundation (ver Publicación).
- Tests automáticos de la ventana con UI Automation, con la herramienta que haga falta solo como dependencia de test.
- Fuzzing de `FichaReader`: generar `OcrPage` aleatorias (palabras, posiciones y caracteres raros) y comprobar que nunca lanza excepción, que cada mensaje resultante es una sola línea que empieza por `/me` o `/do` y que ningún campo pasa de 60 caracteres.
- Probar la carga con imágenes de dimensiones extremas que ocupan poco (bombas de descompresión) y medir la memoria.
