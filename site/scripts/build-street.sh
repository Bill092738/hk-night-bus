#!/bin/bash
# Compile the game's street generator to WebAssembly, into public/street/. Needs the .NET 10 SDK, no workload.
set -eu
cd "$(dirname "$0")/.."
export MSBUILDDISABLENODEREUSE=1
rm -rf street/bin/pub public/street
dotnet publish street/Street.csproj -c Release -v q --nologo -o street/bin/pub
# dotnet.js names all other files, but has the same name itself every time. A folder for every build keeps a browser
# from putting an old one from its cache together with new files.
id=$(sha256sum street/bin/pub/wwwroot/_framework/dotnet.js | cut -c1-10)
mkdir -p "public/street/$id" src/generated
cp -r street/bin/pub/wwwroot/_framework "public/street/$id/"
rm -f "public/street/$id"/_framework/*.{br,gz,pdb,map}
echo "{ \"runtime\": \"street/$id/_framework/dotnet.js\" }" > src/generated/street.json
cp ../licenses/dotnet* public/street/ 2>/dev/null || true
du -sh public/street
