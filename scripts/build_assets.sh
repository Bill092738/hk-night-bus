#!/bin/bash
# Rebuild generated assets: sign atlases, Blender modules, bus, compiled shaders. Jobs run in parallel.
# usage: scripts/build_assets.sh [signs|modules|furniture|bus|shaders ...]   (default: all)
set -u
cd "$(dirname "$0")/.."
# Ubuntu's Blender uses whichever python3 is first on PATH; conda's has no numpy, so use the system one.
blend() { PATH=/usr/bin:/bin blender -b --python-exit-code 1 --python "$@" 2>&1 | grep -E 'MODULE|Error|line '; return "${PIPESTATUS[0]}"; }
signs() { /usr/bin/python3 scripts/make_signs.py assets && /usr/bin/python3 scripts/make_street_textures.py assets; }
modules() { blend blender/build_modules.py -- assets/modules; }
furniture() { blend blender/build_street.py -- assets/modules; }
bus() { blend blender/build_bus.py -- assets; }
shaders() { dotnet run --project src/NightBus.Tools -c Release -- shaders assets/shaders assets/shaders/bin; }
pids=()
for job in ${@:-signs modules furniture bus shaders}; do "$job" & pids+=($!); done
rc=0; for p in "${pids[@]}"; do wait "$p" || rc=1; done
exit $rc
