#!/usr/bin/env python3
"""The hygiene check's own tests (LIST-6 tasks 97 and 98): each finding it must make and each it must not, and a change
read commit by commit in a repository made for the test. The fakes are built at run time, so this file holds no key or
home folder of its own (and a push of it trips nothing)."""
import os
import shutil
import subprocess
import sys
import tempfile
import unittest

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import hygiene  # noqa: E402
import verify_static  # noqa: E402

SEP = "\\"
TOKEN = "gh" + "p_" + "a1B2c3D4e5F6g7H8i9J0k1L2m3N4o5P6q7R8"
AWS = "AKIA" + "Q3XZ7LMN4PRS2TUV"


def checks(text, path="x.txt"):
    return [f[0] for f in hygiene.check_text(path, text)]


class Keys(unittest.TestCase):
    def test_finds_each_kind(self):
        for text in [
            "-----BEGIN " + "RSA PRIVATE KEY-----",
            "-----BEGIN " + "OPENSSH PRIVATE KEY-----",
            "id = " + AWS,
            "token: " + TOKEN,
            "x" + "oxb-" + "1234567890-abcdefghij",
            "AI" + "za" + "Sy" + "A1b2C3d4E5f6G7h8I9j0K1l2M3n4O5p6Q",
            "sk" + "_live_" + "4eC39HqLyjWDarjtT1zdp7dc",
            "sk-" + "ant-" + "api03-abcdefghijklmnopqrstuv",
            'password = "' + "Tr0ub4dor&3" + '"',
            "client_secret: '" + "9f8e7d6c5b4a3f2e" + "'",
            # Task 98's review: JSON's quoted name, a longer name ending in the word, a value with $ or %, a word inside one.
            '"pass' + 'word": "' + "Hunter2Hunter2" + '"',
            "DB_PASS" + 'WORD="' + "Hunter2Hunter2" + '"',
            "_api" + 'Key = "' + "9f8e7d6c5b4a3f2e" + '"',
            "Jwt" + 'Secret = "' + "9f8e7d6c5b4a3f2e" + '"',
            "signing" + 'Key: "' + "9f8e7d6c5b4a3f2e" + '"',
            "pass" + 'word = "' + "P@ss$w0rd99" + '"',
            "pass" + 'word = "' + "Contest#2026" + '"',
            "Server=db;User Id=sa;Pass" + "word=" + "Hunter2Hunter2" + ";",
            "https://hooks." + "slack.com/services/T0123ABC/B0456DEF/" + "abcdefgh12345678",
            "https://discord." + "com/api/webhooks/123456789012345678/" + "abcdefghijklmnopqrstuvwxyz012345",
        ]:
            self.assertIn("key", checks(text), text)

    def test_leaves_placeholders_and_code_alone(self):
        for text in [
            'password = "example-password"',
            'secret = "xxxxxxxxxxxx"',
            'secret = "${SECRET}"',
            'apiKey = "%API_KEY_VALUE%"',
            'token: "$GITHUB_TOKEN"',
            'password = "{{password}}"',
            'password = ""',
            'password = "test-only-1234"',
            "string secret = account.secret;",
            "The secret is shown once; only its hash is kept.",
            'apiKey = "<your key>"',
            'public const string SecretHeader = "X-Arena-Secret";',
            'ApiKeyName = "x-api-key-header"',
            "AKIA",
            "token=" + "Zq8vR2mT9wK4",  # unquoted, but not a settings file
        ]:
            self.assertNotIn("key", checks(text), text)

    def test_settings_files_hold_no_unquoted_secret(self):
        self.assertIn("key", checks("ALARM_TOKEN=" + "Zq8vR2mT9wK4", "Server/deploy/alarm.env"))
        self.assertIn("key", checks("export DB_PASS" + "WORD=" + "Hunter2Hunter2", "deploy/.env.production"))
        self.assertNotIn("key", checks("Server__Database=/var/lib/cryptforge/arena.db", "Server/deploy/arena.env"))
        self.assertNotIn("key", checks("ALARM_TOKEN=${ALARM_TOKEN}", "a.env"))

    def test_names_key_files(self):
        for path in ["release.keystore", "a/b/server.pem", "signing.p12", "id_ed25519", "deploy/.env", "x.jks",
                     ".env.local", "deploy/.env.production", "credentials.json", "home/.netrc"]:
            self.assertEqual(hygiene.check_file(path, 10, lambda: b"")[0][0], "key", path)
        for path in ["keys.md", "Server/deploy/arena.env", "Server/deploy/alarm.env", "monkey.cs", ".env.example",
                     ".env.sample", "environment.cs"]:
            self.assertEqual(hygiene.check_file(path, 10, lambda: b""), [], path)


class Homes(unittest.TestCase):
    def test_finds_home_folders(self):
        for text in [
            "C:" + SEP + "Users" + SEP + "someone" + SEP + "project",
            "c:/" + "Users/" + "someone/project",
            "C:" + SEP + SEP + "Users" + SEP + SEP + "someone",
            "/" + "home/" + "someone/.cache",
            "/" + "Users/" + "someone/Library",
            # Task 98's review: Git Bash, WSL, a name in another alphabet, no slash after, a dot in it, WSL from Windows.
            "/c/" + "Users/" + "someone/AppData",
            "/mnt/c/" + "Users/" + "someone/x",
            "C:" + SEP + "Users" + SEP + chr(0xD6) + "mer" + SEP + "x",
            "cd /" + "home/" + "someone",
            "/" + "home/" + "john.doe/x",
            "/" + "home/" + "Someone/x",
            SEP + SEP + "wsl$" + SEP + "Ubuntu" + SEP + "home" + SEP + "someone" + SEP,
        ]:
            self.assertIn("home", checks(text), text)

    def test_leaves_shared_and_placeholder_folders_alone(self):
        for text in [
            "C:/Users/Public/Documents",
            "C:\\Users\\<name>\\AppData",
            "C:\\Users\\runneradmin\\work",
            "C:\\Users\\you\\Documents",
            "/home/runner/work",
            "/home/ubuntu/cryptforge",
            "/home/deploy",
            "/Users/Shared/x",
            "$HOME/.config",
            "~/.config",
            "E:/server-tmp/x",
            "/var/lib/cryptforge",
            "https://example.org/c/Users/x",
            "`/c/Users/...`, `/mnt/c/Users/...`",
        ]:
            self.assertNotIn("home", checks(text), text)


class Lines(unittest.TestCase):
    def test_lines_are_counted_as_git_counts_them(self):
        # A form feed is no line break to git: the key is on the second line.
        self.assertEqual(hygiene.check_text("x.txt", "a\fb\nid = " + AWS + "\n"), [("key", 2, "an AWS access key")])

    def test_a_quoted_path_comes_back(self):
        self.assertEqual(hygiene.unquote('"b/\\303\\226mer.txt"'), "b/" + chr(0xD6) + "mer.txt")
        self.assertEqual(hygiene.header_path("b/My Notes.txt\t"), "My Notes.txt")


class Binaries(unittest.TestCase):
    def test_reads_bytes_for_keys_and_homes(self):
        home = "C:" + SEP + "Users" + SEP + "someone" + SEP + "x.blend"
        self.assertIn("home", [f[0] for f in hygiene.check_binary(b"\0\1" + home.encode() + b"\0")])
        self.assertIn("home", [f[0] for f in hygiene.check_binary(b"\0" + home.encode("utf-16-le"))])
        self.assertIn("home", [f[0] for f in hygiene.check_binary(b"\0\0\0" + home.encode("utf-16-le"))])
        self.assertIn("key", [f[0] for f in hygiene.check_binary(b"\0" + TOKEN.encode())])
        self.assertEqual(hygiene.check_binary(bytes(range(256)) * 100), [])
        self.assertIn("home", [f[0] for f in hygiene.check_file("model.fbx", 100, lambda: b"\0" + home.encode())])


class Sizes(unittest.TestCase):
    def test_over_ten_megabytes(self):
        self.assertEqual(hygiene.check_file("big.bin", 10 * 1024 * 1024 + 1, lambda: b"")[0][0], "size")
        self.assertEqual(hygiene.check_file("ok.bin", 10 * 1024 * 1024, lambda: b"\0"), [])


class AChange(unittest.TestCase):
    """A repository made for the test: each way a key or a home folder slipped through before task 98, commit by commit."""

    def setUp(self):
        self.root = tempfile.mkdtemp(prefix="hygiene-")
        os.makedirs(os.path.join(self.root, "Tools", "Hygiene"))
        shutil.copy(os.path.join(HERE, "hygiene.py"), os.path.join(self.root, "Tools", "Hygiene", "hygiene.py"))
        self.git("init", "-q", ".")
        old = "C:" + SEP + "Users" + SEP + "someone"
        self.write("old.txt", "first\n" + old + "\nlast\n")
        self.base = self.commit("base")

    def tearDown(self):
        shutil.rmtree(self.root, ignore_errors=True)

    def git(self, *args):
        return subprocess.run(["git", "-c", "user.name=t", "-c", "user.email=t@t", "-c", "core.autocrlf=false",
                               "-c", "commit.gpgsign=false", *args], cwd=self.root, capture_output=True, check=True).stdout

    def write(self, name, text, mode="w"):
        with open(os.path.join(self.root, name), mode, **({} if "b" in mode else {"encoding": "utf-8", "newline": ""})) as f:
            f.write(text)

    def commit(self, message):
        self.git("add", "-A", ".")
        self.git("commit", "-q", "-m", message)
        return self.git("rev-parse", "HEAD").decode().strip()

    def run_check(self):
        out = subprocess.run([sys.executable, "Tools/Hygiene/hygiene.py", self.base, "HEAD"], cwd=self.root,
                             capture_output=True, env=dict(os.environ, GITHUB_ACTIONS=""))
        return out.returncode, out.stdout.decode("utf-8", "replace")

    def test_every_way_in_is_read(self):
        self.write("My Notes.txt", "a " + TOKEN + "\n")
        self.write(chr(0xD6) + "mer.txt", "b " + TOKEN + "\n")
        self.write("formfeed.txt", "a\fb\nid = " + AWS + "\n")
        self.write("plus.txt", "++ not a header\nid = " + AWS + "\n")
        self.write(".gitattributes", "*.json -diff\n")
        self.write("settings.json", '{\n  "pass' + 'word": "Hunter2Hunter2"\n}\n')
        self.write("tool.bin", b"\0\1C:" + SEP.encode() + b"Users" + SEP.encode() + b"someone\0", "wb")
        self.commit("two")
        self.write("gone.txt", "z " + TOKEN + "\n")
        self.commit("three")
        os.remove(os.path.join(self.root, "gone.txt"))
        # A line taken out of a file that holds an old finding: nothing it adds, nothing to say.
        self.write("old.txt", "first\n" + "C:" + SEP + "Users" + SEP + "someone" + "\n")
        self.commit("four")
        code, out = self.run_check()
        self.assertEqual(code, 1, out)
        for name in ["My Notes.txt:1", chr(0xD6) + "mer.txt:1", "formfeed.txt:2", "plus.txt:2", "settings.json:2", "tool.bin",
                     "gone.txt:1"]:
            self.assertIn(name, out)
        self.assertNotIn("old.txt", out)

    def test_a_clean_change_passes(self):
        self.write("notes.txt", "nothing here\n")
        self.commit("clean")
        code, out = self.run_check()
        self.assertEqual(code, 0, out)


class Metas(unittest.TestCase):
    def test_meta_rules(self):
        files = {
            "Assets/a.cs": None, "Assets/a.cs.meta": "guid: " + "1" * 32,
            "Assets/b.png": None,
            "Assets/c.txt.meta": "guid: " + "2" * 32,
            "Assets/d.cs": None, "Assets/d.cs.meta": "guid: " + "1" * 32,
            "Assets/e.cs": None, "Assets/e.cs.meta": "guid: nothing",
            "Assets/Sub/f.cs": None, "Assets/Sub/f.cs.meta": "guid: " + "3" * 32,
        }
        problems = verify_static.metas(sorted(files), lambda p: files[p])
        text = "\n".join(problems)
        self.assertIn("missing metadata: Assets/b.png", text)
        self.assertIn("orphan metadata: Assets/c.txt.meta", text)
        self.assertIn("duplicate GUID " + "1" * 32, text)
        self.assertIn("invalid GUID: Assets/e.cs.meta", text)
        self.assertIn("missing folder metadata: Assets/Sub", text)

    def test_scene_ids(self):
        scene = "--- !u!1 &100\nx: {fileID: 200}\n--- !u!4 &200\ny: {fileID: 0}\nz: {fileID: 300}\n--- !u!4 &200\n"
        text = "\n".join(verify_static.scene_ids(scene))
        self.assertIn("duplicate scene fileID 200", text)
        self.assertIn("unresolved scene fileID 300", text)
        self.assertNotIn("fileID 0", text)


if __name__ == "__main__":
    unittest.main()
