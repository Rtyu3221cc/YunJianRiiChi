"""Export entrance effects and audio from the pinned native manifest."""
import ast
import argparse
import hashlib
import json
import math
import runpy
import sys
import traceback
from pathlib import Path
from concurrent.futures import ThreadPoolExecutor
from urllib.error import HTTPError

ROOT = Path(__file__).resolve().parent.parent
OUT = ROOT / 'build/skin-entrance/source'
CDN = 'https://game.maj-soul.com/assetbundles/DXT/'
LIVE_MANIFEST_SHA = 'd5ed028c8b2731f18f7aa2b97ae00931a364ef21f70f792423494f03887e387b'
LUA_BUNDLE = '2_tsh_2d973bd90e391cbe453c.majset'
LUA_SHA = 'a9a412f766ee97d04fec4d1d906c3ae79593fe6d5d35643027575bb52fcef05d'
RUNTIME_EVIDENCE = [
    (LUA_BUNDLE,LUA_SHA,'LuaByte/Lua/SpineEffect.lua.bytes','-4390031905527345073'),
    (LUA_BUNDLE,LUA_SHA,'LuaByte/Lua/SpineMaskRenderMgr.lua.bytes','-70193784306978348'),
    (LUA_BUNDLE,LUA_SHA,'LuaByte/Lua/AudioMgr.lua.bytes','-76568199029635223'),
    ('2_tszfz2@ez53j549b9n$asesa3_e55f81b4f010e71a78b4.majset',
     'd9d8148fa5accf9a06b23185c2730402cc873e5a59a5b96a85beddfcc4a7e61a',
     'LuaByte/Lua/Excels/Data/character/skin.lua.bytes','3831601135005291437'),
    ('2_tsb4vk_ceb6c95cc60da59b57f8.majset','6371458be31072a1ca80dfe32df01947c506af4535a2b743c390ece7a5944ec4',
     'LuaByte/Lua/UI/UI_Character_Skin.lua.bytes','3747913532474006698')]
PROVENANCE = ROOT / 'docs/reference/skin-entrance/provenance.json'

sys.path.insert(0, str(ROOT / 'tools/asset-inspector'))
import UnityPy
from UnityPy.helpers.MeshHelper import MeshHandler
from PIL import Image

UnityPy.config.FALLBACK_UNITY_VERSION = '2022.3.62f2c1'

# Share the component envelope and Unity's curve/module schema with R11.
schema = dict(R=ROOT, json=json)
module = ast.parse((ROOT / 'scripts/import-apk-review-assets.py').read_text('utf8'))
schema_tree = ast.Module(body=[n for n in module.body if isinstance(n, ast.FunctionDef) and n.name == 'editor_json'], type_ignores=[])
exec(compile(schema_tree, 'native-review-schema', 'exec'), schema)
editor_json = schema['editor_json']
expand_curves = runpy.run_path(str(ROOT / 'scripts/skin-entrance-curves.py'))['curves']
cdn_tools = runpy.run_path(str(ROOT / 'scripts/skin-entrance-cdn.py'))
BUILTINS = {'yiji', 'erjietang'}


def write(path, value):
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_bytes((json.dumps(value, ensure_ascii=False, indent=2, allow_nan=False) + '\n').encode('utf8'))


def vec(value):
    return list(value.values())


def finite_fields(value, path=''):
    """Preserve scalar sentinels separately from the JSON component envelope."""
    if isinstance(value, dict):
        for key, item in value.items():
            child = f'{path}.{key}' if path else key
            if isinstance(item, float) and not math.isfinite(item):
                yield dict(path=child, value='nan' if math.isnan(item) else 'inf' if item > 0 else '-inf')
                value[key] = 0
            else:
                yield from finite_fields(item, child)
    elif isinstance(value, list):
        for index, item in enumerate(value):
            yield from finite_fields(item, f'{path}.Array.data[{index}]')


def objkey(obj):
    return obj.assets_file.name, obj.path_id


def render_queue(material, shader):
    if material['m_CustomRenderQueue'] >= 0:
        return material['m_CustomRenderQueue']
    tags = dict(shader['m_SubShaders'][0]['m_Tags']['tags'])
    base, _, adjustment = str(tags.get('QUEUE', 'Geometry')).partition('+')
    return {'Background': 1000, 'Geometry': 2000, 'AlphaTest': 2450,
            'Transparent': 3000, 'Overlay': 4000}[base] + int(adjustment or '0')


def draw_order(parts, native_layers, renderers):
    # The lobby sets the ExportRoot Canvas and the entire EffectRoot
    # SortingGroup to the same sorting layer/order. Individual renderer order
    # is still applied inside the group. The material queue places each pass
    # around the native SkeletonGraphic layer boundaries.
    native = {layer['layer']: layer for layer in native_layers}
    layers = []
    for path in parts:
        suffix = path.rsplit('/', 1)[-1]
        if suffix == 'main':
            layer = native.get(2) or next(iter(native.values()))
        elif suffix.startswith('spine_'):
            layer = native_layers[int(suffix.split('_')[-1])]
        else:
            layer = native[int(suffix)]
        layers.append(dict(part=path, layer=layer['layer'], queue=layer['materials']['m_Material']['queue']))
    layers.sort(key=lambda layer: (layer['queue'], layer['layer']))
    if not layers or len({layer['layer'] for layer in layers}) != len(layers):
        raise ValueError(f'Invalid Spine layer mapping: {parts}')

    groups = {part: [] for part in range(len(layers) + 1)}
    for renderer in renderers:
        slots = {}
        if renderer['sortingLayerID'] != 0:
            raise ValueError(f"Unmapped native sorting layer: {renderer['path']}")
        for slot, queue in enumerate(renderer['queues']):
            if queue is not None:
                # Preserve the R2 order where Unity has no explicit cross-
                # object tie breaker, notably Youbeier's queue-3050 effects.
                part = sum(queue >= layer['queue'] for layer in layers)
                slots.setdefault(part, []).append(slot)
        if not slots:
            raise ValueError(f"No material queue: {renderer['path']}")
        for part, indices in slots.items():
            groups[part].append(dict(index=renderer['index'], slots=indices if len(slots) > 1 else []))
    return dict(layers=layers, segments=[
        dict(afterPart=part, afterLayer=layers[part-1]['layer'] if part else 0, renderers=members)
        for part, members in groups.items() if members])


class Source:
    def __init__(self, native):
        self.native = native
        env = UnityPy.Environment(*map(str, native.effect_bundles()))
        self.cab = {o.assets_file.name: o.assets_file for o in env.objects}
        self.container = {p.lower(): ref.deref() for p, ref in env.container.items()}
        self.paths = {objkey(o): p for p, o in self.container.items()}
        self.preload_paths = {}
        for obj in env.objects:
            if obj.type.name != 'AssetBundle':
                continue
            data = obj.read_typetree()
            for path, info in data['m_Container']:
                begin = info['preloadIndex']
                for ptr in data['m_PreloadTable'][begin:begin+info['preloadSize']]:
                    if ptr['m_FileID'] == 0 and ptr['m_PathID']:
                        key = obj.assets_file.name, ptr['m_PathID']
                        self.preload_paths.setdefault(key, set()).add(path)
        self.bundle_paths = {}
        for path, obj in self.container.items():
            if path.endswith('.fbx'):
                self.bundle_paths.setdefault(obj.assets_file.name, []).append(path)
                # Map each submesh to its real FBX container via the serialized hierarchy.
                if obj.type.name == 'GameObject':
                    for _, _, _, components in self.tree(obj):
                        for comp in components:
                            if comp.type.name not in ('MeshFilter', 'SkinnedMeshRenderer'):
                                continue
                            mesh = self.resolve(comp, comp.read_typetree()['m_Mesh'])
                            if mesh and not isinstance(mesh, str):
                                self.paths[objkey(mesh)] = path
        self.records = {}
        self.animation_gaps = []
        directory = ROOT / 'unity/Assets/Resources/Majsoul/CharacterDirectory/catalog.json'
        self.parts = {s['id']: s['parts'] for role in json.loads(directory.read_text('utf8'))['roles']
                      for s in role['skins']}
        self.orders = {}

    def resolve(self, owner, ref):
        if not ref or not ref['m_PathID']:
            return None
        file = owner.assets_file
        if ref['m_FileID']:
            cab = file.externals[ref['m_FileID'] - 1].path.rsplit('/', 1)[-1]
            if cab == 'unity default resources':
                return {10202: 'Cube', 10206: 'Cylinder', 10207: 'Sphere', 10208: 'Capsule', 10209: 'Plane', 10210: 'Quad'}[ref['m_PathID']]
            file = self.cab[cab]
        return file.objects[ref['m_PathID']]

    def record(self, obj, context=None):
        key = objkey(obj)
        if key in self.records:
            return
        name = obj.assets_file.parent.name
        path = self.paths.get(key)
        parents = sorted(self.preload_paths.get(key, []))
        obj_name = obj.read_typetree()['m_ParsedForm']['m_Name'] if obj.type.name=='Shader' else obj.peek_name()
        proof = self.native.proof[name]
        self.records[key] = dict(proof, containerPath=path or context or (parents[0] if len(parents)==1 else ''),
                                 type=obj.type.name, name=obj_name or '', pathID=str(obj.path_id),
                                 objectSha256=hashlib.sha256(obj.get_raw_data()).hexdigest())
        if not path:
            self.records[key]['subObject'] = True
            if parents:
                self.records[key]['containerCandidates'] = parents

    def tree(self, go, parent=-1, nodes=None):
        if nodes is None:
            nodes = []
        components = [self.resolve(go, c['component']) for c in go.read_typetree()['m_Component']]
        transform = next(c for c in components if c.type.name in ('Transform', 'RectTransform'))
        index = len(nodes)
        nodes.append((go, transform, parent, components))
        for ptr in transform.read_typetree()['m_Children']:
            child = self.resolve(transform, ptr)
            self.tree(self.resolve(child, child.read_typetree()['m_GameObject']), index, nodes)
        return nodes

    def texture(self, obj, folder):
        relative = 'Textures/' + (str(obj.path_id) if obj else 'white')
        destination = folder / (relative + '.png')
        settings, data = {}, {}
        if obj:
            self.record(obj)
            data = obj.read_typetree()
            settings = data['m_TextureSettings']
        if not destination.is_file():
            destination.parent.mkdir(parents=True, exist_ok=True)
            image = obj.read().image if obj else Image.new('RGBA', (2, 2), 'white')
            image.save(destination)
        references = dict(texture=relative, filterMode=settings.get('m_FilterMode', 1),
                          wrapU=settings.get('m_WrapU', 0), wrapV=settings.get('m_WrapV', 0))
        write(destination.with_suffix('.json'), dict(references,sRGB=data.get('m_ColorSpace',1)==1,
              mipmaps=data.get('m_MipCount',1)>1,aniso=settings.get('m_Aniso',1)))
        return references

    def material(self, obj, folder):
        relative = 'Materials/' + str(obj.path_id) + '.json'
        self.record(obj)
        data = obj.read_typetree()
        shader = self.resolve(obj, data['m_Shader'])
        self.record(shader)
        shader = shader.read_typetree()['m_ParsedForm']
        state = shader['m_SubShaders'][0]['m_Passes'][0]['m_State']
        props = data['m_SavedProperties']
        floats, colors, textures = (dict(props[k]) for k in ('m_Floats', 'm_Colors', 'm_TexEnvs'))
        def setting(value):
            return floats.get(value['name'], value['val'])
        texture = textures.get('_MainTex')
        extra = []
        for name, tex in textures.items():
            if name != '_MainTex' and tex['m_Texture']['m_PathID']:
                extra.append(dict(name=name, scale=vec(tex['m_Scale']), offset=vec(tex['m_Offset']),
                                  **self.texture(self.resolve(obj, tex['m_Texture']), folder)))
        source_queue = render_queue(data, shader)
        write(folder / relative, dict(
            materialName=data['m_Name'], shaderName=shader['m_Name'], keywords=data.get('m_ValidKeywords', []),
            srcBlend=setting(state['rtBlend0']['srcBlend']), dstBlend=setting(state['rtBlend0']['destBlend']),
            zTest=setting(state['zTest']), zWrite=setting(state['zWrite']), cull=setting(state['culling']),
            textureScale=vec(texture['m_Scale']) if texture else [1, 1],
            textureOffset=vec(texture['m_Offset']) if texture else [0, 0], extraTextures=extra,
            floats=[dict(name=k, value=v) for k, v in floats.items()],
            colors=[dict(name=k, value=[n if math.isfinite(n) else 0 for n in vec(v)]) for k, v in colors.items()],
            nonfiniteColors=[k for k, v in colors.items() if not all(map(math.isfinite, vec(v)))],
            hasSourceQueue=True, sourceQueue=source_queue,
            **self.texture(self.resolve(obj, texture['m_Texture']) if texture else None, folder)))
        return relative, source_queue

    def layer_materials(self, graphic, data):
        result = {}
        for name in ('m_Material', 'additiveMaterial', 'multiplyMaterial', 'screenMaterial'):
            material = self.resolve(graphic, data[name])
            if material is None:
                continue
            self.record(material)
            material_data = material.read_typetree()
            shader = self.resolve(material, material_data['m_Shader'])
            self.record(shader)
            parsed = shader.read_typetree()['m_ParsedForm']
            result[name] = dict(name=material_data['m_Name'], materialPathID=str(material.path_id),
                                shader=parsed['m_Name'], shaderPathID=str(shader.path_id),
                                serializedQueue=material_data['m_CustomRenderQueue'],
                                queue=render_queue(material_data, parsed))
        return result

    def mesh(self, obj, folder):
        if isinstance(obj, str):
            relative = 'Meshes/' + obj + '.json'
            write(folder / relative, dict(builtin=obj))
        else:
            relative = 'Meshes/' + str(obj.path_id) + '.json'
            subpaths = self.bundle_paths.get(obj.assets_file.name, [])
            self.record(obj, subpaths[0] if len(subpaths) == 1 else None)
            mesh = MeshHandler(obj.read())
            mesh.process()
            def flat(rows, count):
                return [float(x) for row in (rows or []) for x in row[:count]]
            data = obj.read_typetree()
            shapes = data['m_Shapes']
            morphs = []
            for channel in shapes['channels']:
                for i in range(channel['frameIndex'], channel['frameIndex']+channel['frameCount']):
                    frame = shapes['shapes'][i]
                    sparse = shapes['vertices'][frame['firstVertex']:frame['firstVertex']+frame['vertexCount']]
                    morphs.append(dict(name=channel['name'], weight=shapes['fullWeights'][i],
                                       indices=[v['index'] for v in sparse],
                                       vertices=[v for delta in sparse for v in vec(delta['vertex'])],
                                       normals=[v for delta in sparse for v in vec(delta['normal'])],
                                       tangents=[v for delta in sparse for v in vec(delta['tangent'])]))
            write(folder / relative, dict(vertices=flat(mesh.m_Vertices, 3), uv=flat(mesh.m_UV0, 2),
                  uv1=flat(mesh.m_UV1, 2), colors=flat(mesh.m_Colors, 4), normals=flat(mesh.m_Normals, 3),
                  tangents=flat(mesh.m_Tangents, 4), weights=flat(mesh.m_BoneWeights, 4),
                  boneIndices=[int(x) for x in flat(mesh.m_BoneIndices, 4)],
                  bindposes=[v for pose in data['m_BindPose'] for v in pose.values()], morphs=morphs,
                  groups=[dict(indices=[index for tri in group for index in tri]) for group in mesh.get_triangles()]))
        return relative

    def states(self, animator, folder, nodes, node_index, morph_names):
        if not animator:
            return [], None
        controller = self.resolve(animator, animator.read_typetree()['m_Controller'])
        if controller is None:
            return [], None
        self.record(controller)
        data = controller.read_typetree()
        stem = '' if node_index == 0 else f'{node_index}-'
        write(folder / (stem + 'original-controller.json'), data)
        names = dict(data['m_TOS'])
        machine, = data['m_Controller']['m_StateMachineArray']
        machine = machine['data']
        result = []
        material_properties = {'_MainTex_ST'}
        for path in (folder/'Materials').glob('*.json'):
            material = json.loads(path.read_text('utf8'))
            material_properties.update(p['name'] for k in ('floats','colors') for p in material[k])
            material_properties.update(p['name']+'_ST' for p in material['extraTextures'])
        particle_properties = {'simulationSpeed'}
        parents = {node_index: 0}
        subtree = [dict(nodes[node_index], parent=-1)]
        for i, node in enumerate(nodes[node_index+1:], node_index+1):
            if node['parent'] in parents:
                parents[i] = len(subtree)
                subtree.append(dict(node, parent=parents[node['parent']]))
        for entry in machine['m_StateConstantArray']:
            state = entry['data']
            tree, = state['m_BlendTreeConstantArray']
            motion, = tree['data']['m_NodeArray']
            clip = self.resolve(controller, data['m_AnimationClips'][motion['data']['m_ClipID']])
            self.record(clip)
            clip_data = clip.read_typetree()
            assert not clip_data['m_ClipBindingConstant']['pptrCurveMapping'], clip_data['m_Name']
            if state['m_TransitionConstantArray'] or clip_data['m_Events']:
                self.animation_gaps.append(dict(skin=int(folder.name), node=node_index,
                                                clip=clip_data['m_Name'], reason='Controller transition or Unity clip event'))
            native_curves = expand_curves(clip_data,subtree,material_properties,particle_properties,morph_names)
            if native_curves['unbound']:
                self.animation_gaps.append(dict(skin=int(folder.name), node=node_index, clip=clip_data['m_Name'],
                                                unbound=len(native_curves['unbound'])))
            animation = 'Animations/'+stem+clip_data['m_Name']+'.json'
            write(folder/animation,native_curves)
            result.append(dict(name=names[state['m_NameID']], clip=clip_data['m_Name'],
                               address=self.paths.get(objkey(clip),''),
                               bundle=clip.assets_file.parent.name,
                               animation=animation, loop=state['m_Loop'], writeDefaults=state['m_WriteDefaultValues'],
                               speed=state['m_Speed'], duration=clip_data['m_MuscleClip']['m_StopTime']))
        return result, result[machine['m_DefaultState']]['name']

    def export(self, skin, key, audio, has_effect):
        folder = OUT / key / str(skin)
        if not has_effect:
            write(folder / 'effect.json', dict(nodes=[], controllers=[], audio=audio))
            return
        prefix = f'myassets/spine/{skin}/'
        export = self.container[prefix + 'exportroot.prefab']
        self.record(export)
        exported = {row[0].peek_name(): row for row in self.tree(export) if row[2] in (-1, 0)}
        embedded, root_transform, _, _ = exported['EffectRoot']
        effect = self.container.get(prefix + 'effectroot.prefab', embedded)
        self.record(effect, prefix + 'exportroot.prefab#EffectRoot')
        graph = self.tree(effect)
        export_graph = {name: (row[1], row[3]) for name, row in exported.items()}
        cam_transform, cam_components = export_graph['cameraMini']
        camera = next(c for c in cam_components if c.type.name == 'Camera').read_typetree()
        for suffix in ('_spine_offset.json', '_info.json'):
            text_asset = self.container.get(prefix + str(skin) + suffix)
            if text_asset is None:
                continue
            self.record(text_asset)
            write(folder / suffix.lstrip('_'), json.loads(text_asset.read().m_Script))
        graphic_details, native_layers = [], []
        canvas = next(c for c in export_graph['ExportRoot'][1] if c.type.name == 'Canvas').read_typetree()
        renderers, paths = [], []
        for layer in ('1', '2', '3'):
            character = self.container.get(prefix + layer + '/character.prefab')
            if not character:
                continue
            self.record(character)
            character_graph = self.tree(character)
            _, rect, _, components = character_graph[0]
            graphic = next(c for c in components if c.type.name == 'MonoBehaviour' and 'skeletonDataAsset' in c.read_typetree())
            graphic_data = graphic.read_typetree()
            skeleton = self.resolve(graphic, graphic_data['skeletonDataAsset'])
            self.record(skeleton)
            skeleton_data = skeleton.read_typetree()
            self.record(self.resolve(skeleton, skeleton_data['skeletonJSON']))
            graphic_details.append(dict(layer=layer, transform=rect.read_typetree(), scale=skeleton_data['scale'],
                                        graphic=graphic_data))
            native_layers.append(dict(layer=int(layer), prefab=self.paths[objkey(character)],
                                      pathID=str(character.path_id), materials=self.layer_materials(graphic, graphic_data),
                                      canvases=[c.read_typetree() for _, _, _, comps in character_graph
                                                for c in comps if c.type.name == 'Canvas']))
        indices = {objkey(c): index for index, (_, _, _, cs) in enumerate(graph) for c in cs if c.type.name == 'ParticleSystem'}
        transforms = {objkey(t): i for i, (_, t, _, _) in enumerate(graph)}
        def transform_index(owner, ptr):
            obj = self.resolve(owner, ptr)
            return -1 if obj is None else transforms[objkey(obj)]
        nodes = []
        for index, (go, transform, parent, components) in enumerate(graph):
            paths.append((paths[parent]+'/' if parent>=0 else '')+go.peek_name())
            data = (root_transform if index == 0 else transform).read_typetree()
            node = dict(name=go.peek_name(), parent=parent, active=bool(go.read_typetree()['m_IsActive']),
                        position=vec(data['m_LocalPosition']), rotation=vec(data['m_LocalRotation']), scale=vec(data['m_LocalScale']))
            if transform.type.name == 'RectTransform':
                node['rect'] = {name: vec(data['m_' + name[0].upper() + name[1:]])
                                for name in ('anchorMin', 'anchorMax', 'anchoredPosition', 'sizeDelta', 'pivot')}
            by_type = {c.type.name: c for c in components}
            if 'ParticleSystem' in by_type:
                particle = by_type['ParticleSystem']
                ps = particle.read_typetree()
                sub_emitters = ps['SubModule']['subEmitters']
                # The native PPtrs are rebuilt by the importer. Empty entries
                # with zero instanceID can corrupt Unity's native module list.
                ps['SubModule']['subEmitters'] = []
                node['particle'] = f'Data/{index}-particle.json'
                envelope = editor_json('ParticleSystem', ps)
                node['particleSpecialFloats'] = list(finite_fields(envelope['ParticleSystem']))
                write(folder / node['particle'], envelope)
                node['subEmitters'] = [dict(node=indices[objkey(self.resolve(particle, sub['emitter']))],
                                            type=sub['type'], properties=sub['properties'], probability=sub['emitProbability'])
                                       for sub in sub_emitters if sub['emitter']['m_PathID']]
            renderer = by_type.get('ParticleSystemRenderer') or by_type.get('MeshRenderer') or by_type.get('SkinnedMeshRenderer')
            if renderer:
                data = renderer.read_typetree()
                node['renderer'] = f'Data/{index}-renderer.json'
                node['renderEnabled'] = bool(data['m_Enabled'])
                is_particle = renderer.type.name == 'ParticleSystemRenderer'
                stripped = {k: v for k, v in data.items() if k not in
                            ('m_GameObject', 'm_Materials', 'm_Mesh', 'm_Mesh1', 'm_Mesh2', 'm_Mesh3', 'm_Bones', 'm_RootBone')}
                write(folder / node['renderer'], editor_json(renderer.type.name, stripped) if is_particle else {renderer.type.name: stripped})
                materials = [self.material(self.resolve(renderer, ref), folder) if ref['m_PathID'] else ('', None)
                             for ref in data['m_Materials']]
                node['materials'] = [path for path, _ in materials]
                queues = [queue for _, queue in materials]
                renderers.append(dict(index=len(renderers), node=index, path=paths[index], queues=queues,
                                      sortingLayerID=data['m_SortingLayerID'], sortingOrder=data['m_SortingOrder']))
                if is_particle:
                    node['renderMode'] = data['m_RenderMode']
                    node['streams'] = list(data['m_VertexStreams']) if data['m_UseCustomVertexStreams'] else []
                    node['trailStreams'] = list(data['m_TrailVertexStreams']) if data['m_UseCustomTrailVertexStreams'] else []
                    node['meshes'] = [self.mesh(self.resolve(renderer, data[k]), folder)
                                      for k in ('m_Mesh', 'm_Mesh1', 'm_Mesh2', 'm_Mesh3') if data.get(k, {}).get('m_PathID')]
                elif renderer.type.name == 'SkinnedMeshRenderer':
                    node['mesh'] = self.mesh(self.resolve(renderer, data['m_Mesh']), folder)
                    node['boneNodes'] = [transform_index(renderer, ptr) for ptr in data['m_Bones']]
                    node['rootBone'] = transform_index(renderer, data['m_RootBone'])
                    node['boundsCenter'] = vec(data['m_AABB']['m_Center'])
                    node['boundsSize'] = [2*v for v in vec(data['m_AABB']['m_Extent'])]
                    node['blendShapeWeights'] = data['m_BlendShapeWeights']
                else:
                    mf = by_type['MeshFilter']
                    mesh = self.resolve(mf, mf.read_typetree()['m_Mesh'])
                    if mesh:
                        node['mesh'] = self.mesh(mesh, folder)
            nodes.append(node)
        mask = None
        mask_texture,mask_center,mask_size = None, dict(x=0, y=0), dict(x=0, y=0)
        if 'GlobalMask' in export_graph:
            t, cs = export_graph['GlobalMask']
            image = next(c for c in cs if c.type.name == 'MonoBehaviour')
            image_data = image.read_typetree()
            mask_texture = self.texture(self.resolve(image, image_data['m_Texture']), folder)
            rect = t.read_typetree()
            mask_size = {k: rect['m_SizeDelta'][k] * abs(rect['m_LocalScale'][k]) for k in 'xy'}
            mask_center = {k: rect['m_AnchoredPosition'][k] + (0.5-rect['m_Pivot'][k])*mask_size[k] for k in 'xy'}
            mask = dict(transform=t.read_typetree(), component=image_data,
                        script=self.resolve(image, image_data['m_Script']).read_typetree()['m_ClassName'])
        morph_names = {shape['name'] for node in nodes if 'boneNodes' in node
                       for shape in json.loads((folder/node['mesh']).read_text('utf8'))['morphs']}
        controllers = []
        for i, (_, _, _, components) in enumerate(graph):
            anim = next((c for c in components if c.type.name == 'Animator'), None)
            states, default = self.states(anim, folder, nodes, i, morph_names)
            if states:
                controllers.append(dict(node=i, states=states, defaultState=default))
        layer_two = next((layer for layer in graphic_details if layer['layer'] == '2'), graphic_details[0])
        origin = layer_two['transform']['m_AnchoredPosition']
        order = draw_order(self.parts[skin], native_layers, renderers)
        self.orders[skin] = dict(skin=skin, key=key, exportPrefab=self.paths[objkey(export)],
                                 exportPathID=str(export.path_id),
                                 rootCanvas={k:v for k,v in canvas.items() if 'Sorting' in k or k=='m_RenderMode'},
                                 nativeLayers=native_layers, renderers=renderers, **order)
        write(folder / 'effect.json', dict(nodes=nodes, controllers=controllers, audio=audio,
              order=order,
              skeletonScale=layer_two['scale'], referencePixelsPerUnit=100, skeletonOrigin=origin,
              maskTexture=mask_texture['texture'] if mask_texture else None, maskCenter=mask_center, maskSize=mask_size,
              emissionCompression=3.5 if skin == 40013103 else 0,
              cameraNear=camera['near clip plane'], cameraFar=camera['far clip plane'],
              cameraZ=cam_transform.read_typetree()['m_LocalPosition']['z']))
        write(folder / 'original-layout.json', dict(canvas=[c.read_typetree() for c in export_graph['ExportRoot'][1]
               if c.type.name in ('Canvas', 'CanvasGroup')], spineLayers=graphic_details, globalMask=mask,
               camera=camera, effectTransform=root_transform.read_typetree()))
        clips = sum(len(c['states']) for c in controllers)
        print(key, len(nodes), 'nodes,', len(indices), 'particles,', clips, 'states,', len(audio), 'audio clips')
        return dict(nodes=len(nodes), particles=len(indices), states=clips)


def resolve_audio(native, table):
    index = OUT.parent / 'cdn/resversion.json'
    web_paths = json.loads(index.read_text('utf8'))['res'] if index.is_file() else {}
    case_paths = {}
    for name in web_paths:
        if name.startswith('audio/skin/'):
            path = name.removeprefix('audio/skin/')
            case_paths.setdefault(path.casefold(), set()).add(path)
    previous = json.loads(PROVENANCE.read_text('utf8'))['audio']
    jobs = []
    for skin in native.inventory:
        ident = skin['skin']
        if skin['greetingAudio'] or any(part['events'] for part in skin['greeting']):
            jobs.append((skin, 'greeting', table.get(ident, {}).get('greeting')))
        # Preserve the additional R1 assets without widening lobby playback.
        jobs.extend((skin, row['event'], table.get(ident, {}).get(row['event']))
                    for row in previous if row['skin'] == ident and row['event'] != 'greeting')

    def resolve(job):
        skin, event, table_path = job
        ident = skin['skin']
        if not table_path:
            return None, dict(skin=ident, event=event, reason='No audio entry in native character/skin')
        path = table_path + '.mp3'
        candidates = set(case_paths.get(path.casefold(), ()))
        candidates.update(e['audio'] for layer in skin['greeting'] for e in layer['events']
                          if event == 'greeting' and e['audio'].casefold() == path.casefold())
        errors = []
        for candidate in [path, *sorted(candidates - {path})]:
            try:
                source, proof = native.sound(candidate)
            except (OSError, ValueError) as error:
                errors.append(dict(path=candidate, reason=str(error), **(
                    {'httpStatus': error.code} if isinstance(error, HTTPError) else {})))
                continue
            record = dict(skin=ident, event=event, tablePath=table_path, bundle=None, pathID=None,
                          containerPath='Assets/MyAssets/audio/skin/' + candidate, **proof)
            return dict(path=candidate, eventName=event, file=source.relative_to(OUT.parent).as_posix()), record
        return None, dict(skin=ident, event=event, tablePath=table_path, attempts=errors)

    with ThreadPoolExecutor(max_workers=8) as pool:
        results = list(pool.map(resolve, jobs))
    clips, records, unresolved = {}, [], []
    for clip, record in results:
        if clip:
            clips.setdefault(record['skin'], []).append(clip)
            records.append(record)
        else:
            unresolved.append(record)
    return clips, records, unresolved


def celebrate_candidate(native, plan_only):
    # v1 already contains the required effect states. Update only the audio
    # references on existing assets, with the same GUIDs and full role coverage.
    work = OUT.parent / 'candidate-v2'
    rows = json.loads(PROVENANCE.with_name('celebrate-inventory.json').read_text('utf8'))['skins']
    base = ROOT / 'unity/Assets/Resources/Majsoul/CharacterDirectory/packs-windows.json'
    packs = {p['key']: p for p in json.loads(base.read_text('utf8'))['packs']}
    keys = sorted({row['key'] for row in rows if row['needsV2']})
    if any(row['missingEffectRoot'] for row in rows):
        raise ValueError('A v1 EffectRoot is incomplete. Restore its native import before building v2.')
    plan = dict(tag='character-entrance-2026-12-v2', published=False, packs=[])
    for key in keys:
        prior = packs[key].get('entrance')
        skin_ids = {r['skin'] for r in rows if r['key'] == key and r['needsV2']}
        skin_ids.update(prior['skins'] if prior else ())
        plan['packs'].append(dict(key=key, version=2, skins=sorted(skin_ids)))
    write(work / 'attachment-plan.json', plan)
    if plan_only:
        print(f'Planned {len(keys)} changed role attachments and builtin audio in {work}')
        return
    web_index = json.loads((OUT.parent / 'cdn/resversion.json').read_text('utf8'))['res']
    case_paths = {}
    for asset in web_index:
        if asset.startswith('audio/skin/'):
            path = asset.removeprefix('audio/skin/')
            case_paths.setdefault(path.casefold(), set()).add(path)
    jobs = [(r, event, path) for r in rows for event, path in r['missingEventAudio'].items()]

    def get(job):
        row, event, path = job
        errors = []
        for candidate in [path, *sorted(case_paths.get(path.casefold(), set()) - {path})]:
            try:
                file, proof = native.sound(candidate)
                return dict(key=row['key'], skin=row['skin'], builtin=row['builtin'], eventName=event,
                            path=path, sourcePath=candidate, file=file.relative_to(OUT.parent).as_posix(), **proof)
            except (OSError, ValueError) as error:
                errors.append(f'{candidate}: {error}')
        return dict(skin=row['skin'], event=event, tablePath=path, attempts=errors)

    with ThreadPoolExecutor(max_workers=8) as pool:
        results = list(pool.map(get, jobs))
    verified = [row for row in results if 'file' in row]
    missing = [row for row in results if 'attempts' in row]
    write(work / 'audio-audit.json', dict(audio=verified, unresolved=missing))
    if missing:
        raise RuntimeError(f'{len(missing)} celebrate clips unresolved. See {work / "audio-audit.json"}.')
    write(work / 'audio-import.json', dict(audio=verified))
    print(f'Verified {len(verified)} clips for {len(keys)} candidate roles and builtin audio in {work}')


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--fetch', '--fetch-audio', action='store_true', help='Acquire missing native bundles and audio.')
    parser.add_argument('--celebrate-v2', action='store_true', help='Prepare v2 celebration inputs alongside v1.')
    parser.add_argument('--plan-only', action='store_true', help='Write a local v2 build plan without acquiring audio.')
    args = parser.parse_args()
    native = cdn_tools['NativeSources'](UnityPy, args.fetch)
    if args.celebrate_v2:
        celebrate_candidate(native, args.plan_only)
        return
    if args.plan_only:
        parser.error('--plan-only requires --celebrate-v2')
    text, table_source = native.lua('LuaByte/Lua/Excels/Data/character/skin.lua.bytes')
    audio, records, unresolved = resolve_audio(native, cdn_tools['skin_audio_table'](text))
    print(f'Audio {len(records)} verified, {len(unresolved)} unresolved', flush=True)
    write(OUT.parent / 'audio-audit.json', dict(audio=records, unresolved=unresolved))
    source = Source(native)
    targets, coverage, errors = [], [], []
    for row in native.inventory:
        skin, key = row['skin'], row['key']
        clips = audio.get(skin, [])
        entry = dict(skin=skin, key=key, effectRoot=row['effectRoot'], embedded=row['effectInExportRoot'],
                     greetingAudio=next((c['path'] for c in clips if c['eventName'] == 'greeting'), None))
        coverage.append(entry)
        if not row['effectRoot'] and not clips:
            continue
        try:
            entry.update(source.export(skin, key, clips, row['effectRoot']) or {})
        except Exception as error:
            errors.append(dict(skin=skin, error=traceback.format_exc()))
            print(skin, repr(error), flush=True)
            continue
        targets.append(dict(key=key, skin=skin, builtin=key in BUILTINS, effectRoot=row['effectRoot']))
        entry['asset'] = ('Resources/Majsoul/SkinEntrance/' + str(skin) if key in BUILTINS
                          else key + '-entrance-v1-{platform}.bundle')
    write(OUT.parent / 'export-audit.json', dict(coverage=coverage, errors=errors, animationGaps=source.animation_gaps))
    if errors:
        raise RuntimeError(f'{len(errors)} effects failed to export. See export-audit.json.')
    write(PROVENANCE.with_name('render-order.json'), dict(schema=1, skins=list(source.orders.values())))
    write(OUT / 'manifest.json', dict(targets=targets))
    tag = 'character-entrance-2026-12'
    release = 'https://github.com/Rtyu3221cc/YunJianRiiChi/releases/download/'
    groups = {}
    for row in targets:
        if not row['builtin']:
            groups.setdefault(row['key'], []).append(row['skin'])
    write(OUT.parent / 'attachment-plan.json', dict(tag=tag, published=False, packs=[
        dict(key=key, version=1, skins=sorted(skins), urls={
            platform: f'{release}{tag}/{key}-entrance-v1-{platform}.bundle'
            for platform in ('windows', 'android')}) for key, skins in sorted(groups.items())]))
    runtime = []
    for bundle, _, address, path_id in RUNTIME_EVIDENCE:
        if address == table_source['containerPath']:
            runtime.append(table_source)
        else:
            if bundle not in native.proof:
                native.bundle(bundle)
            runtime.append(dict(native.proof[bundle], containerPath=address, pathID=path_id))
    for address in ('LuaByte/Lua/ExcelTool.lua.bytes', 'LuaByte/Lua/UI/UI_Lobby.lua.bytes'):
        _, proof = native.lua(address)
        runtime.append(proof)
    containers = {}
    for path, obj in source.container.items():
        containers.setdefault(obj.assets_file.parent.name, []).append(dict(containerPath=path,pathID=str(obj.path_id)))
    for row in runtime:
        group = containers.setdefault(row['bundle'], [])
        group.append(dict(containerPath=row['containerPath'], pathID=row['pathID']))
    write(PROVENANCE, dict(schema=2, nativeVersion='9.10.532',
          manifest=CDN+'bundle_info_so.majset', liveManifestSha256=LIVE_MANIFEST_SHA,
          runtimeSources=runtime, targets=targets, coverage=coverage, unresolvedAudio=unresolved, audio=records,
          animationGaps=source.animation_gaps,
          bundles=[dict(proof, containers=sorted(containers.get(name, []),key=lambda c:c['containerPath']))
                   for name, proof in sorted(native.proof.items())],
          records=sorted(source.records.values(), key=lambda row: (row['bundle'], row['containerPath'], row['pathID']))))


if __name__ == '__main__':
    main()
