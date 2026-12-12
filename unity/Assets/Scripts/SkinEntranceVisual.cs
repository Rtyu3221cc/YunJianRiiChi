using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace YunJian.Riichi {
    sealed class SkinEntranceLoad : IDisposable {
        static readonly Dictionary<string,SkinEntranceLoad> open=new Dictionary<string,SkinEntranceLoad>();
        readonly string owner;
        AssetBundleCreateRequest opening;
        AssetBundleRequest reading;
        AssetBundle bundle;
        public SkinEntranceAsset Asset {get;private set;}
        public bool Done {get;private set;}
        public SkinEntranceLoad(ResourceRequest resource){
            resource.completed+=_=>{
                if(!Done)Asset=resource.asset as SkinEntranceAsset;
                Done=true;
            };
        }
        public static SkinEntranceLoad FromPreview(SkinEntranceAsset asset)=>new SkinEntranceLoad(asset);
        SkinEntranceLoad(SkinEntranceAsset asset){Asset=asset;Done=true;}
        public SkinEntranceLoad(CharacterPackRecord pack,int skin){
            owner=pack.key;
            open.Add(owner,this);
            opening=AssetBundle.LoadFromFileAsync(CharacterPackService.EntrancePath(pack));
            opening.completed+=_=>{
                bundle=opening.assetBundle;
                opening=null;
                if(Done){CloseBundle();return;}
                if(bundle==null){Done=true;CloseBundle();CharacterPackService.Instance?.EntranceLoadFailed(pack);return;}
                reading=bundle.LoadAssetAsync<SkinEntranceAsset>(CharacterPackService.EntranceAddress(skin));
                reading.completed+=__=>{
                    if(!Done){
                        Asset=reading.asset as SkinEntranceAsset;
                        if(Asset==null)CharacterPackService.Instance?.EntranceLoadFailed(pack);
                    }
                    reading=null;
                    if(Done||Asset==null)CloseBundle();
                    Done=true;
                };
            };
        }
        public static bool IsOpen(string owner)=>open.ContainsKey(owner);
        internal static bool TryPrepare(string key,int skin,out SkinEntranceLoad load){
            load=null;
            var pack=CharacterPackService.Find(key);
#if UNITY_EDITOR
            if(CharacterRoster.PreviewOnly&&!CharacterPackService.RespectPreviewAvailability&&pack?.builtin==false){
                load=FromPreview(UnityEditor.AssetDatabase.LoadAssetAtPath<SkinEntranceAsset>(
                    "Assets/CharacterPacks/Source/"+key+"/Entrance/"+skin+"/Entrance.asset"));
                return true;
            }
#endif
            if(pack?.builtin==true){
                load=new SkinEntranceLoad(Resources.LoadAsync<SkinEntranceAsset>(SkinEntranceAsset.ResourcePath(skin)));
                return true;
            }
            var service=CharacterPackService.Instance;
            if(service==null||CharacterPackService.EntranceRecord(pack)?.skins.Contains(skin)!=true)return true;
            if(service.EntrancePending(key)||IsOpen(key))return false;
            if(service.EntranceVerified(key)){
                if(File.Exists(CharacterPackService.EntrancePath(pack)))load=new SkinEntranceLoad(pack,skin);
                else service.EntranceLoadFailed(pack);
            }
            return true;
        }
        public static IEnumerator ReleaseForValidation(string owner){
            if(!open.TryGetValue(owner,out var load))yield break;
            load.Dispose();
            while(open.ContainsKey(owner))yield return null;
        }
        void CloseBundle(){
            if(owner!=null&&open.TryGetValue(owner,out var load)&&load==this)open.Remove(owner);
            if(bundle!=null)bundle.Unload(true);
            bundle=null;
        }
        public void Dispose(){Done=true;Asset=null;if(opening==null&&reading==null)CloseBundle();}
    }

#if UNITY_EDITOR
    public
#else
    internal
#endif
    sealed class SkinEntranceVisual : IDisposable {
        readonly GameObject root;
        readonly Camera camera;
        sealed class Motion {
            readonly Animator animator;
            readonly Dictionary<string,AnimationClip> clips;
            readonly bool root;
            string state;
            float started,speed=1;
#if UNITY_EDITOR
            public string ReviewState=>root&&animator.GetCurrentAnimatorStateInfo(0).shortNameHash==Animator.StringToHash(state??"")?state:null;
#endif
            public Motion(Animator animator,bool root){
                this.animator=animator;
                this.root=root;
                clips=animator.runtimeAnimatorController.animationClips.ToDictionary(clip=>clip.name);
                animator.speed=0;
                animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
            }
            public void Sample(float age,string requested,bool stateChanged){
                if(!animator.gameObject.activeInHierarchy){state=null;return;}
                if(!animator.isInitialized)animator.Update(0);
                if(requested=="click2"&&!clips.ContainsKey(requested))requested="click";
                if(requested=="click"&&!clips.ContainsKey(requested))requested="idle";
                bool hasState=clips.ContainsKey(requested)&&animator.HasState(0,Animator.StringToHash(requested));
                if(state==null||stateChanged&&hasState){
                    animator.Update(0);
                    var current=animator.GetCurrentAnimatorClipInfo(0);
                    state=hasState?requested:current.FirstOrDefault().clip?.name;
                    if(state==null)return;
                    animator.Play(state,0,0);
                    animator.Update(0);
                    speed=animator.GetCurrentAnimatorStateInfo(0).speed;
                    started=age;
                }
                if(!clips.TryGetValue(state,out var clip)||clip.length<=0)return;
                // The root controller's shorter clip holds until Spine
                // switches state. Nested controllers start on activation.
                if(root&&stateChanged&&requested!=state)return;
                float elapsed=(age-started)*speed;
                float sample=clip.isLooping?Mathf.Repeat(elapsed,clip.length):Mathf.Clamp(elapsed,0,clip.length);
                animator.Play(state,0,sample/clip.length);
                animator.Update(0);
            }
            public void Restart(){state=null;}
        }
        sealed class DrawMember {
            static readonly int SlotVisible=Shader.PropertyToID("_EntranceSlotVisible");
            public readonly Renderer Renderer;
            readonly (int index,MaterialPropertyBlock saved)[] exclusions;
            readonly MaterialPropertyBlock hidden;
            public DrawMember(Renderer renderer,int[] slots){
                Renderer=renderer;
                if(slots?.Length>0){
                    var materials=renderer.sharedMaterials;
                    exclusions=Enumerable.Range(0,materials.Length).Where(i=>materials[i]!=null&&!slots.Contains(i))
                        .Select(i=>(i,new MaterialPropertyBlock())).ToArray();
                    hidden=new MaterialPropertyBlock();
                }else exclusions=Array.Empty<(int,MaterialPropertyBlock)>();
            }
            public void Begin(){
                Renderer.forceRenderingOff=false;
                foreach(var slot in exclusions){
                    Renderer.GetPropertyBlock(slot.saved,slot.index);
                    Renderer.GetPropertyBlock(hidden,slot.index);
                    hidden.SetFloat(SlotVisible,0);
                    Renderer.SetPropertyBlock(hidden,slot.index);
                }
            }
            public void End(){
                foreach(var slot in exclusions)Renderer.SetPropertyBlock(slot.saved.isEmpty?null:slot.saved,slot.index);
                Renderer.forceRenderingOff=true;
            }
        }
        readonly Motion[] motions;
        readonly Renderer[] renderers;
        readonly DrawMember[] flat;
        readonly Dictionary<int,DrawMember[]> segments;
        readonly ParticleSystem[] particles;
        readonly Transform[] animationBranches;
        readonly HashSet<ParticleSystem> active=new HashSet<ParticleSystem>();
        readonly Material composite;
        readonly SkinEntranceAsset source;
        readonly float cameraZ;
        readonly Dictionary<int,RenderTexture> images=new Dictionary<int,RenderTexture>();
        int imageWidth,imageHeight;
#if UNITY_EDITOR
        public RenderTexture ReviewImage {get;private set;}
        public Camera ReviewCamera=>camera;
        public int ReviewParticleCount=>particles.Sum(p=>p.particleCount);
        public string ReviewRootState=>motions.Select(m=>m.ReviewState).FirstOrDefault(name=>name!=null);
        public string ReviewRequestedState=>lastState;
#endif
        float lastAge=-1;
        string lastState;
        public SkinEntranceVisual(SkinEntranceAsset asset){
            source=asset;
            root=new GameObject("Lobby skin entrance");
            root.SetActive(false);
            var effect=Object.Instantiate(asset.effectRoot,root.transform,false);
            effect.AddComponent<SortingGroup>();
            motions=effect.GetComponentsInChildren<Animator>(true).Where(a=>a.runtimeAnimatorController!=null)
                .Select(a=>new Motion(a,a.gameObject==effect)).ToArray();
            string[] names={"greeting","idle","click","click2","celebrate"};
            animationBranches=effect.transform.Cast<Transform>().SelectMany(group=>group.Cast<Transform>())
                .Where(branch=>names.Contains(branch.name)).ToArray();
            foreach(var branch in animationBranches)branch.gameObject.SetActive(false);
            foreach(var child in effect.GetComponentsInChildren<Transform>(true))child.gameObject.layer=21;
            renderers=effect.GetComponentsInChildren<Renderer>(true);
            foreach(var renderer in renderers)renderer.forceRenderingOff=true;
            flat=renderers.Select(r=>new DrawMember(r,null)).ToArray();
            segments=asset.order?.segments?.ToDictionary(group=>group.afterPart,
                group=>group.renderers.Select(member=>new DrawMember(renderers[member.index],member.slots)).ToArray())
                ??new Dictionary<int,DrawMember[]>();
            if(asset.mask!=null){
                var center=asset.maskCenter;
                var size=asset.maskSize;
                foreach(var material in renderers.SelectMany(r=>r.sharedMaterials).Where(m=>m!=null).Distinct()){
                    material.SetTexture("_EntranceMaskTex",asset.mask);
                    material.SetVector("_EntranceMaskRect",new Vector4(center.x,center.y,size.x,size.y));
                }
            }
            var all=effect.GetComponentsInChildren<ParticleSystem>(true);
            var subEmitters=new HashSet<ParticleSystem>();
            foreach(var particle in all){
                var main=particle.main;
                main.playOnAwake=false;
                var subs=particle.subEmitters;
                for(int i=0;i<subs.subEmittersCount;i++)subEmitters.Add(subs.GetSubEmitterSystem(i));
            }
            particles=all.Where(p=>!subEmitters.Contains(p)).ToArray();
            var eye=new GameObject("Lobby skin entrance camera");
            eye.transform.SetParent(root.transform,false);
            camera=eye.AddComponent<Camera>();
            camera.enabled=false;
            camera.orthographic=true;
            camera.clearFlags=CameraClearFlags.SolidColor;
            camera.backgroundColor=Color.clear;
            camera.cullingMask=1<<21;
            camera.useOcclusionCulling=false;
            camera.allowMSAA=false;
            camera.allowHDR=false;
            camera.nearClipPlane=asset.cameraNear;
            // These near/far values were authored for cameraMini. Older
            // exports put that camera at -5000 with a serialized far of 1000.
            // The lobby capture needs the full depth of the effect hierarchy.
            var depths=effect.GetComponentsInChildren<Transform>(true).Select(t=>t.position.z).ToArray();
            cameraZ=Mathf.Min(asset.cameraZ,depths.Min()-100);
            camera.farClipPlane=Mathf.Max(asset.cameraFar,depths.Max()-cameraZ+1000);
            composite=new Material(Resources.Load<Shader>("Majsoul/SkinEntranceComposite"));
            composite.SetFloat("_EmissionCompression",asset.emissionCompression);
            root.SetActive(true);
        }
        internal SkinEntranceAsset Source=>source;
#if UNITY_EDITOR
        // Diagnostic for comparing the R5b extent with the character-only fit.
        internal Rect IncludePreviewEffects(Rect spine){
            // Estimate the authored effect footprint in the Spine coordinate
            // system. Reserve space for nearby props and emitters without sizing
            // the portrait to a scene-wide flash or a distant particle.
            float unit=source.RawToCanvas;
            if(unit<=0)return spine;
            var limit=Rect.MinMaxRect(spine.xMin-spine.width*.14f,spine.yMin-spine.height*.06f,
                spine.xMax+spine.width*.14f,spine.yMax+spine.height*.06f);
            Rect visible=spine;
            foreach(var renderer in renderers){
                var b=renderer.bounds;
                Vector2 min=((Vector2)b.min-source.skeletonOrigin)/unit;
                Vector2 max=((Vector2)b.max-source.skeletonOrigin)/unit;
                var footprint=Rect.MinMaxRect(min.x,min.y,max.x,max.y);
                if(renderer is ParticleSystemRenderer&&(footprint.width<=0||footprint.height<=0)){
                    var emitter=((Vector2)renderer.transform.position-source.skeletonOrigin)/unit;
                    float radius=spine.height*.015f;
                    footprint=new Rect(emitter-Vector2.one*radius,Vector2.one*(2*radius));
                }
                if(footprint.width<=0||footprint.height<=0||footprint.width>limit.width||
                   footprint.height>limit.height||!footprint.Overlaps(limit))continue;
                var near=Rect.MinMaxRect(Mathf.Max(footprint.xMin,limit.xMin),Mathf.Max(footprint.yMin,limit.yMin),
                    Mathf.Min(footprint.xMax,limit.xMax),Mathf.Min(footprint.yMax,limit.yMax));
                visible=CharacterIllustration.UnionVisible(visible,near);
            }
            return visible;
        }
#endif
        internal SkinEntranceOrder.Layer[] LayerOrder(string[] parts){
            var layers=source.order?.layers;
            if(layers?.Length!=parts.Length||!layers.All(layer=>parts.Contains(layer.part)))return null;
            return segments.Keys.Any(afterPart=>afterPart<layers.Length)?layers:null;
        }
        void Sample(float age,string state){
            // Native Start leaves celebrate's branches and animator running during the idle loop.
            if(state=="celebrate_idle")state="celebrate";
            if(lastAge==age&&lastState==state)return;
            float delta=lastAge<0?0:Mathf.Clamp(age-lastAge,0,.1f);
            lastAge=age;
            bool stateChanged=lastState!=state;
            if(stateChanged){
                foreach(var branch in animationBranches)branch.gameObject.SetActive(branch.name==state);
            }
            foreach(var motion in motions)motion.Sample(age,state,stateChanged);
            foreach(var particle in particles){
                if(!particle.gameObject.activeInHierarchy){active.Remove(particle);continue;}
                bool first=active.Add(particle);
                particle.Simulate(first?0:delta,false,first,false);
            }
            lastState=state;
        }
        internal static Rect CanvasArea(Rect portrait,bool flip){
            var matrix=GUI.matrix;
            if(flip)GUIUtility.ScaleAroundPivot(new Vector2(-1,1),portrait.center);
            var inverse=GUI.matrix.inverse;
            GUI.matrix=matrix;
            var top=inverse.MultiplyPoint3x4(Vector3.zero);
            var bottom=inverse.MultiplyPoint3x4(new Vector3(Screen.width,Screen.height));
            // The existing UI PMA shader tapers target edges. Keep that taper
            // beyond the screen's edges, and keep the centre aligned with Spine.
            var area=Rect.MinMaxRect(Mathf.Min(top.x,bottom.x),top.y,Mathf.Max(top.x,bottom.x),bottom.y);
            return Rect.MinMaxRect(area.xMin-area.width/32,area.yMin-area.height/32,area.xMax+area.width/32,area.yMax+area.height/32);
        }
        internal static Rect ProjectionArea(Rect rect,Rect portrait,bool mirror){
            if(mirror)rect.x=2*portrait.center.x-rect.xMax;
            return rect;
        }
        internal void Restart(){
            lastAge=-1;lastState=null;active.Clear();
            foreach(var motion in motions)motion.Restart();
        }
        internal void Draw(Rect portrait,Rect bounds,bool flip,float age,bool greeting,Action<int> drawSpine=null)
            =>Draw(portrait,bounds,flip,age,greeting?"greeting":"idle",drawSpine);
        internal void Draw(Rect portrait,Rect bounds,bool flip,float age,string state,Action<int> drawSpine=null,Rect? viewport=null){
            if(bounds.width<=0||portrait.width<=0||portrait.height<=0)return;
            var matrix=GUI.matrix;
            var area=viewport??CanvasArea(portrait,flip);
            var projection=ProjectionArea(area,portrait,viewport.HasValue&&flip);
            float raster=Mathf.Min(1,1600f/Screen.width);
            int w=Mathf.Max(1,Mathf.RoundToInt(Screen.width*raster)),h=Mathf.Max(1,Mathf.RoundToInt(Screen.height*raster));
            if(imageWidth!=w||imageHeight!=h){
                ReleaseImages();
                imageWidth=w;imageHeight=h;
            }
            // Keep the authored canvas units in the scene. Local and Shape
            // particles do not inherit ancestor scale the way Hierarchy does.
            float unit=Mathf.Max(bounds.width/portrait.width,bounds.height/portrait.height);
            var origin=bounds.center*source.RawToCanvas+source.skeletonOrigin;
            unit*=source.RawToCanvas;
            camera.transform.position=new Vector3(origin.x+(projection.center.x-portrait.center.x)*unit,
                origin.y-(projection.center.y-portrait.center.y)*unit,cameraZ);
            camera.aspect=area.width/area.height;
            camera.orthographicSize=area.height*unit*.5f;
            Sample(age,state);
            var previous=RenderTexture.active;
            GUI.matrix=matrix;
#if UNITY_EDITOR
            ReviewImage=null;
#endif
            try{
                if(drawSpine==null){
                    DrawSegment(-1,flat,area,portrait,flip,viewport.HasValue);
                }else{
                    int layers=source.order.layers.Length;
                    for(int part=0;part<=layers;part++){
                        if(segments.TryGetValue(part,out var members))DrawSegment(part,members,area,portrait,flip,viewport.HasValue);
                        if(part<layers)drawSpine(part);
                    }
                }
            }finally{
                RenderTexture.active=previous;
                GUI.matrix=matrix;
            }
        }
        void DrawSegment(int part,DrawMember[] members,Rect area,Rect portrait,bool flip,bool clipped){
            if(!members.Any(member=>member.Renderer.enabled&&member.Renderer.gameObject.activeInHierarchy))return;
            if(!images.TryGetValue(part,out var image)){
                var format=SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGBHalf)
                    ?RenderTextureFormat.ARGBHalf:RenderTextureFormat.ARGB32;
                image=new RenderTexture(imageWidth,imageHeight,24,format,RenderTextureReadWrite.Linear){
                    name="Lobby skin entrance PMA "+part
                };
                image.Create();
                images.Add(part,image);
            }
            var previous=RenderTexture.active;
            var matrix=GUI.matrix;
            camera.targetTexture=image;
            try{
                foreach(var member in members)member.Begin();
                camera.Render();
            }finally{
                foreach(var member in members)member.End();
                RenderTexture.active=previous;
                GUI.matrix=matrix;
            }
#if UNITY_EDITOR
            ReviewImage=image;
#endif
            if(flip&&!clipped)GUIUtility.ScaleAroundPivot(new Vector2(-1,1),portrait.center);
            composite.SetColor("_Tint",GUI.color);
            Graphics.DrawTexture(area,image,clipped&&flip?new Rect(1,0,-1,1):new Rect(0,0,1,1),0,0,0,0,Color.white,composite);
            GUI.matrix=matrix;
        }
        void ReleaseImages(){
            if(camera!=null)camera.targetTexture=null;
            foreach(var image in images.Values){image.Release();Object.Destroy(image);}
            images.Clear();
#if UNITY_EDITOR
            ReviewImage=null;
#endif
        }
        public void Dispose(){
            ReleaseImages();
            if(root!=null){root.SetActive(false);Object.Destroy(root);}
            if(composite!=null)Object.Destroy(composite);
        }
    }
}
