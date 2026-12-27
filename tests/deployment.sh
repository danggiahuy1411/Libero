#!/bin/sh
# Exercise the forced command against a temporary Git remote and a stub backup service.
set -eu
tmp=$(mktemp -d)
trap 'rm -rf "$tmp"' EXIT
sed 's|^cd /srv/libero$|cd "$LAB/site"|' ops/receive.sh > "$tmp/receive.sh"
export LAB="$tmp"
git init -q -b huong "$tmp/origin"
cd "$tmp/origin"
git config user.email ci@example.invalid
git config user.name CI
printf '.env.release\nsecrets/\n' > .gitignore
mkdir ops
echo 'echo ready > .git/result' > ops/deploy.sh
git add .
git commit -qm initial
old=$(git rev-parse HEAD)
git clone -q . "$tmp/site"
git commit --allow-empty -qm next
new=$(git rev-parse HEAD)
cd "$tmp/site"
mkdir secrets
for path in secrets/rclone.conf secrets/smtp.conf .env.release; do echo test > "$path"; done
printf '#!/bin/sh\nexit "${BACKUP_RESULT:-0}"\n' > "$tmp/docker"
chmod +x "$tmp/docker"
export PATH="$tmp:$PATH"
reject() {
    if SSH_ORIGINAL_COMMAND="$1" sh "$tmp/receive.sh"; then exit 1; fi
    test "$(git rev-parse HEAD)" = "$old"
    test ! -e .git/result
}
reject 'deploy bad'
reject "deploy $old"
touch pending
reject "deploy $new"
rm pending
export BACKUP_RESULT=1
reject "deploy $new"
export BACKUP_RESULT=0
for attempt in 1 2; do
    SSH_ORIGINAL_COMMAND="deploy $new" sh "$tmp/receive.sh"
    test "$(cat .git/result)" = ready
    test "$(cat .git/active-release)" = "$new"
    test "$(cat .git/previous-release)" = "$old"
done
echo 'PASS deployment validation, backup failure, update and retry'
