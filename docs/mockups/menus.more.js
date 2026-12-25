// The other screens made alive: every one keeps its own little state.
const ACT={};
const im=k=>`<img src="${ICON[k]}" alt="" style="width:58px;height:58px;object-fit:contain">`;
const bar=(v,w=520)=>`<div class="cord" style="width:${w}px"><i style="width:${v}%"></i></div>`;
const V={quality:2,scale:80,dist:65,grass:50,sens:45,sfx:80,amb:70,music:50};
const slide=(t,k,s='')=>line(t,cord(V[k]).replace('class="cord"',`class="cord" data-c="${k}"`),s);

// ---- settings
Object.assign(SW,{auto:1,shadow:2,water:1,adv:0,fps:0,invert:0,pad:1,guide:1,learn:0,every:15});
let set=0;
const SETS=[['Graphics',()=>line('Quality',seg(['Low','Medium','High','Ultra'],V.quality).replace('class="seg"','class="seg" data-q'),'Sets everything below at once')+slide('Render scale','scale')+sw('auto','Auto resolution (keeps 30 FPS)',['Off','On'])+sw('shadow','Shadows',['Off','Low','High'])+sw('water','Water detail',['Low','High'])+slide('View distance','dist')+slide('Grass','grass')+sw('adv','Advanced shaders (heavy)',['Off','On'])+sw('fps','Show FPS',['Off','On'])],
 ['Controls',()=>slide('Mouse sensitivity','sens')+sw('invert','Invert vertical look',['Off','On'])+sw('pad','Controller',['Off','On'])+[['Walk','W A S D'],['Run','Shift'],['Use','E'],['Bag','Tab'],['Make','C'],['Skills','K'],['Take apart','X']].map(k=>line(k[0],`<b>${k[1]}</b>`)).join('')],
 ['Sound',()=>slide('Sound effects','sfx')+slide('Ambience','amb')+slide('Music','music')],
 ['Guide',()=>sw('guide','Beginner guide',['Off','On'],'Short tips in your first hours')+`<div class="row" style="margin-top:20px">${btn('Start again','bark')}${btn('Skip step')}${btn('End guide')}</div><p style="margin-top:14px">${note}</p>`],
 ['Learn Ember',()=>sw('learn','Learn Ember (beta)',['Off','On'],'A question keeps your fire alive')+sw('every','How often',['5 min','10 min','15 min','30 min'])+`<div class="row" style="margin-top:20px">${btn('Open Learn Ember','bark')}</div>`]];
S['Settings'][2]=()=>head('Settings')+close()+`<div class="menu" style="top:150px">${SETS.map((x,i)=>`<button class="${i==set?'on':''}" data-set2="${i}">${x[0]}</button>`).join('')}<button data-up>Updates</button></div>`+at(440,140,1000,SETS[set][1]());
ACT['Settings']=(l,t,e)=>{
 if(t.dataset.set2){set=+t.dataset.set2;note='';return show(cur),1}
 if(t.hasAttribute('data-up'))return go('Updates'),1;
 if(t.matches('.cord')){const r=t.getBoundingClientRect();V[t.dataset.c]=Math.max(0,Math.min(100,Math.round((e.clientX-r.left)/r.width*100)));return show(cur),1}
 if(t.parentNode.hasAttribute?.('data-q')){const q=V.quality=[...t.parentNode.children].indexOf(t);
  Object.assign(V,{scale:[55,70,85,100][q],dist:[30,50,70,100][q],grass:[15,40,65,100][q]});Object.assign(SW,{shadow:[0,1,2,2][q],water:q>1?1:0,adv:q>2?1:0});return show(cur),1}
 if(l=='Start again'||l=='Skip step'||l=='End guide'){note={'Start again':'The guide starts again.','Skip step':'Step skipped.','End guide':'Guide ended.'}[l];return show(cur),1}
 if(l=='Open Learn Ember')return go('Learn Ember'),1};

// ---- backups
const SAVES=[['Before the big hunt','Day 13. Health 90. 14 things in the bag'],['Dawn','Day 12. Health 64. 11 things'],['Dawn','Day 11. Health 88. 9 things']];
let ask=-1, bnote='';
let bsel=0;
const BPIC=b=>b[2]||['mammoths','river','tribe'][b[1].length%3];
S['Backups'][2]=()=>{const x=SAVES[bsel];return head('Backups','Also made by themselves: every dawn and before danger.')+close('Back')
 +at(64,160,820,SAVES.map((b,i)=>`<button class="world${i==bsel?' on':''}" data-i="${i}" data-b="pick"><img src="${BG[BPIC(b)]}" alt=""><span><h2>${b[0]}</h2><p>${b[1]}</p></span></button>`).join('')
 +`<div class="row" style="margin:6px 0 16px">${btn('Back up now','bark')}<p>${bnote}</p></div>`+sw('cap','Automatic: keep of each kind',['3','5','10','∞'],'12 MB on this computer. ∞ never deletes, so it keeps growing')+sw('bsave','Back up at every save',['Off','On'],'Also each time the game saves'))
 +hide(950,140,600,720,`<img class="pic" style="height:250px" src="${BG[BPIC(x)]}" alt=""><h2>${x[0]}</h2><p>${x[1]}</p><div class="col" style="margin-top:18px;align-items:flex-start"><button class="go" data-b="back" data-i="${bsel}">${ask==bsel?'Sure? Press again':'Go back to it'}</button><div class="row"><button class="plain" data-b="new" data-i="${bsel}">New world from it</button><button class="plain" data-b="file" data-i="${bsel}">Save to file</button></div></div>`)};
ACT['Backups']=(l,t)=>{const i=+t.dataset.i,b=SAVES[i];
 if(t.dataset.b=='pick'){bsel=i;ask=-1;bnote=''}
 else if(t.dataset.b=='back'){if(ask==i){ask=-1;bnote='You are back at: '+b[0]+'.'}else ask=i}
 else if(t.dataset.b=='new'){W.push({name:b[0],img:'tribe',sub:'Made from a backup. Only you',info:b[1]});bnote='"'+b[0]+'" is now a world of its own.'}
 else if(t.dataset.b=='file')bnote=b[0]+' was saved to a file.';
 else if(l=='Back up now'){SAVES.unshift(['Saved by you','Day 14. Health 82. 12 things']);SAVES.length=Math.min(SAVES.length,4);bsel=0;bnote='Backed up.'}
 else return;
 return show(cur),1};

// ---- versions
Object.assign(SW,{spd:0,mbs:2,night:0,own:1});
const VER=[{v:'0.4.3.0',s:2},{v:'0.4.2.0',s:1},{v:'0.4.1.0',s:0},{v:'0.3.3.0',s:0}];
let playing=0, loadingV=-1, got=0, unote='';
S['Updates'][2]=()=>head('Version',VER[playing].v+', playing now')+close('Back')
 +at(64,170,720,VER.map((x,i)=>line('Version '+x.v,i==playing?'<span style="color:var(--moss)">playing now</span>':i==loadingV?bar(got,200):`<button class="plain" data-v="${i}">${x.s?'Play':'Download'}</button>`,x.s?'On this computer':'214 MB')).join(''))
 +at(900,170,600,`<h2>Updates</h2>${sw('spd','Download speed',['No limit','Limited'])}${SW.spd?sw('mbs','Up to, MB a second',['1','2','5','10']):''}${sw('night','Only at night',['No','Yes'])}${sw('own','Each version has its own worlds',['No','Yes'])}<div class="row" style="margin-top:24px">${btn('Check for updates','bark')}</div><p style="margin-top:14px">${unote}</p>`);
ACT['Updates']=(l,t)=>{
 if(t.parentNode.dataset.s=='spd'){SW.spd=l=='Limited'?1:0;return show(cur),1}
 if(t.dataset.v){const i=+t.dataset.v;if(VER[i].s){playing=i;unote='Restarting into '+VER[i].v+'. Worlds made in a newer version warn you first.'}
  else{loadingV=i;got=0;timer=setInterval(()=>{got+=4;if(got>=100){clearInterval(timer);VER[loadingV].s=1;loadingV=-1}show(cur)},120)}
  return show(cur),1}
 if(l=='Check for updates')return unote='You have the newest version.',show(cur),1};

// ---- what's new
const NEWS=[['A new swap screen','Lay things on the skins, watch the balance, hold to swap. Know-how can be traded too.','friends','Bag'],['Those you save remember','Feed a starving stranger and they will swap with you for very little.','tribe','Pause'],['Your buildings, your rules','A world can stop others from taking apart what you built.','campfire','Who may play']];
let news=0;
S["What's new"][2]=()=>{const n=NEWS[news];return head("What's new in 0.4.4.0")+close('Continue')
 +at(64,150,1000,`<img src="${BG[n[2]]}" alt="" style="width:1000px;height:440px;object-fit:cover;border-radius:22px 34px 18px 28px"><h2 style="font-size:36px;margin-top:20px">${n[0]}</h2><p style="font-size:22px">${n[1]}</p><div class="row" style="margin-top:20px">${btn('Try it now','go')}${btn('Previous')}${btn('Next')}</div>`)
 +at(1120,150,400,`<div class="col">${NEWS.map((x,i)=>`<button class="world${i==news?' on':''}" data-n="${i}"><img src="${BG[x[2]]}" alt="" style="width:120px;height:70px"><h2 style="font-size:19px">${x[0]}</h2></button>`).join('')}</div>`)};
ACT["What's new"]=(l,t)=>{if(t.dataset.n)news=+t.dataset.n;else if(l=='Next')news=(news+1)%3;else if(l=='Previous')news=(news+2)%3;else if(l=='Try it now')return go(NEWS[news][3]),1;else return;return show(cur),1};

// ---- bag and crafting share what you carry
const ITEMS={cooked_meat:['Cooked meat','Food',.4,28],flint:['Flint','Material',.3],flint_blade:['Flint blade','Tool',.1],hide:['Hide','Material',2],berries:['Berries','Food',.1,6],bone:['Bone','Material',.3],antler:['Antler','Material',.8],bone_needle:['Bone needle','Tool',.05],hazelnuts:['Hazelnuts','Food',.1,8],log:['Log','Fuel',3],chanterelle:['Chanterelle','Food',.05,5],feather:['Feather','Material',.01],arrow:['Arrow','Weapon',.05],basket:['Basket','Tool',.8],fur_coat:['Fur coat','Clothing',3]};
const HAVE=Object.fromEntries(BAG.filter(Boolean));HAVE.log=3;HAVE.arrow=12;
let sel='cooked_meat', food=54, mnote='';
const carried=()=>Object.entries(HAVE).reduce((s,[k,n])=>s+n*ITEMS[k][2],0);
S['Bag'][2]=()=>{const x=ITEMS[sel],n=HAVE[sel]||0,keys=Object.keys(HAVE);return head('Your bag',`Carrying ${carried().toFixed(1)} of 30 kg`)+close()
 +at(64,160,620,`<h2>Press a thing to look at it</h2><div class="grid" style="--c:6">${Array.from({length:24},(_,i)=>{const k=keys[i];return k?`<button class="cell${k==sel?' on':''}" data-i="${k}"><img src="${ICON[k]}" alt="${ITEMS[k][0]}">${HAVE[k]>1?`<b>${HAVE[k]}</b>`:''}</button>`:'<span class="cell"></span>'}).join('')}</div>`)
 +hide(720,150,500,700,n?`<div style="text-align:center"><img src="${ICON[sel]}" alt="" style="width:140px;height:140px;object-fit:contain"><h2>${x[0]}</h2><p>${x[1]}. ${x[2]} kg. You have ${n}.</p></div>${x[3]?line('Hunger',`<b style="color:var(--moss)">+${x[3]}</b>`):''}<div class="row" style="justify-content:center;margin-top:20px">${x[3]?btn('Eat','go'):''}${btn('Drop one')}</div>`:'<p style="text-align:center;margin-top:100px">Nothing chosen.</p>')
 +at(1270,190,280,`<h2>Body</h2>${line('Fed',`<b>${food}</b>`)}${bar(food,280)}${line('Air','<b>cool</b>')}${line('Left leg','<b style="color:var(--blood)">cut</b>','heals in 2 days')}<p style="margin-top:14px">${mnote}</p>`)};
const take=(k,n=1)=>{HAVE[k]-=n;if(HAVE[k]<=0){delete HAVE[k];if(sel==k)sel=Object.keys(HAVE)[0]}};
ACT['Bag']=(l,t)=>{if(t.dataset.i){sel=t.dataset.i;mnote=''}else if(l=='Eat'){food=Math.min(100,food+ITEMS[sel][3]);mnote='You ate '+ITEMS[sel][0].toLowerCase()+'.';take(sel)}else if(l=='Drop one'){mnote='Dropped one '+ITEMS[sel][0].toLowerCase()+'.';take(sel)}else return;return show(cur),1};

const REC=[['flint_blade','Flint blade','Tools','A sharp edge for cutting meat and hide.',{flint:2,antler:1}],['arrow','Arrow','Tools','Flies from a bow.',{feather:2,flint:1}],['fur_coat','Fur coat','Clothing','Keeps the cold off.',{hide:3,bone_needle:1}],['basket','Basket','Camp','Holds food at camp.',{log:2,hide:1}],['bone_needle','Bone needle','Tools','Sews hide into clothes.',{bone:1,flint_blade:1}]];
let cat=0, rec=0, q='', holdT=0, cnote='';
const CATS=['Can make now','Tools','Clothing','Camp'];
const can=r=>Object.entries(r[4]).every(([k,n])=>(HAVE[k]||0)>=n);
const list=()=>REC.filter(r=>(cat?r[2]==CATS[cat]:can(r))&&r[1].toLowerCase().includes(q.toLowerCase()));
const rows=()=>list().map(r=>`<button class="world${REC.indexOf(r)==rec?' on':''}" data-r2="${REC.indexOf(r)}" style="padding:8px 14px;margin-bottom:6px">${im(r[0])}<h2 style="${can(r)?'':'opacity:.5'}">${r[1]}</h2></button>`).join('')||'<p>Nothing here yet.</p>';
S['Crafting'][2]=()=>{const r=REC[rec];return head('Make','What your hands know.')+close()
 +at(64,160,620,`<div class="tabs">${CATS.map((c,i)=>`<button class="${i==cat?'on':''}" data-t="${i}">${c}</button>`).join('')}</div><input class="input" id="q" style="margin:16px 0 10px" placeholder="Search by name..." value="${q}"><div id="rows">${rows()}</div>`)
 +hide(760,170,760,600,`<h2>${r[1]}</h2><p>${r[3]}</p><div class="row" style="margin-top:20px;justify-content:center;gap:40px">${Object.entries(r[4]).map(([k,n])=>`<div style="text-align:center;width:150px"><img src="${ICON[k]}" alt="" style="width:100px;height:100px;object-fit:contain"><p style="color:var(--ink)">${ITEMS[k][0]}</p><p style="color:var(--${(HAVE[k]||0)>=n?'moss':'blood'})">${HAVE[k]||0} of ${n}</p></div>`).join('')}</div><div class="col" style="align-items:center;margin-top:22px">${can(r)?btn('Hold to make','go')+'<div class="cord" style="width:240px"><i id="hp" style="width:0"></i></div>':'<p>Something is missing.</p>'}<p>${cnote}</p></div>`)};
ACT['Crafting']=(l,t)=>{if(t.dataset.t)cat=+t.dataset.t;else if(t.dataset.r2){rec=+t.dataset.r2;cnote=''}else return l=='Hold to make';return show(cur),1};
$('screen').addEventListener('input',e=>{if(e.target.id=='q'){q=e.target.value;$('rows').innerHTML=rows()}});
const release=()=>{if(holdT){clearInterval(holdT);holdT=0;const p=$('hp');if(p)p.style.width=0}};
$('screen').addEventListener('pointerdown',e=>{const t=e.target.closest('button');if(cur!='Crafting'||!t||t.textContent!='Hold to make')return;let v=0;release();
 holdT=setInterval(()=>{v+=5;$('hp').style.width=v+'%';if(v<100)return;release();const r=REC[rec];for(const[k,n]of Object.entries(r[4]))take(k,n);HAVE[r[0]]=(HAVE[r[0]]||0)+1;cnote=r[1]+' made. It is in your bag.';show(cur)},45)});
addEventListener('pointerup',release);

// ---- skills
const SK=[['Creativity',4,'Grows when you try new things together.'],['Perception',6,'Grows when you notice animals and plants.'],['Strength',3,'Grows when you carry and chop.'],['Stamina',5,'Grows when you walk and run.'],['Swimming',1,'Grows when you swim.'],['Hunting',7,'Grows with every hunt.'],['Fire',8,'Grows when you tend your fire.'],['Healing',2,'Grows when you treat wounds.']];
let sk=0;
S['Skills'][2]=()=>head('Skills','What you practise shapes what you become. Every cut is a level.')+close()
 +at(64,155,1100,SK.map(([n,l],i)=>`<button class="world${i==sk?' on':''}" data-s2="${i}" style="gap:40px;padding:12px 18px;margin-bottom:4px;background:${i==sk?'':'none'}"><h2 style="width:200px">${n}</h2><div class="bone">${Array.from({length:l},(_,j)=>`<i style="left:${34+j*46+(j>4?16:0)}px"></i>`).join('')}</div><p>Level ${l} of 10</p></button>`).join(''))
 +at(1220,170,320,`<h2>${SK[sk][0]}</h2><p>${SK[sk][2]}</p><div class="col" style="margin-top:24px;align-items:flex-start">${btn(SK[sk][1]<10?'Practise (try it)':'Master','bark')}${btn('Change look')}</div>`);
ACT['Skills']=(l,t)=>{if(t.dataset.s2)sk=+t.dataset.s2;else if(l=='Practise (try it)')SK[sk][1]++;else return;return show(cur),1};

// ---- statistics
let st=0;
const STATS=[[['Time alive','6 h 12 min'],['Distance walked','31 km'],['Animals hunted','9'],['Fires lit','23'],['Things made','57'],['Times wounded','4'],['People who joined you','3'],['Nights without fire','1']],[['Time played','41 h'],['Distance walked','212 km'],['Animals hunted','74'],['Fires lit','160'],['Things made','488'],['Times wounded','31'],['Worlds lived in','6'],['Longest life','58 days']]];
const MORE=[
 [['Staying alive',[['Time played','6 h 12 min'],['Days survived now','14'],['Longest survival','31 days'],['Deaths','3'],['Damage taken','640'],['Nights without fire','1'],['Coldest you have been','-24°'],['Illnesses','2']]],
  ['On the move',[['Walked','31 km'],['Run','6 km'],['Sneaked','2 km'],['Swum','800 m'],['Jumps','412'],['Farthest from camp','4.2 km'],['Nights slept','11'],['Highest climb','210 m']]],
  ['Camp and people',[['Fires lit','23'],['Things built','19'],['Things made','57'],['Meals eaten','64'],['Drinks','120'],['Cups of tea','17'],['People who joined you','3'],['Swaps made','8']]]],
 [['Staying alive',[['Time played','41 h 3 min'],['Days survived','212'],['Longest survival','88 days'],['Deaths','12'],['Damage taken','4,810'],['Nights without fire','9'],['Coldest you have been','-31°'],['Illnesses','14']]],
  ['On the move',[['Walked','204 km'],['Run','47 km'],['Sneaked','12 km'],['Swum','5 km'],['Jumps','3,106'],['Farthest from camp','11 km'],['Nights slept','164'],['Highest climb','430 m']]],
  ['Camp and people',[['Fires lit','190'],['Things built','143'],['Things made','612'],['Meals eaten','530'],['Drinks','1,040'],['Cups of tea','96'],['People who joined you','11'],['Swaps made','54']]]]];
S['Statistics'][2]=()=>head('Your story so far','14 days alive')+close('Back')+at(64,160,1470,`<div class="tabs" style="margin-bottom:14px">${['This world','All worlds'].map((x,i)=>`<button class="${i==st?'on':''}" data-st="${i}">${x}</button>`).join('')}</div>`
 +`<div style="display:grid;grid-template-columns:repeat(3,1fr);gap:0 56px">${MORE[st].map(g=>`<div><h2>${g[0]}</h2>${g[1].map(x=>line(x[0],`<b style="font-size:22px">${x[1]}</b>`)).join('')}</div>`).join('')}</div>`);
ACT['Statistics']=(l,t)=>{if(t.dataset.st){st=+t.dataset.st;return show(cur),1}};

// ---- technology
const TECH=[{"id": "lean_to", "n": "Branch shelter", "t": 1, "p": [], "idea": "Branches leaned on a pole and covered with leaves would keep the wind and the cold off at night.", "need": "Stick 10, Leaves 15", "pic": "recipe_lean_to"}, {"id": "campfire", "n": "Campfire", "t": 1, "p": [], "idea": "", "need": "Stone 5, Stick 3", "pic": "recipe_campfire"}, {"id": "rope", "n": "Rope", "t": 1, "p": [], "idea": "", "need": "String 4", "pic": "rope"}, {"id": "sharp_stone", "n": "Sharp stone", "t": 1, "p": [], "idea": "", "need": "Stone 2", "pic": "sharp_stone"}, {"id": "cairn", "n": "Stone pile", "t": 1, "p": [], "idea": "Stones piled high stand out from far away. A pile could show the way back.", "need": "Stone 5", "pic": "recipe_cairn"}, {"id": "stone_seat", "n": "Stone seat", "t": 1, "p": [], "idea": "A flat stone by the fire would be good to sit on and warm up, instead of crouching in the cold.", "need": "Stone 4", "pic": "recipe_stone_seat"}, {"id": "string", "n": "String", "t": 1, "p": [], "idea": "", "need": "Grass 1", "pic": "string"}, {"id": "flint_blade", "n": "Flint blade", "t": 1, "p": ["sharp_stone"], "idea": "This dark stone breaks clean. Struck with care it would give a long edge that lasts.", "need": "Flint 2", "pic": "flint_blade"}, {"id": "bark_cup", "n": "Bark cup", "t": 2, "p": [], "idea": "Bark folded into a cone and sewn tight would hold water - and water warmed with hot stones would warm me from inside.", "need": "Birch bark 2, String 1", "pic": "bark_cup"}, {"id": "basket", "n": "Basket", "t": 2, "p": [], "idea": "Rope coiled round and round and sewn to itself would hold many things at once.", "need": "Rope 3", "pic": "basket"}, {"id": "bone_awl", "n": "Bone awl", "t": 2, "p": [], "idea": "A splinter of bone, scraped to a point on a stone, would push holes through hide.", "need": "Bone 1", "pic": "bone_awl"}, {"id": "bone_hook", "n": "Bone fish hook", "t": 2, "p": [], "idea": "A sliver of bone, carved into a bent point, would catch in a fish's mouth.", "need": "Bone 1", "pic": "bone_hook"}, {"id": "digging_stick", "n": "Digging stick", "t": 2, "p": [], "idea": "A stout stick scraped to a flat point would break the earth where fingers cannot.", "need": "Stick 1", "pic": "digging_stick"}, {"id": "fishing_rod", "n": "Fishing rod", "t": 2, "p": [], "idea": "", "need": "Stick 1, String 1, Bone fish hook 1", "pic": "fishing_rod"}, {"id": "fur_bed", "n": "Fur bed", "t": 2, "p": [], "idea": "A heap of dry grass under a hide keeps the cold ground away. You could sleep there.", "need": "Hide 2, Grass 8", "pic": "recipe_fur_bed"}, {"id": "hide_cover", "n": "Hide covering", "t": 2, "p": [], "idea": "A hide can be wrapped around the body to slow the loss and gain of warmth.", "need": "Hide 1", "pic": "hide"}, {"id": "splint", "n": "Splint", "t": 2, "p": [], "idea": "Two straight sticks bound tight along a broken leg would hold the bone still.", "need": "Stick 2, Rope 1", "pic": "splint"}, {"id": "spear", "n": "Wooden spear", "t": 2, "p": [], "idea": "", "need": "Stick 1", "pic": "spear"}, {"id": "cooking", "n": "Cooking", "t": 2, "p": ["campfire"], "idea": "Meat held over the fire goes down better.", "need": "Raw meat 1", "pic": "raw_meat"}, {"id": "ember_carrier", "n": "Ember carrier", "t": 2, "p": ["campfire"], "idea": "Birch bark rolled tight with smouldering fungus inside would keep a live ember for the next fire.", "need": "Birch bark 2, Tinder fungus 1", "pic": "ember_carrier"}, {"id": "torch", "n": "Torch", "t": 2, "p": ["campfire"], "idea": "Dry grass bound to the end of a stick would carry the fire away from the pit.", "need": "Stick 1, Grass 3, Rope 1", "pic": "torch"}, {"id": "smoking_rack", "n": "Smoking rack", "t": 2, "p": ["cooking"], "idea": "Fish hung in the smoke beside the fire dries and keeps for many days.", "need": "Stick 5, Rope 2", "pic": "recipe_smoking_rack"}, {"id": "antler_pick", "n": "Antler pick", "t": 3, "p": [], "idea": "The hard tine of an antler bound to a stick would bite into ice and frozen ground.", "need": "Reindeer antler 1, Stick 1, Rope 1", "pic": "antler_pick"}, {"id": "mud_cup_wet", "n": "Mud cup", "t": 3, "p": [], "idea": "Mud pressed into a cup and left by the fire goes hard. Hard enough, it could even sit in the flames.", "need": "Mud 3, Grass 1", "pic": "mud_cup_wet"}, {"id": "snare", "n": "Snare", "t": 3, "p": [], "idea": "A loop of rope held open on a hare path would close round whatever runs through it.", "need": "Stick 1, Rope 1", "pic": "recipe_snare"}, {"id": "bone_needle", "n": "Bone needle", "t": 3, "p": ["bone_awl"], "idea": "A thin sliver of bone with a hole bored at one end would pull a string through hide behind it.", "need": "Bone 1", "pic": "bone_needle"}, {"id": "fire_drill", "n": "Fire drill", "t": 3, "p": ["rope"], "idea": "A cord on a bent stick would spin wood on wood far faster than my palms can.", "need": "Stick 2, Rope 1", "pic": "fire_drill"}, {"id": "stone_axe", "n": "Stone axe", "t": 4, "p": [], "idea": "A heavy stone set across a stout handle and bound tight with sinew would bite into a trunk.", "need": "Stick 1, Sharp stone 1, Sinew 1", "pic": "stone_axe"}, {"id": "double_fur_coat", "n": "Double fur coat", "t": 4, "p": ["bone_needle"], "idea": "Two furs, one turned in and one turned out, would be warmer than any coat so far.", "need": "Thick bear fur 2, Hide 3, Sinew 4", "pic": "double_fur_coat"}, {"id": "fur_coat", "n": "Fur coat", "t": 4, "p": ["bone_needle"], "idea": "The thick fur of a bear, sewn over a hide, would hold the heat of the body against the worst cold.", "need": "Thick bear fur 1, Hide 2, Sinew 3", "pic": "fur_coat"}, {"id": "hide_hat", "n": "Hide hat", "t": 4, "p": ["bone_needle"], "idea": "A cap of hide sewn round the head would keep in the heat that leaves through the scalp.", "need": "Hide 1, Sinew 1", "pic": "hide_hat"}, {"id": "hide_tunic", "n": "Hide tunic", "t": 4, "p": ["bone_needle"], "idea": "Hides pierced with the awl and sewn together with sinew would hang from the shoulders and keep the wind off.", "need": "Hide 3, Sinew 2", "pic": "hide_tunic"}, {"id": "arrow", "n": "Arrow", "t": 4, "p": ["bow"], "idea": "Feathers at the tail would keep a thin shaft flying straight.", "need": "Stick 2, Sinew 1, Sharp stone 1, Feather 2", "pic": "arrow"}, {"id": "stone_knife", "n": "Stone knife", "t": 4, "p": ["sharp_stone"], "idea": "A sharp flint blade bound to a short wooden grip would cut hide cleanly.", "need": "Sharp stone 1, Stick 1, String 1", "pic": "stone_knife"}, {"id": "stone_spear", "n": "Stone spear", "t": 4, "p": ["spear"], "idea": "", "need": "Stick 1, Sharp stone 1, Rope 1", "pic": "stone_spear"}, {"id": "bow", "n": "Bow", "t": 4, "p": ["string"], "idea": "A bent branch wants to spring back. A cord across it could throw a small spear farther than my arm.", "need": "Stick 2, Sinew 2, String 1", "pic": "bow"}, {"id": "pit_trap", "n": "Pit trap", "t": 5, "p": ["digging_stick"], "idea": "A deep hole under thin branches and grass would swallow a beast too big to fight.", "need": "Stick 8, Leaves 10", "pic": "recipe_pit_trap"}];
const LANES=[['Fire','campfire cooking smoking_rack ember_carrier torch fire_drill bark_cup mud_cup_wet'],
 ['Stone and cord','sharp_stone flint_blade stone_knife stone_axe string rope digging_stick antler_pick basket'],
 ['The hunt','spear stone_spear bow arrow snare pit_trap bone_hook fishing_rod'],
 ['The body','bone_awl bone_needle fur_coat double_fur_coat hide_tunic hide_hat splint'],
 ['The camp','lean_to hide_cover fur_bed stone_seat cairn']].map(([n,a])=>[n,a.split(' ').map(id=>TECH.find(r=>r.id==id))]);
TECH.forEach(r=>r.k=r.t<=1||(r.t==2&&r.p.length<2)?2:r.t<=3?1:0);
let te=TECH.findIndex(r=>r.id=='bone_needle');
const TCSS=`<style>.tn{position:absolute;width:108px;margin:-32px 0 0 -54px;text-align:center;font-size:13px;line-height:1.1;color:var(--ink);text-shadow:0 1px 3px #000,0 0 6px #000}
.tn i{display:block;width:62px;height:62px;margin:0 auto 4px;border-radius:50%;background:#2a2018 center/80% no-repeat;box-shadow:0 0 0 3px var(--ember),0 0 18px #e8762e66}
.tn.k1 i{box-shadow:none;border:3px dashed var(--tan);box-sizing:border-box}.tn.k0{color:var(--dim)}.tn.k0 i{box-shadow:0 0 0 2px #ffffff1c;filter:grayscale(1) brightness(.45)}
.tn.heart{width:130px;margin:-55px 0 0 -65px;font-size:17px}.tn.heart i{width:104px;height:104px;box-shadow:0 0 0 4px #ffd08a,0 0 60px 22px #e8762e88}
.tn.sel i{background-color:var(--hide);box-shadow:0 0 0 5px #ffe2b0,0 0 30px #e8762e;transform:scale(1.15)}
.tn.rel i{outline:3px solid #ffd08a;outline-offset:5px}.tn:hover i{transform:scale(1.15)}</style>`;
const CX=630,CY=520,RINGS=[[145,230,2],[245,390,3],[345,540,9]], POS={campfire:[CX,CY]};
const rad=d=>d*Math.PI/180, pt=(ry,rx,d)=>[Math.round(CX+rx*Math.cos(rad(d))),Math.round(CY+ry*Math.sin(rad(d)))];
LANES.forEach(([n,list],i)=>{const deep=r=>r.p.reduce((m,id)=>Math.max(m,1+deep(TECH.find(q=>q.id==id))),0);
 const a=list.filter(r=>r.id!='campfire').sort((x,y)=>deep(x)-deep(y)||x.t-y.t);let at=0;
 RINGS.forEach(([ry,rx,max])=>{const ring=a.slice(at,at+=max);ring.forEach((r,j)=>POS[r.id]=pt(ry,rx,-126+i*72+72*(j+.5)/ring.length))})});
S['Technology'][2]=()=>{const x=TECH[te],nm=id=>(TECH.find(r=>r.id==id)||{}).n,opens=TECH.filter(r=>r.p.includes(x.id));
 const links=[...x.p.map(p=>[p,x.id]),...opens.map(o=>[x.id,o.id])];
 return TCSS+head('What you have found out',TECH.filter(r=>r.k==2).length+' of '+TECH.length+' known. It all grows from the fire.')+close()
 +`<svg width="1600" height="900" viewBox="0 0 1600 900" style="position:absolute;left:0;top:0;pointer-events:none" fill="none">${RINGS.map(([ry,rx])=>`<ellipse cx="${CX}" cy="${CY}" rx="${rx}" ry="${ry}" stroke="#e8762e" stroke-opacity=".16" stroke-width="2"/>`).join('')}
 ${LANES.map((l,i)=>{const [x1,y1]=pt(70,100,-126+i*72),[x2,y2]=pt(385,600,-126+i*72);return `<path d="M${x1} ${y1}L${x2} ${y2}" stroke="#ffffff" stroke-opacity=".08" stroke-width="2"/>`}).join('')}
 ${links.map(([f,t])=>`<path d="M${POS[f]}L${POS[t]}" stroke="#ffd08a" stroke-width="5" stroke-linecap="round" stroke-dasharray="2 12"/>`).join('')}</svg>`
 +LANES.map(([lane],i)=>{const [lx,ly]=pt(84,120,-90+i*72);return `<div style="position:absolute;left:${lx-80}px;top:${ly-11}px;width:160px;text-align:center;font-size:19px;font-variant:small-caps;color:#ffd08a">${lane}</div>`}).join('')
 +TECH.map((r,i)=>`<button class="tn k${r.k}${r.id=='campfire'?' heart':''}${i==te?' sel':''}${x.p.includes(r.id)||r.p.includes(x.id)?' rel':''}" data-te="${i}" style="left:${POS[r.id][0]}px;top:${POS[r.id][1]}px"><i style="background-image:url(${ICON[r.pic]})"></i>${r.n}</button>`).join('')
 +hide(1244,138,320,712,`<div style="text-align:center"><img src="${ICON[x.pic]}" alt="" style="width:110px;height:110px;object-fit:contain"><h2>${x.n}</h2><p style="font-size:16px">${x.idea}</p></div>${line('Needs',`<b style="font-size:15px">${x.need}</b>`)}${x.p.length?line('Comes after',`<b style="font-size:15px">${x.p.map(nm).join(', ')}</b>`):''}${opens.length?line('Leads to',`<b style="font-size:15px">${opens.map(r=>r.n).join(', ')}</b>`):''}<div class="row" style="margin-top:18px;justify-content:center">${x.k==2?btn('Make','go'):x.k==1?btn('Try to work it out','bark'):'<p>Not found yet.</p>'}</div>`)};
ACT['Technology']=(l,t)=>{const n=t.closest('[data-te]');if(n)te=+n.dataset.te;else if(l=='Try to work it out')TECH[te].k=2;else return;return show(cur),1};

// ---- tea
const TEA={berries:['quenches thirst','#7a2d4a'],chanterelle:['a little food','#b08a3a'],birch_bark:['calms','#a9793f'],fat:['warming','#c9a45a'],morel:['a little food','#6e5232'],hazelnuts:['just taste','#8a5a30']};
let cup=[], tea='';
S['Tea'][2]=()=>{const col=cup.length?TEA[cup[cup.length-1]][1]:'#4a6a78';return head('Make tea','Pick up to three, in order.')+close('Cancel')
 +at(64,160,640,`<h2>In your bag</h2><div class="grid" style="--c:6">${Object.keys(TEA).map(k=>`<button class="cell" data-add="${k}"><img src="${ICON[k]}" alt="${k.replace('_',' ')}"></button>`).join('')}</div>`)
 +hide(64,300,640,500,`<div style="text-align:center"><h2>Into the hot water</h2><div class="row" style="justify-content:center;margin-top:12px">${[0,1,2].map(i=>cup[i]?`<button class="cell" data-out="${i}"><img src="${ICON[cup[i]]}" alt="take out"></button>`:'<span class="cell"></span>').join('')}</div><p style="margin-top:14px">${tea||(cup.length?'Warms you; '+[...new Set(cup.map(k=>TEA[k][0]))].join(', ')+'.':'Just hot water.')}</p><div class="row" style="justify-content:center;margin-top:16px">${btn('Brew','go')}</div></div>`)
 +at(980,330,360,`<svg width="360" height="300" viewBox="0 0 360 300" aria-label="Your cup"><g fill="none" stroke="#e6d8bb" stroke-width="5" stroke-linecap="round" opacity=".6"><path d="M130 70q-20-25 0-50M180 70q-20-25 0-50M230 70q-20-25 0-50"/></g><path d="M60 100h240q-10 170-80 180h-80q-70-10-80-180z" fill="#8a6a45" stroke="#3a2a1a" stroke-width="8"/><ellipse cx="180" cy="100" rx="120" ry="24" fill="${col}" stroke="#3a2a1a" stroke-width="8"/></svg>`)};
ACT['Tea']=(l,t)=>{if(t.dataset.add){if(cup.length<3)cup.push(t.dataset.add);tea=''}else if(t.dataset.out){cup.splice(+t.dataset.out,1);tea=''}else if(l=='Brew'){tea='You drink it slowly. Warm again.';cup=[]}else return;return show(cur),1};

// ---- carving: really draws
S['Carving'][2]=()=>head('Carve into the bark','Draw with your finger or the mouse.')+close('Cancel')
 +at(500,160,600,`<canvas id="bark" width="600" height="520" style="background:#e6d8bb;border-radius:30px 44px 28px 50px;touch-action:none;cursor:crosshair;display:block"></canvas><div class="row" style="justify-content:center;margin-top:24px">${btn('Clear')}${btn('Carve','go')}</div><p id="cv" style="text-align:center;margin-top:12px"></p>`);
let pen=null;
$('screen').addEventListener('pointerdown',e=>{if(e.target.id!='bark')return;pen=e.target.getContext('2d');pen.strokeStyle='#5a3d22';pen.lineWidth=12;pen.lineCap=pen.lineJoin='round';const p=at2(e);pen.beginPath();pen.moveTo(...p);pen.lineTo(p[0]+.1,p[1]);pen.stroke();e.target.setPointerCapture(e.pointerId)});
const at2=e=>{const r=e.target.getBoundingClientRect();return[(e.clientX-r.left)*600/r.width,(e.clientY-r.top)*520/r.height]};
$('screen').addEventListener('pointermove',e=>{if(!pen||e.target.id!='bark')return;pen.lineTo(...at2(e));pen.stroke()});
addEventListener('pointerup',()=>pen=null);
ACT['Carving']=l=>{if(l=='Clear'){$('bark').getContext('2d').clearRect(0,0,600,520);$('cv').textContent=''}else if(l=='Carve')$('cv').textContent='Carved. It stays on the tree.';else return;return 1};

// ---- loading fills up and then you are in the world
const HINTS=['A hide is warmer with the hair turned in.','Smoke keeps the flies off your meat.','Wolves fear a burning branch.'];
S['Loading'][2]=()=>{timer=setInterval(()=>{got=Math.min(100,got+1);const p=$('lp');if(!p)return;p.style.width=got+'%';$('lh').textContent=HINTS[got/34|0];$('lt').textContent=got<40?'Making the land...':got<80?'Waking the animals...':'Lighting the fire...';if(got==100){clearInterval(timer);go('Guide tip')}},60);got=0;
 return at(64,700,900,`<h1>${W[pick]?.name||'A new world'}</h1><p id="lh">${HINTS[0]}</p><div class="cord" style="width:900px;margin-top:24px"><i id="lp" style="width:0"></i></div><p id="lt" style="margin-top:20px">Making the land...</p>`)+close('Back')};

// ---- learn ember
let a=7,b=8,streak=5,best=12,sparks=6,lmsg='';
const next=()=>{a=2+Math.random()*9|0;b=2+Math.random()*9|0};
S['Learn Ember'][2]=()=>head('Learn Ember',`Fire level ${1+(sparks/10|0)+2}. ${10-sparks%10} sparks to the next.`)+close()
 +hide(440,170,720,600,`<div style="text-align:center"><p>Streak ${streak}, best ${best}</p><h1 style="font-size:88px;margin:20px 0">${a} × ${b} = ?</h1><input class="input" id="ans" inputmode="numeric" style="width:240px;text-align:center" placeholder="Type a number"><p style="min-height:30px;margin-top:14px">${lmsg}</p><div class="row" style="justify-content:center;margin-top:16px">${btn('Show a hint')}${btn('Check answer','go')}</div></div>`);
ACT['Learn Ember']=l=>{if(l=='Show a hint'){$('ans').previousElementSibling; lmsg=`Think of ${a} × ${b-1} = ${a*(b-1)}, and one more ${a}.`}
 else if(l=='Check answer'){const v=+$('ans').value;if(!$('ans').value)lmsg='Enter a number first.';else if(v==a*b){streak++;sparks++;best=Math.max(best,streak);lmsg='Correct!';next()}else{streak=0;lmsg='Not yet. Try again.'}}else return;
 show(cur);$('ans').focus();return 1};
$('screen').addEventListener('keydown',e=>{if(e.key=='Enter'&&e.target.id=='ans')ACT['Learn Ember']('Check answer')});

// ---- the guide, step by step
const TIPS=[['Find water','Walk down to the river and hold E to drink.'],['Gather flint','Pick up the grey stones by the water.'],['Make fire','Press C and make a fire pit.'],['Eat something','Berries are safe. Mushrooms: only those you know.']];
let tip=0;
S['Guide tip'][2]=()=>at(1010,90,540,`<div class="bark" style="text-align:left;font-variant:normal;padding:26px 30px"><small>Guide ${tip+3} of 12</small><h2 style="color:var(--barkink);margin:6px 0">${TIPS[tip][0]}</h2>${TIPS[tip][1]}</div><div class="row" style="justify-content:flex-end;margin-top:12px">${btn('Got it','bark')}</div>`)
 +at(64,800,900,`<div class="row">${['Pause','Bag','Crafting','Tea','Skills','Technology','Carving'].map(n=>`<button class="plain" data-go="${n}">${n}</button>`).join('')}</div>`);
ACT['Guide tip']=(l,t)=>{if(t.dataset.go)return go(t.dataset.go),1;if(l=='Got it'){tip=(tip+1)%TIPS.length;return show(cur),1}};
show(cur);
