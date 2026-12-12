"""Inspect all supported celebration tracks and the locally built, published v1 bytes."""
import argparse
import hashlib
import json
import runpy
import shutil
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
WORK = ROOT / 'build/skin-entrance'
REFERENCE = ROOT / 'docs/reference/skin-entrance'
ASSETS = ROOT / 'unity/Assets'
DIRECTORY = ASSETS / 'Resources/Majsoul/CharacterDirectory'
SDK = Path('D:/Unity/Lib/6000.6.4f1/Editor/Data/DotNetSdk')
PLATFORMS = ('windows', 'android')


def read(path):
    return json.loads(path.read_text('utf-8-sig'))


def probe_tracks(rows, sdk, stage):
    output = WORK / 'celebrate-spine-probe'
    output.mkdir(parents=True, exist_ok=True)
    references = sorted((sdk / 'packs/Microsoft.NETCore.App.Ref').glob('*/ref/net8.0/*.dll'))
    runtime = max((sdk / 'shared/Microsoft.NETCore.App').iterdir()).name
    compiler = next((sdk / 'sdk').glob('*/Roslyn/bincore/csc.dll'))
    spine = output / 'spine-csharp.dll'
    shutil.copyfile(stage / 'Library/ScriptAssemblies/spine-csharp.dll', spine)
    dotnet = str(sdk / 'dotnet.exe')
    probe = output / 'Probe.dll'
    subprocess.run([dotnet, str(compiler), '-nologo', '-noconfig', '-nostdlib', f'-out:{probe}',
                    *(f'-r:{path}' for path in [*references, spine]),
                    str(ROOT / 'scripts/skin-celebrate-spine.cs')], check=True)
    probe.with_suffix('.runtimeconfig.json').write_text(json.dumps({'runtimeOptions': {'tfm': 'net8.0',
        'framework': {'name': 'Microsoft.NETCore.App', 'version': runtime}}}), encoding='utf8')
    folders = []
    for row in rows:
        for part in row['layers']:
            folders.append(next(folder for folder in (ASSETS / 'CharacterPacks/Source' / row['key'] / part,
                ASSETS / 'Resources/Majsoul/Characters' / part) if (folder / 'skeleton.bytes').is_file()))
    listing = output / 'parts.txt'
    listing.write_text('\n'.join(map(str, folders)), encoding='utf8')
    return iter(json.loads(subprocess.check_output([dotnet, str(probe), str(listing)], encoding='utf8')))


def attachment_assets(unity, platform, catalog, root=WORK):
    assets = {}
    for pack in catalog['packs']:
        record = pack.get('entrance')
        if not record:
            continue
        file = root / platform / record['file']
        data = file.read_bytes()
        if len(data) != record['bytes'] or hashlib.sha256(data).hexdigest() != record['sha256']:
            raise ValueError(f'Local bundle differs from the published v1 record: {file}')
        bundle = unity.load(str(file))
        for skin in record['skins']:
            obj = bundle.container[f'entrance/{skin}'].deref()
            tree = obj.read_typetree()
            objects = obj.assets_file.objects
            effect_root = tree['effectRoot']['m_PathID']
            states = []
            if effect_root:
                for pointer in objects[effect_root].read_typetree()['m_Component']:
                    component = objects[pointer['component']['m_PathID']]
                    if component.type.name != 'Animator':
                        continue
                    controller = objects[component.read_typetree()['m_Controller']['m_PathID']].read_typetree()
                    names = dict(controller['m_TOS'])
                    states.extend(names[state['data']['m_NameID']]
                        for machine in controller['m_Controller']['m_StateMachineArray']
                        for state in machine['data']['m_StateConstantArray'])
            audio = {entry['eventName']: entry['path'] for entry in tree['audio']
                     if entry['clip']['m_PathID'] and entry['eventName'].startswith('celebrate')}
            assets[skin] = dict(root=bool(effect_root), states=sorted(set(states)), audio=audio)
    return assets


def verify_candidate(unity):
    root = WORK / 'candidate-v2'
    inventory = read(REFERENCE / 'celebrate-inventory.json')
    changed = set(inventory['summary']['v2Roles'])
    expected = {key: {r['skin'] for r in inventory['skins'] if r['key'] == key and (r['v1'] or r['needsV2'])}
                for key in changed}
    actual = []
    for platform in PLATFORMS:
        prior = read(DIRECTORY / f'packs-{platform}.json')['packs']
        candidate = read(root / f'packs-{platform}.json')['packs']
        rows = {row['key']: row for row in candidate}
        assert rows.keys() == {row['key'] for row in prior}
        for old in prior:
            key = old['key']
            new = rows[key]
            if key not in changed:
                assert new == old, (platform, key)
                continue
            assert {k: v for k, v in new.items() if k != 'entrance'} == {k: v for k, v in old.items() if k != 'entrance'}
            assert new['entrance']['version'] == 2 and set(new['entrance']['skins']) == expected[key]
        actual.append(attachment_assets(unity, platform, {'packs': [rows[k] for k in changed]}, root))
    assert actual[0] == actual[1], 'Windows and Android v2 celebration assets differ'
    for row in inventory['skins']:
        if row['key'] not in changed or row['skin'] not in expected[row['key']]:
            continue
        asset = actual[0][row['skin']]
        assert asset['root'] == row['effectRoot'] and asset['states'] == row['effectRootStates'], row['skin']
        assert asset['audio'] == (row['v1'] or {}).get('audio', {}) | row['missingEventAudio'], row['skin']
    print(f'VERIFIED {len(changed)} changed role attachments per platform; kept v1 for all other roles')


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--sdk', type=Path, default=SDK)
    parser.add_argument('--stage', type=Path, default=ROOT / 'build/phone-test-r24/stage/unity')
    parser.add_argument('--verify-candidate', action='store_true')
    args = parser.parse_args()
    sys.path.insert(0, str(ROOT / 'tools/asset-inspector'))
    import UnityPy
    UnityPy.config.FALLBACK_UNITY_VERSION = '2022.3.62f2c1'
    if args.verify_candidate:
        verify_candidate(UnityPy)
        return
    native = runpy.run_path(str(ROOT / 'scripts/skin-entrance-cdn.py'))
    address = 'LuaByte/Lua/Excels/Data/character/skin.lua.bytes'
    source, proof = native['NativeSources'](UnityPy, False).lua(address)
    table = native['skin_celebrate_table'](source)
    inventory = read(REFERENCE / 'skin-inventory.json')['skins']
    track_rows = probe_tracks(inventory, args.sdk, args.stage)
    attachments = [attachment_assets(UnityPy, platform, read(DIRECTORY / f'packs-{platform}.json'))
                   for platform in PLATFORMS]
    if attachments[0] != attachments[1]:
        raise ValueError('Windows and Android v1 celebration assets differ')
    v1 = attachments[0]
    result = []
    for row in inventory:
        skin, key = row['skin'], row['key']
        tracks = [dict(part=part, **next(track_rows)) for part in row['layers']]
        config = table[skin]
        audio = {name: config['audio'][name] + '.mp3' for name in ('celebrate', 'celebrate_idle')
                 if name in config['audio']}
        path = WORK / 'source' / key / str(skin) / 'effect.json'
        effect = read(path) if path.is_file() else {}
        root_states = sorted(state['name'] for controller in effect.get('controllers', [])
                             if controller['node'] == 0 for state in controller['states'])
        attachment = v1.get(skin)
        builtin = key in {'yiji', 'erjietang'}
        included = (attachment or {}).get('audio', {})
        needed = {name: file for name, file in audio.items()
                  if any(layer.get(name, {}).get('eventMs') for layer in tracks)
                  and file != included.get(name)}
        missing_root = row['effectRoot'] and (not attachment or not attachment['root'] or
                       ('celebrate' in root_states and 'celebrate' not in attachment['states']))
        result.append(dict(skin=skin, key=key, celebrateDelay=config['celebrateDelay'],
                           tracks=tracks, audio=audio, effectRoot=row['effectRoot'],
                           effectRootStates=root_states, v1=attachment, builtin=builtin,
                           missingEventAudio=needed, missingEffectRoot=missing_root,
                           needsV2=not builtin and bool(needed or missing_root)))
        offset_path = path.with_name('spine_offset.json')
        if offset_path.is_file():
            offset = read(offset_path)
            result[-1]['offsetDurationMs'] = {name: offset[name] for name in ('celebrate', 'celebrate_idle')}
    inventory = dict(schema=1, nativeCharacterSkin=proof,
        summary=dict(dynamicSkins=len(result),
                     withCelebrate=sum(any('celebrate' in layer for layer in r['tracks']) for r in result),
                     withCelebrateIdle=sum(any('celebrate_idle' in layer for layer in r['tracks']) for r in result),
                     delayed=sum(r['celebrateDelay'] == 1 for r in result),
                     withEffectRoot=sum(r['effectRoot'] for r in result),
                     withEffectRootCelebrate=sum('celebrate' in r['effectRootStates'] for r in result),
                     withV1CelebrateAudio=sum('celebrate' in (r['v1'] or {}).get('audio', {}) for r in result),
                     withCelebrateEventAudio=sum(bool(r['missingEventAudio'] or (r['v1'] or {}).get('audio')) for r in result),
                     v2Roles=sorted({r['key'] for r in result if r['needsV2']})), skins=result)
    output = REFERENCE / 'celebrate-inventory.json'
    output.write_text(json.dumps(inventory, ensure_ascii=False, indent=1) + '\n', encoding='utf8', newline='\n')
    settings = ASSETS / 'Resources/Majsoul/SkinEntrance/celebrate-settings.json'
    settings.write_text(json.dumps({'delayed': [r['skin'] for r in result if r['celebrateDelay'] == 1]}) + '\n',
                        encoding='utf8', newline='\n')
    print(json.dumps(inventory['summary'], ensure_ascii=False))


if __name__ == '__main__':
    main()
