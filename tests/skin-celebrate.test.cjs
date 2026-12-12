const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const test = require('node:test');

const root = path.resolve(__dirname, '..');
const directory = 'unity/Assets/Resources/Majsoul/CharacterDirectory';
const reference = 'docs/reference/skin-entrance';
const read = file => JSON.parse(fs.readFileSync(path.join(root, file), 'utf8'));
const inventory = read(`${reference}/celebrate-inventory.json`);

test('celebrate inventory covers each dynamic skin and its shipped Spine layers', () => {
  const entrance = read(`${reference}/skin-inventory.json`).skins;
  const { skins, summary } = inventory;
  assert.equal(skins.length, 73);
  assert.equal(new Set(skins.map(row => row.skin)).size, skins.length);
  assert.deepEqual(skins.map(row => [row.skin, row.key, row.effectRoot]),
    entrance.map(row => [row.skin, row.key, row.effectRoot]));
  const delayed = read('unity/Assets/Resources/Majsoul/SkinEntrance/celebrate-settings.json').delayed;
  assert.deepEqual(delayed, skins.filter(row => row.celebrateDelay === 1).map(row => row.skin));
  assert.equal(delayed.length, summary.delayed);
  const idleOnlyLayers = [];
  const emptyCelebrationLoops = [];
  for (const [index, row] of skins.entries()) {
    assert.deepEqual(row.tracks.map(track => track.part), entrance[index].layers);
    assert.ok(row.tracks.some(track => track.celebrate && track.celebrate_idle), String(row.skin));
    for (const track of row.tracks) {
      if (!track.celebrate && !track.celebrate_idle) {
        idleOnlyLayers.push(track.part);
        continue;
      }
      for (const name of ['celebrate', 'celebrate_idle']) {
        assert.ok(Number.isInteger(track[name].durationMs) && track[name].durationMs >= 0, `${track.part} ${name}`);
        if (track[name].durationMs === 0) emptyCelebrationLoops.push([track.part, name]);
        assert.ok(track[name].eventMs.every(at => at >= 0 && at <= track[name].durationMs));
      }
    }
  }
  assert.deepEqual(idleOnlyLayers, ['Spine/400908/spine_0', 'Spine/40011103/1', 'Spine/40012303/spine_1']);
  assert.deepEqual(emptyCelebrationLoops, [['Spine/404805/2', 'celebrate_idle'], ['Spine/408304/spine_0', 'celebrate_idle']]);
  const ubel = skins.find(row => row.skin === 40013103);
  assert.equal(ubel.tracks[0].celebrate.durationMs, 8733);
  assert.equal(ubel.offsetDurationMs.celebrate, 4733);
  assert.equal(ubel.tracks[0].celebrate_idle.durationMs, 4000);
});

test('published v1 coverage and v2 upgrades follow effect and event dependencies', () => {
  const catalogs = ['windows', 'android'].map(platform =>
    new Map(read(`${directory}/packs-${platform}.json`).packs.map(row => [row.key, row])));
  const { skins, summary } = inventory;
  const roles = read(`${directory}/catalog.json`).roles;
  assert.equal(roles.some(role => role.skins.some(skin => skin.id === 405004)), false);
  // The 37 v2 roles were published as character-entrance-2026-12-v2 and merged on 2026-12-06;
  // their add-on covers the v1 skins plus the skins that needed v2. Other roles keep v1.
  const v2Roles = new Set(summary.v2Roles);
  for (const row of skins) {
    for (const packs of catalogs) {
      const pack = packs.get(row.key);
      assert.ok(pack.skins.includes(row.skin));
      const included = Boolean(row.v1) || (v2Roles.has(row.key) && row.needsV2);
      assert.equal(included, Boolean(pack.entrance?.skins.includes(row.skin)));
      if (included) assert.equal(pack.entrance.version, v2Roles.has(row.key) ? 2 : 1);
      assert.equal(pack.builtin, row.builtin);
    }
    for (const [name, file] of Object.entries(row.audio)) {
      const hasEvent = row.tracks.some(track => track[name]?.eventMs.length);
      assert.equal(row.missingEventAudio[name], hasEvent && row.v1?.audio[name] !== file ? file : undefined);
    }
    assert.equal(row.needsV2, !row.builtin && (row.missingEffectRoot || Object.keys(row.missingEventAudio).length > 0));
    assert.equal(row.missingEffectRoot, false);
    if (row.effectRoot) assert.deepEqual(row.effectRootStates, row.v1.states);
  }
  assert.equal(skins.filter(row => row.effectRootStates.includes('celebrate')).length, 17);
  assert.equal(skins.filter(row => row.v1?.audio.celebrate).length, 4);
  assert.deepEqual(summary.v2Roles, [...new Set(skins.filter(row => row.needsV2).map(row => row.key))].sort());
  assert.equal(summary.v2Roles.length, 37);
  assert.equal(skins.find(row => row.skin === 406004).missingEventAudio.celebrate_idle, 'ZKS_SE_406004/celebrate_idle.mp3');
});
