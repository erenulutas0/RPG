#!/usr/bin/env python3
"""The hygiene check's own tests (LIST-6 task 97): each finding it must make and each it must not. The fakes are built
at run time, so this file holds no key or home folder of its own (and a push of it trips nothing)."""
import os
import sys
import unittest

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import hygiene  # noqa: E402
import verify_static  # noqa: E402


def checks(text):
    return [f[0] for f in hygiene.check_text("x.txt", text)]


class Keys(unittest.TestCase):
    def test_finds_each_kind(self):
        for text in [
            "-----BEGIN " + "RSA PRIVATE KEY-----",
            "-----BEGIN " + "OPENSSH PRIVATE KEY-----",
            "id = " + "AKIA" + "Q3XZ7LMN4PRS2TUV",
            "token: " + "gh" + "p_" + "a1B2c3D4e5F6g7H8i9J0k1L2m3N4o5P6q7R8",
            "x" + "oxb-" + "1234567890-abcdefghij",
            "AI" + "za" + "Sy" + "A1b2C3d4E5f6G7h8I9j0K1l2M3n4O5p6Q",
            "sk" + "_live_" + "4eC39HqLyjWDarjtT1zdp7dc",
            "sk-" + "ant-" + "api03-abcdefghijklmnopqrstuv",
            'password = "' + "Tr0ub4dor&3" + '"',
            "client_secret: '" + "9f8e7d6c5b4a3f2e" + "'",
        ]:
            self.assertIn("key", checks(text), text)

    def test_leaves_placeholders_and_code_alone(self):
        for text in [
            'password = "example-password"',
            'secret = "xxxxxxxxxxxx"',
            'secret = "${SECRET}"',
            'password = ""',
            "string secret = account.secret;",
            "The secret is shown once; only its hash is kept.",
            'apiKey = "<your key>"',
            "AKIA",
        ]:
            self.assertNotIn("key", checks(text), text)

    def test_names_key_files(self):
        for path in ["release.keystore", "a/b/server.pem", "signing.p12", "id_ed25519", "deploy/.env", "x.jks"]:
            self.assertEqual(hygiene.check_file(path, 10, lambda: b"")[0][0], "key", path)
        for path in ["keys.md", "Server/deploy/arena.env", "monkey.cs", ".env.example"]:
            self.assertEqual(hygiene.check_file(path, 10, lambda: b""), [], path)


class Homes(unittest.TestCase):
    def test_finds_home_folders(self):
        sep = "\\"
        for text in [
            "C:" + sep + "Users" + sep + "someone" + sep + "project",
            "c:/" + "Users/" + "someone/project",
            "C:" + sep + sep + "Users" + sep + sep + "someone",
            "/" + "home/" + "someone/.cache",
            "/" + "Users/" + "someone/Library",
        ]:
            self.assertIn("home", checks(text), text)

    def test_leaves_shared_and_placeholder_folders_alone(self):
        for text in [
            "C:/Users/Public/Documents",
            "C:\\Users\\<name>\\AppData",
            "/home/runner/work",
            "/Users/Shared/x",
            "$HOME/.config",
            "~/.config",
            "E:/server-tmp/x",
            "/var/lib/cryptforge",
        ]:
            self.assertNotIn("home", checks(text), text)


class Sizes(unittest.TestCase):
    def test_over_ten_megabytes(self):
        self.assertEqual(hygiene.check_file("big.bin", 10 * 1024 * 1024 + 1, lambda: b"")[0][0], "size")
        self.assertEqual(hygiene.check_file("ok.bin", 10 * 1024 * 1024, lambda: b"\0"), [])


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
