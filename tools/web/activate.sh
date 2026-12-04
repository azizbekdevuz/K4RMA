#!/usr/bin/env bash
set -euo pipefail

# Usage on trainium.shop: sudo bash activate.sh <incoming-directory> <site-release>
incoming=$(realpath "$1")
site_release=$2
root=/var/www/k4rma
vhost=/etc/nginx/sites-available/trainium
location=/etc/nginx/snippets/k4rma.conf
encoding=/etc/nginx/conf.d/k4rma-encoding.conf

[[ "$incoming" == /home/ubuntu/k4rma-incoming/* && -d "$incoming" ]]
[[ "$site_release" =~ ^[a-zA-Z0-9-]+$ ]]
test -s "$incoming/site/play/build.json"
test -s "$incoming/nginx-location.conf"
test -s "$incoming/nginx-encoding.conf"
game_release=$(basename "$(find "$incoming/game-builds" -mindepth 1 -maxdepth 1 -type d -print -quit)")
[[ "$game_release" =~ ^[a-f0-9]{16}$ ]]
grep -Fq "../game-builds/$game_release/" "$incoming/site/play/build.json"
test -f "$vhost"
install -d -m 0755 "$root/game-builds" "$root/sites"
if [[ ! -d "$root/game-builds/$game_release" ]]; then
    cp -a "$incoming/game-builds/$game_release" "$root/game-builds/$game_release"
fi
test ! -e "$root/sites/$site_release"
install -d -m 0755 "$root/sites/$site_release"
cp -a "$incoming/site/." "$root/sites/$site_release/"
chmod -R a+rX "$root/sites/$site_release" "$root/game-builds/$game_release"

snapshot=$(mktemp -d)
cp "$vhost" "$snapshot/vhost"
for config in "$location" "$encoding"; do
    if [[ -f "$config" ]]; then cp "$config" "$snapshot/$(basename "$config")"; fi
done
previous=$(readlink "$root/current" || true)

switch_site() {
    ln -s "$1" "$root/.current-$$"
    mv -Tf "$root/.current-$$" "$root/current"
}

restore_config() {
    cp "$snapshot/vhost" "$vhost"
    for config in "$location" "$encoding"; do
        if [[ -f "$snapshot/$(basename "$config")" ]]; then
            cp "$snapshot/$(basename "$config")" "$config"
        else
            rm -f -- "$config"
        fi
    done
    if [[ -n "$previous" ]]; then switch_site "$previous"; else rm -f -- "$root/current"; fi
}
trap 'restore_config' ERR
install -m 0644 "$incoming/nginx-location.conf" "$location"
install -m 0644 "$incoming/nginx-encoding.conf" "$encoding"
if ! grep -Fq "include $location;" "$vhost"; then
    python3 - "$vhost" "$location" <<'PY'
from pathlib import Path
import sys
p = Path(sys.argv[1])
target = "  server_name trainium.shop www.trainium.shop;"
source = p.read_text()
if source.count(target) != 2:
    raise SystemExit("Unexpected trainium.shop configuration")
p.write_text(source.replace(target, target + f"\n  include {sys.argv[2]};", 1))
PY
fi
nginx -t
switch_site "$root/sites/$site_release"
systemctl reload nginx
trap - ERR
rm -f -- "$snapshot/vhost" "$snapshot/k4rma.conf" "$snapshot/k4rma-encoding.conf"
rmdir "$snapshot"
printf '%s\n' "https://trainium.shop/k4rma/"
