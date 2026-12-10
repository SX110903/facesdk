# Tai

Tai es una mini app para Windows que lee una captura de la Ficha Gubernamental del MDC de GTAHUB y escribe los cuatro mensajes del reconocimiento facial con FaceSDK (/me, /do, /me, /do), listos para pegar en el chat.

El texto se lee con el OCR que trae Windows, sin conexión. Tai no hace reconocimiento facial ni analiza rostros: FaceSDK es solo el nombre del programa dentro del rol. No es una herramienta oficial de GTAHUB.

![Ficha Gubernamental de ejemplo con datos inventados](docs/img/ficha-ejemplo.png)

Captura de ejemplo con datos inventados. Es el tipo de imagen que espera Tai y la misma que usa la CI para probar el ejecutable.

## Descarga

1. Entra en [Releases](https://github.com/SX110903/facesdk/releases) y baja `Tai-1.0.0-win.zip` y `SHA256SUMS.txt` (cambia 1.0.0 por la versión que bajes).
2. Comprueba el hash en PowerShell. Tiene que coincidir con la línea del zip en `SHA256SUMS.txt` (da igual mayúsculas o minúsculas):

   ```powershell
   Get-FileHash .\Tai-1.0.0-win.zip -Algorithm SHA256
   ```

3. Si tienes [GitHub CLI](https://cli.github.com/), puedes comprobar además que el zip salió del workflow de este repositorio:

   ```powershell
   gh attestation verify Tai-1.0.0-win.zip --repo SX110903/facesdk
   ```

4. Descomprime el zip en una carpeta solo para Tai, por ejemplo `%LOCALAPPDATA%\Programs\Tai`, y abre `Tai.exe`. No lo ejecutes desde dentro del zip ni desde Descargas junto a otros archivos: Tai carga `Tai.Core.dll` de su propia carpeta y en esa carpeta no debería haber nada más.

No hay instalador. Para desinstalar, borra la carpeta y, si quieres, `%AppData%\Tai`.

El ejecutable todavía no está firmado, así que Windows SmartScreen puede avisar la primera vez. Si el hash coincide, pulsa "Más información" y luego "Ejecutar de todas formas". La firma está prevista (ver el [plan SSDLC](docs/seguridad/plan-ssdlc.md)).

## Uso

Abre la Ficha Gubernamental en el MDC y pásale la captura a Tai de una de estas formas:

- Ctrl+V con la captura en el portapapeles. También vale un archivo de imagen copiado en el Explorador.
- El botón Recortar abre el recorte de pantalla de Windows. Al terminar el recorte, Tai lo recoge solo.
- Arrastrar el archivo a la ventana.
- El botón Abrir… para elegir el archivo.

Acepta PNG, JPG, BMP, GIF y TIFF de hasta 20 MB.

Tai rellena nombre, código, género, edad, raza, residencia, ByC activos, BOLO y arrestos. Todos los campos se pueden editar. Los que Tai no ha leído con seguridad salen resaltados: compáralos con la captura antes de copiar. Pasa sobre todo con el código, donde el OCR confunde la O con el 0 o la I con el 1. Al cambiar un campo, los mensajes se actualizan.

Cada mensaje tiene su botón Copiar y un contador de caracteres. Si al mensaje le falta un dato, sale un hueco como `[código]` y no se puede copiar hasta que lo rellenes. Pega los cuatro en el chat en orden.

Atajos:

- Ctrl+V: pegar una captura.
- Ctrl+1 a Ctrl+4: copiar el mensaje 1, 2, 3 o 4.

Con una ficha de datos inventados, el resultado es este:

```
/me abre el clip en la laptop, lo pausa en el rostro del sujeto y extrae el fotograma como imagen. Inicia el programa FaceSDK y sube la imagen de #PLMX en un archivo codificado en TIFF al programa.
/do FaceSDK comenzaría a comparar todos los rostros con la base de datos a nivel estatal. La pantalla iría indicando 30%... 60%... 80%... 100%. ROSTRO ENCONTRADO. Se ha encontrado una similitud con un rostro en la base de datos.
/me abre la ficha que devuelve el programa, compara su foto con el fotograma, guarda ambos en la carpeta de la causa y cierra FaceSDK.
/do La Ficha Gubernamental mostraría: Dario Fuentes, #PLMX, masculino, 21 años, caucásica, residencia Adams. Constaría 0 ByC activos, 0 BOLO y 6 arrestos. Archivos guardados en la carpeta de la causa.
```

Si la ficha es de una mujer, el primer mensaje dice "en el rostro de la sujeta". Si la foto de la ficha no carga (el MDC muestra "Editar ficha" en su lugar), el tercero pasa a ser "abre la ficha que devuelve el programa, la guarda junto al fotograma en la carpeta de la causa y cierra FaceSDK." Con un solo ByC, arresto o año se usa el singular.

El nombre del programa (FaceSDK) y el alcance de la búsqueda (estatal) se pueden cambiar desde la app. Se guardan en `%AppData%\Tai\ajustes.json`.

### Informe TI

Debajo de los mensajes está el Informe Técnico TI de reconocimiento facial, con la misma plantilla que [fiscalia-documento](https://fiscalia-documento.vercel.app/). Tai lo rellena con lo que ya sabe para que escribas lo mínimo:

- Lo pone Tai: nombre, apellido, ID, fecha (en UTC), la foto recortada de la ficha, su pie y unas observaciones con los datos de la ficha. Si corriges un dato de la ficha, el informe se actualiza.
- Se escribe una vez y se recuerda: agente resolutor y solicitante, como «Nombre [placa]». La primera vez, el campo del agente sale resaltado.
- Se escribe en cada caso: ticket, coincidencia (%) y, si quieres, el enlace de los roles.

Copiar informe (Ctrl+5) deja el informe como imagen en el portapapeles, listo para pegar con Ctrl+V donde lo entregues. Ver informe lo abre en una ventana donde se puede cambiar cualquier campo escribiendo encima, poner otra foto (pégala con Ctrl+V o arrástrala) y guardarlo como PNG.

## Requisitos

- Windows 10 (versión 1903 o posterior) o Windows 11.
- .NET Framework 4.8, que ya viene con esas versiones de Windows. No hay que instalar nada.
- Un idioma de Windows con OCR, español o inglés. Con español se leen mejor las tildes; de todas formas, Tai reconoce las etiquetas aunque salgan sin ellas.

## Si Tai no lee la captura

Si no hay ningún idioma con OCR instalado, Tai avisa. Para añadirlo, ve a Configuración > Hora e idioma > Idioma (Idioma y región en Windows 11) y agrega, por ejemplo, Español (España) o English (United States). También se puede instalar solo el OCR desde PowerShell como administrador:

```powershell
Get-WindowsCapability -Online | Where-Object Name -Like 'Language.OCR*'
Add-WindowsCapability -Online -Name "Language.OCR~~~es-ES~0.0.1.0"
```

La primera línea muestra qué paquetes de OCR hay y cuáles están instalados.

Si lee mal o deja campos vacíos:

- Haz la captura a tamaño real, sin zoom, con la ficha entera dentro.
- Recorta solo la ventana de la ficha. El fondo del juego alrededor no ayuda.
- Revisa los campos resaltados y corrige a mano lo que haga falta.

Para abrir un issue, el modo diagnóstico genera un informe con las versiones de Tai, Windows y .NET, los idiomas de OCR disponibles y, si le pasas una captura, lo que ha leído y los cuatro mensajes:

```powershell
Start-Process .\Tai.exe -ArgumentList '--diagnostico informe.txt captura.png' -Wait
```

El informe incluye el nombre y el código leídos: revísalo antes de publicarlo.

## Privacidad

- Tai no se conecta a internet. No hay telemetría ni cuentas. Lo único que hace hacia fuera es abrir el navegador cuando pulsas Abrir informe, con los datos en el fragmento de la dirección.
- Las capturas se procesan en memoria y no se guardan en disco.
- El único archivo que escribe es `%AppData%\Tai\ajustes.json`, con el nombre del programa, el alcance, el agente resolutor y el solicitante.

## Compilar desde el código

Hace falta el SDK de .NET 10 (la versión exacta está en `global.json`). En Linux y macOS se compila y se pasan los tests, pero la app solo se ejecuta en Windows.

```sh
dotnet restore --locked-mode
dotnet build Tai.slnx -c Release
dotnet test --project tests/Tai.Core.Tests -c Release
dotnet publish src/Tai/Tai.csproj -c Release -o publish
```

En Linux y macOS añade `-f net10.0` a `dotnet test`, porque los tests de net48 necesitan Windows. Más detalles en [CONTRIBUTING.md](CONTRIBUTING.md).

## Más información

- [CONTRIBUTING.md](CONTRIBUTING.md): cómo preparar el entorno y mandar cambios.
- [SECURITY.md](SECURITY.md): cómo avisar de un fallo de seguridad sin hacerlo público.
- [CODE_OF_CONDUCT.md](CODE_OF_CONDUCT.md): normas de convivencia.
- [docs/arquitectura.md](docs/arquitectura.md): cómo está hecho y por qué.
- [docs/seguridad/plan-ssdlc.md](docs/seguridad/plan-ssdlc.md) y [docs/seguridad/modelo-de-amenazas.md](docs/seguridad/modelo-de-amenazas.md).
- [CHANGELOG.md](CHANGELOG.md): cambios de cada versión.

Licencia MIT. Ver [LICENSE](LICENSE).
