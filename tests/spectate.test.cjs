const {test}=require('node:test');
const assert=require('node:assert/strict');
const fs=require('node:fs');
globalThis.Majiang=require('../app/src/main/assets/core.js');
const {Room}=require('../app/src/main/assets/engine.js');

const hostKey='spectate-test';
const card=(playerId,level=0)=>({schema:1,playerId,rank3:{level},rank4:{level},titleId:'traveler'});

function setup(delay, n=4, name='房主'){
 let now=1000, saved;
 const room=new Room(hostKey, json=>{saved=json;}, null, ()=>now);
 const request=(op,fields={})=>room.dispatch({op,version:room.s?.version,...fields});
 const command=(op,fields)=>{
  const reply=request(op,fields);
  assert.equal(reply.ok,true,JSON.stringify(reply));
  return reply;
 };
 const host=command('create',{host:hostKey,n,name,rounds:2,spectate:delay,publicCard:card('100000001')}).token;
 const join=(name='牌友',extra={})=>command('join',{name,pin:room.s.pin,publicCard:card('100000002'),...extra}).token;
 const start=()=>command('start',{token:host,fillBots:true});
 const enter=(extra={})=>request('spectate',{roomId:room.s.audioRoom,pin:room.s.pin,matchSeq:room.s.matchSeq,...extra});
 const state=(spectatorToken,extra={})=>request('spectatorState',{spectatorToken,...extra});
 return {room,host,join,start,enter,state,request,command,
  advance:ms=>{now+=ms;}, saved:()=>saved, now:()=>now};
}

test('spectate setting is validated, persisted and defaults to zero for old clients and saves',()=>{
 for(const delay of [undefined,0,120,300,-1]){
  const {room,host,saved}=setup(delay);
  assert.equal(room.view(0).spectate,delay??0);
  assert.equal(JSON.parse(saved()).spectate,delay??0);
  const old=JSON.parse(saved());delete old.spectate;delete old.createdAt;
  const restored=new Room(hostKey,null,JSON.stringify(old));
  assert.equal(restored.dispatch({op:'state',token:host}).state.spectate,0);
  assert(restored.listing().createdAt>0);
 }
 for(const spectate of [null,'120',1,-120,60,300.1]){
  const room=new Room(hostKey);
  assert.equal(room.dispatch({op:'create',host:hostKey,n:4,spectate}).code,'SPECTATE_SETTING');
  assert.equal(room.s,null);
 }
 assert(fs.readFileSync('app/src/main/assets/engine.js').equals(fs.readFileSync(
  'unity/Assets/Plugins/Android/riichi-host.androidlib/assets/engine.js')));
});

test('UDP summary is a bounded allowlist even with four escaped names',()=>{
 const {room,command,join,start,host}=setup(0,4,'\n'.repeat(12));
 const joins=['\x00'.repeat(12),'𠮷'.repeat(6),'龘'.repeat(12)];
 joins.forEach((name,i)=>join(name,{publicCard:card(String(100000010+i),64)}));
 const before=room.listing();
 assert.equal(before.phase,'lobby');
 assert.equal(before.players.length,4);
 assert.equal(room.listingJson(),JSON.stringify(before));
 start();
 command('resourceOffer',{token:host,resourceShare:{port:9999,ticket:'a'.repeat(32),hashes:['f'.repeat(64)]}});
 const listing=room.listing();
 assert.deepEqual(Object.keys(listing).sort(),['roomId','pin','n','rounds','category','phase','matchSeq',
  'createdAt','startedAt','spectate','players'].sort());
 assert.equal(listing.phase,'playing');
 for(const p of listing.players)
  assert.deepEqual(Object.keys(p).sort(),['seat','name','bot','character','skin','titleId','rank3','rank4'].sort());
 const packet='YUNJIAN-LIST/1 0123456789abcdef '+JSON.stringify(listing);
 assert(Buffer.byteLength(packet)<=1200);
 assert.doesNotMatch(packet,/"(?:hand|token|recovery|avatar|playerId|ticket|publicCard)"\s*:/);
 assert.equal(room.dispatch({op:'listing'}).ok,false);
});

for(const delay of [0,120,300]){
 test(`delay ${delay} serves the eligible frame at the exact boundary`,()=>{
  const {room,start,enter,state,advance,command,host}=setup(delay);
  assert.equal(enter().code,'SPECTATE_ENDED');
  advance(1);
  start();
  if(delay){
   assert.equal(enter().retryAfterMs,delay*1000);
   advance(delay*1000-1);
   const waiting=enter();
   assert.equal(waiting.code,'SPECTATE_WAIT');
   assert.equal(waiting.retryAfterMs,1);
   assert.equal(room.observers.size,0);
   advance(1);
  }
  const first=enter();
  assert.equal(first.ok,true);
  assert.equal(first.state.spectator,true);
  assert.equal(first.state.players[0].profile,undefined);
  advance(1);
  assert.equal(state(first.spectatorToken).seq,first.seq);
  command('profile',{token:host,profile:{set:true,rank4:10}});
  if(delay){
   let remaining=delay*1000-1;
   while(remaining>20000){advance(20000);remaining-=20000;assert.equal(state(first.spectatorToken).seq,first.seq);}
   advance(remaining);
   assert.equal(first.seq,state(first.spectatorToken).seq);
   assert.equal(enter().state.players[0].profile,undefined);
   advance(1);
   assert.equal(enter().state.players[0].profile.rank4,10);
  }else{
   assert.equal(state(first.spectatorToken).state.players[0].profile.rank4,10);
  }
 });
}

test('observer limit, leave, elapsed expiry, read-only credentials and disabled rooms',()=>{
 const disabled=setup(-1);
 assert.equal(disabled.room.listing().phase,'lobby');
 disabled.start();
 assert.equal(disabled.room.listing(),null);
 assert.equal(disabled.enter().code,'SPECTATE_DISABLED');
 const {room,host,start,enter,state,request,advance}=setup(0);
 start();
 const sessions=Array.from({length:8},()=>enter().spectatorToken);
 assert(sessions.every(Boolean));
 assert.equal(new Set(sessions).size,8);
 assert.equal(enter().code,'SPECTATE_FULL');
 for(const op of ['action','emote','ready','join','resume']){
  assert.equal(request(op,{token:sessions[0],pin:room.s.pin}).code,'SPECTATE_READ_ONLY');
  assert.equal(request(op,{token:host,spectatorToken:sessions[0]}).code,'SPECTATE_READ_ONLY');
 }
 assert.equal(request('spectatorLeave',{spectatorToken:sessions[0]}).ok,true);
 assert.equal(state(sessions[0]).code,'SPECTATE_SESSION');
 assert(enter().ok);
 advance(29999);
 assert(state(sessions[1]).ok);
 assert.equal(enter().code,'SPECTATE_FULL');
 advance(1);
 assert.equal(state(sessions[2]).code,'SPECTATE_SESSION');
 assert.equal(room.observers.size,1);
 for(let i=0;i<7;i++)assert(enter().ok);
 assert.equal(enter().code,'SPECTATE_FULL');
});

test('only the selected hand is sent and the unchanged cache includes seat and waits',()=>{
 const {room,start,enter,state}=setup(0,3);
 start();
 const first=enter(), credential=first.spectatorToken;
 assert.deepEqual(first.state.hand,room.view(0).hand);
 assert.deepEqual(first.state.options,[]);
 assert.deepEqual(state(credential,{sinceSeq:first.seq}),{ok:true,unchanged:true,seq:first.seq});
 for(let seat=1;seat<3;seat++){
  const switched=state(credential,{seat,sinceSeq:first.seq});
  assert.equal(switched.seq,first.seq);
  assert.equal(switched.state.you,seat);
  assert.deepEqual(switched.state.hand,room.view(seat).hand);
  assert.deepEqual(switched.state.openingHand,room.view(seat).openingHand);
  assert.deepEqual(switched.state.waitDetails,[]);
  assert.doesNotMatch(JSON.stringify(switched.state.players),/"(?:hand|dealt|options|recovery|avatar|playerId)"\s*:/);
  assert.doesNotMatch(JSON.stringify(switched.state),/"(?:token|resourcePeers|recovery|recentOpponents|emoteCooldownMs)"\s*:/);
  const withWaits=state(credential,{seat,sinceSeq:first.seq,wantWaits:true});
  assert.deepEqual(withWaits.state.waitDetails,room.view(seat).waitDetails);
  assert.equal(state(credential,{seat,sinceSeq:first.seq,wantWaits:true}).unchanged,true);
  assert.equal(state(credential,{seat,sinceSeq:first.seq,wantWaits:false}).state.you,seat);
 }
 assert.equal(state(credential,{seat:3}).code,'SPECTATE_SEAT');
});

test('a delayed token follows its old match through the terminal frame after continuation',()=>{
 const {room,host,start,enter,state,advance,command}=setup(120);
 start();
 const oldMatch=room.s.matchSeq;
 advance(120000);
 const first=enter();
 assert(first.ok);
 advance(300);
 room.s.players[0].score=-1;
 room.finish({title:'终局',delta:[0,0,0,0],details:[],repeat:false,draw:true});
 room.captureObserverFrame();
 assert.equal(room.listing(),null);
 command('ready',{token:host,handSeq:room.s.handSeq});
 assert.equal(room.s.matchSeq,oldMatch+1);
 for(let elapsed=0;elapsed<120000;elapsed+=20000){
  const old=state(first.spectatorToken);
  assert.equal(old.state.matchSeq,oldMatch);
  assert.equal(old.state.phase,'play');
  advance(20000);
 }
 const last=state(first.spectatorToken);
 assert.equal(last.state.matchSeq,oldMatch);
 assert.equal(last.state.result.matchOver,true);
 assert.equal(last.state.result.title,'终局');
 assert(!last.state.result.recentOpponents);
 assert.equal(enter().state.matchSeq,oldMatch+1);
 command('leaveMatch',{token:host});
 assert.equal(state(first.spectatorToken).code,'SPECTATE_SESSION');
});

test('restoring a saved match starts a fresh monotonic delay window',()=>{
 const {room,start,enter,advance,saved,now}=setup(300);
 start();
 advance(300000);
 const session=enter();
 assert(session.ok);
 assert.doesNotMatch(saved(),/"(?:observers|history|spectatorToken|waitDetails)"\s*:/);
 let bootNow=5;
 const restored=new Room(hostKey,null,saved(),()=>bootNow);
 const watch=()=>restored.dispatch({op:'spectate',pin:room.s.pin,roomId:room.s.audioRoom,matchSeq:room.s.matchSeq});
 assert(now()>bootNow);
 assert.equal(restored.dispatch({op:'spectatorState',spectatorToken:session.spectatorToken}).code,'SPECTATE_SESSION');
 assert.equal(watch().retryAfterMs,300000);
 bootNow+=299999;
 assert.equal(watch().retryAfterMs,1);
 bootNow++;
 assert(watch().ok);
});

test('history evicts by bytes and by frame count without disclosing a newer frame',()=>{
 const {room,start,enter,advance}=setup(300);
 start();
 // Oversize public events exercise the byte quota much sooner than the frame quota.
 room.s.log=['龘'.repeat(38000)];
 for(let i=0;i<100;i++){
  advance(250);room.s.version++;room.captureObserverFrame();
 }
 assert(room.history.bytes<=8*1024*1024);
 assert(room.history.length<100);
 assert.equal(room.history.bySeq.has(1),false);
 advance(275000);
 assert.equal(enter().code,'SPECTATE_WAIT');
 advance(30000);
 assert(enter().ok);
 const history=room.history;
 // Critical frames can outnumber the regular 250 ms sampling cadence.
 let t=0;
 for(let i=0;i<2070;i++)history.add({t:room.observerNow()+(t+=1),matchSeq:room.s.matchSeq,edge:true},{},[],[],()=>false);
 assert.equal(history.length,2048);
 assert.equal(history.bySeq.size,2048);
 assert(history.bytes<=8*1024*1024);
});

test('playerCard authorizes other human seats and keeps delayed card identity tied to the served frame',()=>{
 const {room,host,join,start,enter,advance,command,request,state}=setup(120,3);
 const guest=join();
 join('第三家',{publicCard:card('100000004')});
 assert.equal(request('playerCard',{token:host,seat:1}).code,'CARD_FORBIDDEN');
 start();
 const seat=room.s.players.findIndex(p=>p.token===guest);
 assert.equal(request('playerCard',{token:'outsider',seat}).code,'CARD_FORBIDDEN');
 assert.equal(request('playerCard',{token:host,seat:0}).code,'CARD_UNAVAILABLE');
 assert.equal(request('playerCard',{token:host,seat}).publicCard.playerId,'100000002');
 advance(200);
 command('leaveMatch',{token:guest});
 assert.equal(request('playerCard',{token:guest,seat:0}).code,'CARD_FORBIDDEN');
 assert.equal(request('playerCard',{token:host,seat}).code,'CARD_UNAVAILABLE');
 const replacement=join('替补',{publicCard:card('100000003')});
 const replacementSeat=room.s.players.findIndex(p=>p.token===replacement);
 assert.equal(replacementSeat,seat);
 advance(119800);
 const delayed=enter();
 assert(delayed.ok);
 const req={spectatorToken:delayed.spectatorToken,seq:delayed.seq,seat};
 assert.equal(request('playerCard',req).publicCard.playerId,'100000002');
 assert.equal(request('playerCard',{...req,seq:delayed.seq+1}).code,'CARD_FRAME');
 advance(200);
 const newFrame=state(delayed.spectatorToken);
 assert.equal(request('playerCard',{...req,seq:newFrame.seq}).publicCard.playerId,'100000003');
 const ai=setup(0);ai.start();
 const observer=ai.enter();
 assert.equal(ai.request('playerCard',{spectatorToken:observer.spectatorToken,seq:observer.seq,seat:1}).code,'CARD_UNAVAILABLE');
});

test('quick join checks the exact instance, lobby phase and capacity before changing any seat',()=>{
 const {room,start,join,request,saved}=setup(-1,3);
 const fields={pin:room.s.pin,roomId:room.s.audioRoom,requireLobby:true,name:'新玩家'};
 const original=saved();
 assert.equal(request('join',{...fields,roomId:'0000000000000000'}).code,'ROOM_CHANGED');
 assert.equal(saved(),original);
 assert(request('join',fields).ok);
 join();
 const filled=saved();
 assert.equal(request('join',{...fields,name:'第三个访客'}).code,'ROOM_FULL');
 assert.equal(saved(),filled);
 start();
 const started=saved();
 assert.equal(request('join',{...fields,name:'第三个访客'}).code,'ROOM_STARTED');
 assert.equal(saved(),started);
});

test('public medal counts are optional, bounded and resolved from the served historical card',()=>{
 const {room,host,join,start,request,command,enter,state,advance}=setup(120,3);
 const guest=join('牌友',{publicCard:{...card('100000002'),achievements:{gold:1,silver:2,bronze:3,privateCount:20}}});
 start();
 const seat=room.s.players.findIndex(p=>p.token===guest);
 const before=request('playerCard',{token:host,seat}).publicCard;
 assert.deepEqual(before.achievements,{gold:1,silver:2,bronze:3});
 assert.equal(request('playerCard',{token:guest,seat:0}).publicCard.achievements,undefined);
 advance(300);
 command('profile',{token:guest,publicCard:{...card('100000002'),achievements:{gold:99999,silver:3,bronze:5}}});
 assert.deepEqual(request('playerCard',{token:host,seat}).publicCard.achievements,{gold:999,silver:3,bronze:5});
 assert(!JSON.stringify(room.listing()).includes('achievements'));
 advance(119700);
 const observer=enter();
 assert(observer.ok);
 const query={spectatorToken:observer.spectatorToken,seat};
 assert.deepEqual(request('playerCard',{...query,seq:observer.seq}).publicCard.achievements,before.achievements);
 advance(300);
 assert.deepEqual(request('playerCard',{...query,seq:state(observer.spectatorToken).seq}).publicCard.achievements,
  {gold:999,silver:3,bronze:5});
 command('profile',{token:guest,publicCard:{...card('100000002'),achievements:{gold:1,silver:-1,bronze:3}}});
 assert.equal(request('playerCard',{token:host,seat}).publicCard.achievements,undefined);
});

test('three- and four-seat settlements keep scores and transfers in engine seat order for all views',()=>{
 for(const n of [3,4]){
  const {room,host,start,enter,state,request,advance}=setup(0,n);
  start();
  const observer=enter();
  assert(observer.ok);
  const winner=n-1;
  room.s.players[winner].river.push({tile:'s9',called:false});
  room.exhaust();
  room.s.version++;
  advance(300);
  room.captureObserverFrame();
  const player=request('state',{token:host}).state;
  const startPoints=n===3?35000:25000;
  assert(player.result.draw && !player.result.matchOver && player.result.delta[winner]>0);
  for(let perspective=0;perspective<n;perspective++){
   const result=state(observer.spectatorToken,{seat:perspective}).state;
   assert.equal(result.you,perspective);
   assert.equal(result.version,player.version);
   assert.deepEqual(result.result.delta,player.result.delta);
   for(let seat=0;seat<n;seat++){
    assert.equal(result.players[seat].name,player.players[seat].name);
    assert.equal(result.players[seat].score,player.players[seat].score);
    assert.equal(result.players[seat].score-result.result.delta[seat],startPoints);
   }
  }
 }
});
