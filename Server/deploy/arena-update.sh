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
mkdir -p "$releases" "$backups" "$base/bin"

before="$backups/before-$name-$(date -u +%Y%m%dT%H%M%SZ).db"
if [ -n "$previous" ]; then
  sudo -u cryptforge dotnet "$previous/Cryptforge.Server.Host.dll" admin backup "$before" --db "$db"
fi

tar -C "$releases" -xzf "$tarball"
install -m 755 "$releases/$name/"*.sh "$base/bin/"

systemctl stop cryptforge-arena
ln -sfn "$releases/$name" "$base/current"
systemctl start cryptforge-arena

for _ in $(seq 1 60); do
  if curl -fsS --max-time 2 http://127.0.0.1:5080/readyz > /dev/null 2>&1; then
    echo "updated to $name; the backup before it: $before"
    exit 0
  fi
  sleep 1
done

echo "$name is not ready after 60 s; going back to $previous" >&2
journalctl -u cryptforge-arena -n 30 --no-pager >&2 || true
systemctl stop cryptforge-arena || true
if [ -n "$previous" ]; then
  ln -sfn "$previous" "$base/current"
  systemctl start cryptforge-arena
  echo "If the old build refuses the database (a schema newer than its own), stop it and restore the backup taken first:" >&2
  echo "  sudo -u cryptforge dotnet $previous/Cryptforge.Server.Host.dll admin restore $before --db $db" >&2
fi
exit 1
