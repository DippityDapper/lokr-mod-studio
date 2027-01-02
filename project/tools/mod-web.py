#!/usr/bin/env python3
"""The look and the small web plumbing shared by the upload intake (mod-upload-server.py) and the review desk (mod-review-desk.py)."""
import html
import http.server
import urllib.parse

STYLE = """
:root { color-scheme: dark; }
* { box-sizing: border-box; }
body { margin: 0; background: #1d1b19; color: #e8e2d6; font: 16px/1.5 "Noto Sans", "Segoe UI", system-ui, sans-serif; overflow-wrap: anywhere; }
main { max-width: 820px; margin: 0 auto; padding: 14px 16px 60px; }
h1 { font-size: 24px; margin: 8px 0; }
h2 { font-size: 19px; color: #f0c674; border-bottom: 1px solid #4a4238; padding-bottom: 4px; margin-top: 28px; }
a { color: #f0c674; }
nav { display: flex; flex-wrap: wrap; gap: 4px 18px; border-bottom: 1px solid #3a342d; padding: 6px 0; }
nav a { text-decoration: none; padding: 6px 0; }
.sub { color: #b9ae9c; }
.card { background: #2a2622; border: 1px solid #4a4238; border-radius: 8px; padding: 12px 14px; margin: 12px 0; }
.card h3 { margin: 0 0 4px; font-size: 17px; }
.msg { border-left: 4px solid #c79a45; background: #2a2622; padding: 10px 12px; margin: 12px 0; white-space: pre-wrap; }
.msg.bad { border-color: #c0483c; }
.badge { display: inline-block; padding: 1px 8px; border-radius: 4px; font-weight: 700; font-size: 13px; background: #3a3632; }
.badge.approved, .badge.pass { background: #22502c; } .badge.rejected, .badge.refuse, .badge.revoked { background: #7a2020; }
.badge.waiting, .badge.flag { background: #7a5a10; }
label { display: block; margin: 12px 0 4px; font-weight: 600; }
label.check { display: flex; gap: 10px; align-items: center; font-weight: 400; min-height: 44px; }
input[type=text], input[type=password], input[type=file], textarea { width: 100%; font: inherit; color: inherit; background: #15130f; border: 1px solid #5c5143; border-radius: 6px; padding: 11px; }
input[type=checkbox] { width: 24px; height: 24px; flex: none; }
textarea { min-height: 90px; }
button { font: inherit; font-weight: 700; min-height: 48px; padding: 10px 22px; margin: 12px 8px 0 0; border: 0; border-radius: 8px; background: #c79a45; color: #1d1b19; cursor: pointer; }
button.bad { background: #a8382c; color: #fff; } button.quiet { background: #4a4238; color: #e8e2d6; }
code { background: #15130f; border: 1px solid #3a342d; border-radius: 4px; padding: 2px 6px; font-size: 14px; }
li { margin: 5px 0; }
@media (max-width: 600px) { button { width: 100%; margin-right: 0; } }
"""


def e(text):
    """Text made safe for a page."""
    return html.escape("" if text is None else str(text), quote=True)


def page(title, body, links=()):
    """A whole page: the title, the links across the top and the body (HTML)."""
    nav = "<nav>%s</nav>" % "".join('<a href="%s">%s</a>' % (e(a), e(t)) for a, t in links) if links else ""
    return ('<!DOCTYPE html>\n<html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">'
            "<title>%s</title><style>%s</style></head><body><main>%s<h1>%s</h1>%s</main></body></html>\n") % (e(title), STYLE, nav, e(title), body)


def form_fields(body, content_type):
    """A POSTed form's text fields and files ({name: (file name, bytes)}), from an urlencoded or multipart body."""
    kind, _, rest = (content_type or "").partition(";")
    fields, files = {}, {}
    if kind.strip().lower() == "application/x-www-form-urlencoded":
        for name, values in urllib.parse.parse_qs(body.decode("utf-8", "replace"), keep_blank_values=True).items():
            fields[name] = "\n".join(values)
        return fields, files
    boundary = next((p.split("=", 1)[1].strip().strip('"') for p in rest.split(";") if p.strip().startswith("boundary=")), "")
    if kind.strip().lower() != "multipart/form-data" or not boundary:
        return fields, files
    mark = b"\r\n--" + boundary.encode("latin-1", "replace")
    data = b"\r\n" + body
    start = data.find(mark)
    while start >= 0:
        start += len(mark)
        if data[start:start + 2] == b"--":
            break
        head_end = data.find(b"\r\n\r\n", start)
        end = data.find(mark, head_end + 4)
        if head_end < 0 or end < 0:
            break
        disposition = next((l for l in data[start:head_end].decode("utf-8", "replace").split("\r\n") if l.lower().startswith("content-disposition:")), "")
        given = {}
        for part in disposition.split(";")[1:]:
            name, _, value = part.strip().partition("=")
            given[name.lower()] = value.strip('"')
        content = data[head_end + 4:end]
        if "filename" in given:
            files[given.get("name", "")] = (given["filename"], content)
        else:
            fields[given.get("name", "")] = content.decode("utf-8", "replace")
        start = end
    return fields, files


class Handler(http.server.BaseHTTPRequestHandler):
    """A request handler that sends pages with safe headers and reads bodies within a limit."""

    server_version = "lokr"
    sys_version = ""
    timeout = 120

    def reply(self, status, content, kind="text/html; charset=utf-8", headers=()):
        """Sends a whole answer."""
        data = content if isinstance(content, bytes) else content.encode("utf-8")
        self.send_response(status)
        names = {n.lower() for n, _ in headers}
        defaults = (("Content-Security-Policy", "default-src 'none'; style-src 'unsafe-inline'; img-src 'self' data:; media-src 'self'; form-action 'self'; frame-ancestors 'none'"),
                    ("X-Content-Type-Options", "nosniff"), ("Referrer-Policy", "no-referrer"), ("Cache-Control", "no-store"))
        for name, value in [d for d in defaults if d[0].lower() not in names] + list(headers):
            self.send_header(name, value)
        self.send_header("Content-Type", kind)
        self.send_header("Content-Length", str(len(data)))
        self.end_headers()
        if self.command != "HEAD":
            self.wfile.write(data)

    def body(self, limit):
        """The request's body, or None when it has no length or is longer than limit (read and dropped, so the refusal arrives)."""
        try:
            length = int(self.headers.get("Content-Length", ""))
        except ValueError:
            return None
        if length < 0:
            return None
        if length > limit:
            left = min(length, limit * 2)
            while left > 0:
                chunk = self.rfile.read(min(left, 1 << 16))
                if not chunk:
                    break
                left -= len(chunk)
            self.close_connection = True
            return None
        data = self.rfile.read(length)
        return data if len(data) == length else None
