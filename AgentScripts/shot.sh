#!/bin/sh
# sh AgentScripts/shot.sh prefix from to  : photo spots from..to of GfxShot.Album
timeout 290 unity command script run --project-path . --file AgentScripts/GfxShot.cs --entry GfxShot.Album --args "[\"$1\",$2,$3]" --timeout 280 2>&1 | grep -vE "^(success|compil|diagnos|entry)" | cut -c1-1500
