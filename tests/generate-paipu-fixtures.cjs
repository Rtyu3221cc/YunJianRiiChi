const assert=require('node:assert/strict');
const fs=require('node:fs');
const path=require('node:path');
const {gzipSync}=require('node:zlib');
const {seeded,setup,finishWithAi,request,pao}=require('./paipu-games.cjs');

const folder=path.join(__dirname,'fixtures','paipu');
fs.mkdirSync(folder,{recursive:true});
const rows=[];
const selected=new Set(process.argv.slice(2));
const includes=name=>!selected.size||selected.has(name);
function save(name,r,performance={},edit=()=>{}){
 const reply=request(r,0);
 assert(reply.ok,reply.error);
 const record=JSON.parse(reply.paipuJson);
 edit(record);
 if(name==='yonma-pao')for(const hand of record.hands)delete hand.salt;
 else assert(record.hands.every(hand=>/^[0-9a-z]{32}$/i.test(hand.salt)));
 const json=Buffer.from(JSON.stringify(record));
 const gzip=gzipSync(json,{level:9});
 const target=name==='yonma-pao-salt'?path.join(folder,'salted'):folder;
 fs.mkdirSync(target,{recursive:true});
 fs.writeFileSync(path.join(target,name+'.json.gz'),gzip);
 rows.push({name,hands:record.hands.length,repeats:record.hands.length-new Set(record.hands.map(h=>h.round)).size,
  events:record.hands.reduce((sum,h)=>sum+h.events.length,0),json:json.length,gzip:gzip.length,
  response:Buffer.byteLength(JSON.stringify(reply)),peakSnapshot:performance.biggest,
  serializeMeanMs:performance.count?+(performance.totalMs/performance.count).toFixed(3):undefined,
  serializeMaxMs:performance.count?+performance.slowest.toFixed(3):undefined,actions:performance.actions});
}
for(const [name,seed,n,rounds] of [
 ['yonma-east-01',20,4,1],['yonma-east-02',22,4,1],['yonma-south',25,4,2],['sanma-east',26,3,1]
]){
 if(!includes(name))continue;
 seeded(seed,clock=>{
  const r=setup({n,rounds,bots:true});
  save(name,r,finishWithAi(r,clock,true));
 });
}
for(const name of ['yonma-pao','yonma-pao-salt'])
 if(includes(name))seeded(name==='yonma-pao'?27:29,()=>save(name,pao()));
if(includes('unknown-cosmetics'))seeded(28,clock=>{
 const r=setup({n:3,bots:true});
 save('unknown-cosmetics',r,finishWithAi(r,clock,true),record=>{
  record.seats[0].character='paipu-fixture-unknown';
  record.seats[0].skin=99999999;
  record.seats[0].wardrobe.tileFace='paipu-fixture-unknown';
 });
});
console.log(JSON.stringify(rows,null,2));
