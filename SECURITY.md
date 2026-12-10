# Política de seguridad

## Versiones con soporte

Solo la última release publicada recibe correcciones de seguridad. Si usas una versión anterior, actualiza antes de reportar, por si ya está corregido.

## Cómo avisar de un fallo

No abras un issue público. Usa el aviso privado de GitHub: pestaña Security del repositorio, botón "Report a vulnerability", o directamente [este enlace](https://github.com/SX110903/facesdk/security/advisories/new). Solo lo ven los mantenedores.

Si no puedes usar el formulario, abre un issue sin ningún detalle pidiendo un canal privado y te contestamos por ahí.

Ayuda mucho que incluyas:

- La versión de Tai y del sistema. El informe de `Tai --diagnostico informe.txt` las da las dos (cómo lanzarlo está en el README).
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

- La app (`Tai`, `Tai.Core`, `Tai.Ocr` y `Tai.Updates`): lectura de imágenes, portapapeles, `ajustes.json`, modo `--diagnostico`.
- Cualquier forma de que una captura o un campo editado acabe metiendo un comando extra en el chat al pegar.
- Las actualizaciones: cualquier forma de que Tai instale algo que no haya salido de las releases de este repositorio (suplantar la fuente, cambiar un paquete por el camino, hacerle retroceder a una versión antigua).
- Cualquier escritura a disco o conexión de red que no esté en la documentación.
- Los workflows de `.github/` y los artefactos de las releases: `Tai-win-Setup.exe`, `Tai-win-Portable.zip`, `Tai.AppImage`, los paquetes `.nupkg`, `releases.*.json`, `SHA256SUMS.txt`, SBOM y atestaciones.

Fuera:

- El juego, el servidor de GTAHUB y el propio MDC.
- Fallos propios de las bibliotecas que Tai incluye (Avalonia, el motor de OCR, Velopack) o del sistema. Repórtalos a sus autores. Si Tai puede protegerse mejor contra ellos, sí nos interesa saberlo.
- El aviso de SmartScreen: el instalador aún no está firmado y ya lo sabemos.
- Ataques que necesitan permisos de administrador o acceso previo a la cuenta del usuario, como cambiar archivos en la carpeta donde está instalado Tai o en `%AppData%\Tai`. Si la versión portable carga una DLL que no debería al ejecutarse desde una carpeta compartida como Descargas, eso sí entra.
- Errores de lectura del OCR sin impacto de seguridad. Esos van como issue normal.
- Versiones que no son la última.

El análisis de amenazas está en [docs/seguridad/modelo-de-amenazas.md](docs/seguridad/modelo-de-amenazas.md) y el proceso completo en [docs/seguridad/plan-ssdlc.md](docs/seguridad/plan-ssdlc.md).
