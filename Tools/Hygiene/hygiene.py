#!/usr/bin/env python3
"""What a change may not bring into the public repository (LIST-6 task 97; task 98's review, Tools/Hygiene/README.md).

For every commit from BASE to HEAD, and for the change as a whole (a merge's own lines), read from git's objects:
  - key:  a private key, a provider's token (AWS, GitHub, Slack, Google, Stripe, Anthropic), a chat webhook, a key or
          credentials file (.pem, .key, .p12, .pfx, .jks, .keystore, id_rsa..., .env and its variants, credentials.json),
          or a password, secret or token written into a file;
  - home: a person's home folder (C:/Users/<name>, /c/Users/<name>, /mnt/c/Users/<name>, /home/<name>, /Users/<name>,
          \\\\wsl$\\<distro>\\home\\<name>);
  - size: a file over 10 MB (git keeps every version for ever; the repository is already large).
What a commit adds and a later one takes away is judged too: it stays in the public history. A text file is judged on the
lines each commit adds; a file git shows as binary is read whole - as text when it holds no NUL byte (a "-diff" attribute
must not hide text), else byte by byte for keys and home folders, in ASCII and in UTF-16.
A finding that is meant to be there goes in Tools/Hygiene/allowed.txt ("path<TAB>check", one a line), with a comment why.

    python3 Tools/Hygiene/hygiene.py BASE HEAD     # the change from BASE to HEAD, commit by commit
    python3 Tools/Hygiene/hygiene.py --all         # every tracked file at HEAD (a read, not a gate)
Exit 1 when a change brings a finding, 0 otherwise.
"""
import os
import re
import subprocess
import sys

LIMIT = 10 * 1024 * 1024

# The provider formats: a match is a key whatever surrounds it.
TOKEN_PATTERNS = [
    ("a private key", re.compile(r"-----BEGIN (?:RSA |EC |DSA |OPENSSH |PGP |ENCRYPTED )?PRIVATE KEY(?: BLOCK)?-----")),
    ("an AWS access key", re.compile(r"\b(?:AKIA|ASIA)[0-9A-Z]{16}\b")),
    ("a GitHub token", re.compile(r"\b(?:gh[pousr]_[A-Za-z0-9]{36,}|github_pat_[A-Za-z0-9_]{40,})\b")),
    ("a Slack token", re.compile(r"\bxox[abposr]-[A-Za-z0-9-]{10,}")),
    ("a Google API key", re.compile(r"\bAIza[0-9A-Za-z_\-]{35}\b")),
    ("a Stripe live key", re.compile(r"\b[sr]k_live_[0-9A-Za-z]{20,}\b")),
    ("an Anthropic key", re.compile(r"\bsk-ant-[A-Za-z0-9_\-]{20,}")),
    ("a webhook", re.compile(r"https://(?:hooks\.slack\.com/services/T[0-9A-Za-z]+/B[0-9A-Za-z]+/[0-9A-Za-z]{8,}"
                             r"|(?:canary\.|ptb\.)?discord(?:app)?\.com/api/webhooks/\d+/[\w-]{20,})")),
]
# A secret's name: the word alone or the end of a longer one (DB_PASSWORD, _apiKey, JwtSecret).
SECRET_NAME = r"(?<![A-Za-z0-9])[A-Za-z0-9_.-]*?(?:password|passwd|pwd|secret|api[_-]?key|(?:secret|private|signing|encryption)[_-]?key|access[_-]?token|auth[_-]?token|client[_-]?secret)"
# A value written after a secret's name: quoted (also as JSON's "name": "value"), eight characters or more, no space.
QUOTED_SECRET = re.compile(r"(?i)" + SECRET_NAME + r"[\"']?\s*[:=]\s*[\"']([^\"'\s]{8,})[\"']")
# A connection string's password: Password=...; (no quotes, no spaces, a semicolon after).
CONNECTION_SECRET = re.compile(r"(?i)(?<![A-Za-z0-9])(?:password|pwd)=([^;\"'\s]{8,});")
# In a settings file (.env, .ini, .conf...), NAME=value with no quotes at all.
SETTINGS_FILE = re.compile(r"(?i)(?:(?:^|/)\.env(?:\.[\w-]+)?|\.env|\.ini|\.cfg|\.conf|\.properties|\.npmrc|\.pypirc)$")
UNQUOTED_SECRET = re.compile(r"(?i)^\s*(?:export\s+)?[A-Za-z0-9_.-]*(?:password|passwd|pwd|secret|token|api[_-]?key|private[_-]?key)"
                             r"\s*[=:]\s*([^\s\"'#]{8,})")
# Values that are plainly not secrets: a run of one character, an example, a test's word, a template's slot.
PLACEHOLDER = re.compile(r"(?i)^(?:(.)\1+|.*(?:example|changeme|placeholder|dummy|sample|your|redacted|xxxx|\*\*\*).*"
                         r"|.*(?<![a-z])(?:test|fake)(?![a-z]).*)$")
TEMPLATE = re.compile(r"^(?:\$\{[^}]*\}|\$\([^)]*\)|\{\{.*\}\}|<[^>]*>|%[^%]+%|\$[A-Za-z_][A-Za-z0-9_]*|\{[0-9]+\})$")

KEY_FILES = re.compile(r"(?i)(?:\.(?:pem|key|p12|pfx|jks|keystore|mobileprovision|ppk)$"
                       r"|(?:^|/)(?:id_rsa|id_dsa|id_ecdsa|id_ed25519)$"
                       r"|(?:^|/)\.env(?:\.(?!example$|sample$|template$|dist$)[\w-]+)?$"
                       r"|(?:^|/)(?:credentials\.json|\.netrc|\.pypirc|\.npmrc)$)")

# A user's folder name: anything but a separator, a space, a quote or a character no file name holds.
NAME = r"[^\\/\s\"'<>:*?|`]+"
END = r"(?=[\\/\s\"'`),;:<>]|$)"
# Shared folders, the runners', and the names that docs write for anybody.
COMMON = r"(?:Public|Default|Default User|All Users|Shared|runneradmin|runner|user|ubuntu|deploy|admin|you|username|name|\.\.+)"
HOME_PATTERNS = [
    re.compile(r"(?i)\b[A-Z]:[\\/]{1,2}Users[\\/]{1,2}(?!" + COMMON + END + r"|<|\{|\$|%)(" + NAME + r")"),
    re.compile(r"(?i)(?<![\w.~:-])/(?:mnt/)?[a-z]/Users/(?!" + COMMON + END + r"|<|\{|\$|%)(" + NAME + r")"),
    re.compile(r"(?<![\w.~-])/home/(?!" + COMMON + END + r"|<|\$|\{)([A-Za-z_][A-Za-z0-9_.-]{0,31})" + END),
    re.compile(r"(?<![\w.~:-])/Users/(?!" + COMMON + END + r"|<|\$|\{)(" + NAME + r")/"),
    re.compile(r"(?i)\\\\wsl(?:\$|\.localhost)\\[^\\\s]+\\home\\(?!" + COMMON + END + r")(" + NAME + r")"),
]


def git(*args, binary=False):
    out = subprocess.run(["git", "-c", "core.quotePath=false", *args], capture_output=True, check=True)
    return out.stdout if binary else out.stdout.decode("utf-8", "replace")


def allowed(root):
    pairs = set()
    path = os.path.join(root, "Tools", "Hygiene", "allowed.txt")
    if os.path.exists(path):
        for line in open(path, encoding="utf-8"):
            line = line.rstrip("\r\n")
            if line and not line.startswith("#"):
                file, _, check = line.partition("\t")
                pairs.add((file, check))
    return pairs


def secret_value(value):
    return not PLACEHOLDER.match(value) and not TEMPLATE.match(value)


def check_line(path, line):
    """The findings of one line of text: (check, what)."""
    found = []
    for name, pattern in TOKEN_PATTERNS:
        if pattern.search(line):
            found.append(("key", name))
    for pattern in (QUOTED_SECRET, CONNECTION_SECRET) + ((UNQUOTED_SECRET,) if SETTINGS_FILE.search(path) else ()):
        if any(secret_value(m.group(1)) for m in pattern.finditer(line)):
            found.append(("key", "a password or token in the file"))
            break
    for pattern in HOME_PATTERNS:
        if pattern.search(line):
            found.append(("home", "a home folder"))
            break
    return found


def check_text(path, text):
    """The findings of one file's text: (check, line number, what). Lines as git counts them: split at a newline only."""
    return [(check, number, what) for number, line in enumerate(text.split("\n"), 1) for check, what in check_line(path, line)]


# What each finding in a binary file must hold somewhere, in TOKEN_PATTERNS' order and then the home folders': a pattern
# runs only over a file that holds one of its words, so most files are passed by byte searches alone.
TOKEN_NEEDLES = [["PRIVATE KEY"], ["AKIA", "ASIA"], ["ghp_", "gho_", "ghu_", "ghs_", "ghr_", "github_pat_"],
                 ["xoxa-", "xoxb-", "xoxp-", "xoxo-", "xoxs-", "xoxr-"], ["AIza"], ["k_live_"], ["sk-ant-"],
                 ["hooks.slack.com", "/api/webhooks/"]]
HOME_NEEDLES = ["Users", "USERS", "users", "/home/", "\\home\\"]


def check_binary(data):
    """A file with NUL bytes, read as ASCII and as UTF-16: the provider formats and home folders (a path a tool wrote)."""
    found = []
    for encode, decode in (
            (lambda n: n.encode("ascii"), lambda: [data.decode("latin-1")]),
            (lambda n: n.encode("utf-16-le"), lambda: [data.decode("utf-16-le", "ignore"), data[1:].decode("utf-16-le", "ignore")])):
        tokens = [(name, pattern) for (name, pattern), needles in zip(TOKEN_PATTERNS, TOKEN_NEEDLES)
                  if any(encode(n) in data for n in needles)]
        homes = any(encode(n) in data for n in HOME_NEEDLES)
        if not tokens and not homes:
            continue
        for text in decode():
            for name, pattern in tokens:
                if pattern.search(text):
                    found.append(("key", 0, name + " (in a binary file)"))
            if homes and any(pattern.search(text) for pattern in HOME_PATTERNS):
                found.append(("home", 0, "a home folder (in a binary file)"))
    return sorted(set(found))


def check_file(path, size, read):
    """The findings of one whole file: its name, its size, then its text or its bytes."""
    found = []
    if KEY_FILES.search(path):
        found.append(("key", 0, "a key or credentials file"))
    if size > LIMIT:
        found.append(("size", 0, f"{size / 1048576:.1f} MB, over 10 MB"))
        return found
    data = read()
    if b"\0" in data[:8000]:
        return found + check_binary(data)
    return found + check_text(path, data.decode("utf-8", "replace"))


def unquote(text):
    """A path as git writes it in C quotes ("b/\\303\\226.txt"): its bytes back, as UTF-8."""
    if not text.startswith('"'):
        return text
    body, out, i = text[1:-1] if text.endswith('"') else text[1:], bytearray(), 0
    escapes = {"n": b"\n", "t": b"\t", '"': b'"', "\\": b"\\", "a": b"\a", "b": b"\b", "f": b"\f", "r": b"\r", "v": b"\v"}
    while i < len(body):
        if body[i] == "\\" and i + 1 < len(body):
            if body[i + 1] in "01234567":
                out.append(int(body[i + 1:i + 4], 8) & 0xFF)
                i += 4
            else:
                out += escapes.get(body[i + 1], body[i + 1].encode("utf-8"))
                i += 2
        else:
            out += body[i].encode("utf-8")
            i += 1
    return out.decode("utf-8", "replace")


def header_path(text):
    """The new side of a diff's "+++ " line: git puts a tab after a name with a space, and quotes a name it must."""
    text = unquote(text.rstrip("\t"))
    return text[2:] if text.startswith("b/") else None


class Change:
    """What one commit (or the change as a whole) adds: each new blob by path, and the lines its text diff adds."""

    def __init__(self, name):
        self.name = name
        self.blobs = {}
        self.lines = {}
        # The paths git gave a text diff (a "+++ " header): judged on their added lines alone.
        self.texts = set()


def changes(base, head):
    """Each commit from BASE to HEAD, oldest first, then the change as a whole (it holds what a merge itself added)."""
    found = []
    for args, name in ((["log", "--reverse", "--format=%x01%H", f"{base}..{head}"], None), (["diff", base, head], "the change")):
        out = git(*args, "--raw", "-p", "-U0", "--no-abbrev", "--no-renames", "--diff-filter=AM", "--no-textconv",
                  "--no-ext-diff", "--no-color")
        change = Change(name) if name else None
        path, minus, plus, number = None, 0, 0, 0
        for line in out.split("\n"):
            if minus or plus:
                # Inside a hunk: its old lines, then its new ones (a "+++ " here is an added line, not a header).
                if line.startswith("-") and minus:
                    minus -= 1
                elif line.startswith("+") and plus:
                    change.lines.setdefault(path, []).append((number, line[1:]))
                    number += 1
                    plus -= 1
                continue
            if line.startswith("\x01"):
                change = Change(line[1:])
                found.append(change)
            elif line.startswith(":") and change is not None:
                meta, _, name_part = line.partition("\t")
                fields = meta.split()
                if len(fields) >= 5 and fields[4] in ("A", "M") and fields[3] != fields[2]:
                    change.blobs[unquote(name_part)] = fields[3]
            elif line.startswith("+++ "):
                path = header_path(line[4:])
                if path is not None and change is not None:
                    change.texts.add(path)
            elif line.startswith("@@") and path is not None:
                m = re.match(r"@@ -\d+(?:,(\d+))? \+(\d+)(?:,(\d+))? @@", line)
                minus, number, plus = int(m.group(1) or "1"), int(m.group(2)), int(m.group(3) or "1")
            elif line.startswith("diff --git"):
                path = None
        if name:
            found.append(change)
    return found


def main(argv):
    # Paths in any alphabet, the same bytes on every machine's console or log.
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8")
    root = git("rev-parse", "--show-toplevel").strip()
    os.chdir(root)
    ok = allowed(root)
    reader = subprocess.Popen(["git", "cat-file", "--batch"], stdin=subprocess.PIPE, stdout=subprocess.PIPE)

    def read(sha):
        reader.stdin.write((sha + "\n").encode())
        reader.stdin.flush()
        header = reader.stdout.readline().split()
        data = reader.stdout.read(int(header[2]))
        reader.stdout.read(1)
        return data

    def sizes(shas):
        if not shas:
            return {}
        listed = subprocess.run(["git", "cat-file", "--batch-check"], input="\n".join(shas).encode() + b"\n",
                                capture_output=True, check=True).stdout.decode().split("\n")
        return {line.split()[0]: int(line.split()[2]) for line in listed if len(line.split()) == 3}

    bad, reported = 0, set()

    def report(path, check, line, what, where, text, gate):
        nonlocal bad
        key = (path, check, text if line else what)
        if (path, check) in ok or key in reported:
            return
        reported.add(key)
        bad += 1
        place = f"{path}:{line}" if line else path
        print(f"{check}: {place}{where}: {what}")
        if gate and os.environ.get("GITHUB_ACTIONS"):
            print(f"::error file={path},line={max(line, 1)}::{check}: {what}{where}")

    if argv[1:] == ["--all"]:
        # Every tracked file at HEAD, whole (a read, not a gate). No sizes in the listing: in a clone without its files a
        # size is a fetch.
        shas = {}
        for entry in git("ls-tree", "-r", "-z", "HEAD").split("\0"):
            if entry:
                meta, _, path = entry.partition("\t")
                mode, kind, sha = meta.split()
                if kind == "blob":
                    shas[path] = sha
        size_of = sizes(list(shas.values()))
        for path, sha in shas.items():
            for check, line, what in check_file(path, size_of[sha], lambda: read(sha)):
                report(path, check, line, what, "", what, False)
        print(f"{len(shas)} files read, {bad} findings")
        return 0
    if len(argv) != 3:
        print(__doc__)
        return 2

    found = changes(argv[1], argv[2])
    size_of = sizes(sorted({sha for change in found for sha in change.blobs.values()}))
    files = set()
    for change in found:
        where = f" ({change.name[:9]})" if change.name != "the change" else ""
        for path, sha in change.blobs.items():
            files.add(path)
            size = size_of[sha]
            if KEY_FILES.search(path):
                report(path, "key", 0, "a key or credentials file", where, None, True)
            if size > LIMIT:
                report(path, "size", 0, f"{size / 1048576:.1f} MB, over 10 MB", where, None, True)
                continue
            if path in change.texts or size == 0:
                for number, text in change.lines.get(path, []):
                    for check, what in check_line(path, text):
                        report(path, check, number, what, where, text, True)
                continue
            # No text diff for a new or changed blob: git took it for binary (its bytes, or a "-diff" attribute). Read it whole.
            for check, line, what in check_file(path, size, lambda: read(sha)):
                if check != "key" or what != "a key or credentials file":
                    report(path, check, line, what, where, what, True)
    print(f"{len(found) - 1} commits, {len(files)} files read, {bad} findings")
    return 1 if bad else 0


if __name__ == "__main__":
    sys.exit(main(sys.argv))
