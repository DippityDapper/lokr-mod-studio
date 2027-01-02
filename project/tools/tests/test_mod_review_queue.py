"""The review queue (tools/mod-review-queue.py): init writes its settings only where it is told; pull takes uploads from
the queue folder and reviews each (here, or in the background); list shows who sent what and the review's counts; show
writes a page (opening nothing in tests); reject keeps the reason and the zip out; approve puts the zip in the approved
git repository with its review in one commit and makes a catalog signed with a throwaway key, publishing it to a local
folder only with --publish; an update is reviewed against the approved version, and a review made before the approved
mods changed is made again; a refused upload needs --override; a take-down leaves nothing revoked and keeps the id its
owner's; a revoke lists the version and the catalog offers the earlier one; the queue is one function to swap. The
game's checks are played by tools/tests/test_mod_review.py's stand-in program. Nothing is published anywhere but a
folder of the test's own, and nothing is written in the user's settings.

Usage: python3 -m unittest discover -s tools/tests (tools/proof.sh runs it first)
"""
import contextlib
import importlib.util
import io
import json
import os
import subprocess
import tempfile
import time
import unittest
import wave
import zipfile

HERE = os.path.dirname(os.path.abspath(__file__))
FIXTURES = os.path.join(HERE, "fixtures", "mod-review")


def load(name, path):
    spec = importlib.util.spec_from_file_location(name, path)
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


QUEUE = load("mod_review_queue", os.path.join(os.path.dirname(HERE), "mod-review-queue.py"))
REVIEW_TESTS = load("mod_review_tests_helpers", os.path.join(HERE, "test_mod_review.py"))
CATALOG = QUEUE.CATALOG
USER_SETTINGS = os.path.join(os.path.expanduser("~"), ".config", "lokr-mod-server")
ENVIRONMENT = ("XDG_CONFIG_HOME", "APPDATA", "GIT_CONFIG_GLOBAL", "GIT_CONFIG_NOSYSTEM", "GIT_AUTHOR_NAME", "GIT_AUTHOR_EMAIL", "GIT_COMMITTER_NAME", "GIT_COMMITTER_EMAIL")


def openssl_works():
    try:
        return subprocess.run(["openssl", "version"], stdout=subprocess.PIPE, stderr=subprocess.PIPE).returncode == 0
    except OSError:
        return False


def listing(folder):
    """A folder's files (or None when it isn't there), to see that a test left it alone."""
    if not os.path.isdir(folder):
        return None
    return sorted((os.path.relpath(os.path.join(p, n), folder), os.path.getmtime(os.path.join(p, n))) for p, _, names in os.walk(folder) for n in names)


def wav():
    """A short silent WAV."""
    data = io.BytesIO()
    with wave.open(data, "wb") as out:
        out.setnchannels(1)
        out.setsampwidth(2)
        out.setframerate(8000)
        out.writeframes(b"\x00\x00" * 800)
    return data.getvalue()


class QueueTestCase(unittest.TestCase):
    """A server of the test's own: settings, queue, uploads, approved, site and the publish target in a temporary
    folder, git with a test identity and no user config, a throwaway signing key, and no browser."""

    sign = True

    def setUp(self):
        self.user_settings = listing(USER_SETTINGS)
        self.temp = tempfile.TemporaryDirectory(prefix="mod-review-queue-test-")
        self.root = self.temp.name
        self.saved = {k: os.environ.get(k) for k in ENVIRONMENT}
        open(os.path.join(self.root, "gitconfig"), "w").close()
        os.environ.update({"XDG_CONFIG_HOME": os.path.join(self.root, "xdg"), "APPDATA": os.path.join(self.root, "appdata"), "GIT_CONFIG_GLOBAL": os.path.join(self.root, "gitconfig"),
                           "GIT_CONFIG_NOSYSTEM": "1", "GIT_AUTHOR_NAME": "Server Owner", "GIT_AUTHOR_EMAIL": "owner@example.org",
                           "GIT_COMMITTER_NAME": "Server Owner", "GIT_COMMITTER_EMAIL": "owner@example.org"})
        self.opened = []
        self.saved_opener = QUEUE.open_page
        QUEUE.open_page = self.opened.append
        self.config = os.path.join(self.root, "settings", "config.json")
        self.queue = os.path.join(self.root, "queue")
        self.approved = os.path.join(self.root, "approved")
        self.site = os.path.join(self.root, "site")
        self.target = os.path.join(self.root, "served")
        self.key = None
        if self.sign and openssl_works():
            self.key = os.path.join(self.root, "keys", "test-key.pem")
            CATALOG.make_key(self.key, passphrase=False, say=lambda line: None)
        code, out = self.run_tool("init", "--yes", "--queue", self.queue, "--uploads", os.path.join(self.root, "uploads"), "--approved", self.approved, "--site", self.site,
                                  "--key", self.key or "", "--target", self.target, "--name", "Test Mods", "--index", os.path.join(self.root, "no-index.json.gz"), *self.init_options())
        self.assertEqual(0, code, out)

    def init_options(self):
        return ()

    def tearDown(self):
        QUEUE.open_page = self.saved_opener
        for key, value in self.saved.items():
            if value is None:
                os.environ.pop(key, None)
            else:
                os.environ[key] = value
        self.temp.cleanup()
        self.assertEqual(self.user_settings, listing(USER_SETTINGS), "the user's own settings folder was left alone")

    def run_tool(self, *args):
        """Runs the tool with the test's settings: its exit code (1 when it stopped, with why) and what it printed."""
        out = io.StringIO()
        try:
            with contextlib.redirect_stdout(out):
                code = QUEUE.main(["--config", self.config] + list(args))
        except SystemExit as stopped:
            code = stopped.code if isinstance(stopped.code, int) else 1
            if not isinstance(stopped.code, int) and stopped.code:
                out.write(str(stopped.code) + "\n")
        return code, out.getvalue()

    def ok(self, *args):
        code, out = self.run_tool(*args)
        self.assertEqual(0, code, out)
        return out

    def stopped(self, *args):
        code, out = self.run_tool(*args)
        self.assertNotEqual(0, code, out)
        return out

    def fixture(self, folder, name, into=None, extra=None, change=None, modder="Tester", note=None, meta_folder=None):
        """A fixture mod zipped into the queue (or elsewhere), with extra files, its mod.json changed, and who sent it
        beside it (NAME.json, or a folder with meta.json)."""
        files = {}
        base = os.path.join(FIXTURES, folder)
        for path, _, names in os.walk(base):
            for n in names:
                with open(os.path.join(path, n), "rb") as f:
                    files[os.path.relpath(os.path.join(path, n), base).replace(os.sep, "/")] = f.read()
        top = next(iter(files)).split("/")[0]
        if change:
            manifest = json.loads(files[top + "/mod.json"])
            manifest.update(change)
            files[top + "/mod.json"] = json.dumps(manifest, indent=2).encode()
        files.update(extra or {})
        folder_out = into or self.queue
        if meta_folder:
            folder_out = os.path.join(self.queue, meta_folder)
        os.makedirs(folder_out, exist_ok=True)
        path = os.path.join(folder_out, name)
        with zipfile.ZipFile(path, "w", zipfile.ZIP_DEFLATED) as archive:
            for entry, data in sorted(files.items()):
                archive.writestr(entry, data)
        if modder is not None and into is None:
            meta = {"modder": modder, **({"note": note} if note else {})}
            side = os.path.join(folder_out, "meta.json") if meta_folder else path[:-4] + ".json"
            with open(side, "w") as f:
                json.dump(meta, f)
        return path

    def clean(self, **options):
        extra = {"example-clean/picture.png": REVIEW_TESTS.png(), "example-clean/sounds/ding.wav": wav()}
        extra.update(options.pop("extra", {}))
        return self.fixture("clean", options.pop("name", "example-clean-1.0.0.zip"), extra=extra, **options)

    def upload(self, number):
        return QUEUE.Upload(QUEUE.load_config(self.config), number)

    def served_catalog(self):
        with open(os.path.join(self.target, "catalog.json"), "rb") as f:
            data = f.read()
        return json.loads(data), data

    def git_log(self):
        return subprocess.run(["git", "-C", self.approved, "log", "--format=%an <%ae>%n%B%n---"], stdout=subprocess.PIPE, check=True).stdout.decode()


class SettingsAndQueueTests(QueueTestCase):
    def test_init_writes_its_settings_only_where_it_is_told(self):
        with open(self.config) as f:
            settings = json.load(f)
        self.assertEqual(self.queue, settings["queue"])
        self.assertEqual(self.target, settings["target"])
        self.assertTrue(os.path.isdir(os.path.join(self.approved, ".git")))
        with open(os.path.join(self.approved, "server.json")) as f:
            self.assertEqual("Test Mods", json.load(f)["name"])
        self.assertTrue(os.path.isfile(os.path.join(self.approved, "rules.json")), "the example rules are the server's first rules")
        self.assertIn("The server's name and rules", self.git_log())
        self.assertFalse(os.path.exists(os.path.join(self.root, "xdg", "lokr-mod-server")), "nothing at the default settings path when --config names another")
        self.assertTrue(QUEUE.default_config().startswith(self.root), "the tests' default settings path is their own")

    def test_init_makes_a_key_only_when_told(self):
        other = os.path.join(self.root, "other")
        folders = ["--queue", os.path.join(other, "queue"), "--uploads", os.path.join(other, "uploads"), "--approved", os.path.join(other, "approved"), "--site", os.path.join(other, "site")]
        saved, self.config = self.config, os.path.join(other, "settings", "config.json")
        try:
            self.ok("init", "--yes", *folders)
            with open(self.config) as f:
                self.assertIsNone(json.load(f)["key"], "--yes takes no key rather than asking for a passphrase")
            self.assertIn("inside the site folder", self.stopped("init", "--yes", *folders, "--key", os.path.join(other, "site", "key.pem")))
            if openssl_works():
                key = os.path.join(other, "settings", "catalog-key.pem")
                self.ok("init", "--yes", *folders, "--make-key", key, "--no-passphrase")
                with open(self.config) as f:
                    self.assertEqual(key, json.load(f)["key"])
                self.assertTrue(os.path.isfile(key + ".pub"))
        finally:
            self.config = saved

    def test_pull_takes_each_upload_and_reviews_it(self):
        self.clean(note="my first mod")
        self.fixture("clash", "example-clash-1.0.0.zip", modder="Someone Else", meta_folder="upload-7")
        out = self.ok("pull", "--wait")
        self.assertIn("upload 1: example-clean-1.0.0.zip from Tester", out)
        self.assertIn("upload 2: example-clash-1.0.0.zip from Someone Else", out)
        self.assertEqual([], os.listdir(self.queue), "the queue's zips, their notes and the upload's folder are taken")
        first, second = self.upload(1), self.upload(2)
        self.assertEqual("reviewed", first.status["state"])
        self.assertEqual("my first mod", first.info["note"])
        self.assertEqual("upload-7", second.info["queueId"])
        self.assertEqual("Tester", first.review["modder"])
        self.assertEqual("example-clean", first.review["mod"]["id"])
        self.assertTrue(os.path.isfile(os.path.join(first.folder, "review.txt")))
        listed = self.ok("list")
        header, row = listed.splitlines()[0], listed.splitlines()[1]
        for column in ("SENT BY", "MOD", "VERSION", "SIZE", "C#", "REFUSED", "FLAGGED", "NOT RUN", "PASSED", "NEW OR UPDATE"):
            self.assertIn(column, header)
        counts = first.review["counts"]
        self.assertEqual(["1", "reviewed", "Tester", "example-clean", "1.0.0"], row.split()[:5])
        self.assertEqual(["C#", str(counts["refuse"]), str(counts["flag"]), str(counts["skip"]), str(counts["pass"]), "new"], row.split()[-6:])
        self.assertIn("nothing new in the queue", self.ok("pull", "--wait"))

    @unittest.skipIf(os.name == "nt", "reviews run in the foreground on Windows")
    def test_pull_reviews_in_the_background(self):
        self.clean()
        self.assertIn("reviewing in the background", self.ok("pull"))
        upload = self.upload(1)
        deadline = time.time() + 120
        while upload.status.get("state") != "reviewed" and time.time() < deadline:
            time.sleep(0.2)
        self.assertEqual("reviewed", upload.status["state"], upload.status)
        import fcntl
        with open(os.path.join(self.root, "uploads", ".reviews.lock"), "a") as held:
            while True:
                try:
                    fcntl.flock(held, fcntl.LOCK_EX | fcntl.LOCK_NB)
                    break
                except OSError:
                    self.assertLess(time.time(), deadline, "the background review ends once the queue is empty")
                    time.sleep(0.2)
        for process in QUEUE.BACKGROUND:
            process.wait(timeout=60)
        with open(os.path.join(self.root, "uploads", "reviews.log")) as f:
            self.assertIn("upload 1: FLAG", f.read())

    def test_show_writes_a_page_and_only_the_user_opens_it(self):
        self.clean(change={"name": "Example <script>alert(1)</script> Clean", "tags": ["humor", "made-up"]})
        self.ok("pull", "--wait")
        out = self.ok("show", "1", "--no-open")
        page = os.path.join(self.upload(1).folder, "page", "index.html")
        self.assertIn(page, out)
        self.assertEqual([], self.opened, "--no-open opens nothing")
        with open(page, encoding="utf-8") as f:
            text = f.read()
        self.assertNotIn("<script", text, "the mod's words are text, never markup")
        self.assertIn("Example &lt;script&gt;alert(1)&lt;/script&gt; Clean", text)
        self.assertIn('<img src="files/example-clean/picture.png"', text)
        self.assertIn('<audio controls preload="none" src="files/example-clean/sounds/ding.wav">', text)
        self.assertTrue(os.path.isfile(os.path.join(os.path.dirname(page), "files", "example-clean", "sounds", "ding.wav")))
        self.assertIn('<span class="tag chosen">humor</span>', text)
        self.assertIn('class="tag dropped"', text)
        self.assertIn("Is it the modder&#x27;s own work", text)
        self.assertIn("ModLog.Info(&quot;example-clean ready&quot;);", text, "the C# is shown whole")
        self.assertIn('id="check-c"', text)
        self.assertIn("Content-Security-Policy", text)
        self.ok("show", "1")
        self.assertEqual([page], self.opened, "show opens the page when the user runs it")

    def test_a_zip_refused_as_a_zip_is_never_unpacked_for_its_page(self):
        self.clean(extra={"example-clean/strings/padding.txt": b" " * (3 * 1024 * 1024)})
        self.ok("pull", "--wait")
        self.assertIn("packed more than 200:1", json.dumps(self.upload(1).review["checks"]))
        with open(self.ok("show", "1", "--no-open").split("PAGE ", 1)[1].strip(), encoding="utf-8") as f:
            text = f.read()
        self.assertIn("couldn't be unpacked safely", text)
        self.assertIn("Upload 1: Example Clean 1.0.0", text, "the name comes from its mod.json when the review stopped at the zip")
        self.assertFalse(os.path.exists(os.path.join(self.upload(1).folder, "page", "files")))

    def test_reject_keeps_the_reason_and_the_zip_out(self):
        self.clean()
        self.ok("pull", "--wait")
        self.stopped("reject", "1", "--reason", " ")
        out = self.ok("reject", "1", "--reason", "Please credit the art you used.")
        self.assertIn("REJECTED upload 1", out)
        self.assertIn("tell Tester yourself", out)
        status = self.upload(1).status
        self.assertEqual(("rejected", "Please credit the art you used."), (status["state"], status["reason"]))
        self.assertEqual([], [n for n in os.listdir(self.approved) if n.endswith(".zip")])
        self.assertIn("only a reviewed upload is approved", self.stopped("approve", "1"))
        self.assertNotIn("example-clean", self.ok("list"))
        self.assertIn("rejected", self.ok("list", "--all"))

    def test_the_queue_is_one_function_to_swap(self):
        told = []
        zip_path = self.clean(into=os.path.join(self.root, "server-side"))

        class ServerQueue:
            kind = "server"

            def waiting(self):
                return [{"name": "example-clean-1.0.0.zip", "zip": zip_path, "meta": {"modder": "Tester", "note": "from the server"}, "upload": "u-41"}] if os.path.isfile(zip_path) else []

            def fetch(self, upload, target):
                os.replace(upload["zip"], target)

            def done(self, upload):
                told.append(("done", upload["upload"]))

            def tell(self, upload, state, reason=None):
                told.append((state, upload.info["queueId"], reason))

        saved = QUEUE.open_queue
        QUEUE.open_queue = lambda config: ServerQueue()
        try:
            self.ok("pull", "--wait")
            self.ok("reject", "1", "--reason", "Not this time.")
        finally:
            QUEUE.open_queue = saved
        self.assertEqual([("done", "u-41"), ("rejected", "u-41", "Not this time.")], told)
        self.assertEqual(("server", "from the server"), (self.upload(1).info["from"], self.upload(1).info["note"]))

    def test_rsync_puts_the_catalog_last(self):
        steps = QUEUE.rsync_steps("/s/site", "deploy@server:", "ssh -i key")
        self.assertEqual(3, len(steps))
        self.assertIn("--exclude=/catalog.json", steps[0])
        self.assertEqual(["/s/site/catalog.json", "deploy@server:"], steps[1][-2:])
        self.assertIn("--delete", steps[2])
        self.assertNotIn("--delete", steps[0] + steps[1])
        for step in steps:
            self.assertEqual(["-e", "ssh -i key"], step[step.index("-e"):step.index("-e") + 2])


class ApprovalTests(QueueTestCase):
    def approve_first(self, *extra):
        self.clean()
        self.ok("pull", "--wait")
        return self.ok("approve", "1", *extra)

    def test_approve_commits_and_publishes_a_signed_catalog_only_with_publish(self):
        out = self.approve_first()
        self.assertIn("APPROVED upload 1: example-clean 1.0.0", out)
        self.assertIn("would publish", out)
        self.assertFalse(os.path.exists(self.target), "nothing published without --publish")
        self.assertTrue(os.path.isfile(os.path.join(self.approved, "example-clean-1.0.0.zip")))
        with open(os.path.join(self.approved, "contents", "example-clean.json")) as f:
            contents = json.load(f)
        self.assertEqual(("example-clean", "1.0.0", "Tester", CATALOG.sha256(self.upload(1).zip)), (contents["id"], contents["version"], contents["owner"], contents["sha256"]))
        self.assertIn(["unit", "ExampleCleanGuard"], contents["contents"])
        for suffix in (".review.txt", ".review.json", ".approval.json"):
            self.assertTrue(os.path.isfile(os.path.join(self.approved, "reviews", "example-clean-1.0.0" + suffix)), suffix)
        log = self.git_log()
        self.assertIn("Approve example-clean 1.0.0 (upload 1, sent by Tester)", log)
        self.assertIn("Server Owner <owner@example.org>", log, "commits as the repository's own identity")
        self.assertEqual("", subprocess.run(["git", "-C", self.approved, "status", "--porcelain"], stdout=subprocess.PIPE).stdout.decode(), "everything approved is committed")
        self.assertEqual("approved", self.upload(1).status["state"])
        published = self.ok("site", "--publish")
        self.assertIn("PUBLISHED", published)
        catalog, data = self.served_catalog()
        self.assertEqual([("example-clean", "1.0.0")], [(m["id"], m["version"]) for m in catalog["mods"]])
        self.assertTrue(os.path.isfile(os.path.join(self.target, catalog["mods"][0]["download"])))
        self.assertTrue(os.path.isfile(os.path.join(self.target, catalog["mods"][0]["picture"])))
        if self.key:
            with open(self.key + ".pub") as f:
                good, _ = CATALOG.verify_catalog(data, "".join(f.read().split()))
            self.assertTrue(good, "the published catalog is signed with the server's key")
        self.assertIn("0 new, 0 changed, 0 taken away", self.ok("site"))

    def test_an_update_is_reviewed_against_the_approved_version(self):
        self.approve_first()
        self.fixture("update-sneaky", "example-clean-1.1.0.zip")
        self.ok("pull", "--wait")
        review = self.upload(2).review
        self.assertEqual("1.0.0", review["changes"]["previous"])
        self.assertIn("scripts/Helpers.cs", review["changes"]["added"])
        self.assertIn("scripts/Helpers.cs", review["changes"]["diffs"])
        self.assertEqual("h", review["checks"][0]["id"], "an update's review opens with what changed")
        self.assertIn("its C# changed", json.dumps(review["checks"][0]))
        self.assertIn("update of 1.0.0", self.ok("list"))
        out = self.ok("approve", "2", "--publish")
        self.assertIn("earlier 1.0.0", out)
        self.assertTrue(os.path.isfile(os.path.join(self.approved, "earlier", "example-clean-1.0.0.zip")))
        self.assertFalse(os.path.exists(os.path.join(self.approved, "example-clean-1.0.0.zip")))
        catalog, _ = self.served_catalog()
        mod = catalog["mods"][0]
        self.assertEqual(("1.1.0", ["1.0.0"]), (mod["version"], [e["version"] for e in mod["earlier"]]))
        self.assertEqual(["example-clean-1.0.0.zip", "example-clean-1.1.0.zip"], sorted(os.listdir(os.path.join(self.target, "mods"))))

    def test_a_review_made_before_another_approval_is_made_again(self):
        self.clean()
        self.fixture("clash", "example-clash-1.0.0.zip", modder="Someone Else")
        self.ok("pull", "--wait")
        self.assertNotIn("example-clean", json.dumps(self.upload(2).review["checks"]))
        self.ok("approve", "1")
        self.assertIn("reviewed before the approved mods or the rules changed", self.stopped("approve", "2"))
        self.assertIn("reviewed (old: pull)", self.ok("list"))
        self.assertIn("reviewed again", self.ok("pull", "--wait"))
        clashes = json.dumps(self.upload(2).review["checks"])
        self.assertIn("is in example-clean (by Tester) too", clashes)
        self.assertIn("what example-clean (by Tester) shows too", clashes)
        self.ok("approve", "2")
        self.assertEqual(2, len([n for n in os.listdir(self.approved) if n.endswith(".zip")]))

    def test_a_refused_upload_needs_an_override(self):
        self.clean(extra={"example-clean/assemblies/Helper.dll": b"MZ\x90\x00" + b"\x00" * 60})
        self.ok("pull", "--wait")
        self.assertEqual("refuse", self.upload(1).review["verdict"])
        row = self.ok("list").splitlines()[1].split()
        self.assertEqual(str(self.upload(1).review["counts"]["refuse"]), row[-5])
        self.assertNotEqual("0", row[-5])
        out = self.stopped("approve", "1")
        self.assertIn("--override", out)
        self.assertIn("a precompiled assembly", out)
        self.assertEqual([], [n for n in os.listdir(self.approved) if n.endswith(".zip")])
        self.stopped("approve", "1", "--override", "  ")
        out = self.ok("approve", "1", "--override", "The modder sent its source separately; checked by hand.")
        self.assertIn("override kept", out)
        with open(os.path.join(self.approved, "reviews", "example-clean-1.0.0.approval.json")) as f:
            self.assertEqual("The modder sent its source separately; checked by hand.", json.load(f)["override"])
        self.assertIn("Override: The modder sent its source separately; checked by hand.", self.git_log())

    def test_no_override_approves_what_the_catalog_cant_serve(self):
        self.approve_first()
        self.fixture("update-sneaky", "example-clean-1.1.0.zip")
        self.ok("pull", "--wait")
        self.ok("approve", "2")
        self.clean(name="example-clean-1.0.5.zip", change={"version": "1.0.5"})
        self.ok("pull", "--wait")
        self.assertIn("isn't newer than the approved", json.dumps(self.upload(3).review["checks"]))
        out = self.stopped("approve", "3", "--override", "try it")
        self.assertIn("the catalog can't serve it", out)
        self.assertEqual(["example-clean-1.1.0.zip"], sorted(n for n in os.listdir(self.approved) if n.endswith(".zip")))

    def test_a_take_down_leaves_nothing_revoked(self):
        self.clean()
        self.fixture("clash", "example-clash-1.0.0.zip", modder="Someone Else")
        self.ok("pull", "--wait")
        self.ok("approve", "1")
        self.ok("pull", "--wait")
        self.ok("approve", "2", "--publish")
        self.assertIn("example-clash", [m["id"] for m in self.served_catalog()[0]["mods"]])
        self.stopped("take-down", "example-clash", "--reason", "")
        out = self.ok("take-down", "example-clash", "--reason", "Against this server's rules.", "--publish")
        self.assertIn("nothing revoked", out)
        self.assertEqual(["example-clean-1.0.0.zip"], sorted(n for n in os.listdir(self.approved) if n.endswith(".zip")))
        self.assertFalse(os.path.exists(os.path.join(self.approved, "contents", "example-clash.json")))
        self.assertFalse(os.path.exists(os.path.join(self.approved, "revoked.json")))
        catalog, _ = self.served_catalog()
        self.assertEqual(["example-clean"], [m["id"] for m in catalog["mods"]])
        self.assertNotIn("revoked", catalog)
        self.assertEqual(["example-clean-1.0.0.zip"], os.listdir(os.path.join(self.target, "mods")))
        self.assertEqual("taken down", self.upload(2).status["state"])
        with open(os.path.join(self.approved, "taken-down.json")) as f:
            gone = json.load(f)
        self.assertEqual([("example-clash", "Someone Else", ["1.0.0"])], [(g["id"], g["owner"], g["versions"]) for g in gone])
        self.assertIn("taken down", self.ok("list", "--approved"))
        self.fixture("clash", "example-clash-1.1.0.zip", change={"version": "1.1.0", "author": "Tester"}, modder="Tester")
        self.fixture("clash", "example-clash-1.2.0.zip", change={"version": "1.2.0"}, modder="Someone Else")
        self.ok("pull", "--wait")
        self.assertIn("only they may send it again", json.dumps(self.upload(3).review["checks"]))
        self.assertEqual("refuse", self.upload(3).review["verdict"])
        self.assertIn("was taken down from this server (Against this server's rules.)", json.dumps(self.upload(4).review["checks"]))

    def test_a_revoke_lists_the_version_and_the_catalog_offers_the_earlier_one(self):
        self.approve_first()
        self.fixture("update-sneaky", "example-clean-1.1.0.zip")
        self.ok("pull", "--wait")
        self.ok("approve", "2", "--publish")
        self.assertIn("isn't a version this server approved", self.stopped("revoke", "example-clean", "9.9.9"))
        self.assertIn("no approved mod", self.stopped("revoke", "nothing-here", "1.0.0"))
        out = self.ok("revoke", "example-clean", "1.1.0", "--note", "It sent a file to a web address.", "--publish")
        self.assertIn("REVOKED example-clean 1.1.0", out)
        self.assertIn("the catalog now offers example-clean 1.0.0", out)
        catalog, data = self.served_catalog()
        self.assertEqual([{"id": "example-clean", "versions": ["1.1.0"], "reason": "malicious", "note": "It sent a file to a web address."}], catalog["revoked"])
        self.assertEqual("1.0.0", catalog["mods"][0]["version"])
        self.assertEqual(["example-clean-1.0.0.zip"], os.listdir(os.path.join(self.target, "mods")), "the revoked zip is no longer served")
        if self.key:
            self.assertTrue(CATALOG.verify_catalog(data)[0])
        self.assertEqual(("revoked", "approved"), (self.upload(2).status["state"], self.upload(1).status["state"]))
        self.assertIn("Revoke example-clean 1.1.0 (malicious)", self.git_log())
        self.assertIn("revoked already", self.stopped("revoke", "example-clean", "1.1.0"))
        self.fixture("update-sneaky", "example-clean-1.2.0.zip", change={"version": "1.2.0"})
        self.ok("pull", "--wait")
        self.assertIn("this server revoked example-clean 1.1.0 as malicious", json.dumps(self.upload(3).review["checks"]))
        out = self.ok("revoke", "example-clean", "1.0.0")
        self.assertIn("every approved version of example-clean is revoked", out)


class UnsignedTests(QueueTestCase):
    sign = False

    def test_without_a_key_the_catalog_is_unsigned_and_says_so(self):
        self.clean()
        self.ok("pull", "--wait")
        out = self.ok("approve", "1", "--publish")
        self.assertIn("not signed: no signing key is set", out)
        catalog, _ = self.served_catalog()
        self.assertNotIn("signature", catalog)


@unittest.skipUnless(REVIEW_TESTS.bwrap_works(), "bubblewrap can't make a sandbox here")
class GameCheckTests(QueueTestCase):
    def init_options(self):
        folder = os.path.join(self.root, "game")
        os.makedirs(folder)
        program = os.path.join(folder, "legends.x86_64")
        with open(program, "w") as f:
            f.write(REVIEW_TESTS.STAND_IN)
        os.chmod(program, 0o755)
        with open(os.path.join(folder, "plan.json"), "w") as f:
            json.dump({"log": "[mod:example-clean] loaded its hooks\n"}, f)
        return ("--game", folder)

    def test_the_page_shows_the_sandbox_and_the_flagged_csharp(self):
        self.clean()
        self.ok("pull", "--wait")
        self.ok("approve", "1")
        self.fixture("update-sneaky", "example-clean-1.1.0.zip")
        self.ok("pull", "--wait")
        review = self.upload(2).review
        sandbox = next(c for c in review["checks"] if c["id"] == "c")
        self.assertIn("the game loaded it", json.dumps(sandbox))
        self.assertTrue(any(f["symbol"] == "System.Net.WebClient" for f in review["csharp"]["findings"]))
        with open(self.ok("show", "2", "--no-open").split("PAGE ", 1)[1].strip(), encoding="utf-8") as f:
            text = f.read()
        self.assertIn("the game&#x27;s log: [mod:example-clean] loaded its hooks", text)
        self.assertIn('<tr class="hit"', text)
        self.assertIn("System.Net.WebClient: the network (System.Net)", text)
        self.assertIn("new in this version&#x27;s C#", text)


if __name__ == "__main__":
    unittest.main()
