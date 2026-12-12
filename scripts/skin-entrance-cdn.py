"""Acquire and inspect the pinned native sources used by the entrance exporter."""
import hashlib
import json
import re
import struct
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path
from urllib.error import HTTPError
from urllib.request import urlopen

ROOT = Path(__file__).resolve().parent.parent
WORK = ROOT / 'build/skin-entrance'
CDN_CACHE = WORK / 'cdn'
REFERENCE = ROOT / 'docs/reference/skin-entrance'
CDN = 'https://game.maj-soul.com/assetbundles/DXT/'
MANIFEST_SHA = 'd5ed028c8b2731f18f7aa2b97ae00931a364ef21f70f792423494f03887e387b'


def read(path):
    return json.loads(path.read_text('utf-8-sig'))


def digest(data):
    return hashlib.sha256(data).hexdigest()


def download(url, accept):
    for attempt in range(3):
        try:
            with urlopen(url, timeout=30) as response:
                data = response.read()
            if not accept(data):
                raise ValueError(f'Unexpected payload at {url}: {len(data)} bytes')
            return data
        except HTTPError as error:
            if error.code in (403, 404) or attempt == 2:
                raise
        except OSError:
            if attempt == 2:
                raise


class NativeSources:
    def __init__(self, unity, fetch):
        self.unity = unity
        self.fetch = fetch
        self.inventory = read(REFERENCE / 'skin-inventory.json')['skins']
        previous = read(REFERENCE / 'provenance.json')
        self.pinned = {r['bundle']: r['sha256'] for field in ('runtimeSources', 'records')
                       for r in previous[field]}
        self.pinned.update({r['bundle']: r['sha256'] for r in previous.get('bundles', [])})
        self.audio = {r['url']: r for r in previous['audio']}
        manifest = CDN_CACHE / 'bundle_info_so.majset'
        if not manifest.exists() and fetch:
            manifest.parent.mkdir(parents=True, exist_ok=True)
            manifest.write_bytes(download(CDN + manifest.name, lambda b: digest(b) == MANIFEST_SHA))
        if digest(manifest.read_bytes()) != MANIFEST_SHA:
            raise ValueError('The native manifest does not match the pinned snapshot')
        env = unity.load(str(manifest))
        decoded = next(o for o in env.objects if o.type.name == 'MonoBehaviour').read_typetree()
        self.bundles = {r['name']: r for r in decoded['bundleInfos']}
        self.assets = {r['assetPath'].lower(): decoded['bundleInfos'][r['ownerBundleIndex']]['name']
                       for r in decoded['assetInfos']}
        self.cached = {}
        locations = [CDN_CACHE / x for x in ('bundles', 'roots', 'lua')]
        locations.append(ROOT / 'build/rank-stick-r10/native-export/bundles')
        for folder in locations:
            for path in folder.glob('*.majset'):
                self.cached.setdefault(path.name, path)
        self.proof = {}

    def bundle(self, name):
        size = self.bundles[name]['fileSize']
        expected = self.pinned.get(name)
        def valid(data):
            header = re.match(br'UnityFS\x00.{4}[^\x00]+\x00[^\x00]+\x00', data, re.S)
            return header is not None and len(data) >= header.end() + 8 and (
                len(data) == struct.unpack_from('>Q', data, header.end())[0]) and (
                expected is None or digest(data) == expected)
        path = self.cached.get(name, CDN_CACHE / 'bundles' / name)
        data = path.read_bytes() if path.is_file() else None
        if data is None or not valid(data):
            if not self.fetch:
                raise FileNotFoundError(f'Native bundle {name}; use --fetch')
            data = download(CDN + name, valid)
            path = CDN_CACHE / 'bundles' / name
            path.parent.mkdir(parents=True, exist_ok=True)
            path.write_bytes(data)
        self.proof[name] = dict(bundle=name, url=CDN + name, bytes=len(data), manifestBytes=size, sha256=digest(data))
        return path

    def effect_bundles(self):
        skins = {str(r['skin']) for r in self.inventory if r['effectRoot']}
        names = {name for path, name in self.assets.items()
                 if path.startswith('myassets/spine/') and path.split('/')[2] in skins
                 and (not re.match(r'^myassets/spine/\d+/[123]/', path) or
                      path.endswith(('.prefab', '.asset', '.skel.txt')))}
        names.update(name for path, name in self.assets.items()
                     if path.startswith(('myassets/shaders/', 'myassets/common3d/', 'myassets/spine/spineui/')))
        with ThreadPoolExecutor(max_workers=8) as pool:
            return list(pool.map(self.bundle, sorted(names)))

    def lua(self, address):
        path = self.bundle(self.assets[address.lower()])
        env = self.unity.load(str(path))
        obj = next(ref.deref() for name, ref in env.container.items() if name.lower() == address.lower())
        data = obj.read().m_Script
        if not isinstance(data, bytes):
            data = data.encode('utf8', 'surrogateescape')
        # The same 16-byte text mask is used throughout this manifest. The
        # known opening of the character table also works without any APK.
        skin_address = 'LuaByte/Lua/Excels/Data/character/skin.lua.bytes'
        if address.lower() == skin_address.lower():
            cipher = data
        else:
            skin_env = self.unity.load(str(self.bundle(self.assets[skin_address.lower()])))
            cipher = next(ref.deref() for name, ref in skin_env.container.items()
                          if name.lower() == skin_address.lower()).read().m_Script
            if not isinstance(cipher, bytes):
                cipher = cipher.encode('utf8', 'surrogateescape')
        opening = b'local a=require('
        key = bytes(a ^ b for a, b in zip(cipher[:16], opening))
        text = bytes(b ^ key[i % 16] for i, b in enumerate(data)).decode('utf-8-sig')
        return text, dict(self.proof[path.name], containerPath=address, pathID=str(obj.path_id))

    def sound(self, relative):
        url = CDN + 'Assets/MyAssets/audio/skin/' + relative
        path = WORK / 'verified-event-audio' / relative
        pinned = self.audio.get(url)
        if not pinned and path.with_suffix('.json').is_file():
            pinned = read(path.with_suffix('.json'))
        def valid(data):
            is_mp3 = len(data) > 1024 and (data.startswith(b'ID3') or data[0] == 255 and data[1] & 224 == 224)
            return is_mp3 and (pinned is None or len(data) == pinned['bytes'] and digest(data) == pinned['sha256'])
        data = path.read_bytes() if path.is_file() else None
        if data is None or not valid(data):
            if not self.fetch:
                raise FileNotFoundError(relative)
            data = download(url, valid)
            path.parent.mkdir(parents=True, exist_ok=True)
            path.write_bytes(data)
        proof = dict(url=url, bytes=len(data), sha256=digest(data))
        path.with_suffix('.json').write_text(json.dumps(proof) + '\n', encoding='utf8')
        return path, proof


def skin_celebrate_table(text):
    """Read packed character/skin audio paths and celebrate delay without folding case."""
    columns = {name: int(index) % 1000 for name, index in re.findall(r'\["audio_(\w+)"\]=(\d+)', text)}
    if set(columns) != {'greeting', 'idle', 'click', 'click2', 'celebrate', 'celebrate_idle'}:
        raise ValueError(f'Unexpected native character/skin audio schema: {columns}')
    delay = int(re.search(r'\["celebrate_delay"\]=(\d+)', text)[1]) % 1000
    rows = {}
    token = re.compile(r'"(?:\\.|[^"\\])*"|\b\w+\[\d+\]|-?\d+(?:\.\d+)?|false|true|nil')
    for skin, raw in re.findall(r'\w+\[(\d+)\]=\w+\(\{(.*?)\},\w+\)', text):
        values = token.findall(raw)
        if ','.join(values) != raw:
            raise ValueError(f'Unparsed native row {skin}: {raw}')
        packed = re.fullmatch(r'\w+\[(\d+)\]', values[0])
        def field(column):
            index = column
            if packed:
                start, end = divmod(int(packed[1]), 1000)
                if start <= column <= end:
                    return None
                index = column - (end - start) if column > end else column + 1
            return values[index - 1] if index <= len(values) else None
        audio = {}
        for event, column in columns.items():
            raw_path = field(column)
            if raw_path and raw_path.startswith('"') and (path := json.loads(raw_path)):
                audio[event] = path
        rows[int(skin)] = dict(audio=audio, celebrateDelay=int(field(delay) or '0'))
    if len(rows) < 73:
        raise ValueError('Native character/skin rows are incomplete')
    return rows


def skin_audio_table(text):
    return {skin: row['audio'] for skin, row in skin_celebrate_table(text).items()}
