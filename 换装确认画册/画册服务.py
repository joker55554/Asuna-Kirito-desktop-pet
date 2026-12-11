"""Loopback-only costume review book. The adjacent JSON is the project copy."""
import argparse
import base64
import hashlib
import json
import os
import secrets
import tempfile
import threading
import urllib.request
from datetime import datetime
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path

ROOT = Path(__file__).resolve().parent
BOOK = ROOT / "换装设定画册.html"
RECORDS = ROOT / "审阅记录.json"
PORT = 49372
TITLES = {
    "k-sao": "桐人 · 黑色长衣", "k-alo": "桐人 · 影精灵",
    "k-academy": "桐人 · 上级修剑士制服", "k-ggo": "桐人 · 幽灵子弹",
    "a-sao": "亚丝娜 · 血盟骑士团", "a-alo": "亚丝娜 · 水精灵",
    "a-stacia": "亚丝娜 · 创世神史提西亚", "a-casual": "亚丝娜 · 结城明日奈私服",
}
DEFAULT = {"status": "待确认", "note": ""}
LOCK = threading.Lock()
IMPORT_TICKET = secrets.token_urlsafe(32)


def load():
    if not RECORDS.exists():
        return {}
    records = json.loads(RECORDS.read_text(encoding="utf-8"))
    if not isinstance(records, dict):
        raise ValueError("审阅记录格式异常")
    return records


def store(records):
    out = tempfile.NamedTemporaryFile(mode="w", encoding="utf-8", dir=RECORDS.parent, suffix=".tmp", delete=False)
    draft = Path(out.name)
    try:
        with out:
            json.dump(records, out, ensure_ascii=False, indent=2)
            out.flush()
            os.fsync(out.fileno())
        os.replace(draft, RECORDS)
    finally:
        draft.unlink(missing_ok=True)


def valid(field, value):
    return isinstance(value, str) and (field == "note" or
                                      field == "status" and value in ("待确认", "打回", "通过"))


def updated(key, fields):
    return {"造型": TITLES[key], **DEFAULT, **fields,
            "更新时间": datetime.now().astimezone().isoformat(timespec="seconds")}


class BookServer(ThreadingHTTPServer):
    daemon_threads = True


class Handler(BaseHTTPRequestHandler):
    def log_message(self, *args):
        pass

    def respond(self, status, data, mime="application/json; charset=utf-8"):
        body = data if isinstance(data, bytes) else json.dumps(data, ensure_ascii=False).encode()
        self.send_response(status)
        self.send_header("Content-Type", mime)
        self.send_header("Content-Length", str(len(body)))
        self.send_header("Cache-Control", "no-store")
        self.send_header("X-Content-Type-Options", "nosniff")
        self.send_header("Referrer-Policy", "no-referrer")
        self.send_header("X-Frame-Options", "DENY")
        self.end_headers()
        self.wfile.write(body)

    def local_host(self):
        return self.headers.get("Host") == f"127.0.0.1:{self.server.server_port}"

    def do_GET(self):
        if not self.local_host():
            return self.respond(403, {})
        try:
            if self.path == "/":
                return self.respond(200, BOOK.read_bytes(), "text/html; charset=utf-8")
            if self.path == "/api/book":
                return self.respond(200, {"book": hashlib.sha256(str(ROOT).encode()).hexdigest(), "ticket": IMPORT_TICKET})
            if self.path == "/ready.png":
                return self.respond(200, base64.b64decode("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+aF1kAAAAASUVORK5CYII="), "image/png")
            if self.path == "/api/reviews":
                with LOCK:
                    records = load()
                return self.respond(200, records)
        except (OSError, ValueError):
            return self.respond(500, {"error": "无法读取画册或项目意见"})
        self.respond(404, {})

    def do_POST(self):
        if not self.local_host() or self.headers.get("Origin") != "http://" + self.headers.get("Host"):
            return self.respond(403, {})
        if self.path not in ("/api/reviews", "/api/import"):
            return self.respond(404, {})
        if self.path == "/api/import" and not secrets.compare_digest(self.headers.get("X-Import-Ticket", ""), IMPORT_TICKET):
            return self.respond(403, {})
        if self.headers.get_content_type() != "application/json":
            return self.respond(415, {})
        try:
            length = int(self.headers.get("Content-Length", 0))
            if not 0 < length <= 512 * 1024:
                return self.respond(413, {})
            data = json.loads(self.rfile.read(length))
            if not isinstance(data, dict):
                return self.respond(400, {})
        except (ValueError, UnicodeError):
            return self.respond(400, {})
        with LOCK:
            try:
                records = load()
                if self.path == "/api/import":
                    changed = False
                    for key, old in data.items():
                        if key not in TITLES or key in records or not isinstance(old, dict):
                            continue
                        status = old.get("status", "待确认")
                        if status == "需调整":
                            status = "打回"
                        note = old.get("note", "")
                        if valid("status", status) and valid("note", note) and (note or status != "待确认"):
                            records[key] = updated(key, {"status": status, "note": note})
                            changed = True
                    if changed:
                        store(records)
                else:
                    key, field, value, base = (data.get(k) for k in ("key", "field", "value", "base"))
                    if not isinstance(key, str) or key not in TITLES or field not in ("note", "status") or not valid(field, value) or not valid(field, base):
                        return self.respond(400, {})
                    entry = records.get(key, DEFAULT)
                    if entry[field] not in (value, base):
                        return self.respond(409, records)
                    if entry[field] != value:
                        records[key] = updated(key, {**entry, field: value})
                        store(records)
            except (OSError, ValueError, KeyError, TypeError):
                return self.respond(500, {"error": "无法读写项目意见"})
        self.respond(200, records)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--open", action="store_true")
    options = parser.parse_args()
    ticket = IMPORT_TICKET
    try:
        server = BookServer(("127.0.0.1", PORT), Handler)
    except OSError:
        with urllib.request.urlopen(f"http://127.0.0.1:{PORT}/api/book", timeout=3) as response:
            existing = json.load(response)
            if existing.get("book") != hashlib.sha256(str(ROOT).encode()).hexdigest():
                raise RuntimeError("画册端口已被其他程序使用")
            ticket = existing["ticket"]
        server = None
    if options.open:
        # File-origin legacy notes are accessible only at the original local page.
        bridge = ROOT / "本机画册连接.js"
        bridge.write_text("window.albumImportTicket=" + json.dumps(ticket) + ";", encoding="ascii")
        os.startfile(str(BOOK))
    if server:
        with server:
            server.serve_forever()


if __name__ == "__main__":
    try:
        main()
    except Exception as error:
        import ctypes
        ctypes.windll.user32.MessageBoxW(None, str(error), "画册启动失败", 16)
        raise
