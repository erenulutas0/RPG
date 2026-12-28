#!/usr/bin/env bash
# Server/deploy/arena-back.sh <release> <backup> [--here FOLDER [--port N]] - from nothing to a running server with yesterday's
# players (docs/265).
#   <release>  the tarball of publish.sh, a checkout of the repository (built here; needs the .NET SDK and git), or an unpacked release
#   <backup>   a backup (arena-2026-12-27.db), or the folder that holds them: the newest whole one is taken
# On the machine, as root: the user, the folders, the settings, the units, the database, the start (Server/deploy/README.md steps 4 to 7).
# Run again on a machine that has a server, it stops it, keeps its database beside the new one and starts it on the backup.
# With --here, on any computer: everything in FOLDER, the server on 127.0.0.1 only, stopped by the line it prints. The way to practise.
# It fetches nothing itself; a checkout's build takes its packages from this computer's cache, or from the network when they are not there.
# What is missing is said before anything is touched.
set -euo pipefail

usage() { sed -n '2,11p' "$0" | sed 's/^# \{0,1\}//' >&2; exit 2; }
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

# Where everything lies. A machine that has its settings already may keep its database and its port elsewhere: they say where.
if [ -n "$here" ]; then
  mkdir -p "$here"; here=$(cd "$here" && pwd)
  base=$here; config=$here; db=$here/data/arena.db
else
  base=$root/opt/cryptforge; config=$root/etc/cryptforge
  setting() {
    local value=""
    if [ -f "$config/arena.env" ]; then value=$(sed -n "s/^$1=//p" "$config/arena.env" | tail -1 | tr -d "\"'\r"); fi
    printf '%s' "${value:-$2}"
  }
  db=$root$(setting Server__Database /var/lib/cryptforge/arena.db)
  url=$(setting ASPNETCORE_URLS http://127.0.0.1:5080); url=${url%%;*}; url=${url%/}; port=${url##*:}
fi
data=$(dirname "$db")
answers() { curl -s --max-time 2 -o /dev/null "http://127.0.0.1:$port/healthz"; }
units=(cryptforge-arena cryptforge-arena-backup.timer cryptforge-arena-watch.timer)

# The newest first, by the time in the name; a file copied about has lost its own. A copy taken before an update has its second
# (before-arena-1f2e3d4c-20261228T101500Z.db; the commit's own digits are no date), the daily one its day: the timer's 03:30 UTC.
candidates() {
  if [ -d "$backup" ]; then
    for file in "$backup"/*.db; do
      [ -f "$file" ] || continue
      name=$(basename "$file" .db); key=0
      if [[ $name =~ -([0-9]{8})T([0-9]{6}) ]]; then key=${BASH_REMATCH[1]}${BASH_REMATCH[2]}
      elif [[ $name =~ (^|[^0-9A-Za-z])([0-9]{4})-([0-9]{2})-([0-9]{2})([^0-9]|$) ]]; then key=${BASH_REMATCH[2]}${BASH_REMATCH[3]}${BASH_REMATCH[4]}033000
      fi
      printf '%014d\t%s\n' "$((10#$key))" "$file"
    done | sort -r | cut -f2-
  else
    echo "$backup"
  fi
}

# 1. What must be there, all of it at once.
missing=()
for tool in dotnet curl tar; do command -v "$tool" > /dev/null || missing+=("$tool"); done
if command -v dotnet > /dev/null; then
  dotnet --list-runtimes | grep -q '^Microsoft.AspNetCore.App 10\.' || missing+=("the ASP.NET Core 10 runtime (apt install aspnetcore-runtime-10.0)")
  if [ -d "$from/Server/src" ]; then
    dotnet --list-sdks | grep -q '^10\.' || missing+=("the .NET 10 SDK, to build a release from a checkout; or give the tarball of publish.sh")
    command -v git > /dev/null || missing+=("git, which names a release built from a checkout; or give the tarball of publish.sh")
  fi
fi
[ -e "$from" ] || missing+=("the release $from")
if [ ! -e "$backup" ]; then missing+=("the backup $backup")
elif [ -z "$(candidates)" ]; then missing+=("a backup: no *.db in $backup")
else
  # The backup copied beside the database, the restore's own copy, and the replaced database kept: none of it may stop half way.
  big=$(candidates | while IFS= read -r file; do stat -c %s "$file"; done | sort -n | tail -1)
  old=0; [ -f "$db" ] && old=$(stat -c %s "$db")
  place=$data; while [ ! -d "$place" ]; do place=$(dirname "$place"); done
  free=$(df -Pk "$place" | awk 'NR == 2 { print $4 }')
  need=$(((2 * big + old) / 1024 + 65536))
  [ "$free" -ge "$need" ] || missing+=("room on the disk: $((need / 1024)) MB in $data, and $((free / 1024)) are free")
fi
if [ -z "$here" ]; then
  if ! command -v systemctl > /dev/null; then missing+=("systemd (or --here FOLDER, for a trial on this computer)")
  elif command -v curl > /dev/null && answers && ! systemctl is-active --quiet cryptforge-arena; then
    missing+=("the server's port: something that is not cryptforge-arena answers on 127.0.0.1:$port (a trial of --here left running?)")
  fi
  [ -n "$root" ] || [ "$(id -u)" = "0" ] || missing+=("root (sudo)")
elif command -v curl > /dev/null && answers; then
  missing+=("a free port: something answers on 127.0.0.1:$port (--port N, or stop the trial before this one)")
fi
if [ ${#missing[@]} -gt 0 ]; then
  echo "missing:" >&2; printf '  %s\n' "${missing[@]}" >&2
  exit 1
fi

# 2. The release.
work=$(mktemp -d); ran=(); back=""; stands=$(stat -c '%i %s %Y' "$db" 2> /dev/null || true)
# What ran before this must not stay down for a bad backup: until the new database is in place its own is untouched. The timers too:
# without them no alarm says that anything is wrong.
end() {
  rm -rf "$work" "$data/coming-back.db" "$data/coming-back.db-wal" "$data/coming-back.db-shm"
  [ -z "$back" ] && [ ${#ran[@]} -gt 0 ] || return 0
  if [ "$(stat -c '%i %s %Y' "$db" 2> /dev/null || true)" != "$stands" ]; then
    echo "$db is no longer the database the server ran on, and nothing is started on it. The one it ran on is kept beside it: the newest $db.before-restore*" >&2
    return 0
  fi
  rm -f "$db.restoring"
  echo "what ran before is started again on its own database: ${ran[*]}" >&2
  systemctl start "${ran[@]}" || true
}
trap end EXIT
tarball=$from
if [ -d "$from/Server/src" ]; then
  say "building the release"
  bash "$from/Server/deploy/publish.sh" "$work" > "$work/build.log" 2>&1 || { tail -20 "$work/build.log" >&2; fail "no release could be built from $from"; }
  tarball=$(tail -1 "$work/build.log")
fi
if [ -f "$tarball" ]; then
  mkdir -p "$base/releases"
  release=$base/releases/$(basename "$tarball" .tar.gz)
  tar --no-same-owner -C "$base/releases" -xzf "$tarball"
else
  release=$(cd "$from" && pwd)
  [ -f "$release/Cryptforge.Server.Host.dll" ] || fail "$release holds no Cryptforge.Server.Host.dll"
  # The service's user sees neither root's home nor /tmp: the release goes where the units look for it.
  if [ -z "$here" ] && [ "$(dirname "$release")" != "$base/releases" ]; then
    place=$base/releases/$(basename "$release")
    mkdir -p "$place"; cp -R "$release/." "$place/"; release=$place
  fi
fi
host=$release/Cryptforge.Server.Host.dll
[ -f "$host" ] || fail "$release holds no Cryptforge.Server.Host.dll"
[ -n "$here" ] || chmod -R a+rX "$release"
say "the release: $(cat "$release/COMMIT" 2>/dev/null || basename "$release")"

# 3. The machine's own: only what is not there yet, so that what was changed by hand stays; and it is said.
own() {   # own FROM TO [install's words]: put there, or left as it is
  local new=$1 at=$2; shift 2
  if [ ! -f "$at" ]; then install "$@" "$new" "$at"
  elif ! cmp -s "$new" "$at"; then say "left as it is, though the release has another: $at"
  fi
}
previous=""
if [ -z "$here" ]; then
  id cryptforge > /dev/null 2>&1 || useradd --system --user-group --home /var/lib/cryptforge --shell /usr/sbin/nologin cryptforge
  for folder in "$root/var/lib/cryptforge" "$root/var/lib/cryptforge/backups" "$data"; do
    [ -d "$folder" ] || install -d -o cryptforge -g cryptforge -m 700 "$folder"
  done
  install -d -m 755 "$base/bin" "$config" "$root/etc/systemd/system" "$root/etc/systemd/journald.conf.d"
  install -m 755 "$release"/arena-*.sh "$base/bin/"
  own "$release/machine/arena.env" "$config/arena.env" -o root -g cryptforge -m 640
  for unit in "$release"/machine/cryptforge-*; do own "$unit" "$root/etc/systemd/system/$(basename "$unit")" -m 644; done
  own "$release/machine/journald-cryptforge.conf" "$root/etc/systemd/journald.conf.d/cryptforge.conf" -m 644
  systemctl daemon-reload
  [ -e "$base/current" ] && previous=$(readlink -f "$base/current")
  for unit in "${units[@]}"; do if systemctl is-active --quiet "$unit"; then ran+=("$unit"); fi; done
  # The watch and the daily backup must not meet a database that is being put back.
  systemctl stop cryptforge-arena-watch.timer cryptforge-arena-backup.timer cryptforge-arena 2>/dev/null || true
  # What answers now is not the service, and would answer for it at the end.
  if answers; then fail "the service is stopped and something still answers on 127.0.0.1:$port: stop that first"; fi
  as() { sudo -u cryptforge HOME=/var/lib/cryptforge "$@"; }
else
  mkdir -p "$data"; chmod 700 "$data" 2>/dev/null || true
  as() { "$@"; }
fi

# 4. The database: the newest backup the server can read. One that is torn is named and the one before it taken.
restored=""; kept=""
while IFS= read -r file; do
  # The service's user may not be able to read the folder it lies in (a stick, root's home): a copy in his own.
  copy=$data/coming-back.db
  cp "$file" "$copy"
  [ -n "$here" ] || chown cryptforge:cryptforge "$copy"
  flags=(); [ -f "$db" ] || flags=(--create)
  if said=$(as dotnet "$host" admin restore "$copy" ${flags[@]+"${flags[@]}"} --db "$db" 2>&1); then
    rm -f "$copy" "$copy"-wal "$copy"-shm
    restored=$file
    kept=$(printf '%s\n' "$said" | sed -n 's/^the replaced database is kept as \(.*\); it holds.*/\1/p')
    say "the backup: $(basename "$file"), $(du -m "$file" | cut -f1) MB"
    printf '%s\n' "$said" | sed 's/^/        /'
    break
  fi
  rm -f "$copy" "$copy"-wal "$copy"-shm
  echo "        not this one: $(basename "$file"): $(printf '%s' "$said" | tail -1)" >&2
  # Two refusals are not the backup's fault, and the one before it would only lose days: a server still running, and a release too old.
  case $said in
    *"open in another process"*) fail "the server is still running on $db: stop it first" ;;
    *"newer than this server's"*) fail "the release $(basename "$release") is older than the newest backup and cannot read it: give the release that ran last, or a later one" ;;
  esac
done < <(candidates)
[ -n "$restored" ] || fail "none of the backups could be put back"
back=yes

# 5. The start, and the proof: it answers, and it has the players of the backup.
if [ -z "$here" ]; then
  ln -sfn "$release" "$base/current"
  systemctl reset-failed cryptforge-arena 2>/dev/null || true
  systemctl enable --now "${units[@]}" || true
else
  # exec: the number kept is the server's own, not that of a shell around it.
  (cd "$release" && exec env ASPNETCORE_ENVIRONMENT=Production ASPNETCORE_URLS="http://127.0.0.1:$port" Server__Rules=release Server__Logging=json \
    Server__Database="$(cygpath -m "$db" 2>/dev/null || echo "$db")" dotnet Cryptforge.Server.Host.dll > "$here/server.log" 2>&1 < /dev/null) &
  echo $! > "$here/server.pid"
  disown
fi
wait_s=${ARENA_WAIT:-$((60 + $(stat -c %s "$db") / 40000000))}   # only the tests set ARENA_WAIT
for _ in $(seq 1 $((wait_s * 5))); do
  curl -fsS --max-time 2 "http://127.0.0.1:$port/readyz" > /dev/null 2>&1 && ready=1 && break
  sleep .2
done
if [ -z "${ready:-}" ]; then
  if [ -n "$here" ]; then tail -20 "$here/server.log" >&2; else journalctl -u cryptforge-arena -n 30 --no-pager >&2 || true; fi
  if [ -n "$previous" ]; then
    echo "The way back to what ran before:" >&2
    echo "  systemctl stop cryptforge-arena; ln -sfn $previous $base/current" >&2
    [ -z "$kept" ] || echo "  sudo -u cryptforge dotnet $previous/Cryptforge.Server.Host.dll admin restore $kept --db $db" >&2
    echo "  systemctl reset-failed cryptforge-arena; systemctl start cryptforge-arena" >&2
  fi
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
