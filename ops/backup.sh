#!/bin/sh
set -eu
umask 077
cd /backups
latest() {
    ls -1t libero-*.dump 2>/dev/null | head -1
}
fresh() {
    file=$(latest)
    test -n "$file" && test -s "$file" &&
        test "$(($(date +%s) - $(stat -c %Y "$file")))" -lt "$1"
}
dump() {
    name=libero-$(date -u +%Y%m%dT%H%M%SZ).dump
    temp=".$name.$$.tmp"
    trap 'rm -f "$temp"' EXIT
    pg_dump -Fc -f "$temp"
    pg_restore -l "$temp" >/dev/null
    mv "$temp" "$name"
    echo "Backup completed: $name"
    ls -1t libero-*.dump | tail -n +15 | while read -r old; do rm -f "$old"; done
}
case "${1:-run}" in
    check) fresh 90000 ;;
    now) dump ;;
    run)
        while true; do
            if ! fresh 86400; then
                sh "$0" now || echo "ERROR backup failed, retrying in 5 minutes" >&2
            fi
            sleep 300
        done ;;
    *) exit 2 ;;
esac
