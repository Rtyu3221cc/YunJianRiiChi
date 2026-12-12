using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using Object=UnityEngine.Object;

namespace YunJian.Riichi.Editor {
    public static class SkinEntranceBuild {
        const string Content="Assets/CharacterPacks/Source/";
        const string RenderFolder=Content+"EntranceRendering/";
        const string SourceShader="Assets/Resources/Majsoul/NativeReview/NovR10/NovEffectParticle.shader";
        const string ShaderPath=RenderFolder+"SkinEntranceParticle.shader";

        [Serializable] sealed class Manifest {public Target[] targets;}
        [Serializable] internal sealed class Target {public string key;public int skin;public bool builtin,effectRoot;}
        [Serializable] sealed class Config {
            public Node[] nodes;
            public SkinEntranceOrder order;
            public Controller[] controllers;
            public Audio[] audio;
            public float skeletonScale,referencePixelsPerUnit,cameraNear,cameraFar,cameraZ,emissionCompression;
            public Vector2 skeletonOrigin,maskCenter,maskSize;
            public string maskTexture;
        }
        [Serializable] sealed class Node {
            public string name,particle,renderer,mesh;
            public int parent,renderMode;
            public int[] streams,trailStreams;
            public int[] boneNodes;
            public int rootBone;
            public float[] boundsCenter,boundsSize,blendShapeWeights;
            public bool active,renderEnabled;
            public float[] position,rotation,scale;
            public RectData rect;
            public string[] meshes,materials;
            public SubEmitter[] subEmitters;
            public SpecialFloat[] particleSpecialFloats;
        }
        [Serializable] sealed class RectData {public float[] anchorMin,anchorMax,anchoredPosition,sizeDelta,pivot;}
        [Serializable] sealed class SubEmitter {public int node,type,properties;public float probability;}
        [Serializable] sealed class SpecialFloat {public string path,value;}
        [Serializable] sealed class Controller {public int node;public State[] states;public string defaultState;}
        [Serializable] sealed class MeshMorphs {public Morph[] morphs;}
        [Serializable] sealed class Morph {
            public string name;
            public float weight;
            public int[] indices;
            public float[] vertices,normals,tangents;
        }
        [Serializable] sealed class State {
            public string name,animation;
            public bool loop,writeDefaults;
            public float speed,duration;
        }
        [Serializable] sealed class AnimationData {public float frameRate;public bool loop;public Curve[] curves,unbound;}
        [Serializable] sealed class Curve {public string path,property;public int typeId;public CurveKey[] keys;}
        [Serializable] sealed class CurveKey {public float time,value,inSlope,outSlope;public bool stepIn,stepOut;}
        [Serializable] sealed class Audio {public string path,file,eventName;}
        [Serializable] sealed class CelebrationAudio {public string key,path,file,eventName,sha256;public int skin;public bool builtin;}
        [Serializable] sealed class CelebrationAudioManifest {public CelebrationAudio[] audio;}
        [Serializable] sealed class AttachmentPlan {public Attachment[] packs;}
        [Serializable] sealed class Attachment {public string key;public int version;public int[] skins;}
        [Serializable] sealed class TextureData {public int filterMode,wrapU,wrapV,aniso;public bool sRGB,mipmaps;}
        static string Repo=>Environment.GetEnvironmentVariable("YUNJIAN_SKIN_ENTRANCE_REPO")
            ??throw new InvalidOperationException("Set YUNJIAN_SKIN_ENTRANCE_REPO to the shared checkout.");
        static string Work=>Path.GetFullPath(Path.Combine(Repo,"build/skin-entrance"));
        static string Export=>Path.Combine(Work,"source");
        static string Candidate=>Path.Combine(Work,"candidate-v2");
        internal static string Imported(Target row)=>row.builtin?"Assets/Resources/Majsoul/SkinEntrance/"+row.skin+"/":
            Content+row.key+"/Entrance/"+row.skin+"/";
        static string Input(Target row)=>Path.Combine(Export,row.key,row.skin.ToString());
        internal static Target[] Targets()=>Read<Manifest>(Export,"manifest.json").targets;
        static T Read<T>(string dir,string path)=>JsonUtility.FromJson<T>(File.ReadAllText(Path.Combine(dir,path)));
        static Vector2 V2(float[] p)=>new Vector2(p[0],p[1]);
        static Vector3 V3(float[] p)=>new Vector3(p[0],p[1],p[2]);
        static void RestoreSpecialFloats(ParticleSystem particles,SpecialFloat[] values){
            if(values==null||values.Length==0)return;
            var serialized=new SerializedObject(particles);
            const string keyPath=".m_Curve.Array.data[";
            foreach(var value in values){
                float number=value.value=="inf"?float.PositiveInfinity:value.value=="-inf"?float.NegativeInfinity:float.NaN;
                var property=serialized.FindProperty(value.path);
                if(property!=null){property.floatValue=number;continue;}
                // Unity exposes min/max AnimationCurve properties as whole
                // curves. Their individual keys may have no SerializedProperty.
                int marker=value.path.IndexOf(keyPath,StringComparison.Ordinal);
                if(marker<0)throw new InvalidDataException(value.path);
                int start=marker+keyPath.Length,end=value.path.IndexOf(']',start);
                int index=int.Parse(value.path.Substring(start,end-start));
                var curveProperty=serialized.FindProperty(value.path.Substring(0,marker))
                    ??throw new InvalidDataException(value.path);
                var curve=curveProperty.animationCurveValue;
                var key=curve[index];
                switch(value.path.Substring(end+2)){
                    case "inSlope":key.inTangent=number;break;
                    case "outSlope":key.outTangent=number;break;
                    default:throw new InvalidDataException(value.path);
                }
                curve.MoveKey(index,key);
                curveProperty.animationCurveValue=curve;
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        static void CopyUnchanged(string source,string destination){
            var bytes=File.ReadAllBytes(source);
            if(!File.Exists(destination)||!File.ReadAllBytes(destination).SequenceEqual(bytes))File.WriteAllBytes(destination,bytes);
        }
        static string TextureMeta(TextureData data)=>$@"TextureImporter:
  internalIDToNameTable: []
  externalObjects: {{}}
  serializedVersion: 13
  mipmaps:
    enableMipMap: {(data.mipmaps?1:0)}
    sRGBTexture: {(data.sRGB?1:0)}
    alphaTestReferenceValue: 0.5
  isReadable: 0
  streamingMipmaps: 0
  generateCubemap: 6
  textureFormat: 1
  maxTextureSize: 8192
  textureSettings:
    serializedVersion: 2
    filterMode: {data.filterMode}
    aniso: {data.aniso}
    mipBias: 0
    wrapU: {data.wrapU}
    wrapV: {data.wrapV}
    wrapW: 0
  nPOTScale: 0
  spriteMode: 0
  alphaUsage: 1
  alphaIsTransparency: 0
  textureType: 0
  textureShape: 1
  swizzle: 50462976
  platformSettings:
  - serializedVersion: 4
    buildTarget: DefaultTexturePlatform
    maxTextureSize: 8192
    textureFormat: -1
    textureCompression: 0
    compressionQuality: 50
    overridden: 0
  userData:
  assetBundleName:
  assetBundleVariant:
";
        const string AudioMeta=@"AudioImporter:
  externalObjects: {}
  serializedVersion: 8
  defaultSettings:
    serializedVersion: 2
    loadType: 1
    sampleRateSetting: 0
    sampleRateOverride: 44100
    compressionFormat: 1
    quality: 1
    conversionMode: 0
    preloadAudioData: 1
  platformSettingOverrides: {}
  forceToMono: 0
  normalize: 0
  loadInBackground: 0
  ambisonic: 0
  3D: 0
  userData:
  assetBundleName:
  assetBundleVariant:
";
        const string ShaderMeta=@"ShaderImporter:
  externalObjects: {}
  defaultTextures: []
  nonModifiableTextures: []
  userData:
  assetBundleName:
  assetBundleVariant:
";
        static void ImporterMeta(string asset,string settings){
            string meta=asset+".meta";
            if(File.Exists(meta))return;
            using(var sha=SHA256.Create()){
                string guid=BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(asset))).Replace("-","").Substring(0,32).ToLowerInvariant();
                File.WriteAllText(meta,"fileFormatVersion: 2\nguid: "+guid+"\n"+settings);
            }
        }
        static Shader ImportInputs(Target[] targets){
            Directory.CreateDirectory(RenderFolder);
            string source=File.ReadAllText(SourceShader);
            string shader=source.Replace("YunJian/NovR10EffectParticle","YunJian/SkinEntranceParticle")
                .Replace(" Properties {",@" Properties {
  _EntranceSlotVisible (""Entrance material slot visible"",Float)=1
  _SrcAlphaBlend (""Source alpha blend"",Float)=1 _DstAlphaBlend (""Destination alpha blend"",Float)=10
  _EntranceMaskEnabled (""Lobby canvas mask enabled"",Float)=0 _EntranceMaskTex (""Lobby canvas mask"",2D)=""white""{}
  _EntranceMaskRect (""Lobby canvas mask centre and size"",Vector)=(0,0,1,1)
  _EntranceSubEnabled (""Secondary texture enabled"",Float)=0 _SubTex (""Secondary texture"",2D)=""white""{}
  _SubAnim (""Secondary UV animation"",Vector)=(0,0,0,0) _SubTexColor (""Secondary tint"",Color)=(1,1,1,1)
  _SubBlend (""Secondary mix"",Float)=1 _SubMode (""Secondary blend mode"",Float)=0
  _SubCustom (""Secondary custom offset"",Float)=0 _SubClampU (""Secondary clamp U"",Float)=0 _SubClampV (""Secondary clamp V"",Float)=0")
                .Replace("Blend [_SrcBlend] [_DstBlend]","Blend [_SrcBlend] [_DstBlend], [_SrcAlphaBlend] [_DstAlphaBlend]")
                .Replace("   float4 frag(v2f i):SV_Target {",@"   float _EntranceSlotVisible;
   float4 frag(v2f i):SV_Target {
    clip(_EntranceSlotVisible-.5);")
                .Replace("   struct v2f {",@"   sampler2D _EntranceMaskTex,_SubTex;
   float4 _EntranceMaskRect,_SubTex_ST,_SubAnim,_SubTexColor;
   float _EntranceMaskEnabled,_EntranceSubEnabled,_SubBlend,_SubMode,_SubCustom,_SubClampU,_SubClampV;
   float entranceMask(float2 pos) {
    if(_EntranceMaskEnabled<.5)return 1;
    float2 uv=(pos-_EntranceMaskRect.xy)/_EntranceMaskRect.zw+.5;
    if(any(uv<0)||any(uv>1))discard;
    return tex2D(_EntranceMaskTex,uv).a;
   }
   struct v2f {float2 canvasPos:TEXCOORD3;")
                .Replace("o.color=v.color;return o;","o.color=v.color;o.canvasPos=mul(unity_ObjectToWorld,v.vertex).xy;return o;")
                .Replace("else c.rgb+=_DissolveEdgeMode","else if(_EntranceSubEnabled<.5)c.rgb+=_DissolveEdgeMode")
                .Replace("     c*=i.color;c.a=saturate(c.a);return c*_SpineAnimAlpha;",@"     if(_EntranceSubEnabled>.5){
      float2 subUV=i.uv*_SubTex_ST.xy+_SubTex_ST.zw+i.data2.xy*_SubCustom;
      subUV=lerp(subUV,saturate(subUV),float2(_SubClampU,_SubClampV));
      float4 sub=tex2D(_SubTex,standardUV(subUV,float4(1,1,0,0),_SubAnim));
      float3 secondary=sub.rgb*sub.a*_SubTexColor.rgb;
      float3 mixed=lerp(c.rgb,secondary,_SubBlend)+_DissolveEdgeColor.rgb;
      c.rgb=_SubMode>1?c.rgb+secondary:lerp(mixed,c.rgb+secondary*(secondary-c.rgb),_SubMode);
     }
     c*=i.color;c.a=saturate(c.a);
     return c*_SpineAnimAlpha*entranceMask(i.canvasPos);")
                .Replace("return float4(rgb*i.color.rgb,saturate(alpha));",
                    "return float4(rgb*i.color.rgb,saturate(alpha))*entranceMask(i.canvasPos);");
            string atlasProperties="",atlasUniforms="";
            foreach(string name in new[]{"Main","Mask","Dissolve","Distortion","DMask","AMBlight"}){
                atlasProperties+=$"\n  _{name}AtlasInfo (\"{name} atlas rect\",Vector)=(0,0,1,1) _{name}TexWrap (\"{name} atlas clamp\",Float)=0";
                atlasUniforms+=$"\n   float4 _{name}AtlasInfo; float _{name}TexWrap;";
                string uv=$"sourceUV(i.uv,_{name}Tex_ST,_{name}Anim)";
                // Pass distorted UVs through the atlas map after distortion.
                string tail=name switch {
                    "Main"=>"+distortion*_MainTexDistortion",
                    "Mask"=>"+distortion*_MaskTexDistortion",
                    "Dissolve"=>"+distortion*_EdgeDistortion",
                    "AMBlight"=>"+distortion*_AMBlightTexDistortion",
                    _=>""
                };
                shader=shader.Replace(uv+tail,
                    $"entranceUV({uv}{tail},_{name}AtlasInfo,_{name}TexWrap)");
            }
            shader=shader.Replace(" Properties {"," Properties {\n  _EntranceAtlas (\"Native texture atlas\",Float)=0"+atlasProperties)
                .Replace("   struct v2f {",atlasUniforms+@"
   float _EntranceAtlas;
   float2 entranceUV(float2 uv,float4 rect,float clampUV) {
    if(_EntranceAtlas<.5)return uv;
    return lerp(frac(uv),saturate(uv),clampUV)*rect.zw+rect.xy;
   }
   struct v2f {");
            if(shader==source||!shader.Contains("], [_SrcAlphaBlend]"))throw new InvalidDataException("R10 shader layout changed.");
            File.WriteAllText(ShaderPath,shader);
            ImporterMeta(ShaderPath,ShaderMeta);
            foreach(var target in targets){
                string output=Imported(target),input=Input(target);
                Directory.CreateDirectory(output);
                string textures=Path.Combine(input,"Textures");
                if(target.effectRoot)Directory.CreateDirectory(output+"Textures");
                foreach(string path in target.effectRoot?Directory.GetFiles(textures,"*.png"):Array.Empty<string>()){
                    string asset=output+"Textures/"+Path.GetFileName(path);
                    CopyUnchanged(path,asset);
                    ImporterMeta(asset,TextureMeta(Read<TextureData>(textures,Path.GetFileNameWithoutExtension(path)+".json")));
                }
                foreach(var audio in Read<Config>(input,"effect.json").audio){
                    string asset=output+"Audio/"+audio.path;
                    Directory.CreateDirectory(Path.GetDirectoryName(asset));
                    CopyUnchanged(Path.Combine(Work,audio.file),asset);
                    ImporterMeta(asset,AudioMeta);
                }
            }
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            foreach(var target in targets){
                if(!target.effectRoot)continue;
                string output=Imported(target),input=Input(target);
                foreach(string path in Directory.GetFiles(Path.Combine(input,"Textures"),"*.json")){
                    var data=Read<TextureData>(input,Path.Combine("Textures",Path.GetFileName(path)));
                    string asset=output+"Textures/"+Path.GetFileNameWithoutExtension(path)+".png";
                    var importer=AssetImporter.GetAtPath(asset) as TextureImporter;
                    if(importer==null)throw new FileNotFoundException("Texture import failed.",asset);
                    // Repair previously imported R1 metadata in place and keep its GUID.
                    if(importer.textureShape==TextureImporterShape.Texture2D&&importer.textureType==TextureImporterType.Default&&
                       importer.filterMode==(FilterMode)data.filterMode&&importer.wrapModeU==(TextureWrapMode)data.wrapU&&
                       importer.wrapModeV==(TextureWrapMode)data.wrapV&&importer.sRGBTexture==data.sRGB&&
                       importer.mipmapEnabled==data.mipmaps&&importer.anisoLevel==data.aniso)continue;
                    importer.textureType=TextureImporterType.Default;importer.textureShape=TextureImporterShape.Texture2D;
                    importer.filterMode=(FilterMode)data.filterMode;
                    importer.wrapModeU=(TextureWrapMode)data.wrapU;importer.wrapModeV=(TextureWrapMode)data.wrapV;
                    importer.sRGBTexture=data.sRGB;importer.mipmapEnabled=data.mipmaps;importer.anisoLevel=data.aniso;
                    importer.SaveAndReimport();
                }
            }
            return AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath)??throw new InvalidDataException("Entrance shader import failed.");
        }
        public static void Import(){
            var targets=Targets();
            var shader=ImportInputs(targets);
            if(ShaderUtil.ShaderHasError(shader))throw new InvalidDataException("Entrance shader failed to compile.");
            foreach(var target in targets)ImportTarget(target,shader);
            AssetDatabase.SaveAssets();
            Debug.Log("SKIN ENTRANCE IMPORT PASS "+targets.Length);
        }
        public static void ImportCelebration(){
            var rows=Read<CelebrationAudioManifest>(Candidate,"audio-import.json").audio;
            string Folder(CelebrationAudio row)=>Imported(new Target{key=row.key,skin=row.skin,builtin=row.builtin});
            foreach(var row in rows){
                string file=Path.Combine(Work,row.file);
                if(CharacterPackService.HashFile(file)!=row.sha256)throw new InvalidDataException("Celebrate audio changed: "+file);
                string path=Folder(row)+"Audio/"+row.path;
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                CopyUnchanged(file,path);
                ImporterMeta(path,AudioMeta);
            }
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            foreach(var group in rows.GroupBy(Folder)){
                var attachment=AssetDatabase.LoadAssetAtPath<SkinEntranceAsset>(group.Key+"Entrance.asset");
                if(attachment==null)throw new FileNotFoundException("Restore the v1 imported assets first.",group.Key);
                var replacement=group.Select(row=>new SkinEntranceAudio{path=row.path,eventName=row.eventName,
                    clip=AssetDatabase.LoadAssetAtPath<AudioClip>(group.Key+"Audio/"+row.path)
                        ??throw new FileNotFoundException("Celebrate audio import failed.",row.path)}).ToArray();
                attachment.audio=(attachment.audio??Array.Empty<SkinEntranceAudio>())
                    .Where(old=>!replacement.Any(clip=>clip.eventName==old.eventName)).Concat(replacement).ToArray();
                EditorUtility.SetDirty(attachment);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("SKIN CELEBRATE IMPORT PASS "+rows.Length);
        }
        internal static string[] MissingTextures(Target target,IEnumerable<Material> materials){
            string input=Input(target);
            var issues=new List<string>();
            foreach(var material in materials){
                string name=Path.GetFileNameWithoutExtension(AssetDatabase.GetAssetPath(material));
                if(!name.StartsWith("material-",StringComparison.Ordinal))continue;
                string id=name.Substring("material-".Length);
                if(id.EndsWith("-streams",StringComparison.Ordinal))id=id.Substring(0,id.Length-"-streams".Length);
                var definition=Read<NativeMaterialSource>(input,"Materials/"+id+".json");
                var properties=(definition.extraTextures?.Select(t=>t.name)??Enumerable.Empty<string>()).Append("_MainTex");
                foreach(string property in properties)
                    if(!material.HasProperty(property)||material.GetTexture(property)==null)issues.Add(material.name+" "+property);
            }
            return issues.Distinct().OrderBy(s=>s,StringComparer.Ordinal).ToArray();
        }
        static void ImportTarget(Target target,Shader shader){
            string input=Input(target),output=Imported(target);
            var config=Read<Config>(input,"effect.json");
            var nodes=new Transform[config.nodes.Length];
            var particles=new ParticleSystem[nodes.Length];
            var skinned=new SkinnedMeshRenderer[nodes.Length];
            var materials=new Dictionary<(string,bool),Material>();
            var meshes=new Dictionary<string,Mesh>();
            Mesh Mesh(string path){
                if(path==null)return null;
                if(!meshes.TryGetValue(path,out var value)){
                    string text=File.ReadAllText(Path.Combine(input,path));
                    value=NativeEffectR11Import.ImportMesh(text,
                        output+"mesh-"+Path.GetFileNameWithoutExtension(path)+".asset");
                    foreach(var morph in JsonUtility.FromJson<MeshMorphs>(text).morphs??Array.Empty<Morph>()){
                        Vector3[] Dense(float[] deltas){
                            var result=new Vector3[value.vertexCount];
                            for(int i=0;i<morph.indices.Length;i++)
                                result[morph.indices[i]]=new Vector3(deltas[i*3],deltas[i*3+1],deltas[i*3+2]);
                            return result;
                        }
                        value.AddBlendShapeFrame(morph.name,morph.weight,Dense(morph.vertices),Dense(morph.normals),Dense(morph.tangents));
                        EditorUtility.SetDirty(value);
                    }
                    meshes.Add(path,value);
                }
                return value;
            }
            Material Material(string path,bool streams){
                if(string.IsNullOrEmpty(path))return null;
                if(!materials.TryGetValue((path,streams),out var value)){
                    var source=Read<NativeMaterialSource>(input,path);
                    string suffix=streams?"-streams":"";
                    value=NativeEffectR11Import.Material(source,output+"material-"+Path.GetFileNameWithoutExtension(path)+suffix+".mat",output,shader);
                    bool Keyword(string name)=>source.keywords.Contains(name);
                    if(source.shaderName.StartsWith("FizzFX/Normal",StringComparison.Ordinal))value.SetFloat("_SourceFamily",2);
                    value.SetFloat("_EntranceAtlas",source.shaderName=="FizzFX/NormalRenderTextureAtlas"?1:0);
                    value.SetFloat("_CustomStreams",streams?1:0);
                    value.SetFloat("_EntranceMaskEnabled",config.maskTexture!=null&&config.maskSize.x>0&&Keyword("_ENABLE_SPINE_MASK")?1:0);
                    value.SetFloat("_EntranceSubEnabled",Keyword("_SUBENABLE_ON")?1:0);
                    value.SetFloat("_StandardDissolve",Keyword("_DISSOLVEENABLE_ON")?1:0);
                    value.SetFloat("_StandardDistort",Keyword("_DISTORTENABLE_ON")?1:0);
                    value.SetFloat("_StandardDistort2",Keyword("_DISTORT2ENABLE_ON")?1:0);
                    value.SetFloat("_StandardDistortMask",Keyword("_DISTORTMASKENABLE_ON")?1:0);
                    EditorUtility.SetDirty(value);
                    materials.Add((path,streams),value);
                }
                return value;
            }
            try{
                for(int i=0;i<nodes.Length;i++){
                    var data=config.nodes[i];
                    // JsonUtility always allocates nested classes; only nodes with real rect data are RectTransforms.
                    bool hasRect=data.rect!=null&&data.rect.anchorMin!=null&&data.rect.anchorMin.Length==2;
                    var node=new GameObject(data.name,hasRect?new[]{typeof(RectTransform)}:Type.EmptyTypes).transform;
                    nodes[i]=node;
                    if(data.parent>=0)node.SetParent(nodes[data.parent],false);
                    node.gameObject.SetActive(false);
                    if(node is RectTransform rect){
                        rect.anchorMin=V2(data.rect.anchorMin);rect.anchorMax=V2(data.rect.anchorMax);
                        rect.sizeDelta=V2(data.rect.sizeDelta);rect.pivot=V2(data.rect.pivot);
                        rect.anchoredPosition3D=new Vector3(data.rect.anchoredPosition[0],data.rect.anchoredPosition[1],data.position[2]);
                    }else node.localPosition=V3(data.position);
                    node.localScale=V3(data.scale);
                    node.localRotation=new Quaternion(data.rotation[0],data.rotation[1],data.rotation[2],data.rotation[3]);
                    Renderer renderer=null;
                    if(!string.IsNullOrEmpty(data.particle)){
                        var ps=particles[i]=node.gameObject.AddComponent<ParticleSystem>();
                        EditorJsonUtility.FromJsonOverwrite(File.ReadAllText(Path.Combine(input,data.particle)),ps);
                        RestoreSpecialFloats(ps,data.particleSpecialFloats);
                        var psr=ps.GetComponent<ParticleSystemRenderer>();
                        EditorJsonUtility.FromJsonOverwrite(File.ReadAllText(Path.Combine(input,data.renderer)),psr);
                        psr.renderMode=(ParticleSystemRenderMode)data.renderMode;
                        if(data.meshes.Length>0)psr.SetMeshes(data.meshes.Select(Mesh).ToArray());
                        if(data.streams.Length>0)psr.SetActiveVertexStreams(data.streams.Select(v=>(ParticleSystemVertexStream)v).ToList());
                        if(data.trailStreams.Length>0)psr.SetActiveTrailVertexStreams(data.trailStreams.Select(v=>(ParticleSystemVertexStream)v).ToList());
                        renderer=psr;
                    }else if(!string.IsNullOrEmpty(data.renderer)){
                        if(data.boundsCenter?.Length==3){
                            var skin=skinned[i]=node.gameObject.AddComponent<SkinnedMeshRenderer>();
                            skin.sharedMesh=Mesh(data.mesh);
                            renderer=skin;
                        }else{
                            node.gameObject.AddComponent<MeshFilter>().sharedMesh=Mesh(data.mesh);
                            renderer=node.gameObject.AddComponent<MeshRenderer>();
                        }
                        EditorJsonUtility.FromJsonOverwrite(File.ReadAllText(Path.Combine(input,data.renderer)),renderer);
                    }
                    if(renderer!=null){
                        bool streams=data.streams?.Contains((int)ParticleSystemVertexStream.Custom1XYZW)==true
                            ||data.streams?.Contains((int)ParticleSystemVertexStream.Custom2XYZW)==true;
                        renderer.sharedMaterials=data.materials.Select(m=>Material(m,streams)).ToArray();
                        renderer.enabled=data.renderEnabled;
                    }
                }
                for(int i=0;i<particles.Length;i++)if(particles[i]!=null){
                    var sub=particles[i].subEmitters;
                    if(sub.subEmittersCount!=0)throw new InvalidDataException("Export the R3 sub-emitter bindings again: "+config.nodes[i].particle);
                    foreach(var binding in config.nodes[i].subEmitters)
                        sub.AddSubEmitter(particles[binding.node],(ParticleSystemSubEmitterType)binding.type,
                            (ParticleSystemSubEmitterProperties)binding.properties,binding.probability);
                }
                for(int i=0;i<skinned.Length;i++)if(skinned[i]!=null){
                    var data=config.nodes[i];
                    var renderer=skinned[i];
                    renderer.bones=(data.boneNodes??Array.Empty<int>()).Select(index=>index>=0?nodes[index]:null).ToArray();
                    renderer.rootBone=data.rootBone>=0?nodes[data.rootBone]:null;
                    renderer.localBounds=new Bounds(V3(data.boundsCenter),V3(data.boundsSize));
                    for(int j=0;j<data.blendShapeWeights.Length;j++)renderer.SetBlendShapeWeight(j,data.blendShapeWeights[j]);
                }
                var controllers=config.controllers??Array.Empty<Controller>();
                foreach(var controller in controllers)InstallController(nodes[controller.node],controller,input,output);
                for(int i=nodes.Length-1;i>=0;i--)nodes[i].gameObject.SetActive(config.nodes[i].active);
                var attachment=ScriptableObject.CreateInstance<SkinEntranceAsset>();
                if(nodes.Length>0){
                    ValidateDrawOrder(config.order,nodes[0],target.skin);
                    attachment.order=config.order;
                    attachment.effectRoot=PrefabUtility.SaveAsPrefabAsset(nodes[0].gameObject,output+"EffectRoot.prefab")
                        ??throw new InvalidDataException("Could not save EffectRoot "+target.skin);
                }
                attachment.skeletonScale=config.skeletonScale;
                attachment.referencePixelsPerUnit=config.referencePixelsPerUnit;
                attachment.emissionCompression=config.emissionCompression;
                attachment.skeletonOrigin=config.skeletonOrigin;
                if(!string.IsNullOrEmpty(config.maskTexture)){
                    attachment.mask=AssetDatabase.LoadAssetAtPath<Texture2D>(output+config.maskTexture+".png")
                        ??throw new InvalidDataException("Mask import failed: "+config.maskTexture);
                    attachment.maskCenter=config.maskCenter;attachment.maskSize=config.maskSize;
                }
                attachment.cameraNear=config.cameraNear;attachment.cameraFar=config.cameraFar;attachment.cameraZ=config.cameraZ;
                attachment.audio=config.audio.Select(audio=>new SkinEntranceAudio{path=audio.path,eventName=audio.eventName,
                    clip=AssetDatabase.LoadAssetAtPath<AudioClip>(output+"Audio/"+audio.path)
                         ??throw new InvalidDataException("Audio import failed: "+audio.path)}).ToArray();
                NativeEffectR11Import.SaveAsset(attachment,output+"Entrance.asset");
                Debug.Log("SKIN ENTRANCE "+target.skin+" nodes="+nodes.Length+" particles="+particles.Count(p=>p!=null)+
                    " states="+controllers.Sum(c=>c.states.Length));
            }finally{if(nodes.Length>0&&nodes[0]!=null)Object.DestroyImmediate(nodes[0].gameObject);}
        }
        static void ValidateDrawOrder(SkinEntranceOrder order,Transform root,int skin){
            var renderers=root.GetComponentsInChildren<Renderer>(true);
            if(order?.layers?.Length is not >0||order.segments?.Length is not >0)
                throw new InvalidDataException("Export the R3 draw order again: "+skin);
            var assigned=new HashSet<(int renderer,int slot)>();
            foreach(var group in order.segments){
                if(group.afterPart<0||group.afterPart>order.layers.Length||
                   group.afterLayer!=(group.afterPart==0?0:order.layers[group.afterPart-1].layer))
                    throw new InvalidDataException("Invalid draw segment: "+skin);
                foreach(var member in group.renderers){
                    var materials=renderers[member.index].sharedMaterials;
                    var slots=member.slots?.Length>0?member.slots:Enumerable.Range(0,materials.Length).ToArray();
                    foreach(int slot in slots)
                        if(materials[slot]!=null&&!assigned.Add((member.index,slot)))
                            throw new InvalidDataException("Material in two draw segments: "+skin);
                }
            }
            if(assigned.Count!=renderers.Sum(r=>r.sharedMaterials.Count(m=>m!=null)))
                throw new InvalidDataException("Incomplete draw segments: "+skin);
        }
        static Type BindingType(int typeId)=>typeId switch {
            1=>typeof(GameObject),
            4=>typeof(Transform),
            23=>typeof(MeshRenderer),
            137=>typeof(SkinnedMeshRenderer),
            198=>typeof(ParticleSystem),
            199=>typeof(ParticleSystemRenderer),
            224=>typeof(RectTransform),
            _=>throw new InvalidDataException("Unknown clip type "+typeId)
        };
        static void InstallController(Transform node,Controller config,string input,string output){
            string prefix=config.node==0?"":config.node+"-";
            string path=output+prefix+"EffectRoot.controller";
            var controller=AssetDatabase.LoadAssetAtPath<AnimatorController>(path)??AnimatorController.CreateAnimatorControllerAtPath(path);
            var machine=controller.layers[0].stateMachine;
            foreach(var source in config.states){
                var data=Read<AnimationData>(input,source.animation);
                var clip=new AnimationClip{name=source.name,frameRate=data.frameRate};
                var bindings=data.curves.Select(c=>EditorCurveBinding.FloatCurve(c.path,BindingType(c.typeId),c.property)).ToArray();
                var curves=data.curves.Select(c=>new AnimationCurve(c.keys.Select(k=>new Keyframe(
                    k.time,k.value,k.stepIn?float.PositiveInfinity:k.inSlope,k.stepOut?float.PositiveInfinity:k.outSlope)).ToArray())).ToArray();
                AnimationUtility.SetEditorCurves(clip,bindings,curves);
                if(curves.Length==0&&source.duration>0){
                    // The original empty click clip still has a duration.
                    // Its marker has no target in the prefab.
                    clip.SetCurve("__Duration",typeof(Transform),"m_LocalPosition.x",AnimationCurve.Constant(0,source.duration,0));
                }
                var settings=AnimationUtility.GetAnimationClipSettings(clip);
                settings.loopTime=data.loop;
                AnimationUtility.SetAnimationClipSettings(clip,settings);
                if(Mathf.Abs(clip.length-source.duration)>.001f)throw new InvalidDataException("Clip duration differs: "+source.animation);
                clip=NativeEffectR11Import.SaveAsset(clip,output+prefix+source.name+".anim");
                var state=machine.states.Select(row=>row.state).FirstOrDefault(s=>s.name==source.name)??machine.AddState(source.name);
                state.motion=clip;state.writeDefaultValues=source.writeDefaults;state.speed=source.speed;
                if(source.name==config.defaultState)machine.defaultState=state;
                EditorUtility.SetDirty(state);
                Debug.Log("SKIN ENTRANCE CLIP "+output+source.name+" "+clip.length+" seconds "+
                    bindings.Length+" bound lanes, "+data.unbound.Length+" source lanes have no prefab target");
            }
            EditorUtility.SetDirty(controller);
            var animator=node.gameObject.AddComponent<Animator>();
            animator.runtimeAnimatorController=controller;
            animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
        }
        public static void BuildWindows()=>Build("windows",BuildTarget.StandaloneWindows64);
        public static void BuildAndroid()=>Build("android",BuildTarget.Android);
        public static void BuildCelebrationWindows()=>Build("windows",BuildTarget.StandaloneWindows64,true);
        public static void BuildCelebrationAndroid()=>Build("android",BuildTarget.Android,true);
        static void Build(string platform,BuildTarget target,bool celebrate=false){
            string output=Path.Combine(celebrate?Candidate:Work,platform);
            var plan=celebrate?Read<AttachmentPlan>(Candidate,"attachment-plan.json").packs:
                Targets().Where(row=>!row.builtin).GroupBy(row=>row.key).Select(role=>new Attachment{
                    key=role.Key,version=1,skins=role.Select(row=>row.skin).ToArray()}).ToArray();
            if(celebrate){
                var audio=Read<CelebrationAudioManifest>(Candidate,"audio-import.json").audio;
                foreach(var row in audio){
                    string path=Imported(new Target{key=row.key,skin=row.skin,builtin=row.builtin})+"Entrance.asset";
                    var asset=AssetDatabase.LoadAssetAtPath<SkinEntranceAsset>(path);
                    if(asset?.audio?.Any(clip=>clip.eventName==row.eventName&&clip.path==row.path&&clip.clip!=null)!=true)
                        throw new InvalidDataException("Run SkinEntranceBuild.ImportCelebration first: "+path);
                }
            }
            Directory.CreateDirectory(output);
            var bundles=plan.Select(role=>{
                var assets=role.skins.Select(skin=>Imported(new Target{key=role.key,skin=skin})+"Entrance.asset").ToArray();
                foreach(string path in assets)if(AssetDatabase.LoadAssetAtPath<SkinEntranceAsset>(path)==null)
                    throw new FileNotFoundException("Run SkinEntranceBuild.Import first.",path);
                return new AssetBundleBuild{
                    assetBundleName=role.key+"-entrance-v"+role.version+"-"+platform+".bundle",
                    assetNames=assets,
                    addressableNames=role.skins.Select(CharacterPackService.EntranceAddress).ToArray()
                };
            }).ToArray();
            var manifest=BuildPipeline.BuildAssetBundles(output,bundles,BuildAssetBundleOptions.StrictMode|BuildAssetBundleOptions.ChunkBasedCompression,target);
            if(manifest==null)throw new InvalidOperationException("Skin entrance bundle build failed for "+platform);
            foreach(var entry in bundles)if(manifest.GetAllDependencies(entry.assetBundleName).Length!=0)
                throw new InvalidDataException("Entrance attachments must be independently downloadable: "+entry.assetBundleName);
            Debug.Log("SKIN ENTRANCE BUILD PASS "+platform+" "+bundles.Length+" -> "+output);
        }
    }
}
