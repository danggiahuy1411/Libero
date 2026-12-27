#!/bin/sh
# Install outside the checkout as the forced command for the deployment key.
set -eu
umask 077
sha=${SSH_ORIGINAL_COMMAND#deploy }
test "$SSH_ORIGINAL_COMMAND" = "deploy $sha" && test "${#sha}" = 40 || exit 64
case "$sha" in *[!a-f0-9]*) exit 64 ;; esac
cd /srv/libero
exec 9>.git/deploy.lock
flock -n 9 || exit 75
test -z "$(git status --porcelain)" || { echo 'Dirty checkout' >&2; exit 1; }
git fetch --no-tags origin refs/heads/huong
test "$(git rev-parse FETCH_HEAD)" = "$sha" || { echo 'Stale revision' >&2; exit 1; }
previous=$(git rev-parse HEAD)
git merge-base --is-ancestor "$previous" "$sha"
test -s .env.release && test -s secrets/rclone.conf && test -s secrets/smtp.conf || exit 78
stack() {
    docker compose --env-file .env.release -f compose.release.yaml -f compose.public.yaml "$@"
}
# Automated delivery is for an already bootstrapped installation.
stack exec -T backup sh /ops/backup.sh now
printf '%s\n' "$previous" > .git/previous-release
git checkout --detach "$sha"
sh ops/deploy.sh
printf '%s\n' "$sha" > .git/active-release
