#!/bin/sh
set -eu
while true; do
    status=healthy
    if ! pg_isready -q -t 3; then status=db_down
    elif ! wget -q -T 5 -O /dev/null http://api:8080/health; then status=api_down
    elif ! sh /ops/backup.sh check; then status=backup_missing_or_stale
    fi
    echo "$(date -u +%FT%TZ) $status"
    echo "$status" >/tmp/status
    sleep 30
done
