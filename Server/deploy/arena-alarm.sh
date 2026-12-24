#!/usr/bin/env bash
# /opt/cryptforge/bin/arena-alarm.sh <unit> - raised by OnFailure (cryptforge-alarm@.service; Server/deploy/README.md).
set -euo pipefail

unit=${1:?the failed unit}
lines=$(journalctl -u "$unit" -n 20 --no-pager -o cat 2>/dev/null || true)
host=$(hostname)
logger -p daemon.crit -t cryptforge-alarm "$unit failed on $host: $(echo "$lines" | grep 'ALARM' | head -5 | tr '\n' ' ')"

if [ -n "${ALARM_URL:-}" ]; then
  text=$(printf '%s failed on %s\n%s' "$unit" "$host" "$lines" | head -c 1500 | sed 's/\\/\\\\/g; s/"/\\"/g' | awk '{printf "%s\\n", $0}')
  curl -fsS --max-time 10 -H 'Content-Type: application/json' -d "{\"text\":\"$text\"}" "$ALARM_URL" > /dev/null
fi
