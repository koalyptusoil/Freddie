#!/usr/bin/env bash
# Run once from Freddie's final location to add a per-user Linux menu entry.
set -euo pipefail
dir="$(cd -- "$(dirname -- "$0")" && pwd -P)"
data="${XDG_DATA_HOME:-$HOME/.local/share}"
if [[ ! -x "$dir/Freddie" || ! -f "$dir/Freddie.png" ]]; then
    echo "Run this script from the published Freddie folder." >&2
    exit 1
fi
# A desktop entry unescapes backslashes before parsing its quoted Exec field.
exe="$(printf '%s' "$dir/Freddie" | sed 's/[\\"$`]/\\&/g; s/\\/\\\\/g; s/%/%%/g')"
icons="$data/icons/hicolor/256x256/apps"
mkdir -p "$data/applications" "$icons"
install -m644 "$dir/Freddie.png" "$icons/local.freddie.bassamp.png"
cat > "$data/applications/local.freddie.bassamp.desktop" <<ENTRY
[Desktop Entry]
Type=Application
Name=Freddie
GenericName=Bass amplifier
Exec="$exe"
Icon=local.freddie.bassamp
StartupWMClass=Freddie
Terminal=false
Categories=AudioVideo;Audio;Music;
ENTRY
