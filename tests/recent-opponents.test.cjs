const {test}=require('node:test');
const assert=require('node:assert/strict');
const fs=require('node:fs');
const path=require('node:path');
globalThis.Majiang=require('../app/src/main/assets/core.js');
const {Room}=require('../app/src/main/assets/engine.js');

const card=(id,fields={})=>({schema:1,playerId:String(id),titleId:'traveler',rank4:{level:3,points:42},...fields});
const ids=reply=>reply.state.result?.recentOpponents?.map(c=>c.playerId);
function command(room,op,input={}){
 const reply=room.dispatch({op,version:room.s?.version,...input});
 assert(reply.ok,reply.error);
 return reply;
}
function setup(n=4,publicCard=card(100000001)){
 const room=new Room('friend-test');
 const host=command(room,'create',{host:'friend-test',name:'云间',n,rounds:1,publicCard}).token;
 const join=(number,publicCard=card(number))=>command(room,'join',{pin:room.s.pin,name:'牌友'+number,publicCard}).token;
 const start=()=>command(room,'start',{token:host,fillBots:true});
 return {room,host,join,start};
}
function finish(room,terminal=true){
 const s=room.s;
 if(terminal)s.players[0].score=-1;
 room.finish({title:'对战测试',delta:s.players.map(()=>0),details:[],repeat:false,draw:true});
 assert.equal(s.result.matchOver,terminal);
}

test('both packaged recent opponents engines are byte-identical',()=>{
 const root=path.resolve(__dirname,'..');
 assert(fs.readFileSync(path.join(root,'app/src/main/assets/engine.js')).equals(
  fs.readFileSync(path.join(root,'unity/Assets/Plugins/Android/riichi-host.androidlib/assets/engine.js'))));
});

test('cards stay private during lobby, play and non-terminal result polls',()=>{
 const {room,host,join,start}=setup();
 join(100000002);
 const verify=()=>{
  const json=JSON.stringify(command(room,'state',{token:host}));
  assert.doesNotMatch(json,/"(?:publicCard|recentOpponents|playerId)"\s*:/);
 };
 verify();start();verify();finish(room,false);verify();
});

test('terminal cards are receiver-filtered and the acknowledged snapshot stays frozen',()=>{
 const {room,host,join,start}=setup();
 const guest=join(100000002), other=join(100000003);
 start();
 command(room,'profile',{token:guest,publicCard:card(100000002,{rank4:{level:6,points:99}})});
 finish(room);
 const poll=(token,ack)=>command(room,'state',{token,recentOpponentsAck:ack});
 const first=poll(host);
 const key=first.state.audioRoom+':'+first.state.matchSeq;
 assert.equal(first.state.result.recentOpponentsAt,room.s.resultFinishedAt);
 assert.deepEqual(ids(first).sort(),['100000002','100000003']);
 assert.deepEqual(ids(poll(guest)).sort(),['100000001','100000003']);
 assert.deepEqual(ids(poll(other)).sort(),['100000001','100000002']);
 assert.equal(ids(poll('wrong-token')),undefined);
 command(room,'profile',{token:guest,publicCard:card(100000002,{rank4:{level:12}})});
 assert.deepEqual(poll(host,'wrong:'+first.state.matchSeq).state.result.recentOpponents,first.state.result.recentOpponents);
 assert.equal(first.state.result.recentOpponents.find(c=>c.playerId==='100000002').rank4.level,6);
 assert.equal(ids(poll(host,key)),undefined);
 assert.equal(ids(poll(host)),undefined);
 assert.equal(ids(poll(guest)).length,2);
 room.advanceResult();finish(room);
 assert.equal(ids(poll(host,key)).length,2);
});

test('legacy clients can play without receiving or creating recent cards',()=>{
 const {room,host,join,start}=setup();
 const legacy=join(100000002,null), guest=join(100000003);
 start();finish(room);
 assert.deepEqual(ids(command(room,'state',{token:host})),['100000003']);
 assert.equal(ids(command(room,'state',{token:legacy})),undefined);
 assert.deepEqual(ids(command(room,'state',{token:guest})),['100000001']);
 const oldHost=setup(3,null);
 const outsider=oldHost.join(100000002);
 oldHost.start();finish(oldHost.room);
 assert.equal(ids(command(oldHost.room,'state',{token:outsider})),undefined);
});

test('cleaned snapshots validate identity, bounded fields, modes, placements and tiles',()=>{
 const best={tile:'z7',tiles:['m0','p4','z1'],melds:['m1-23','z555+','p111+1'],limit:'倍满',ron:true,secret:'private',fu:-50,defen:16000};
 const mode={n:3,category:'friend',totals:{wins:12,hands:60,tsumo:-1,ura:1.5,places:[22,2,3,4,5],privateKey:12},
  highlights:{yakuman:1,counter:200},best,places:[1,2,3,4,...Array(49).fill(2)]};
 const {room,host,join,start}=setup();
 join(100000002,card(100000002,{name:'spoof',character:'saber',skin:999,headFrame:'fake',titleId:'evil',
  rank4:{level:100,points:2.4},peak4:1,avatar:'jpeg',remark:'private',token:'hidden',
  modes:[mode,mode,{...mode,n:4,category:'competition',best:{...best,tiles:['z9']}},{...mode,n:5},{...mode,category:'custom'}]}));
 start();finish(room);
 const c=command(room,'state',{token:host}).state.result.recentOpponents[0];
 assert.equal(c.name,'牌友100000002');
 assert.equal(c.character,'yiji');
 assert.equal(c.skin,400101);
 assert.equal(c.headFrame,'');
 assert.equal(c.titleId,'traveler');
 assert.deepEqual(c.rank4,{level:64,points:0});
 assert.equal(c.peak4,64);
 for(const field of ['avatar','remark','token'])assert(!(field in c));
 assert.equal(c.modes.length,2);
 const result=c.modes[0];
 assert.deepEqual(result.totals,{wins:12,hands:60,places:[22,2,3,4]});
 assert.deepEqual(result.highlights,{yakuman:1});
 assert.deepEqual(result.places,Array(49).fill(2));
 assert.deepEqual(result.best.melds,best.melds);
 assert.equal(result.best.fu,0);
 assert(!('secret' in result.best));
 assert(!('best' in c.modes[1]));
});

test('oversized UTF-8 input keeps only public fields and the result stays below 6 KiB',()=>{
 const best={tile:'z7',tiles:Array(14).fill('m0'),melds:Array(4).fill('p111+1'),
  limit:'6倍役满',ron:true,defen:1000000000,fu:200,fanshu:128,damanguan:16};
 const totals=Object.fromEntries('matches hands wins tsumo dealIns riichi calls winTurns winPoints ura'.split(' ').map(x=>[x,1000000000]));
 totals.places=Array(1000).fill(1000000000);
 const highlights=Object.fromEntries('yakuman kazoe sanbaiman baiman nagashi doubleRiichi'.split(' ').map(x=>[x,1000000000]));
 const modes=['ranked','friend','competition'].flatMap(category=>[3,4].map(n=>({n,category,totals,highlights,best,places:Array(5000).fill(1)})));
 const {room,host,join,start}=setup();
 join(100000002,card(100000002,{modes,unknown:'牌'.repeat(10000)}));
 start();finish(room);
 const c=command(room,'state',{token:host}).state.result.recentOpponents[0];
 assert(Buffer.byteLength(JSON.stringify(c),'utf8')<=6144);
 assert.equal(c.playerId,'100000002');
 assert(!('unknown' in c));
 assert.equal(c.modes.length,6);
 assert(c.modes.every(m=>m.places.length===50&&m.totals.places.length===4));
});

test('replacement must start a hand with the receiver and departed humans remain eligible',()=>{
 const {room,host,join,start}=setup();
 const early=join(100000002);
 start();
 command(room,'leaveMatch',{token:early});
 const middle=join(100000003);
 finish(room,false);room.advanceResult();
 const late=join(100000004);
 finish(room);
 assert.deepEqual(ids(command(room,'state',{token:host})).sort(),['100000002','100000003']);
 assert.deepEqual(ids(command(room,'state',{token:middle})),['100000001']);
 assert.equal(ids(command(room,'state',{token:late})),undefined);
});

test('resume redelivers after disconnect and host restart until that seat acknowledges',()=>{
 const {room,host,join,start}=setup(3);
 const guest=join(100000002);
 start();
 command(room,'presence',{token:guest,present:false});
 finish(room);
 let saved;
 const restored=new Room('friend-test',x=>{saved=x;},JSON.stringify(room.s));
 const resumed=command(restored,'resume',{token:guest,room:room.s.audioRoom});
 assert.deepEqual(ids(resumed),['100000001']);
 command(restored,'state',{token:guest,recentOpponentsAck:room.s.audioRoom+':'+room.s.matchSeq});
 const restoredAgain=new Room('friend-test',undefined,saved);
 assert.equal(ids(command(restoredAgain,'state',{token:guest})),undefined);
 assert.deepEqual(ids(command(restoredAgain,'state',{token:host})),['100000002']);
});
