# sh AgentScripts/near.sh file objectNamePrefix metres pitch : photographs the nearest such object
timeout 60 unity command script run --project-path . --file AgentScripts/GfxShot.cs --entry GfxShot.Near --args "[\"$1\",\"$2\",$3,$4]" --timeout 50 2>&1 | grep -E "^result|^error" | cut -c1-300
