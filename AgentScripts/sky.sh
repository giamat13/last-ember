#!/bin/sh
# sky.sh name look pitch overcast moon "hours" fov [width] [", cover, columns, width of one"] : makes the sheet and a small copy v.jpg
timeout 90 unity command script run --project-path . --file AgentScripts/SkyShot.cs --entry SkyShot.Sheet --args "[\"$1\", $2, $3, $4, $5, \"$6\", $7$9]" --timeout 80 2>&1 | head -4 | grep -vE "diagnostics: \[\]|compileMs" | cut -c1-500
cd /c/Users/furst/code/last-ember/Tools/dev/gfx/shots && python -c "
from PIL import Image
im=Image.open('$1.jpg'); w=${8:-1290}; im.resize((w,int(w*im.size[1]/im.size[0])),Image.LANCZOS).save('v.jpg',quality=88)"
