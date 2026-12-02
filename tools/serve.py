# Static Blazor WASM server with GitHub-Pages-style Brotli/gzip negotiation.
# usage:
#   python tools/serve.py <published-wwwroot> <port> [subpath]
# With a subpath (for example policy-playground), only /<subpath>/ is served; root-absolute
# asset URLs therefore fail instead of being silently masked. Without one, the site is at /.
import http.server
import os
import socketserver
import sys
import urllib.parse

ROOT = os.path.abspath(sys.argv[1])
PORT = int(sys.argv[2])
SUB = sys.argv[3].strip("/") if len(sys.argv) > 3 else ""
PREFIX = "/" + SUB if SUB else ""


class Handler(http.server.SimpleHTTPRequestHandler):
    def __init__(self, *args, **kwargs):
        super().__init__(*args, directory=ROOT, **kwargs)

    def do_GET(self):
        # GitHub Pages serves precompressed siblings with Content-Encoding automatically.
        enc = self.headers.get("Accept-Encoding", "")
        p = self.translate_path(self.path)
        if os.path.isfile(p):
            candidate = None
            if "br" in enc and os.path.isfile(p + ".br"):
                candidate = (p + ".br", "br")
            elif "gzip" in enc and os.path.isfile(p + ".gz"):
                candidate = (p + ".gz", "gzip")
            if candidate:
                self.send_response(200)
                self.send_header("Content-Type", self.guess_type(p))
                self.send_header("Content-Encoding", candidate[1])
                self.send_header("Vary", "Accept-Encoding")
                self.send_header("Content-Length", str(os.path.getsize(candidate[0])))
                self.end_headers()
                with open(candidate[0], "rb") as stream:
                    self.wfile.write(stream.read())
                return
        return super().do_GET()

    def translate_path(self, path):
        path = urllib.parse.unquote(path.split("?", 1)[0].split("#", 1)[0])
        if SUB:
            if path == PREFIX or path == PREFIX + "/":
                relative = "index.html"
            elif path.startswith(PREFIX + "/"):
                relative = path[len(PREFIX) + 1:]
            else:
                # Deliberately do not mask incorrect root-absolute asset references.
                return os.path.join(ROOT, "__outside_subpath__")
        else:
            relative = "index.html" if path in ("", "/") else path.lstrip("/")

        candidate = os.path.normpath(os.path.join(ROOT, relative))
        if candidate != ROOT and not candidate.startswith(ROOT + os.sep):
            return os.path.join(ROOT, "__invalid_path__")
        if os.path.isdir(candidate):
            candidate = os.path.join(candidate, "index.html")
        # SPA fallback only for route-like paths, never for missing framework/static assets.
        if not os.path.exists(candidate) and "." not in os.path.basename(relative):
            candidate = os.path.join(ROOT, "index.html")
        return candidate

    def log_message(self, fmt, *args):
        sys.stderr.write("%s - %s\n" % (self.address_string(), fmt % args))


class Server(socketserver.ThreadingTCPServer):
    daemon_threads = True
    allow_reuse_address = True


with Server(("127.0.0.1", PORT), Handler) as httpd:
    print(f"serving {ROOT} at http://127.0.0.1:{PORT}{PREFIX}/", flush=True)
    httpd.serve_forever()
