#!/bin/bash
# The text of a release: what is new, from docs/CHANGELOG.md, and which package is for whom.
# usage: scripts/release-notes.sh VERSION
set -eu
cd "$(dirname "$0")/.."
# On a release page every line break shows, so the lines of a paragraph are joined.
new=$(awk -v v="$1" '/^## /{on = $2 == v; next} on' docs/CHANGELOG.md | awk '/^$|^#|^- /{if (t) print t; t = $0; if (/^$|^#/) {print; t = ""} next} {sub(/^ +/, ""); t = t ? t " " $0 : $0} END{if (t) print t}')
[ -n "${new//[[:space:]]/}" ] || { echo "docs/CHANGELOG.md has no section \"## $1 ...\"" >&2; exit 1; }
cat <<N
$new

### Which package

| Computer | Package |
| --- | --- |
| Linux, x86-64 | \`HK-Night-Bus-$1-linux-x86_64.tar.gz\`: unpack it, start \`NightBus\` |
| Windows 10 or 11, x64 (experimental) | \`HK-Night-Bus-$1-windows-x64.zip\`: unpack it, start \`NightBus.exe\` |
| Mac with Apple silicon, macOS 13 or later (experimental) | \`HK-Night-Bus-$1-macos-arm64.zip\` |
| Mac with an Intel processor, macOS 13 or later (experimental) | \`HK-Night-Bus-$1-macos-x86_64.zip\` |

Nothing else needs to be installed. The Mac app is not notarized: open it once, then allow it under System Settings, Privacy & Security, "Open Anyway". "How to open.txt" in the zip has the steps in English and Chinese.

Experimental: built and checked automatically, but nobody has played it on such a computer yet. Reports are welcome in the [issues](https://github.com/Bill092738/hk-night-bus/issues).
N
