#!/bin/bash
# Self-contained builds for both platforms into dist/. They need no .NET install.
set -eu
cd "$(dirname "$0")/.."
for rid in linux-x64 win-x64; do
  rm -rf "dist/$rid/assets" "dist/$rid/stories"      # or files that no longer exist would be shipped
  dotnet publish src/NightBus.Game -c Release -r "$rid" --self-contained -o "dist/$rid" -v q --nologo
  cp -r licenses LICENSE LICENSE-ASSETS.txt THIRD_PARTY.md "dist/$rid/"
done
du -sh dist/*
