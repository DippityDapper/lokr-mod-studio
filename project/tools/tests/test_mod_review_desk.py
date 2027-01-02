"""The review desk (tools/mod-review-desk.py) with an upload intake of the test's own as its server: login, keys, an
upload pulled and reviewed, approve, publish with the throwaway key's passphrase, reject, take down, switch off and the
automatic rejection of a DLL; nothing leaves the test's temporary folder.

Usage: python3 -m unittest discover -s tools/tests (tools/proof.sh runs it first)
"""
import http.cookiejar
import importlib.util
import io
import json
import os
import re
import subprocess
import sys
import threading
import unittest
import urllib.error
import urllib.parse
import urllib.request

HERE = os.path.dirname(os.path.abspath(__file__))


def load(name, path):
    spec = importlib.util.spec_from_file_location(name, path)
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


QUEUE_TESTS = load("mod_review_queue_test_helpers", os.path.join(HERE, "test_mod_review_queue.py"))
UPLOAD_TESTS = load("mod_upload_test_helpers", os.path.join(HERE, "test_mod_upload_server.py"))
DESK = load("mod_review_desk", os.path.join(os.path.dirname(HERE), "mod-review-desk.py"))
PASSPHRASE = "throwaway test phrase"


@unittest.skipUnless(QUEUE_TESTS.openssl_works() and os.name != "nt", "needs openssl")
class DeskTest(QUEUE_TESTS.QueueTestCase):
    sign = False

    def init_options(self):
        self.data = os.path.join(self.root, "intake")
        script = os.path.join(os.path.dirname(HERE), "mod-upload-server.py")
        return ("--server", '"%s" "%s" --data "%s" collect' % (sys.executable, script, self.data))

    def setUp(self):
        super().setUp()
        self.key_file = os.path.join(self.root, "keys", "locked-key.pem")
        os.makedirs(os.path.dirname(self.key_file))
        subprocess.run(["openssl", "genpkey", "-algorithm", "RSA", "-pkeyopt", "rsa_keygen_bits:2048", "-aes-256-cbc", "-pass", "stdin", "-out", self.key_file],
                       input=(PASSPHRASE + "\n").encode(), check=True, capture_output=True)
        public = subprocess.run(["openssl", "pkey", "-in", self.key_file, "-passin", "stdin", "-pubout", "-outform", "DER"],
                                input=(PASSPHRASE + "\n").encode(), check=True, capture_output=True).stdout
        with open(self.key_file + ".pub", "w") as f:
            f.write(DESK.CATALOG.base64.b64encode(public).decode())
        with open(self.config) as f:
            settings = json.load(f)
        settings["key"] = self.key_file
        with open(self.config, "w") as f:
            json.dump(settings, f)
        self.store = UPLOAD_TESTS.SERVER.Store(self.data)
        self.desk = DESK.Desk(self.config, pull_every=0)
        self.server = DESK.make_servers(self.desk, ["127.0.0.1"], 0)[0]
        threading.Thread(target=self.server.serve_forever, args=(0.05,), daemon=True).start()
        self.web = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(http.cookiejar.CookieJar()))

    def tearDown(self):
        self.server.shutdown()
        self.server.server_close()
        super().tearDown()

    def ask(self, path, fields=None, token=True):
        if fields is not None and token:
            fields = dict(fields, csrf=self.desk.csrf)
        body = urllib.parse.urlencode(fields).encode() if fields is not None else None
        try:
            with self.web.open("http://127.0.0.1:%d%s" % (self.server.server_address[1], path), body, timeout=30) as answer:
                return answer.status, answer.read().decode()
        except urllib.error.HTTPError as error:
            with error:
                return error.code, error.read().decode()

    def login(self):
        self.assertEqual(200, self.ask("/login", {"token": self.desk.token}, token=False)[0])

    def pull_and_review(self):
        """Pulls, reviewing here rather than in the background."""
        with DESK.contextlib.redirect_stdout(io.StringIO()):
            DESK.QUEUE.pull(self.desk.config, wait=True, say=lambda line: None)

    def upload_state(self, upload_id):
        return self.store.upload(upload_id)

    def test_login_is_needed(self):
        self.assertIn("token", self.ask("/")[1])
        self.assertEqual(403, self.ask("/mods")[0])
        self.assertEqual(403, self.ask("/pull", {})[0])
        self.assertEqual(403, self.ask("/login", {"token": "wrong"}, token=False)[0])
        self.login()
        self.assertEqual(403, self.ask("/pull", {"csrf": "wrong"}, token=False)[0])
        self.assertIn("0 waiting", self.ask("/")[1])
        self.assertFalse(DESK.allowed_address("0.0.0.0"))
        self.assertFalse(DESK.allowed_address("8.8.8.8"))
        self.assertTrue(DESK.allowed_address("100.64.1.1"))

    def test_keys_decisions_and_publish(self):
        self.login()
        page = self.ask("/keys/add", {"name": "Ann"})[1]
        key = re.search(r"lokr-[A-Za-z0-9_-]+", page).group(0)
        self.assertEqual("Ann", self.store.owner_of(key))
        self.assertNotIn(key, self.ask("/keys")[1])
        first = self.store.add_upload("Ann", UPLOAD_TESTS.mod_zip(), "my note")["id"]
        self.pull_and_review()
        home = self.ask("/")[1]
        self.assertIn("1 waiting", home)
        page = self.ask("/u/1/")[1]
        self.assertIn("my note", page)
        self.assertIn('action="/u/1/approve"', page)
        self.assertEqual(404, self.ask("/u/1/files/..%2f..%2fstatus.json")[0])
        self.assertIn("APPROVED", self.ask("/u/1/approve", {})[1])
        self.assertEqual("approved", self.upload_state(first)["state"])
        self.assertFalse(os.path.isfile(os.path.join(self.site, "catalog.json")))
        wrong = self.ask("/publish", {"passphrase": "not it"})[1]
        self.assertIn("openssl failed", wrong)
        done = self.ask("/publish", {"passphrase": PASSPHRASE})[1]
        self.assertIn("PUBLISHED", done) if DESK.shutil.which("rsync") else None
        self.assertNotIn(PASSPHRASE, done)
        with open(os.path.join(self.site, "catalog.json"), "rb") as f:
            self.assertTrue(DESK.CATALOG.verify_catalog(f.read())[0])
        second = self.store.add_upload("Ann", UPLOAD_TESTS.mod_zip(version="1.1"), "")["id"]
        self.pull_and_review()
        self.assertIn("What changed", self.ask("/u/2/")[1])
        self.ask("/u/2/reject", {"reason": "not yet"})
        self.assertEqual(("rejected", "not yet"), (self.upload_state(second)["state"], self.upload_state(second)["reason"]))
        self.assertIn("SampleMod", self.ask("/mods")[1])
        self.assertIn("tick the versions", self.ask("/mods/revoke", {"mod": "SampleMod"})[1])
        self.assertIn("REVOKED", self.ask("/mods/revoke", {"mod": "SampleMod", "v:1.0": "on", "note": "bad"})[1])
        self.assertEqual("revoked", self.upload_state(first)["state"])
        self.assertIn("TAKEN DOWN", self.ask("/mods/take-down", {"mod": "SampleMod", "reason": "rules"})[1])
        self.ask("/keys/revoke", {"name": "Ann"})
        self.assertIsNone(self.store.owner_of(key))

    def test_a_dll_is_rejected_by_itself(self):
        self.store.add_key("Ann")
        upload = self.store.add_upload("Ann", UPLOAD_TESTS.mod_zip(extra=[("assemblies/x.dll", b"MZ\x90\x00")]), "")["id"]
        self.pull_and_review()
        self.desk.tick()
        self.assertEqual("rejected", self.upload_state(upload)["state"])
        self.assertIn("precompiled", self.upload_state(upload)["reason"])


if __name__ == "__main__":
    unittest.main()
