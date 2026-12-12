const assert=require('node:assert/strict');
const {test}=require('node:test');
const fs=require('node:fs');
const {gunzipSync}=require('node:zlib');
const {projectFrames,projectHandSummaries}=require('./paipu-projector.cjs');
const {seeded,fixedWall,setup,op,action,discard,respond,skip,advance,finishWithAi,request,doubleRon,pao}=require('./paipu-games.cjs');
const {Room}=require('../app/src/main/assets/engine.js');

// Exclude inputs/transport (credentials, resource setup, options, discardHints,
// ready, online, network version after commit, listing, heartbeats and timers),
// emotes, lobby-only fields, live-updated profile/avatars, and unrelated stats.
// yakumanIndicator can use live discardHints; committed wait ratings are compared.
function comparable(v){
 const fields=['phase','you','host','n','rounds','round','dealer','honba','sticks','turn','remaining','indicators',
  'last','pending','handSeq','matchSeq','audioRoom','dealtAt','matchStartedAt','openingHand',
  'hand','drawn','waits','waitDetails','furiten','audioSeq','audioEvents','log','version'];
 const pfields=['name','avatar','bot','character','skin','wardrobe','profile','aiLevel','auto','autoReason','takeoverMask',
  'score','wind','riichi','riichiOrder','nuki','river','melds','count'];
 const project=(o,keys)=>Object.fromEntries(keys.map(key=>[key,o[key]]));
 let result=v.result;
 if(result){
  result=project(result,['title','delta','draw','repeat','abort','abortHand','drawDetails','tenpai','revealed','nagashi','matchOver','rules','standings','details']);
  result.details=result.details.map(d=>({...project(d,['seat','from','winSource','tiles','tile','melds','nuki','ura','yaku','limit','ron','name','hand']),
   score:{fu:d.score.fu||0,fanshu:d.score.fanshu||0,damanguan:d.score.damanguan||0,defen:d.score.defen,delta:d.score.delta}}));
  if(result.standings)result.standings=result.standings.map(({seat,place,score,bot,stats})=>({seat,place,score,bot,
   stats:{...project(stats,['riichi','wins','tsumo','dealIns']),highest:stats.highest??stats.best?.limit??''}}));
 }
 return JSON.parse(JSON.stringify({...project(v,fields),players:v.players.map(p=>project(p,pfields)),result}));
}
class ObservedRoom extends Room{
 expected=[];
 lastFrame;
 paipuEvent(kind,...args){
  super.paipuEvent(kind,...args);
  if(!this.s.paipuActive)return;
  this.lastFrame={kind,handSeq:this.s.handSeq,views:this.views()};
  this.expected.push(this.lastFrame);
 }
 dispatch(req){
  const before=this.lastFrame;
  const reply=super.dispatch(req);
  if(reply.ok&&this.lastFrame!==before)this.compareCommitted();
  return reply;
 }
 tick(){
  const before=this.lastFrame,reply=super.tick();
  if(reply.ok&&this.lastFrame!==before)this.compareCommitted();
  return reply;
 }
 views(){return this.s.players.map((_,i)=>comparable(this.view(i)));}
 compareCommitted(){
  const clearVersion=views=>views.map(({version,...view})=>view);
  assert.deepEqual(clearVersion(this.lastFrame.views),clearVersion(this.views()),'final event equals committed action');
 }
 checkProjection(record=this.s.paipuActive||JSON.parse(request(this,0).paipuJson)){
  const observed=this.expected.filter(frame=>record.hands.some(h=>h.handSeq===frame.handSeq));
  const frames=[...projectFrames(record)];
  assert.equal(frames.length,observed.length);
  for(const [i,{kind,handSeq,eventIndex,views}] of frames.entries()){
   assert.equal(kind,observed[i].kind);
   for(const [seat,view] of views.entries()){
    assert.deepEqual(comparable(view),observed[i].views[seat],`hand ${handSeq}, event ${eventIndex} ${kind}, view ${seat}`);
   }
  }
  return frames;
 }
}

test('declaration tile double ron records ordered winners without riichi payment',()=>seeded(1,()=>{
 const r=doubleRon(ObservedRoom),frames=r.checkProjection();
 const result=frames.at(-1).views[0].result;
 assert.equal(result.title,'双响 · 荣和');
 assert.deepEqual(result.details.map(w=>[w.seat,w.from,w.winSource]),[[1,0,'discard'],[2,0,'discard']]);
 assert.equal(frames.find(f=>f.kind==='d').views[0].pending.riichi,true);
 assert(!frames.some(f=>f.kind==='r'));
 assert.deepEqual(result.delta,result.details[0].score.delta.map((v,i)=>v+result.details[1].score.delta[i]));
 const summary=projectHandSummaries(r.s.paipuActive)[0].summary;
 assert.deepEqual(summary.rows.map(({kind,seat,delta})=>[kind,seat,delta]),
  [['ron',1,result.delta[1]],['ron',2,result.delta[2]],['deal-in',0,result.delta[0]]]);
}));

test('robbing an added kong preserves the pon and does not reveal dora or spend a replacement',()=>seeded(2,()=>{
 const wall=fixedWall(4,['m147p55s258z11236',null,'m123789p46s123z22'],[null,null,null,'p5',null,null,null,'p5']);
 const r=setup({wall,Type:ObservedRoom});
 skip(r,3);discard(r);
 const pon=r.options(0).find(a=>a.kind==='pon');
 assert(pon);respond(r,[0,pon.id]);
 discard(r,'m1');respond(r);skip(r,3);
 const kan=r.options(0).find(a=>a.kind==='kan'&&a.meld.startsWith(pon.meld));
 assert(kan);action(r,0,kan.id);respond(r,[2,'ron']);
 const frames=r.checkProjection(),last=frames.at(-1).views[0];
 assert.equal(last.result.details[0].winSource,'kakan');
 assert.equal(last.indicators.length,1);
 assert.deepEqual(last.players[0].melds,[pon.meld]);
 assert.equal(frames.filter(f=>f.kind==='m').length,8);
}));

test('sanma North commits and draws from the live wall, then kokushi robs a separate declaration',()=>seeded(3,()=>{
 const normal=setup({n:3,Type:ObservedRoom,wall:fixedWall(3,['m1199p147s258z123'],['z4','p5'])});
 action(normal,0,'nuki');respond(normal);
 const normalFrames=normal.checkProjection(),last=normalFrames.at(-1).views[0];
 assert.equal(last.players[0].nuki,1);
 assert.equal(last.drawn,'p5');
 assert.equal(normal.s.paipuActive.hands[0].events.at(-1)[1][1],'nuki');
 const robbed=setup({n:3,Type:ObservedRoom,wall:fixedWall(3,[null,'m19p19s19z1123567'],['z4'])});
 action(robbed,0,'nuki');respond(robbed,[1,'ron']);
 const final=robbed.checkProjection().at(-1).views[0];
 assert.equal(final.players[0].nuki,0);
 assert.equal(final.result.details[0].winSource,'nuki');
}));

test('sanma kokushi robs a concealed kong without removing its concealed tiles',()=>seeded(33,()=>{
 const wall=fixedWall(3,['m111','m9p19s19z11234567'],['m1']);
 const r=setup({n:3,wall,Type:ObservedRoom});
 action(r,0,'kan:m1111');respond(r,[1,'ron']);
 const frames=r.checkProjection(),last=frames.at(-1).views[0];
 assert.equal(last.result.details[0].winSource,'ankan');
 assert.equal(last.hand.filter(t=>t==='m1').length,4);
 assert.equal(last.indicators.length,1);
 assert(!frames.some(f=>f.kind==='c'));
}));

test('four kans by two seats flip four dora and abort after the next discard, then dealer repeats',()=>seeded(4,()=>{
 const wall=fixedWall(4,['m1111p1111s1111z1','m2222'],['z7','z6'],['z3','z4','z5','p9']);
 const r=setup({wall,Type:ObservedRoom});
 for(const meld of ['m1111','p1111','s1111']){action(r,0,'kan:'+meld);respond(r);}
 skip(r,1);action(r,1,'kan:m2222');respond(r);
 assert.equal(r.s.phase,'play');
 assert.equal(r.view(0).indicators.length,5);
 discard(r);respond(r);
 assert.equal(r.s.result.title,'四杠散了');
 advance(r);
 const frames=r.checkProjection(),last=frames.at(-1).views[0];
 assert.equal(last.honba,1);
 assert.equal(last.round,0);
 assert.equal(last.dealer,0);
 assert.equal(last.handSeq,2);
 assert.equal(last.audioEvents.length,0);
 assert(last.audioSeq>0);
}));

test('pao score delta and terminal standings survive capture without rescoring',()=>seeded(5,()=>{
 const r=pao(ObservedRoom);
 const final=r.checkProjection().at(-1).views[0];
 assert.equal(final.result.matchOver,true);
 const d=final.result.details[0];
 assert(d.yaku.some(x=>x.name==='大三元'));
 assert.deepEqual(d.score.delta,[48000,0,0,-48000]);
 assert.equal(final.result.standings[0].stats.highest,'役满');
}));

test('terminal eligibility and replay profiles follow a real mid-match takeover and replacement',()=>seeded(15,()=>{
 let old,credential;
 const r=pao(ObservedRoom,room=>{
  old=room.s.players[1].token;
  op(room,1,'autoPlay',{enabled:true});
  op(room,1,'leaveMatch');
  assert.equal(request(room,1).code,'PAIPU_DENIED');
  const joined=op(room,0,'join',{token:'',pin:room.s.pin,name:'晚風',character:'saber',skin:40011003,
   wardrobe:{headFrame:'headframe_22winter'},profile:{rank3:5,rank4:13,title:'旅人',titleId:'traveler'}});
  credential=joined.token;
 });
 const reply=request(r,1);
 assert(reply.ok);
 assert.equal(reply.ownSeat,1);
 assert.equal(request(r,1,1,{token:old}).code,'PAIPU_DENIED');
 const record=JSON.parse(reply.paipuJson);
 assert(!reply.paipuJson.includes(credential));
 assert.equal(record.standings[1].identity,5);
 const frames=r.checkProjection(record);
 assert(frames.find(f=>f.kind==='s').views[0].players[1].auto);
 assert(frames.some(f=>f.views[0].players[1].bot));
 const p=frames.at(-1).views[0].players[1];
 assert.equal(p.name,'晚風');
 assert.equal(p.profile.rank4,13);
 assert.equal(record.replacements[1].rank4.stars,2);
}));

test('last-hand riichi and terminal leftover deposits are credited before sealing',()=>seeded(6,()=>{
 const wall=fixedWall(4,['m147p147s147z1234','m123p234s678z5556'],['m9','z7']);
 const r=setup({Type:ObservedRoom,wall,round:7});
 skip(r,1);action(r,1,'riichi:z7_');respond(r);
 while(r.s.phase!=='result')skip(r,1);
 const frames=r.checkProjection(),result=frames.at(-1).views[1];
 assert.equal(result.result.matchOver,true);
 assert.equal(result.sticks,0);
 const leader=result.result.standings.find(x=>x.place===1);
 assert.equal(leader.seat,2);
 assert.equal(result.result.delta[leader.seat],2000);
 assert.equal(leader.score,27000);
 assert(frames.some(f=>f.kind==='r'));
}));

test('terminal archive survives restart and rematch, stays at two entries and excludes stale seats and spectators',()=>seeded(7,()=>{
 let saved='';
 const r=setup({save:json=>{saved=json;}});
 const old=r.s.players[1].token,session=r.dispatch({op:'spectate',roomId:r.s.audioRoom,pin:r.s.pin,matchSeq:1});
 assert(session.ok);
 assert.equal(request(r,0).code,'PAIPU_GONE');
 op(r,1,'leaveMatch');
 const newcomer=op(r,0,'join',{token:'',pin:r.s.pin,name:'新座位',character:'saber',skin:40011003,
  wardrobe:{stick:'liqi_jade'},profile:{rank3:5,rank4:8}});
 assert.equal(newcomer.state.you,1);
 for(let i=0;i<2;i++){
  // Convert a valid active deal into a terminal nine-terminals draw on save.
  // The fixture tests above use only rules-driven terminal paths.
  r.s.players[3].score=-1;
  r.abort('测试终局');
  r.save(JSON.stringify(r.s));
  assert(request(r,0).ok);
  advance(r);
 }
 r.s.players[3].score=-1;r.abort('测试终局');r.save(JSON.stringify(r.s));
 const restored=new Room('host',null,saved),roomId=restored.s.audioRoom;
 assert.equal(request(restored,0,1).code,'PAIPU_GONE');
 assert(request(restored,0,2).ok);
 assert(request(restored,1,3).ok);
 assert.equal(request(restored,1,3,{token:old}).code,'PAIPU_DENIED');
 assert.equal(request(restored,0,3,{token:session.spectatorToken}).code,'PAIPU_DENIED');
 assert.equal(request(restored,0,3,{spectatorToken:session.spectatorToken}).code,'PAIPU_DENIED');
 assert.equal(request(restored,0,3,{token:'unseated'}).code,'PAIPU_DENIED');
 assert.deepEqual(restored.view(1).paipuMatches,[2,3]);
 assert(!JSON.stringify(request(restored,1,3)).includes(newcomer.token));
 op(restored,1,'leaveMatch');
 assert.equal(request(restored,1,3,{token:newcomer.token}).code,'PAIPU_DENIED');
 const replacement=op(restored,0,'join',{token:'',pin:restored.s.pin,name:'终局后来'});
 assert.equal(request(restored,1,3,{token:replacement.token}).code,'PAIPU_DENIED');
 const token=restored.s.players[0].token;
 op(restored,0,'close');
 assert.equal(restored.dispatch({op:'paipu',token,roomId,matchSeq:3}).code,'PAIPU_GONE');
}));

test('failed action persistence rolls back game, wait delta and archive together; legacy match is unavailable',()=>seeded(8,()=>{
 let fail=false,saved='';
 const wall=fixedWall(4,['m123p123s123z1112','m456p456s456z2224'],['z4']);
 const r=setup({wall,save:json=>{if(fail)throw Error('disk full');saved=json;}});
 const token=r.s.players[0].token,command={op:'action',token,action:'riichi:z4_',version:r.s.version};
 const previous=saved;
 fail=true;
 assert.equal(r.dispatch(command).ok,false);
 assert.equal(JSON.stringify(r.s),previous);
 fail=false;
 assert(r.dispatch(command).ok);
 r.s.players[0].score=-1;r.save(JSON.stringify(r.s));
 const before=saved,legacy=JSON.parse(before);
 for(const key of ['paipuActive','paipuCapture','paipuIdentity'])delete legacy[key];
 const oldRoom=new Room('host',null,JSON.stringify(legacy));
 respond(oldRoom,[1,'ron']);
 assert.equal(request(oldRoom,0).code,'PAIPU_UNAVAILABLE');
 const endedBeforeUpgrade=JSON.parse(JSON.stringify(oldRoom.s));
 delete endedBeforeUpgrade.paipuArchive;
 const afterUpgrade=new Room('host',null,JSON.stringify(endedBeforeUpgrade));
 advance(afterUpgrade);
 assert.equal(request(afterUpgrade,0,1).code,'PAIPU_UNAVAILABLE');
 const room=new Room('host',json=>{if(fail)throw Error('disk full');saved=json;},before);
 const lastSeat=Object.keys(room.s.pending.options).map(Number).at(-1);
 while(room.s.phase==='reaction'){
  const seat=+Object.keys(room.s.pending.options).find(i=>!room.s.pending.replies[i]);
  const req={op:'action',token:room.s.players[seat].token,version:room.s.version,action:seat===1?'ron':'pass'};
  if(seat===lastSeat){
   fail=true;assert.equal(room.dispatch(req).ok,false);assert.equal(JSON.stringify(room.s),saved);
   assert.equal(request(room,0).code,'PAIPU_GONE');fail=false;
  }
  assert(room.dispatch(req).ok);
 }
 assert(request(room,0).ok);
 assert.equal(room.s.paipuArchive.length,1);
}));

test('host tick retries a rolled-back dealer continuation without duplicating the deal',()=>seeded(82,()=>{
 let fail=false,saved;
 const r=setup({wall:fixedWall(4,['m19p19s19z1234567'],['m1']),save:json=>{if(fail)throw Error('disk full');saved=json;}});
 action(r,0,'abort9');
 assert.equal(r.s.result.matchOver,false);
 r.s.players.forEach(p=>p.ready=true);
 r.save(JSON.stringify(r.s));
 fail=true;
 assert.equal(r.tick().ok,false);
 assert.equal(JSON.stringify(r.s),saved);
 fail=false;
 assert(r.tick().ok);
 assert.deepEqual(r.s.paipuActive.hands.map(h=>[h.handSeq,h.round,h.honba]),[[1,0,0],[2,0,1]]);
 assert.deepEqual(r.s.paipuActive.hands[1].events.map(e=>e[0]),['i','m']);
}));

test('a seeded AI game projects every captured action for every perspective',()=>seeded(26,clock=>{
 const r=setup({n:3,bots:true,Type:ObservedRoom});
 const stats=finishWithAi(r,clock);
 assert(stats.actions>100);
 const frames=r.checkProjection();
 assert(frames.some(f=>f.kind==='n'));
 assert(frames.some(f=>f.kind==='p'));
 assert(frames.some(f=>f.views.some(v=>v.waitDetails.some(w=>w.remaining>0))));
}));

test('all six bundled gzip fixtures project and the fallback sample carries unknown cosmetics only',()=>{
 const folder=__dirname+'/fixtures/paipu';
 const files=fs.readdirSync(folder).filter(file=>file.endsWith('.json.gz'));
 assert.equal(files.length,6);
 const records=files.map(file=>[file,JSON.parse(gunzipSync(fs.readFileSync(folder+'/'+file)))]);
 for(const [file,r] of records){
  assert(r.standings.length===r.rules.n,file);
  const final=[...projectFrames(r)].at(-1);
  assert(final.views[0].result.matchOver,file);
 }
 const fallback=records.find(([file])=>file.startsWith('unknown-'))[1];
 assert.equal(fallback.seats[0].character,'paipu-fixture-unknown');
 assert.equal(fallback.seats[0].wardrobe.tileFace,'paipu-fixture-unknown');
});

test('new hands keep distinct salts while legacy records expose a missing salt',()=>{
 const folder=__dirname+'/fixtures/paipu';
 const read=file=>JSON.parse(gunzipSync(fs.readFileSync(folder+'/'+file)));
 const legacy=projectHandSummaries(read('yonma-pao.json.gz'))[0];
 const salted=projectHandSummaries(read('salted/yonma-pao-salt.json.gz'))[0];
 assert.equal(legacy.salt,null);
 assert.match(salted.salt,/^[0-9a-z]{32}$/i);
 const record=read('salted/yonma-pao-salt.json.gz');
 assert.equal(salted.wallCode.length,272);
 assert.equal(salted.wallCode.replace(/(.)(.)/g,'$2$1'),record.hands[0].wall);
 assert.deepEqual(salted.summary.rows.find(row=>row.kind==='pao').delta,-48000);
 seeded(20,()=>{
  const room=setup({red:true,wall:fixedWall(4,['m1199p1199s19z123'],['z4'])});
  action(room,0,'abort9');
  advance(room);
  const record=room.s.paipuActive,{hands}=record;
  assert.equal(hands.length,2);
  assert(hands.every(hand=>/^[0-9a-z]{32}$/i.test(hand.salt)));
  assert.equal(new Set(hands.map(hand=>hand.salt)).size,hands.length);
  assert(projectHandSummaries(record)[1].wallCode.includes('0p'));
 });
});
