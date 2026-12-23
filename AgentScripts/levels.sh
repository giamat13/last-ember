#!/bin/sh
# sh AgentScripts/levels.sh prefix spot level...  : the same photo spot on every level -> shots/<prefix><level>_<spot>.png
p=$1; s=$2; shift 2
for l in "$@"; do
timeout 60 unity command script run --project-path . --file AgentScripts/GfxShot.cs --entry GfxShot.Level --args "[$l]" --timeout 40 2>&1 | grep -E "rror" | cut -c1-300
sh AgentScripts/shot.sh $p$l $s $s | grep result
done
