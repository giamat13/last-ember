# sh AgentScripts/fire2.sh prefix : both fire pictures side by side, with a close-up
sh AgentScripts/shot.sh $1 6 6 | grep -E "result|error"; sh AgentScripts/shot.sh $1 10 10 | grep -E "result|error"
python -I -c "
import sys
from PIL import Image
r='C:/Users/furst/code/last-ember/Tools/dev/gfx/shots/'+sys.argv[1]
a=[Image.open(r+f'_{k}.png').convert('RGB') for k in ('fire','dayfire')]
o=Image.new('RGB',(1600,1100))
for i,m in enumerate(a):
    o.paste(m.resize((800,450)),(i*800,0)); o.paste(m.crop((400,250,1200,900)),(i*800,450))
o.save(r+'.jpg',quality=88)" $1
