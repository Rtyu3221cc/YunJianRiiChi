using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Profiling;

namespace YunJian.Riichi {
    public sealed partial class CharacterPackService {
        const long LargeBudget=128L*1024*1024, ThumbnailBudget=64L*1024*1024;
        const int BundleLimit=32, CardSize=1024, WarmRetryFrames=120, ReleasesPerFrame=6;
        const string CardSuffix="#card";
        enum LoadLane { Small, Card, Large }

        sealed class CachedAsset {
            public string owner;
            public UnityEngine.Object asset;
            public int used;
            public long bytes;
            public bool small;
            public float audioUntil;
        }

        sealed class DisplayLoad {
            public string path,owner;
            public Type type;
            public int serial,visible=int.MinValue,priority,warmUntil;
            public bool card,required,running,pinned;
            public LoadLane lane;
            public int version;
            public AssetBundleRequest request;
        }

        static readonly Dictionary<string,CachedAsset> displayCache=new Dictionary<string,CachedAsset>();
        static readonly Dictionary<string,int> bundleUsed=new Dictionary<string,int>();
        static readonly Dictionary<int,int> spineVersions=new Dictionary<int,int>();
        static readonly Dictionary<string,int> evicted=new Dictionary<string,int>();
        static readonly HashSet<string> missingAssets=new HashSet<string>();
        static readonly Dictionary<AudioClip,CachedAsset> audioAssets=new Dictionary<AudioClip,CachedAsset>();
        static long largeBytes,thumbnailBytes;
        readonly Dictionary<string,DisplayLoad> displayLoads=new Dictionary<string,DisplayLoad>();
        int loadSerial;
        UnityEngine.ThreadPriority? savedLoadingPriority;
#if UNITY_EDITOR
        public static long ReviewLargeBudget=-1,ReviewThumbnailBudget=-1;
        public static long ReviewLargeBytes=>largeBytes;
        public static long ReviewThumbnailBytes=>thumbnailBytes;
        public static int ReviewEvictions,ReviewReloads,ReviewVisibleEvictions,ReviewImmediateWarmReloads;
        public static readonly List<string> ReviewEvictedPaths=new List<string>();
        public static Texture ReviewCachedCard(string path)=>Cached<Texture>(path.EndsWith("/waitingroom",StringComparison.Ordinal)?path:path+CardSuffix);
#endif

        static bool SmallAsset(string path)=>path.EndsWith(CardSuffix,StringComparison.Ordinal)||
            path.EndsWith("/bighead",StringComparison.Ordinal)||path.EndsWith("/smallhead",StringComparison.Ordinal)||
            path.EndsWith("/waitingroom",StringComparison.Ordinal)||path.StartsWith("Emoji/",StringComparison.Ordinal);
        static bool RecentlyUsed(int frame)=>frame>=Time.frameCount-1;
        public static void Touch(string relative){
            if(relative!=null&&displayCache.TryGetValue(relative,out var entry)){
                entry.used=Time.frameCount;
                TouchBundle(entry.owner);
            }
        }
        static void TouchBundle(string owner){if(bundles.ContainsKey(owner))bundleUsed[owner]=Time.frameCount;}
        internal static void TouchAudio(AudioClip clip){
            if(clip!=null&&audioAssets.TryGetValue(clip,out var entry)){
                // A second winning voice can wait up to eight seconds in RoleVoice.
                entry.audioUntil=Time.unscaledTime+8+clip.length;
                entry.used=Time.frameCount;
                TouchBundle(entry.owner);
            }
        }
        static T Cached<T>(string path) where T:UnityEngine.Object =>
            displayCache.TryGetValue(path,out var entry)&&entry.asset!=null?entry.asset as T:null;
        internal static int SpineVersion(int skin,string owner)=>
            spineVersions.TryGetValue(skin,out int value)?Math.Max(value,VisualVersion(owner)):VisualVersion(owner);

        static void RememberAsset(string path,string owner,UnityEngine.Object asset){
            if(asset==null){missingAssets.Add(path);return;}
            missingAssets.Remove(path);
            if(displayCache.ContainsKey(path))return;
            long bytes=Profiler.GetRuntimeMemorySizeLong(asset);
            // Some player configurations have no profiler memory data.
            if(bytes<=0){
                if(asset is Texture image)bytes=(long)image.width*image.height*4;
                else if(asset is AudioClip clip)bytes=(long)clip.samples*clip.channels*4;
                else if(asset is TextAsset data)bytes=data.dataSize;
            }
            bool small=SmallAsset(path);
            var entry=new CachedAsset{owner=owner,asset=asset,used=Time.frameCount,bytes=bytes,small=small};
            displayCache[path]=entry;
            if(asset is AudioClip audio)audioAssets[audio]=entry;
            if(small)thumbnailBytes+=bytes;else largeBytes+=bytes;
#if UNITY_EDITOR
            if(evicted.ContainsKey(path))ReviewReloads++;
#endif
        }

        static void RemoveAsset(string path,CachedAsset entry,bool unloadNative){
            displayCache.Remove(path);
            if(entry.asset is AudioClip audio)audioAssets.Remove(audio);
            if(entry.small)thumbnailBytes-=entry.bytes;else largeBytes-=entry.bytes;
            if(entry.asset is RenderTexture card&&card!=null){
                card.Release();
                if(Application.isPlaying)Destroy(card);else DestroyImmediate(card);
            }else if(unloadNative&&entry.asset!=null)Resources.UnloadAsset(entry.asset);
        }
        static void ReleaseCached(string key){
            visualVersions[key]=++visualSerial;
            if(bundleLoads.TryGetValue(key,out var loading)){
                bundleLoads.Remove(key);
                var opened=loading.assetBundle;
                if(opened!=null)opened.Unload(true);
            }
            if(bundles.TryGetValue(key,out var bundle)&&bundle!=null)bundle.Unload(true);
            bundles.Remove(key);
            bundleUsed.Remove(key);
            foreach(var item in displayCache.Where(p=>p.Value.owner==key).ToArray())RemoveAsset(item.Key,item.Value,false);
            missingAssets.RemoveWhere(path=>Owner(path)==key);
            foreach(string path in evicted.Keys.Where(path=>Owner(path)==key).ToArray())evicted.Remove(path);
        }
        static void RememberBundle(string owner,AssetBundle bundle){
            bundles[owner]=bundle;
            TouchBundle(owner);
            ready.Add(owner);
        }
        static bool FinishBundleLoad(CharacterPackRecord pack,AssetBundleCreateRequest loading,out AssetBundle bundle){
            if(!bundleLoads.TryGetValue(pack.key,out var pending)||pending!=loading)
                return bundles.TryGetValue(pack.key,out bundle)&&bundle!=null;
            bundleLoads.Remove(pack.key);
            bundle=loading.assetBundle;
            if(!HasPortrait(pack,bundle)){RejectPack(pack,bundle);bundle=null;return false;}
            RememberBundle(pack.key,bundle);
            return true;
        }

        static void TrimCache(){
            long largeLimit=LargeBudget,smallLimit=ThumbnailBudget;
#if UNITY_EDITOR
            if(ReviewLargeBudget>=0)largeLimit=ReviewLargeBudget;
            if(ReviewThumbnailBudget>=0)smallLimit=ReviewThumbnailBudget;
#endif
            if(largeBytes>largeLimit||thumbnailBytes>smallLimit){
                int releases=0;
                float now=Time.unscaledTime;
                var candidates=displayCache.Where(p=>(p.Value.small?thumbnailBytes>smallLimit:largeBytes>largeLimit)&&
                        !RecentlyUsed(p.Value.used)&&p.Value.audioUntil<=now&&!Pinned(p.Value.owner))
                    .OrderByDescending(p=>p.Value.bytes).ThenBy(p=>p.Value.used).ToArray();
                foreach(var item in candidates){
                    var entry=item.Value;
                    if(entry.small?thumbnailBytes<=smallLimit:largeBytes<=largeLimit)continue;
                    if(item.Key.StartsWith("Spine/",StringComparison.Ordinal)&&
                        int.TryParse(item.Key.Split('/')[1],out int skin))spineVersions[skin]=++visualSerial;
                    RemoveAsset(item.Key,entry,true);
                    evicted[item.Key]=Time.frameCount;
#if UNITY_EDITOR
                    ReviewEvictions++;
                    ReviewEvictedPaths.Add(item.Key);
                    if(RecentlyUsed(entry.used))ReviewVisibleEvictions++;
#endif
                    if(++releases>=ReleasesPerFrame||largeBytes<=largeLimit&&thumbnailBytes<=smallLimit)break;
                }
            }
            if(bundles.Count<=BundleLimit)return;
            var resident=new HashSet<string>(displayCache.Values.Select(entry=>entry.owner));
            foreach(var handle in bundleUsed.Where(p=>!RecentlyUsed(p.Value)&&!Pinned(p.Key)&&!resident.Contains(p.Key))
                .OrderBy(p=>p.Value).Take(bundles.Count-BundleLimit).ToArray()){
                bundles[handle.Key].Unload(true);
                bundles.Remove(handle.Key);
                bundleUsed.Remove(handle.Key);
            }
        }

        static bool SyncDisplay(string owner)=>owner==null||Protected(owner)||Instance==null||!Application.isPlaying||
            CharacterRoster.PreviewOnly&&!RespectPreviewAvailability;
        public static T DisplayAsset<T>(string relative,bool priority=false) where T:UnityEngine.Object {
            string owner=Owner(relative);
            if(SyncDisplay(owner))return Asset<T>(relative);
            Touch(relative);
            var cached=Cached<T>(relative);
            if(cached==null)Instance.Request(relative,owner,typeof(T),priority?2:0,required:!priority);
            return cached;
        }
        internal static void WarmTexture(string path){
            string owner=Owner(path);
            // Built-in and editor-source assets are loaded by their first draw.
            // Warming them here would synchronously decode several outfits on a click.
            if(SyncDisplay(owner))return;
            if(Cached<Texture2D>(path)==null)Instance.Request(path,owner,typeof(Texture2D),0);
        }

        internal static Texture DisplayCard(string path,int priority,bool warm){
            string owner=Owner(path);
            if(path.EndsWith("/waitingroom",StringComparison.Ordinal)){
                if(!warm)return DisplayAsset<Texture2D>(path,true);
                WarmTexture(path);
                return null;
            }
            if(SyncDisplay(owner))return warm?null:CharacterRoster.Texture(path);
            string cardPath=path+CardSuffix;
            if(!warm)Touch(cardPath);
            var card=Cached<Texture>(cardPath);
            if(card is RenderTexture target&&target.IsCreated())return target;
            if(displayCache.TryGetValue(cardPath,out var stale))RemoveAsset(cardPath,stale,false);
            var source=Cached<Texture2D>(path);
            if(source!=null&&!warm)return MakeCard(path,owner,source);
            Instance.Request(path,owner,typeof(Texture2D),priority,card:true);
            return null;
        }
        internal static void SupersedeCardWarmup(string owner){
            if(Instance==null)return;
            foreach(var job in Instance.displayLoads.Values)
                if(job.card&&job.owner!=owner&&!job.required)job.warmUntil=0;
        }
        static Texture MakeCard(string path,string owner,Texture source){
            string address=path+CardSuffix;
            var cached=Cached<Texture>(address);
            if(cached!=null)return cached;
            float scale=Mathf.Min(1,CardSize/(float)Mathf.Max(source.width,source.height));
            var card=new RenderTexture(Mathf.Max(1,Mathf.RoundToInt(source.width*scale)),
                Mathf.Max(1,Mathf.RoundToInt(source.height*scale)),0,RenderTextureFormat.ARGB32){
                name="Character card "+path,wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear
            };
            var previous=RenderTexture.active;
            bool srgb=GL.sRGBWrite;
            try{
                GL.sRGBWrite=QualitySettings.activeColorSpace==ColorSpace.Linear&&card.sRGB;
                Graphics.Blit(source,card);
            }finally{
                GL.sRGBWrite=srgb;
                RenderTexture.active=previous;
            }
            RememberAsset(address,owner,card);
            return card;
        }

        void Request(string path,string owner,Type type,int priority,bool required=false,bool card=false){
            if(missingAssets.Contains(path)||!Installed(owner))return;
            if(priority==0&&!required&&evicted.TryGetValue(card?path+CardSuffix:path,out int frame)&&
                Time.frameCount-frame<WarmRetryFrames)return;
            if(!displayLoads.TryGetValue(path,out var job))
                displayLoads[path]=job=new DisplayLoad{path=path,owner=owner,type=type,serial=++loadSerial};
            job.required|=required;
            job.card|=card;
            if(priority>0){
                job.priority=priority;
                job.visible=Time.frameCount;
                if(job.request!=null)job.request.priority=priority;
                if(bundleLoads.TryGetValue(owner,out var opening))opening.priority=Math.Max(opening.priority,priority);
            }else job.warmUntil=Time.frameCount+120;
        }
        static LoadLane Lane(DisplayLoad job)=>job.card&&!SmallAsset(job.path)?LoadLane.Card:
            SmallAsset(job.path)||job.type==typeof(TextAsset)?LoadLane.Small:LoadLane.Large;
        static int Priority(DisplayLoad job)=>RecentlyUsed(job.visible)?job.priority:0;
        static bool Wanted(DisplayLoad job)=>Priority(job)>0||job.required||job.warmUntil>=Time.frameCount;
        public static bool DisplayPending(string relative)=>Instance!=null&&Instance.displayLoads.ContainsKey(relative);
        AssetBundleRequest FindAssetRequest(string path)=>displayLoads.TryGetValue(path,out var job)?job.request:null;

        void LateUpdate(){
            TrimCache();
            if(displayLoads.Count==0){RestoreLoadingPriority();return;}
            foreach(var job in displayLoads.Values.Where(job=>!job.running&&!Wanted(job)).ToArray())displayLoads.Remove(job.path);
            // Each lane reserves capacity for its visible work while a Spine
            // page or the previous character's F0 source is already in flight.
            StartDisplayLoads(LoadLane.Small,2);
            StartDisplayLoads(LoadLane.Card,1);
            StartDisplayLoads(LoadLane.Large,1);
            bool urgent=displayLoads.Values.Any(job=>job.running&&Priority(job)>0);
            if(urgent&&Application.backgroundLoadingPriority<UnityEngine.ThreadPriority.BelowNormal){
                savedLoadingPriority??=Application.backgroundLoadingPriority;
                Application.backgroundLoadingPriority=UnityEngine.ThreadPriority.BelowNormal;
            }else if(!urgent)RestoreLoadingPriority();
        }
        void StartDisplayLoads(LoadLane lane,int limit){
            int slots=limit-displayLoads.Values.Count(job=>job.running&&job.lane==lane);
            if(slots<=0)return;
            foreach(var job in displayLoads.Values.Where(job=>!job.running&&Lane(job)==lane)
                .OrderByDescending(Priority).ThenBy(job=>job.serial).Take(slots).ToArray())
                StartCoroutine(LoadDisplayAsset(job));
        }
        IEnumerator LoadDisplayAsset(DisplayLoad job){
            job.running=true;
            string owner=job.owner,path=job.path;
            job.lane=Lane(job);
            job.version=VisualVersion(owner);
            Pin(owner);
            job.pinned=true;
            try{
                if(!Installed(owner))yield break;
                var asset=Cached<UnityEngine.Object>(path);
                if(asset==null){
                    if(!bundles.TryGetValue(owner,out var bundle)||bundle==null){
                        var pack=Find(owner);
                        if(!bundleLoads.TryGetValue(owner,out var opening)){
                            bundleLoads[owner]=opening=AssetBundle.LoadFromFileAsync(FilePath(pack));
#if UNITY_EDITOR
                            ReviewAsyncBundleLoads++;
#endif
                        }
                        opening.priority=Math.Max(opening.priority,Priority(job));
                        yield return opening;
                        if(job.version!=VisualVersion(owner)||!FinishBundleLoad(pack,opening,out bundle))yield break;
                    }
                    if(!Wanted(job))yield break;
                    asset=Cached<UnityEngine.Object>(path);
                    if(asset==null){
#if UNITY_EDITOR
                        ReviewDisplayOrder.Add(path);
                        if(Priority(job)==0&&evicted.TryGetValue(job.card?path+CardSuffix:path,out int frame)&&
                            !job.required&&Time.frameCount-frame<WarmRetryFrames)ReviewImmediateWarmReloads++;
#endif
                        TouchBundle(owner);
                        job.request=bundle.LoadAssetAsync(path.ToLowerInvariant(),job.type);
                        job.request.priority=Priority(job);
                        yield return job.request;
                        if(job.version!=VisualVersion(owner))yield break;
                        asset=job.request.asset;
                        RememberAsset(path,owner,asset);
                    }
                }
                if(job.card&&asset is Texture2D texture&&texture!=null)MakeCard(path,owner,texture);
            }finally{
                ReleaseDisplayPin(job);
                if(displayLoads.TryGetValue(path,out var current)&&current==job)displayLoads.Remove(path);
            }
        }
        static void ReleaseDisplayPin(DisplayLoad job){
            if(!job.pinned)return;
            job.pinned=false;
            Unpin(job.owner);
        }
        void RestoreLoadingPriority(){
            if(!savedLoadingPriority.HasValue)return;
            if(Application.backgroundLoadingPriority==UnityEngine.ThreadPriority.BelowNormal)
                Application.backgroundLoadingPriority=savedLoadingPriority.Value;
            savedLoadingPriority=null;
        }
        void StopDisplayLoads(){
            // Complete issued native requests before the service loses ownership.
            foreach(var job in displayLoads.Values.ToArray()){
                if(!job.running||job.version!=VisualVersion(job.owner))continue;
                if(job.request!=null)RememberAsset(job.path,job.owner,job.request.asset);
                if(bundleLoads.TryGetValue(job.owner,out var opening))FinishBundleLoad(Find(job.owner),opening,out _);
            }
            foreach(var job in displayLoads.Values)ReleaseDisplayPin(job);
            displayLoads.Clear();
            RestoreLoadingPriority();
        }
        static void ResetDisplayCache(){
            displayCache.Clear();
            bundleUsed.Clear();
            spineVersions.Clear();
            evicted.Clear();
            missingAssets.Clear();
            audioAssets.Clear();
            largeBytes=thumbnailBytes=0;
#if UNITY_EDITOR
            ReviewLargeBudget=ReviewThumbnailBudget=-1;
            ReviewEvictions=ReviewReloads=ReviewVisibleEvictions=ReviewImmediateWarmReloads=0;
            ReviewEvictedPaths.Clear();
#endif
        }
    }
}
