#!/bin/sh
# sh AgentScripts/hold.sh prefix item...  : first-person picture of every item ("-" = empty hand) -> Tools/dev/gfx/shots/<prefix>_<item>
p=$1; shift
for i in "$@"; do n=$i; [ "$i" = "-" ] && i=""
timeout 60 unity command script run --project-path . --file AgentScripts/Hold.cs --entry Hold.Item --args "[\"$i\"]" --timeout 40 2>&1 | grep -E "no player|rror" | cut -c1-300
timeout 60 unity command script run --project-path . --file AgentScripts/GfxShot.cs --entry GfxShot.Shot --args "[\"${p}_$n\",1280,800]" --timeout 40 2>&1 | grep -E "rror" | cut -c1-300
done
