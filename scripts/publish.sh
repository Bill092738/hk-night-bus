#!/bin/bash
# Self-contained builds into dist/, and an archive of each to pass on. They need no .NET install.
# usage: scripts/publish.sh [linux-x64|win-x64|osx-arm64|osx-x64 ...]   (default: all)
# The Mac ones become an app in a zip and can be made on any system. They are signed without an Apple account, by
# codesign on a Mac and by rcodesign elsewhere (RCODESIGN=/path/to/rcodesign, or it is downloaded once).
set -eu
cd "$(dirname "$0")/.."
legal=(licenses LICENSE LICENSE-ASSETS.txt THIRD_PARTY.md)
version=$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' Directory.Build.props)
name="HK-Night-Bus-$version"

rcodesign() {
  local v=0.29.0 dir="${XDG_CACHE_HOME:-$HOME/.cache}/hk-night-bus-tools" name
  name="apple-codesign-$v-x86_64-unknown-linux-musl"
  if [ -z "${RCODESIGN:-}" ]; then
    RCODESIGN="$dir/$name/rcodesign"
    if [ ! -x "$RCODESIGN" ]; then
      mkdir -p "$dir"
      curl -fsSL -A curl -o "$dir/$name.tar.gz" "https://github.com/indygreg/apple-platform-rs/releases/download/apple-codesign%2F$v/$name.tar.gz"
      echo "dbe85cedd8ee4217b64e9a0e4c2aef92ab8bcaaa41f20bde99781ff02e600002  $dir/$name.tar.gz" | sha256sum -c --quiet
      tar xzf "$dir/$name.tar.gz" -C "$dir"
    fi
  fi
  "$RCODESIGN" "$@"
}

publish() { dotnet publish src/NightBus.Game -c Release -r "$1" --self-contained -v q --nologo "${@:2}"; }

folder() {
  rm -rf "dist/$1/assets" "dist/$1/stories"      # or files that no longer exist would be shipped
  publish "$1" -o "dist/$1"
  cp -r "${legal[@]}" "dist/$1/"
  # Unpacked, everything is in one folder.
  local stage; stage=$(mktemp -d dist/.stage.XXXX)
  if [ "$1" = win-x64 ]; then
    cp -al "dist/$1" "$stage/HK Night Bus"; rm -f "dist/$name-windows-x64.zip"
    (cd "$stage" && zip -qrX "../$name-windows-x64.zip" .)
  else
    cp -al "dist/$1" "$stage/hk-night-bus"
    tar czf "dist/$name-linux-x86_64.tar.gz" --owner=0 --group=0 -C "$stage" hk-night-bus
  fi
  rm -rf "$stage"
}

# Code goes in Contents/MacOS and everything else in Contents/Resources, or the signature is not valid. One file holds
# all of .NET; the three libraries stay beside it, where both MonoGame and .NET look.
app() {
  local out="dist/$1" arch="${1#osx-}" app
  [ "$arch" = x64 ] && arch=x86_64
  rm -rf "$out"; app="$out/HK Night Bus.app/Contents"; mkdir -p "$app/Resources"
  publish "$1" -p:PublishSingleFile=true -p:DebugType=none -o "$app/MacOS"
  mv "$app/MacOS/assets" "$app/MacOS/stories" "$app/Resources/"
  cp -r "${legal[@]}" packaging/macos/icon.icns "$app/Resources/"
  sed "s/@VERSION@/$version/; s/@ARCH@/$arch/" packaging/macos/Info.plist > "$app/Info.plist"
  chmod 755 "$app/MacOS/"*
  if command -v codesign > /dev/null; then codesign --force --deep --sign - "$out/HK Night Bus.app"
  else rcodesign sign "$out/HK Night Bus.app" > "$out.log" 2>&1 || { cat "$out.log"; return 1; }; rm "$out.log"; fi
  cp "packaging/macos/How to open.txt" "$out/"
  rm -f "dist/$name-macos-$arch.zip"
  (cd "$out" && zip -qryX "../$name-macos-$arch.zip" .)      # zip keeps the right to execute
}

for rid in ${@:-linux-x64 win-x64 osx-arm64 osx-x64}; do
  case "$rid" in osx-*) app "$rid" ;; *) folder "$rid" ;; esac
done
du -sh dist/*
