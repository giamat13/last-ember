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
const INGPIC={"Amethyst deceiver": "amethyst_deceiver", "Reindeer antler": "antler", "Antler pick": "antler_pick", "Arrow": "arrow", "Bark cup": "bark_cup", "Basket": "basket", "Thick bear fur": "bear_fur", "Berries": "berries", "Birch bark": "birch_bark", "Birch bolete": "birch_bolete", "Bitter bolete": "bitter_bolete", "Blackberries": "blackberries", "Blusher": "blusher", "Bone": "bone", "Bone awl": "bone_awl", "Bone fish hook": "bone_hook", "Bone needle": "bone_needle", "Bow": "bow", "Brown roll-rim": "brown_rollrim", "Cattail root": "cattail_root", "Chanterelle": "chanterelle", "Charcoal burner": "charcoal_burner", "Charred stick": "charred_stick", "Christmas figurine": "christmas_figurine", "Clay cup": "clay_cup", "Cooked meat": "cooked_meat", "Deadly webcap": "deadly_webcap", "Death cap": "death_cap", "Destroying angel": "destroying_angel", "Devil's bolete": "devils_bolete", "Digging stick": "digging_stick", "Double fur coat": "double_fur_coat", "Dry nettle stems": "dry_nettle", "Ember carrier": "ember_carrier", "Fat": "fat", "Feather": "feather", "Field mushroom": "field_mushroom", "Fire drill": "fire_drill", "Fishing rod": "fishing_rod", "Raw burbot": "fish_burbot", "Cooked burbot": "fish_burbot_cooked", "Smoked burbot": "fish_burbot_smoked", "Raw grayling": "fish_grayling", "Cooked grayling": "fish_grayling_cooked", "Smoked grayling": "fish_grayling_smoked", "Raw pike": "fish_pike", "Cooked pike": "fish_pike_cooked", "Smoked pike": "fish_pike_smoked", "Raw salmon": "fish_salmon", "Cooked salmon": "fish_salmon_cooked", "Smoked salmon": "fish_salmon_smoked", "Raw brown trout": "fish_trout", "Cooked brown trout": "fish_trout_cooked", "Smoked brown trout": "fish_trout_smoked", "Flint": "flint", "Flint blade": "flint_blade", "Fly agaric": "fly_agaric", "Fool's funnel": "fools_funnel", "Funeral bell": "funeral_bell", "Fur coat": "fur_coat", "Grass": "grass", "Hazelnuts": "hazelnuts", "Heather": "heather", "Hedgehog mushroom": "hedgehog_mushroom", "Hide": "hide", "Hide hat": "hide_hat", "Hide tunic": "hide_tunic", "Honey fungus": "honey_fungus", "Mammoth ivory": "ivory", "Juniper berries": "juniper_berries", "Leaves": "leaves", "Liberty cap": "liberty_cap", "Log": "log", "Marsh marigold": "marsh_marigold", "Star stone": "meteorite", "Moon amulet": "moon_amulet", "Morel": "morel", "Mountain avens": "mountain_avens", "Mud": "mud", "Dried mud cup": "mud_cup", "Wet mud cup": "mud_cup_wet", "Cooked nettle": "nettle_cooked", "Raw nettle": "nettle_raw", "Old bear's claw": "old_bear_claw", "Orange birch bolete": "orange_birch_bolete", "Panther cap": "panther_cap", "Parasol mushroom": "parasol", "Plantain": "plantain", "Porcini": "porcini", "Puffball": "puffball", "Pyrite": "pyrite", "Raspberries": "raspberries", "Raw meat": "raw_meat", "Rope": "rope", "Rowan berries": "rowan_berries", "Cooked rowan berries": "rowan_cooked", "Sabre fang": "sabre_fang", "Sabre-tooth pelt": "sabre_fur", "Saffron milkcap": "saffron_milkcap", "Shaggy ink cap": "shaggy_ink_cap", "Sharp stone": "sharp_stone", "Sickener": "sickener", "Sinew": "sinew", "Slippery jack": "slippery_jack", "Sloes": "sloes", "Wooden spear": "spear", "Splint": "splint", "Stick": "stick", "Stone": "stone", "Stone axe": "stone_axe", "Stone knife": "stone_knife", "Stone spear": "stone_spear", "String": "string", "Sulphur tuft": "sulphur_tuft", "Tinder fungus": "tinder_fungus", "Torch": "torch", "White mammoth hide": "white_hide", "Wild apple": "wild_apple", "Wild cherries": "wild_cherries", "Wild pear": "wild_pear", "Wild root": "wild_root", "Wild strawberries": "wild_strawberries", "Willow bark": "willow_bark", "Your wolf": "wolf_pup", "Wood blewit": "wood_blewit", "Woolly milkcap": "woolly_milkcap", "Yarrow": "yarrow", "Yellow stainer": "yellow_stainer"};
const TCSS=`<style>.tf{position:absolute!important;width:336px;height:40px;display:flex;align-items:center;gap:10px;padding:0 10px;border-radius:8px;background:#ffffff0d;font-size:19px;color:var(--ink);text-align:left}
.tf img{width:32px;height:32px;object-fit:contain}.tf i{margin-left:auto;width:12px;height:12px;border-radius:50%;background:var(--moss)}.tf.k1 i{background:#ffc266}.tf.k0{color:var(--dim)}.tf.k0 i{background:#ffffff30}.tf.sel{background:#e8762e40;box-shadow:inset 0 0 0 3px var(--ember)}
.ing{text-align:center;font-size:17px;width:100px;color:var(--ink)}.ing img{width:64px;height:64px;object-fit:contain;display:block;margin:auto}</style>`;
let lane=-1,tq='';
globalThis.tfind=v=>{tq=v;let n=0;document.querySelectorAll('.tf').forEach(e=>{const ok=e.dataset.n.includes(v.toLowerCase());e.style.display=ok?'':'none';if(ok){e.style.left=48+(n%3)*348+'px';e.style.top=290+Math.floor(n/3)*44+'px';n++}})};
S['Technology'][2]=()=>{const x=TECH[te],nm=id=>TECH.find(r=>r.id==id).n,opens=TECH.filter(r=>r.p.includes(x.id));
 const list=(lane<0?[...TECH]:[...LANES[lane][1]]).sort((a,b)=>a.n.localeCompare(b.n));let n=0;
 const rows=list.map(r=>{const low=r.n.toLowerCase(),ok=low.includes(tq.toLowerCase()),at=ok?n++:0;return `<button class="tf k${r.k}${TECH[te]==r?' sel':''}" data-te="${TECH.indexOf(r)}" data-n="${low}" style="left:${48+(at%3)*348}px;top:${290+Math.floor(at/3)*44}px;${ok?'':'display:none'}"><img src="${ICON[r.pic]}" alt="">${r.n}<i></i></button>`}).join('');
 const ings=x.need=='Nothing'?'<p>Nothing needed.</p>':x.need.split(', ').map(s=>{const m=s.match(/^(.*) (\d+)$/),p=INGPIC[m[1]];return `<div class="ing">${p&&ICON[p]?`<img src="${ICON[p]}" alt="">`:''}${m[2]} × ${m[1]}</div>`}).join('');
 return TCSS+head('What you have found out',TECH.filter(r=>r.k==2).length+' of '+TECH.length+' known')+close()
 +`<input placeholder="Search by name..." value="${tq}" oninput="tfind(this.value)" style="position:absolute;left:48px;top:140px;width:1032px;height:56px;font-size:24px;padding:0 18px;background:#0006;color:var(--ink);border:0;border-bottom:3px solid var(--tan)">`
 +`<div class="tabs" style="position:absolute;left:48px;top:214px">${['All',...LANES.map(l=>l[0])].map((t,i)=>`<button class="${lane==i-1?'on':''}" data-lane="${i-1}">${t}</button>`).join('')}</div>`
 +rows
 +`<div style="position:absolute;left:1130px;top:140px;width:420px;text-align:center"><img src="${ICON[x.pic]}" alt="" style="width:150px;height:150px;object-fit:contain"><h2 style="font-size:40px;margin:0">${x.n}</h2><p style="font-size:20px;color:${['var(--dim)','#ffc266','var(--moss)'][x.k]}">${['Not found yet','You can work this out now','You know this'][x.k]}</p><p style="font-size:19px;color:var(--ink)">${x.idea}</p><div style="display:flex;justify-content:center;flex-wrap:wrap;gap:12px;margin:18px 0">${ings}</div>${x.p.length?line('First learn',`<b>${x.p.map(nm).join(', ')}</b>`):''}${opens.length?line('Opens',`<b>${opens.map(r=>r.n).join(', ')}</b>`):''}<div class="row" style="justify-content:center;margin-top:20px">${x.k==2?btn('Make','go'):x.k==1?btn('Try to work it out','bark'):''}</div></div>`};
ACT['Technology']=(l,t)=>{if(t.dataset.lane){lane=+t.dataset.lane;tq='';return show(cur),1}if(t.dataset.try){TECH[t.dataset.try].k=2;te=+t.dataset.try;return show(cur),1}if(t.dataset.tf){tf=+t.dataset.tf;return show(cur),1}const n=t.closest('[data-te]');if(n)te=+n.dataset.te;else if(l=='Try to work it out')TECH[te].k=2;else return;return show(cur),1};

// ---- tea: a real 3D cup, the things really drop into it
const TEA={berries:['Berries','quenches thirst','#7a1f48'],chanterelle:['Chanterelle','a little food','#c98a1e'],birch_bark:['Birch bark','calms','#a9793f'],fat:['Fat','warming','#d9bd72'],morel:['Morel','a little food','#5a3d22'],hazelnuts:['Hazelnuts','just taste','#8a5226']};
let cup=[], T3=null;
function teaText(msg){const e=document.getElementById('teatxt');if(e)e.textContent=msg||(cup.length?'In the cup: '+cup.map(k=>TEA[k][0]).join(', ')+'. Warms you, '+[...new Set(cup.map(k=>TEA[k][1]))].join(', ')+'.':'Just hot water. Click a thing to drop it in.')}
function teaBuild(){
 const H=THREE, scene=new H.Scene(), cam=new H.PerspectiveCamera(38,1600/900,.1,60), ren=new H.WebGLRenderer({antialias:true,alpha:true});
 ren.setSize(1600,900,false);ren.shadowMap.enabled=true;ren.shadowMap.type=H.PCFSoftShadowMap;
 ren.domElement.style.cssText='position:absolute;left:0;top:0;width:1600px;height:900px;cursor:grab';
 const M=(c,o={})=>new H.MeshStandardMaterial({color:c,roughness:.8,...o});
 const mesh=(g,m,x=0,y=0,z=0,p)=>{const o=new H.Mesh(g,m);o.position.set(x,y,z);o.castShadow=o.receiveShadow=true;(p||scene).add(o);return o};
 const rnd=(a,b)=>a+Math.random()*(b-a);
 scene.add(new H.HemisphereLight('#8fa6c8','#2a1c12',.75));
 const sun=new H.DirectionalLight('#ffe3bd',1.1);sun.position.set(4,8,5);sun.castShadow=true;sun.shadow.mapSize.set(2048,2048);Object.assign(sun.shadow.camera,{left:-7,right:7,top:7,bottom:-7});scene.add(sun);
 const fire=new H.PointLight('#ff7a2a',2.2,14,1.5);fire.position.set(-3.2,1.2,-2.6);scene.add(fire);
 mesh(new H.CircleGeometry(7,64),M('#3a2b1e',{roughness:1})).rotation.x=-Math.PI/2;
 // hearth behind the cup
 for(let i=0;i<9;i++){const a=i/9*6.283;mesh(new H.DodecahedronGeometry(rnd(.25,.36)),M('#6d675f'),-3.2+Math.cos(a)*.9,.18,-2.6+Math.sin(a)*.9).rotation.set(rnd(0,3),rnd(0,3),0)}
 const flames=[0,1,2,3,4].map(i=>mesh(new H.ConeGeometry(.28-i*.03,1.1-i*.1,8),new H.MeshBasicMaterial({color:['#ff5a14','#ff8a1e','#ffb02e','#ff7018','#ffd873'][i],transparent:true,opacity:.8}),-3.2+rnd(-.3,.3),.6,-2.6+rnd(-.3,.3)));
 // the clay cup: outside and inside in one lathe profile
 const pts=[[0,0],[.95,0],[1.25,.25],[1.5,.9],[1.62,1.75],[1.66,1.95],[1.5,1.97],[1.44,1.75],[1.3,.9],[1.05,.4],[0,.34]].map(p=>new H.Vector2(...p));
 const cg=new H.LatheGeometry(pts,72);mesh(cg,M('#96633f',{side:H.DoubleSide,roughness:.9}));
 for(const [y,r] of [[1.55,1.6],[1.38,1.56]])mesh(new H.TorusGeometry(r,.025,8,90),M('#4a2e1c'),0,y,0).rotation.x=Math.PI/2;
 const WY=1.55, water=mesh(new H.CircleGeometry(1.4,64),new H.MeshStandardMaterial({color:'#7fa9b8',roughness:.12,metalness:.25,transparent:true,opacity:.78}),0,WY,0);water.rotation.x=-Math.PI/2;water.castShadow=false;
 const rings=[0,1,2].map(()=>{const r=mesh(new H.RingGeometry(.92,1,48),new H.MeshBasicMaterial({color:'#fff',transparent:true,opacity:0,side:H.DoubleSide}),0,WY+.015,0);r.rotation.x=-Math.PI/2;r.castShadow=false;r.userData.t=1;return r});
 const drops=[...Array(40)].map(()=>{const d=mesh(new H.SphereGeometry(.035,6,6),M('#bfe0ee',{roughness:.1}),0,-9,0);d.userData.v=new H.Vector3();return d});
 const sc=document.createElement('canvas');sc.width=sc.height=64;const g=sc.getContext('2d'),gr=g.createRadialGradient(32,32,0,32,32,32);gr.addColorStop(0,'#fff8');gr.addColorStop(1,'#fff0');g.fillStyle=gr;g.fillRect(0,0,64,64);
 const stex=new H.CanvasTexture(sc), steam=[...Array(26)].map((_,i)=>{const s=new H.Sprite(new H.SpriteMaterial({map:stex,transparent:true,depthWrite:false}));s.userData={t:i/26,x:rnd(-.8,.8),z:rnd(-.8,.8)};scene.add(s);return s});
 const make={
  berries(g){for(let i=0;i<8;i++)mesh(new H.SphereGeometry(.17,16,12),M(i%3?'#8d1f4e':'#5b1a45',{roughness:.35}),rnd(-.25,.25),rnd(-.1,.22),rnd(-.25,.25),g);mesh(new H.SphereGeometry(.3,12,8),M('#47702f'),.3,.1,0,g).scale.set(1,.12,.55)},
  chanterelle(g){const p=[[0,-.45],[.13,-.42],[.14,-.05],[.3,.2],[.52,.34],[.45,.38],[.2,.28],[0,.24]].map(a=>new H.Vector2(...a));mesh(new H.LatheGeometry(p,28),M('#e8a524',{side:H.DoubleSide}),0,.05,0,g)},
  birch_bark(g){for(const [r,c] of [[.3,'#e8e0d0'],[.285,'#a9793f']])mesh(new H.CylinderGeometry(r,r,.85,28,1,true,0,5),M(c,{side:H.DoubleSide}),0,0,0,g).rotation.z=1.57;for(let i=0;i<5;i++)mesh(new H.BoxGeometry(.03,.012,.14),M('#3b332b'),-.3+i*.15,.3,rnd(-.08,.08),g)},
  fat(g){const s=new H.IcosahedronGeometry(.38,3),p=s.attributes.position;for(let i=0;i<p.count;i++){const x=p.getX(i),y=p.getY(i),z=p.getZ(i),k=1+.13*Math.sin(x*11)*Math.sin(y*13+2)*Math.sin(z*9+1);p.setXYZ(i,x*k*1.2,y*k*.75,z*k)}s.computeVertexNormals();mesh(s,M('#f0dfb0',{roughness:.3}),0,0,0,g)},
  morel(g){mesh(new H.CylinderGeometry(.13,.17,.4,16),M('#e6d9bd'),0,-.25,0,g);const s=new H.SphereGeometry(.3,40,32),p=s.attributes.position;for(let i=0;i<p.count;i++){const x=p.getX(i),y=p.getY(i),z=p.getZ(i),k=1-.2*Math.abs(Math.sin(x*22)*Math.sin(y*16)*Math.sin(z*22))**.4;p.setXYZ(i,x*k,y*k*1.45,z*k)}s.computeVertexNormals();mesh(s,M('#6b4a2a'),0,.25,0,g)},
  hazelnuts(g){for(const [x,z] of [[-.24,0],[.22,.1],[0,-.23]]){mesh(new H.SphereGeometry(.21,20,16),M('#9a5b28',{roughness:.45}),x,0,z,g).scale.y=1.12;mesh(new H.SphereGeometry(.14,12,8),M('#cdb184'),x,-.17,z,g).scale.y=.5}}};
 const items=Object.keys(TEA).map((k,i)=>{const g=new H.Group();make[k](g);const a=(i+.5)/6*Math.PI, home=new H.Vector3(Math.cos(Math.PI-a)*3.5,.38,Math.sin(a)*2.6);
  g.position.copy(home);g.userData={k,home,from:home.clone(),to:home.clone(),t:1,in:false};g.traverse(o=>o.userData.item=g);scene.add(g);
  mesh(new H.CylinderGeometry(.62,.66,.07,24),M('#6b5236'),home.x,.035,home.z);return g});
 const slot=i=>new H.Vector3(Math.cos(i*2.1+.4)*.65,WY+.02,Math.sin(i*2.1+.4)*.65);
 const fly=(o,to)=>{o.userData.from.copy(o.position);o.userData.to.copy(to);o.userData.t=0};
 const splash=p=>{rings.forEach((r,i)=>{r.userData.t=-i*.18;r.position.set(p.x,WY+.015,p.z)});drops.forEach(d=>{d.position.set(p.x,WY,p.z);d.userData.v.set(rnd(-1.4,1.4),rnd(1.5,4),rnd(-1.4,1.4))})};
 let yaw=0,drag=null,moved=0,brew=0,hover=null;
 const ray=new H.Raycaster(),mouse=new H.Vector2(),tag=document.createElement('div');
 tag.style.cssText='position:absolute;pointer-events:none;font-size:26px;color:#efe4d0;text-shadow:0 2px 6px #000;display:none;white-space:nowrap';
 const pick=e=>{const r=ren.domElement.getBoundingClientRect();mouse.set((e.clientX-r.left)/r.width*2-1,1-(e.clientY-r.top)/r.height*2);ray.setFromCamera(mouse,cam);const h=ray.intersectObjects(items,true)[0];
  tag.style.left=(e.clientX-r.left)/r.width*1600+18+'px';tag.style.top=(e.clientY-r.top)/r.height*900-10+'px';return h&&h.object.userData.item};
 const el=ren.domElement;
 el.onpointerdown=e=>{drag=e.clientX;moved=0;el.setPointerCapture(e.pointerId)};
 el.onpointermove=e=>{if(drag!=null){const d=e.clientX-drag;yaw=Math.max(-1,Math.min(1,yaw-d*.004));moved+=Math.abs(d);drag=e.clientX}
  hover=pick(e);el.style.cursor=hover?'pointer':'grab';tag.style.display=hover?'':'none';if(hover)tag.textContent=(hover.userData.in?'Take out: ':'')+TEA[hover.userData.k][0]};
 el.onpointerup=e=>{drag=null;const o=pick(e);if(!o||moved>6)return;const u=o.userData;
  if(u.in){u.in=false;cup.splice(cup.indexOf(u.k),1);fly(o,u.home);cup.forEach((k,i)=>fly(items.find(x=>x.userData.k==k),slot(i)))}
  else if(cup.length<3){u.in=true;cup.push(u.k);fly(o,slot(cup.length-1))}else return teaText('The cup is full. Take something out first.');
  brew=0;teaText()};
 let last=performance.now(),run=false;
 const plain=new H.Color('#7fa9b8'), want=new H.Color();
 function frame(now){if(!el.isConnected){run=false;return}requestAnimationFrame(frame);const dt=Math.min(.05,(now-last)/1000),s=now/1000;last=now;
  cam.position.set(Math.sin(yaw)*8.6,6,Math.cos(yaw)*8.6);cam.lookAt(0,.9,0);
  want.copy(plain);cup.forEach((k,i)=>want.lerp(new H.Color(TEA[k][2]),(brew>0?.75:.45)/(i*.4+1)));water.material.color.lerp(want,dt*2);
  items.forEach((o,i)=>{const u=o.userData;if(u.t<1){u.t=Math.min(1,u.t+dt*1.5);o.position.lerpVectors(u.from,u.to,u.t);o.position.y+=Math.sin(u.t*Math.PI)*2.6;o.rotation.x+=dt*5;if(u.t==1){o.rotation.x=0;if(u.in)splash(u.to)}}
   else if(u.in){if(brew>0){const a=s*2.6+cup.indexOf(u.k)*2.1;o.position.set(Math.cos(a)*.7,WY,Math.sin(a)*.7)}else o.position.y=WY+Math.sin(s*2+i)*.05;o.rotation.y+=dt*.4}
   const big=u.in?.85:o==hover?1.25:1;o.scale.lerp(new H.Vector3(big,big,big),dt*10)});
  rings.forEach(r=>{const u=r.userData;if(u.t<1){u.t+=dt*1.1;const k=Math.max(.01,u.t)*1.0;r.scale.set(k,k,1);r.material.opacity=u.t>0?.5*(1-u.t):0}});
  drops.forEach(d=>{if(d.position.y>-8){d.userData.v.y-=9*dt;d.position.addScaledVector(d.userData.v,dt);if(d.position.y<WY-.1&&Math.hypot(d.position.x,d.position.z)<1.4||d.position.y<0)d.position.y=-9}});
  steam.forEach(p=>{const u=p.userData;u.t=(u.t+dt*(brew>0?.45:.22))%1;p.position.set(u.x*(1-u.t*.4)+Math.sin(s+u.z*5)*u.t*.4,WY+.2+u.t*2.6,u.z);const k=.3+u.t*1.1;p.scale.set(k,k,1);p.material.opacity=Math.sin(u.t*Math.PI)*(brew>0?.55:.22)});
  flames.forEach((f,i)=>{f.scale.y=1+Math.sin(s*(9+i)+i*2)*.22;f.scale.x=f.scale.z=1+Math.sin(s*7+i)*.1});fire.intensity=2.2+Math.sin(s*13)*.25+Math.sin(s*7)*.2;
  if(brew>0){brew-=dt;if(brew<=0){brew=0;cup.forEach(k=>{const o=items.find(x=>x.userData.k==k);o.userData.in=false;fly(o,o.userData.home)});cup=[];teaText('You drink it slowly. Warm again.')}}
  ren.render(scene,cam)}
 return {mount(box){box.append(el,tag);if(!run){run=true;last=performance.now();requestAnimationFrame(frame)}},brew(){brew=4;splash(new H.Vector3(0,WY,0));teaText('It steeps...')}};
}
function teaMount(){const box=document.getElementById('tea3d');if(!box)return;
 if(globalThis.THREE){T3=T3||teaBuild();T3.mount(box);return}
 if(document.getElementById('threejs'))return;const s=document.createElement('script');s.id='threejs';s.src='https://unpkg.com/three@0.149.0/build/three.min.js';s.onload=teaMount;
 s.onerror=()=>{box.innerHTML='<p style="position:absolute;left:600px;top:420px">The 3D cup needs the internet.</p>';s.remove()};document.head.append(s)}
S['Tea'][2]=()=>{setTimeout(()=>{teaMount();teaText()});return '<div id="tea3d" style="position:absolute;left:0;top:0;width:1600px;height:900px"></div>'
 +head('Make tea','Click a thing to drop it in the cup. Click it again to take it out. Drag to look around.')+close('Cancel')
 +'<p id="teatxt" style="position:absolute;left:300px;top:790px;width:1000px;text-align:center;font-size:24px;color:var(--ink)"></p>'
 +`<div style="position:absolute;left:700px;top:830px;width:200px;text-align:center">${btn('Brew','go')}</div>`};
ACT['Tea']=(l,t)=>{if(l!='Brew')return;if(T3)T3.brew();return 1};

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
