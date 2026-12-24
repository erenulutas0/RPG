#!/usr/bin/env python3
"""Tools/Verify-Project.ps1's checks that need no Unity, on Linux (LIST-6 task 97), read from git's objects at a commit:
  - every file under Assets has its .meta, every .meta its file, every folder its .meta;
  - every .meta has one valid GUID, and no GUID is used twice;
  - the Gameplay scene's object ids are unique and every reference to one resolves;
  - every field a scene, prefab or asset gives a project script is a name that script still has;
  - every GUID a scene, prefab or asset names is the project's, a built-in resource's, or a package's listed in
    Tools/Hygiene/package-guids.txt (Verify-Project.ps1 reads the package cache, which a runner has not);
  - every .asmdef is JSON; the Gameplay scene is in the build settings.

    python3 Tools/Hygiene/verify_static.py [COMMIT]     # HEAD by default
"""
import json
import re
import subprocess
import sys

GUID = re.compile(r"(?m)^guid: ([0-9a-f]{32})\r?$")
BUILT_IN = {"0000000000000000f000000000000000", "0000000000000000e000000000000000"}
SCENE = "Assets/_Project/Scenes/Gameplay/Gameplay.unity"


def metas(paths, read):
    """Problems of the .meta rules over the paths under Assets; read(path) gives a .meta's text."""
    problems = []
    present = set(paths)
    folders = set()
    for p in paths:
        parts = p.split("/")
        for i in range(2, len(parts)):
            folders.add("/".join(parts[:i]))
    guids = {}
    for p in paths:
        if p.endswith(".meta"):
            m = GUID.search(read(p) or "")
            if not m:
                problems.append(f"invalid GUID: {p}")
                continue
            if m.group(1) in guids:
                problems.append(f"duplicate GUID {m.group(1)}: {guids[m.group(1)]} and {p}")
            guids[m.group(1)] = p
            source = p[:-5]
            if source not in present and source not in folders:
                problems.append(f"orphan metadata: {p}")
        elif p + ".meta" not in present:
            problems.append(f"missing metadata: {p}")
    for folder in sorted(folders):
        if folder + ".meta" not in present:
            problems.append(f"missing folder metadata: {folder}")
    return problems


def scene_ids(text):
    problems = []
    ids = set()
    for m in re.finditer(r"(?m)^--- !u!\d+ &(\d+)", text):
        if m.group(1) in ids:
            problems.append(f"duplicate scene fileID {m.group(1)}")
        ids.add(m.group(1))
    for m in re.finditer(r"\{fileID: (\d+)\}", text):
        if m.group(1) != "0" and m.group(1) not in ids:
            problems.append(f"unresolved scene fileID {m.group(1)}")
    return sorted(set(problems))


def main(argv):
    commit = argv[1] if len(argv) > 1 else "HEAD"
    listing = subprocess.run(["git", "ls-tree", "-r", "-z", commit], capture_output=True, check=True).stdout.decode()
    blobs = {}
    for entry in listing.split("\0"):
        if entry:
            meta, _, path = entry.partition("\t")
            blobs[path] = meta.split()[2]
    reader = subprocess.Popen(["git", "cat-file", "--batch"], stdin=subprocess.PIPE, stdout=subprocess.PIPE)

    def read(path):
        if path not in blobs:
            return None
        reader.stdin.write((blobs[path] + "\n").encode())
        reader.stdin.flush()
        header = reader.stdout.readline().split()
        data = reader.stdout.read(int(header[2]))
        reader.stdout.read(1)
        return data.decode("utf-8", "replace")

    assets = sorted(p for p in blobs if p.startswith("Assets/"))
    problems = metas(assets, read)
    project = {}
    for p in assets:
        if p.endswith(".meta"):
            m = GUID.search(read(p) or "")
            if m:
                project[m.group(1)] = p[:-5]

    packages = set()
    for line in (read("Tools/Hygiene/package-guids.txt") or "").splitlines():
        if line and not line.startswith("#"):
            packages.add(line.split()[0])
    outside = set()
    for p in assets:
        if not p.endswith((".unity", ".prefab", ".asset")):
            continue
        text = read(p)
        for m in re.finditer(r"guid: ([0-9a-f]{32})", text):
            if m.group(1) not in project and m.group(1) not in BUILT_IN:
                outside.add(m.group(1))
                if m.group(1) not in packages:
                    problems.append(f"unresolved GUID {m.group(1)} in {p}: no file of the project, no built-in, not in package-guids.txt")
        for component in re.split(r"(?m)^--- !u!", text):
            script = re.search(r"m_Script: \{fileID: 11500000, guid: ([0-9a-f]{32}), type: 3\}", component)
            if not script or script.group(1) not in project:
                continue
            source = read(project[script.group(1)]) or ""
            for field in re.finditer(r"(?m)^  (_\w+):", component):
                if not re.search(r"\b" + re.escape(field.group(1)) + r"\b", source):
                    problems.append(f"unknown serialized field {field.group(1)} in {p}")

    scene = read(SCENE)
    if scene is None:
        problems.append(f"no scene at {SCENE}")
    else:
        problems += scene_ids(scene)
    for p in assets:
        if p.endswith(".asmdef"):
            try:
                # Visual Studio may save it with a byte order mark, which Unity and PowerShell read past.
                json.loads((read(p) or "").lstrip(chr(0xFEFF)))
            except ValueError as e:
                problems.append(f"not JSON: {p}: {e}")
    settings = read("ProjectSettings/EditorBuildSettings.asset") or ""
    scene_meta = GUID.search(read(SCENE + ".meta") or "")
    if not scene_meta or scene_meta.group(1) not in settings:
        problems.append("the Gameplay scene is missing from the build settings")

    # Problems already on main, each with its reason (Tools/Hygiene/known-verify.txt): printed, not failed.
    known = set()
    for line in (read("Tools/Hygiene/known-verify.txt") or "").splitlines():
        if line and not line.startswith("#"):
            known.add(line)
    new = sorted(set(problems) - known)
    for p in sorted(set(problems) & known):
        print("known: " + p)
    for p in new:
        print(p)
    print(f"{len(assets)} files under Assets, {len(project)} GUIDs, {len(outside)} GUIDs outside the project ({len(packages)} "
          f"packages' listed), {len(new)} problems, {len(set(problems) & known)} known")
    return 1 if new else 0


if __name__ == "__main__":
    sys.exit(main(sys.argv))
