#!/bin/bash
# Compile the game's street generator to WebAssembly, into public/street/. Needs the .NET 10 SDK, no workload.
set -eu
cd "$(dirname "$0")/.."
export MSBUILDDISABLENODEREUSE=1
dotnet publish street/Street.csproj -c Release -v q --nologo -o street/bin/pub
rm -rf public/street
mkdir -p public/street
cp -r street/bin/pub/wwwroot/_framework public/street/
rm -f public/street/_framework/*.{br,gz,pdb,map}
cp ../licenses/dotnet* public/street/ 2>/dev/null || true
du -sh public/street
