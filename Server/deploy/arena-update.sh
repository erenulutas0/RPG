#!/usr/bin/env bash
# /opt/cryptforge/bin/arena-update.sh <arena-COMMIT.tar.gz> - an update on the machine, as root (Server/deploy/README.md;
# Server/README.md, "Updating the server"). Each release keeps its own folder; /opt/cryptforge/current points at one.
#   1. back up (admin backup with the running build);
#   2. unpack the new release beside the old;
#   3. stop gracefully (SIGTERM: requests in flight finish, the WAL is folded);
#   4. point current at the new release and start it (it migrates the schema forward, or refuses before writing a byte);
#   5. wait for /readyz; if it never comes, point current back and start the old build. An old build refuses a schema the
#      new one migrated: then the message says which backup to restore.
set -euo pipefail

tarball=${1:?the release tarball made by publish.sh}
base=/opt/cryptforge
releases=$base/releases
backups=/var/lib/cryptforge/backups
name=$(basename "$tarball" .tar.gz)
db=$(grep '^Server__Database=' /etc/cryptforge/arena.env | cut -d= -f2)

previous=""
[ -e "$base/current" ] && previous=$(readlink -f "$base/current")
mkdir -p "$releases" "$base/bin"
# The backups' folder is the service user's: made here as root, the daily backup could not write it (task 99's review).
install -d -o cryptforge -g cryptforge -m 700 "$backups"

before="$backups/before-$name-$(date -u +%Y%m%dT%H%M%SZ).db"
if [ -n "$previous" ]; then
  sudo -u cryptforge HOME=/var/lib/cryptforge dotnet "$previous/Cryptforge.Server.Host.dll" admin backup "$before" --db "$db"
fi

# Root owns the release whoever built it (tar as root keeps the archive's owners otherwise).
tar --no-same-owner -C "$releases" -xzf "$tarball"
install -m 755 "$releases/$name/"arena-*.sh "$base/bin/"

# A build that refused to start several times leaves the unit at its start limit, which refuses a start by hand too:
# reset it before each start (task 99's review).
start() { systemctl reset-failed cryptforge-arena 2>/dev/null || true; systemctl start cryptforge-arena; }

systemctl stop cryptforge-arena
ln -sfn "$releases/$name" "$base/current"
start || true

# The start reads every page of the database before it answers: a minute, and as long again as the file needs at 40 MB a second.
wait_s=$((60 + $(stat -c %s "$db" 2>/dev/null || echo 0) / 40000000))
for _ in $(seq 1 "$wait_s"); do
  if curl -fsS --max-time 2 http://127.0.0.1:5080/readyz > /dev/null 2>&1; then
    echo "updated to $name; the backup before it: $before"
    exit 0
  fi
  sleep 1
done

echo "$name is not ready after $wait_s s; going back to $previous" >&2
journalctl -u cryptforge-arena -n 30 --no-pager >&2 || true
systemctl stop cryptforge-arena || true
if [ -n "$previous" ]; then
  ln -sfn "$previous" "$base/current"
  start || echo "The old build did not start either: see journalctl -u cryptforge-arena." >&2
  echo "If the old build refuses the database (a schema newer than its own), stop it and restore the backup taken first:" >&2
  echo "  sudo -u cryptforge dotnet $previous/Cryptforge.Server.Host.dll admin restore $before --db $db" >&2
fi
exit 1
