#!/bin/sh
set -eu
last=healthy
for i in $(seq 1 12); do
    if [ -s /monitor/status ] && [ -s /state/offsite ]; then break; fi
    sleep 5
done
while true; do
    status=$(cat /monitor/status 2>/dev/null || echo monitor_down)
    if [ "$(($(date +%s) - $(stat -c %Y /monitor/status 2>/dev/null || echo 0)))" -ge 90 ]; then
        status=monitor_down
    elif [ "$status" = healthy ]; then
        status=$(cat /state/offsite 2>/dev/null || echo offsite_pending)
        if [ "$(($(date +%s) - $(stat -c %Y /state/offsite 2>/dev/null || echo 0)))" -gt 900 ]; then status=offsite_stale; fi
    fi
    if [ "$status" = healthy ] && [ "$PUBLIC_HOST" != localhost ]; then
        curl -fsS --max-time 8 "https://$PUBLIC_HOST/health" >/dev/null || status=https_down
    fi
    if [ "$status" != "$last" ]; then
        printf 'From: %s\r\nTo: %s\r\nSubject: Libero %s\r\n\r\n%s UTC: %s -> %s\r\n' "$MAIL_FROM" "$MAIL_TO" "$status" "$(date -u +%FT%T)" "$last" "$status" >/tmp/message
        if curl -fsS --max-time 20 --config /run/secrets/smtp --mail-from "$MAIL_FROM" --mail-rcpt "$MAIL_TO" --upload-file /tmp/message; then
            echo "Sent: $status"
            last=$status
        else
            echo "Delivery failed, retrying" >&2
            rm -f /tmp/delivery
            sleep 30
            continue
        fi
    fi
    touch /tmp/delivery
    sleep 10
done
