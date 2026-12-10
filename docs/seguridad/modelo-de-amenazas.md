# Modelo de amenazas

Análisis STRIDE por elemento del diagrama de flujo de datos. Cubre la versión 1.0.0 y se revisó el 10 de diciembre de 2026. Cuándo se vuelve a revisar está en el [plan SSDLC](plan-ssdlc.md#diseño).

## Qué se protege

- La integridad de los mensajes que el usuario pega en el chat: que sean exactamente cuatro, cada uno un `/me` o un `/do`, y que digan lo que muestra la ficha.
- El equipo del usuario: abrir una imagen no puede acabar ejecutando código.
- La privacidad: las capturas, el portapapeles y lo que salga en pantalla junto a la ficha.
- La integridad del zip que se descarga de Releases.
- Los ajustes. Valen poco, pero se leen cada vez que arranca Tai.

## Quién interviene

- El usuario. Es de confianza: hace la captura, revisa los datos y pega los mensajes.
- Quien le pasa una imagen, por ejemplo por Discord. No es de confianza, y la imagen puede estar preparada.
- Otros programas del equipo que corren con los permisos del usuario. Si son maliciosos, el equipo ya está comprometido y casi todo queda fuera del alcance de Tai.
- Quien ataque la cadena de suministro: paquetes NuGet, acciones de GitHub o la cuenta del mantenedor.

## Fuera del modelo

- Tai no automatiza el juego: no lee su memoria, no inyecta nada y no envía pulsaciones de teclado. El usuario pega cada mensaje a mano.
- Tai no hace reconocimiento facial ni analiza rostros. Solo lee texto. FaceSDK es el nombre del programa dentro del rol.
- Tai no puede saber si la ficha de la captura es auténtica. Lee lo que hay en la imagen.

## Límites de confianza

1. Imagen del usuario hacia Tai. Todo lo que llega por el portapapeles, un archivo o el recorte de Windows es contenido no fiable, y también lo es el texto que el OCR saca de él.
2. Tai hacia el portapapeles y de ahí al chat del juego. Lo que sale tiene que ser una línea por mensaje, sin nada que el usuario no vea.
3. `ajustes.json` hacia Tai. Está en `%AppData%\Tai` y cualquier programa del usuario puede cambiarlo.
4. Pipeline de release hacia la descarga del usuario. El zip sale de GitHub Actions y llega al usuario por Releases.
5. Tai hacia el navegador. El botón Abrir informe abre fiscalia-documento con los datos de la ficha en el fragmento de la dirección y deja la foto de la ficha en el portapapeles.

## Diagrama de flujo de datos

```mermaid
flowchart LR
    user(["Usuario"])

    subgraph L1["Límite 1: imagen no fiable"]
        clipIn[("Portapapeles")]
        file[("Archivo de imagen")]
        snip["Recorte de Windows, ms-screenclip:"]
    end

    subgraph app["Tai.exe, sin red"]
        load["Carga y decodificación: WIC, 20 MB y 40 MP como mucho"]
        ocr["OCR: Windows.Media.Ocr"]
        reader["FichaReader"]
        window["Ventana: revisión, edición y ajustes"]
        gen["RoleGenerator y ChatText.Clean"]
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
        release[("Release: zip, SHA256SUMS, SBOM y atestaciones")]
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
    release -->|"descarga y verifica"| user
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
| `ajustes.json` | I | El archivo guarda datos personales. | Guarda el nombre del programa, el alcance y el nombre y la placa del agente y del solicitante, todo del personaje. Nada de la ficha leída. | Hecho |
| Enlace del informe TI | I | Los datos de la ficha llegan a un servidor o se quedan en registros ajenos. | Van en el fragmento (`#tai=`), que el navegador no envía. La web los guarda solo en el `localStorage` del navegador y quita el fragmento de la dirección al leerlo. Queda en el historial del navegador. | Hecho |
| Enlace del informe TI | T | Un enlace preparado mete en la web campos de otro documento, HTML o textos enormes. | La web solo acepta el documento `ti-facial` y diez campos de texto conocidos, con 1000 caracteres como mucho; React escapa el texto. El enlace de roles solo admite http y https. | Hecho |
| Portapapeles de salida | I | La foto copiada para el informe pisa lo que el usuario tenía copiado. | Solo al pulsar Abrir informe, y el estado lo dice. | Hecho |
| Informe de diagnóstico | I | El informe que se adjunta a un issue publica el nombre y el código leídos. | Se escribe solo en la ruta que indica el usuario. El README avisa de revisarlo antes de publicarlo. | Hecho |
| Tai.exe | I | Tai saca datos del equipo. | No hay código de red ni telemetría. Lo único que sale es el enlace del informe, al navegador y cuando lo pide el usuario. | Hecho |
| Carpeta de Tai | T, E | Una DLL plantada junto a `Tai.exe`, por ejemplo en Descargas, se carga al arrancar. | El README pide descomprimir en una carpeta propia. .NET Framework resuelve `Tai.Core.dll` desde la carpeta de la app. | Hecho |
| Carpeta de Tai | T | Alguien sustituye `Tai.exe` o `Tai.Core.dll` por otros. | Firma Authenticode para poder detectarlo. | Pendiente |
| Dependencias del build | T | Un paquete NuGet comprometido entra en el build. | Ninguna dependencia de terceros en tiempo de ejecución. Versiones centralizadas con fijado de transitivas, lock files y `--locked-mode`. SDK fijado en `global.json`. Dependabot, dependency review, `dotnet list package --vulnerable` y CodeQL. | Hecho |
| GitHub Actions | T | Una acción de terceros comprometida, o una etiqueta movida a otro commit, altera el build. | Fijar las acciones a SHA de commit. Hoy van por etiqueta de versión mayor y las actualiza Dependabot. | Pendiente |
| GitHub Actions | E | Alguien sin permisos lanza una release. | `release.yml` solo se lanza con una etiqueta `v*`, que solo puede crear quien tiene permiso de escritura en el repositorio. | Hecho |
| Release publicada | T | El zip se cambia después de publicarse o por el camino. | `SHA256SUMS.txt` y atestación de procedencia, verificable con `gh attestation verify`. | Hecho |
| Release publicada | S | Alguien distribuye un Tai falso en otro sitio. | La única fuente es Releases de este repositorio y la atestación lo liga a él. | Hecho |
| Release publicada | S | Windows no puede atribuir el ejecutable a nadie y SmartScreen avisa siempre. | Firma Authenticode con SignPath Foundation. | Pendiente |
| Release publicada | R | No se puede saber de qué commit y de qué ejecución del workflow salió un zip. | Atestación de procedencia del build y SBOM CycloneDX atestado. | Hecho |

## Riesgos residuales

- Los fallos del decodificador de imágenes o del OCR son de Windows y se corrigen con Windows Update. En un Windows sin soporte, como un Windows 10 sin actualizaciones extendidas (su soporte terminó en octubre de 2025), no hay parches para ellos.
- Una ficha falsa o retocada se lee igual que una auténtica. Tai no tiene forma de saber de dónde viene la captura.
- `ChatText.Clean` no quita los códigos de formato del chat del juego (colores y similares), porque dependen del servidor. Un nombre preparado podría cambiar el aspecto del mensaje, nunca partirlo. El usuario ve el texto antes de pegarlo.
- Mientras el ejecutable no esté firmado, el aviso de SmartScreen acostumbra a los usuarios a pulsar "Ejecutar de todas formas". La protección depende de que el usuario compruebe el hash o la atestación.
- Hasta fijarlas a SHA, una acción de GitHub comprometida podría colarse en una release.
- Si alguien se hace con la cuenta del mantenedor, puede publicar una release maliciosa que pasaría la verificación de la atestación, porque saldría del mismo workflow. La firma con SignPath añadiría un control fuera de GitHub.
- Después de pulsar Recortar, otro programa podría poner su imagen en el portapapeles antes que el recorte. El impacto es bajo: el usuario ve los datos leídos antes de copiar nada.
- Un programa malicioso en el equipo puede cambiar el portapapeles entre Copiar y pegar, editar `ajustes.json` o sustituir `Tai.exe`. Eso queda fuera del alcance de Tai.
- Un error de OCR verosímil, como un 6 leído como 8 en los arrestos, no hay forma de detectarlo. El usuario tiene que comparar los datos con la captura.
