#!/usr/bin/env python3
"""Tiny local web server for the Unity WebGL build in Build/WebGL.

Why this exists
---------------
Unity's default WebGL build ships Brotli-compressed files (*.br). Browsers only
decode a .br file when the web server sends the matching response header
`Content-Encoding: br`. Plain `python -m http.server` does NOT send that header,
so the build fails to load ("Unable to parse framework.js").

This script is a drop-in replacement that adds the right headers for every
compression variant Unity can output (.br, .gz) and the correct MIME types.

Usage:
    python Tools/serve_webgl.py            # http://localhost:8000
    python Tools/serve_webgl.py 9000       # custom port

Any production static host that understands pre-compressed files (GitHub Pages,
Netlify, Cloudflare Pages, nginx with gzip/brotli_static) also works without it.
"""
from __future__ import annotations

import http.server
import os
import socketserver
import sys

REPO_ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
WEB_ROOT = os.path.join(REPO_ROOT, "Build", "WebGL")

class WebGLRequestHandler(http.server.SimpleHTTPRequestHandler):
    # Unity's compressed files look like "WebGL.wasm.br" or "WebGL.framework.js.gz".
    # SimpleHTTPRequestHandler only looks at the last extension, so teach it to
    # look through the compression suffix for the real file type.
    def guess_type(self, path):
        root, ext = os.path.splitext(path)
        if ext in (".br", ".gz"):
            path = root
        return super().guess_type(path)

    def end_headers(self):
        # Browsers only decode a pre-compressed body when this header is present.
        path = self.path.split("?", 1)[0].lower()
        if path.endswith(".br"):
            self.send_header("Content-Encoding", "br")
        elif path.endswith(".gz"):
            self.send_header("Content-Encoding", "gzip")
        if path.endswith("index.html") or path == "/":
            self.send_header("Cache-Control", "no-cache")
        super().end_headers()

    def __init__(self, *args, **kwargs):
        super().__init__(*args, directory=WEB_ROOT, **kwargs)

    def log_message(self, fmt, *args):  # keep the console readable
        sys.stdout.write("  %s\n" % (fmt % args))
        sys.stdout.flush()


class ReusableTCPServer(socketserver.ThreadingTCPServer):
    allow_reuse_address = True
    daemon_threads = True


def main() -> int:
    port = int(sys.argv[1]) if len(sys.argv) > 1 else 8000
    if not os.path.isfile(os.path.join(WEB_ROOT, "index.html")):
        print("Build/WebGL/index.html not found. Run 'Slot Game > Build WebGL' in Unity first.")
        return 1

    with ReusableTCPServer(("127.0.0.1", port), WebGLRequestHandler) as server:
        print(f"Serving {WEB_ROOT}")
        print(f"Open http://localhost:{port}/ in your browser (Ctrl+C to stop)")
        try:
            server.serve_forever()
        except KeyboardInterrupt:
            print("\nStopped.")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
