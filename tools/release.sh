#!/usr/bin/env bash
# Package a committed tree in isolation so optional local IRs and old builds stay local.
set -euo pipefail
cd "$(dirname "$0")/.."
ref="${1:-HEAD}"
stage=$(mktemp -d)
trap 'rm -rf "$stage"' EXIT
git archive "$ref" | tar -x -C "$stage"
version=$(sed -n 's/.*<Version>\(.*\)<\/Version>.*/\1/p' "$stage/Directory.Build.props")
[[ "$version" =~ ^[0-9]+\.[0-9]+\.[0-9]+$ ]]
out="$PWD/dist/releases/v$version"
mkdir -p "$out"
cd "$stage"
export FREDDIE_SKIP_ZIP=1
for rid in linux-x64 win-x64 win-arm64 osx-arm64 osx-x64; do
    ./publish.sh "$rid"
    name="Freddie-$version-$rid"
    root="$stage/package/$name"
    mkdir -p "$root"
    mv "dist/$rid"/* "$root/"
    cp GETTING-STARTED.txt THIRD-PARTY-NOTICES.txt "$root/"
    case "$rid" in
        linux-*) test -x "$root/Freddie" ;;
        win-*) test -s "$root/Freddie.exe" && test -s "$root/portaudio.dll" || exit 1 ;;
        osx-*) test -x "$root/Freddie.app/Contents/MacOS/Freddie" ;;
    esac
    (cd package && zip -q -X -r - "$name") > "$out/$name.zip.tmp"
    unzip -tq "$out/$name.zip.tmp"
    mv "$out/$name.zip.tmp" "$out/$name.zip"
done
(cd "$out" && sha256sum Freddie-"$version"-*.zip > SHA256SUMS.txt)
