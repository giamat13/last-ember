#!/bin/sh
# sh AgentScripts/play.sh [level]  : open the menu scene, start play mode and the photo world, wait until it is ready
U="timeout 60 unity command"
$U editor.playmode stop --project-path . >/dev/null 2>&1; sleep 1
$U script eval --project-path . 'UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/_Game/Scenes/MainMenu.unity"); return "opened";' 2>&1 | grep -iE "error|exception" | cut -c1-300
$U editor.playmode start --project-path . >/dev/null 2>&1
for i in $(seq 1 40); do r=$($U script eval --project-path . --file AgentScripts/GfxStart.cs 2>&1); echo "$r" | grep -q "started" && break; sleep 1; done
echo "$r" | cut -c1-200
timeout 100 unity command script run --project-path . --file AgentScripts/GfxShot.cs --entry GfxShot.Ready --timeout 80 2>&1 | grep -E "ready|no player|rror" | cut -c1-300
[ -n "$1" ] && timeout 60 unity command script run --project-path . --file AgentScripts/GfxShot.cs --entry GfxShot.Level --args "[$1]" --timeout 40 2>&1 | grep -E "level|rror" | cut -c1-300
