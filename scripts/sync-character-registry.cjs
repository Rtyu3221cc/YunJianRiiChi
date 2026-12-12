const fs=require('node:fs');const path=require('node:path');const assert=require('node:assert/strict');
const root=path.resolve(__dirname,'..');
const directory=path.join(root,'unity/Assets/Resources/Majsoul/CharacterDirectory');
const read=file=>JSON.parse(fs.readFileSync(file,'utf8'));
const platforms=['android','windows'];

function validateEntranceCatalog(catalog,roles,base) {
  assert.ok(platforms.includes(catalog.platform));
  const byKey=new Map(roles.map(role=>[role.key,role]));
  if(base) {
    assert.equal(catalog.platform,base.platform);
    assert.deepEqual(catalog.packs.map(({entrance,...pack})=>pack),base.packs.map(({entrance,...pack})=>pack),
      'Entrance candidates must preserve character pack identity');
  }
  for(const pack of catalog.packs) {
    if(!Object.hasOwn(pack,'entrance')) continue;
    const entrance=pack.entrance;
    assert.ok(entrance&&pack.available&&!pack.builtin,pack.key);
    assert.ok(Number.isSafeInteger(entrance.bytes)&&entrance.bytes>0,pack.key);
    assert.ok(Number.isSafeInteger(entrance.version)&&entrance.version>0,pack.key);
    assert.match(entrance.sha256,/^[0-9a-f]{64}$/);
    assert.equal(entrance.file,`${pack.key}-entrance-v${entrance.version}-${catalog.platform}.bundle`);
    const url=new URL(entrance.url);
    const prefix='/Rtyu3221cc/YunJianRiiChi/releases/download/';
    const [tag,file]=url.pathname.slice(prefix.length).split('/');
    assert.equal(url.origin,'https://github.com');
    assert.match(tag,/^[A-Za-z0-9._-]+$/);
    assert.equal(url.href,`https://github.com${prefix}${tag}/${file}`);
    assert.equal(file,entrance.file);
    assert.ok(Array.isArray(entrance.skins)&&entrance.skins.length>0);
    assert.equal(new Set(entrance.skins).size,entrance.skins.length);
    for(const id of entrance.skins) {
      assert.ok(Number.isSafeInteger(id)&&pack.skins.includes(id)&&byKey.get(pack.key)?.skins.some(s=>s.id===id&&s.dynamic),
        `Invalid entrance skin ${id} for ${pack.key}`);
    }
  }
}

function validateEntrancePlatforms(catalogs,roles,bases) {
  catalogs.forEach((catalog,index)=>validateEntranceCatalog(catalog,roles,bases?.[index]));
  const identity=catalog=>catalog.packs.filter(p=>p.entrance).map(p=>[p.key,p.entrance.version,[...p.entrance.skins].sort()]).sort();
  assert.deepEqual(identity(catalogs[0]),identity(catalogs[1]),'Entrance coverage differs by platform');
  for(const row of catalogs[0].packs.filter(p=>p.entrance)) {
    assert.notEqual(row.entrance.sha256,catalogs[1].packs.find(p=>p.key===row.key).entrance.sha256,
      `Platform bundles must be built separately for ${row.key}`);
  }
}

function sync() {
  const roles=read(path.join(directory,'catalog.json')).roles;
  const base=platforms.map(platform=>read(path.join(directory,`packs-${platform}.json`)));
  const option=process.argv.indexOf('--entrance-dir');
  const catalogs=option<0?base:platforms.map(platform=>read(path.resolve(root,process.argv[option+1],`packs-${platform}.json`)));
  validateEntrancePlatforms(catalogs,roles,option<0?null:base);
  const registry=Object.fromEntries(roles.map(r=>[r.key,r.skins.map(s=>s.id)]));
  const main=path.join(root,'app/src/main/assets/engine.js');const current=fs.readFileSync(main,'utf8');
  const regex=/const CHARACTER_SKINS\s*=\s*\{[^\r\n]+\};/;assert.ok(regex.test(current),'Engine character registry marker missing');
  let updated=current.replace(regex,'const CHARACTER_SKINS='+JSON.stringify(registry)+';');
  const emojis=Object.fromEntries(roles.map(r=>[r.key,r.emojis.map(p=>Number(p.split('/').pop())).sort((a,b)=>a-b)]));
  assert.ok(Object.values(emojis).every(ids=>ids.every(Number.isInteger)&&new Set(ids).size===ids.length),'Invalid character emoji IDs');
  const marker=/const CHARACTER_EMOJIS\s*=\s*\{[^\r\n]*\};/;assert.ok(marker.test(updated),'Engine emoji registry marker missing');
  updated=updated.replace(marker,'const CHARACTER_EMOJIS='+JSON.stringify(emojis)+';');
  if(process.argv.includes('--check'))assert.equal(current,updated,'Engine registry differs from published character metadata');
  else {fs.writeFileSync(main,updated);fs.writeFileSync(path.join(root,'unity/Assets/Plugins/Android/riichi-host.androidlib/assets/engine.js'),updated);}
  console.log('CHARACTER REGISTRY PASS',roles.length,'roles',roles.reduce((n,r)=>n+r.skins.length,0),'skins');
}

if(require.main===module)sync();
module.exports={validateEntranceCatalog,validateEntrancePlatforms};
