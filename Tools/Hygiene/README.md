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
| Keys | a private key; an AWS, GitHub, Slack, Google, Stripe or Anthropic token; a `.pem`, `.key`, `.p12`, `.pfx`, `.jks`, `.keystore`, `.mobileprovision`, `.ppk`, `id_rsa`-like or `.env` file; a quoted value of eight characters or more after `password`, `secret`, `api_key`, `access_token`, `auth_token`, `client_secret` (an example, a placeholder or one repeated character passes) | `hygiene.py` |
| Home folders | `C:\Users\<name>`, `/home/<name>/`, `/Users/<name>/` (not `Public`, `Default`, `Shared`, the runner's, or a placeholder) | `hygiene.py` |
| Size | a file over 10 MB | `hygiene.py` |
| Verify-Project, without Unity | a file without its `.meta` or a `.meta` without its file, a folder without its `.meta`, an invalid or repeated GUID, a repeated or dangling id in the Gameplay scene, a serialized field its script no longer has, an `.asmdef` that is not JSON, the Gameplay scene missing from the build settings | `verify_static.py` |

Text is judged on the lines a change adds (`git diff -U0`), so a line already on main fails nothing; size and file names on
every added or modified file. A finding meant to be there goes in `allowed.txt` (path and check, with the reason); a
Verify problem already on main in `known-verify.txt`. `test_hygiene.py` holds the check to each finding it must and must
not make; its fakes are built at run time.

`verify_static.py` does not judge a GUID that points outside the project: `Verify-Project.ps1` resolves those against
Unity's package cache or the Editor's built-in packages, which a runner does not have (nine on main, counted).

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
