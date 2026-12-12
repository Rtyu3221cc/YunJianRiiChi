// Preview host for SpectateTableReview.cs. All fixtures and credentials live in memory.
const http = require('node:http');
globalThis.Majiang = require('../app/src/main/assets/core.js');
const {Room, tiles} = require('../app/src/main/assets/engine.js');

const hostKey = 'spectate-review-local';
let room, seats, tally, ownerToken, holdNextCard, finishHeldCard;

function command(op, fields) {
 const reply = room.dispatch({op, version: room.s?.version, ...fields});
 if (!reply.ok) throw Error(reply.error);
 return reply;
}

function fixture(n) {
 if(finishHeldCard)finishHeldCard(false);
 holdNextCard=false;
 finishHeldCard=null;
 room = new Room(hostKey);
 tally = {actions:0, ready:0, leaves:0, cards:0, waitOn:0, waitOff:0};
 ownerToken = command('create', {n, rounds:2, host:hostKey, name:'桌東', character:'yiji', skin:400101}).token;
 const card = {
  schema:1, playerId:'100000713', titleId:'traveler', rank3:{level:16,points:900}, rank4:{level:11,points:310},
  achievements:{gold:3,silver:9,bronze:31},
  modes:[3,4].map(n=>({n,category:'friend',totals:{hands:60,wins:18,tsumo:7,calls:16,riichi:19,
   dealIns:5,winPoints:78000,winTurns:149,places:[7,5,5,3]},highlights:{yakuman:1,baiman:2},
   places:[1,2,1,3,1,2,2,1,1,3,2,1],
   best:{tile:'z1',tiles:['p1','p2','p3','p4','p5','p6','s1','s2','s3','z1','z1','z1','z2','z2'],
    melds:[],limit:'满贯',fanshu:5,fu:40,defen:8000}}))
 };
 const guest = command('join', {pin:room.s.pin,name:'星海旅人',character:'erjietang',skin:400201,publicCard:card}).token;
 command('start',{token:ownerToken,fillBots:true});
 const humanSeat=room.s.players.findIndex(p=>p.token===guest);
 const botSeat=room.s.players.findIndex(p=>p.bot);
 room.s.turn=botSeat;
 room.s.players[0].hand=n===3?'p123456s123z1122':'m123p123s123z1122';
 room.s.players[humanSeat].hand='p123789s789z3366';
 room.s.players[botSeat].hand='p123456s123z1122s9';
 for(let seat=0;seat<n;seat++){
  const player=room.s.players[seat];
  if(seat!==0&&seat!==humanSeat&&seat!==botSeat)player.hand='m789p456s123z4455';
  player.dealt=tiles(globalThis.Majiang.Shoupai.fromString(player.hand));
 }
 room.s.version++;
 room.captureObserverFrame();
 seats={humanSeat,botSeat};
 return {ok:true,listing:room.listing(),...seats};
}

function review(input) {
 switch(input.op){
  case 'fixture': return fixture(input.n===3?3:4);
  case 'counts': return {ok:true,...tally,cardHeld:!!finishHeldCard};
  case 'player-state': return command('state',{token:ownerToken});
  case 'hold-card':
   if(holdNextCard||finishHeldCard)throw Error('A playerCard reply is already on hold');
   holdNextCard=true;
   return {ok:true};
  case 'release-card':
  case 'fail-card': {
   if(!finishHeldCard)throw Error('No playerCard reply is on hold');
   const release=finishHeldCard;
   finishHeldCard=null;
   release(input.op==='fail-card');
   return {ok:true};
  }
  case 'discard': {
   const seat=room.s.turn, option=room.options(seat).find(x=>x.kind==='discard'&&x.id.endsWith('_'));
   if(!option)throw Error('Fixture turn has no drawn discard');
   room.act(seat, option.id);
   room.s.version++;
   room.captureObserverFrame();
   return {ok:true,audioSeq:room.s.audioSeq};
  }
  case 'draw':
  case 'end':
   if(input.op==='draw')room.s.players[seats.botSeat].river=[{tile:'s9',called:false}];
   if(input.op==='end')room.s.players[0].score=-10000;
   room.exhaust();
   room.s.version++;
   room.captureObserverFrame();
   return {ok:true};
  case 'advance':
   room.advanceResult();
   room.s.version++;
   room.captureObserverFrame();
   return {ok:true};
  case 'close':
   room.s=null;
   room.captureObserverFrame();
   return {ok:true};
  default: return {ok:false,error:'Unknown review operation'};
 }
}

function start(port = 8765) {
 const server=http.createServer(async (request,response)=>{
  let result;
  try {
   if(request.method!=='POST'||!['/api','/review'].includes(request.url))throw Error('Unknown preview route');
   let payload='';
   for await(const chunk of request){payload+=chunk;if(payload.length>65536)throw Error('Preview request is too large');}
   const input=JSON.parse(payload);
   if(request.url==='/review')result=review(input);
   else if(!room)result={ok:false,code:'ROOM_CHANGED',error:'Fixture required'};
   else {
    if(input.op==='action')tally.actions++;
    if(input.op==='ready'||input.op==='next')tally.ready++;
    if(input.op==='spectatorLeave')tally.leaves++;
    if(input.op==='playerCard')tally.cards++;
    if(input.op==='spectatorState')tally[input.wantWaits?'waitOn':'waitOff']++;
    result=room.dispatch(input);
    if(input.op==='playerCard'&&holdNextCard){
     holdNextCard=false;
     const failed=await new Promise(resolve=>{
      finishHeldCard=resolve;
      response.once('close',()=>{
       if(finishHeldCard===resolve)finishHeldCard=null;
       resolve(false);
      });
     });
     if(failed)result={ok:false,code:'CARD_UNAVAILABLE',error:'暫時無法取得玩家資料'};
    }
   }
  }catch(error){result={ok:false,error:String(error.message||error)};}
  if(response.destroyed)return;
  response.writeHead(200,{'Content-Type':'application/json; charset=utf-8','Connection':'close'});
  response.end(JSON.stringify(result));
 });
 return server.listen(port, '127.0.0.1');
}

if(require.main===module)start().on('listening',()=>console.log('Spectate preview host listening on 127.0.0.1:8765'));
module.exports={start};
