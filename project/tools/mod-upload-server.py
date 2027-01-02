#!/usr/bin/env python3
"""A mod server's upload intake (docs/modding/mod-servers.md, "Taking uploads on your server"): modders with an invite
key upload a mod's zip into a private queue and follow its state; the owner's computer takes the queue with the collect
commands. It runs on the server behind a web server that sends it /upload, /status, /rules and /api/; nothing in its
data folder is ever served as a file. Python's standard library only, with mod-catalog.py and mod-web.py beside it.

  mod-upload-server.py --data DIR serve [--address 127.0.0.1] [--port 8787]
  mod-upload-server.py --data DIR collect list | get ID | done ID | status ID STATE | keys-list | keys-add | keys-revoke
  mod-upload-server.py --data DIR forced      collect's commands from SSH_ORIGINAL_COMMAND (an ssh forced command)

Names and reasons are read from standard input, so the commands themselves only hold ids and fixed words.
"""
import argparse
import contextlib
import datetime
import hashlib
import hmac
import http.server
import importlib.util
import json
import os
import re
import secrets
import shutil
import sys
import tempfile
import threading
import time

HERE = os.path.dirname(os.path.abspath(__file__))


def load_tool(name, file):
    """One of the scripts beside this one as a module."""
    spec = importlib.util.spec_from_file_location(name, os.path.join(HERE, file))
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


CATALOG = load_tool("mod_catalog", "mod-catalog.py")
WEB = load_tool("mod_web", "mod-web.py")
e = WEB.e

LIMITS = {"zip": 64 * 1024 * 1024, "waiting": 3, "daily": 5, "total": 2 * 1024 * 1024 * 1024, "hourly": 30, "note": 1000}
ID_FORM = re.compile(r"^[0-9]{14}-[0-9a-f]{12}$")
STATES = {"approved": "approved", "rejected": "rejected", "taken-down": "taken down", "revoked": "revoked"}
LINKS = (("/upload", "Upload"), ("/status", "My uploads"), ("/rules", "Rules"))


class Refused(Exception):
    """An upload or a command refused, with why (and the HTTP status that says so)."""

    def __init__(self, why, status=400):
        super().__init__(why)
        self.status = status


def now():
    """The time as the records write it (UTC, to the second)."""
    return datetime.datetime.now(datetime.timezone.utc).strftime("%Y-%m-%dT%H:%M:%SZ")


class Store:
    """The data folder: keys.json, owners.json, rules.json, pending/<id>/ (upload.zip, meta.json) and status/<id>.json."""

    def __init__(self, folder, limits=None):
        self.folder = os.path.abspath(folder)
        self.limits = dict(LIMITS, **(limits or {}))
        self.thread_lock = threading.RLock()
        for name in ("pending", "status"):
            os.makedirs(os.path.join(self.folder, name), mode=0o700, exist_ok=True)

    def path(self, *parts):
        """A path in the data folder."""
        return os.path.join(self.folder, *parts)

    def read(self, name, default):
        """A JSON file of the data folder, or default."""
        try:
            with open(self.path(name), encoding="utf-8-sig") as f:
                return json.load(f)
        except (OSError, ValueError):
            return default

    def write(self, name, data):
        """Writes a JSON file of the data folder, replacing it whole."""
        target = self.path(name)
        with open(target + ".writing", "w", encoding="utf-8") as f:
            json.dump(data, f, indent=2, ensure_ascii=False)
        os.replace(target + ".writing", target)

    @contextlib.contextmanager
    def lock(self):
        """Holds the data folder's lock, between threads and between processes."""
        with self.thread_lock, open(self.path(".lock"), "a") as held:
            try:
                import fcntl
                fcntl.flock(held, fcntl.LOCK_EX)
            except ImportError:
                pass
            yield

    def keys(self):
        """The invite keys, without the keys themselves (only their SHA-256 is kept)."""
        return self.read("keys.json", [])

    def add_key(self, name):
        """Makes a modder's invite key; returns it (it is shown this once)."""
        name = " ".join((name or "").split())
        if not name or len(name) > CATALOG.MAX_NAME:
            raise Refused("a key needs the modder's name (up to %d characters)" % CATALOG.MAX_NAME)
        with self.lock():
            keys = self.keys()
            if any(k["name"].casefold() == name.casefold() and not k.get("revoked") for k in keys):
                raise Refused("%s has a key already: take it back first" % name)
            key = "lokr-" + secrets.token_urlsafe(24)
            keys.append({"name": name, "sha256": hashlib.sha256(key.encode()).hexdigest(), "made": now()})
            self.write("keys.json", keys)
        return key

    def revoke_key(self, name):
        """Takes a modder's key back."""
        name = " ".join((name or "").split())
        with self.lock():
            keys = self.keys()
            found = [k for k in keys if k["name"].casefold() == name.casefold() and not k.get("revoked")]
            if not found:
                raise Refused("no key for %s" % name)
            found[0]["revoked"] = now()
            self.write("keys.json", keys)

    def owner_of(self, key):
        """The modder's name an invite key belongs to, or None."""
        digest = hashlib.sha256((key or "").strip().encode()).hexdigest()
        found = None
        for item in self.keys():
            if hmac.compare_digest(item["sha256"], digest) and not item.get("revoked"):
                found = item["name"]
        return found

    def uploads(self):
        """Every upload's record, oldest first."""
        found = []
        for name in sorted(os.listdir(self.path("status"))):
            if name.endswith(".json") and ID_FORM.match(name[:-5]):
                found.append(self.read(os.path.join("status", name), None))
        return [u for u in found if u]

    def upload(self, upload_id):
        """One upload's record; refused when there is none."""
        record = self.read(os.path.join("status", upload_id + ".json"), None) if ID_FORM.match(upload_id or "") else None
        if not record:
            raise Refused("no such upload", 404)
        return record

    def check_limits(self, modder, size):
        """Refuses an upload past the modder's or the queue's limits."""
        mine = [u for u in self.uploads() if u["modder"] == modder]
        if sum(1 for u in mine if u["state"] == "waiting") >= self.limits["waiting"]:
            raise Refused("you have %d uploads waiting for review already: wait for those first" % self.limits["waiting"], 429)
        day = (datetime.datetime.now(datetime.timezone.utc) - datetime.timedelta(days=1)).strftime("%Y-%m-%dT%H:%M:%SZ")
        if sum(1 for u in mine if u["received"] > day) >= self.limits["daily"]:
            raise Refused("you have uploaded %d times in a day: try again tomorrow" % self.limits["daily"], 429)
        held = sum(os.path.getsize(os.path.join(folder, n)) for folder, _, names in os.walk(self.path("pending")) for n in names)
        if held + size > self.limits["total"]:
            raise Refused("the server's queue is full: try again later", 503)

    def add_upload(self, modder, data, note=""):
        """Puts a modder's zip in the queue after the cheap checks; returns its record."""
        if not data:
            raise Refused("no zip was sent")
        if len(data) > self.limits["zip"]:
            raise Refused("the zip is too big: up to %d MiB" % (self.limits["zip"] >> 20), 413)
        note = (note or "").strip()[:self.limits["note"]]
        with tempfile.TemporaryDirectory(prefix=".incoming-", dir=self.folder) as temp:
            zip_path = os.path.join(temp, "upload.zip")
            with open(zip_path, "wb") as f:
                f.write(data)
            try:
                entry, _ = CATALOG.read_zip(zip_path)
            except CATALOG.Refused as why:
                raise Refused("the game would refuse this zip: %s" % why)
            except Exception:
                raise Refused("this zip can't be read")
            if entry["author"].casefold() != modder.casefold():
                raise Refused("its mod.json's author is %r, but your key's name is %r: they must be the same" % (entry["author"], modder))
            with self.lock():
                owner = self.read("owners.json", {}).get(entry["id"].lower())
                if owner and owner.casefold() != modder.casefold():
                    raise Refused("the mod id %s belongs to another modder: rename your mod and send it again" % entry["id"], 409)
                self.check_limits(modder, len(data))
                upload_id = datetime.datetime.now(datetime.timezone.utc).strftime("%Y%m%d%H%M%S") + "-" + secrets.token_hex(6)
                record = {"id": upload_id, "modder": modder, "mod": entry["id"], "name": entry["name"], "version": entry["version"], "size": len(data),
                          "sha256": hashlib.sha256(data).hexdigest(), "received": now(), "note": note, "state": "waiting", "reason": None, "time": now()}
                folder = self.path("pending", upload_id)
                os.makedirs(folder, mode=0o700)
                shutil.move(zip_path, os.path.join(folder, "upload.zip"))
                self.write(os.path.join("status", upload_id + ".json"), record)
        return record

    def decide(self, upload_id, state, reason=""):
        """Records the reviewer's decision; an approval ties the mod id to its modder."""
        if state not in STATES:
            raise Refused("a state is %s" % ", ".join(STATES))
        with self.lock():
            record = self.upload(upload_id)
            record.update(state=STATES[state], reason=" ".join((reason or "").split())[:1000] or None, time=now())
            self.write(os.path.join("status", upload_id + ".json"), record)
            if state == "approved":
                owners = self.read("owners.json", {})
                owners.setdefault(record["mod"].lower(), record["modder"])
                self.write("owners.json", owners)

    def pending(self):
        """The uploads not yet taken by the owner's computer, as the review queue lists them."""
        return [{"upload": u["id"], "name": "%s-%s.zip" % (u["mod"], re.sub(r"[^A-Za-z0-9._-]", "_", u["version"])), "sha256": u["sha256"],
                 "meta": {"modder": u["modder"], "note": u["note"], "time": u["received"]}}
                for u in self.uploads() if os.path.isfile(self.path("pending", u["id"], "upload.zip"))]

    def taken(self, upload_id):
        """Removes an upload's zip once the owner's computer has it."""
        self.upload(upload_id)
        shutil.rmtree(self.path("pending", upload_id), ignore_errors=True)


def rules_body(rules):
    """The rules page: what every server's uploads must be, then this server's own rules."""
    own = rules.get("refuse") or []
    tagged = rules.get("matureOnlyTagged") or []
    items = ["Your own work, or work you may share, with credit.",
             "Never the game's own art, sounds, files or anything ripped from it.",
             "No DLLs: C# goes in as source, which is read before approval.",
             "No network use, programs, native calls, hidden or downloaded code, nor files outside the mod's folder, unless the description says why.",
             "Don't pose as official or as another modder."]
    out = "<h2>Every mod</h2><ul>%s</ul>" % "".join("<li>%s</li>" % e(i) for i in items)
    if own:
        out += "<h2>Not accepted here</h2><ul>%s</ul>" % "".join("<li>%s</li>" % e(i) for i in own)
    if tagged:
        out += "<h2>Only when marked mature</h2><p>%s. Set <code>\"mature\": true</code> in mod.json.</p>" % e(", ".join(tagged).capitalize())
    out += ("<h2>What happens to an upload</h2><p>It stays private until a person has reviewed it; every new version is reviewed again. "
            "Any mod can be refused or removed, with a reason. A review lowers risk but can't promise a mod is safe.</p>"
            "<p>The server keeps your key's name, the zip until it is collected for review, your note, and the upload's result.</p>"
            "<p>If a mod here uses work of yours without permission, tell the server's owner and ask for it to be removed.</p>")
    return out


UPLOAD_FORM = """<p>Send the zip that Mod Studio's <b>Share this mod</b> made. It is reviewed by a person before anyone else can see it.</p>
<form method="post" action="/upload" enctype="multipart/form-data">
<label for="key">Your invite key</label><input type="password" id="key" name="key" required autocomplete="current-password">
<label for="zip">The mod's zip (up to %d MiB)</label><input type="file" id="zip" name="zip" accept=".zip" required>
<label for="note">Note to the reviewer (optional)</label><textarea id="note" name="note" maxlength="1000"></textarea>
<button type="submit">Upload</button></form>"""
STATUS_FORM = """<form method="post" action="/status"><label for="key">Your invite key</label>
<input type="password" id="key" name="key" required autocomplete="current-password"><button type="submit">Show my uploads</button></form>"""


def upload_card(record):
    """One upload as its modder sees it."""
    return '<div class="card"><h3>%s %s</h3><span class="badge %s">%s</span> <span class="sub">sent %s</span>%s</div>' % (
        e(record["name"]), e(record["version"]), e(record["state"].split()[0]), e(record["state"]), e(record["received"]),
        "<p>Reason: %s</p>" % e(record["reason"]) if record.get("reason") else "")


def public_record(record):
    """An upload's record as the API tells its modder."""
    return {k: record.get(k) for k in ("id", "mod", "version", "state", "reason", "received", "time")}


class Intake(WEB.Handler):
    """The intake's routes."""

    def send(self, status, title, body):
        """A page of the intake."""
        self.reply(status, WEB.page(title, body, LINKS))

    def send_json(self, status, data):
        """An API answer."""
        self.reply(status, json.dumps(data), "application/json")

    def address(self):
        """Who is asking, as the proxy on this computer says."""
        peer = self.client_address[0]
        if peer in ("127.0.0.1", "::1"):
            return self.headers.get("CF-Connecting-IP") or (self.headers.get("X-Forwarded-For") or peer).split(",")[-1].strip()
        return peer

    def bearer(self):
        """The invite key of an API request."""
        kind, _, key = (self.headers.get("Authorization") or "").partition(" ")
        return key.strip() if kind.lower() == "bearer" else ""

    def modder(self, key):
        """The modder a key belongs to; refused when there is none."""
        name = self.server.store.owner_of(key)
        if not name:
            raise Refused("that invite key isn't known (or was taken back)", 401)
        return name

    def throttle(self):
        """Refuses an address that has posted too often in the last hour."""
        with self.server.store.thread_lock:
            hits = self.server.hits
            cut = time.time() - 3600
            for address in [a for a, t in hits.items() if t[-1] < cut]:
                del hits[address]
            mine = hits.setdefault(self.address(), [])
            mine[:] = [t for t in mine if t >= cut] + [time.time()]
            if len(mine) > self.server.store.limits["hourly"]:
                raise Refused("too many requests from your address: try again in an hour", 429)

    def do_GET(self):
        path = self.path.split("?")[0]
        store = self.server.store
        try:
            if path in ("/upload", "/"):
                self.send(200, "Upload a mod", UPLOAD_FORM % (store.limits["zip"] >> 20))
            elif path == "/status":
                self.send(200, "My uploads", STATUS_FORM)
            elif path == "/rules":
                self.send(200, "Rules", rules_body(store.read("rules.json", {})))
            elif path.startswith("/api/uploads/"):
                name = self.modder(self.bearer())
                record = store.upload(path[len("/api/uploads/"):])
                if record["modder"] != name:
                    raise Refused("no such upload", 404)
                self.send_json(200, public_record(record))
            else:
                self.send(404, "Not found", "<p>There is nothing here.</p>")
        except Refused as why:
            self.refuse(why)

    do_HEAD = do_GET

    def refuse(self, why):
        """Says why a request was refused, as JSON for the API and a page otherwise."""
        if self.path.startswith("/api/"):
            self.send_json(why.status, {"error": str(why)})
        else:
            self.send(why.status, "Not accepted", '<div class="msg bad">%s</div><p><a href="%s">Back</a></p>' % (e(why), "/status" if self.path.startswith("/status") else "/upload"))

    def do_POST(self):
        path = self.path.split("?")[0]
        if path not in ("/upload", "/status", "/api/upload"):
            self.close_connection = True
            return self.send(404, "Not found", "<p>There is nothing here.</p>")
        store = self.server.store
        if not self.server.slots.acquire(timeout=30):
            self.close_connection = True
            return self.refuse(Refused("the server is busy: try again in a minute", 503))
        try:
            self.throttle()
            limit = 16 * 1024 if path == "/status" else store.limits["zip"] + 64 * 1024
            if path == "/api/upload":
                self.modder(self.bearer())
            body = self.body(limit)
            if body is None:
                raise Refused("the upload is too big: up to %d MiB" % (store.limits["zip"] >> 20), 413)
            fields, files = WEB.form_fields(body, self.headers.get("Content-Type"))
            name = self.modder(self.bearer() if path == "/api/upload" else fields.get("key"))
            if path == "/status":
                mine = [u for u in store.uploads() if u["modder"] == name]
                return self.send(200, "My uploads", "<p>%s</p>%s" % (e(name), "".join(upload_card(u) for u in reversed(mine)) or "<p>No uploads yet.</p>"))
            record = store.add_upload(name, files.get("zip", ("", b""))[1], fields.get("note"))
            if path == "/api/upload":
                self.send_json(201, public_record(record))
            else:
                self.send(201, "Uploaded", '<div class="msg">Your upload is waiting for review.</div>%s<p>Follow it under <a href="/status">My uploads</a>.</p>' % upload_card(record))
        except Refused as why:
            self.refuse(why)
        finally:
            self.server.slots.release()


def make_server(data, address="127.0.0.1", port=8787, limits=None):
    """The intake's web server, not yet serving."""
    server = http.server.ThreadingHTTPServer((address, port), Intake)
    server.daemon_threads = True
    server.store = Store(data, limits)
    server.slots = threading.Semaphore(2)
    server.hits = {}
    return server


def collect(store, words, stdin=None, stdout=None):
    """One of the owner's collect commands; returns the exit code."""
    stdin = stdin or sys.stdin
    stdout = stdout or sys.stdout.buffer
    verb, args = (words[0], words[1:]) if words else ("", [])

    def say(data):
        stdout.write((json.dumps(data) + "\n").encode("utf-8"))

    try:
        if verb == "list" and not args:
            say(store.pending())
        elif verb == "get" and len(args) == 1:
            store.upload(args[0])
            try:
                with open(store.path("pending", args[0], "upload.zip"), "rb") as f:
                    shutil.copyfileobj(f, stdout)
            except OSError:
                raise Refused("that upload was taken already")
        elif verb == "done" and len(args) == 1:
            store.taken(args[0])
        elif verb == "status" and len(args) == 2:
            store.decide(args[0], args[1], stdin.read(8192))
        elif verb == "keys-list" and not args:
            say([{k: v for k, v in key.items() if k != "sha256"} for key in store.keys()])
        elif verb == "keys-add" and not args:
            say({"key": store.add_key(stdin.read(1024))})
        elif verb == "keys-revoke" and not args:
            store.revoke_key(stdin.read(1024))
        else:
            raise Refused("unknown command")
    except Refused as why:
        print(why, file=sys.stderr)
        return 1
    stdout.flush()
    return 0


def main(argv=None):
    parser = argparse.ArgumentParser(description="A mod server's upload intake.")
    parser.add_argument("--data", required=True, help="the private data folder (never served as files)")
    commands = parser.add_subparsers(dest="command", required=True)
    serve = commands.add_parser("serve", help="serves the upload, status and rules pages")
    serve.add_argument("--address", default="127.0.0.1")
    serve.add_argument("--port", type=int, default=8787)
    collected = commands.add_parser("collect", help="the owner's commands on the queue and keys")
    collected.add_argument("words", nargs=argparse.REMAINDER)
    commands.add_parser("forced", help="collect's commands from SSH_ORIGINAL_COMMAND")
    args = parser.parse_args(argv)
    if args.command == "serve":
        server = make_server(args.data, args.address, args.port)
        print("serving on http://%s:%d" % server.server_address[:2], flush=True)
        with contextlib.suppress(KeyboardInterrupt):
            server.serve_forever()
        return 0
    words = args.words if args.command == "collect" else os.environ.get("SSH_ORIGINAL_COMMAND", "").split()
    return collect(Store(args.data), words)


if __name__ == "__main__":
    sys.exit(main())
