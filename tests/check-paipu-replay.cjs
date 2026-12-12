const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const readline = require('node:readline');
const { spawnSync } = require('node:child_process');
const { gunzipSync } = require('node:zlib');
const { projectFrames, projectHandSummaries } = require('./paipu-projector.cjs');
const { seeded, fixedWall, setup, op, action, discard, respond, skip, advance, request, doubleRon, pao } = require('./paipu-games.cjs');

const fixtures = path.join(__dirname, 'fixtures', 'paipu');
const output = path.resolve('build', 'paipu-reference', 'stage3', 'parity');
const project = path.join(__dirname, 'paipu-replay-check', 'PaipuReplayCheck.csproj');
fs.mkdirSync(output, { recursive: true });
const names = fs.readdirSync(fixtures).filter(name => name.endsWith('.json.gz'));
names.push(path.join('salted', 'yonma-pao-salt.json.gz'));
const records = new Map(names.map(name => {
  const file = path.join(fixtures, name);
  return [path.basename(name), { file, record: JSON.parse(gunzipSync(fs.readFileSync(file))) }];
}));
assert.equal(records.size, 7);
assert(records.get('yonma-pao.json.gz').record.hands.every(hand => !Object.hasOwn(hand, 'salt')));
assert(records.get('yonma-pao-salt.json.gz').record.hands.every(hand => /^[0-9a-z]{32}$/i.test(hand.salt)));

// Stage one's focused cases are generated from the live engine as well as the
// complete-match gzip fixtures, so rejected declarations and rob-kong are compared.
function add(name, room) {
  const record = room.s.paipuActive || JSON.parse(request(room, 0).paipuJson);
  const file = path.join(output, name);
  fs.writeFileSync(file, JSON.stringify(record));
  records.set(name, { file, record });
}
seeded(1, () => add('double-ron.json', doubleRon()));
seeded(2, () => {
  const wall = fixedWall(4, ['m147p55s258z11236', null, 'm123789p46s123z22'], [null,null,null,'p5',null,null,null,'p5']);
  const room = setup({ wall });
  skip(room, 3); discard(room);
  const pon = room.options(0).find(a => a.kind === 'pon');
  respond(room, [0, pon.id]); discard(room, 'm1'); respond(room); skip(room, 3);
  const kan = room.options(0).find(a => a.kind === 'kan' && a.meld.startsWith(pon.meld));
  action(room, 0, kan.id); respond(room, [2, 'ron']);
  add('rob-added-kan.json', room);
});
seeded(4, () => {
  const wall = fixedWall(4, ['m1111p1111s1111z1', 'm2222'], ['z7','z6'], ['z3','z4','z5','p9']);
  const room = setup({ wall });
  for (const meld of ['m1111','p1111','s1111']) { action(room, 0, 'kan:' + meld); respond(room); }
  skip(room, 1); action(room, 1, 'kan:m2222'); respond(room); discard(room); respond(room); advance(room);
  add('four-kans.json', room);
});
seeded(15, () => add('replacement-pao.json', pao(undefined, room => {
  op(room, 1, 'autoPlay', { enabled: true });
  op(room, 1, 'leaveMatch');
  op(room, 0, 'join', { token: '', pin: room.s.pin, name: '暮羽', character: 'saber', skin: 40011003,
    wardrobe: { headFrame: 'headframe_22winter' }, profile: { rank3: 5, rank4: 13, titleId: 'traveler' } });
})));

// Preserve the host model's optional-field semantics when comparing it to
// strongly typed C# DTOs. Every listed field is compared on every seat frame.
function take(value, keys) {
  return Object.fromEntries(keys.split(' ').map(key => [key, value[key] ?? null]));
}
function sound(s) {
  return { ...take(s, 'id at seat kind tile riichi winSource meld meldKind'),
    from: s.from ?? 0, nuki: s.nuki ?? 0, riverIndex: s.riverIndex ?? 0, meldIndex: s.meldIndex ?? 0 };
}
function drawn(d) {
  return d && { seat: d.seat, tenpai: d.tenpai ?? false, tiles: d.tiles ?? [], waits: d.waits ?? [] };
}
function result(r) {
  if (!r) return null;
  return { ...take(r, 'title delta rules matchOver repeat draw tenpai revealed nagashi'),
    abort: r.abort ?? false, abortHand: drawn(r.abortHand) ?? null, drawDetails: (r.drawDetails ?? []).map(drawn),
    standings: (r.standings ?? []).map(s => ({
      ...take(s, 'seat place score bot'), stats: take(s.stats, 'riichi wins tsumo dealIns highest')
    })),
    details: r.details.map(d => ({
      ...take(d, 'seat from winSource tiles tile melds nuki ura limit ron name hand'),
      yaku: d.yaku.map(y => ({ name: y.name, han: y.han ?? 0, yakuman: y.yakuman ?? 0 })),
      score: { ...take(d.score, 'defen delta'), fu: d.score.fu ?? 0, fanshu: d.score.fanshu ?? 0, damanguan: d.score.damanguan ?? 0 }
    }))
  };
}
function comparable(v) {
  return {
    ...take(v, 'n rounds aiLevel round dealer honba sticks turn handSeq dealtAt roomId audioRoom matchSeq matchStartedAt phase remaining indicators last pending audioSeq log options discardHints emotes spectator version you host openingHand hand drawn furiten waitDetails waits yakumanIndicator'),
    lobby: take(v.lobby, 'category red'),
    players: v.players.map(p => ({
      ...take(p, 'name avatar character skin bot auto autoReason takeoverMask profile aiLevel score wind riichi riichiOrder nuki river melds count ready'),
      wardrobe: p.wardrobe && take(p.wardrobe, 'stick winEffect riichiEffect callout hand music headFrame cloth tileBack tileFace lobbyBackground')
    })),
    audioEvents: v.audioEvents.map(sound), result: result(v.result)
  };
}

async function main() {
  const built = spawnSync('dotnet', ['build', project, '--artifacts-path', output, '-v:q'], { stdio: 'inherit' });
  assert.equal(built.status, 0, 'Build the .NET replay harness');
  const executable = path.join(output, 'bin', 'PaipuReplayCheck', 'debug', 'PaipuReplayCheck.dll');
  const results = path.join(output, 'frames.jsonl');
  const stdout = fs.openSync(results, 'w');
  try {
    const ran = spawnSync('dotnet', [executable, ...Array.from(records.values(), x => x.file)], { stdio: ['ignore', stdout, 'inherit'] });
    assert.equal(ran.status, 0, ran.error?.message || 'Run the .NET replay harness');
  } finally { fs.closeSync(stdout); }
  const lines = readline.createInterface({ input: fs.createReadStream(results) });
  const visited = new Map();
  let views = 0;
  let summaries = 0;
  try {
    for await (const line of lines) {
      const actual = JSON.parse(line);
      const { record, frame, kind, eventIndex } = actual;
      if (actual.summaries) {
        assert.deepEqual(actual.summaries, projectHandSummaries(records.get(record).record), record + ': hand summaries');
        summaries += actual.summaries.length;
        continue;
      }
      if (!visited.has(record)) visited.set(record, { frames: projectFrames(records.get(record).record), count: 0 });
      const state = visited.get(record);
      assert.equal(frame, state.count++);
      const expected = state.frames.next().value;
      assert(expected, record + ': C# produced an extra frame');
      assert.equal(kind, expected.kind);
      assert.equal(eventIndex, expected.eventIndex);
      assert.equal(actual.views[0].handSeq, expected.handSeq);
      assert.equal(actual.views.length, expected.views.length);
      for (let seat = 0; seat < expected.views.length; seat++) {
        assert.deepEqual(comparable(actual.views[seat]), comparable(expected.views[seat]), `${record} · frame ${frame} · ${kind} · seat ${seat}`);
        views++;
      }
    }
  } finally { lines.close(); }
  assert.equal(visited.size, records.size);
  for (const [name, fixture] of visited) {
    assert(fixture.frames.next().done, name + ': C# missed frames');
    console.log(name, fixture.count);
  }
  console.log(`${views} C#/Node seat frames match. Reverse seeks, turn anchors and wall invariants passed.`);
  console.log(`${summaries} C#/Node hand summaries, wall codes and optional salts match.`);
}
main().catch(error => { console.error(error); process.exitCode = 1; });
