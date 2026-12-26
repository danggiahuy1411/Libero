#!/bin/sh
# Run from a checkout on the target Linux host.
set -eu
cd "$(dirname "$0")/.."
test -s .env.release || { echo "Missing .env.release" >&2; exit 1; }
test -s secrets/rclone.conf && test -s secrets/smtp.conf || { echo "Missing secrets" >&2; exit 1; }
chmod 700 secrets
chmod 600 secrets/*.conf .env.release
grep -Eq '^url[[:space:]]*=[[:space:]]*"?smtps://' secrets/smtp.conf ||
    { echo "Configure SMTP over TLS (smtps://)" >&2; exit 1; }
grep -Eq '^LIBERO_DOMAIN=[a-zA-Z0-9.-]+[.][a-zA-Z]{2,}$' .env.release ||
    { echo "Set LIBERO_DOMAIN to a DNS hostname" >&2; exit 1; }
export LIBERO_SECRET_DIR=./secrets
LIBERO_ALERT_UID=$(id -u)
export LIBERO_ALERT_UID
stack() {
    docker compose --env-file .env.release -f compose.release.yaml -f compose.public.yaml "$@"
}
stack config --quiet
stack up --build -d --wait --wait-timeout 300
stack exec -T alerts sh -c 'curl --fail --silent --show-error --retry 8 --retry-all-errors --max-time 10 "https://$PUBLIC_HOST/health"'
stack ps
