"""Serves this folder on https://localhost:3443 for development. Run through dev.ps1.

A page Excel loads has to come over HTTPS, and http.server does not say no-cache, which
leaves Excel running yesterday's script.
"""

import http.server
import os
import ssl

ROOT = os.path.dirname(os.path.abspath(__file__))
SERVED = ("/taskpane.html", "/functions.json", "/src/", "/lib/", "/assets/", "/licenses/", "/checks/")


class Handler(http.server.SimpleHTTPRequestHandler):
    extensions_map = {
        **http.server.SimpleHTTPRequestHandler.extensions_map,
        ".js": "text/javascript",
        ".json": "application/json",
        ".wasm": "application/wasm",
    }

    def __init__(self, *args, **kwargs):
        super().__init__(*args, directory=ROOT, **kwargs)

    def send_head(self):
        # .dev holds the private key.
        inside = os.path.relpath(self.translate_path(self.path), ROOT).replace(os.sep, "/")
        if not ("/" + inside).startswith(SERVED):
            self.send_error(404)
            return None
        return super().send_head()

    def end_headers(self):
        self.send_header("Cache-Control", "no-cache")
        self.send_header("Access-Control-Allow-Origin", "*")
        super().end_headers()


server = http.server.ThreadingHTTPServer(("127.0.0.1", 3443), Handler)
context = ssl.SSLContext(ssl.PROTOCOL_TLS_SERVER)
context.load_cert_chain(os.path.join(ROOT, ".dev", "cert.pem"), os.path.join(ROOT, ".dev", "key.pem"))
server.socket = context.wrap_socket(server.socket, server_side=True)
print("Serving https://localhost:3443  (Ctrl+C stops it)", flush=True)
try:
    server.serve_forever()
except KeyboardInterrupt:
    pass
