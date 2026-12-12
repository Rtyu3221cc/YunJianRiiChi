const assert=require('node:assert/strict');
const {performance}=require('node:perf_hooks');
globalThis.Majiang=require('../app/src/main/assets/core.js');
const ai=require('../app/src/main/assets/ai.js');
const {Room}=require('../app/src/main/assets/engine.js');

const profiles=[
 {name:'雲上春風',character:'yiji',skin:400102,wardrobe:{stick:'liqi_jade',headFrame:'headframe_catear3'},rank:4},
 {name:'夕月',character:'saber',skin:40011003,wardrobe:{cloth:'tablecloth_24winter',tileBack:'mjp_24winter'},rank:11},
 {name:'青羽',character:'qingluan',skin:406702,wardrobe:{stick:'liqi_goldbar',riichiEffect:'riichi-fire'},rank:8},
 {name:'星見',character:'jichuanxiang',skin:404602,wardrobe:{tileFace:'mjpface_25summer',headFrame:'headframe_22winter'},rank:17}
];
function seeded(seed,run){
 const real=globalThis.crypto.getRandomValues,now=Date.now,random=Math.random;
 let value=seed,clock=Date.UTC(2026,11,8,15)+seed*10_000_000;
 function next(){value^=value<<13;value^=value>>>17;value^=value<<5;return value>>>0;}
 globalThis.crypto.getRandomValues=function(array){
  for(let i=0;i<array.length;i++)array[i]=array.length===2&&array instanceof Uint8Array?0:next();
  return array;
 };
 Date.now=()=>clock;
 Math.random=()=>next()/0x100000000;
 try{return run(ms=>{clock+=ms;});}
 finally{Date.now=now;Math.random=random;globalThis.crypto.getRandomValues=real;}
}
function tiles(text){
 return [...text.matchAll(/([mpsz])([0-9]+)/g)].flatMap(([,s,r])=>[...r].map(d=>s+d));
}
function fixedWall(n,deals,draws=[],rinshan=[]){
 const pool=tiles((n===3?'m11119999':'m111122223333444455556666777788889999')+
  'p111122223333444455556666777788889999s111122223333444455556666777788889999z1111222233334444555566667777');
 const remove=tile=>{const at=pool.indexOf(tile);assert(at>=0,'Preset needs a fifth '+tile);pool.splice(at,1);return tile;};
 const hands=Array.from({length:n},(_,i)=>tiles(deals[i]||'').map(remove));
 const live=draws.map(t=>t&&remove(t));
 const dead=rinshan.map(t=>t&&remove(t));
 const fill=tiles=>tiles.map(t=>t||pool.pop());
 const take=count=>pool.splice(0,count);
 return fill([...dead,...Array(4-dead.length)]).concat(take(10),...hands.map(h=>h.concat(take(13-h.length))),
  take(pool.length-live.filter(t=>!t).length),fill(live).reverse());
}
function op(r,seat,op,args={}){
 const reply=r.dispatch({op,token:r.s?.players[seat]?.token,version:r.s?.version,...args});
 assert(reply.ok,op+': '+reply.error);
 return reply;
}
function setup({n=4,rounds=1,wall,round=0,Type=Room,save,red=!wall,bots=false}={}){
 const r=new Type('host',save);
 function profile(i){
  const {name,character,skin,wardrobe,rank}=profiles[i];
  return {name,character,skin,wardrobe,profile:{rank3:rank,rank4:rank+1,title:'旅人',titleId:'traveler'}};
 }
 op(r,0,'create',{host:'host',n,rounds,red,aiLevel:2,...profile(0),
  ...(bots?{bots:true,randomBotAppearance:true,botCharacters:profiles.slice(1).map(({character,skin})=>({character,skin})),
   randomBotWardrobe:true,botWardrobes:[{category:'stick',ids:['liqi_jade','liqi_goldbar']},{category:'headFrame',ids:['headframe_catear3','headframe_22winter']}]}:{})});
 if(!bots)for(let i=1;i<n;i++)op(r,i,'join',{pin:r.s.pin,...profile(i)});
 r.s.round=round;
 if(wall){
  const recordDeal=r.paipuHand;
  r.paipuHand=function(actual){
   r.paipuHand=recordDeal;
   assert.equal(wall.length,actual.length);
   actual.splice(0,actual.length,...wall);
   recordDeal.call(this,actual);
  };
 }
 op(r,0,'start');
 assert.equal(r.s.dealer,0);
 return r;
}
function action(r,seat,id){
 assert(r.options(seat).some(a=>a.id===id),seat+' cannot '+id+' / '+JSON.stringify(r.options(seat))+' / '+r.s.players[seat].hand);
 return op(r,seat,'action',{action:id});
}
function discard(r,id){
 const seat=r.s.turn,drawn=r.h(seat)._zimo;
 action(r,seat,'discard:'+(id||drawn+'_'));
}
function respond(r,...replies){
 const a=new Map(replies);
 while(r.s.phase==='reaction'){
  const seat=+Object.keys(r.s.pending.options).find(i=>!r.s.pending.replies[i]);
  action(r,seat,a.get(seat)||'pass');
  a.delete(seat);
 }
 assert.equal(a.size,0,'Unconsumed scripted responses');
}
function skip(r,count){
 for(let i=0;i<count;i++){discard(r);respond(r);}
}
function advance(r){
 const seq=r.s.handSeq;
 for(let i=0;i<r.s.n&&r.s.handSeq===seq;i++)if(!r.s.players[i].bot)op(r,i,'ready',{handSeq:seq});
 assert.notEqual(r.s.handSeq,seq);
}
function finishWithAi(r,clock,measure=false){
 const seq=r.s.matchSeq;
 let actions=0,biggest=0,slowest=0,totalMs=0,count=0;
 for(const p of r.s.players)if(!p.bot)op(r,r.s.players.indexOf(p),'autoPlay',{enabled:true});
 const save=r.save;
 if(measure)r.save=snapshot=>{
  biggest=Math.max(biggest,Buffer.byteLength(snapshot));
  save(snapshot);
 };
 while(!(r.s.phase==='result'&&r.s.result.matchOver)){
  assert(actions<5000&&r.s.matchSeq===seq);
  clock(16_000);
  for(const p of r.s.players)if(!p.bot)r.seen[p.token]=Date.now();
  if(r.s.phase==='result'){advance(r);continue;}
  const view=r.view(r.s.phase==='play'?r.s.turn:r.s.players.findIndex((p,i)=>r.options(i).length));
  const id=ai.choose(view,2);
  assert(id);
  // The production AI tick uses the same act() and snapshot transaction.
  r._aiPlan={key:[r.s.audioRoom,r.s.version,r.s.phase,view.you,r.s.audioSeq].join(':'),until:0};
  const reply=r.tick();
  assert.equal(reply.action,id,reply.error);
  actions++;
  if(measure){
   const start=performance.now();
   JSON.stringify(r.s);
   const ms=performance.now()-start;slowest=Math.max(slowest,ms);totalMs+=ms;count++;
  }
 }
 r.save=save;
 return {actions,biggest,slowest,totalMs,count};
}
function request(r,seat,matchSeq=r.s.matchSeq,extra={}){
 return r.dispatch({op:'paipu',roomId:r.s.audioRoom,token:r.s.players[seat].token,matchSeq,...extra});
}
function doubleRon(Type){
 const r=setup({Type,wall:fixedWall(4,['m123p123s123z1112','m456p456s456z2224','m789p789s789z3334'],['z4'])});
 action(r,0,'riichi:z4_');respond(r,[1,'ron'],[2,'ron']);
 return r;
}
function pao(Type,beforePlay){
 const r=setup({Type,wall:fixedWall(4,['m123p123z1556677'],[null,'z5',null,'z6',null,null,'z7',null,null,null,'z1'])});
 if(beforePlay)beforePlay(r);
 skip(r,1);
 for(const [source,tile,after] of [[1,'z5','p1'],[2,'z6','p2'],[3,'z7','p3']]){
  assert.equal(r.s.turn,source);
  discard(r);
  const pon=r.options(0).find(a=>a.kind==='pon'&&a.meld.startsWith(tile));
  assert(pon);
  respond(r,[0,pon.id]);
  discard(r,after);respond(r);
  if(source<3)skip(r,source);
 }
 skip(r,3);
 action(r,0,'tsumo');
 return r;
}
module.exports={seeded,fixedWall,setup,op,action,discard,respond,skip,advance,finishWithAi,request,doubleRon,pao};
