# Cómo contribuir

Gracias por echar una mano. Antes de ponerte con algo grande, abre un issue y lo hablamos: así no se pierde trabajo si la idea no encaja.

## Entorno

- SDK de .NET 10. La versión mínima está en `global.json` (`10.0.100`, con `rollForward: latestFeature`).
- Linux o Windows de 64 bits para ejecutar la app. Los tests de net48 solo corren en Windows.
- Cualquier editor que entienda .NET 10 y archivos `.slnx`.

En macOS se compila todo y se pasan los tests de net10.0, pero la app no se publica para ese sistema. Avalonia manda datos de uso al compilar; para no mandarlos, exporta `AVALONIA_TELEMETRY_OPTOUT=1` (la CI lo hace).

## Comandos

```sh
dotnet restore Tai.slnx --locked-mode
dotnet build Tai.slnx -c Release
dotnet test --solution Tai.slnx -c Release
dotnet format Tai.slnx --verify-no-changes
```

En Linux y macOS, `dotnet test` lleva `-f net10.0`, porque los tests de net48 necesitan Windows. `dotnet format Tai.slnx` sin `--verify-no-changes` arregla el formato.

Para probar el ejecutable con la captura de ejemplo, igual que hace la CI (en Windows, `-r win-x64` y `publish\Tai.exe`):

```sh
dotnet publish src/Tai.App/Tai.App.csproj -c Release -r linux-x64 --self-contained -o publish
xvfb-run -a ./publish/Tai --diagnostico informe.txt docs/img/ficha-ejemplo.png
```

Tiene que dar 0. Con 1, mira qué dice `informe.txt`.

Para crear el instalador o el AppImage como hace `release.yml` (en Linux hacen falta `squashfs-tools` y `zstd`):

```sh
dotnet tool restore
dotnet vpk pack --packId Tai --packVersion 2.0.0 --packDir publish --mainExe Tai --icon docs/img/icono.png --outputDir releases
```

En Windows, `--mainExe Tai.exe --icon docs/img/icono.ico`. Dos `vpk pack` seguidos en la misma carpeta dejan además el paquete delta, y `Updater.ForFolder("releases")` sirve para probar una actualización de verdad desde esa carpeta antes de publicar nada.

## Paquetes

Las versiones están en `Directory.Packages.props` y cada proyecto tiene su `packages.lock.json`. La CI restaura con `--locked-mode`, así que si cambias una versión ejecuta `dotnet restore --force-evaluate` y sube también los lock files.

En tiempo de ejecución Tai lleva Avalonia, el motor de OCR y Velopack, y nada más. Un paquete nuevo que acabe dentro del instalador necesita un issue previo explicando por qué no se puede hacer sin él.

Las herramientas de la CI (`vpk` y CycloneDX) están fijadas en `.config/dotnet-tools.json`. `vpk` tiene que llevar la misma versión que el paquete Velopack de `Directory.Packages.props`; `release.yml` lo comprueba.

## Estilo de código

El build trata los avisos como errores, con `Nullable` activado, `AnalysisLevel=latest-recommended` y `EnforceCodeStyleInBuild`. Las reglas de `.editorconfig` que más se notan:

- Namespaces de archivo (`namespace Tai.Core.Fichas;`).
- `using` fuera del namespace, con los de `System` primero.
- Llaves siempre, también en un `if` de una línea. La llave de apertura va en su propia línea.
- Campos privados en `_camelCase`. Constantes y `static readonly` en PascalCase.
- Sin `this.`. Campos `readonly` cuando se pueda.
- 4 espacios en C#, 2 en XML, JSON y YAML. UTF-8 y finales de línea LF.

Además:

- Identificadores en inglés, salvo las palabras del dominio que no tienen buena traducción: `Ficha`, `ByC`, `Bolo`.
- Comentarios y textos de la interfaz en español. CA1303 está desactivado por eso.
- Los comentarios explican por qué, no qué. Si hace falta explicar qué hace un bloque, suele ser mejor sacarlo a un método con buen nombre.
- Los nombres de los tests son frases en inglés con guiones bajos: `Reads_numbers_next_to_the_alert_icon`.

## Tests

Todo cambio en `Tai.Core` lleva un test que falle sin el cambio. Los tests usan páginas de OCR sintéticas: `MdcCapture` construye la página con las posiciones medidas en una captura real, y basta con cambiar el campo que interese:

```csharp
var page = new MdcCapture { Age = "2O", AlertIcons = true }.ToPage();
```

No subas capturas reales al repositorio ni uses nombres o códigos de personajes de otros jugadores en los tests. Si una captura real falla, abre un issue con el informe de `--diagnostico` y tapa lo que no quieras publicar.

La ventana (`src/Tai`) no tiene tests automáticos. Si la tocas, pruébala a mano en Windows y cuenta en el PR qué has probado: las cuatro formas de cargar una captura, la edición de campos, los botones Copiar y los atajos.

## Añadir un campo de la ficha

1. Añade el valor a `FichaField` y la propiedad a `Ficha`, y complétalo en `Has`, `WithFieldFrom` y `FichaFields.Describe`. Los `switch` lanzan excepción con un campo desconocido, así que un hueco aquí se ve en los tests.
2. Si el campo sale en la tabla de la derecha, añade su etiqueta a `FichaReader.Labels`. Las palabras clave van en minúsculas y sin tildes, como las deja `TextKey.From`. Ojo con las de tres letras o menos: no admiten ningún error de OCR.
3. Si el valor necesita conversión (un número, una lista cerrada), va en `OcrValues`.
4. Añade la fila a `MdcCapture` y tests en `FichaReaderTests`, al menos el caso limpio y uno con un error típico de OCR.
5. Si el dato va en los mensajes, pásalo por `Slots.Text` o `Slots.Count` en `RoleGenerator` y dale un hueco en `Slots.Placeholder`.
6. Añade el campo editable en la ventana.

## Cambiar el texto de los mensajes

El texto exacto de los cuatro mensajes está fijado en `RoleGeneratorTests.Writes_the_four_messages_used_in_game`. Un cambio de redacción tiene que actualizar ese test y explicar en el PR por qué (normalmente, que el formato del servidor ha cambiado).

Reglas que no se negocian:

- Cada mensaje es una sola línea.
- Cualquier valor que venga del OCR, del usuario o de `ajustes.json` entra por `Slots` o por `ChatText.Clean`, nunca directamente en el texto. Si no, un salto de línea en un campo partiría el pegado en dos mensajes y el segundo podría ser otro comando.
- Si quieres hacer configurable otro texto, va en `RoleTemplate`, limpio y con longitud máxima, y con un valor por defecto si llega vacío.

## Pull requests

Antes de abrir el PR:

- [ ] `dotnet build Tai.slnx -c Release` compila sin avisos.
- [ ] Los tests pasan (net10.0 como mínimo; net48 si estás en Windows).
- [ ] `dotnet format Tai.slnx --verify-no-changes` no da cambios.
- [ ] Los cambios en `Tai.Core` tienen tests.
- [ ] Si tocas la ventana, la has probado en Windows y lo cuentas en el PR.
- [ ] No hay capturas reales ni datos de jugadores.
- [ ] Si cambian paquetes, los `packages.lock.json` están actualizados.
- [ ] Hay una línea en `CHANGELOG.md`, en la sección Sin publicar.
- [ ] Si cambia cómo se usa Tai, el README está al día. Si hay una entrada nueva, un archivo nuevo que se escriba o una dependencia nueva, también el [modelo de amenazas](docs/seguridad/modelo-de-amenazas.md).

Un PR por tema. Si arreglas un fallo y de paso reorganizas un archivo, mejor en dos PR.

## Mensajes de commit

En español y en imperativo, empezando por el verbo: Añade, Corrige, Cambia, Quita, Mueve, Documenta. La primera línea, de 72 caracteres como mucho y sin punto final. Si hace falta, una línea en blanco y luego el porqué.

```
Corrige Recortar cuando el portapapeles ya tenía una imagen

Tai tomaba la imagen anterior como si fuera el recorte nuevo. Ahora
espera a que cambie el contenido del portapapeles.

Cierra #12
```

Otros ejemplos: `Añade el campo Teléfono a la ficha`, `Cambia el alcance por defecto a estatal`, `Documenta el modo diagnóstico`.

## Seguridad

Si encuentras un fallo de seguridad, no abras un issue público. Sigue lo que pone en [SECURITY.md](SECURITY.md).

Al participar aceptas el [código de conducta](CODE_OF_CONDUCT.md).
