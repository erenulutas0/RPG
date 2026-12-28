#!/usr/bin/env bash
# Server/deploy/arena-back.sh <release> <backup> [--here FOLDER [--port N]] - from nothing to a running server with yesterday's
# players (docs/265).
#   <release>  the tarball of publish.sh, a checkout of the repository (built here; needs the .NET SDK), or an unpacked release
#   <backup>   a backup (arena-2026-12-27.db), or the folder that holds them: the newest whole one is taken
# On the machine, as root: the user, the folders, the settings, the units, the database, the start (Server/deploy/README.md steps 4 to 7).
# Run again on a machine that has a server, it stops it, keeps its database beside the new one and starts it on the backup.
# With --here, on any computer: everything in FOLDER, the server on 127.0.0.1 only, stopped by the line it prints. The way to practise.
# Nothing is downloaded. What is missing is said before anything is touched.
set -euo pipefail

usage() { sed -n '2,10p' "$0" | sed 's/^# \{0,1\}//' >&2; exit 2; }
[ $# -ge 2 ] || usage
from=$1; backup=$2; shift 2
here=""; port=5080
while [ $# -gt 0 ]; do
  case $1 in
    --here) here=${2:?--here needs a folder}; shift 2 ;;
    --port) port=${2:?--port needs a number}; shift 2 ;;
    *) usage ;;
  esac
done
root=${ARENA_ROOT:-}   # only the tests set it: a folder in place of /

started=$SECONDS
say() { printf '%4d s  %s\n' "$((SECONDS - started))" "$1"; }
fail() { echo "failed: $1" >&2; exit 1; }

# 1. What must be there, all of it at once.
missing=()
for tool in dotnet curl tar; do command -v "$tool" > /dev/null || missing+=("$tool"); done
if command -v dotnet > /dev/null; then
  dotnet --list-runtimes | grep -q '^Microsoft.AspNetCore.App 10\.' || missing+=("the ASP.NET Core 10 runtime (apt install aspnetcore-runtime-10.0)")
  if [ -d "$from/Server/src" ]; then
    dotnet --list-sdks | grep -q '^10\.' || missing+=("the .NET 10 SDK, to build a release from a checkout; or give the tarball of publish.sh")
  fi
fi
[ -e "$from" ] || missing+=("the release $from")
[ -e "$backup" ] || missing+=("the backup $backup")
if [ -z "$here" ]; then
  command -v systemctl > /dev/null || missing+=("systemd (or --here FOLDER, for a trial on this computer)")
  [ -n "$root" ] || [ "$(id -u)" = "0" ] || missing+=("root (sudo)")
fi
if [ -n "$here" ] && command -v curl > /dev/null && curl -s --max-time 2 -o /dev/null "http://127.0.0.1:$port/healthz"; then
  missing+=("a free port: something answers on 127.0.0.1:$port (--port N, or stop the trial before this one)")
fi
if [ ${#missing[@]} -gt 0 ]; then
  echo "missing:" >&2; printf '  %s\n' "${missing[@]}" >&2
  exit 1
fi

# The newest first, by the day in the name (arena-2026-12-27.db, before-...-20261227T...); a file copied about has lost its own time.
candidates() {
  if [ -d "$backup" ]; then
    for file in "$backup"/*.db; do
      [ -f "$file" ] || continue
      day=$(basename "$file" | grep -oE '[0-9]{4}-?[0-9]{2}-?[0-9]{2}(T[0-9]{6})?' | tail -1 | tr -d -- '-T' || true)
      printf '%s\t%s\n' "$(printf '%-14s' "${day:-0}" | tr ' ' '0')" "$file"
    done | sort -r | cut -f2-
  else
    echo "$backup"
  fi
}
[ -n "$(candidates)" ] || fail "no *.db in $backup"

# 2. The release.
if [ -n "$here" ]; then
  mkdir -p "$here"; here=$(cd "$here" && pwd)
  base=$here; data=$here/data; config=$here
else
  base=$root/opt/cryptforge; data=$root/var/lib/cryptforge; config=$root/etc/cryptforge
fi
db=$data/arena.db
work=$(mktemp -d); ran=""; back=""
# A server that ran before this must not stay down for a bad backup or a full disk: until the new database is in place its own is untouched.
end() {
  rm -rf "$work"
  if [ -n "$ran" ] && [ -z "$back" ]; then
    echo "the server that ran before is started again on its own database" >&2
    systemctl start cryptforge-arena cryptforge-arena-backup.timer cryptforge-arena-watch.timer || true
  fi
}
trap end EXIT
tarball=$from
if [ -d "$from/Server/src" ]; then
  say "building the release"
  tarball=$(bash "$from/Server/deploy/publish.sh" "$work" | tail -1)
fi
if [ -f "$tarball" ]; then
  mkdir -p "$base/releases"
  name=$(basename "$tarball" .tar.gz)
  tar --no-same-owner -C "$base/releases" -xzf "$tarball"
  release=$base/releases/$name
else
  release=$(cd "$from" && pwd)
fi
host=$release/Cryptforge.Server.Host.dll
[ -f "$host" ] || fail "$release holds no Cryptforge.Server.Host.dll"
say "the release: $(cat "$release/COMMIT" 2>/dev/null || basename "$release")"

# 3. The machine's own: only what is not there yet, so that a setting changed by hand stays.
if [ -z "$here" ]; then
  id cryptforge > /dev/null 2>&1 || useradd --system --user-group --home /var/lib/cryptforge --shell /usr/sbin/nologin cryptforge
  install -d -o cryptforge -g cryptforge -m 700 "$data" "$data/backups"
  install -d -m 755 "$base/bin" "$config" "$root/etc/systemd/system" "$root/etc/systemd/journald.conf.d"
  install -m 755 "$release"/arena-*.sh "$base/bin/"
  [ -f "$config/arena.env" ] || install -o root -g cryptforge -m 640 "$release/machine/arena.env" "$config/arena.env"
  for unit in "$release"/machine/cryptforge-*; do install -m 644 "$unit" "$root/etc/systemd/system/"; done
  install -m 644 "$release/machine/journald-cryptforge.conf" "$root/etc/systemd/journald.conf.d/cryptforge.conf"
  systemctl daemon-reload
  if systemctl is-active --quiet cryptforge-arena; then ran=yes; fi
  # The watch and the daily backup must not meet a database that is being put back.
  systemctl stop cryptforge-arena-watch.timer cryptforge-arena-backup.timer cryptforge-arena 2>/dev/null || true
  as() { sudo -u cryptforge HOME=/var/lib/cryptforge "$@"; }
else
  mkdir -p "$data"; chmod 700 "$data" 2>/dev/null || true
  as() { "$@"; }
fi

# 4. The database: the newest backup the server can read. One that is torn is named and the one before it taken.
restored=""
while IFS= read -r file; do
  # The service's user may not be able to read the folder it lies in (a stick, root's home): a copy in his own.
  copy=$data/coming-back.db
  cp "$file" "$copy"
  [ -n "$here" ] || chown cryptforge:cryptforge "$copy"
  flags=(); [ -f "$db" ] || flags=(--create)
  if said=$(as dotnet "$host" admin restore "$copy" ${flags[@]+"${flags[@]}"} --db "$db" 2>&1); then
    rm -f "$copy" "$copy"-wal "$copy"-shm
    restored=$file
    say "the backup: $(basename "$file"), $(du -m "$file" | cut -f1) MB"
    printf '%s\n' "$said" | sed 's/^/        /'
    break
  fi
  rm -f "$copy" "$copy"-wal "$copy"-shm
  echo "        not this one: $(basename "$file"): $(printf '%s' "$said" | tail -1)" >&2
  # What refuses here is the backup; a server still running on the database refuses them all.
  case $said in *"open in another process"*) fail "the server is still running on $db: stop it first" ;; esac
done < <(candidates)
[ -n "$restored" ] || fail "none of the backups could be put back"
back=yes

# 5. The start, and the proof: it answers, and it has the players of the backup.
if [ -z "$here" ]; then
  ln -sfn "$release" "$base/current"
  systemctl reset-failed cryptforge-arena 2>/dev/null || true
  systemctl enable --now cryptforge-arena cryptforge-arena-backup.timer cryptforge-arena-watch.timer
else
  # exec: the number kept is the server's own, not that of a shell around it.
  (cd "$release" && exec env ASPNETCORE_ENVIRONMENT=Production ASPNETCORE_URLS="http://127.0.0.1:$port" Server__Rules=release Server__Logging=json \
    Server__Database="$(cygpath -m "$db" 2>/dev/null || echo "$db")" dotnet Cryptforge.Server.Host.dll > "$here/server.log" 2>&1 < /dev/null) &
  echo $! > "$here/server.pid"
  disown
fi
wait_s=$((60 + $(stat -c %s "$db") / 40000000))
for _ in $(seq 1 $((wait_s * 5))); do
  curl -fsS --max-time 2 "http://127.0.0.1:$port/readyz" > /dev/null 2>&1 && ready=1 && break
  sleep .2
done
if [ -z "${ready:-}" ]; then
  if [ -n "$here" ]; then tail -20 "$here/server.log" >&2; else journalctl -u cryptforge-arena -n 30 --no-pager >&2 || true; fi
  fail "the server does not answer /readyz after $wait_s s"
fi
say "it answers: $(curl -fsS "http://127.0.0.1:$port/healthz")"
as dotnet "$host" admin stats --db "$db" | sed 's/^/        /'
say "done. What players did after $(basename "$restored") is gone: their next upload of a save asks them which one to keep"
if [ -n "$here" ]; then
  echo "        stop it with: kill $(cat "$here/server.pid")"
else
  echo "        still by hand: the name's DNS, Caddy and its Caddyfile, the firewall (Server/deploy/README.md steps 1, 2 and 8); alarm.env, backup.env, watch.env"
fi
