# From an empty Linux machine to a running server (on paper)

LIST-6 task 88, 2026-12-24. Nothing here has been run on a machine: no host was rented, no name bought, no certificate
asked for. `DeployFilesTests` reads every file below against the server they will run (settings it reads, ports and paths
that agree from file to file, a stop that waits longer than the server's own, scripts that parse). What it costs and where
the data may lie: docs/116.

Assumed: one machine (2 cores, 4 GB; a disk of the database's size times `KEEP_DAYS` + 3 for the local backups and the WAL,
plus 10 GB: 40 GB to about 1,000 players a day, 160 GB at 10,000, by docs/116's 2.2 MB a daily player), Ubuntu 24.04 LTS, a
name whose DNS points at it.

## The files

| File | On the machine | What it does |
|---|---|---|
| `publish.sh` | (run on a computer with the .NET SDK) | Builds the release: a framework-dependent, portable `dotnet publish` of `Server/src/Host`, SQLite's `runtimes/linux-x64/native/libe_sqlite3.so` checked, the scripts beside it, `arena-<commit>.tar.gz` |
| `arena.env` | `/etc/cryptforge/arena.env` (root:cryptforge, 640) | The settings: Production, the server on 127.0.0.1:5080 only, the database's path, the JSON log, `/metricz` on 127.0.0.1:9180, the proxy trusted, the stop's seconds |
| `cryptforge-arena.service` | `/etc/systemd/system/` | The server as user `cryptforge`, restarted on failure (at most 5 starts in 5 minutes), stopped by SIGTERM with 60 s for its 30 s stop, writing only `/var/lib/cryptforge` |
| `Caddyfile` | `/etc/caddy/Caddyfile` | The proxy: HTTPS with a certificate Caddy gets and renews itself, gzip, bodies up to 2 MB, no access log |
| `arena-backup.sh` | `/opt/cryptforge/bin/` | The daily backup (`admin backup`), 3 days kept, the newest three whatever their age (`KEEP_DAYS`, `KEEP_LEAST`; with the copies taken before updates, about 5 files), the newest restored into a scratch database and read on Sundays, an optional copy off the machine (`BACKUP_COPY`) |
| `cryptforge-arena-backup.service`, `cryptforge-arena-backup.timer` | `/etc/systemd/system/` | The backup at 03:30 UTC (away from the tickets' midnight), caught up after the machine was off |
| `arena-watch.sh` | `/opt/cryptforge/bin/` | The alarms: `/healthz`, `/readyz`, free disk (15 %), the database against 85 % of its ceiling, `storage_full`, failed jobs, the newest backup's age (26 h), the clock's synchronisation, the certificate's days left (`CERT_NAME`) |
| `cryptforge-arena-watch.service`, `cryptforge-arena-watch.timer` | `/etc/systemd/system/` | The watch every 5 minutes |
| `cryptforge-alarm@.service`, `arena-alarm.sh` | `/etc/systemd/system/`, `/opt/cryptforge/bin/` | Raised by `OnFailure` of the server, the backup and the watch: a "crit" line in the journal, and a post to `ALARM_URL` when one is set |
| `arena-back.sh` | (run from a checkout, or from the unpacked release) | From nothing to a running server with yesterday's players by one command: steps 4 to 7 below, the newest backup that is whole put back, the start, `/readyz`. With `--here FOLDER` the same on any computer, on 127.0.0.1 only: the way to practise it (docs/265) |
| `journald-cryptforge.conf` | `/etc/systemd/journald.conf.d/cryptforge.conf` | The log's limits: 1 GB, 2 GB always free, 30 days |
| `arena-update.sh` | `/opt/cryptforge/bin/` | An update: backup, unpack beside the old release, graceful stop, switch, start, `/readyz` within 60 s (and as long again as the database needs to be read at 40 MB a second) or back to the old release (and which backup to restore if the old build refuses the migrated schema) |
| `.gitattributes` | - | LF line endings for every file here, on every checkout |

## The steps

By one command, once steps 1 to 3 are done and a backup and a release lie on the machine: `sudo bash arena-back.sh arena-<commit>.tar.gz <the
folder of the backups>` does steps 4 to 7, and says what is left. By hand, or for the first start without a backup:

1. **The machine.** Ubuntu 24.04 LTS, updated; `unattended-upgrades` on for security updates; the clock on NTP
   (`timedatectl set-ntp true`): the arena's days, weeks, seasons and retention read it.
2. **The firewall.** `ufw allow 22,80,443/tcp`, `ufw allow 443/udp` (Caddy's HTTP/3), `ufw enable`. Nothing else listens on a public address: the server is on
   127.0.0.1:5080 and `/metricz` on 127.0.0.1:9180.
3. **The runtime.** The server targets .NET 10 (long-term support, to November 2028): `apt install aspnetcore-runtime-10.0`, from
   Ubuntu 24.04's own feed. `dotnet --list-runtimes` must then name `Microsoft.AspNetCore.App 10.0.x`: a machine with another major
   version alone does not start the server.
4. **The user and folders.** `useradd --system --user-group --home /var/lib/cryptforge --shell /usr/sbin/nologin cryptforge`;
   `install -d -o cryptforge -g cryptforge -m 700 /var/lib/cryptforge /var/lib/cryptforge/backups`;
   `install -d -m 755 /opt/cryptforge/releases /opt/cryptforge/bin /etc/cryptforge`.
5. **The release.** `Server/deploy/publish.sh` on a computer with the SDK; copy the tarball over; unpack it under
   `/opt/cryptforge/releases/` as root with `tar --no-same-owner` (root owns the code, not the build's user); link `/opt/cryptforge/current` to it; `install -m 755` its `arena-*.sh` into `/opt/cryptforge/bin/`.
   (Every later release: `arena-update.sh <tarball>`.)
6. **The settings.** `arena.env` to `/etc/cryptforge/`, `chown root:cryptforge` and `chmod 640` it. Optional beside it: `backup.env` (`BACKUP_COPY`, `KEEP_DAYS`),
   `watch.env` (`CERT_NAME`, `MIN_FREE_PERCENT`), `alarm.env` (`ALARM_URL`).
7. **The units.** The six unit files to `/etc/systemd/system/`, the journal's limits to `/etc/systemd/journald.conf.d/`;
   `systemctl daemon-reload`, `systemctl restart systemd-journald`,
   `systemctl enable --now cryptforge-arena cryptforge-arena-backup.timer cryptforge-arena-watch.timer`.
8. **The proxy and the certificate.** Caddy from its own package source; the `Caddyfile` with the real name; `systemctl
   reload caddy`. Caddy asks for the certificate once ports 80 and 443 reach it.
9. **Check.** `curl https://<name>/healthz` gives the rules' version and hash (they must be the phone's: docs/74);
   `systemctl start cryptforge-arena-backup` once, then `RESTORE_CHECK=1` once by hand; `systemctl start
   cryptforge-arena-watch` and read its journal.

## What the files do not do

- **A copy off the machine.** Backups sit on the server's own disk until `BACKUP_COPY` names a command that sends them
  away (object storage, a second machine). That needs an account: not opened here. Until then a lost disk loses everything.
- **Where the alarm goes.** `ALARM_URL` is empty: an alarm is a "crit" line in the journal that no one reads until a
  webhook is set.
- **A second machine.** One machine is the whole service: an update or a reboot is a minute of "no connection", which the
  client treats as normal (docs/116, where one machine stops being enough).
- **Not run on Linux.** The scripts pass `bash -n`; the units were not loaded by systemd (`systemd-analyze verify` needs a
  Linux machine), and Caddy did not read the Caddyfile.
