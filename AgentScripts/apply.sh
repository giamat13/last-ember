# sh AgentScripts/apply.sh [true = also far trees] : stop the game, compile, rebuild the graphics assets, start on Low
timeout 60 unity command editor.playmode stop --project-path . >/dev/null 2>&1
timeout 200 sh AgentScripts/rc.sh || exit 1
timeout 290 unity command script run --project-path . --file AgentScripts/GfxBuild.cs --entry GfxBuild.Run --args "[${1:-false}]" --timeout 280 2>&1 | grep -E "^result|^error" | cut -c1-300
timeout 120 sh AgentScripts/play.sh 0 2>&1 | tail -1
