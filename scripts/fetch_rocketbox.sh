#!/bin/bash
# Download the avatars and motion clips that blender/import_people.py reads. About 530 MB, needed only to change the people.
# usage: scripts/fetch_rocketbox.sh <download-dir>, then
#        PATH=/usr/bin:/bin blender -b --python-exit-code 1 --python blender/import_people.py -- <download-dir> assets
set -eu
dir=$1; raw=https://raw.githubusercontent.com/microsoft/Microsoft-Rocketbox/master/Assets
mkdir -p "$dir/anim" "$dir/src"
get() { [ -s "$2" ] || curl -sfL --retry 3 -A curl "$raw/$1" -o "$2"; }
export raw; export -f get
clips() { for s in m f; do for c in umbrella_idle_01 idle_neutral_01 idle_waiting_01 sit_table_idle_neutral_01 sit_chair_idle_neutral_01 cell_phone_textmessage; do echo "static ${s}_$c"; done; echo "xy ${s}_walk_neutral_01"; done; }
clips | xargs -P 8 -L 1 bash -c 'get "Animations/all_animations_max_motextr_$0/$1.max.fbx" "'"$dir"'/anim/$1.fbx"'
# avatar folder and the prefix of its textures
while read -r group name id; do
  mkdir -p "$dir/src/$name"
  echo "Avatars/$group/$name/Export/$name.fbx $dir/src/$name/$name.fbx"
  echo "Avatars/$group/$name/Textures/${id}_body_color.tga $dir/src/$name/${id}_body_color.tga"
  if [ "$id" = f110 ]; then echo "Avatars/$group/$name/Textures/f110_head_color_a.tga $dir/src/$name/f110_head_color.tga"
  else echo "Avatars/$group/$name/Textures/${id}_head_color.tga $dir/src/$name/${id}_head_color.tga"; fi
  case $id in m025|f110) ;; *) echo "Avatars/$group/$name/Textures/${id}_opacity_color.tga $dir/src/$name/${id}_opacity_color.tga";; esac
done <<'LIST' | xargs -P 8 -L 1 bash -c 'get "$0" "$1"'
Professions Business_Male_01 m005
Professions Business_Male_02 m008
Professions Business_Male_06 m025
Professions Business_Female_03 f016
Professions Chef_Female_01 f110
Adults Female_Adult_03 f003
Adults Female_Adult_05 f005
Adults Female_Adult_12 f012
Adults Male_Adult_02 m003
Adults Male_Adult_03 m004
Adults Male_Adult_07 m013
Adults Male_Adult_09 m017
Adults Male_Adult_10 m024
LIST
