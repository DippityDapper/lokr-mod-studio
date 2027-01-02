#!/usr/bin/env python3
"""The review desk (mod-review-queue.py desk): a web page on the server owner's computer for the review queue: what waits,
each upload's review page, approve, reject, take down, switch off, invite keys and publish. It serves only this computer
and private addresses (a tailnet), behind a login token shown in the terminal. The signing key's passphrase is typed into
the page at publish and handed to openssl on its standard input, never kept and never logged.
"""
import contextlib
import hmac
import http.cookies
import http.server
import importlib.util
import ipaddress
import os
import secrets
import shutil
import subprocess
import threading
import time
import urllib.parse

HERE = os.path.dirname(os.path.abspath(__file__))


def load_tool(name, file):
    """One of the scripts beside this one as a module."""
    spec = importlib.util.spec_from_file_location(name, os.path.join(HERE, file))
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


QUEUE = load_tool("mod_review_queue", "mod-review-queue.py")
WEB = load_tool("mod_web", "mod-web.py")
CATALOG = QUEUE.CATALOG
e = WEB.e

LINKS = (("/", "Waiting"), ("/mods", "Mods"), ("/keys", "Keys"))
PUBLISHED_AT = "desk-published.json"
AUTOMATIC = ("e", "g")
TYPES = {".png": "image/png", ".jpg": "image/jpeg", ".jpeg": "image/jpeg", ".wav": "audio/wav", ".ogg": "audio/ogg"}
TAILNET = ipaddress.ip_network("100.64.0.0/10")


def allowed_address(address):
    """Whether the desk may serve on an address: this computer, a private network or a tailnet, never everything."""
    try:
        found = ipaddress.ip_address(address)
    except ValueError:
        return False
    return not found.is_unspecified and (found.is_loopback or found.is_private or (found.version == 4 and found in TAILNET))


def tailnet_address():
    """This computer's tailnet address, or None."""
    if not shutil.which("tailscale"):
        return None
    try:
        out = subprocess.run(["tailscale", "ip", "-4"], stdout=subprocess.PIPE, stderr=subprocess.DEVNULL, timeout=10).stdout.decode().split()
    except (OSError, subprocess.TimeoutExpired):
        return None
    return out[0] if out and allowed_address(out[0]) else None


class Desk:
    """What the desk's addresses share: the settings, the login, the last messages and the lock one action holds."""

    def __init__(self, config_path, pull_every=300):
        self.config_path = config_path
        self.pull_every = pull_every
        self.token = secrets.token_urlsafe(18)
        self.session = secrets.token_urlsafe(32)
        self.csrf = secrets.token_urlsafe(32)
        self.lock = threading.RLock()
        self.flash = []
        self.trouble = None
        self.next_pull = 0

    @property
    def config(self):
        return QUEUE.load_config(self.config_path)

    def act(self, action):
        """Runs an action under the lock, keeping what it says (or why it stopped) for the next page; whether it worked."""
        said = []
        with self.lock:
            try:
                action(lambda line: said.append(str(line)))
                self.flash = [(False, "\n".join(said))] if said else []
                return True
            except (SystemExit, OSError, CATALOG.Refused) as why:
                self.flash = [(True, "\n".join(said + [str(why)]))]
                return False

    def auto_reject(self, say):
        """Rejects uploads with an obvious failure (malware found, a precompiled DLL), with the reason filled in."""
        config = self.config
        for number in QUEUE.upload_numbers(config):
            upload = QUEUE.Upload(config, number)
            if upload.status.get("state") != "reviewed":
                continue
            found = []
            for check in (upload.review or {}).get("checks") or []:
                if check["id"] in AUTOMATIC:
                    found += [(l["file"] + ": " if l.get("file") else "") + l["text"] for l in check["lines"] if l["level"] == "refuse"]
            if found:
                QUEUE.reject(config, number, "Refused automatically: " + "; ".join(found[:5]), say=say)

    def tick(self):
        """One round of the desk's own work: the automatic rejections and, when due, a pull."""
        with self.lock:
            said = []
            try:
                self.auto_reject(said.append)
                config = self.config
                old = any(QUEUE.is_old(config, QUEUE.Upload(config, n)) for n in QUEUE.upload_numbers(config))
                if self.pull_every and (old or time.time() >= self.next_pull):
                    self.next_pull = time.time() + self.pull_every
                    QUEUE.pull(config, say=said.append)
                self.trouble = None
            except (SystemExit, OSError, CATALOG.Refused) as why:
                self.trouble = str(why)

    def approved_head(self):
        """The approved folder's last commit."""
        return QUEUE.git(self.config["approved"], "rev-parse", "-q", "--verify", "HEAD", check=False)

    def unpublished(self):
        """Whether the approved folder changed since the desk last published."""
        record = QUEUE.read_json(os.path.join(self.config["uploads"], PUBLISHED_AT), {})
        return record.get("head") != self.approved_head()

    def publish(self, passphrase, say):
        """Makes the site, signed, and publishes it."""
        config = self.config
        head = self.approved_head()
        QUEUE.make_site(config, True, say=say, passphrase=passphrase)
        if config.get("target"):
            QUEUE.write_json(os.path.join(config["uploads"], PUBLISHED_AT), {"head": head, "time": QUEUE.now()})


class DeskHandler(WEB.Handler):
    """The desk's routes."""

    @property
    def desk(self):
        return self.server.desk

    def log_message(self, format, *args):
        pass

    def form(self, action, button, inside="", kind=""):
        """A form of the desk with its request token."""
        return '<form method="post" action="%s"><input type="hidden" name="csrf" value="%s">%s<button type="submit" class="%s">%s</button></form>' % (
            e(action), self.desk.csrf, inside, kind, e(button))

    def send(self, title, body, status=200, links=LINKS):
        """A page of the desk, the last messages first."""
        messages = "".join('<div class="msg%s">%s</div>' % (" bad" if bad else "", e(text)) for bad, text in self.desk.flash)
        self.desk.flash = []
        self.reply(status, WEB.page(title, messages + body, links))

    def redirect(self, to, headers=()):
        """Sends the browser on to another page."""
        self.reply(303, "", headers=(("Location", to),) + tuple(headers))

    def logged_in(self):
        """Whether the request carries the desk's session cookie."""
        cookie = http.cookies.SimpleCookie()
        with contextlib.suppress(http.cookies.CookieError):
            cookie.load(self.headers.get("Cookie") or "")
        return "desk" in cookie and hmac.compare_digest(cookie["desk"].value.encode(), self.desk.session.encode())

    def login_page(self, status=200):
        """The login form."""
        self.send("Review desk", '<form method="post" action="/login"><label for="token">The token shown where the desk was started</label>'
                  '<input type="password" id="token" name="token" required><button type="submit">Open the desk</button></form>', status, ())

    def do_GET(self):
        path = urllib.parse.unquote(self.path.split("?")[0])
        if not self.logged_in():
            return self.login_page(200 if path == "/" else 403)
        try:
            if path == "/":
                return self.home()
            if path == "/mods":
                return self.mods()
            if path == "/keys":
                return self.keys()
            parts = path.strip("/").split("/")
            if len(parts) >= 2 and parts[0] == "u" and parts[1].isdigit():
                if len(parts) == 2:
                    return self.redirect("/u/%s/" % parts[1]) if not path.endswith("/") else self.upload_page(parts[1])
                if parts[2] == "files":
                    return self.file(parts[1], parts[2:])
            self.send("Not found", "<p>There is nothing here.</p>", 404)
        except (SystemExit, OSError, CATALOG.Refused) as why:
            self.send("Something went wrong", '<div class="msg bad">%s</div>' % e(why), 500)

    def do_POST(self):
        path = self.path.split("?")[0]
        body = self.body(64 * 1024)
        if body is None:
            return self.send("Not accepted", "", 400, ())
        fields, _ = WEB.form_fields(body, self.headers.get("Content-Type"))
        if path == "/login":
            if not hmac.compare_digest(fields.get("token", "").strip().encode(), self.desk.token.encode()):
                time.sleep(1)
                return self.login_page(403)
            return self.redirect("/", (("Set-Cookie", "desk=%s; HttpOnly; SameSite=Strict; Path=/" % self.desk.session),))
        if not self.logged_in() or not hmac.compare_digest(fields.get("csrf", "").encode(), self.desk.csrf.encode()):
            return self.login_page(403)
        desk = self.desk
        config = desk.config
        parts = path.strip("/").split("/")
        if path == "/pull":
            desk.act(lambda say: QUEUE.pull(config, say=say))
            return self.redirect("/")
        if path == "/publish":
            desk.act(lambda say: desk.publish(fields.get("passphrase", "").rstrip("\r\n"), say))
            return self.redirect("/")
        if len(parts) == 3 and parts[0] == "u" and parts[1].isdigit() and parts[2] in ("approve", "reject", "review"):
            number = parts[1]
            actions = {"approve": lambda say: QUEUE.approve(config, number, fields.get("override"), say=say, site=False),
                       "reject": lambda say: QUEUE.reject(config, number, fields.get("reason", ""), say=say),
                       "review": lambda say: QUEUE.review_again(config, [number], say=say)}
            done = desk.act(actions[parts[2]])
            return self.redirect("/" if done and parts[2] != "review" else "/u/%s/" % number)
        if path == "/mods/take-down":
            desk.act(lambda say: QUEUE.take_down(config, fields.get("mod", ""), fields.get("reason", ""), say=say, site=False))
            return self.redirect("/mods")
        if path == "/mods/revoke":
            versions = [k[2:] for k in fields if k.startswith("v:")]
            if not versions:
                desk.flash = [(True, "tick the versions to switch off")]
            else:
                desk.act(lambda say: QUEUE.revoke(config, fields.get("mod", ""), versions, fields.get("note"), say=say, site=False))
            return self.redirect("/mods")
        if path in ("/keys/add", "/keys/revoke"):
            queue = QUEUE.open_queue(config)
            name = fields.get("name", "")
            if queue.kind != "server":
                return self.redirect("/keys")
            if path == "/keys/revoke":
                desk.act(lambda say: (queue.keys("revoke", name), say("%s's key was taken back" % name)))
            else:
                desk.act(lambda say: say("The key for %s, shown only now; send it to them privately:\n%s" % (name, queue.keys("add", name)["key"])))
            return self.redirect("/keys")
        self.send("Not found", "<p>There is nothing here.</p>", 404)

    def home(self):
        """What waits, the pull button and publishing."""
        desk, config = self.desk, self.desk.config
        cards = []
        for number in QUEUE.upload_numbers(config):
            upload = QUEUE.Upload(config, number)
            if upload.status.get("state") not in QUEUE.WAITING:
                continue
            review, mod, info = upload.review or {}, upload.mod() or {}, upload.info
            verdict = review.get("verdict")
            previous = (review.get("changes") or {}).get("previous")
            cards.append('<div class="card"><h3><a href="/u/%d/">#%d %s %s</a></h3><div class="sub">%s · %s%s%s</div><div>%s <span class="badge">%s</span></div></div>' % (
                number, number, e(mod.get("name") or info.get("file")), e(mod.get("version")), e(info.get("modder") or mod.get("author") or "?"), e(QUEUE.size_text(info.get("size") or 0)),
                " · C#" if mod.get("csharp") else "", " · update of %s" % e(previous) if previous else "",
                '<span class="badge %s">%s</span>' % (e(verdict), e(verdict.upper())) if verdict else "", e(QUEUE.state_shown(config, upload))))
        trouble = '<div class="msg bad">%s</div>' % e(desk.trouble) if desk.trouble else ""
        publish = ('<h2>Publish</h2><p>%s</p>' % ("There are decisions not published yet." if desk.unpublished() else "Nothing changed since the last publish.") +
                   self.form("/publish", "Publish", '<label for="passphrase">The signing key\'s passphrase (used once, not kept)</label><input type="password" id="passphrase" name="passphrase" autocomplete="off">' if config.get("key") else "<p>No signing key is set: the catalog goes out unsigned.</p>")
                   + ("" if config.get("target") else '<p class="sub">No publish target is set: the site is only made on this computer.</p>'))
        self.send("%d waiting" % len(cards), trouble + "".join(cards) + ("" if cards else "<p>Nothing waits for a decision.</p>") + self.form("/pull", "Look for new uploads", kind="quiet") + publish)

    def upload_page(self, number):
        """An upload's review page with the deciding forms."""
        config = self.desk.config
        with self.desk.lock:
            upload = QUEUE.find_upload(config, number)
            status = upload.status
            state = status.get("state")
            forms = []
            if state == "reviewed" and not QUEUE.is_old(config, upload):
                refused = (upload.review or {}).get("verdict") == "refuse"
                forms.append(self.form("/u/%s/approve" % number, "Approve", '<label for="override">The checks refused it. Why approve it anyway?</label><input type="text" id="override" name="override" required>' if refused else "", "bad" if refused else ""))
            if state in QUEUE.DECIDABLE:
                forms.append(self.form("/u/%s/reject" % number, "Reject", '<label for="reason">Reason (the modder sees it)</label><textarea id="reason" name="reason" required></textarea>', "bad"))
                forms.append(self.form("/u/%s/review" % number, "Review again", kind="quiet"))
            actions = "".join(forms) or '<p>This upload is %s: nothing left to decide.</p>' % e(state)
            messages = "".join('<div class="status" style="white-space:pre-wrap">%s</div>' % e(text) for _, text in self.desk.flash)
            self.desk.flash = []
            path = QUEUE.build_page(config, upload, actions=WEB_FORMS_STYLE + actions, top='<p><a href="/">← Waiting</a> · <a href="#commands">Decide</a></p>' + messages)
            with open(path, "rb") as f:
                data = f.read()
        self.reply(200, data, headers=(("Content-Security-Policy", "default-src 'none'; style-src 'unsafe-inline'; img-src 'self' data:; media-src 'self'; form-action 'self'"),))

    def file(self, number, parts):
        """A file of the upload's unpacked mod, as data only: nothing in a mod runs in the desk."""
        root = os.path.realpath(os.path.join(self.desk.config["uploads"], str(int(number)), "page", "files"))
        path = os.path.realpath(os.path.join(root, *parts[1:]))
        if not path.startswith(root + os.sep) or not os.path.isfile(path):
            return self.send("Not found", "<p>There is nothing here.</p>", 404)
        with open(path, "rb") as f:
            data = f.read()
        self.reply(200, data, TYPES.get(os.path.splitext(path)[1].lower(), "text/plain; charset=utf-8"), (("Content-Security-Policy", "sandbox; default-src 'none'"),))

    def mods(self):
        """The approved mods, each with taking it down or switching versions off."""
        config = self.desk.config
        cards = []
        for _, mod in sorted(QUEUE.approved_mods(config).items()):
            current = (mod["current"] or {}).get("version")
            versions = ([current] if current else []) + mod["earlier"]
            live = [v for v in versions if v not in mod["revoked"]]
            hidden = '<input type="hidden" name="mod" value="%s">' % e(mod["id"])
            ticks = "".join('<label class="check"><input type="checkbox" name="v:%s"> %s%s</label>' % (e(v), e(v), " (current)" if v == current else "") for v in live)
            cards.append('<div class="card"><h3>%s %s</h3><div class="sub">%s · earlier: %s · switched off: %s</div>%s%s</div>' % (
                e(mod["id"]), e(current), e(mod["owner"]), e(", ".join(mod["earlier"]) or "none"), e(", ".join(mod["revoked"]) or "none"),
                "<details><summary>Take down (against the rules)</summary>%s</details>" % self.form("/mods/take-down", "Take down",
                    hidden + '<p class="sub">Leaves the server; players who have it keep it.</p><label>Reason (the modder sees it)</label><textarea name="reason" required></textarea>', "bad") if versions else "",
                "<details><summary>Switch off (malicious)</summary>%s</details>" % self.form("/mods/revoke", "Switch off",
                    hidden + '<p class="sub">Games turn these versions off for players.</p>' + ticks + "<label>Note players are shown</label><input type=\"text\" name=\"note\" maxlength=\"300\">", "bad") if live else ""))
        gone = "".join('<div class="card"><h3>%s</h3><div class="sub">taken down: %s</div></div>' % (e(g["id"]), e(g.get("reason"))) for g in QUEUE.taken_down(config["approved"]))
        self.send("Mods", ("".join(cards) or "<p>No approved mods yet.</p>") + gone)

    def keys(self):
        """The invite keys: who has one, making one and taking one back."""
        queue = QUEUE.open_queue(self.desk.config)
        if queue.kind != "server":
            return self.send("Invite keys", "<p>No server is set, so there are no keys (init --server).</p>")
        with self.desk.lock:
            keys = queue.keys()
        cards = "".join('<div class="card"><h3>%s</h3><div class="sub">made %s%s</div>%s</div>' % (
            e(k["name"]), e(k["made"]), " · taken back %s" % e(k["revoked"]) if k.get("revoked") else "",
            "" if k.get("revoked") else "<details><summary>Take back</summary>%s</details>" % self.form("/keys/revoke", "Take back %s's key" % k["name"], '<input type="hidden" name="name" value="%s">' % e(k["name"]), "bad"))
            for k in keys)
        self.send("Invite keys", self.form("/keys/add", "Make a key", '<label for="name">The modder\'s name (their mods\' author)</label><input type="text" id="name" name="name" maxlength="80" required>') + cards)


WEB_FORMS_STYLE = "<style>%s</style>" % WEB.STYLE[WEB.STYLE.index("label {"):]


def make_servers(desk, addresses, port):
    """The desk's web servers, one an address, not yet serving."""
    servers = []
    for address in addresses:
        if not allowed_address(address):
            raise SystemExit("the desk doesn't serve on %s: only this computer, a private network or a tailnet" % address)
        server = http.server.ThreadingHTTPServer((address, port), DeskHandler)
        server.daemon_threads = True
        server.desk = desk
        servers.append(server)
    return servers


def run(config_path, addresses=None, port=8790, pull_every=300):
    """Serves the desk until stopped."""
    desk = Desk(config_path, pull_every)
    desk.config
    addresses = addresses or [a for a in ("127.0.0.1", tailnet_address()) if a]
    servers = make_servers(desk, addresses, port)
    for server in servers:
        print("DESK http://%s:%d" % server.server_address[:2])
        threading.Thread(target=server.serve_forever, daemon=True).start()
    print("TOKEN %s" % desk.token, flush=True)
    try:
        while True:
            desk.tick()
            time.sleep(10)
    except KeyboardInterrupt:
        pass
    finally:
        for server in servers:
            server.shutdown()
            server.server_close()
