#!/bin/sh
set -eu
umask 077
export RCLONE_CONFIG=/run/secrets/rclone
if ! awk '/^\[/ {vault=($0=="[vault]")} vault && /^type[[:space:]]*=[[:space:]]*crypt[[:space:]]*$/ {ok=1} END {exit !ok}' "$RCLONE_CONFIG"; then
    echo 'Expected an encrypted vault remote' >&2
    exit 1
fi
cd /backups
sync_files() {
    for file in libero-????????T??????Z.dump; do
        test -s "$file" || continue
        test -f "/state/$file.ok" && continue
        rclone copyto --immutable "$file" "vault:libero/$file" || return 1
        rclone check --download --one-way --include "/$file" . vault:libero || return 1
        touch "/state/$file.ok"
        echo "Verified encrypted backup: $file"
    done
    for mark in /state/*.dump.ok; do
        test -f "$mark" || continue
        name=${mark##*/}
        test -e "${name%.ok}" || rm -f "$mark"
    done
    latest=$(ls -t libero-????????T??????Z.dump | head -1)
    test -n "$latest" && test -f "/state/$latest.ok"
}
while true; do
    if sync_files; then echo healthy >/state/offsite
    else echo offsite_failed >/state/offsite; fi
    chmod 644 /state/offsite
    sleep 300
done
