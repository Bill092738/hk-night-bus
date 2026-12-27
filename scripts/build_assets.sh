#!/bin/bash
# Rebuild generated assets: sign atlases, Blender modules, bus, compiled shaders. Jobs run in parallel.
# usage: scripts/build_assets.sh [signs|modules|furniture|details|shops|items|bus|shaders ...]   (default: all)
set -u
cd "$(dirname "$0")/.."
# Ubuntu's Blender uses whichever python3 is first on PATH; conda's has no numpy, so use the system one.
# The bus needs Blender from blender.org (its denoiser is missing from Ubuntu's): BLENDER=/path/to/blender scripts/build_assets.sh bus
blend() { PATH=/usr/bin:/bin ${BLENDER:-blender} -b --python-exit-code 1 --python "$@" 2>&1 | grep -E 'MODULE|Error|line '; return "${PIPESTATUS[0]}"; }
signs() { /usr/bin/python3 scripts/make_signs.py assets && /usr/bin/python3 scripts/make_street_textures.py assets && /usr/bin/python3 scripts/make_detail_textures.py assets && /usr/bin/python3 scripts/make_pictures.py assets && /usr/bin/python3 scripts/make_taxi_textures.py assets && /usr/bin/python3 scripts/make_shop_textures.py assets; }
items() { /usr/bin/python3 scripts/make_item_textures.py assets && blend blender/build_items.py -- assets/modules; }
modules() { blend blender/build_modules.py -- assets/modules; }
furniture() { blend blender/build_street.py -- assets/modules && blend blender/build_taxi.py -- assets/modules && blend blender/build_taxi_in.py -- assets && blend blender/build_traffic.py -- assets/modules && blend blender/build_trees.py -- assets/modules && blend blender/build_planters.py -- assets/modules; }
details() { blend blender/build_details.py -- assets/modules; }
shops() { local p=() n; for n in shop_conv shop_conv_door shop_ramen shop_iza shop_bakery kiosk tl_ground_stair_in tl_ground_stair_home flat_home flat_lane flat_door_blue flat_door_bath; do blend blender/build_shops.py -- assets/modules $n & p+=($!); done; local r=0; for n in "${p[@]}"; do wait "$n" || r=1; done; return $r; }
bus() { /usr/bin/python3 scripts/make_cabin_textures.py && blend blender/build_bus.py -- assets; }
shaders() { dotnet run --project src/NightBus.Tools -c Release -- shaders assets/shaders assets/shaders/bin; }
pids=()
for job in ${@:-signs modules furniture details shops items bus shaders}; do "$job" & pids+=($!); done
rc=0; for p in "${pids[@]}"; do wait "$p" || rc=1; done
exit $rc
