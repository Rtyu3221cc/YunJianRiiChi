"""Expand the compiled November EffectRoot curves into Unity editor bindings.

Stream keys store a cubic segment as a*x^3+b*x^2+c*x+value, dense
channels are samples and constant channels carry one value per binding lane.
"""
import math
import struct
import zlib


def crc(name):
    return zlib.crc32(name.encode('utf8'))


def paths_for(nodes):
    paths = []
    for node in nodes:
        if node['parent'] < 0:
            path = ''
        else:
            parent = paths[node['parent']]
            path = parent + '/' + node['name'] if parent else node['name']
        paths.append(path)
    return {crc(path): path for path in paths}


def compiled_lanes(clip):
    stream, dense, constants = (clip[k] for k in ('m_StreamedClip', 'm_DenseClip', 'm_ConstantClip'))
    lanes = [[] for _ in range(stream['curveCount'])]
    words = stream['data']
    raw = struct.pack('<'+'I'*len(words), *words)
    offset = 0
    while offset < len(raw):
        time, count = struct.unpack_from('<fi', raw, offset)
        offset += 8
        for _ in range(count):
            idx,a,b,c,value = struct.unpack_from('<iffff',raw,offset)
            offset += 20
            if math.isfinite(time):
                lanes[idx].append((time,a,b,c,value))
    for index, samples in enumerate(lanes):
        keys = []
        previous = None
        for time,a,b,c,value in samples:
            incoming = 0
            held = False
            if previous is not None:
                old_time,p,q,r,old_value = previous
                elapsed = time-old_time
                held = (p,q,r)==(0,0,0) and old_value!=value
                incoming = (3*p*elapsed+2*q)*elapsed+r
                if held:
                    keys[-1]['stepOut'] = True
            keys.append(dict(time=time,value=value,inSlope=incoming,outSlope=c,stepIn=held,stepOut=False))
            previous = (time,a,b,c,value)
        assert keys, index
        lanes[index] = keys
    samples = dense['m_SampleArray']
    count = dense['m_CurveCount']
    rate = dense['m_SampleRate']
    for index in range(count):
        values = samples[index::count]
        lanes.append([dict(time=dense['m_BeginTime']+i/rate,value=value,
                           inSlope=(value-values[i-1])*rate if i else 0,
                           outSlope=(values[i+1]-value)*rate if i+1<len(values) else 0)
                      for i,value in enumerate(values)])
    for value in constants['data']:
        lanes.append([dict(time=0,value=value,inSlope=0,outSlope=0)])
    return lanes


def curves(clip, nodes, material_properties, particle_properties, morph_names=()):
    clip_data = clip['m_MuscleClip']
    duration = clip_data['m_StopTime']
    paths = paths_for(nodes)
    lanes = compiled_lanes(clip_data['m_Clip']['data'])
    all_properties = {crc(name)&0xfffffff:name for name in material_properties}
    ps = {crc(name):name for name in particle_properties}
    morphs = {crc(name)&0xfffffff:'blendShape.'+name
              for name in morph_names}
    morphs.update({crc('blendShape.'+name)&0xfffffff:'blendShape.'+name
                   for name in morph_names})
    result, unbound = [], []
    index = 0
    for binding in clip['m_ClipBindingConstant']['genericBindings']:
        kind = binding['typeID']
        attribute = binding['attribute']
        path = paths.get(binding['path'])
        if kind in (4,224):
            prop,axes = {1:('m_LocalPosition','xyz'),2:('m_LocalRotation','xyzw'),
                         3:('m_LocalScale','xyz'),4:('localEulerAnglesRaw','xyz')}[attribute]
            properties = [prop+'.'+axis for axis in axes]
        elif kind == 1 and attribute == crc('m_IsActive'):
            properties = ['m_IsActive']
        elif kind == 198:
            properties = [ps.get(attribute)]
        elif kind == 137 and (attribute&0xfffffff) in morphs:
            properties = [morphs[attribute&0xfffffff]]
        elif kind in (23,137,199):
            if binding['customType'] == 22:
                prop = all_properties.get(attribute & 0xfffffff)
                if prop and not attribute & 0x80000000:
                    axes = 'rgba' if attribute & 0x40000000 else 'xyzw'
                    prop += '.'+axes[(attribute>>28)&3]
                properties = ['material.'+prop if prop else None]
            else:
                properties = ['m_Enabled' if attribute == crc('m_Enabled') else None]
        else:
            raise ValueError(f'Unknown entrance clip binding {path} {binding}')
        for prop in properties:
            keys = lanes[index]
            index += 1
            if path is None or prop is None:
                unbound.append(dict(pathHash=binding['path'],attribute=attribute,typeId=kind,property=prop,keys=keys))
                continue
            if keys[-1]['time'] < duration:
                keys.append(dict(time=duration,value=keys[-1]['value'],inSlope=0,outSlope=0))
            if kind == 1 or prop == 'm_Enabled':
                for key in keys:
                    key.update(stepIn=True,stepOut=True)
            result.append(dict(typeId=kind,path=path,property=prop,keys=keys))
    assert index==len(lanes), (index,len(lanes),clip['m_Name'])
    return dict(curves=result,unbound=unbound,frameRate=clip['m_SampleRate'],loop=clip_data['m_LoopTime'])
