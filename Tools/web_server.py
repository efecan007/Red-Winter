#!/usr/bin/env python3
"""Serves the web version of the game (Builds/Web) to phones on the same Wi-Fi.

Only that folder is served, only while this runs. Usage: python3 Tools/web_server.py [port]
"""
import functools
import http.server
import os
import socket
import sys

ROOT = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "Builds", "Web")
PORT = int(sys.argv[1]) if len(sys.argv) > 1 else 8080
TYPES = {".js": "application/javascript", ".wasm": "application/wasm", ".data": "application/octet-stream",
         ".webmanifest": "application/manifest+json"}


class Handler(http.server.SimpleHTTPRequestHandler):
    protocol_version = "HTTP/1.1"

    def guess_type(self, path):
        # Unity's packed files: x.wasm.gz is sent as gzip-encoded x.wasm.
        plain = path[:-3] if path.endswith(".gz") else path
        return TYPES.get(os.path.splitext(plain)[1]) or super().guess_type(plain)

    def end_headers(self):
        if self.path.split("?")[0].endswith(".gz"):
            self.send_header("Content-Encoding", "gzip")
        # A new build is picked up at once; an unchanged file is not sent again.
        self.send_header("Cache-Control", "no-cache")
        super().end_headers()

    def list_directory(self, path):
        self.send_error(404)

    def log_message(self, *args):
        pass


def my_address():
    s = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
    try:
        s.connect(("192.168.255.255", 1))  # nothing is sent; it only picks the Wi-Fi address
        return s.getsockname()[0]
    except OSError:
        return "127.0.0.1"
    finally:
        s.close()


if __name__ == "__main__":
    if not os.path.exists(os.path.join(ROOT, "index.html")):
        sys.exit("Builds/Web yok. Unity'de Dark Fantasy > Build Web Version (Phone) ile oluştur.")
    server = http.server.ThreadingHTTPServer(("0.0.0.0", PORT), functools.partial(Handler, directory=ROOT))
    print(f"\n  Telefonda Safari'de aç:  http://{my_address()}:{PORT}\n\n  Kapatmak için: Ctrl + C\n", flush=True)
    try:
        server.serve_forever()
    except KeyboardInterrupt:
        pass
