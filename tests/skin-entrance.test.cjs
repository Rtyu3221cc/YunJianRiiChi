const test=require('node:test');
const assert=require('node:assert/strict');
const fs=require('node:fs');
const path=require('node:path');
const {validateEntranceCatalog,validateEntrancePlatforms}=require('../scripts/sync-character-registry.cjs');

const root=path.resolve(__dirname,'..');
const read=file=>JSON.parse(fs.readFileSync(path.join(root,file),'utf8'));
const directory='unity/Assets/Resources/Majsoul/CharacterDirectory/';
const roles=read(directory+'catalog.json').roles;
const base=['android','windows'].map(platform=>read(directory+`packs-${platform}.json`));
const {targets,coverage,audio,unresolvedAudio}=read('docs/reference/skin-entrance/provenance.json');
const inventory=read('docs/reference/skin-entrance/skin-inventory.json');
const attachments=new Map();
for(const {key,skin,builtin} of targets) {
  if(builtin) continue;
  if(!attachments.has(key)) attachments.set(key,[]);
  attachments.get(key).push(skin);
}

function candidates() {
  return base.map((catalog,index)=>{
    const candidate=structuredClone(catalog);
    for(const [key,skins] of attachments) {
      const pack=candidate.packs.find(p=>p.key===key);
      const file=`${key}-entrance-v1-${catalog.platform}.bundle`;
      pack.entrance={
        file,version:1,bytes:546789,skins,
        sha256:(index===0?'a':'b').repeat(64),
        url:`https://github.com/Rtyu3221cc/YunJianRiiChi/releases/download/character-entrance-2026-12/${file}`,
      };
    }
    return candidate;
  });
}

test('optional entrance attachments preserve the entire base package identity',()=>{
  const result=candidates();
  validateEntrancePlatforms(result,roles,base);
  assert.equal(attachments.size,41);
  assert.deepEqual(attachments.get('jianai'),[400305,400306]);
  assert.deepEqual(targets.filter(row=>row.builtin).map(row=>row.skin),[400107]);
  result.forEach((platform,i)=>{
    for(const [index,pack] of platform.packs.entries())
      if(!attachments.has(pack.key))assert.deepEqual(pack,base[i].packs[index]);
  });
});

test('the inventory, verified greeting audio and standalone or embedded effects agree',()=>{
  assert.deepEqual(coverage.map(row=>row.skin),inventory.skins.map(row=>row.skin));
  assert.equal(coverage.length,73);
  assert.equal(coverage.filter(row=>row.effectRoot).length,28);
  assert.deepEqual(coverage.filter(row=>row.embedded).map(row=>row.skin),[403805,403807,404505,408304,409903]);
  const greetings=audio.filter(row=>row.event==='greeting');
  assert.equal(greetings.length,51);
  for(const skin of inventory.summary.greetingAudioSkins) assert.ok(greetings.some(row=>row.skin===skin),skin);
  assert.equal(unresolvedAudio.length,0);
  assert.ok(greetings.find(row=>row.skin===40012903).containerPath.endsWith('/fl_se_40012903/greeting.mp3'));
  assert.ok(greetings.find(row=>row.skin===40013003).containerPath.endsWith('/xtek_se_40013003/greeting.mp3'));
  assert.deepEqual(targets.map(row=>row.skin),coverage.filter(row=>row.effectRoot||row.greetingAudio).map(row=>row.skin));
});

test('entrance validation rejects wrong file, size, hash, URL, version and skin owner',()=>{
  const bad=[
    {file:'youbeier-v1-android.bundle'},
    {file:'youbeier-entrance-v1-windows.bundle'},
    {version:0},{bytes:-1},{sha256:'0'.repeat(63)},
    {url:'https://github.com/Rtyu3221cc/YunJianRiiChi/releases/download/other/another.bundle'},
    {skins:[40012803]},{skins:[40013101]},{skins:[40013103,40013103]},
  ];
  for(const value of bad) {
    const [android]=candidates();
    Object.assign(android.packs.find(p=>p.key==='youbeier').entrance,value);
    assert.throws(()=>validateEntranceCatalog(android,roles,base[0]),JSON.stringify(value));
  }
  const [android]=candidates();
  android.packs.find(p=>p.key==='youbeier').sha256='0'.repeat(64);
  assert.throws(()=>validateEntranceCatalog(android,roles,base[0]),/preserve character pack identity/);
});

test('both platforms declare the same entrance roles, versions and skins',()=>{
  const result=candidates();
  delete result[1].packs.find(p=>p.key==='youbeier').entrance;
  assert.throws(()=>validateEntrancePlatforms(result,roles,base),/coverage differs/);
  validateEntrancePlatforms(base,roles);
});

test('all EffectRoot renderers follow the source queues around the catalog Spine layers',()=>{
  const {skins}=read('docs/reference/skin-entrance/render-order.json');
  assert.deepEqual(skins.map(s=>s.skin),coverage.filter(row=>row.effectRoot).map(row=>row.skin));
  const catalog=new Map(roles.flatMap(role=>role.skins.map(s=>[s.id,s.parts])));
  for(const entry of skins) {
    assert.deepEqual(entry.layers.map(s=>s.part).sort(),[...catalog.get(entry.skin)].sort());
    assert.equal(entry.rootCanvas.m_RenderMode,2);
    assert.equal(entry.rootCanvas.m_OverrideSorting,true);
    const slots=new Set();
    for(const group of entry.segments) {
      assert.equal(group.afterLayer,group.afterPart===0?0:entry.layers[group.afterPart-1].layer);
      for(const member of group.renderers) {
        const renderer=entry.renderers[member.index];
        assert.equal(renderer.sortingLayerID,entry.rootCanvas.m_SortingLayerID);
        const used=member.slots.length?member.slots:renderer.queues.flatMap((q,i)=>q===null?[]:[i]);
        for(const slot of used) {
          const key=member.index+':'+slot;
          assert.ok(!slots.has(key),entry.skin+' duplicated '+key);
          assert.equal(group.afterPart,entry.layers.filter(layer=>layer.queue<=renderer.queues[slot]).length);
          slots.add(key);
        }
      }
    }
    assert.equal(slots.size,entry.renderers.flatMap(r=>r.queues).filter(q=>q!==null).length);
  }
});

test('the water meshes draw behind Spine and Youbeier retains the R2 foreground pass',()=>{
  const {skins}=read('docs/reference/skin-entrance/render-order.json');
  const bySkin=new Map(skins.map(s=>[s.skin,s]));
  const counts=skin=>bySkin.get(skin).segments.map(s=>[s.afterLayer,s.renderers.length]);
  assert.deepEqual(counts(40012303),[[0,20],[1,52],[2,89]]);
  assert.deepEqual(counts(40012403),[[0,48],[2,72]]);
  assert.deepEqual(counts(40013103),[[2,137]]);
  assert.deepEqual(bySkin.get(400506).layers.map(s=>s.layer),[1,2,3]);
  assert.deepEqual(bySkin.get(400508).layers.map(s=>s.layer),[2]);
  const fern=bySkin.get(40012903);
  const trail=fern.renderers.find(r=>r.path.endsWith('/trail2/c04'));
  assert.deepEqual(fern.segments.map(g=>g.renderers.find(r=>r.index===trail.index).slots),[[0],[1]]);
});
