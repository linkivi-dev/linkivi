#!/bin/bash
# Construit le paquet du player Raspberry Pi (ADR 0028) : ./build.sh 1.0.42 → dist/linkivi-player_1.0.42_all.deb
set -euo pipefail
version=${1:-}
if [[ ! $version =~ ^[0-9]+\.[0-9]+\.[0-9]+$ ]]; then
  echo "usage : ./build.sh <version, par exemple 1.0.42>" >&2
  exit 2
fi
here=$(cd "$(dirname "$0")" && pwd)
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
cp -a "$here/package" "$work/root"
sed -i "s/@@VERSION@@/$version/" "$work/root/DEBIAN/control"
echo "$version" >"$work/root/usr/share/linkivi/version"
chmod 755 "$work/root/DEBIAN" "$work/root/DEBIAN/postinst" "$work/root/DEBIAN/prerm" "$work/root/DEBIAN/postrm" \
  "$work/root/usr/bin/linkivi-player" "$work/root/usr/lib/linkivi/kiosk" "$work/root/usr/lib/linkivi/network" "$work/root/usr/lib/linkivi/setup"
mkdir -p "$here/dist"
dpkg-deb --root-owner-group --build "$work/root" "$here/dist/linkivi-player_${version}_all.deb" >/dev/null
echo "$here/dist/linkivi-player_${version}_all.deb"
