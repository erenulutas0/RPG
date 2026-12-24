# What GitHub checks for us (LIST-6 task 97, 2026-12-24)

## The two workflows as they were

| | `server.yml` | `combat-checks.yml` |
|---|---|---|
| Runs on | a change to `Server/`, `Assets/_Project/Scripts/Arena/`, `Tools/UnityCompileCheck/Arena/` | a change to the scripts, the tests, the data, three resource folders, `Packages/`, `Tools/CombatChecks`, `BalanceRule`, `Device`, `Economy`, `Release`, `docs/research` |
| Time (the last 25 and 15 runs) | 1.5-2.6 minutes, limit 20 | 3.1-7.2 minutes, limit 60 |
| Results | 23 green, 1 red, 1 cancelled | 10 green, 5 red (all on main, 2026-12-17 to 12-23: a folder the sparse checkout lacked; green since 2026-12-23 03:57) |

**What they skip.**
- Any change that touches none of their paths: `docs/` (but `docs/research`), `ArtDirection/`, scenes and prefabs, `ProjectSettings/`,
  every other resource folder, `.gitattributes`, and every tool below. Nothing at all runs on such a change.
- Three test projects run nowhere: `Tools/TelemetryReport/Tests`, `Tools/Mutants/Tests`, and the Unity compile check
  (`Tools/UnityCompileCheck`, but its arena part, which the server builds).
- `Tools/CombatChecks`: 42 files' tests are `[Explicit]` (research, by name only); none is `[Ignore]`d on main.
- Unity itself: no import, no compile against the engine, no EditMode or PlayMode run (no licence on a runner).

**What can never fail there.**
- `TelemetryStoreTests` (a file's sharing) ignores itself everywhere but Windows, so on a runner it always passes.
- `DevicePullTests` ignores itself where there is no PowerShell 7; the runner has it, so it runs.
- A test that reads a folder the sparse checkout does not hold fails (as on 2026-12-17 to 12-23); it cannot pass by mistake.

## What this folder adds: `hygiene.yml`, on every pull request and push, whatever it touches

| Check | What fails it | Files |
|---|---|---|
| Keys | a private key; an AWS, GitHub, Slack, Google, Stripe or Anthropic token; a Slack or Discord webhook; a `.pem`, `.key`, `.p12`, `.pfx`, `.jks`, `.keystore`, `.mobileprovision`, `.ppk`, `id_rsa`-like, `.env` (and `.env.local`-like, not `.env.example`), `credentials.json`, `.netrc`, `.npmrc` or `.pypirc` file; a quoted value of eight characters or more, no space, after a name that ends in `password`, `secret`, `api_key`, `secret_key`, `private_key`, `signing_key`, `access_token`, `auth_token`, `client_secret` (JSON's `"password": "..."` too); a connection string's `Password=...;`; in a settings file (`.env`, `.ini`, `.conf`...) such a name's unquoted value. An example, a placeholder, a template's slot (`${X}`, `%X%`, `{{x}}`) or one repeated character passes | `hygiene.py` |
| Home folders | `C:\Users\<name>`, `/c/Users/<name>` (Git Bash), `/mnt/c/Users/<name>` (WSL), `/home/<name>`, `/Users/<name>/`, `\\wsl$\<distro>\home\<name>`; a name in any alphabet (not `Public`, `Default`, `Shared`, the runners', `ubuntu`, `deploy`, `you`, or a placeholder) | `hygiene.py` |
| Size | a file over 10 MB | `hygiene.py` |
| Verify-Project, without Unity | a file without its `.meta` or a `.meta` without its file, a folder without its `.meta`, an invalid or repeated GUID, a GUID that is no file of the project, no built-in and no package's listed in `package-guids.txt`, a repeated or dangling id in the Gameplay scene, a serialized field its script no longer has, an `.asmdef` that is not JSON (a byte order mark is read past), the Gameplay scene missing from the build settings | `verify_static.py` |

Every commit of the change is read, not only its two ends: what one commit adds and a later one takes away stays in the
public history. Text is judged on the lines each commit adds (`git log -p -U0`), so a line already on main fails nothing; size
and file names on every file a commit adds or changes. A file git shows as binary (its bytes, or a `-diff` attribute) is
read whole: as text when it holds no NUL byte, else its bytes for keys and home folders, in ASCII and UTF-16 (a path a
tool wrote into a model or a library). The change as a whole is read as well, for what a merge itself added. A finding meant to be there goes in `allowed.txt` (path and check, with the reason); a
Verify problem already on main in `known-verify.txt`. `test_hygiene.py` holds the check to each finding it must and must
not make; its fakes are built at run time.

A GUID outside the project: `Verify-Project.ps1` resolves those against Unity's package cache, which a runner does not
have; `verify_static.py` takes the nine on main (uGUI's, all in the Gameplay scene) from `package-guids.txt` and fails on
any other, as a reference to a deleted file.

    python3 Tools/Hygiene/test_hygiene.py
    python3 Tools/Hygiene/hygiene.py origin/main HEAD      # what this branch adds
    python3 Tools/Hygiene/hygiene.py --all                 # every tracked file (a read, not a gate; about 100 s)
    python3 Tools/Hygiene/verify_static.py HEAD

## What it found on main (2026-12-24, `--all` and `verify_static.py`)

- **Home folders in 18 files**: 16 under `ArtDirection/` (prompts and generation records of 2026-09 and 2026-10) and two
  handoff pages under `docs/`. They name a home folder of the machine they were written on. Older than this check, so they fail
  nothing; whether to take them out of the files (and the history) is the owner's call.
- **No key, token or key file.** Two test files hold fake secrets on purpose (`ReleaseBuildTests.cs`, `ReviewSeventyTests.cs`).
- **Six files over 10 MB**, all `ArtDirection/2026-10-08/*/map-export.png` (10.2-10.4 MB).
- **`Assets/_Project/Editor.meta` has no folder** (git keeps no empty folder): a fresh clone has an orphan `.meta`, and
  `Tools/Verify-Project.ps1` throws on it there too. Listed in `known-verify.txt`.

## Task 98: a review of this check, and what changed (2026-12-24)

A read-only review attacked the check as merged. Each break below was shown in a repository made for it, and is now one of
`test_hygiene.py`'s cases (`AChange` builds such a repository at run time):

| Break | Before | Now |
|---|---|---|
| A path with a space (`+++ b/My Notes.txt` and a tab) or outside ASCII (git's `"b/\303\226..."`) | its added lines were filed under another name, and nothing in it was judged | git's quoting read back; a file without a text diff is read whole |
| A key added in one commit and taken out in the next | only the two ends were compared | every commit's added lines |
| A push's run cancelled by the next push | the next run read only from its own start | push runs are never cancelled; a branch is read from where it left main, every push |
| A push to main whose start is gone | the range was empty, green | the last commit as its first parent sees it, with a warning |
| JSON `"password": "..."`, `DB_PASSWORD=`, `JwtSecret`, a value with `$` or `%`, a word like "contest" | passed | found |
| `.env.local`, `credentials.json`, a webhook in `alarm.env` | passed | found |
| `/c/Users/...`, `/mnt/c/Users/...`, `C:\Users\` and a name outside ASCII, `/home/name` at a line's end | passed | found |
| A file with a NUL byte (a model, a library, UTF-16 text) | never read | its bytes read for keys and home folders |
| A form feed or a lone CR in a line | Python's line count moved the key off git's added line | lines split as git splits them |
| A `-diff` attribute in the same change | the text was shown as binary and not read | read whole |
| `verify_static.py`: a prefab pointing at a deleted material | counted, never failed | fails unless its GUID is a listed package's |
| An `.asmdef` saved with a byte order mark | "not JSON" | read past the mark |

Not changed: a pull request runs its own `hygiene.py` and `allowed.txt`, so a change to `Tools/Hygiene/` must be read by
its reviewer; an `allowed.txt` line hides every finding of its kind in its file; an LFS pointer is judged as the pointer.

`--all` on main again with the new patterns (18,234 files, about 400 s; the byte reads cost the time): no new finding in
code, docs or settings. **Home folders in 42 files** where there were 18: the same 16 under `ArtDirection/` and two
handoff pages, and **24 Blender files** (`ArtDirection/2026-10-09/*/*.blend`), which keep the absolute path of the machine
they were saved on. The two test files' fake secrets as before.
