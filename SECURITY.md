# Política de seguridad

## Versiones con soporte

Solo la última release publicada recibe correcciones de seguridad. Si usas una versión anterior, actualiza antes de reportar, por si ya está corregido.

## Cómo avisar de un fallo

No abras un issue público. Usa el aviso privado de GitHub: pestaña Security del repositorio, botón "Report a vulnerability", o directamente [este enlace](https://github.com/SX110903/facesdk/security/advisories/new). Solo lo ven los mantenedores.

Si no puedes usar el formulario, abre un issue sin ningún detalle pidiendo un canal privado y te contestamos por ahí.

Ayuda mucho que incluyas:

- La versión de Tai y de Windows. El informe de `Tai.exe --diagnostico informe.txt` las da las dos.
- Qué pasa y qué debería pasar.
- Los pasos para reproducirlo. Si hace falta una imagen o un `ajustes.json` preparado, adjúntalo al aviso privado.
- Hasta dónde llega el impacto según tú.

## Qué puedes esperar

- Respuesta confirmando que lo hemos recibido en 72 horas como mucho.
- Una primera valoración de la gravedad en la semana siguiente.
- Para gravedad alta o crítica, el objetivo es publicar la corrección en 30 días. Las de gravedad media o baja van en la siguiente versión normal.
- Te contamos cómo va y acordamos contigo cuándo se publica. Cuando sale la corrección, se publica el aviso en GitHub Security Advisories y, si lo quieres, apareces en los créditos.

## Alcance

Dentro:

- `Tai.exe` y `Tai.Core.dll`: lectura de imágenes, portapapeles, `ajustes.json`, modo `--diagnostico`.
- Cualquier forma de que una captura o un campo editado acabe metiendo un comando extra en el chat al pegar.
- Cualquier escritura a disco o conexión de red que no esté en la documentación.
- Los workflows de `.github/` y los artefactos de las releases: zip, `SHA256SUMS.txt`, SBOM y atestaciones.

Fuera:

- El juego, el servidor de GTAHUB y el propio MDC.
- Fallos de Windows, como el decodificador de imágenes (WIC) o el motor de OCR. Repórtalos a Microsoft. Si Tai puede protegerse mejor contra ellos, sí nos interesa saberlo.
- El aviso de SmartScreen: el ejecutable aún no está firmado y ya lo sabemos.
- Ataques que necesitan permisos de administrador o acceso previo a la cuenta del usuario, como cambiar archivos en la carpeta donde se descomprimió Tai o en `%AppData%\Tai`. Si Tai carga una DLL que no debería al ejecutarse desde una carpeta compartida como Descargas, eso sí entra.
- Errores de lectura del OCR sin impacto de seguridad. Esos van como issue normal.
- Versiones que no son la última.

El análisis de amenazas está en [docs/seguridad/modelo-de-amenazas.md](docs/seguridad/modelo-de-amenazas.md) y el proceso completo en [docs/seguridad/plan-ssdlc.md](docs/seguridad/plan-ssdlc.md).
