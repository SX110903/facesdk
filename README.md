# Tai

Tai es una mini app para Windows y Linux que lee una captura de la Ficha Gubernamental del MDC de GTAHUB y escribe los cuatro mensajes del reconocimiento facial con FaceSDK (/me, /do, /me, /do), listos para pegar en el chat.

El texto se lee con un OCR que va dentro de la app, sin conexión y sin instalar nada más. Tai no hace reconocimiento facial ni analiza rostros: FaceSDK es solo el nombre del programa dentro del rol. No es una herramienta oficial de GTAHUB.

![Ficha Gubernamental de ejemplo con datos inventados](docs/img/ficha-ejemplo.png)

Captura de ejemplo con datos inventados. Es el tipo de imagen que espera Tai y la misma que usa la CI para probar el ejecutable.

![Tai con la ficha leída y el primer mensaje copiado](docs/img/tai-ficha.png)

## Instalación

### Windows 10 y 11

1. Entra en [la última release](https://github.com/SX110903/facesdk/releases/latest) y baja `Tai-win-Setup.exe`.
2. Haz doble clic. No pide permisos de administrador: Tai se instala solo para tu usuario, en `%LocalAppData%\Tai`, y deja un acceso directo en el escritorio y en el menú Inicio. Al terminar se abre solo.

La primera vez, Windows SmartScreen puede decir que «Windows protegió su PC»: el instalador todavía no lleva firma digital y Windows no sabe de quién es (está previsto, ver [SECURITY.md](SECURITY.md)). Pulsa «Más información» y «Ejecutar de todas formas».

Cada versión se analiza en VirusTotal al publicarse; los enlaces a los resultados están en las notas de la release, junto a las sumas SHA-256 de cada archivo.

Si prefieres no instalar nada, baja `Tai-win-Portable.zip`, descomprímelo en una carpeta solo para Tai y abre `Tai.exe`. Se actualiza igual que la versión instalada.

Para desinstalar: Configuración > Aplicaciones > Aplicaciones instaladas > Tai > Desinstalar. Se borra todo menos tus ajustes, que están en `%AppData%\Tai` por si quieres borrarlos también.

### Linux

1. Baja `Tai.AppImage` de [la última release](https://github.com/SX110903/facesdk/releases/latest).
2. Dale permiso de ejecución: botón derecho > Propiedades > Permisos > «Permitir ejecutar el archivo como un programa» (o `chmod +x Tai.AppImage` en una terminal).
3. Doble clic. No se instala nada; para quitar Tai, borra el archivo.

Si tu distribución no tiene FUSE, el AppImage se extrae solo y arranca igual, un poco más despacio.

## Actualizaciones

Tai se actualiza solo. Al abrirlo mira en segundo plano si hay una versión nueva en las [releases](https://github.com/SX110903/facesdk/releases) de este repositorio; si la hay, la baja en silencio (solo lo que cambia, normalmente unos pocos MB) y avisa en la barra de estado: «Tai se actualizará a la 2.1 al cerrar». Al cerrar Tai se instala la nueva y la anterior desaparece. La siguiente vez que lo abras ya estará actualizado.

Si no hay conexión no pasa nada: Tai funciona igual y lo vuelve a mirar la próxima vez. Esta comprobación es la única conexión a internet que hace Tai (ver [Privacidad](#privacidad)).

## Uso

Abre la Ficha Gubernamental en el MDC y pásale la captura a Tai de una de estas formas:

- Ctrl+V con la captura en el portapapeles. También vale un archivo de imagen copiado en el Explorador.
- El botón Recortar abre el recorte de pantalla de Windows. Al terminar el recorte, Tai lo recoge solo.
- Arrastrar el archivo a la ventana.
- El botón Abrir… para elegir el archivo.

Acepta PNG, JPG, BMP, GIF y WEBP de hasta 20 MB.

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

- Lo pone Tai: nombre, apellido, ID, fecha y hora (en UTC, las del momento de generarlo), la foto recortada de la ficha, su pie y unas observaciones con los datos de la ficha. Si corriges un dato de la ficha, el informe se actualiza.
- Se escribe una vez y se recuerda: agente resolutor y solicitante, como «Nombre [placa]». La primera vez, el campo del agente sale resaltado.
- Se escribe en cada caso: ticket, coincidencia (%) y, si quieres, el enlace de los roles.

Si al copiar o guardar el informe falta algo, Tai lo pregunta antes en una ventana: el ticket, la coincidencia, quién firma y quién lo pide si aún no están, y cualquier dato de la ficha que no haya leído. Así el informe nunca sale con huecos.

![Tai pide el ticket y la coincidencia antes de generar el informe](docs/img/datos-informe.png)

Copiar informe (Ctrl+5) deja el informe como imagen en el portapapeles, listo para pegar con Ctrl+V donde lo entregues. Guardar PDF… lo guarda como PDF de una página, con la misma imagen. Ver informe lo abre en una ventana donde se puede cambiar cualquier campo escribiendo encima, poner otra foto (pégala con Ctrl+V o arrástrala) y guardarlo como PDF o como PNG.

## Requisitos

- Windows 10 (versión 1607 o posterior) o Windows 11, de 64 bits. No hay que instalar .NET ni ningún idioma: todo va dentro.
- Linux de 64 bits con escritorio (X11 o Wayland), de una distribución con soporte: Ubuntu 22.04, Debian 12, Fedora 40 o más nuevas, por ejemplo.

## Si Tai no lee la captura

- Haz la captura a tamaño real, sin zoom, con la ficha entera dentro.
- Recorta solo la ventana de la ficha. El fondo del juego alrededor no ayuda.
- Revisa los campos resaltados y corrige a mano lo que haga falta.

Para abrir un issue, el modo diagnóstico genera un informe con las versiones de Tai y del sistema y, si le pasas una captura, lo que ha leído y los cuatro mensajes. Desde una terminal abierta en la carpeta de la captura:

- Windows (Símbolo del sistema): `"%LocalAppData%\Tai\Tai.exe" --diagnostico informe.txt captura.png`
- Linux: `./Tai.AppImage --diagnostico informe.txt captura.png`

El informe incluye el nombre y el código leídos: revísalo antes de publicarlo.

## Privacidad

- Tai solo se conecta a internet para una cosa: mirar si hay una versión nueva en las releases de este repositorio y bajarla. No manda nada: ni datos, ni telemetría, ni cuentas. Sin conexión funciona igual.
- Las capturas se procesan en memoria y no se guardan en disco.
- Tai escribe un solo archivo, `%AppData%\Tai\ajustes.json` (en Linux, `~/.config/Tai/ajustes.json`), con el nombre del programa, el alcance, el agente resolutor y el solicitante. Aparte, el instalador guarda una copia comprimida de la versión instalada para las actualizaciones y un registro de lo que hace: en `%LocalAppData%\Tai` en Windows, y en `/var/tmp/velopack/Tai` y `/tmp/velopack_Tai.log` en Linux.

## Compilar desde el código

Hace falta el SDK de .NET 10 (la versión exacta está en `global.json`). Compila y pasa los tests en Linux, Windows y macOS; la app se publica para Linux y Windows de 64 bits.

```sh
dotnet restore Tai.slnx --locked-mode
dotnet build Tai.slnx -c Release
dotnet test --solution Tai.slnx -c Release
dotnet publish src/Tai.App/Tai.App.csproj -c Release -r linux-x64 --self-contained -o publish
```

En Windows publica con `-r win-x64`. Para crear el instalador o el AppImage como hace la CI, mira [CONTRIBUTING.md](CONTRIBUTING.md).

## Más información

- [CONTRIBUTING.md](CONTRIBUTING.md): cómo preparar el entorno y mandar cambios.
- [SECURITY.md](SECURITY.md): cómo avisar de un fallo de seguridad sin hacerlo público.
- [CODE_OF_CONDUCT.md](CODE_OF_CONDUCT.md): normas de convivencia.
- [docs/arquitectura.md](docs/arquitectura.md): cómo está hecho y por qué.
- [docs/seguridad/plan-ssdlc.md](docs/seguridad/plan-ssdlc.md) y [docs/seguridad/modelo-de-amenazas.md](docs/seguridad/modelo-de-amenazas.md).
- [CHANGELOG.md](CHANGELOG.md): cambios de cada versión.

Licencia MIT. Ver [LICENSE](LICENSE).
