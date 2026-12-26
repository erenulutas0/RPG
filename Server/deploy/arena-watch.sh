#!/usr/bin/env bash
# /opt/cryptforge/bin/arena-watch.sh - the alarms, run every five minutes by cryptforge-arena-watch.timer
# (Server/deploy/README.md). Each check that fails prints one line; any failure exits 1, and the service's OnFailure
# raises the alarm (cryptforge-alarm@.service). Nothing here restarts the server: /healthz is for that (systemd's
# Restart=on-failure), and restarting on /readyz would turn a busy disk into an outage (Server/README.md).
set -euo pipefail

APP=${APP:-http://127.0.0.1:5080}
METRICS=${METRICS:-http://127.0.0.1:${Server__MetricsPort:-9180}}
DATA=${DATA:-/var/lib/cryptforge}
BACKUPS=${BACKUPS:-/var/lib/cryptforge/backups}
MIN_FREE_PERCENT=${MIN_FREE_PERCENT:-15}
MAX_BACKUP_HOURS=${MAX_BACKUP_HOURS:-26}
CERT_NAME=${CERT_NAME:-}
MIN_CERT_DAYS=${MIN_CERT_DAYS:-14}

failed=0
fail() { echo "ALARM: $*"; failed=1; }

# The server lives and answers.
curl -fsS --max-time 5 "$APP/healthz" > /dev/null || fail "/healthz does not answer"
curl -fsS --max-time 5 "$APP/readyz" > /dev/null || fail "/readyz is not ready (busy disk, or a stop has begun)"

# The disk: the database grows about 3.1 KB a fight (Server/README.md, 4.5 million fights).
used=$(df --output=pcent "$DATA" | tail -1 | tr -dc '0-9')
[ $((100 - used)) -ge "$MIN_FREE_PERCENT" ] || fail "only $((100 - used)) % of the disk is free under $DATA"

# The server's own counters (/metricz, counted since the start): its ceiling refuses uploads and new accounts with
# storage_full (Server:Limits:MaxDatabaseMb, 20,480 by default; new accounts already past 90 % of it); a job that failed
# (retention, the league closer) counts in job_failures.
# The counters run from the server's start, so the watch keeps the last ones it read (STATE) and alarms on a rise, not
# every five minutes after one failure (task 99's review).
number() { echo "$1" | grep -o "\"$2\":[0-9.]*" | cut -d: -f2 | cut -d. -f1 || true; }
STATE=${STATE:-/var/lib/cryptforge/watch.state}
if metrics=$(curl -fsS --max-time 5 "$METRICS/metricz" 2>/dev/null); then
  ceiling=${Server__Limits__MaxDatabaseMb:-20480}
  mb=$(number "$metrics" database_mb)
  [ "${mb:-0}" -lt $((ceiling * 85 / 100)) ] || fail "the database is ${mb} MB, past 85 % of its ceiling of $ceiling MB"
  full=$(number "$metrics" storage_full); jobs=$(number "$metrics" job_failures)
  started=$(number "$metrics" started)
  last_full=0; last_jobs=0; last_started=0
  read -r last_full last_jobs last_started < "$STATE" 2>/dev/null || true
  # A restart sets the counters back to 0. The process's own start tells one from the next: a job that fails at every start
  # counts 1 each time, and "still 1" would hide it.
  if [ "${started:-0}" != "${last_started:-0}" ]; then last_full=0; last_jobs=0; fi
  [ "${full:-0}" -le "${last_full:-0}" ] || fail "uploads or new accounts were refused as storage_full ($((full - last_full)) since the last watch)"
  [ "${jobs:-0}" -le "${last_jobs:-0}" ] || fail "a job (retention or the league closer) failed; see the journal"
  echo "${full:-0} ${jobs:-0} ${started:-0}" > "$STATE" 2>/dev/null || true
else
  fail "/metricz does not answer on its loopback port"
fi

# The newest backup is less than a day and a bit old.
newest=$(find "$BACKUPS" -maxdepth 1 -name 'arena-*.db' -type f -printf '%T@\n' 2>/dev/null | sort -n | tail -1 || true)
if [ -z "$newest" ]; then
  fail "no backup in $BACKUPS"
elif [ $(( $(date +%s) - ${newest%.*} )) -gt $((MAX_BACKUP_HOURS * 3600)) ]; then
  fail "the newest backup is older than $MAX_BACKUP_HOURS hours"
fi

# The clock: the arena's days, weeks, seasons and retention read it.
[ "$(timedatectl show -p NTPSynchronized --value 2>/dev/null)" = "yes" ] || fail "the clock is not synchronised (NTP)"

# The certificate, when a name is given: Caddy renews it about 30 days before it ends; fewer than 14 left means it failed.
if [ -n "$CERT_NAME" ]; then
  end=$(echo | openssl s_client -servername "$CERT_NAME" -connect "$CERT_NAME:443" 2>/dev/null | openssl x509 -noout -enddate 2>/dev/null | cut -d= -f2 || true)
  if [ -z "$end" ]; then
    fail "no certificate read from $CERT_NAME:443"
  elif [ $(( ($(date -d "$end" +%s) - $(date +%s)) / 86400 )) -lt "$MIN_CERT_DAYS" ]; then
    fail "the certificate of $CERT_NAME ends in under $MIN_CERT_DAYS days"
  fi
fi

exit "$failed"
