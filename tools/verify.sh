#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."

dotnet build Freddie.slnx -c Release -warnaserror
for check in analyzers style; do
    dotnet format "$check" Freddie.slnx --no-restore --verify-no-changes --severity warn
done

# Dialog and CLI assertions use the English catalog regardless of the developer’s UI language.
export FREDDIE_LOCALE=en

# The test projects have executable entry points, including the audio subprocess.
dotnet run --project Freddie.Tests -c Release --no-build
dotnet run --project Freddie.UiTests -c Release --no-build
