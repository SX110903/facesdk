# Modelo de amenazas

Análisis STRIDE por elemento del diagrama de flujo de datos. Cubre la versión 2.0.0, en desarrollo, y se revisó el 10 de diciembre de 2026. Cuándo se vuelve a revisar está en el [plan SSDLC](plan-ssdlc.md#diseño).

## Qué se protege

- La integridad de los mensajes que el usuario pega en el chat: que sean exactamente cuatro, cada uno un `/me` o un `/do`, y que digan lo que muestra la ficha.
- El equipo del usuario: abrir una imagen no puede acabar ejecutando código.
- La privacidad: las capturas, el portapapeles y lo que salga en pantalla junto a la ficha.
- La integridad de lo que se descarga de Releases: el instalador, el AppImage y los paquetes de actualización.
- Que lo que Tai instala al actualizarse sea exactamente lo que publicó este repositorio, y nunca una versión más antigua.
- Los ajustes. Valen poco, pero se leen cada vez que arranca Tai.

## Quién interviene

- El usuario. Es de confianza: hace la captura, revisa los datos y pega los mensajes.
- Quien le pasa una imagen, por ejemplo por Discord. No es de confianza, y la imagen puede estar preparada.
- Otros programas del equipo que corren con los permisos del usuario. Si son maliciosos, el equipo ya está comprometido y casi todo queda fuera del alcance de Tai.
- Quien controle la red del usuario: ve lo que Tai baja y, si consigue romper TLS, puede cambiarlo.
- Quien ataque la cadena de suministro: paquetes NuGet, acciones de GitHub o la cuenta del mantenedor.

## Fuera del modelo

- Tai no automatiza el juego: no lee su memoria, no inyecta nada y no envía pulsaciones de teclado. El usuario pega cada mensaje a mano.
- Tai no hace reconocimiento facial ni analiza rostros. Solo lee texto. FaceSDK es el nombre del programa dentro del rol.
- Tai no puede saber si la ficha de la captura es auténtica. Lee lo que hay en la imagen.

## Límites de confianza

1. Imagen del usuario hacia Tai. Todo lo que llega por el portapapeles, un archivo o el recorte de Windows es contenido no fiable, y también lo es el texto que el OCR saca de él.
2. Tai hacia el portapapeles y de ahí al chat del juego. Lo que sale tiene que ser una línea por mensaje, sin nada que el usuario no vea.
3. `ajustes.json` hacia Tai. Está en `%AppData%\Tai` y cualquier programa del usuario puede cambiarlo.
4. Pipeline de release hacia la descarga del usuario. El instalador y el AppImage salen de GitHub Actions y llegan al usuario por Releases.
5. Tai hacia el portapapeles y el disco, con el informe TI como imagen. Lleva los datos de la ficha y su foto.
6. GitHub Releases hacia Tai. `Tai.Updates` lee el feed `releases.{canal}.json` de la última release y baja los paquetes por HTTPS, sin cuenta, y el actualizador de Velopack los aplica al cerrar. Es la única red de Tai.

## Diagrama de flujo de datos

```mermaid
flowchart LR
    user(["Usuario"])

    subgraph L1["Límite 1: imagen no fiable"]
        clipIn[("Portapapeles")]
        file[("Archivo de imagen")]
        snip["Recorte de Windows, ms-screenclip:"]
    end

    subgraph app["Tai, sin más red que las actualizaciones"]
        load["Carga y decodificación: 20 MB y 40 MP como mucho"]
        ocr["OCR incluido en la app"]
        reader["FichaReader"]
        window["Ventana: revisión, edición y ajustes"]
        gen["RoleGenerator y ChatText.Clean"]
        updates["Tai.Updates: comprueba y descarga en segundo plano"]
    end

    subgraph L3["Límite 3: ajustes"]
        settings[("ajustes.json en AppData")]
    end

    subgraph L2["Límite 2: salida al juego"]
        clipOut[("Portapapeles")]
        chat(["Chat del juego"])
    end

    subgraph L4["Límite 4: publicación"]
        repo["Repositorio en GitHub"]
        actions["GitHub Actions: release.yml"]
        release[("Release: Setup.exe, AppImage, nupkg, releases.json, SHA256SUMS, SBOM y atestaciones")]
    end

    subgraph L6["Límite 6: actualizaciones"]
        updater["Actualizador de Velopack: sustituye current o el AppImage al cerrar"]
    end

    user -->|"Ctrl+V"| clipIn
    user -->|"Recortar"| snip
    snip --> clipIn
    user -->|"Arrastrar o Abrir"| file
    clipIn -->|"solo imagen o ruta"| load
    file --> load
    load --> ocr --> reader --> window
    user -->|"revisa y corrige"| window
    window --> gen
    settings -->|"programa y alcance"| gen
    window -->|"guarda"| settings
    gen -->|"Copiar o Ctrl+1 a Ctrl+4"| clipOut
    clipOut -->|"el usuario pega"| chat
    repo --> actions --> release
    release -->|"descarga el instalador y verifica"| user
    release -->|"HTTPS: releases.json y nupkg, SHA-256"| updates
    updates -->|"al cerrar Tai"| updater
```

## STRIDE por elemento

La R (repudio) solo aplica a la publicación: Tai no tiene cuentas ni acciones que haya que poder atribuir a alguien.

| Elemento | STRIDE | Amenaza | Mitigación | Estado |
| --- | --- | --- | --- | --- |
| Imagen de entrada | T, E | Una imagen preparada aprovecha un fallo del decodificador para ejecutar código. | La decodifica WIC, que Windows parchea. Límite de 20 MB antes de decodificar. Dimensiones reducidas a `OcrEngine.MaxImageDimension`. La imagen nunca se ejecuta ni se guarda. Tai no pide privilegios de administrador. | Hecho |
| Imagen de entrada | D | Una imagen enorme bloquea la ventana o agota la memoria. | Límite de 20 MB y reducción de dimensiones. | Hecho |
| Imagen de entrada | D | Una imagen que ocupa poco pero declara dimensiones enormes (bomba de descompresión). | Se leen las dimensiones de la cabecera antes de decodificar y se rechaza lo que pasa de 40 megapíxeles o de una proporción de 20 a 1. Al ampliar para el OCR, nunca más de 6000 píxeles por lado. Falta medir la memoria con una imagen preparada en Windows. | Hecho en parte |
| Imagen de entrada | I | La captura incluye otras cosas de la pantalla, como el chat u otras ventanas. | Se procesa en memoria, no se guarda y no hay red. | Hecho |
| Texto del OCR y campos editados | T | Un salto de línea en un campo (también U+2028) parte el pegado en varios mensajes y el segundo es otro comando. Caracteres invisibles o un `/` inicial cambian lo que se envía. | `ChatText.Clean` en cada valor. `/me` y `/do` fijados en el código. Una línea por mensaje. El usuario revisa antes de pegar. Test `Never_splits_a_message_even_if_a_field_tries_to`. | Hecho |
| Texto del OCR y campos editados | T | El OCR lee mal un dato (una O por un 0) y el rol lleva un dato falso. | Comprobación cruzada de los dos códigos, aviso si el código tiene dígitos, edad entre 1 y 119, género conocido, campos dudosos resaltados, huecos que impiden copiar. | Hecho |
| Texto del OCR y campos editados | D | Un campo muy largo hace que el mensaje no quepa en el chat. | 60 caracteres como mucho por campo y contador de caracteres en cada mensaje. | Hecho |
| FichaReader | D | Una página de OCR rara (miles de palabras, posiciones absurdas) hace que el lector falle o tarde demasiado. | Tests con capturas incompletas y vacías. Falta fuzzing con páginas aleatorias. | Pendiente |
| Portapapeles de entrada | I | Tai lee el portapapeles sin que se lo pidan y ve contenido ajeno, como una contraseña copiada. | Solo se lee al pulsar Ctrl+V o después de Recortar, y solo se aceptan formatos de imagen o una ruta de archivo. | Hecho |
| `ajustes.json` | T | Alguien edita el archivo con cadenas enormes, saltos de línea, un `/` o tipos que no cuadran. | Tipo `DataContract` fijo de dos cadenas. Los valores se limpian y se recortan a 30 caracteres. Ante cualquier error, valores por defecto. | Hecho |
| `ajustes.json` | E | La lectura del JSON instancia tipos arbitrarios. | Solo el tipo fijo de ajustes, sin tipos polimórficos ni `BinaryFormatter`. | Hecho |
| `ajustes.json` | I | El archivo guarda datos personales. | Guarda el nombre del programa, el alcance, el nombre y la placa del agente y del solicitante y el departamento de este, todo del personaje. Nada de la ficha leída. | Hecho |
| Informe TI como imagen | I | El PNG lleva datos de la ficha y la foto de una persona. | Solo se crea cuando el usuario pulsa Copiar informe o Guardar PNG, y va donde él lo pega o lo guarda. No queda ninguna copia en disco salvo la que él elige. | Hecho |
| Foto pegada en el informe | T | Una imagen preparada hace fallar el decodificador. | Pasa por los mismos límites que una captura (`CaptureSource`: 20 MB, 40 megapíxeles, proporción) y el decodificador de Windows, en el proceso del usuario. | Hecho |
| Portapapeles de salida | I | La imagen copiada para el informe pisa lo que el usuario tenía copiado. | Solo al pulsar Copiar informe, y el estado lo dice. | Hecho |
| Informe de diagnóstico | I | El informe que se adjunta a un issue publica el nombre y el código leídos. | Se escribe solo en la ruta que indica el usuario. El README avisa de revisarlo antes de publicarlo. | Hecho |
| Tai | I | Tai saca datos del equipo. | La única red es la comprobación de actualizaciones (ver más abajo). Sin telemetría. Lo único que sale es lo que el usuario copia o guarda. | Hecho |
| Carpeta de Tai | T, E | Una DLL plantada junto a `Tai.exe`, por ejemplo en Descargas, se carga al arrancar. | El instalador deja Tai en su propia carpeta, `%LocalAppData%\Tai\current`, que se sustituye entera al actualizar. Para el portable, el README pide una carpeta propia. .NET resuelve las DLL desde la carpeta de la app. | Hecho |
| Carpeta de Tai | T | Alguien sustituye `Tai.exe` o una DLL por otros. | Firma Authenticode para poder detectarlo. | Pendiente |
| Instalador | E | `Tai-win-Setup.exe` pide permisos de administrador o escribe fuera del perfil del usuario. | Velopack instala por usuario en `%LocalAppData%\Tai`, sin UAC, y el AppImage no instala nada. Ninguno toca `Program Files` ni el registro de máquina. | Hecho |
| Fuente de actualizaciones | S | Alguien suplanta GitHub o la release y Tai se instala otra cosa. | `GithubSource` habla con la API de GitHub por HTTPS con los certificados del sistema, el repositorio va fijado en el código y solo cuentan releases publicadas, ni borradores ni prereleases. Cada paquete se comprueba con el SHA-256 del feed. Sin firma del feed ni Authenticode: quien controle la cuenta del mantenedor o el repositorio puede publicar lo que quiera. | Hecho en parte |
| Fuente de actualizaciones | T | Un intermediario en la red cambia el feed o el paquete. | TLS en las dos descargas y SHA-256 del paquete contra el feed. Quien pueda falsear TLS (un certificado raíz instalado en el equipo) puede cambiar las dos cosas: queda como riesgo residual. | Hecho |
| Fuente de actualizaciones | T | Retroceso de versión: servir una versión antigua con fallos conocidos. | `UpdateManager` solo propone versiones mayores que la instalada (`AllowVersionDowngrade` desactivado). | Hecho |
| Fuente de actualizaciones | I | La comprobación revela algo del usuario. | Una petición a la API de GitHub por arranque, sin cuenta ni token. GitHub ve la IP y Velopack manda un identificador aleatorio (`.betaId`) pensado para despliegues graduales, que no se usan. Nada de la ficha ni del equipo. | Hecho |
| Paquete de actualización | T, E | Un paquete manipulado o un delta mal aplicado deja archivos que no son los de la release. | SHA-256 del paquete completo después de aplicar los deltas; si no cuadra, se baja el completo. El actualizador corre con los permisos del usuario, dentro de su perfil. | Hecho |
| Actualizador | D | Una actualización a medias deja Tai sin arrancar. | La descarga va a `packages`, aparte. Velopack sustituye `current` (o el AppImage) de una vez, al cerrar Tai, y si no puede deja la versión anterior. | Hecho |
| Actualizador | D | Sin red o con GitHub caído, Tai tarda en abrir o falla. | La comprobación va en segundo plano, 15 segundos después de abrir, con 30 segundos de plazo y sin reintentos; una descarga cortada se reintenta una vez. Cualquier fallo se queda en silencio. Tests de `Tai.Updates.Tests`. | Hecho |
| Dependencias del build | T | Un paquete NuGet comprometido entra en el build. | Pocas dependencias en tiempo de ejecución (Avalonia, el OCR y Velopack), con versiones centralizadas, fijado de transitivas, lock files y `--locked-mode`. SDK fijado en `global.json` y herramientas (`vpk`, CycloneDX) en `.config/dotnet-tools.json`. Dependabot, dependency review, `dotnet list package --vulnerable` y CodeQL. SBOM en cada release. | Hecho |
| GitHub Actions | T | Una acción de terceros comprometida, o una etiqueta movida a otro commit, altera el build. | Fijar las acciones a SHA de commit. Hoy van por etiqueta de versión mayor y las actualiza Dependabot. | Pendiente |
| GitHub Actions | E | Alguien sin permisos lanza una release. | `release.yml` solo se lanza con una etiqueta `v*` o a mano sobre `main` desde Actions, y las dos cosas piden permiso de escritura en el repositorio. | Hecho |
| Release publicada | T | Un instalador o un paquete se cambia después de publicarse o por el camino. | `SHA256SUMS.txt` y atestación de procedencia de los instaladores, el AppImage y los `.nupkg`, verificable con `gh attestation verify`. Tai comprueba además el SHA-256 de cada paquete contra el feed. | Hecho |
| Release publicada | S | Alguien distribuye un Tai falso en otro sitio. | La única fuente es Releases de este repositorio y la atestación lo liga a él. | Hecho |
| Release publicada | S | Windows no puede atribuir el ejecutable a nadie y SmartScreen avisa siempre. | Firma Authenticode con SignPath Foundation. | Pendiente |
| Release publicada | R | No se puede saber de qué commit y de qué ejecución del workflow salió un instalador. | Atestación de procedencia del build y SBOM CycloneDX atestado. | Hecho |

## Riesgos residuales

- Los fallos del decodificador de imágenes o del OCR son de Windows y se corrigen con Windows Update. En un Windows sin soporte, como un Windows 10 sin actualizaciones extendidas (su soporte terminó en octubre de 2025), no hay parches para ellos.
- Una ficha falsa o retocada se lee igual que una auténtica. Tai no tiene forma de saber de dónde viene la captura.
- `ChatText.Clean` no quita los códigos de formato del chat del juego (colores y similares), porque dependen del servidor. Un nombre preparado podría cambiar el aspecto del mensaje, nunca partirlo. El usuario ve el texto antes de pegarlo.
- Mientras el instalador no esté firmado, el aviso de SmartScreen acostumbra a los usuarios a pulsar "Ejecutar de todas formas". La protección depende de que el usuario compruebe el hash o la atestación.
- Velopack es código de terceros que corre con los permisos del usuario al instalar y al actualizar. Se vigila como el resto de dependencias (Dependabot, dependency review, SBOM) y va fijado por versión en los dos lados.
- Hasta fijarlas a SHA, una acción de GitHub comprometida podría colarse en una release.
- Si alguien se hace con la cuenta del mantenedor, puede publicar una release maliciosa que pasaría la verificación de la atestación, porque saldría del mismo workflow, y que Tai instalaría solo en todos los equipos al cerrar. Las actualizaciones descansan en TLS y en esa cuenta (con doble factor). La firma de los paquetes, comprobada en Tai, añadiría un control fuera de GitHub.
- Después de pulsar Recortar, otro programa podría poner su imagen en el portapapeles antes que el recorte. El impacto es bajo: el usuario ve los datos leídos antes de copiar nada.
- Un programa malicioso en el equipo puede cambiar el portapapeles entre Copiar y pegar, editar `ajustes.json` o sustituir `Tai.exe`. Eso queda fuera del alcance de Tai.
- Un error de OCR verosímil, como un 6 leído como 8 en los arrestos, no hay forma de detectarlo. El usuario tiene que comparar los datos con la captura.
