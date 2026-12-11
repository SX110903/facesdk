#!/usr/bin/env python3
"""Pregunta a VirusTotal por unos archivos y resume lo que dicen los antivirus.

Uso: VT_API_KEY=... tools/virustotal.py [--resumen RUTA] [--enlaces RUTA] [--marcados RUTA] ARCHIVO...

De cada archivo se busca su SHA-256 en VirusTotal; los que no conoce se suben y se espera a que
termine el análisis. El resumen sale en Markdown por la salida estándar o a --resumen; --enlaces
escribe una línea por archivo para las notas de la release y --marcados, el nombre de los archivos
que marca algún motor.

Termina con 0 aunque haya detecciones, y con 2 si falta la clave o algún archivo o si la API falla.
VT_API_URL cambia la dirección de la API, para probar contra un servidor local.
"""

import argparse
import hashlib
import json
import os
import sys
import time
import urllib.error
import urllib.request
import uuid
from dataclasses import dataclass
from datetime import datetime, timezone
from pathlib import Path

API_URL = "https://www.virustotal.com/api/v3"
FILE_PAGE = "https://www.virustotal.com/gui/file/"

# La API gratuita admite cuatro peticiones por minuto y quinientas al día.
REQUEST_INTERVAL = 16
RETRY_WAIT = 60
RETRIES = 5
POLL_INTERVAL = 30
ANALYSIS_TIMEOUT = 20 * 60
HTTP_TIMEOUT = 300

# Solo cuentan los motores que dan veredicto, no los que fallan, agotan el tiempo o no admiten el tipo.
VERDICT_CATEGORIES = ("harmless", "undetected", "suspicious", "malicious")
FLAGGED_CATEGORIES = ("malicious", "suspicious")


class ApiError(Exception):
    def __init__(self, message, status=None):
        super().__init__(message)
        self.status = status


@dataclass
class Analysis:
    date: datetime | None
    engines: int
    flagged: list  # pares (motor, etiqueta)

    @classmethod
    def from_attributes(cls, attributes):
        stats = attributes.get("last_analysis_stats", {})
        results = attributes.get("last_analysis_results", {})
        flagged = sorted(
            (engine, verdict.get("result") or verdict["category"])
            for engine, verdict in results.items()
            if verdict.get("category") in FLAGGED_CATEGORIES
        )
        engines = sum(stats.get(category, 0) for category in VERDICT_CATEGORIES)
        timestamp = attributes.get("last_analysis_date")
        date = datetime.fromtimestamp(timestamp, timezone.utc) if timestamp else None
        return cls(date, engines, flagged)

    def count_text(self):
        return f"{len(self.flagged)} de {self.engines} motores"

    def verdict_text(self):
        if not self.flagged:
            return self.count_text()
        detections = ", ".join(f"{engine} ({label})" for engine, label in self.flagged)
        return f"{self.count_text()}: {detections}"

    def date_text(self):
        return self.date.strftime("%Y-%m-%d %H:%M UTC") if self.date else "-"


@dataclass
class FileReport:
    path: Path
    sha256: str
    size: int
    analysis: Analysis | None = None

    @property
    def name(self):
        return self.path.name

    @property
    def page(self):
        return FILE_PAGE + self.sha256


@dataclass
class PendingAnalysis:
    report: FileReport
    analysis_id: str
    deadline: float


class VirusTotal:
    """Las llamadas a la API v3, con el espaciado que pide el plan gratuito."""

    def __init__(self, api_key, api_url=API_URL):
        self.api_key = api_key
        self.api_url = api_url.rstrip("/")
        self.last_request = None

    def file(self, sha256):
        """Los atributos del archivo, o None si VirusTotal no lo conoce."""
        try:
            return self._request("GET", f"{self.api_url}/files/{sha256}")["data"]["attributes"]
        except ApiError as error:
            if error.status == 404:
                return None
            raise

    def upload(self, path):
        """Sube el archivo y devuelve el identificador de su análisis."""
        # La subida normal se queda en 32 MB; esta dirección vale para cualquier tamaño.
        upload_url = self._request("GET", f"{self.api_url}/files/upload_url")["data"]
        content_type, body = multipart_file(path)
        return self._request("POST", upload_url, body, content_type)["data"]["id"]

    def analysis_completed(self, analysis_id):
        analysis = self._request("GET", f"{self.api_url}/analyses/{analysis_id}")
        return analysis["data"]["attributes"]["status"] == "completed"

    def _request(self, method, url, body=None, content_type=None):
        headers = {"x-apikey": self.api_key, "accept": "application/json"}
        if content_type:
            headers["content-type"] = content_type
        where = f"{method} {url.removeprefix(self.api_url)}"
        for attempt in range(1, RETRIES + 1):
            self._wait_turn()
            request = urllib.request.Request(url, data=body, method=method, headers=headers)
            try:
                with urllib.request.urlopen(request, timeout=HTTP_TIMEOUT) as response:
                    return json.load(response)
            except urllib.error.HTTPError as error:
                transient = error.code == 429 or error.code >= 500
                if not transient or attempt == RETRIES:
                    raise ApiError(describe_http_error(error, where), error.code) from None
                log(f"VirusTotal contesta {error.code} a {where}; se espera {RETRY_WAIT} s y se repite.")
                time.sleep(RETRY_WAIT)
            except urllib.error.URLError as error:
                raise ApiError(f"no se pudo conectar para {where}: {error.reason}") from None
            except ValueError:
                raise ApiError(f"la respuesta a {where} no es JSON") from None

    def _wait_turn(self):
        if self.last_request is not None:
            remaining = self.last_request + REQUEST_INTERVAL - time.monotonic()
            if remaining > 0:
                time.sleep(remaining)
        self.last_request = time.monotonic()


def describe_http_error(error, where):
    detail = error.read().decode("utf-8", "replace")
    try:
        detail = json.loads(detail)["error"]["message"]
    except (ValueError, KeyError, TypeError):
        pass
    return f"{error.code} en {where}: {detail}" if detail else f"{error.code} en {where}"


def multipart_file(path):
    boundary = uuid.uuid4().hex
    head = (
        f"--{boundary}\r\n"
        f'Content-Disposition: form-data; name="file"; filename="{path.name}"\r\n'
        "Content-Type: application/octet-stream\r\n\r\n"
    ).encode()
    tail = f"\r\n--{boundary}--\r\n".encode()
    return f"multipart/form-data; boundary={boundary}", head + path.read_bytes() + tail


def file_sha256(path):
    digest = hashlib.sha256()
    with path.open("rb") as stream:
        for block in iter(lambda: stream.read(1024 * 1024), b""):
            digest.update(block)
    return digest.hexdigest()


def format_size(size):
    if size < 1024:
        return f"{size} B"
    value, unit = size / 1024, "KB"
    if value >= 1024:
        value, unit = value / 1024, "MB"
    return f"{value:.1f} {unit}".replace(".", ",")


def log(message):
    print(message, file=sys.stderr, flush=True)


def analyze(client, paths):
    """Consulta cada archivo, sube los que VirusTotal no conoce y espera sus análisis."""
    reports = []
    pending = []
    for path in paths:
        report = FileReport(path, file_sha256(path), path.stat().st_size)
        attributes = client.file(report.sha256)
        if attributes is None:
            log(f"{report.name}: VirusTotal no lo conoce; se sube ({format_size(report.size)}).")
            analysis_id = client.upload(path)
            pending.append(PendingAnalysis(report, analysis_id, time.monotonic() + ANALYSIS_TIMEOUT))
        else:
            report.analysis = Analysis.from_attributes(attributes)
            log(f"{report.name}: ya analizado el {report.analysis.date_text()}, {report.analysis.verdict_text()}.")
        reports.append(report)
    wait_for_analyses(client, pending)
    return reports


def wait_for_analyses(client, pending):
    # Los análisis corren a la vez en VirusTotal, así que se suben todos y luego se espera por todos.
    while pending:
        time.sleep(POLL_INTERVAL)
        for item in list(pending):
            name = item.report.name
            if client.analysis_completed(item.analysis_id):
                attributes = client.file(item.report.sha256)
                if attributes is None:
                    raise ApiError(f"el análisis de {name} terminó pero VirusTotal no devuelve el archivo")
                item.report.analysis = Analysis.from_attributes(attributes)
                log(f"{name}: analizado, {item.report.analysis.verdict_text()}.")
                pending.remove(item)
            elif time.monotonic() > item.deadline:
                log(f"{name}: el análisis no ha terminado en {ANALYSIS_TIMEOUT // 60} minutos; se deja pendiente.")
                pending.remove(item)


def summary_markdown(reports):
    lines = [
        "| Archivo | Tamaño | Resultado | Análisis | VirusTotal |",
        "| --- | --- | --- | --- | --- |",
    ]
    for report in reports:
        analysis = report.analysis
        verdict = analysis.verdict_text() if analysis else "Análisis sin terminar"
        date = analysis.date_text() if analysis else "-"
        lines.append(f"| `{report.name}` | {format_size(report.size)} | {verdict} | {date} | {report.page} |")
    flagged = [report.name for report in reports if report.analysis and report.analysis.flagged]
    pending = [report.name for report in reports if not report.analysis]
    lines.append("")
    if not flagged and not pending:
        files = "el archivo" if len(reports) == 1 else f"ninguno de los {len(reports)} archivos"
        lines.append(f"Ningún motor marca {files}.")
    if flagged:
        lines.append("Con detecciones: " + ", ".join(f"`{name}`" for name in flagged) + ".")
    if pending:
        lines.append("Sin terminar: " + ", ".join(f"`{name}`" for name in pending) + ". El enlace mostrará el resultado cuando acabe.")
    return "\n".join(lines) + "\n"


def link_line(report):
    note = f"({report.analysis.count_text()})" if report.analysis else "(análisis pendiente)"
    return f"- `{report.name}`: {report.page} {note}"


def parse_args(argv):
    parser = argparse.ArgumentParser(
        description="Analiza archivos en VirusTotal y resume lo que dicen los antivirus. La clave se lee de VT_API_KEY."
    )
    parser.add_argument("files", nargs="+", type=Path, metavar="ARCHIVO")
    parser.add_argument("--resumen", type=Path, metavar="RUTA",
                        help="escribe el resumen en Markdown en esta ruta en vez de en la salida estándar")
    parser.add_argument("--enlaces", type=Path, metavar="RUTA",
                        help="escribe una línea por archivo con su enlace, para las notas de la release")
    parser.add_argument("--marcados", type=Path, metavar="RUTA",
                        help="escribe el nombre de cada archivo que marca algún motor, uno por línea")
    return parser.parse_args(argv)


def main(argv=None):
    args = parse_args(argv)
    api_key = os.environ.get("VT_API_KEY", "")
    if not api_key:
        log("Falta la clave de la API en la variable VT_API_KEY.")
        return 2
    missing = [str(path) for path in args.files if not path.is_file()]
    if missing:
        log("No existe: " + ", ".join(missing))
        return 2

    client = VirusTotal(api_key, os.environ.get("VT_API_URL", API_URL))
    try:
        reports = analyze(client, args.files)
    except ApiError as error:
        log(f"Error de la API de VirusTotal: {error}")
        return 2
    except OSError as error:
        log(f"No se pudo leer un archivo: {error}")
        return 2

    summary = summary_markdown(reports)
    if args.resumen:
        args.resumen.write_text(summary, encoding="utf-8")
    else:
        sys.stdout.write(summary)
    if args.enlaces:
        args.enlaces.write_text("".join(link_line(report) + "\n" for report in reports), encoding="utf-8")
    if args.marcados:
        flagged = (report.name for report in reports if report.analysis and report.analysis.flagged)
        args.marcados.write_text("".join(name + "\n" for name in flagged), encoding="utf-8")
    return 0


if __name__ == "__main__":
    sys.exit(main())
