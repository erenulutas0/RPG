#!/usr/bin/env bash
# /opt/cryptforge/bin/arena-backup.sh - the daily backup, run by cryptforge-arena-backup.timer (Server/deploy/README.md).
# 1. An online, consistent, checked backup beside the running server (admin backup).
# 2. Backups older than KEEP_DAYS deleted, the daily ones and those taken before an update (a deleted player stays in a
#    backup until it rotates: PRIVACY.md). `find -mtime +N` keeps N+1 days, so the folder holds about KEEP_DAYS + 2 copies:
#    size the disk for them (Server/deploy/README.md).
# 3. On Sundays, the newest backup restored into a scratch database and read (admin restore --create, admin stats):
#    a backup that cannot be restored is found within a week, not on the day it is needed.
# 4. A copy off the machine, when BACKUP_COPY names a command (none by default: no account is opened here).
set -euo pipefail

BACKUPS=${BACKUPS:-/var/lib/cryptforge/backups}
KEEP_DAYS=${KEEP_DAYS:-3}
KEEP_LEAST=${KEEP_LEAST:-3}
HOST_DLL=${HOST_DLL:-/opt/cryptforge/current/Cryptforge.Server.Host.dll}
BACKUP_COPY=${BACKUP_COPY:-}

mkdir -p "$BACKUPS"
file="$BACKUPS/arena-$(date -u +%Y-%m-%d).db"
dotnet "$HOST_DLL" admin backup "$file"

# By age, and never the newest KEEP_LEAST: under a clock that jumped ahead every older copy looks old enough to go.
find "$BACKUPS" -maxdepth 1 \( -name 'arena-*.db' -o -name 'before-*.db' \) -type f -printf '%T@ %p\n' | sort -rn | tail -n +$((KEEP_LEAST + 1)) |
  cut -d' ' -f2- | while IFS= read -r old; do find "$old" -mtime +"$KEEP_DAYS" -delete; done

if [ "$(date -u +%u)" = "7" ] || [ "${RESTORE_CHECK:-}" = "1" ]; then
  scratch="$BACKUPS/restore-check"
  rm -rf "$scratch"
  mkdir -p "$scratch"
  dotnet "$HOST_DLL" admin restore "$file" --create --db "$scratch/arena.db"
  dotnet "$HOST_DLL" admin stats --db "$scratch/arena.db"
  rm -rf "$scratch"
fi

if [ -n "$BACKUP_COPY" ]; then
  $BACKUP_COPY "$file"
fi
echo "backup: $file"
