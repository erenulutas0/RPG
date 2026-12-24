#!/usr/bin/env python3
"""What a change may not bring into the public repository (LIST-6 task 97).

For every file a change adds or modifies (git diff BASE HEAD), read from git's objects, not the working tree:
  - key:  a private key, a provider's token (AWS, GitHub, Slack, Google, Stripe, Anthropic), a key or certificate file
          (.pem, .key, .p12, .pfx, .jks, .keystore, id_rsa...), or a password, secret or token written into a file;
  - home: a person's home folder (C:/Users/<name>, /home/<name>, /Users/<name>);
  - size: a file over 10 MB (git keeps every version for ever; the repository is already large).
A finding that is meant to be there goes in Tools/Hygiene/allowed.txt ("path<TAB>check", one a line), with a comment why.

    python3 Tools/Hygiene/hygiene.py BASE HEAD     # the change from BASE to HEAD
    python3 Tools/Hygiene/hygiene.py --all         # every tracked file at HEAD (a read, not a gate)
Exit 1 when a change brings a finding, 0 otherwise.
"""
import os
import re
import subprocess
import sys

LIMIT = 10 * 1024 * 1024

KEY_PATTERNS = [
    ("a private key", re.compile(r"-----BEGIN (?:RSA |EC |DSA |OPENSSH |PGP |ENCRYPTED )?PRIVATE KEY(?: BLOCK)?-----")),
    ("an AWS access key", re.compile(r"\b(?:AKIA|ASIA)[0-9A-Z]{16}\b")),
    ("a GitHub token", re.compile(r"\b(?:gh[pousr]_[A-Za-z0-9]{36,}|github_pat_[A-Za-z0-9_]{40,})\b")),
    ("a Slack token", re.compile(r"\bxox[abposr]-[A-Za-z0-9-]{10,}")),
    ("a Google API key", re.compile(r"\bAIza[0-9A-Za-z_\-]{35}\b")),
    ("a Stripe live key", re.compile(r"\b[sr]k_live_[0-9A-Za-z]{20,}\b")),
    ("an Anthropic key", re.compile(r"\bsk-ant-[A-Za-z0-9_\-]{20,}")),
    # A value written after a password, secret or token name: quoted, eight characters or more, not a placeholder.
    ("a password or token in the file", re.compile(
        r"(?i)\b(?:password|passwd|pwd|secret|api[_-]?key|access[_-]?token|auth[_-]?token|client[_-]?secret)\b\s*[:=]\s*"
        r"[\"']([^\"'\s$<>{}()%]{8,})[\"']")),
]
# Values that are plainly not secrets: a run of one character, an example, a test's word.
PLACEHOLDER = re.compile(r"(?i)^(?:(.)\1+|.*(?:example|changeme|placeholder|dummy|fake|test|sample|your|redacted|xxxx|\*\*\*).*)$")

KEY_FILES = re.compile(r"(?i)(?:\.(?:pem|key|p12|pfx|jks|keystore|mobileprovision|ppk)$|(?:^|/)(?:id_rsa|id_dsa|id_ecdsa|id_ed25519)$|(?:^|/)\.env$)")

HOME_PATTERNS = [
    re.compile(r"(?i)\b[A-Z]:[\\/]{1,2}Users[\\/]{1,2}(?!(?:Public|Default|All Users|<[^>]*>|\{[^}]*\}|\$|%)[\\/\s\"'<]?)([A-Za-z0-9._-]+)"),
    re.compile(r"(?<![\w.~-])/home/(?!runner/|user/|<|\$|\{)([a-z_][a-z0-9_-]{1,31})/"),
    re.compile(r"(?<![\w.~:-])/Users/(?!Shared/|<|\$|\{)([A-Za-z0-9._-]+)/"),
]


def git(*args, binary=False):
    out = subprocess.run(["git", *args], capture_output=True, check=True)
    return out.stdout if binary else out.stdout.decode("utf-8", "replace")


def allowed(root):
    pairs = set()
    path = os.path.join(root, "Tools", "Hygiene", "allowed.txt")
    if os.path.exists(path):
        for line in open(path, encoding="utf-8"):
            line = line.rstrip("\n")
            if line and not line.startswith("#"):
                file, _, check = line.partition("\t")
                pairs.add((file, check))
    return pairs


def check_text(path, text):
    """The findings of one file's text: (check, line number, what)."""
    found = []
    for number, line in enumerate(text.splitlines(), 1):
        for name, pattern in KEY_PATTERNS:
            for match in pattern.finditer(line):
                value = match.group(match.lastindex) if match.lastindex else match.group(0)
                if name.startswith("a password") and PLACEHOLDER.match(value):
                    continue
                found.append(("key", number, name))
        for pattern in HOME_PATTERNS:
            if pattern.search(line):
                found.append(("home", number, "a home folder"))
    return found


def check_file(path, size, read):
    """The findings of one file: its name, its size, then its text when it is text and under the limit."""
    found = []
    if KEY_FILES.search(path):
        found.append(("key", 0, "a key or certificate file"))
    if size > LIMIT:
        found.append(("size", 0, f"{size / 1048576:.1f} MB, over 10 MB"))
        return found
    data = read()
    if b"\0" in data[:8000]:
        return found
    return found + check_text(path, data.decode("utf-8", "replace"))


def changed(base, head):
    """The files a change adds or modifies, each with the line numbers it adds (its text is judged on those alone, so a
    line that was there before never fails a later change)."""
    added = {}
    path = None
    for line in git("diff", "-U0", "--no-renames", "--diff-filter=AM", "--no-color", base, head).splitlines():
        if line.startswith("+++ "):
            path = line[6:] if line.startswith("+++ b/") else None
            if path is not None:
                added.setdefault(path, set())
        elif line.startswith("@@") and path is not None:
            m = re.match(r"@@ -\S+ \+(\d+)(?:,(\d+))? @@", line)
            start, count = int(m.group(1)), int(m.group(2) or "1")
            added[path].update(range(start, start + count))
    # A binary file has no hunks: it is still a changed file, judged by its name and size.
    for name in git("diff", "--name-only", "--no-renames", "--diff-filter=AM", "-z", base, head).split("\0"):
        if name:
            added.setdefault(name, set())
    return added


def main(argv):
    root = git("rev-parse", "--show-toplevel").strip()
    os.chdir(root)
    if argv[1:] == ["--all"]:
        head, gate = "HEAD", False
        files = {n: None for n in git("ls-tree", "-r", "-z", "--name-only", "HEAD").split("\0") if n}
    elif len(argv) == 3:
        head, files, gate = argv[2], changed(argv[1], argv[2]), True
    else:
        print(__doc__)
        return 2
    ok = allowed(root)
    bad = 0
    # Every file's blob and size in one call, every text in one stream (a process a file is minutes on this repository).
    wanted = set(files)
    blobs = {}
    # No sizes in the listing: in a clone without its files (CI) a size is a fetch, and only the wanted files are fetched.
    shas = {}
    for entry in git("ls-tree", "-r", "-z", head).split("\0"):
        if not entry:
            continue
        meta, _, path = entry.partition("\t")
        mode, kind, sha = meta.split()
        if kind == "blob" and path in wanted:
            shas[path] = sha
    if shas:
        sized = subprocess.run(["git", "cat-file", "--batch-check"], input="\n".join(shas.values()).encode() + b"\n",
                               capture_output=True, check=True).stdout.decode().split("\n")
        size_of = {line.split()[0]: int(line.split()[2]) for line in sized if len(line.split()) == 3}
        blobs = {path: (sha, size_of[sha]) for path, sha in shas.items()}
    reader = subprocess.Popen(["git", "cat-file", "--batch"], stdin=subprocess.PIPE, stdout=subprocess.PIPE)

    def read(sha):
        reader.stdin.write((sha + "\n").encode())
        reader.stdin.flush()
        header = reader.stdout.readline().split()
        data = reader.stdout.read(int(header[2]))
        reader.stdout.read(1)
        return data

    for path in files:
        if path not in blobs:
            continue
        sha, size = blobs[path]
        lines = files[path]
        seen = set()
        for check, line, what in check_file(path, size, lambda: read(sha)):
            if (path, check) in ok or (line, check) in seen or (lines is not None and line and line not in lines):
                continue
            seen.add((line, check))
            bad += 1
            where = f"{path}:{line}" if line else path
            print(f"{check}: {where}: {what}")
            if gate and os.environ.get("GITHUB_ACTIONS"):
                print(f"::error file={path},line={max(line, 1)}::{check}: {what}")
    print(f"{len(files)} files read, {bad} findings")
    return 1 if bad and gate else 0


if __name__ == "__main__":
    sys.exit(main(sys.argv))
