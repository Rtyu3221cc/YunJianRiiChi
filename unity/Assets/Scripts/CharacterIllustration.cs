using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Spine;
using UnityEngine;
using UnityEngine.Rendering;
using AnimationState=Spine.AnimationState;
using Event=UnityEngine.Event;

namespace YunJian.Riichi {
    // Original binary skeletons: weighted meshes, deforms, clipping, constraints,
    // draw order, tint and blend modes are evaluated by the matching 4.2 runtime.
    public sealed class CharacterIllustration:IDisposable {
        sealed class Pages:Spine.TextureLoader {
            readonly string folder;public Pages(string f){folder=f;}
            public void Load(AtlasPage page,string path){var t=CharacterRoster.Texture(folder+"/"+Path.GetFileNameWithoutExtension(path));if(t==null)throw new FileNotFoundException(path);page.rendererObject=t;if(page.width==0)page.width=t.width;if(page.height==0)page.height=t.height;}
            public void Unload(object texture){}
        }
        sealed class Part:IDisposable {
            readonly Skeleton skeleton;readonly AnimationState state;readonly Mesh mesh=new Mesh();readonly SkeletonClipping clipper=new SkeletonClipping();
            readonly List<Vector3> vertices=new List<Vector3>();readonly List<Vector2> uv=new List<Vector2>();readonly List<Color> colors=new List<Color>();readonly List<Vector3> dark=new List<Vector3>();
            readonly Dictionary<string,Material> materials=new Dictionary<string,Material>();readonly List<Material> drawMaterials=new List<Material>();readonly List<List<int>> triangles=new List<List<int>>();
            readonly float[] world=new float[65536];static readonly int[] Quad={0,1,2,2,3,0};
            readonly CommandBuffer commands=new CommandBuffer{name="Original character skeleton"};readonly Material unpremultiply;
            RenderTexture pma,result;public Rect Bounds{get;private set;}float time=-1;int frame=-1;public string[] Animations;
            Rect lastProjection;
            readonly string idle;
            SkinEntranceAsset lastMask;
            readonly MaterialPropertyBlock maskProperties=new MaterialPropertyBlock();
            public Part(string folder,CharacterSkin skin,Texture2D still){
                var atlas=new Atlas(new StringReader(CharacterPackService.Asset<TextAsset>(folder+"/atlas").text),"",new Pages(folder));atlas.FlipV();
                var binary=new SkeletonBinary(new AtlasAttachmentLoader(atlas));var bytes=CharacterPackService.Asset<TextAsset>(folder+"/skeleton").bytes;
                var data=binary.ReadSkeletonData(new MemoryStream(bytes));skeleton=new Skeleton(data);state=new AnimationState(new AnimationStateData(data){DefaultMix=.18f});
                Animations=data.Animations.Select(a=>a.Name).ToArray();idle=Animations.FirstOrDefault(a=>a=="idle")??Animations.FirstOrDefault(a=>a.IndexOf("idle",StringComparison.OrdinalIgnoreCase)>=0)??Animations.FirstOrDefault();
                if(idle!=null)state.SetAnimation(0,idle,true);state.Apply(skeleton);skeleton.UpdateWorldTransform(Skeleton.Physics.Update);
                // Match the source still's logical canvas. Fitting the animated
                // mesh bounds independently changes scale and position on LIVE/OFF.
                float aspect=still!=null?(float)still.height/still.width:skin.artWidth>0?(float)skin.artHeight/skin.artWidth:0;
                float logicalHeight=skin.spineWidth*aspect;
                var bounds=Bounds=logicalHeight>0?new Rect(-skin.pivotX,skin.pivotY-logicalHeight,skin.spineWidth,logicalHeight):VisibleBounds();
                unpremultiply=new Material(Shader.Find("YunJian/CharacterStraightAlpha"));mesh.indexFormat=IndexFormat.UInt32;
                Debug.Log("CHARACTER SPINE "+folder+" animations="+string.Join(",",Animations)+" bounds="+bounds);
            }
            Rect VisibleBounds(){
                float minX=float.MaxValue,minY=float.MaxValue,maxX=float.MinValue,maxY=float.MinValue;
                foreach(var slot in skeleton.DrawOrder){
                    if(!slot.Bone.Active||slot.A<.025f)continue;int count=0;
                    if(slot.Attachment is RegionAttachment r&&r.A>.025f){r.ComputeWorldVertices(slot,world,0);count=8;}
                    else if(slot.Attachment is MeshAttachment m&&m.A>.025f){count=m.WorldVerticesLength;m.ComputeWorldVertices(slot,0,count,world,0);}
                    for(int i=0;i<count;i+=2){minX=Mathf.Min(minX,world[i]);maxX=Mathf.Max(maxX,world[i]);minY=Mathf.Min(minY,world[i+1]);maxY=Mathf.Max(maxY,world[i+1]);}
                }
                float w=maxX-minX,h=maxY-minY;return new Rect(minX-w*.035f,minY-h*.035f,w*1.07f,h*1.07f);
            }
            public void Play(string animation){if(Animations.Contains(animation)){state.SetAnimation(0,animation,false);string idle=Animations.FirstOrDefault(a=>a=="idle")??Animations[0];state.AddAnimation(0,idle,true,0);}}
            public float BeginAction(string animation,Action<string,string,float> audio){
                if(!Animations.Contains(animation))return 0;
                ResetTrack();
                var entry=state.SetAnimation(0,animation,false);
                entry.MixDuration=0;
                entry.Event+=(track,e)=>audio?.Invoke(track.Animation.Name,e.Data.AudioPath,e.Time);
                if(idle!=null)state.AddAnimation(0,idle,true,entry.Animation.Duration).MixDuration=0;
                return entry.Animation.Duration;
            }
            public float Duration(string animation)=>animation==null?0:skeleton.Data.FindAnimation(animation)?.Duration??0;
            public float CelebrationCycle()=>!Animations.Contains("celebrate")?0:
                Duration("celebrate")+Duration(Animations.Contains("celebrate_idle")?"celebrate_idle":idle);
            void ResetTrack(){state.ClearTracks();skeleton.SetToSetupPose();skeleton.UpdateWorldTransform(Skeleton.Physics.Reset);frame=-1;time=-1;}
            public void EndGreeting(){ResetTrack();if(idle!=null)state.SetAnimation(0,idle,true).MixDuration=0;}
            public bool BeginCelebration(float now,Action<string,float> audio){
                if(!Animations.Contains("celebrate"))return false;
                ResetTrack();time=now;
                void Attach(TrackEntry entry){
                    entry.MixDuration=0;
                    entry.Event+=(track,e)=>{
                        float duration=track.Animation.Duration;
                        float loop=track.Loop&&duration>0?Mathf.Floor((track.TrackTime-e.Time)/duration+.0001f):0;
                        audio(track.Animation.Name,e.Time+Mathf.Max(0,loop)*duration);
                    };
                }
                var entry=state.SetAnimation(0,"celebrate",false);
                Attach(entry);
                string loopName=Animations.Contains("celebrate_idle")?"celebrate_idle":idle;
                if(loopName!=null)Attach(state.AddAnimation(0,loopName,true,entry.Animation.Duration));
                return true;
            }
            public string AnimationName=>state.GetCurrent(0)?.Animation.Name;
#if UNITY_EDITOR
            public TrackEntry Current=>state.GetCurrent(0);
#endif
            Material Material(AtlasPage page,Spine.BlendMode blend){
                string k=page.name+":"+blend;if(materials.TryGetValue(k,out var m))return m;
                m=new Material(Shader.Find("YunJian/CharacterSpine")){mainTexture=(Texture2D)page.rendererObject};
                m.SetFloat("_SrcBlend",(float)(blend==Spine.BlendMode.Multiply?UnityEngine.Rendering.BlendMode.DstColor:blend==Spine.BlendMode.Screen?UnityEngine.Rendering.BlendMode.OneMinusDstColor:UnityEngine.Rendering.BlendMode.One));
                m.SetFloat("_DstBlend",(float)(blend==Spine.BlendMode.Additive?UnityEngine.Rendering.BlendMode.One:UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));m.SetFloat("_PMA",page.pma?1:0);materials[k]=m;return m;
            }
            void PrepareTargets(int width,int height){
                if(pma!=null&&pma.width==width&&pma.height==height)return;
                ReleaseTargets();
                pma=new RenderTexture(width,height,0,RenderTextureFormat.ARGB32);pma.Create();
                result=new RenderTexture(width,height,0,RenderTextureFormat.ARGB32);result.Create();
            }
            void ReleaseTargets(){
                if(pma==null)return;
                pma.Release();result.Release();DestroyObject(pma);DestroyObject(result);
            }
            public Texture Draw(float now,SkinEntranceAsset mask=null,Rect? projected=null,int probeSize=0){
                var view=projected??Bounds;
                float raster=projected.HasValue?Mathf.Min(1,1600f/Screen.width):0;
                float scale=Mathf.Min(1536/Bounds.height,2048/Bounds.width);
                int width=probeSize>0?probeSize:Mathf.Max(1,Mathf.RoundToInt(projected.HasValue?Screen.width*raster:Bounds.width*scale));
                int height=probeSize>0?probeSize:Mathf.Max(1,Mathf.RoundToInt(projected.HasValue?Screen.height*raster:Bounds.height*scale));
                if(frame==Time.frameCount&&Mathf.Approximately(time,now)&&lastMask==mask&&lastProjection==view&&
                    result!=null&&result.width==width&&result.height==height)return result;
                frame=Time.frameCount;lastMask=mask;lastProjection=view;
                PrepareTargets(width,height);
                float delta=time<0?0:Mathf.Max(0,now-time);time=now;state.Update(delta);state.Apply(skeleton);skeleton.Update(delta);skeleton.UpdateWorldTransform(Skeleton.Physics.Update);
                vertices.Clear();uv.Clear();colors.Clear();dark.Clear();triangles.Clear();drawMaterials.Clear();clipper.ClipEnd();
                foreach(var slot in skeleton.DrawOrder){
                    var a=slot.Attachment;if(a is ClippingAttachment clipping){clipper.ClipStart(slot,clipping);continue;}
                    float[] uvs;int[] tris;int length;AtlasRegion region;Color color;
                    if(a is RegionAttachment ra){ra.ComputeWorldVertices(slot,world,0,2);uvs=ra.UVs;tris=Quad;length=8;region=(AtlasRegion)ra.Region;color=new Color(ra.R*slot.R,ra.G*slot.G,ra.B*slot.B,ra.A*slot.A);}
                    else if(a is MeshAttachment ma){length=ma.WorldVerticesLength;ma.ComputeWorldVertices(slot,0,length,world,0,2);uvs=ma.UVs;tris=ma.Triangles;region=(AtlasRegion)ma.Region;color=new Color(ma.R*slot.R,ma.G*slot.G,ma.B*slot.B,ma.A*slot.A);}
                    else{clipper.ClipEnd(slot);continue;}
                    float[] v=world;
                    if(clipper.IsClipping){clipper.ClipTriangles(world,tris,tris.Length,uvs);v=clipper.ClippedVertices.Items;length=clipper.ClippedVertices.Count;uvs=clipper.ClippedUVs.Items;tris=clipper.ClippedTriangles.ToArray();}
                    if(length>0){
                        var material=Material(region.page,slot.Data.BlendMode);
                        if(drawMaterials.Count==0||drawMaterials[drawMaterials.Count-1]!=material){drawMaterials.Add(material);triangles.Add(new List<int>());}
                        int start=vertices.Count;for(int i=0;i<length;i+=2){vertices.Add(new Vector3(v[i],v[i+1],0));uv.Add(new Vector2(uvs[i],uvs[i+1]));colors.Add(color);dark.Add(slot.HasSecondColor?new Vector3(slot.R2,slot.G2,slot.B2):Vector3.zero);}
                        foreach(int t in tris)triangles[triangles.Count-1].Add(start+t);
                    }
                    clipper.ClipEnd(slot);
                }
                clipper.ClipEnd();mesh.Clear();mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.SetColors(colors);mesh.SetUVs(1,dark);mesh.subMeshCount=triangles.Count;for(int i=0;i<triangles.Count;i++)mesh.SetTriangles(triangles[i],i,false);mesh.RecalculateBounds();
                // Do not change Unity's current GUI view/projection matrices. Render
                // with a material-local projection and restore the active framebuffer.
                var previous=RenderTexture.active;var projection=GL.GetGPUProjectionMatrix(Matrix4x4.Ortho(view.xMin,view.xMax,view.yMin,view.yMax,-1,1),true);
                commands.Clear();commands.SetRenderTarget(pma);commands.ClearRenderTarget(false,true,Color.clear);
                maskProperties.Clear();
                if(mask?.mask!=null){
                    maskProperties.SetFloat("_CharacterMaskEnabled",1);
                    maskProperties.SetTexture("_CharacterMaskTex",mask.mask);
                    Vector2 center=(mask.maskCenter-mask.skeletonOrigin)/mask.RawToCanvas;
                    Vector2 size=mask.maskSize/mask.RawToCanvas;
                    maskProperties.SetVector("_CharacterMaskRect",new Vector4(center.x,center.y,size.x,size.y));
                }
                for(int i=0;i<drawMaterials.Count;i++){drawMaterials[i].SetMatrix("_CharacterProjection",projection);commands.DrawMesh(mesh,Matrix4x4.identity,drawMaterials[i],i,0,maskProperties);}
                Graphics.ExecuteCommandBuffer(commands);Graphics.Blit(pma,result,unpremultiply);RenderTexture.active=previous;return result;
            }
            public void Dispose(){foreach(var m in materials.Values)DestroyObject(m);DestroyObject(mesh);DestroyObject(unpremultiply);commands.Dispose();ReleaseTargets();}
        }
        readonly Dictionary<int,Part[]> dynamics=new Dictionary<int,Part[]>();
        readonly Dictionary<int,int> usedFrames=new Dictionary<int,int>();
        static void DestroyObject(UnityEngine.Object value){if(Application.isPlaying)UnityEngine.Object.Destroy(value);else UnityEngine.Object.DestroyImmediate(value);}
        sealed class Composite:IDisposable {public RenderTexture pma,result;public Material over,straight;public Composite(int w,int h){pma=new RenderTexture(w,h,0,RenderTextureFormat.ARGB32);result=new RenderTexture(w,h,0,RenderTextureFormat.ARGB32);pma.Create();result.Create();over=new Material(Shader.Find("YunJian/CharacterOver"));straight=new Material(Shader.Find("YunJian/CharacterStraightAlpha"));}public void Dispose(){pma.Release();result.Release();DestroyObject(pma);DestroyObject(result);DestroyObject(over);DestroyObject(straight);}}
        readonly Dictionary<int,Composite> composites=new Dictionary<int,Composite>();
        readonly bool forceAnimation;
        public CharacterIllustration(bool forceAnimation=false){this.forceAnimation=forceAnimation;}
        public bool Animate=true;bool lastDynamic=true;readonly Dictionary<int,int> skinVersions=new Dictionary<int,int>();
        readonly Dictionary<int,string[]> spineAssets=new Dictionary<int,string[]>();
        int prunedVersion;
        void DisposeSkin(int id){if(dynamics.TryGetValue(id,out var parts)){foreach(var part in parts)part.Dispose();dynamics.Remove(id);}usedFrames.Remove(id);skinVersions.Remove(id);spineAssets.Remove(id);if(composites.TryGetValue(id,out var c)){c.Dispose();composites.Remove(id);}}
        internal void PruneEvicted(){
            if(prunedVersion==CharacterPackService.VisualGeneration)return;
            prunedVersion=CharacterPackService.VisualGeneration;
            var stale=skinVersions.Where(p=>p.Value!=CharacterPackService.SpineVersion(p.Key,
                CharacterPackService.Owner("Skins/"+p.Key+"/full"))).Select(p=>p.Key).ToArray();
            foreach(int id in stale)DisposeSkin(id);
        }
        public bool AnimationEnabled=>Animate&&(forceAnimation||AppPreferences.DynamicOutfits);
        Part[] Prepare(CharacterSkin skin,out Texture2D still){
            bool enabled=forceAnimation||AppPreferences.DynamicOutfits;if(lastDynamic!=enabled){Dispose();lastDynamic=enabled;}
            string full="Skins/"+skin.id+"/full",owner=CharacterPackService.Owner(full);
            int version=CharacterPackService.SpineVersion(skin.id,owner);
            if(skinVersions.TryGetValue(skin.id,out int previous)&&previous!=version)DisposeSkin(skin.id);
            still=null;
            if(!skin.dynamic||!AnimationEnabled){
                still=CharacterRoster.DisplayTexture(full,true);
                return null;
            }
            usedFrames[skin.id]=Time.frameCount;
            if(!dynamics.TryGetValue(skin.id,out var parts)){
                still=CharacterRoster.DisplayTexture(full,true);
                bool prepared=still!=null;
                var paths=new List<string>();
                foreach(string part in skin.parts){
                    string atlasPath=part+"/atlas",skeletonPath=part+"/skeleton";
                    var atlas=CharacterPackService.DisplayAsset<TextAsset>(atlasPath,true);
                    var skeleton=CharacterPackService.DisplayAsset<TextAsset>(skeletonPath,true);
                    if(atlas==null||skeleton==null){prepared=false;continue;}
                    paths.Add(atlasPath);paths.Add(skeletonPath);
                    foreach(string line in atlas.text.Split('\n')){
                        string page=line.Trim();
                        if(!page.EndsWith(".png",StringComparison.OrdinalIgnoreCase))continue;
                        string path=part+"/"+Path.GetFileNameWithoutExtension(page);
                        paths.Add(path);
                        if(CharacterRoster.DisplayTexture(path,true)==null)prepared=false;
                    }
                }
                if(!prepared)return null;
                while(dynamics.Count>=4){int old=usedFrames.Where(p=>p.Key!=skin.id&&p.Value<Time.frameCount-1&&dynamics.ContainsKey(p.Key)).OrderBy(p=>p.Value).Select(p=>p.Key).DefaultIfEmpty(-1).First();if(old<0)break;DisposeSkin(old);}
                var source=still;
                parts=skin.parts.Select(p=>new Part(p,skin,source)).ToArray();
                dynamics[skin.id]=parts;skinVersions[skin.id]=version;spineAssets[skin.id]=paths.ToArray();
            }
            // Preserve the visible outfit's still for LIVE/OFF switches.
            CharacterPackService.Touch(full);
            foreach(string path in spineAssets[skin.id])CharacterPackService.Touch(path);
            return parts;
        }
        public bool PrepareGreeting(CharacterSkin skin)=>Prepare(skin,out _) is Part[] parts&&parts.Length>0;
        public float BeginGreeting(CharacterSkin skin,Action<string,string,float> audio)=>BeginAction(skin,"greeting",audio);
        internal float BeginAction(CharacterSkin skin,string animation,Action<string,string,float> audio){
            if(!dynamics.TryGetValue(skin.id,out var parts))return 0;
            float duration=0;
            foreach(var part in parts){
                string track=animation=="click2"&&!part.Animations.Contains("click2")?"click":animation;
                duration=Mathf.Max(duration,part.BeginAction(track,audio));
            }
            return duration;
        }
        internal float CelebrationCycle(int skin)=>dynamics.TryGetValue(skin,out var parts)?parts.Max(part=>part.CelebrationCycle()):0;
        internal bool HasAnimation(int skin,string animation)=>dynamics.TryGetValue(skin,out var parts)&&
            parts.Any(part=>part.Animations.Contains(animation));
        public void EndGreeting(int skin){if(dynamics.TryGetValue(skin,out var parts))foreach(var part in parts)part.EndGreeting();}
        internal bool BeginCelebration(CharacterSkin skin,float now,Action<string,float> sound){
            if(!dynamics.TryGetValue(skin.id,out var parts))return false;
            bool started=false;
            foreach(var part in parts)started|=part.BeginCelebration(now,sound);
            return started;
        }
        public Rect SpineBounds(int skin)=>dynamics.TryGetValue(skin,out var parts)&&parts.Length>0?parts[0].Bounds:Rect.zero;
        internal static Rect UnionVisible(Rect a,Rect b){
            if(b.width<=0||b.height<=0)return a;
            if(a.width<=0||a.height<=0)return b;
            return Rect.MinMaxRect(Mathf.Min(a.xMin,b.xMin),Mathf.Min(a.yMin,b.yMin),
                Mathf.Max(a.xMax,b.xMax),Mathf.Max(a.yMax,b.yMax));
        }
        internal Rect MeasurePreviewSpine(int skin,SkinEntranceAsset mask,out Rect allInk){
            allInk=default;
            if(!dynamics.TryGetValue(skin,out var parts)||parts.Length==0)return Rect.zero;
            const int size=96;
            var basis=parts[0].Bounds;
            if(basis.width<=0||basis.height<=0)return Rect.zero;
            var probe=new Rect(basis.center-basis.size*.75f,basis.size*1.5f);
            var buffer=new Texture2D(size,size,TextureFormat.RGBA32,false);
            var saved=RenderTexture.active;
            var occupancy=new bool[size*size];
            try{
                var area=new Rect(0,0,size,size);
                foreach(var part in parts){
                    var bounds=part.Bounds;
                    float unit=Mathf.Max(bounds.width/basis.width,bounds.height/basis.height);
                    var view=new Rect(bounds.center+(probe.min-basis.center)*unit,probe.size*unit);
                    part.EndGreeting();
                    for(int sample=0;sample<2;sample++){
                        var texture=(RenderTexture)part.Draw(sample*.5f,mask,view,size);
                        RenderTexture.active=texture;
                        buffer.ReadPixels(area,0,0,false);
                        var pixels=buffer.GetRawTextureData<Color32>();
                        for(int i=0;i<occupancy.Length;i++)occupancy[i]|=pixels[i].a>=24;
                    }
                    part.EndGreeting();
                }
            }finally{RenderTexture.active=saved;DestroyObject(buffer);}
            var components=new List<(int pixels,Rect rect)>();
            var queue=new Queue<int>();
            for(int i=0;i<occupancy.Length;i++){
                if(!occupancy[i])continue;
                occupancy[i]=false;
                queue.Enqueue(i);
                int count=0,left=size,bottom=size,right=-1,top=-1;
                while(queue.Count>0){
                    int pixel=queue.Dequeue(),x=pixel%size,y=pixel/size;
                    count++;left=Math.Min(left,x);right=Math.Max(right,x);bottom=Math.Min(bottom,y);top=Math.Max(top,y);
                    for(int ny=Math.Max(0,y-1);ny<=Math.Min(size-1,y+1);ny++)
                        for(int nx=Math.Max(0,x-1);nx<=Math.Min(size-1,x+1);nx++){
                            int next=ny*size+nx;
                            if(!occupancy[next])continue;
                            occupancy[next]=false;
                            queue.Enqueue(next);
                        }
                }
                var rect=Rect.MinMaxRect(probe.x+left*probe.width/size,probe.y+bottom*probe.height/size,
                    probe.x+(right+1)*probe.width/size,probe.y+(top+1)*probe.height/size);
                allInk=UnionVisible(allInk,rect);
                components.Add((count,rect));
            }
            if(components.Count==0)return basis;
            // Nearby opaque pieces (including a separate backdrop) can extend
            // the subject. Detached sparks and transparent halos stay out of the fit.
            var main=components.OrderByDescending(component=>component.pixels).First();
            var core=main.rect;
            float gap=core.height*.08f;
            var nearby=Rect.MinMaxRect(core.xMin-gap,core.yMin-gap,core.xMax+gap,core.yMax+gap);
            foreach(var component in components)
                if(component.pixels>=main.pixels*.06f&&component.rect.Overlaps(nearby))core=UnionVisible(core,component.rect);
            return core;
        }
#if UNITY_EDITOR
        public TrackEntry ReviewTrack(int skin)=>dynamics.TryGetValue(skin,out var parts)?parts.LastOrDefault()?.Current:null;
        public TrackEntry[] ReviewTracks(int skin)=>dynamics.TryGetValue(skin,out var parts)?
            parts.Select(part=>part.Current).ToArray():Array.Empty<TrackEntry>();
        public bool ReviewHasAnimation(int skin,string animation)=>HasAnimation(skin,animation);
#endif
        public Texture Art(CharacterSkin skin,float now,SkinEntranceAsset mask=null){
            var parts=Prepare(skin,out var still);
            if(parts==null)return still;
            if(parts.Length==0)return still;if(parts.Length==1)return parts[0].Draw(now,mask);var first=parts[0].Draw(now,mask);if(!composites.TryGetValue(skin.id,out var composite))composites[skin.id]=composite=new Composite(first.width,first.height);var active=RenderTexture.active;RenderTexture.active=composite.pma;GL.Clear(true,true,Color.clear);foreach(var part in parts)Graphics.Blit(part.Draw(now,mask),composite.pma,composite.over);Graphics.Blit(composite.pma,composite.result,composite.straight);RenderTexture.active=active;return composite.result;
        }
#if UNITY_EDITOR
        public
#else
        internal
#endif
        void DrawEntrance(Rect portrait,CharacterSkin skin,float now,bool flip,SkinEntranceVisual effect,
            float effectAge,bool greeting,Texture prepared=null){
            var order=effect.LayerOrder(skin.parts);
            if(!dynamics.TryGetValue(skin.id,out var parts)||parts.Length==0||parts[0].Bounds.width<=0){
                DrawTexture(portrait,prepared??Art(skin,now,effect.Source),flip);
                return;
            }
            var bounds=parts[0].Bounds;
            if(order==null){
                DrawTexture(portrait,prepared??Art(skin,now,effect.Source),flip);
                effect.Draw(portrait,bounds,flip,effectAge,greeting);
                return;
            }
            effect.Draw(portrait,bounds,flip,effectAge,greeting,index=>{
                int part=Array.IndexOf(skin.parts,order[index].part);
                DrawTexture(portrait,parts[part].Draw(now,effect.Source),flip);
            });
        }
        internal bool DrawFinal(Rect portrait,CharacterSkin skin,float age,bool flip,SkinEntranceVisual effect,Rect? viewport=null,string effectState=null){
            var parts=Prepare(skin,out _);
            if(parts==null||parts.Length==0||parts[0].Bounds.width<=0)return false;
            var area=viewport??SkinEntranceVisual.CanvasArea(portrait,flip);
            var projection=SkinEntranceVisual.ProjectionArea(area,portrait,viewport.HasValue&&flip);
            var matrix=GUI.matrix;
            var order=effect?.LayerOrder(skin.parts);
            void Layer(Part part){
                var bounds=part.Bounds;
                float unit=Mathf.Max(bounds.width/portrait.width,bounds.height/portrait.height);
                var center=bounds.center+unit*new Vector2(projection.center.x-portrait.center.x,portrait.center.y-projection.center.y);
                var size=area.size*unit;
                var image=part.Draw(age,effect?.Source,new Rect(center-size/2,size));
                if(viewport.HasValue)GUI.DrawTextureWithTexCoords(area,image,new Rect(flip?1:0,0,flip?-1:1,1));
                else {
                    if(flip)GUIUtility.ScaleAroundPivot(new Vector2(-1,1),portrait.center);
                    GUI.DrawTexture(area,image);
                    GUI.matrix=matrix;
                }
            }
            // The EffectRoot keeps its celebrate state as the Spine layers enter the loop.
            var lead=parts.FirstOrDefault(part=>part.AnimationName=="celebrate")??
                parts.FirstOrDefault(part=>part.AnimationName=="celebrate_idle")??parts[parts.Length-1];
            string state=effectState??lead.AnimationName??"idle";
            if(order==null){
                foreach(var part in parts)Layer(part);
                effect?.Draw(portrait,parts[0].Bounds,flip,age,state,viewport:viewport);
            }else effect.Draw(portrait,parts[0].Bounds,flip,age,state,index=>
                Layer(parts[Array.IndexOf(skin.parts,order[index].part)]),viewport);
            return true;
        }
        // True once Art() would draw the final picture: the still, or the animated
        // parts when dynamic outfits are on.
        public bool Ready(CharacterSkin skin){
            string full="Skins/"+skin.id+"/full";
            if(!skin.dynamic||!AnimationEnabled)return CharacterRoster.DisplayTexture(full,true)!=null;
            return dynamics.TryGetValue(skin.id,out var parts)&&parts.Length>0&&skinVersions.TryGetValue(skin.id,out int version)&&
                version==CharacterPackService.SpineVersion(skin.id,CharacterPackService.Owner(full));
        }
        public void Play(CharacterSkin skin,string name){if(dynamics.TryGetValue(skin.id,out var parts))foreach(var p in parts)p.Play(name);}
        public Texture Draw(Rect rect,CharacterSkin skin,float now,bool flip=false){
            if(Event.current.type!=EventType.Repaint)return null;
            var texture=Art(skin,now);
            DrawTexture(rect,texture,flip);
            return texture;
        }
        public static void DrawTexture(Rect rect,Texture texture,bool flip){
            if(texture==null||Event.current.type!=EventType.Repaint)return;
            var matrix=GUI.matrix;
            if(flip)GUIUtility.ScaleAroundPivot(new Vector2(-1,1),rect.center);
            GUI.DrawTexture(rect,texture,ScaleMode.ScaleToFit,true);
            GUI.matrix=matrix;
        }
        public void Dispose(){foreach(int skin in dynamics.Keys.ToArray())DisposeSkin(skin);usedFrames.Clear();}
    }
}
