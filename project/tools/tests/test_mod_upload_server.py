"""The upload intake (tools/mod-upload-server.py): invite keys, uploads and their limits, status for the sending key
only, the rules page and the owner's collect commands, on a server of the test's own on this computer.

Usage: python3 -m unittest discover -s tools/tests (tools/proof.sh runs it first)
"""
import importlib.util
import io
import json
import os
import subprocess
import sys
import tempfile
import threading
import unittest
import urllib.error
import urllib.request
import zipfile

HERE = os.path.dirname(os.path.abspath(__file__))
spec = importlib.util.spec_from_file_location("mod_upload_server", os.path.join(os.path.dirname(HERE), "mod-upload-server.py"))
SERVER = importlib.util.module_from_spec(spec)
spec.loader.exec_module(SERVER)


def mod_zip(mod_id="SampleMod", author="Ann", version="1.0", extra=()):
    """A small mod's zip."""
    data = io.BytesIO()
    with zipfile.ZipFile(data, "w") as z:
        z.writestr(mod_id + "/mod.json", json.dumps({"id": mod_id, "name": "Sample <Mod>", "author": author, "version": version, "description": "A test."}))
        for name, content in extra:
            z.writestr(mod_id + "/" + name, content)
    return data.getvalue()


def multipart(fields, zip_data=None):
    """A form's body and content type, as a browser sends it."""
    parts = [b'--XyZ\r\nContent-Disposition: form-data; name="%s"\r\n\r\n%s\r\n' % (k.encode(), v.encode()) for k, v in fields.items()]
    if zip_data is not None:
        parts.append(b'--XyZ\r\nContent-Disposition: form-data; name="zip"; filename="m.zip"\r\nContent-Type: application/zip\r\n\r\n' + zip_data + b"\r\n")
    return b"".join(parts) + b"--XyZ--\r\n", "multipart/form-data; boundary=XyZ"


class IntakeTest(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory(prefix="mod-upload-test-")
        self.server = SERVER.make_server(self.temp.name, port=0, limits={"zip": 100000, "waiting": 2, "daily": 3, "hourly": 100})
        self.server.RequestHandlerClass.log_message = lambda *a: None
        self.store = self.server.store
        threading.Thread(target=self.server.serve_forever, args=(0.05,), daemon=True).start()
        self.key = self.store.add_key("Ann")

    def tearDown(self):
        self.server.shutdown()
        self.server.server_close()
        self.temp.cleanup()

    def ask(self, path, body=None, kind=None, key=None):
        headers = {}
        if kind:
            headers["Content-Type"] = kind
        if key:
            headers["Authorization"] = "Bearer " + key
        request = urllib.request.Request("http://127.0.0.1:%d%s" % (self.server.server_address[1], path), data=body, headers=headers)
        try:
            with urllib.request.urlopen(request, timeout=10) as answer:
                return answer.status, answer.read().decode()
        except urllib.error.HTTPError as error:
            with error:
                return error.code, error.read().decode()

    def upload(self, zip_data, key=None, path="/api/upload"):
        body, kind = multipart({"note": "hi", "key": key or self.key}, zip_data)
        return self.ask(path, body, kind, key or self.key)

    def collect(self, *words, text=""):
        out = io.BytesIO()
        return SERVER.collect(self.store, list(words), io.StringIO(text), out), out.getvalue()

    def test_pages(self):
        for path, words in (("/upload", "invite key"), ("/status", "invite key"), ("/rules", "No DLLs")):
            status, text = self.ask(path)
            self.assertEqual(200, status)
            self.assertIn(words, text)
            self.assertIn("width=device-width", text)
        self.assertEqual(404, self.ask("/keys.json")[0])

    def test_upload_status_and_collect(self):
        data = mod_zip()
        status, text = self.upload(data)
        self.assertEqual(201, status, text)
        upload = json.loads(text)
        self.assertEqual("waiting", upload["state"])
        self.assertEqual(200, self.ask("/api/uploads/" + upload["id"], key=self.key)[0])
        other = self.store.add_key("Bob")
        self.assertEqual(404, self.ask("/api/uploads/" + upload["id"], key=other)[0])
        self.assertEqual(401, self.ask("/api/uploads/" + upload["id"])[0])
        code, out = self.collect("list")
        self.assertEqual([upload["id"]], [u["upload"] for u in json.loads(out)])
        self.assertEqual(data, self.collect("get", upload["id"])[1])
        self.assertEqual(0, self.collect("done", upload["id"])[0])
        self.assertEqual([], json.loads(self.collect("list")[1]))
        self.assertEqual(0, self.collect("status", upload["id"], "rejected", text="too <big>")[0])
        body, kind = multipart({"key": self.key})
        status, text = self.ask("/status", body, kind)
        self.assertIn("rejected", text)
        self.assertIn("too &lt;big&gt;", text)
        self.assertNotIn("Sample <Mod>", text)
        self.assertEqual(1, self.collect("status", "../../x", "approved")[0])

    def test_browser_upload_and_refusals(self):
        body, kind = multipart({"key": self.key}, mod_zip())
        self.assertEqual(201, self.ask("/upload", body, kind)[0])
        for data, words in ((b"not a zip", "refuse"), (mod_zip(author="Bob"), "author"), (b"x" * 200000, "too big")):
            status, text = self.upload(data)
            self.assertIn(status, (400, 413), text)
            self.assertIn(words, text)
        self.assertEqual(401, self.upload(mod_zip(), key="lokr-nope")[0])
        self.assertEqual(1, len(self.store.uploads()))
        self.assertEqual([], [n for n in os.listdir(self.temp.name) if n.startswith(".incoming")])

    def test_limits_ids_and_keys(self):
        first = json.loads(self.upload(mod_zip())[1])
        self.assertEqual(201, self.upload(mod_zip(version="1.1"))[0])
        self.assertEqual(429, self.upload(mod_zip(version="1.2"))[0])
        self.collect("status", first["id"], "approved")
        self.assertEqual(201, self.upload(mod_zip(version="1.2"))[0])
        self.collect("status", first["id"], "rejected")
        self.assertEqual(429, self.upload(mod_zip(version="1.3"))[0])
        bob = json.loads(self.collect("keys-add", text="Bob")[1])["key"]
        self.assertEqual(409, self.upload(mod_zip(author="Bob"), key=bob)[0])
        self.assertEqual(0, self.collect("keys-revoke", text="Bob")[0])
        self.assertEqual(401, self.upload(mod_zip("Other", "Bob"), key=bob)[0])
        listed = self.collect("keys-list")[1].decode()
        self.assertNotIn("sha256", listed)
        with open(os.path.join(self.temp.name, "keys.json")) as f:
            self.assertNotIn(self.key, f.read())

    def test_forced_command(self):
        environment = dict(os.environ, SSH_ORIGINAL_COMMAND="list")
        command = [sys.executable, os.path.join(os.path.dirname(HERE), "mod-upload-server.py"), "--data", self.temp.name, "forced"]
        self.assertEqual(b"[]", subprocess.run(command, env=environment, capture_output=True, check=True).stdout.strip())
        environment["SSH_ORIGINAL_COMMAND"] = "cat /etc/passwd"
        self.assertEqual(1, subprocess.run(command, env=environment, capture_output=True).returncode)

    def test_address_throttle(self):
        self.store.limits["hourly"] = 2
        body, kind = multipart({"key": "lokr-guess"})
        self.assertEqual([401, 401, 429], [self.ask("/status", body, kind)[0] for _ in range(3)])


if __name__ == "__main__":
    unittest.main()
