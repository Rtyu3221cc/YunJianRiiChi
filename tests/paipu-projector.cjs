// Phase-three reference: apply recorded outcomes, with no rules or scoring dependency.
const clone=value=>JSON.parse(JSON.stringify(value));
const digits=tile=>+(tile[1]==='0'?5:tile[1]);
const ordered=tiles=>tiles.slice().sort((a,b)=>a[0].localeCompare(b[0])||digits(a)-digits(b)||+a[1]-b[1]);
function remove(tiles,tile){
 const index=tiles.indexOf(tile);
 if(index<0)throw Error('Missing concealed tile '+tile);
 tiles.splice(index,1);
}
function handString(tiles,drawn,riichi,melds,call){
 const base=tiles.slice();
 if(drawn)remove(base,drawn);
 const groups=['m','p','s','z'].map(s=>{
  const ranks=ordered(base).filter(t=>t[0]===s).map(t=>t[1]).join('');
  return ranks?s+ranks:'';
 });
 return groups.join('')+(drawn||'')+(riichi?'*':'')+melds.map(m=>','+m).join('')+(call?',':'');
}
function seatView(p,score,wind,aiLevel){
 const {name,avatar,character,skin,wardrobe,bot,auto,autoReason,takeoverMask}=p;
 const profile=p.hasProfile?{set:true,rank3:p.rank3.level,rank4:p.rank4.level,title:p.title,titleId:p.titleId}:null;
 return {name,avatar,character,skin,wardrobe,bot,auto,autoReason,takeoverMask,profile,aiLevel:bot?aiLevel:0,score,wind,
  riichi:0,riichiOrder:0,nuki:0,river:[],melds:[],count:13,ready:false};
}
function* projectFrames(record){
 if(record.v!==1)throw Error('Unknown paipu version');
 const {n,rounds,aiLevel,category,red}=record.rules;
 const identities=record.seats.concat(record.replacements||[]);
 const occupants=record.seats.slice();
 for(const round of record.hands){
  if(round.layout!==1)throw Error('Unknown wall layout');
  const wall=round.wall.match(/../g);
  const initial=Array.from({length:n},(_,i)=>wall.slice(14+i*13,27+i*13));
  const hands=initial.map(a=>a.slice()),drawn=initial.map(()=>null),hints=initial.map(()=>[0,[],false]);
  const {round:roundIndex,dealer,honba,sticks,handSeq,dealtAt,audioStart,scores}=round;
  const players=occupants.map((p,i)=>seatView(p,scores[i],(i-dealer+n)%n,aiLevel));
  const state={n,rounds,aiLevel,round:roundIndex,dealer,honba,sticks,turn:dealer,handSeq,dealtAt,
   audioRoom:record.roomId,roomId:record.roomId,matchSeq:record.matchSeq,matchStartedAt:record.startedAt,
   lobby:{category,red},phase:'play',remaining:wall.length-14-13*n,indicators:[wall[4]],last:null,pending:null,result:null,
   audioSeq:audioStart,audioEvents:[],log:[],options:[],discardHints:[],emotes:[],spectator:true};
  for(const [eventIndex,[kind,args,changes,times,version]] of round.events.entries()){
   let soundIndex=0;
   const sound=(kind,seat,tile=null,riichi=false,extra={})=>{
    const at=times[soundIndex++];
    if(at===undefined)throw Error('Missing audio timestamp for '+kind);
    state.audioEvents.push({id:++state.audioSeq,kind,seat,tile,riichi,...extra,at});
    if(state.audioEvents.length>24)state.audioEvents.shift();
   };
   const log=text=>{state.log.push(text);if(state.log.length>12)state.log.shift();};
   switch(kind){
    case 'i': break;
    case 'm': {
     const [seat,,index]=args,tile=wall[index];
     hands[seat].push(tile);drawn[seat]=tile;state.remaining--;state.turn=seat;state.phase='play';state.pending=null;
     if(eventIndex===1){initial[seat].push(tile);log('开局');}
     break;
    }
    case 'd': {
     const [seat,tile,tsumogiri,riichi,index,waiting]=args,p=players[seat];
     remove(hands[seat],tile);drawn[seat]=null;
     if(riichi)p.riichi=riichi;
     p.river.push({tile,riichi:!!riichi,tsumogiri,called:false});
     state.last={from:seat,tile};state.phase='reaction';state.pending={from:seat,tile,kind:'discard',riichi:!!riichi,waiting:waiting.slice()};
     sound('discard',seat,tile,!!riichi,{riverIndex:index+1});log(p.name+(riichi?' 立直':'')+' 打 '+tile);
     break;
    }
    case 'k': {
     const [kind,from,tile,,waiting]=args;
     state.phase='reaction';state.pending={from,tile,kind,riichi:false,waiting:waiting.slice()};
     break;
    }
    case 'p': state.pending.waiting=state.pending.waiting.filter(i=>i!==args[0]);break;
    case 'r': {
     const [seat]=args,p=players[seat];
     p.score-=1000;state.sticks++;
     sound(p.riichi===2?'double-riichi':'riichi',seat);sound('riichi-stick',seat);
     p.riichiOrder=state.audioSeq;
     break;
    }
    case 'c': {
     const [call,seat,meld,index,from,riverIndex,dora]=args,p=players[seat];
     const consumed=call==='kakan'?[meld.at(-1)]:meld.match(/\d(?![+=-])/g);
     for(const digit of consumed)remove(hands[seat],meld[0]+digit);
     drawn[seat]=null;p.melds[index]=meld;
     const river=riverIndex===null?null:players[from].river[riverIndex];
     if(river)river.called=true;
     if(dora!==null)state.indicators.push(wall[dora]);
     state.pending=null;state.phase='play';state.turn=seat;
     sound(dora!==null?'kan':call,seat,river?.tile||meld.slice(0,2),false,{from,meld,meldKind:call,meldIndex:index});
     log(p.name+' '+({pon:'碰',chi:'吃',minkan:'明杠'}[call]||'开杠'));
     break;
    }
    case 'n': {
     const [seat]=args,p=players[seat];
     remove(hands[seat],'z4');drawn[seat]=null;state.phase='play';state.pending=null;
     sound('nuki',seat,'z4',false,{nuki:++p.nuki});log(p.name+' 拔北');
     break;
    }
    case 's': {
     const [seat,update]=args;
     const identity=typeof update==='number'?identities[update]:{...occupants[seat],...update};
     occupants[seat]=identity;
     const {score,wind,riichi,riichiOrder,nuki,river,melds,count,ready}=players[seat];
     players[seat]={...seatView(identity,score,wind,aiLevel),riichi,riichiOrder,nuki,river,melds,count,ready};
     break;
    }
    case 'f': {
     state.sticks=args[0];state.phase='result';state.pending=null;
     const r=clone(round.result);log(r.title);
     r.delta.forEach((delta,i)=>{players[i].score+=delta;players[i].ready=players[i].bot;});
     for(const win of r.details){
      const {seat,from,winSource,tile}=win,p=players[seat];
      win.ron=winSource!=='tsumo';win.name=p.name;
      win.hand=handString(hands[seat],drawn[seat],p.riichi,p.melds,false);
      sound(win.ron?'ron':'tsumo',seat,tile,false,{from,winSource});
     }
     if(r.drawDetails){
      r.tenpai=r.drawDetails.map(d=>d.tenpai);
      r.revealed=r.drawDetails.map(({seat,tenpai})=>tenpai?
       handString(hands[seat],drawn[seat],players[seat].riichi,players[seat].melds,false):null);
      r.nagashi??=[];
     }
     if(r.matchOver&&record.standings){
      const {n,rounds,start,initialDealer,category}=record.rules;
      r.rules={n,rounds,start,initialDealer,category};
      r.standings=record.standings.map(({seat,place,score,identity,riichi,wins,tsumo,dealIns,highest})=>({
       seat,place,score,bot:identities[identity].bot,stats:{riichi,wins,tsumo,dealIns,highest}
      }));
     }
     state.result=r;
     break;
    }
    default: throw Error('Unknown paipu event '+kind);
   }
   if(times.length!==soundIndex)throw Error('Unconsumed audio timestamps');
   for(const [seat,furiten,details,waiting] of changes)hints[seat]=[furiten,details,waiting];
   for(let i=0;i<n;i++)players[i].count=hands[i].length;
   const views=players.map((_,you)=>{
    const [furiten,details,waiting]=hints[you];
    const waitDetails=details.map(([tile,remaining,flags,ronHan,tsumoHan,yakumanRon,yakumanTsumo])=>({
     tile,remaining,ron:!!(flags&1),tsumo:!!(flags&2),ronHan,tsumoHan,yakumanRon,yakumanTsumo
    }));
    const yakumanIndicator=waitDetails.some(w=>w.yakumanRon||w.yakumanTsumo)?
     (!furiten&&waitDetails.every(w=>w.yakumanRon&&w.yakumanTsumo)?2:1):0;
    return clone({...state,version,you,host:you===0,players,openingHand:initial[you],hand:ordered(hands[you]),drawn:drawn[you],
     furiten:!!furiten,waitDetails,waits:Array.isArray(waiting)?waiting:waiting?waitDetails.map(w=>w.tile):[],yakumanIndicator});
   });
   yield {handSeq,eventIndex,kind,views};
  }
 }
}
function projectHandSummaries(record){
 const identities=record.seats.concat(record.replacements||[]),occupants=record.seats.slice();
 return record.hands.map(hand=>{
  const wall=hand.wall.match(/../g),dora=[wall[4]];
  const rows=[],seen=new Set();
  const result=hand.result;
  const add=(kind,seat,win)=>{
   if(seen.has(seat))return;
   seen.add(seat);
   rows.push({kind,seat,name:occupants[seat].name,delta:result.delta[seat],limit:win?.limit??null,
    tile:win?.tile??null,tiles:win?.tiles??[],melds:win?.melds??[],ura:win?.ura??[],
    IsWin:kind==='ron'||kind==='tsumo'});
  };
  for(const [kind,args] of hand.events){
   if(kind==='c'&&args[6]!=null)dora.push(wall[args[6]]);
   if(kind==='s'&&typeof args[1]==='number')occupants[args[0]]=identities[args[1]];
   if(kind!=='f')continue;
   for(const win of result.details)add(win.winSource==='tsumo'?'tsumo':'ron',win.seat,win);
   for(const win of result.details){
    const payers=win.score.delta.flatMap((amount,seat)=>amount<0?[seat]:[]);
    if(win.winSource!=='tsumo'){
     add('deal-in',win.from);
     for(const seat of payers)if(seat!==win.from)add('pao',seat);
    }else if(payers.length===1)add('pao',payers[0]);
   }
   for(const seat of result.nagashi||[])add('nagashi',seat);
   result.delta.forEach((amount,seat)=>{if(amount)add(amount>0?'gain':'payment',seat);});
  }
  return {summary:{round:hand.round,honba:hand.honba,outcome:result?.draw&&!result.nagashi?.length?result.title:null,rows,dora},
   wallCode:wall.map(([suit,digit])=>digit+suit).join(''),salt:hand.salt??null};
 });
}
module.exports={projectFrames,projectHandSummaries};
