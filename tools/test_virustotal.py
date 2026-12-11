"""Prueba tools/virustotal.py contra un servidor local que imita lo justo de la API de VirusTotal.

Se ejecuta con: python3 tools/test_virustotal.py
"""

import hashlib
import io
import json
import os
import tempfile
import threading
import unittest
import uuid
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
from unittest import mock

import virustotal

API_KEY = "clave-de-prueba"
ANALYSIS_DATE = 1700000000  # 2023-11-14 22:13 UTC


def engine_results(engines, flagged):
    results = {f"Motor{i}": {"category": "undetected", "result": None} for i in range(engines)}
    results.update(flagged)
    return results


CLEAN = {
    "last_analysis_date": ANALYSIS_DATE,
    "last_analysis_stats": {"malicious": 0, "suspicious": 0, "undetected": 70, "harmless": 0, "type-unsupported": 3},
    "last_analysis_results": engine_results(70, {}),
}

FLAGGED = {
    "last_analysis_date": ANALYSIS_DATE,
    "last_analysis_stats": {"malicious": 1, "suspicious": 0, "undetected": 65, "harmless": 0, "type-unsupported": 4},
    "last_analysis_results": engine_results(65, {
        "Microsoft": {"category": "malicious", "result": "Trojan:Script/Wacatac.B!ml"},
    }),
}


class FakeApi:
    """El estado del servidor: archivos conocidos, análisis en curso y las peticiones recibidas."""

    def __init__(self):
        self.reset()

    def reset(self):
        self.known = {}
        self.analyses = {}
        self.requests = []
        self.fail_once = set()
        self.polls_to_complete = 2
        self.upload_result = CLEAN


class FakeVirusTotal(BaseHTTPRequestHandler):
    def log_message(self, *args):
        pass

    def do_GET(self):
        api = self.server.api
        api.requests.append(("GET", self.path))
        if self.headers.get("x-apikey") != API_KEY:
            return self.reply(401, {"error": {"code": "WrongCredentialsError", "message": "Wrong API key"}})
        if self.path in api.fail_once:
            api.fail_once.remove(self.path)
            return self.reply(429, {"error": {"code": "QuotaExceededError", "message": "Quota exceeded"}})
        if self.path == "/api/v3/files/upload_url":
            host, port = self.server.server_address
            return self.reply(200, {"data": f"http://{host}:{port}/upload"})
        if self.path.startswith("/api/v3/files/"):
            attributes = api.known.get(self.path.rsplit("/", 1)[1])
            if attributes is None:
                return self.reply(404, {"error": {"code": "NotFoundError", "message": "File not found"}})
            return self.reply(200, {"data": {"attributes": attributes}})
        if self.path.startswith("/api/v3/analyses/"):
            analysis = api.analyses[self.path.rsplit("/", 1)[1]]
            analysis["polls"] += 1
            status = "queued"
            if analysis["polls"] >= api.polls_to_complete:
                status = "completed"
                api.known[analysis["sha256"]] = api.upload_result
            return self.reply(200, {"data": {"attributes": {"status": status}}})
        self.reply(404, {"error": {"code": "NotFoundError", "message": "Not found"}})

    def do_POST(self):
        api = self.server.api
        api.requests.append(("POST", self.path))
        if self.headers.get("x-apikey") != API_KEY:
            return self.reply(401, {"error": {"code": "WrongCredentialsError", "message": "Wrong API key"}})
        body = self.rfile.read(int(self.headers["content-length"]))
        boundary = self.headers["content-type"].split("boundary=")[1].encode()
        content = body[body.index(b"\r\n\r\n") + 4:body.rindex(b"\r\n--" + boundary)]
        analysis_id = uuid.uuid4().hex
        api.analyses[analysis_id] = {"sha256": hashlib.sha256(content).hexdigest(), "polls": 0}
        self.reply(200, {"data": {"type": "analysis", "id": analysis_id}})

    def reply(self, status, payload):
        body = json.dumps(payload).encode()
        self.send_response(status)
        self.send_header("content-type", "application/json")
        self.send_header("content-length", str(len(body)))
        self.end_headers()
        self.wfile.write(body)


class VirusTotalScriptTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.server = ThreadingHTTPServer(("127.0.0.1", 0), FakeVirusTotal)
        cls.server.api = FakeApi()
        threading.Thread(target=cls.server.serve_forever, daemon=True).start()
        host, port = cls.server.server_address
        cls.api_url = f"http://{host}:{port}/api/v3"

    @classmethod
    def tearDownClass(cls):
        cls.server.shutdown()
        cls.server.server_close()

    def setUp(self):
        self.api = self.server.api
        self.api.reset()
        self.sleeps = []
        self.stderr = io.StringIO()
        self.enterContext(mock.patch("virustotal.time.sleep", self.sleeps.append))
        self.enterContext(mock.patch("sys.stderr", self.stderr))
        self.enterContext(mock.patch.dict(os.environ, {"VT_API_KEY": API_KEY, "VT_API_URL": self.api_url}))
        self.folder = Path(self.enterContext(tempfile.TemporaryDirectory()))

    def write_file(self, name, content):
        path = self.folder / name
        path.write_bytes(content)
        return path, hashlib.sha256(content).hexdigest()

    def run_script(self, *paths):
        outputs = {name: self.folder / f"{name}.txt" for name in ("resumen", "enlaces", "marcados")}
        argv = [f"--{name}={path}" for name, path in outputs.items()] + [str(path) for path in paths]
        code = virustotal.main(argv)
        return code, {name: path.read_text(encoding="utf-8") for name, path in outputs.items()}

    def test_known_file_is_only_looked_up(self):
        path, sha256 = self.write_file("Tai-win-Setup.exe", b"instalador" * 1000)
        self.api.known[sha256] = CLEAN

        code, outputs = self.run_script(path)

        self.assertEqual(code, 0)
        self.assertIn(
            f"| `Tai-win-Setup.exe` | 9,8 KB | 0 de 70 motores | 2023-11-14 22:13 UTC | https://www.virustotal.com/gui/file/{sha256} |",
            outputs["resumen"],
        )
        self.assertIn("Ningún motor marca el archivo.", outputs["resumen"])
        self.assertEqual(outputs["enlaces"], f"- `Tai-win-Setup.exe`: https://www.virustotal.com/gui/file/{sha256} (0 de 70 motores)\n")
        self.assertEqual(outputs["marcados"], "")
        self.assertEqual(self.api.requests, [("GET", f"/api/v3/files/{sha256}")])

    def test_unknown_file_is_uploaded_and_awaited(self):
        path, sha256 = self.write_file("facesdk-2.0.1.zip", b"codigo fuente")
        self.api.upload_result = FLAGGED

        code, outputs = self.run_script(path)

        self.assertEqual(code, 0)
        self.assertIn("| 1 de 66 motores: Microsoft (Trojan:Script/Wacatac.B!ml) |", outputs["resumen"])
        self.assertIn("Con detecciones: `facesdk-2.0.1.zip`.", outputs["resumen"])
        self.assertIn(f"https://www.virustotal.com/gui/file/{sha256} (1 de 66 motores)\n", outputs["enlaces"])
        self.assertEqual(outputs["marcados"], "facesdk-2.0.1.zip\n")
        methods_and_paths = [(method, path.rsplit("/", 1)[0]) for method, path in self.api.requests]
        self.assertEqual(methods_and_paths, [
            ("GET", "/api/v3/files"),
            ("GET", "/api/v3/files"),  # upload_url
            ("POST", ""),
            ("GET", "/api/v3/analyses"),
            ("GET", "/api/v3/analyses"),
            ("GET", "/api/v3/files"),
        ])
        self.assertEqual(self.sleeps.count(virustotal.POLL_INTERVAL), 2)

    def test_requests_are_spaced_for_the_free_quota(self):
        first, sha_first = self.write_file("a.bin", b"a")
        second, sha_second = self.write_file("b.bin", b"b")
        self.api.known[sha_first] = CLEAN
        self.api.known[sha_second] = CLEAN

        _, outputs = self.run_script(first, second)

        self.assertIn("Ningún motor marca ninguno de los 2 archivos.", outputs["resumen"])
        spacing = [seconds for seconds in self.sleeps if seconds < virustotal.POLL_INTERVAL]
        self.assertEqual(len(spacing), len(self.api.requests) - 1)
        self.assertTrue(all(15 < seconds <= virustotal.REQUEST_INTERVAL for seconds in spacing), spacing)

    def test_retries_after_429(self):
        path, sha256 = self.write_file("a.bin", b"a")
        self.api.known[sha256] = CLEAN
        self.api.fail_once.add(f"/api/v3/files/{sha256}")

        code, outputs = self.run_script(path)

        self.assertEqual(code, 0)
        self.assertIn("0 de 70 motores", outputs["resumen"])
        self.assertIn(virustotal.RETRY_WAIT, self.sleeps)
        self.assertEqual(len(self.api.requests), 2)

    def test_unfinished_analysis_is_left_pending(self):
        path, sha256 = self.write_file("Tai.AppImage", b"appimage")
        self.api.polls_to_complete = 10 ** 6

        with mock.patch("virustotal.ANALYSIS_TIMEOUT", 0):
            code, outputs = self.run_script(path)

        self.assertEqual(code, 0)
        self.assertIn("| Análisis sin terminar | - |", outputs["resumen"])
        self.assertIn("Sin terminar: `Tai.AppImage`.", outputs["resumen"])
        self.assertEqual(outputs["enlaces"], f"- `Tai.AppImage`: https://www.virustotal.com/gui/file/{sha256} (análisis pendiente)\n")

    def test_wrong_key_fails(self):
        path, _ = self.write_file("a.bin", b"a")
        os.environ["VT_API_KEY"] = "otra"

        code = virustotal.main([str(path)])

        self.assertEqual(code, 2)
        self.assertIn("401 en GET /files/", self.stderr.getvalue())

    def test_missing_key_or_file_fail(self):
        path, _ = self.write_file("a.bin", b"a")
        del os.environ["VT_API_KEY"]
        self.assertEqual(virustotal.main([str(path)]), 2)
        os.environ["VT_API_KEY"] = API_KEY
        self.assertEqual(virustotal.main([str(self.folder / "no-existe.bin")]), 2)
        self.assertEqual(self.api.requests, [])


if __name__ == "__main__":
    unittest.main()
