#!/usr/bin/env bash
set -euo pipefail
cd -- "$(dirname -- "$0")"
if ! command -v dotnet >/dev/null && [[ -x "$HOME/.local/share/dotnet/dotnet" ]]; then
    export PATH="$HOME/.local/share/dotnet:$PATH"
fi
rid="${1:-linux-x64}"
case "$rid" in
    linux-x64|win-x64|win-arm64) out="dist/$rid" ;;
    osx-arm64|osx-x64) out="dist/$rid/Freddie.app/Contents/MacOS" ;;
    *) echo "Unsupported target $rid" >&2; exit 1 ;;
esac
for format in png ico icns; do
    icon="Freddie.App/Icons/Freddie.$format"
    if [[ ! -s "$icon" || logo.png -nt "$icon" || tools/BuildIcons.cs -nt "$icon" ]]; then
        dotnet run --file tools/BuildIcons.cs
        break
    fi
done
dotnet publish Freddie.App -c Release -r "$rid" --self-contained true \
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true \
    -p:DebugType=None -o "$out"
if [[ "$rid" == osx-* ]]; then
    cp Freddie.App/Info.plist "$out/../Info.plist"
    mkdir -p "$out/../Resources"
    cp Freddie.App/Icons/Freddie.icns "$out/../Resources/"
    chmod +x "$out/Freddie"
elif [[ "$rid" == linux-* ]]; then
    cp Freddie.App/Icons/Freddie.png "$out/"
    install -m755 Freddie.App/install-desktop.sh "$out/"
elif [[ "$rid" == win-* ]]; then
    cp WINDOWS.txt tools/Check-performance.cmd "$out/"
    if [[ "${FREDDIE_SKIP_ZIP:-0}" == 1 ]]; then exit 0; fi
    # Preserve cabinet subdirectories and notices when refreshing the ZIP.
    if command -v zip >/dev/null; then
        (cd "$out" && zip -q -3 -r - Freddie.exe portaudio.dll PortAudio-LICENSE.txt WINDOWS.txt Check-performance.cmd IRs DesignerRooms Font-Licenses Locales) > "dist/Freddie-$rid.zip.tmp"
        mv "dist/Freddie-$rid.zip.tmp" "dist/Freddie-$rid.zip"
    else
        echo "Published the Windows folder. Install zip to also refresh the archive." >&2
    fi
fi
