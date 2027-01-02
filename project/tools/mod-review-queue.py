#!/usr/bin/env python3
"""A mod server's review queue, on the server owner's computer (docs/modding/mod-servers.md, "Running your own server's
review"): uploads are taken from the queue and each is reviewed in full by tools/mod-review.py in the background; the
owner lists them, reads each one's review page, then rejects it with a reason or approves it. Approving puts the zip in
the approved folder (a git repository: one commit per approval, with its review), makes the server's files with
tools/mod-catalog.py (signed when a signing key is set) and, with --publish, sends them to the server with rsync, the
catalog last. A mod against the server's rules is taken down (left out of the catalog, nothing revoked); a version found
harmful is revoked (the catalog lists it, and offers the last approved version before it).

Every version is reviewed in full, updates too: an update's review opens with what changed since the approved version,
and a review made before the approved mods or the rules changed is made again before it can be approved.

Commands (the settings come from init's file, --config FILE names another):
  init                         asks where everything goes (or takes the options) and writes the settings
  pull [--wait]                takes new uploads from the queue and reviews them in the background (--wait: here),
                               with older reviews made again when the approved mods or the rules changed
  review ID... [--wait]        reviews uploads again
  list [--all | --approved]    the uploads waiting for a decision (--all: every upload; --approved: the server's mods)
  show ID [--no-open]          writes the upload's review page and opens it in the browser
  reject ID --reason TEXT      refuses an upload, keeping the reason for the modder
  approve ID [--override WHY] [--publish]
                               approves a reviewed upload (a refused review needs --override, kept in the record)
  take-down MOD --reason TEXT [--publish]
                               takes a mod off the server for its content: nothing is revoked
  revoke MOD VERSION... [--note TEXT] [--publish]
                               revokes harmful versions (the reason is "malicious"; the note is shown to players)
  site [--publish]             makes the server's files again and, with --publish, publishes them

Without --publish (or without a publish target) nothing leaves this computer: the tool says what it would publish.

The queue: open_queue(config) returns what uploads are taken from and decisions are told to. Today that is a folder the
owner puts zips in (LocalQueue: mods modders sent by hand); a server's queue of pending uploads plugs in there as
another class with the same waiting(), fetch(), done() and tell(): with the "server" setting, that server's queue
(mod-upload-server.py) is taken too, and decisions show on the modder's status page.
  desk                         the review desk: a web page on this computer for all of the above (mod-review-desk.py)
"""
import argparse
import datetime
import html
import importlib.util
import json
import os
import shlex
import shutil
import subprocess
import sys
import tempfile
import urllib.parse

HERE = os.path.dirname(os.path.abspath(__file__))
FORMAT = 1
PROGRAM = "mod-review-queue.py"
CONFIG_NAME = "config.json"
KEY_NAME = "catalog-key.pem"
WAITING = ("queued", "reviewing", "reviewed", "failed")
DECIDABLE = ("queued", "reviewing", "reviewed", "failed")
PARTIAL = (".part", ".crdownload", ".tmp", ".writing", ".download")
TAKEN_DOWN = "taken-down.json"
PUBLISHED = "published.json"
TEXT_SHOWN = 200 * 1024
SETTINGS = ("queue", "uploads", "approved", "site", "key", "target", "ssh", "game", "rules", "index", "clamavDb", "server")
FOLDERS = ("queue", "uploads", "approved", "site")
BACKGROUND = []


def load_tool(name, file):
    """One of the tools/ scripts beside this one as a module."""
    spec = importlib.util.spec_from_file_location(name, os.path.join(HERE, file))
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


REVIEW = load_tool("mod_review", "mod-review.py")
CATALOG = REVIEW.CATALOG


def now():
    """The time as the records write it (UTC, to the second)."""
    return datetime.datetime.now(datetime.timezone.utc).strftime("%Y-%m-%dT%H:%M:%SZ")


def read_json(path, default=None):
    """A JSON file's content, or default when it is missing or can't be read."""
    try:
        with open(path, encoding="utf-8-sig") as f:
            return json.load(f)
    except (OSError, ValueError):
        return default


def write_json(path, data):
    """Writes JSON under a temporary name, then puts it in place."""
    temporary = path + ".writing"
    with open(temporary, "w", encoding="utf-8") as f:
        json.dump(data, f, indent=2, ensure_ascii=False)
        f.write("\n")
    os.replace(temporary, path)


def write_text(path, text):
    """Writes text under a temporary name, then puts it in place."""
    temporary = path + ".writing"
    with open(temporary, "w", encoding="utf-8") as f:
        f.write(text)
    os.replace(temporary, path)


def size_text(size):
    """A size as people read it."""
    for unit, scale in (("GB", 1 << 30), ("MB", 1 << 20), ("KB", 1 << 10)):
        if size >= scale:
            return "%.1f %s" % (size / scale, unit)
    return "%d B" % size


def config_folder():
    """Where the settings and the signing key live by default: the user's config folder's lokr-mod-server/."""
    if os.name == "nt":
        base = os.environ.get("APPDATA") or os.path.expanduser("~")
    else:
        base = os.environ.get("XDG_CONFIG_HOME") or os.path.join(os.path.expanduser("~"), ".config")
    return os.path.join(base, "lokr-mod-server")


def default_config():
    """The settings file init writes and the commands read by default."""
    return os.path.join(config_folder(), CONFIG_NAME)


class Config(dict):
    """The review's settings as init wrote them: the queue, uploads, approved and site folders, the signing key, the
    publish target and its ssh command, the game, the rules, the index of the game's files and ClamAV's signatures."""

    path = None

    def rules_file(self):
        """The server's rules.json: the one set, else the approved folder's."""
        return self.get("rules") or os.path.join(self["approved"], "rules.json")


def load_config(path):
    """The settings from their file; stops when there are none (init makes them)."""
    data = read_json(path)
    if not isinstance(data, dict):
        raise SystemExit("no settings in %s: run %s init first" % (path, PROGRAM))
    missing = [key for key in FOLDERS if not data.get(key)]
    if missing:
        raise SystemExit("the settings in %s have no %s: run %s init again" % (path, ", ".join(missing), PROGRAM))
    config = Config(data)
    config.path = os.path.abspath(path)
    return config


class LocalQueue:
    """A folder of uploads the server's owner puts there (mods modders sent by hand): a zip, with NAME.json beside it
    saying who sent it ({"modder", "note"}), or a folder holding one zip and a meta.json, as a server's pending queue
    keeps an upload. Taking an upload moves its zip out of the folder."""

    kind = "folder"

    def __init__(self, folder):
        self.folder = folder

    def waiting(self):
        """The uploads waiting in the folder, oldest first: each one's name, zip, meta and the files left to take away."""
        found = []
        if not os.path.isdir(self.folder):
            return found
        for name in sorted(os.listdir(self.folder)):
            path = os.path.join(self.folder, name)
            if name.startswith(".") or name.lower().endswith(PARTIAL):
                continue
            if os.path.isfile(path) and name.lower().endswith(".zip"):
                side = path[:-4] + ".json"
                meta = read_json(side, {}) if os.path.isfile(side) else {}
                found.append({"name": name, "zip": path, "meta": meta if isinstance(meta, dict) else {}, "leftovers": [side] if os.path.isfile(side) else [],
                              "folder": None, "time": os.path.getmtime(path)})
            elif os.path.isdir(path):
                zips = [n for n in sorted(os.listdir(path)) if n.lower().endswith(".zip") and not n.startswith(".")]
                if len(zips) != 1:
                    continue
                side = os.path.join(path, "meta.json")
                meta = read_json(side, {}) if os.path.isfile(side) else {}
                zip_path = os.path.join(path, zips[0])
                found.append({"name": zips[0], "zip": zip_path, "meta": meta if isinstance(meta, dict) else {}, "leftovers": [side] if os.path.isfile(side) else [],
                              "folder": path, "time": os.path.getmtime(zip_path), "upload": name})
        return sorted(found, key=lambda u: (u["time"], u["name"]))

    def fetch(self, upload, target):
        """Moves an upload's zip to target."""
        shutil.move(upload["zip"], target)

    def done(self, upload):
        """Takes what is left of a taken upload out of the folder: its NAME.json or meta.json, and its folder when empty."""
        for path in upload["leftovers"]:
            if os.path.isfile(path):
                os.remove(path)
        if upload["folder"] and os.path.isdir(upload["folder"]) and not os.listdir(upload["folder"]):
            os.rmdir(upload["folder"])

    def tell(self, upload, state, reason=None):
        """What the modder is told of a decision: nothing is sent from a folder, so the line says to tell them."""
        who = upload.info.get("modder") or "the modder"
        return "the queue is a folder: tell %s yourself (%s%s)" % (who, state, ": " + reason if reason else "")


class ServerQueue(LocalQueue):
    """The queue of a server running mod-upload-server.py, taken with its collect commands (the "server" setting: the
    command they are added to, such as an ssh command), and the queue folder beside it for mods sent by hand."""

    kind = "server"

    def __init__(self, folder, command):
        super().__init__(folder)
        self.command = shlex.split(command, posix=os.name != "nt")

    def ask(self, words, text="", stdout=subprocess.PIPE):
        """Runs one collect command; what it printed (stops with its message when it fails)."""
        try:
            run = subprocess.run(self.command + list(words), input=text.encode("utf-8"), stdout=stdout, stderr=subprocess.PIPE, timeout=600)
        except (OSError, subprocess.TimeoutExpired) as error:
            raise SystemExit("the server couldn't be reached: %s" % error)
        if run.returncode != 0:
            raise SystemExit("the server refused %s: %s" % (words[0], run.stderr.decode("utf-8", "replace").strip()[:500]))
        return run.stdout

    def waiting(self):
        """The folder's uploads, then the server's."""
        found = [dict(item, source="folder") for item in super().waiting()]
        try:
            listed = json.loads(self.ask(["list"]).decode("utf-8"))
        except ValueError:
            raise SystemExit("the server's list can't be read")
        return found + [dict(item, source="server", meta=item.get("meta") or {}) for item in listed]

    def fetch(self, upload, target):
        """Copies an upload's zip from the server to target, checked against its checksum."""
        if upload["source"] == "folder":
            return super().fetch(upload, target)
        with open(target + ".part", "wb") as f:
            self.ask(["get", upload["upload"]], stdout=f)
        if CATALOG.sha256(target + ".part") != upload["sha256"]:
            os.remove(target + ".part")
            raise SystemExit("upload %s arrived damaged: pull again" % upload["upload"])
        os.replace(target + ".part", target)

    def done(self, upload):
        """Has the server delete the zip it no longer needs to keep."""
        if upload["source"] == "folder":
            return super().done(upload)
        self.ask(["done", upload["upload"]])

    def tell(self, upload, state, reason=None):
        """Records the decision on the server, where its modder sees it; kept and sent at the next pull when that fails."""
        queue_id = upload.info.get("queueId")
        if upload.info.get("from") != "server" or not queue_id:
            return super().tell(upload, state, reason)
        try:
            self.ask(["status", queue_id, state.replace(" ", "-")], reason or "")
        except SystemExit as error:
            upload.set_status(untold=[state, reason])
            return "%s (sent again at the next pull)" % error
        upload.set_status(untold=None)
        return "the modder's status page says %s" % state

    def keys(self, verb="list", name=""):
        """The invite keys: list them, add one (returns the key, shown once) or take one back."""
        out = self.ask(["keys-" + verb], name)
        return json.loads(out.decode("utf-8")) if out.strip() else None


def open_queue(config):
    """The queue uploads are taken from and decisions told to: the queue folder. A server's queue of pending uploads
    is taken too when the server setting names its collect command."""
    return ServerQueue(config["queue"], config["server"]) if config.get("server") else LocalQueue(config["queue"])


class Upload:
    """One upload in the uploads folder: <number>/ with upload.zip, upload.json (who sent it, when, its note),
    status.json (its state and history), review.json and review.txt (tools/mod-review.py's report) and page/."""

    def __init__(self, config, number):
        self.config = config
        self.number = number
        self.folder = os.path.join(config["uploads"], str(number))
        self.zip = os.path.join(self.folder, "upload.zip")

    @property
    def info(self):
        return read_json(os.path.join(self.folder, "upload.json"), {})

    @property
    def status(self):
        return read_json(os.path.join(self.folder, "status.json"), {"state": "queued", "history": []})

    @property
    def review(self):
        return read_json(os.path.join(self.folder, "review.json"))

    def set_status(self, state=None, reason=None, **fields):
        """Changes the upload's state (kept with the time and reason in its history) and other fields of its status."""
        status = self.status
        if state is not None:
            status["state"] = state
            status["time"] = now()
            status["reason"] = reason
            status.setdefault("history", []).append({"state": state, "time": status["time"], **({"reason": reason} if reason else {})})
        status.update(fields)
        write_json(os.path.join(self.folder, "status.json"), status)
        return status

    def mod(self):
        """The mod's id, name, author, version and C# from its review, else from its zip (None when it can't be read)."""
        review = self.review
        if review and review.get("mod"):
            return review["mod"]
        try:
            entry, _ = CATALOG.read_zip(self.zip)
            return entry
        except (CATALOG.Refused, OSError):
            return None


def upload_numbers(config):
    """The numbers of the uploads in the uploads folder, in order."""
    folder = config["uploads"]
    if not os.path.isdir(folder):
        return []
    return sorted(int(n) for n in os.listdir(folder) if n.isdigit() and os.path.isdir(os.path.join(folder, n)))


def find_upload(config, given):
    """The upload a command names (3 or #3); stops when there is none."""
    text = str(given).strip().lstrip("#")
    if not text.isdigit() or not os.path.isdir(os.path.join(config["uploads"], str(int(text)))):
        raise SystemExit("no upload %s (list shows them)" % given)
    return Upload(config, int(text))


def git(folder, *args, check=True):
    """Runs git in a folder; its output (stops when it fails and check is set)."""
    try:
        run = subprocess.run(["git", "-C", folder] + list(args), stdout=subprocess.PIPE, stderr=subprocess.PIPE)
    except FileNotFoundError:
        raise SystemExit("git isn't installed: the approved folder is a git repository")
    if check and run.returncode != 0:
        raise SystemExit("git %s in %s failed: %s" % (args[0], folder, run.stderr.decode("utf-8", "replace").strip()[:500]))
    return run.stdout.decode("utf-8", "replace").strip() if run.returncode == 0 else None


def is_repository(folder):
    """Whether a folder is a git repository's top."""
    return os.path.exists(os.path.join(folder, ".git"))


def approved_state(config):
    """What a review was made against: the approved folder's last commit and the rules' checksum; a review made before
    either changed is old and is made again."""
    approved = config["approved"]
    head = (git(approved, "rev-parse", "-q", "--verify", "HEAD", check=False) if is_repository(approved) else None) or "no commits"
    rules = config.rules_file()
    return "%s %s" % (head, CATALOG.sha256(rules) if os.path.isfile(rules) else "no rules")


def zips_of(folder, mod_id):
    """The zips in a folder holding a mod (its id, case aside): each one's name, path and catalog entry."""
    found = []
    if not os.path.isdir(folder):
        return found
    for name in sorted(n for n in os.listdir(folder) if n.lower().endswith(".zip")):
        path = os.path.join(folder, name)
        try:
            entry, _ = CATALOG.read_zip(path)
        except CATALOG.Refused:
            continue
        if entry["id"].lower() == mod_id.lower():
            found.append((name, path, entry))
    return found


def approved_mods(config):
    """The approved folder's mods by id: the current zip, the earlier ones, the revoked versions and the owner."""
    approved = config["approved"]
    mods = {}
    for folder, kind in ((approved, "current"), (os.path.join(approved, CATALOG.EARLIER), "earlier")):
        if not os.path.isdir(folder):
            continue
        for name in sorted(n for n in os.listdir(folder) if n.lower().endswith(".zip")):
            try:
                entry, _ = CATALOG.read_zip(os.path.join(folder, name))
            except CATALOG.Refused:
                continue
            mod = mods.setdefault(entry["id"].lower(), {"id": entry["id"], "current": None, "earlier": [], "revoked": [], "owner": None})
            if kind == "current":
                mod["current"] = entry
                mod["id"] = entry["id"]
            else:
                mod["earlier"].append(entry["version"])
    try:
        revoked = CATALOG.read_revoked(approved)
    except CATALOG.Refused:
        revoked = []
    for item in revoked:
        mod = mods.setdefault(item["id"].lower(), {"id": item["id"], "current": None, "earlier": [], "revoked": [], "owner": None})
        mod["revoked"] = item["versions"]
    for mod in mods.values():
        record = read_json(os.path.join(approved, "contents", mod["id"] + ".json"), {})
        mod["owner"] = record.get("owner") or (mod["current"] or {}).get("author")
        mod["earlier"].sort(key=CATALOG.version_key, reverse=True)
    return mods


def taken_down(approved):
    """The approved folder's record of mods taken down for their content: [{"id", "owner", "versions", "reason", "time"}]."""
    found = read_json(os.path.join(approved, TAKEN_DOWN), [])
    return [item for item in found if isinstance(item, dict) and isinstance(item.get("id"), str)] if isinstance(found, list) else []


def server_history(config, report):
    """Adds to the clashes check what the approved folder's records say of the mod id: taken down before (only its
    owner may send it again, since players who kept it would take another's as its update) or versions revoked."""
    mod_id = report.mod.get("id")
    if not mod_id:
        return
    sender = report.modder or report.mod.get("author")
    for gone in taken_down(config["approved"]):
        if gone["id"].lower() != mod_id.lower():
            continue
        if REVIEW.same_name(gone.get("owner"), sender):
            report.add("i", "flag", "%s's mod %s was taken down from this server (%s): read why before approving it again" % (gone.get("owner"), gone["id"], gone.get("reason") or "no reason kept"))
        else:
            report.add("i", "refuse", "the id %s was %s's mod, taken down from this server: only they may send it again (players who kept it would take this as its update)" % (gone["id"], gone.get("owner")))
    try:
        revoked = CATALOG.read_revoked(config["approved"])
    except CATALOG.Refused:
        revoked = []
    for item in revoked:
        if item["id"].lower() == mod_id.lower():
            report.add("i", "flag", "this server revoked %s %s as malicious%s: read its C# with care" % (item["id"], ", ".join(item["versions"]), " (%s)" % item["note"] if item.get("note") else ""))


def review_upload(config, upload):
    """Reviews an upload with tools/mod-review.py (every check, against the approved mods, the mod's approved version,
    the rules, the game, the index and ClamAV's signatures when set), adds the server's own records and keeps the report
    as review.json and review.txt; returns the report and what it was made against."""
    against = approved_state(config)
    previous = None
    try:
        entry, _ = CATALOG.read_zip(upload.zip)
        same = zips_of(config["approved"], entry["id"])
        previous = same[0][1] if same else None
    except (CATALOG.Refused, OSError):
        pass
    info = upload.info
    report = REVIEW.review(upload.zip, approved=config["approved"], previous=previous, rules=config.get("rules"), modder=info.get("modder"),
                           game=config.get("game"), index=config.get("index"), clamav_db=config.get("clamavDb"))
    report.zip["file"] = info.get("file") or report.zip["file"]
    server_history(config, report)
    write_text(os.path.join(upload.folder, "review.txt"), report.as_text())
    write_json(os.path.join(upload.folder, "review.json"), report.as_json())
    return report, against


def pid_alive(pid):
    """Whether a process is running."""
    if not pid:
        return False
    try:
        os.kill(pid, 0)
    except ProcessLookupError:
        return False
    except (PermissionError, OSError):
        return True
    return True


def next_queued(config):
    """The first upload waiting for its review (one left "reviewing" by a review that stopped counts too), or None."""
    for number in upload_numbers(config):
        upload = Upload(config, number)
        status = upload.status
        if status.get("state") == "queued" or (status.get("state") == "reviewing" and not pid_alive(status.get("worker"))):
            return upload
    return None


def lock(file):
    """Holds the reviews' lock (one review at a time); waits while another holds it."""
    try:
        import fcntl
    except ImportError:
        return
    fcntl.flock(file, fcntl.LOCK_EX)


def work(config, background=False, say=print):
    """Reviews the queued uploads one at a time, until none is left."""
    if background and hasattr(os, "nice"):
        os.nice(10)
    os.makedirs(config["uploads"], exist_ok=True)
    with open(os.path.join(config["uploads"], ".reviews.lock"), "a") as held:
        lock(held)
        while True:
            upload = next_queued(config)
            if upload is None:
                return
            upload.set_status("reviewing", worker=os.getpid())
            say("reviewing upload %d (%s)" % (upload.number, upload.info.get("file")))
            try:
                report, against = review_upload(config, upload)
            except (Exception, SystemExit) as error:
                upload.set_status("failed", reason=str(error) or type(error).__name__, worker=None)
                say("upload %d: the review failed: %s" % (upload.number, error))
                continue
            counts = report.counts()
            fields = {"against": against, "verdict": report.verdict(), "worker": None}
            if upload.status.get("state") == "reviewing":
                upload.set_status("reviewed", **fields)
            else:
                upload.set_status(**fields)
            say("upload %d: %s (%d refused, %d flagged, %d not run, %d passed)" % (upload.number, report.verdict().upper(), counts["refuse"], counts["flag"], counts["skip"], counts["pass"]))


def start_reviews(config, wait=False, say=print):
    """Reviews the queued uploads: here with wait (or on Windows), else in the background (one at a time, at a lower
    priority, its lines in the uploads folder's reviews.log)."""
    if wait or os.name == "nt":
        work(config, say=say)
        return
    log = open(os.path.join(config["uploads"], "reviews.log"), "a")
    BACKGROUND[:] = [p for p in BACKGROUND if p.poll() is None]
    BACKGROUND.append(subprocess.Popen([sys.executable, os.path.abspath(__file__), "--config", config.path, "work"], stdin=subprocess.DEVNULL, stdout=log, stderr=subprocess.STDOUT,
                                       cwd=config["uploads"], start_new_session=True))
    log.close()
    say("reviewing in the background (minutes a mod with the game's checks); list shows when each is done")


def is_old(config, upload, state=None):
    """Whether an upload's review was made before the approved mods or the rules changed."""
    status = upload.status
    return status.get("state") == "reviewed" and status.get("against") != (state or approved_state(config))


def pull(config, wait=False, modder=None, say=print):
    """Takes every new upload from the queue into the uploads folder and reviews each (older reviews too, when the
    approved mods or the rules changed since); the numbers taken and made again."""
    queue = open_queue(config)
    os.makedirs(config["uploads"], exist_ok=True)
    taken = []
    known = {}
    for number in upload_numbers(config):
        known.setdefault(Upload(config, number).info.get("sha256"), number)
    for number in upload_numbers(config):
        upload = Upload(config, number)
        untold = upload.status.get("untold")
        if untold:
            say(queue.tell(upload, *untold))
    for item in queue.waiting():
        numbers = upload_numbers(config)
        number = (numbers[-1] + 1) if numbers else 1
        upload = Upload(config, number)
        os.makedirs(upload.folder)
        try:
            queue.fetch(item, upload.zip)
        except BaseException:
            shutil.rmtree(upload.folder)
            raise
        meta = item["meta"]
        sha = CATALOG.sha256(upload.zip)
        info = {"format": FORMAT, "upload": number, "file": item["name"], "modder": meta.get("modder") or modder, "note": str(meta.get("note") or ""),
                "sent": meta.get("time"), "received": now(), "from": item.get("source", queue.kind), "queueId": item.get("upload"), "size": os.path.getsize(upload.zip), "sha256": sha}
        write_json(os.path.join(upload.folder, "upload.json"), info)
        upload.set_status("queued")
        queue.done(item)
        taken.append(number)
        same = known.get(sha)
        say("upload %d: %s%s%s" % (number, item["name"], " from %s" % info["modder"] if info["modder"] else "", " (the same zip as upload %d)" % same if same else ""))
        known.setdefault(sha, number)
    state = approved_state(config)
    again = []
    for number in upload_numbers(config):
        upload = Upload(config, number)
        if is_old(config, upload, state):
            upload.set_status("queued", reason="the approved mods or the rules changed since its review")
            again.append(number)
    if again:
        say("reviewed again (the approved mods or the rules changed since): %s" % ", ".join(str(n) for n in again))
    if not taken and not again:
        say("nothing new in the queue (%s)" % config["queue"])
        return taken, again
    start_reviews(config, wait, say)
    return taken, again


def review_again(config, given, wait=False, say=print):
    """Puts uploads back in the queue for their review and reviews them."""
    uploads = [find_upload(config, g) for g in given]
    for upload in uploads:
        state = upload.status.get("state")
        if state not in DECIDABLE:
            raise SystemExit("upload %d is %s: only an upload waiting for a decision is reviewed again" % (upload.number, state))
        if state == "reviewing" and pid_alive(upload.status.get("worker")):
            raise SystemExit("upload %d is being reviewed now" % upload.number)
        upload.set_status("queued", reason="reviewed again")
    start_reviews(config, wait, say)


def state_shown(config, upload, state=None):
    """An upload's state as the list shows it."""
    status = upload.status
    shown = status.get("state", "?")
    if shown == "reviewed" and is_old(config, upload, state):
        return "reviewed (old: pull)"
    if shown == "reviewing" and not pid_alive(status.get("worker")):
        return "review stopped (review it again)"
    return shown


def list_uploads(config, everything=False, say=print):
    """The uploads waiting for a decision (every upload with everything): number, state, who sent it, mod, version,
    size, C#, the review's refused, flagged, not run and passed lines, and whether it is new or an update."""
    state = approved_state(config)
    rows = [("#", "STATE", "SENT BY", "MOD", "VERSION", "SIZE", "C#", "REFUSED", "FLAGGED", "NOT RUN", "PASSED", "NEW OR UPDATE")]
    for number in upload_numbers(config):
        upload = Upload(config, number)
        status = upload.status
        if not everything and status.get("state") not in WAITING:
            continue
        review = upload.review
        mod = upload.mod() or {}
        counts = (review or {}).get("counts") or {}
        info = upload.info
        change = ""
        if review:
            previous = (review.get("changes") or {}).get("previous")
            change = "update of %s" % previous if previous else "new" if mod.get("id") else ""
        rows.append((str(number), state_shown(config, upload, state), info.get("modder") or mod.get("author") or "?", mod.get("id") or info.get("file", "?"), mod.get("version") or "?",
                     size_text(info.get("size") or 0), "C#" if mod.get("csharp") else "-", *(str(counts[k]) if k in counts else "" for k in ("refuse", "flag", "skip", "pass")), change))
    if len(rows) == 1:
        say("no uploads%s (pull takes new ones from %s)" % ("" if everything else " waiting for a decision", config["queue"]))
        return rows[1:]
    widths = [max(len(r[i]) for r in rows) for i in range(len(rows[0]))]
    for row in rows:
        say("  ".join(cell.ljust(widths[i]) for i, cell in enumerate(row)).rstrip())
    return rows[1:]


def list_approved(config, say=print):
    """The server's approved mods: id, current version, earlier versions, revoked versions, owner."""
    mods = approved_mods(config)
    rows = [("MOD", "VERSION", "OWNER", "EARLIER", "REVOKED")]
    for key in sorted(mods):
        mod = mods[key]
        rows.append((mod["id"], (mod["current"] or {}).get("version", "-"), mod["owner"] or "?", ", ".join(mod["earlier"]) or "-", ", ".join(mod["revoked"]) or "-"))
    for gone in taken_down(config["approved"]):
        rows.append((gone["id"], "taken down", gone.get("owner") or "?", ", ".join(gone.get("versions") or []) or "-", "-"))
    if len(rows) == 1:
        say("no approved mods in %s" % config["approved"])
        return rows[1:]
    widths = [max(len(r[i]) for r in rows) for i in range(len(rows[0]))]
    for row in rows:
        say("  ".join(cell.ljust(widths[i]) for i, cell in enumerate(row)).rstrip())
    return rows[1:]


def reject(config, given, reason, say=print):
    """Refuses an upload with a reason, kept in its status for the modder; its zip stays out of the approved folder."""
    if not reason or not reason.strip():
        raise SystemExit("reject needs --reason: the modder is told why")
    upload = find_upload(config, given)
    state = upload.status.get("state")
    if state not in DECIDABLE:
        raise SystemExit("upload %d is %s already" % (upload.number, state))
    upload.set_status("rejected", reason=" ".join(reason.split()))
    say("REJECTED upload %d (%s): %s" % (upload.number, upload.info.get("file"), reason))
    told = open_queue(config).tell(upload, "rejected", reason)
    if told:
        say(told)


def mirror(approved, into, put=(), move=(), remove=(), revoked=None):
    """A copy of the approved folder as it would be after a change (links to its zips), for checking the catalog can
    still be made: put (name, path) adds files, move (from, to) moves them (names from the folder), remove leaves them
    out, revoked replaces revoked.json's list."""
    gone = set(os.path.normpath(p) for p in remove) | set(os.path.normpath(a) for a, _ in move)
    places = []
    for folder in (approved, os.path.join(approved, CATALOG.EARLIER)):
        if os.path.isdir(folder):
            for name in os.listdir(folder):
                path = os.path.join(folder, name)
                relative = os.path.relpath(path, approved)
                if os.path.isfile(path) and os.path.normpath(relative) not in gone:
                    places.append((relative, path))
    places += [(b, os.path.join(approved, a)) for a, b in move] + list(put)
    for relative, path in places:
        target = os.path.join(into, relative)
        os.makedirs(os.path.dirname(target), exist_ok=True)
        try:
            os.symlink(os.path.abspath(path), target)
        except (OSError, NotImplementedError):
            shutil.copyfile(path, target)
    if revoked is not None:
        target = os.path.join(into, CATALOG.REVOKED_FILE)
        if os.path.lexists(target):
            os.remove(target)
        write_json(target, revoked)


def check_catalog(approved, put=(), move=(), remove=(), revoked=None):
    """Whether the catalog can still be made after a change (tools/mod-catalog.py on a copy, unsigned, nothing
    written); stops with what it refused."""
    said = []
    with tempfile.TemporaryDirectory(prefix="mod-review-queue-") as temp:
        copy = os.path.join(temp, "approved")
        os.makedirs(copy)
        mirror(approved, copy, put, move, remove, revoked)
        catalog, refused = CATALOG.make(copy, os.path.join(temp, "site"), say=said.append)
    if catalog is None or refused:
        raise SystemExit("the catalog couldn't be made after this, so nothing changed:\n  " + "\n  ".join(l for l in said if l.startswith(("REFUSED", "NOTHING"))))
    return catalog


def commit(approved, message, paths):
    """Commits these paths of the approved folder (added, changed or removed) with the repository's own identity."""
    git(approved, "add", "-A", "--", *paths)
    if not git(approved, "status", "--porcelain", "--", *paths):
        return None
    git(approved, "commit", "-q", "-m", message, "--", *paths)
    return git(approved, "rev-parse", "--short", "HEAD")


def need_repository(config):
    """Stops unless the approved folder is a git repository (init makes it one)."""
    if not is_repository(config["approved"]):
        raise SystemExit("the approved folder %s isn't a git repository: run %s init" % (config["approved"], PROGRAM))


def approve(config, given, override=None, publish=False, say=print, site=True):
    """Approves a reviewed upload: its zip goes into the approved folder as <id>-<version>.zip (the approved version
    before it into earlier/), its ids into contents/<id>.json, its review and the approval into reviews/, in one commit;
    then (with site) the site is made (signed with the key set) and, with publish, published. A refused review needs an override
    (why), kept in the record; a review older than the approved mods or the rules is made again first."""
    need_repository(config)
    approved = config["approved"]
    upload = find_upload(config, given)
    status = upload.status
    if status.get("state") != "reviewed":
        raise SystemExit("upload %d is %s: only a reviewed upload is approved%s" % (upload.number, state_shown(config, upload), " (wait for its review)" if status.get("state") in ("queued", "reviewing") else ""))
    if is_old(config, upload):
        raise SystemExit("upload %d was reviewed before the approved mods or the rules changed: review it again (%s review %d), read it (show %d), then approve it" % (upload.number, PROGRAM, upload.number, upload.number))
    review = upload.review or {}
    if review.get("verdict") == "refuse":
        refused = [l for c in review.get("checks", []) for l in c["lines"] if l["level"] == "refuse"]
        if not override or not override.strip():
            raise SystemExit("upload %d's review refused it:\n  %s\napprove it anyway only with --override \"why\" (kept in the record)" % (upload.number, "\n  ".join(
                ("%s: " % l["file"] if l.get("file") else "") + l["text"] for l in refused)))
    elif override:
        say("--override isn't needed: its review refused nothing (not kept)")
    try:
        entry, _ = CATALOG.read_zip(upload.zip)
    except CATALOG.Refused as reason:
        raise SystemExit("the game refuses this zip (%s), so no override can approve it" % reason)
    mod_id, version = entry["id"], entry["version"]
    name = CATALOG.file_name(mod_id, version)
    current = zips_of(approved, mod_id)
    for _, _, old in current:
        if CATALOG.version_key(version) <= CATALOG.version_key(old["version"]):
            raise SystemExit("%s %s isn't newer than the approved %s: the catalog can't serve it" % (mod_id, version, old["version"]))
    earlier = os.path.join(approved, CATALOG.EARLIER)
    moves = []
    for old_name, _, old in current:
        if os.path.exists(os.path.join(earlier, old_name)):
            raise SystemExit("%s/%s is there already: move it away before approving" % (CATALOG.EARLIER, old_name))
        moves.append((old_name, os.path.join(CATALOG.EARLIER, old_name)))
    if os.path.exists(os.path.join(approved, name)) and name not in [m[0] for m in moves]:
        raise SystemExit("%s is in the approved folder already" % name)
    check_catalog(approved, put=[(name, upload.zip)], move=moves)
    record = read_json(os.path.join(approved, "contents", mod_id + ".json"), {})
    info = upload.info
    owner = record.get("owner") if record.get("id", "").lower() == mod_id.lower() and record.get("owner") else (info.get("modder") or entry["author"])
    os.makedirs(earlier, exist_ok=True)
    for old_name, moved in moves:
        os.replace(os.path.join(approved, old_name), os.path.join(approved, moved))
    shutil.copyfile(upload.zip, os.path.join(approved, name) + ".writing")
    os.replace(os.path.join(approved, name) + ".writing", os.path.join(approved, name))
    os.makedirs(os.path.join(approved, "contents"), exist_ok=True)
    contents = os.path.join("contents", mod_id + ".json")
    write_json(os.path.join(approved, contents), {"id": mod_id, "version": version, "owner": owner, "sha256": CATALOG.sha256(upload.zip), "contents": review.get("contents") or []})
    os.makedirs(os.path.join(approved, "reviews"), exist_ok=True)
    stem = os.path.join("reviews", name[:-4])
    shutil.copyfile(os.path.join(upload.folder, "review.txt"), os.path.join(approved, stem + ".review.txt"))
    shutil.copyfile(os.path.join(upload.folder, "review.json"), os.path.join(approved, stem + ".review.json"))
    counts = review.get("counts") or {}
    approval = {"id": mod_id, "version": version, "upload": upload.number, "file": info.get("file"), "modder": info.get("modder"), "owner": owner, "note": info.get("note"),
                "received": info.get("received"), "approved": now(), "sha256": CATALOG.sha256(upload.zip), "verdict": review.get("verdict"), "counts": counts,
                "override": " ".join(override.split()) if override and review.get("verdict") == "refuse" else None}
    write_json(os.path.join(approved, stem + ".approval.json"), approval)
    lines = ["Approve %s %s (upload %d%s)" % (mod_id, version, upload.number, ", sent by %s" % info["modder"] if info.get("modder") else ""), "",
             "Review: %s (%d refused, %d flagged, %d not run, %d notes, %d passed)" % ((review.get("verdict") or "?").upper(), counts.get("refuse", 0), counts.get("flag", 0),
                                                                                  counts.get("skip", 0), counts.get("note", 0), counts.get("pass", 0))]
    if moves:
        lines.append("Earlier: %s moved to %s/" % (", ".join(m[0] for m in moves), CATALOG.EARLIER))
    if approval["override"]:
        lines.append("Override: %s" % approval["override"])
    if info.get("note"):
        lines.append("The modder's note: %s" % " ".join(info["note"].split()))
    paths = [name, contents, stem + ".review.txt", stem + ".review.json", stem + ".approval.json"] + [p for m in moves for p in m]
    done = commit(approved, "\n".join(lines) + "\n", paths)
    upload.set_status("approved", reason=approval["override"], commit=done)
    say("APPROVED upload %d: %s %s (commit %s in %s)%s" % (upload.number, mod_id, version, done, approved, "; override kept: %s" % approval["override"] if approval["override"] else ""))
    told = open_queue(config).tell(upload, "approved")
    if told:
        say(told)
    waiting =[n for n in upload_numbers(config) if Upload(config, n).status.get("state") == "reviewed"]
    if waiting:
        say("reviewed before this approval, so reviewed again at the next pull: %s" % ", ".join(str(n) for n in waiting))
    return make_site(config, publish, say) if site else None


def take_down(config, mod_id, reason, publish=False, say=print, site=True):
    """Takes a mod off the server for its content (against the server's rules): its zips leave the approved folder
    (earlier ones too) and the catalog, nothing is revoked, so players who have it keep it; the id stays its owner's
    (taken-down.json), in one commit; then the site is made and, with publish, published."""
    need_repository(config)
    if not reason or not reason.strip():
        raise SystemExit("take-down needs --reason (kept in the record and told to the modder)")
    approved = config["approved"]
    found = [(n, p, e) for n, p, e in zips_of(approved, mod_id)] + [(os.path.join(CATALOG.EARLIER, n), p, e) for n, p, e in zips_of(os.path.join(approved, CATALOG.EARLIER), mod_id)]
    if not found:
        raise SystemExit("no approved mod %s (list --approved shows them)" % mod_id)
    real_id = found[0][2]["id"]
    record = read_json(os.path.join(approved, "contents", real_id + ".json"), {})
    owner = record.get("owner") or found[0][2]["author"]
    check_catalog(approved, remove=[n for n, _, _ in found])
    reason = " ".join(reason.split())
    versions = sorted((e["version"] for _, _, e in found), key=CATALOG.version_key, reverse=True)
    for relative, path, _ in found:
        os.remove(path)
    contents = os.path.join("contents", real_id + ".json")
    if os.path.isfile(os.path.join(approved, contents)):
        os.remove(os.path.join(approved, contents))
    gone = [g for g in taken_down(approved) if g["id"].lower() != real_id.lower()]
    gone.append({"id": real_id, "owner": owner, "versions": versions, "reason": reason, "time": now()})
    write_json(os.path.join(approved, TAKEN_DOWN), gone)
    done = commit(approved, "Take down %s (%s): %s\n\nNothing revoked: players who have it keep it.\n" % (real_id, ", ".join(versions), reason), [n for n, _, _ in found] + [contents, TAKEN_DOWN])
    say("TAKEN DOWN %s (%s): %s (commit %s); nothing revoked" % (real_id, ", ".join(versions), reason, done))
    queue = open_queue(config)
    for number in upload_numbers(config):
        upload = Upload(config, number)
        mod = upload.mod() or {}
        if upload.status.get("state") == "approved" and (mod.get("id") or "").lower() == real_id.lower():
            upload.set_status("taken down", reason=reason)
            told = queue.tell(upload, "taken down", reason)
            if told:
                say(told)
    return make_site(config, publish, say) if site else None


def revoke(config, mod_id, versions, note=None, reason="malicious", publish=False, say=print, site=True):
    """Revokes harmful versions of an approved mod: approved/revoked.json lists them (the catalog then lists them, never
    serves them, and offers the last approved version before them), in one commit; then the site is made and, with
    publish, published."""
    need_repository(config)
    if reason not in CATALOG.REASONS:
        raise SystemExit("a revocation's reason is %s; a mod taken off for its content is taken down (take-down)" % " or ".join(CATALOG.REASONS))
    approved = config["approved"]
    note = " ".join((note or "").split())
    if len(note) > CATALOG.MAX_NOTE:
        raise SystemExit("the note has %d characters; players are shown up to %d" % (len(note), CATALOG.MAX_NOTE))
    known = {}
    for folder in (approved, os.path.join(approved, CATALOG.EARLIER)):
        for _, _, entry in zips_of(folder, mod_id):
            known[CATALOG.version_key(entry["version"])] = entry
    for record in sorted(os.listdir(os.path.join(approved, "reviews"))) if os.path.isdir(os.path.join(approved, "reviews")) else []:
        if record.endswith(".approval.json"):
            data = read_json(os.path.join(approved, "reviews", record), {})
            if (data.get("id") or "").lower() == mod_id.lower():
                known.setdefault(CATALOG.version_key(data.get("version") or ""), {"id": data["id"], "version": data.get("version")})
    if not known:
        raise SystemExit("no approved mod %s (list --approved shows them)" % mod_id)
    real_id = next(iter(known.values()))["id"]
    for version in versions:
        if CATALOG.parse_version(version) is None or CATALOG.version_key(version) not in known:
            raise SystemExit("%s %s isn't a version this server approved (%s)" % (real_id, version, ", ".join(sorted((e["version"] for e in known.values()), key=CATALOG.version_key))))
    try:
        listed = CATALOG.read_revoked(approved)
    except CATALOG.Refused as why:
        raise SystemExit(str(why))
    item = next((r for r in listed if r["id"].lower() == real_id.lower()), None)
    if item is None:
        item = {"id": real_id, "versions": [], "reason": reason}
        listed.append(item)
    added = [v for v in versions if CATALOG.version_key(v) not in [CATALOG.version_key(o) for o in item["versions"]]]
    if not added:
        raise SystemExit("%s %s is revoked already" % (real_id, ", ".join(versions)))
    item["versions"] = item["versions"] + [v.strip() for v in added]
    item["reason"] = reason
    if note:
        item["note"] = note
    check_catalog(approved, revoked=listed)
    write_json(os.path.join(approved, CATALOG.REVOKED_FILE), listed)
    done = commit(approved, "Revoke %s %s (%s)%s\n" % (real_id, ", ".join(added), reason, ": " + note if note else ""), [CATALOG.REVOKED_FILE])
    say("REVOKED %s %s (%s; commit %s)" % (real_id, ", ".join(added), reason, done))
    queue = open_queue(config)
    for number in upload_numbers(config):
        upload = Upload(config, number)
        mod = upload.mod() or {}
        if upload.status.get("state") in ("approved", "taken down") and (mod.get("id") or "").lower() == real_id.lower() and CATALOG.version_key(mod.get("version") or "") in [CATALOG.version_key(v) for v in added]:
            upload.set_status("revoked", reason=note or reason)
            told = queue.tell(upload, "revoked", note or reason)
            if told:
                say(told)
    if not site:
        return None
    catalog = make_site(config, publish, say)
    offered = next((m for m in (catalog or {}).get("mods", []) if m["id"].lower() == real_id.lower()), None)
    say("the catalog now offers %s %s" % (real_id, offered["version"]) if offered else "every approved version of %s is revoked: the catalog lists only its revocation" % real_id)
    return catalog


def site_files(site):
    """The site's files (paths from it, / between folders) with their SHA-256."""
    found = {}
    for folder, _, names in os.walk(site):
        for name in names:
            if name.endswith(".writing"):
                continue
            path = os.path.join(folder, name)
            found[os.path.relpath(path, site).replace(os.sep, "/")] = CATALOG.sha256(path)
    return found


def rsync_steps(site, target, ssh=None):
    """rsync's commands publishing the site: every file but the catalog, then the catalog, then the files the catalog
    no longer names taken away, so a game never reads a catalog naming a file that isn't there yet."""
    base = ["rsync", "-rt", "--chmod=D755,F644", "--delay-updates"]
    if ssh:
        base += ["-e", ssh]
    source = site.rstrip("/\\") + "/"
    destination = target if target.endswith(("/", ":")) else target + "/"
    return [base + ["--exclude=/catalog.json", source, destination],
            base + [os.path.join(site, "catalog.json"), destination],
            base + ["--delete", source, destination]]


def publish_site(config, publish=False, say=print):
    """Publishes the site to the target set (rsync, the catalog last) with publish; without it (or without a target),
    says what it would publish. Returns what changed since the last publish: new, changed and removed paths."""
    site = config["site"]
    target = config.get("target")
    files = site_files(site)
    record_path = os.path.join(config["uploads"], PUBLISHED)
    last = read_json(record_path, {})
    before = last.get("files", {}) if last.get("target") == target else {}
    new = sorted(p for p in files if p not in before)
    changed = sorted(p for p in files if p in before and before[p] != files[p])
    removed = sorted(p for p in before if p not in files)
    summary = "%d new, %d changed, %d taken away" % (len(new), len(changed), len(removed))
    listing = ["  + " + p for p in new] + ["  ~ " + p for p in changed] + ["  - " + p for p in removed]
    if not target:
        say("not published: no publish target is set (init --target); the site is ready in %s (%s since the last publish)" % (site, summary))
        return new, changed, removed
    if not publish:
        say("would publish %s to %s: %s, the catalog last (run again with --publish to send it)" % (site, target, summary))
        for line in listing:
            say(line)
        return new, changed, removed
    if not shutil.which("rsync"):
        raise SystemExit("rsync isn't installed: it publishes the site")
    for step in rsync_steps(site, target, config.get("ssh")):
        run = subprocess.run(step, stdout=subprocess.PIPE, stderr=subprocess.PIPE)
        if run.returncode != 0:
            raise SystemExit("publishing failed (rsync exit %d): %s; run site --publish again" % (run.returncode, run.stderr.decode("utf-8", "replace").strip()[:500]))
    write_json(record_path, {"target": target, "time": now(), "files": files})
    say("PUBLISHED %s to %s: %s, the catalog last" % (site, target, summary))
    return new, changed, removed


def make_site(config, publish=False, say=print, passphrase=None):
    """Makes the server's files from the approved folder (tools/mod-catalog.py, signed with the key set, else unsigned,
    said), then publishes them with publish (else says what it would publish); the catalog made."""
    key = config.get("key")
    if key and not os.path.isfile(key):
        raise SystemExit("the signing key %s isn't there (init sets it)" % key)
    os.makedirs(config["site"], exist_ok=True)
    catalog, refused = CATALOG.make(config["approved"], config["site"], say=say, sign=key or None, passphrase=passphrase)
    if catalog is None or refused:
        raise SystemExit("the site wasn't made: the catalog tool refused a zip (above)")
    if not key:
        say("not signed: no signing key is set (init --key, or --make-key)")
    publish_site(config, publish, say)
    return catalog


def e(text):
    """Text made safe for the page."""
    return html.escape("" if text is None else str(text), quote=True)


def href(*parts):
    """A link to a file of the page's folder."""
    return "/".join(urllib.parse.quote(p) for part in parts for p in part.split("/"))


STYLE = """
:root { color-scheme: dark; }
body { margin: 0; background: #1d1b19; color: #e8e2d6; font: 15px/1.45 "Noto Sans", "Segoe UI", system-ui, sans-serif; }
main { max-width: 1180px; margin: 0 auto; padding: 18px 24px 60px; }
h1 { font-size: 24px; margin: 6px 0 2px; }
h2 { font-size: 19px; margin: 30px 0 10px; padding-bottom: 4px; border-bottom: 1px solid #4a4238; color: #f0c674; }
h3 { font-size: 15px; margin: 18px 0 6px; }
nav { position: sticky; top: 0; background: #1d1b19ee; padding: 8px 0; border-bottom: 1px solid #3a342d; z-index: 2; }
a { color: #f0c674; }
nav a { color: #f0c674; margin-right: 14px; text-decoration: none; }
.sub { color: #b9ae9c; }
.badge { display: inline-block; padding: 1px 8px; border-radius: 4px; font-weight: 700; font-size: 13px; letter-spacing: .03em; }
.refuse { background: #7a2020; color: #ffd9d4; } .flag { background: #7a5a10; color: #ffeec2; } .skip { background: #34465a; color: #d6e6f7; }
.note { background: #3a3632; color: #d9d1c4; } .pass { background: #22502c; color: #cdf2d3; }
.state { background: #3a3632; color: #e8e2d6; }
.counts span { margin-right: 10px; }
.card { display: flex; gap: 18px; background: #2a2622; border: 1px solid #4a4238; border-radius: 8px; padding: 14px; max-width: 760px; }
.card .pic { width: 200px; height: 200px; flex: none; background: #15130f; border-radius: 6px; display: flex; align-items: center; justify-content: center; overflow: hidden; }
.card .pic img { max-width: 200px; max-height: 200px; }
.card .pic.mature img { filter: blur(14px); }
.card .name { font-size: 20px; font-weight: 700; } .card .meta { color: #b9ae9c; margin: 2px 0 8px; }
.tag { display: inline-block; background: #3d352c; border: 1px solid #5c5143; border-radius: 10px; padding: 0 8px; margin: 2px 4px 2px 0; font-size: 13px; }
.tag.chosen { border-color: #c79a45; } .tag.dropped { text-decoration: line-through; color: #998f80; } .tag.cs { background: #4a2b5c; border-color: #8a5aa8; }
.lines { list-style: none; margin: 0; padding: 0; }
.lines li { padding: 3px 0; display: flex; gap: 10px; align-items: baseline; }
.lines li .badge { flex: none; min-width: 62px; text-align: center; }
.where { color: #c9bfa9; font-family: "Noto Sans Mono", ui-monospace, monospace; font-size: 13px; }
.check { background: #24211e; border: 1px solid #3a342d; border-radius: 6px; padding: 8px 12px; margin: 10px 0; }
.check.sandbox { border-color: #6b5a3a; }
.questions li { margin: 4px 0; } .questions label { font-weight: 400; display: inline; }
pre, .code { font-family: "Noto Sans Mono", ui-monospace, monospace; font-size: 13px; }
pre { background: #15130f; border: 1px solid #3a342d; border-radius: 6px; padding: 8px 10px; overflow-x: auto; white-space: pre-wrap; }
.diff .add { color: #9fe3a8; } .diff .del { color: #ff9f95; } .diff .at { color: #8fb7e8; } .diff .head { color: #c9bfa9; }
table.code { border-collapse: collapse; width: 100%; background: #15130f; border: 1px solid #3a342d; border-radius: 6px; }
table.code td { padding: 0 8px; vertical-align: top; white-space: pre-wrap; overflow-wrap: anywhere; }
table.code td.n { color: #776e60; text-align: right; user-select: none; width: 1%; white-space: nowrap; overflow-wrap: normal; }
table.code tr.hit td { background: #4a1f1c; } table.code tr.hit td.n { color: #ffb3a8; font-weight: 700; }
table.code tr.why td { background: #3a1a18; color: #ffcfc7; font-family: "Noto Sans", sans-serif; white-space: normal; }
table.files { border-collapse: collapse; width: 100%; }
table.files td, table.files th { text-align: left; padding: 6px 8px; border-bottom: 1px solid #3a342d; vertical-align: top; }
table.files img { max-width: 256px; max-height: 256px; background: repeating-conic-gradient(#2a2622 0% 25%, #1d1b19 0% 50%) 50% / 16px 16px; }
details summary { cursor: pointer; color: #f0c674; }
.commands pre { white-space: pre-wrap; }
.status { background: #2a2622; border-left: 4px solid #c79a45; padding: 8px 12px; margin: 10px 0; }
body { overflow-wrap: anywhere; }
* { box-sizing: border-box; }
@media (max-width: 640px) {
  main { padding: 10px 10px 60px; }
  nav { position: static; display: flex; flex-wrap: wrap; }
  nav a { padding: 6px 0; }
  .card { flex-direction: column; }
  .card .pic { width: 100%; }
  .lines li { flex-direction: column; gap: 2px; }
  table.code td.n { padding: 0 4px; }
  table.files, table.files tbody, table.files tr, table.files td { display: block; width: 100%; }
  table.files th { display: none; }
  table.files img, table.files audio { max-width: 100%; }
  audio, img, input, textarea { max-width: 100%; }
}
"""
LEVEL_NAMES = {"refuse": "REFUSE", "flag": "FLAG", "skip": "NOT RUN", "note": "NOTE", "pass": "PASS"}


def lines_html(lines):
    """A check's lines as the page shows them."""
    out = ['<ul class="lines">']
    for line in lines:
        where = ""
        if line.get("file"):
            where = '<span class="where">%s%s</span> ' % (e(line["file"]), e("(%d)" % line["line"]) if line.get("line") else "")
        out.append('<li><span class="badge %s">%s</span><span>%s%s</span></li>' % (e(line["level"]), LEVEL_NAMES.get(line["level"], e(line["level"])), where, e(line["text"])))
    out.append("</ul>")
    return "\n".join(out)


def diff_html(text):
    """A unified diff with its added, removed and @@ lines coloured."""
    out = []
    for line in text.splitlines():
        kind = "head" if line.startswith(("+++", "---")) else "add" if line.startswith("+") else "del" if line.startswith("-") else "at" if line.startswith("@@") else ""
        out.append('<span class="%s">%s</span>' % (kind, e(line)) if kind else e(line))
    return '<pre class="diff">%s</pre>' % "\n".join(out)


def code_html(path, text, findings, anchor):
    """A .cs file whole, numbered, its lines with findings marked and the findings under them."""
    by_line = {}
    for finding in findings:
        by_line.setdefault(finding.get("line"), []).append(finding)
    rows = []
    lines = text.rstrip("\n").split("\n") if text else []
    for number, content in enumerate(lines, 1):
        found = by_line.get(number, [])
        rows.append('<tr%s id="%s-%d"><td class="n">%d</td><td>%s</td></tr>' % (' class="hit"' if found else "", anchor, number, number, e(content.rstrip("\r").expandtabs(4)) or " "))
        for finding in found:
            rows.append('<tr class="why"><td class="n"></td><td>%s: %s%s</td></tr>' % (e(finding.get("symbol")), e(finding.get("what")), " (in [ModInit], which runs as the mod loads)" if finding.get("inModInit") else ""))
    hits = sum(len(v) for v in by_line.values())
    return '<h3 id="%s">%s <span class="sub">(%d lines%s)</span></h3>\n<table class="code">%s</table>' % (anchor, e(path), len(lines), ", %d finding%s" % (hits, "" if hits == 1 else "s") if hits else "", "\n".join(rows))


def file_kind(path):
    """How the page shows a mod's file: picture, sound, C#, text, bundle or other."""
    lower = path.lower()
    if lower.endswith(REVIEW.PICTURE_EXTENSIONS):
        return "picture"
    if lower.endswith(REVIEW.SOUND_EXTENSIONS):
        return "sound"
    if lower.endswith(".cs"):
        return "C#"
    if lower.endswith((".json", ".txt", ".md", ".manifest")) or lower.rsplit("/", 1)[-1] in REVIEW.TEXT_NAMES:
        return "text"
    if REVIEW.in_folder(lower, "bundles") is not None:
        return "bundle"
    return "other"


def build_page(config, upload, actions=None, top=""):
    """Writes the upload's review page (page/index.html, with the mod's files unpacked beside it as the review unpacks
    them) and returns its path: the checks and their lines, the mod as players see it, the reviewer's questions, the
    changes since the approved version, the sandbox's lines, the C# with its findings marked and every file (pictures
    shown, sounds playable, text readable). The desk gives its own deciding forms (actions) and links (top)."""
    page = os.path.join(upload.folder, "page")
    if os.path.isdir(page):
        shutil.rmtree(page)
    os.makedirs(page)
    info, status, review = upload.info, upload.status, upload.review or {}
    files_folder = os.path.join(page, "files")
    unpacked = None
    zip_refused = any(l["level"] == "refuse" for c in review.get("checks") or [] if c["id"] == "a" for l in c["lines"])
    if not zip_refused:
        try:
            unpacked = REVIEW.unpack(upload.zip, files_folder)
        except (OSError, ValueError):
            unpacked = None
    if unpacked is None and os.path.isdir(files_folder):
        shutil.rmtree(files_folder)
    entry, root = (unpacked[0], unpacked[2]) if unpacked else (None, None)
    mod = review.get("mod") or entry or upload.mod() or {}
    mod_id = mod.get("id") or "?"
    folder_id = entry["id"] if entry else mod_id
    files = REVIEW.mod_files(root) if root else []
    manifest = REVIEW.read_manifest(root) if root else {}
    given_tags = [t for t in manifest.get("tags") or [] if isinstance(t, str)]
    worked_out = CATALOG.content_tags(files)
    chosen = CATALOG.chosen_tags(given_tags)
    dropped = [t for t in given_tags if t.strip().lower() not in chosen]
    mature = manifest.get("mature") is True or folder_id in CATALOG.mature_list(config["approved"])
    picture = next((f for f in files if f.lower() in CATALOG.PICTURE_NAMES), None)
    verdict = review.get("verdict") or "not reviewed"
    counts = review.get("counts") or {}
    checks = review.get("checks") or []
    changes = review.get("changes")
    csharp = review.get("csharp") or {}
    out = ['<!DOCTYPE html>\n<html lang="en"><head><meta charset="utf-8">',
           '<meta http-equiv="Content-Security-Policy" content="default-src \'none\'; style-src \'unsafe-inline\'; img-src \'self\' file: data:; media-src \'self\' file:">',
           '<meta name="viewport" content="width=device-width, initial-scale=1">',
           "<title>Upload %d: %s %s</title><style>%s</style></head><body><main>" % (upload.number, e(mod.get("name") or mod_id), e(mod.get("version") or ""), STYLE)]
    out.append(top)
    out.append('<h1>Upload %d: %s %s <span class="badge %s">%s</span></h1>' % (upload.number, e(mod.get("name") or mod_id), e(mod.get("version") or ""), e(verdict if verdict in LEVEL_NAMES else "state"), e(verdict.upper())))
    out.append('<div class="sub">%s · sent by %s · received %s · %s (%s, sha256 %s)</div>' % (
        e(mod_id), e(info.get("modder") or "not said (the queue had no name)"), e(info.get("received") or "?"), e(info.get("file") or "upload.zip"), e(size_text(info.get("size") or 0)), e((info.get("sha256") or "")[:16] + "…")))
    if counts:
        out.append('<div class="counts sub">%s</div>' % "".join('<span><span class="badge %s">%d</span> %s</span>' % (k, counts.get(k, 0), w) for k, w in (("refuse", "refused"), ("flag", "flagged"), ("skip", "not run"), ("note", "notes"), ("pass", "passed"))))
    shown = state_shown(config, upload)
    out.append('<div class="status">State: <b>%s</b>%s%s</div>' % (e(shown), " · %s" % e(status.get("reason")) if status.get("reason") else "", " · the modder's note: “%s”" % e(info.get("note")) if info.get("note") else ""))
    sections = [("players", "As players see it"), ("reviewer", "For the reviewer")] + ([("changes", "What changed")] if changes else []) + [("checks", "The checks"), ("check-c", "The sandbox"), ("csharp", "The C#"), ("files", "The files"), ("commands", "Deciding")]
    out.append("<nav>%s</nav>" % "".join('<a href="#%s">%s</a>' % (a, e(t)) for a, t in sections))
    out.append('<h2 id="players">As players see it</h2>')
    picture_html = '<img src="%s" alt="">' % e(href("files", folder_id, picture)) if picture and root else '<span class="sub">no picture</span>'
    tags = "".join('<span class="tag">%s</span>' % e(t) for t in worked_out) + "".join('<span class="tag chosen">%s</span>' % e(t) for t in chosen) + "".join('<span class="tag dropped" title="not on the game\'s list: dropped">%s</span>' % e(t) for t in dropped)
    needs = ", ".join(n["id"] + (" " + n["version"] if n.get("version") else "") for n in mod.get("needs") or [])
    out.append('<div class="card"><div class="pic%s">%s</div><div><div class="name">%s</div><div class="meta">%s · by %s · %s%s%s</div><div>%s</div><div style="margin-top:8px">%s%s</div>%s%s</div></div>' % (
        " mature" if mature else "", picture_html, e(mod.get("name") or mod_id), e(mod.get("version") or "?"), e(mod.get("author") or "no author"), e(size_text(info.get("size") or 0)),
        " · content API %s" % e(mod.get("gameApi")) if mod.get("gameApi") else "", " · needs %s" % e(needs) if needs else "",
        e(mod.get("description") or "(no description)"), '<span class="tag cs">C#</span>' if mod.get("csharp") else "", tags,
        '<p class="sub">Mature: players see the picture blurred and the description hidden until they show mature content (the picture is shown plainly under The files).</p>' if mature else "",
        '<p class="sub">Tags: worked out from its files (plain), chosen by its maker from the game\'s list (gold)%s.</p>' % (", not on the list so dropped (struck through)" if dropped else "")))
    out.append('<h2 id="reviewer">For the reviewer</h2>')
    questions = review.get("questions") or []
    out.append('<ul class="questions">%s</ul>' % "".join('<li><label><input type="checkbox"> %s</label></li>' % e(q) for q in questions) if questions else '<p class="sub">No questions (no review yet).</p>')
    if changes:
        out.append('<h2 id="changes">What changed since %s</h2>' % e(changes.get("previous") or "the approved version"))
        out.append('<p>%d added, %d removed, %d changed, %d the same.</p>' % (len(changes.get("added") or []), len(changes.get("removed") or []), len(changes.get("changed") or []), changes.get("unchanged") or 0))
        for kind in ("added", "removed", "changed"):
            paths = changes.get(kind) or []
            if paths:
                out.append('<div><b>%s:</b> %s</div>' % (kind.capitalize(), ", ".join('<span class="where">%s</span>' % e(p) for p in paths)))
        for path, diff in (changes.get("diffs") or {}).items():
            out.append("<h3>%s</h3>%s" % (e(path), diff_html(diff)))
    out.append('<h2 id="checks">The checks</h2>')
    if not checks:
        out.append('<p class="sub">Not reviewed yet (%s).</p>' % e(shown))
    for check in checks:
        extra = ' id="check-c"' if check["id"] == "c" else ""
        out.append('<div class="check%s"%s><h3>%s. %s</h3>%s</div>' % (" sandbox" if check["id"] == "c" else "", extra, e(check["id"]), e(check["title"]), lines_html(check["lines"])))
    if not any(c["id"] == "c" for c in checks):
        out.append('<div class="check sandbox" id="check-c"><h3>c. The game\'s content check (sandboxed)</h3><p class="sub">No lines.</p></div>')
    out.append('<h2 id="csharp">The C#</h2>')
    sources = csharp.get("files") or {}
    if not sources and root:
        sources = {f: REVIEW.read_text(os.path.join(root, *f.split("/"))) or "" for f in files if f.lower().endswith(".cs")}
    if not sources:
        out.append('<p class="sub">No C#.</p>')
    else:
        for line in csharp.get("summary") or []:
            out.append('<p>Its C# %s.</p>' % e(line))
        out.append('<p class="sub">Every .cs file whole; lines with a finding of the game\'s scanner are marked, the finding under them. A finding is a question, not a verdict.</p>')
        findings = csharp.get("findings") or []
        for i, (path, text) in enumerate(sorted(sources.items())):
            out.append(code_html(path, text, [f for f in findings if f.get("file") == path], "cs%d" % i))
    out.append('<h2 id="files">The files</h2>')
    if not root:
        out.append('<p class="sub">The zip couldn\'t be unpacked safely, so no file is shown (see check a).</p>')
    else:
        out.append('<table class="files"><tr><th>File</th><th>Size</th><th></th></tr>')
        cs_anchor = {p: "cs%d" % i for i, p in enumerate(sorted(sources))}
        for path in files:
            full = os.path.join(root, *path.split("/"))
            kind = file_kind(path)
            link = href("files", folder_id, path)
            if kind == "picture":
                cell = '<img src="%s" alt="" loading="lazy">' % e(link)
            elif kind == "sound":
                cell = '<audio controls preload="none" src="%s"></audio>' % e(link)
            elif kind == "C#":
                cell = '<a href="#%s">read it under The C#</a>' % e(cs_anchor.get(path, "csharp"))
            elif kind == "text":
                text = REVIEW.read_text(full)
                if text is None:
                    cell = '<span class="sub">not UTF-8 text</span>'
                else:
                    cut = len(text) > TEXT_SHOWN
                    cell = "<details><summary>show</summary><pre>%s</pre>%s</details>" % (e(text[:TEXT_SHOWN]), '<p class="sub">cut at %d characters</p>' % TEXT_SHOWN if cut else "")
            elif kind == "bundle":
                cell = '<span class="sub">a Unity bundle (not shown)</span>'
            else:
                cell = ""
            out.append('<tr><td class="where">%s</td><td>%s</td><td>%s</td></tr>' % (e(path), e(size_text(os.path.getsize(full))), cell))
        out.append("</table>")
    out.append('<h2 id="commands">Deciding</h2>%s' % actions if actions is not None else '<h2 id="commands">Deciding</h2><div class="commands"><pre>%s</pre></div>' % e("\n".join([
        "%s approve %d%s" % (PROGRAM, upload.number, ' --override "why"' if verdict == "refuse" else ""),
        "%s approve %d --publish        (and publish the site)" % (PROGRAM, upload.number),
        '%s reject %d --reason "what the modder is told"' % (PROGRAM, upload.number)])))
    out.append('<p class="sub">Made %s by %s for upload %d (received %s). No review can promise a mod is safe: it lowers the risk.</p>' % (e(now()), PROGRAM, upload.number, e(info.get("received") or "?")))
    out.append("</main></body></html>\n")
    path = os.path.join(page, "index.html")
    write_text(path, "\n".join(out))
    return path


def open_page(path):
    """Opens a page in the user's browser."""
    if sys.platform.startswith("win"):
        os.startfile(path)
    elif sys.platform == "darwin":
        subprocess.Popen(["open", path])
    else:
        subprocess.Popen(["xdg-open", path], stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, start_new_session=True)


def show(config, given, open_it=True, say=print):
    """Writes an upload's review page and, with open_it, opens it in the browser; the page's path."""
    upload = find_upload(config, given)
    path = build_page(config, upload)
    say("PAGE %s" % path)
    if open_it:
        open_page(path)
    return path


def ask(question, default, answer=None, yes=False):
    """An answer to one of init's questions: the option given, else the default with yes, else what the user types
    (Enter keeps the default)."""
    if answer is not None:
        return answer
    if yes:
        return default
    if not sys.stdin.isatty():
        raise SystemExit("init asks questions: run it in a terminal, or give the options and --yes")
    typed = input("%s%s: " % (question, " [%s; - for none]" % default if default else "")).strip()
    return "" if typed == "-" else typed or default


def init(path, options, yes=False, say=print):
    """Writes the settings from the user's answers (or the options): the folders (made, the approved one a git
    repository), the server's name and description (approved/server.json), its rules (approved/rules.json from the
    example when it has none), the signing key (made when it is missing and was asked for, or with --make-key), the publish target, the game and the checks'
    files. Nothing is published."""
    old = read_json(path, {}) if os.path.isfile(path) else {}
    home = os.path.join(os.path.expanduser("~"), "lokr-mod-server")
    defaults = {"queue": old.get("queue") or os.path.join(home, "queue"), "uploads": old.get("uploads") or os.path.join(home, "uploads"),
                "approved": old.get("approved") or os.path.join(home, "approved"), "site": old.get("site") or os.path.join(home, "site")}
    questions = (("queue", "Folder you put uploads in (the zips modders send you)"), ("uploads", "Folder for the uploads taken and their reviews"),
                 ("approved", "Folder of approved mods (a git repository)"), ("site", "Folder of the server's files (what is published)"))
    config = {"format": FORMAT}
    for key, question in questions:
        config[key] = os.path.abspath(os.path.expanduser(ask(question, defaults[key], options.get(key), yes)))
    about_path = os.path.join(config["approved"], "server.json")
    about = read_json(about_path, {}) if os.path.isfile(about_path) else {}
    name = ask("The server's name (players see it)", about.get("name") or "Mod server", options.get("name"), yes)
    description = ask("A sentence about it", about.get("description") or "Mods checked by hand before they go up.", options.get("description"), yes)
    usual_key = os.path.join(os.path.dirname(os.path.abspath(path)), KEY_NAME)
    default_key = old.get("key") or (usual_key if os.path.isfile(usual_key) or not yes else "")
    key = options.get("key")
    if key is None and options.get("make_key"):
        key = options["make_key"]
    asked = key is None and not yes
    key = ask("Signing key, made now when it isn't there (games trust it; keep it out of the approved and site folders)", default_key, key, yes)
    config["key"] = os.path.abspath(os.path.expanduser(key)) if key else None
    config["target"] = ask("Publish to (an rsync target such as deploy@server: or a folder; blank: publish by hand)", old.get("target") or "", options.get("target"), yes) or None
    config["server"] = ask("The server's collect command for its uploads (blank: only the queue folder)", old.get("server") or "", options.get("server"), yes) or None
    config["ssh"] = ask("ssh command for publishing (blank: ssh)", old.get("ssh") or "", options.get("ssh"), yes) or None
    moddable = os.path.join(os.path.expanduser("~"), "LoKR Moddable", "game")
    game = ask("The moddable game's folder, for the game's checks (blank: those checks don't run)", old.get("game") or (moddable if REVIEW.find_game(moddable) else ""), options.get("game"), yes)
    config["game"] = os.path.abspath(os.path.expanduser(game)) if game else None
    if config["game"] and REVIEW.find_game(config["game"]) is None:
        raise SystemExit("no moddable game (%s) in %s" % (" or ".join(REVIEW.GAME_NAMES), config["game"]))
    for key_name, question in (("rules", "The server's rules.json (blank: the approved folder's)"), ("index", "The index of the game's files (blank: mod-review.py's own)"),
                               ("clamavDb", "ClamAV's signature folder (blank: ClamAV's own)")):
        given = ask(question, old.get(key_name) or "", options.get(key_name), yes)
        config[key_name] = os.path.abspath(os.path.expanduser(given)) if given else None
    if config["key"]:
        for folder in ("approved", "site"):
            if CATALOG.inside(config["key"], config[folder]):
                raise SystemExit("the signing key is inside the %s folder: keep it elsewhere, it must never be published" % folder)
    if CATALOG.inside(config["site"], config["approved"]) or CATALOG.inside(config["approved"], config["site"]):
        raise SystemExit("the approved and site folders must be apart")
    for key_name in FOLDERS:
        os.makedirs(config[key_name], exist_ok=True)
    if not is_repository(config["approved"]):
        git(config["approved"], "init", "-q")
        say("made %s a git repository (one commit per approval)" % config["approved"])
    write_json(about_path, dict(about, name=name, description=description))
    rules = config["rules"] or os.path.join(config["approved"], "rules.json")
    if not os.path.isfile(rules):
        shutil.copyfile(os.path.join(HERE, "mod-review-rules.example.json"), rules)
        say("wrote %s from the example: make it your server's rules" % rules)
    if config["key"] and (options.get("make_key") or asked) and not os.path.isfile(config["key"]):
        CATALOG.make_key(config["key"], passphrase=not options.get("no_passphrase"), say=say)
    elif config["key"] and not os.path.isfile(config["key"]):
        raise SystemExit("no signing key %s (--make-key %s makes one)" % (config["key"], config["key"]))
    kept = [os.path.relpath(p, config["approved"]) for p in (about_path, rules) if CATALOG.inside(p, config["approved"])]
    try:
        done = commit(config["approved"], "The server's name and rules\n", kept)
        if done:
            say("committed %s in the approved folder (commit %s)" % (", ".join(kept), done))
    except SystemExit as error:
        say("%s\nset git's name and email for it (git -C %s config user.name ...; user.email ...): each approval is a commit" % (error, config["approved"]))
    os.makedirs(os.path.dirname(os.path.abspath(path)), exist_ok=True)
    write_json(path, config)
    say("SETTINGS %s" % path)
    for key_name in SETTINGS:
        say("  %-9s %s" % (key_name, config.get(key_name) or "-"))
    return config


def main(argv=None):
    parser = argparse.ArgumentParser(prog=PROGRAM, description="A mod server's review queue: pull, list, show, reject, approve, take down, revoke and publish.")
    parser.add_argument("--config", help="the settings file (default: %s)" % default_config())
    commands = parser.add_subparsers(dest="command", metavar="COMMAND")
    made = commands.add_parser("init", help="asks where everything goes and writes the settings")
    for option, dest, what in (("queue", "queue", "the folder you put uploads in"), ("uploads", "uploads", "the folder for uploads and their reviews"),
                               ("approved", "approved", "the approved mods' folder (a git repository)"), ("site", "site", "the folder of the server's files"),
                               ("name", "name", "the server's name"), ("description", "description", "a sentence about the server"),
                               ("key", "key", "the signing key (made by mod-catalog.py --make-key); empty: not signed"),
                               ("target", "target", "where --publish sends the site (rsync: a folder or user@host:path); empty: publish by hand"),
                               ("ssh", "ssh", "the ssh command rsync uses"), ("server", "server", "the command mod-upload-server.py's collect commands are added to"), ("game", "game", "the moddable game's folder"), ("rules", "rules", "the server's rules.json"),
                               ("index", "index", "the index of the game's files"), ("clamav-db", "clamavDb", "ClamAV's signature folder")):
        made.add_argument("--" + option, dest=dest, help=what)
    made.add_argument("--make-key", metavar="KEY", help="make the signing key there (openssl asks for its passphrase)")
    made.add_argument("--no-passphrase", action="store_true", help=argparse.SUPPRESS)
    made.add_argument("--yes", action="store_true", help="take the defaults for what isn't given")
    pulled = commands.add_parser("pull", help="takes new uploads from the queue and reviews them")
    pulled.add_argument("--wait", action="store_true", help="review here, not in the background")
    pulled.add_argument("--modder", help="who sent the uploads that don't say")
    again = commands.add_parser("review", help="reviews uploads again")
    again.add_argument("ids", nargs="+", metavar="ID")
    again.add_argument("--wait", action="store_true", help="review here, not in the background")
    listed = commands.add_parser("list", help="the uploads waiting for a decision")
    listed.add_argument("--all", action="store_true", help="every upload")
    listed.add_argument("--approved", action="store_true", help="the server's approved mods")
    shown = commands.add_parser("show", help="writes an upload's review page and opens it")
    shown.add_argument("id", metavar="ID")
    shown.add_argument("--no-open", action="store_true", help="only write the page")
    rejected = commands.add_parser("reject", help="refuses an upload with a reason")
    rejected.add_argument("id", metavar="ID")
    rejected.add_argument("--reason", required=True)
    approving = commands.add_parser("approve", help="approves a reviewed upload and makes the site")
    approving.add_argument("id", metavar="ID")
    approving.add_argument("--override", help="why a refused upload is approved anyway (kept in the record)")
    approving.add_argument("--publish", action="store_true", help="publish the site to the target set")
    down = commands.add_parser("take-down", help="takes a mod off the server for its content (nothing revoked)")
    down.add_argument("mod", metavar="MOD")
    down.add_argument("--reason", required=True)
    down.add_argument("--publish", action="store_true")
    revoking = commands.add_parser("revoke", help="revokes harmful versions of a mod")
    revoking.add_argument("mod", metavar="MOD")
    revoking.add_argument("versions", nargs="+", metavar="VERSION")
    revoking.add_argument("--reason", default="malicious", choices=CATALOG.REASONS)
    revoking.add_argument("--note", help="what players are told (up to %d characters)" % CATALOG.MAX_NOTE)
    revoking.add_argument("--publish", action="store_true")
    sited = commands.add_parser("site", help="makes the server's files again and publishes them with --publish")
    sited.add_argument("--publish", action="store_true")
    desk = commands.add_parser("desk", help="the review desk: a web page on this computer and its tailnet address")
    desk.add_argument("--address", action="append", help="an address to serve on (default: this computer and its tailnet address)")
    desk.add_argument("--port", type=int, default=8790)
    desk.add_argument("--pull-every", type=int, default=300, help="seconds between looks for new uploads (0: only the button)")
    commands.add_parser("work")
    args = parser.parse_args(argv)
    path = args.config or default_config()
    if args.command is None:
        parser.print_help(sys.stderr)
        return 64
    if args.command == "init":
        options = {k: getattr(args, k) for k in ("queue", "uploads", "approved", "site", "name", "description", "key", "target", "ssh", "game", "rules", "index", "clamavDb", "server")}
        options["make_key"] = args.make_key
        options["no_passphrase"] = args.no_passphrase
        init(path, options, args.yes)
        return 0
    config = load_config(path)
    if args.command == "pull":
        pull(config, args.wait, args.modder)
    elif args.command == "review":
        review_again(config, args.ids, args.wait)
    elif args.command == "desk":
        load_tool("mod_review_desk", "mod-review-desk.py").run(config.path, args.address, args.port, args.pull_every)
    elif args.command == "work":
        work(config, background=True)
    elif args.command == "list":
        if args.approved:
            list_approved(config)
        else:
            list_uploads(config, args.all)
    elif args.command == "show":
        show(config, args.id, not args.no_open)
    elif args.command == "reject":
        reject(config, args.id, args.reason)
    elif args.command == "approve":
        approve(config, args.id, args.override, args.publish)
    elif args.command == "take-down":
        take_down(config, args.mod, args.reason, args.publish)
    elif args.command == "revoke":
        revoke(config, args.mod, args.versions, args.note, args.reason, args.publish)
    elif args.command == "site":
        make_site(config, args.publish)
    return 0


if __name__ == "__main__":
    sys.exit(main())
