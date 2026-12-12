using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;

namespace YunJian.Riichi.Editor {
    [InitializeOnLoad] public static class SkinLoadingReview {
        const string Session="SkinLoadingReview";
        static string Repo=>Environment.GetEnvironmentVariable("YUNJIAN_SKIN_ENTRANCE_REPO")
            ??throw new InvalidOperationException("Set YUNJIAN_SKIN_ENTRANCE_REPO.");
        internal static readonly string[] Roles={"fuji","qingluan","yuanbanlin","huayuqing"};
        internal static readonly int[] Skins={403807,406704,40010903,409803};
        internal static bool Baseline=>SessionState.GetBool(Session+"Baseline",false);
        static SkinLoadingReview(){
            EditorApplication.update+=()=>{
                if(!EditorApplication.isPlaying||!SessionState.GetBool(Session,false))return;
                var client=Object.FindAnyObjectByType<RiichiClient>();
                if(client==null)return;
                SessionState.SetBool(Session,false);
                client.gameObject.AddComponent<SkinLoadingCapture>();
            };
        }
        public static void Run()=>Enter(false);
        public static void RunBaseline()=>Enter(true);
        static void Enter(bool baseline){
            try{
                Directory.CreateDirectory(SkinEntranceReview.Output);
                SkinEntranceReview.ConfigureGameView(SkinEntranceReview.Size);
                EditorSceneManager.OpenScene(SkinEntranceReview.Scene);
                SessionState.SetBool(Session+"Baseline",baseline);
                SessionState.SetString(Session+"Id",Guid.NewGuid().ToString("N"));
                SessionState.SetBool(Session,true);
                EditorApplication.isPlaying=true;
            }catch(Exception error){Fail(error);}
        }
        internal static void Fail(Exception error){
            Debug.LogException(error);
            File.WriteAllText(Path.Combine(SkinEntranceReview.Output,"failed.txt"),error.ToString());
            EditorApplication.Exit(1);
        }
        internal static string ClientPath(string entry,string id)=>Path.Combine(Repo,"build","skin-entrance","r6-clients",entry,"client-"+id);
        internal static void Install(string file,string destination,long bytes,string digest,params string[] folders){
            var path=folders.Select(folder=>Path.Combine(Repo,folder,file))
                .FirstOrDefault(candidate=>File.Exists(candidate)&&new FileInfo(candidate).Length==bytes&&
                    CharacterPackService.HashFile(candidate)==digest);
            if(path==null)throw new FileNotFoundException("No local file matches the resource directory",file);
            Directory.CreateDirectory(Path.GetDirectoryName(destination));
            File.Copy(path,destination);
            File.WriteAllText(destination+".ok",digest);
        }
        internal static void InstallBody(CharacterPackRecord pack)=>Install(pack.file,CharacterPackService.FilePath(pack),pack.bytes,pack.sha256,
            "build/character-resources-all/windows","build/character-resources-v1/windows","build/rank-stick-r10/characters/windows");
        internal static void InstallEntrance(CharacterPackRecord pack){
            var attachment=pack.entrance??throw new InvalidOperationException("Missing attachment record for "+pack.key);
            Install(attachment.file,CharacterPackService.EntrancePath(pack),attachment.bytes,attachment.sha256,
                "build/skin-entrance/candidate-v2/windows","build/skin-entrance/windows");
        }
        internal static CharacterPackCatalog PrepareClient(string entry,string id){
            string local=ClientPath(entry,id);
            PlayerRecord.PreviewOnly=true;
            CharacterPackService.RespectPreviewAvailability=true;
            CharacterPackService.RootOverride=Path.Combine(local,"characters");
            CharacterPackService.ReviewEntranceLogDirectory=local;
            WardrobePackService.RootOverride=Path.Combine(local,"wardrobe");
            WardrobePackService.RespectPreviewAvailability=true;
            WardrobeSelection.BeginPreview();
            return JsonUtility.FromJson<CharacterPackCatalog>(Resources.Load<TextAsset>(
                "Majsoul/CharacterDirectory/packs-windows").text);
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Bootstrap(){
            if(!SessionState.GetBool(Session,false))return;
            try{
                var catalog=PrepareClient(Baseline?"baseline":"loading",SessionState.GetString(Session+"Id",""));
                foreach(var pack in catalog.packs){
                    if(Roles.Contains(pack.key))InstallBody(pack);
                    pack.entrance=null; // The two measured pages only consume the base bundles.
                }
                CharacterPackService.ReviewCatalogJson=JsonUtility.ToJson(catalog);
                CharacterRoster.BeginPreview();
                CharacterPackService.MarkStartupSeen();
                AppPreferences.SetInset(0);
                AppPreferences.SetDynamicOutfits(true);
                AudioListener.volume=0;
            }catch(Exception error){Fail(error);}
        }
    }

    public sealed class SkinLoadingCapture : MonoBehaviour {
        [Serializable] sealed class Timing {
            public int cards,cardFrames,defaultFullFrames;
            public float cardMilliseconds,defaultFullMilliseconds;
        }
        [Serializable] sealed class CachePass {
            public int verifiedFrames,evictions,reloads,visibleEvictions,immediateWarmReloads;
            public long largeBytes,thumbnailBytes;
            public string[] evictedPaths;
        }
        [Serializable] sealed class Report {
            public bool baseline;
            public int width,height,asyncBundleLoads,syncBundleLoads;
            public float dwellMilliseconds;
            public Timing timing=new Timing(),before;
            public int cardFramesSaved,defaultFullFramesSaved;
            public float cardMillisecondsSaved,defaultFullMillisecondsSaved;
            public CachePass normal,pressure;
            public string[] roles;
        }
        readonly Report report=new Report();
        static readonly BindingFlags StaticFields=BindingFlags.Public|BindingFlags.Static;
        static readonly FieldInfo DormFilter=typeof(LobbyController).GetField("dormStars",BindingFlags.Instance|BindingFlags.NonPublic);
        static readonly MethodInfo LoadCard=typeof(CharacterFraming).GetMethod("CardTexture",BindingFlags.Static|BindingFlags.NonPublic);
        readonly Dictionary<string,Texture> initialHeads=new Dictionary<string,Texture>();
        LobbyController lobby;
        Dictionary<string,Texture> Heads=>Get<Dictionary<string,Texture>>(lobby,"ReviewDormHeads");
        const string Rin="yuanbanlin";
        const int RinSkin=40010903;

        static void Check(bool condition,string message){if(!condition)throw new InvalidOperationException(message);}
        static T Get<T>(object owner,string member){
            var type=owner.GetType();
            return (T)(type.GetProperty(member)?.GetValue(owner)??type.GetField(member)?.GetValue(owner));
        }
        static int Counter(string member)=>(int)typeof(CharacterPackService).GetField(member,StaticFields).GetValue(null);
        static long Bytes(string member)=>(long)typeof(CharacterPackService).GetProperty(member,StaticFields).GetValue(null);
        static List<string> EvictedPaths()=>(List<string>)typeof(CharacterPackService).GetField("ReviewEvictedPaths",StaticFields).GetValue(null);
        static void ForceLargeBudget(long bytes)=>typeof(CharacterPackService).GetField("ReviewLargeBudget",StaticFields).SetValue(null,bytes);
        static void ForceThumbnailBudget(long bytes)=>typeof(CharacterPackService).GetField("ReviewThumbnailBudget",StaticFields).SetValue(null,bytes);
        static Texture CachedCard(string path)=>(Texture)typeof(CharacterPackService)
            .GetMethod("ReviewCachedCard",StaticFields).Invoke(null,new object[]{path});
        IEnumerator Until(Func<bool> condition,string description){
            float deadline=Time.realtimeSinceStartup+30;
            while(!condition()){
                Check(Time.realtimeSinceStartup<deadline,description);
                yield return null;
            }
        }
        void Shot(string name){
            var image=ScreenCapture.CaptureScreenshotAsTexture();
            try{
                Check(image.width==report.width&&image.height==report.height,"Unexpected screenshot dimensions");
                File.WriteAllBytes(Path.Combine(SkinEntranceReview.Output,name+".png"),image.EncodeToPNG());
            }finally{Destroy(image);}
        }
        void CheckDormFrame(CachePass pass){
            Check(Heads.Count==SkinLoadingReview.Roles.Length,"Every starred role must remain in the visible grid");
            foreach(var pair in initialHeads)
                Check(Heads.TryGetValue(pair.Key,out var image)&&image!=null&&ReferenceEquals(image,pair.Value)&&
                    image!=CharacterPackService.Thumbnail(pair.Key),"Visible skin head changed or fell back: "+pair.Key);
            Check(Get<Texture>(lobby,"ReviewDormPortrait")!=null,"Dorm illustration went blank");
            pass.verifiedFrames++;
        }
        IEnumerator ExerciseDorm(CachePass pass,bool pressure){
            int evictions=Counter("ReviewEvictions"),reloads=Counter("ReviewReloads"),paths=EvictedPaths().Count;
            string rinCard=CharacterFraming.CardPath(CharacterRoster.Find(Rin).defaultSkin);
            if(pressure){ForceLargeBudget(1);ForceThumbnailBudget(long.MaxValue);}
            try{
                Texture initialCard=null;
                if(pressure){
                    int id=CharacterRoster.Find(Rin).defaultSkin;
                    yield return Until(()=>{
                        initialCard=(Texture)LoadCard.Invoke(null,new object[]{id,2});
                        return initialCard!=null;
                    },"Could not warm the default F0 card before applying cache checks");
                }
                foreach(var pair in SkinLoadingReview.Roles.Zip(SkinLoadingReview.Skins,(role,skin)=>(role,skin))){
                    lobby.ValidationPress("dorm-character-"+pair.role);
                    float deadline=Time.realtimeSinceStartup+30;
                    do{
                        yield return null;
                        yield return new WaitForEndOfFrame();
                        CheckDormFrame(pass);
                        Check(Time.realtimeSinceStartup<deadline,"Dorm Spine did not become visible for "+pair.role);
                    }while(Get<int>(lobby,"ReviewDormDisplayedSkin")!=pair.skin||!(Get<Texture>(lobby,"ReviewDormPortrait") is RenderTexture));
                    for(int hold=0;hold<4;hold++){
                        yield return null;yield return new WaitForEndOfFrame();CheckDormFrame(pass);
                    }
                    if(pressure)Shot("dorm-"+pair.role);
                }
                int stableStarts=CharacterPackService.ReviewDisplayOrder.Count;
                int stableReloads=Counter("ReviewReloads");
                for(int hold=0;hold<24;hold++){
                    yield return null;yield return new WaitForEndOfFrame();CheckDormFrame(pass);
                }
                Check(Counter("ReviewReloads")==stableReloads,"A settled dorm is repeatedly reloading evicted assets");
                Check(!CharacterPackService.ReviewDisplayOrder.Skip(stableStarts).GroupBy(path=>path).Any(group=>group.Count()>1),
                    "The settled dorm queued the same address repeatedly");
                pass.evictions=Counter("ReviewEvictions")-evictions;
                pass.reloads=Counter("ReviewReloads")-reloads;
                pass.visibleEvictions=Counter("ReviewVisibleEvictions");
                pass.immediateWarmReloads=Counter("ReviewImmediateWarmReloads");
                pass.largeBytes=Bytes("ReviewLargeBytes");pass.thumbnailBytes=Bytes("ReviewThumbnailBytes");
                pass.evictedPaths=EvictedPaths().Skip(paths).ToArray();
                Check(pass.visibleEvictions==0&&pass.immediateWarmReloads==0,"Visible eviction or immediate background reload");
                if(pressure){
                    Check(pass.evictedPaths.Any(path=>path.StartsWith("Spine/"))&&pass.evictedPaths.Any(path=>path.EndsWith("/full")),
                        "Pressure pass must actually evict a Spine asset and a full portrait");
                    Check(pass.evictedPaths.All(path=>!path.EndsWith("/bighead")&&!path.EndsWith("#card")),
                        "Large pressure must preserve thumbnails and F0 card textures");
                    Check(initialCard!=null&&ReferenceEquals(initialCard,CachedCard(rinCard)),
                        "Rin's already-drawn default card must survive large asset pressure");
                }
            }finally{if(pressure){ForceLargeBudget(-1);ForceThumbnailBudget(-1);}}
        }
        IEnumerator MeasureWardrobe(){
            lobby.ValidationPress("dorm-character-"+Rin);
            yield return Until(()=>CharacterRoster.Dorm.key==Rin,"Could not select Rin");
            // Same fixed dwell in the two runs. R6 starts card warming at selection.
            float selected=Time.realtimeSinceStartup;
            yield return Until(()=>Time.realtimeSinceStartup-selected>=1,"Dwell before opening wardrobe");
            report.dwellMilliseconds=(Time.realtimeSinceStartup-selected)*1000;
            float click=Time.realtimeSinceStartup;
            int clickFrame=Time.frameCount;
            lobby.ValidationPress("character-skins");
            for(;;){
                yield return null;yield return new WaitForEndOfFrame();
                Check(Time.realtimeSinceStartup-click<30,"Visible wardrobe cards timed out");
                if(lobby.ReviewWardrobeSkin!=RinSkin||lobby.ReviewWardrobeCards<=0||
                    lobby.ReviewWardrobeCards!=lobby.ReviewWardrobeLoadedCards)continue;
                report.timing.cards=lobby.ReviewWardrobeCards;
                report.timing.cardFrames=Time.frameCount-clickFrame;
                report.timing.cardMilliseconds=(Time.realtimeSinceStartup-click)*1000;
                break;
            }
            Shot("wardrobe-all-visible");
            var role=CharacterRoster.Find(Rin);
            int index=Array.FindIndex(role.skins,skin=>skin.id==role.defaultSkin);
            click=Time.realtimeSinceStartup;clickFrame=Time.frameCount;
            lobby.ReviewSkinIndex(index);
            for(;;){
                yield return null;yield return new WaitForEndOfFrame();
                Check(Time.realtimeSinceStartup-click<30,"Default portrait timed out");
                if(lobby.ReviewWardrobeSkin!=role.defaultSkin||!lobby.ReviewWardrobePortraitReady)continue;
                report.timing.defaultFullFrames=Time.frameCount-clickFrame;
                report.timing.defaultFullMilliseconds=(Time.realtimeSinceStartup-click)*1000;
                break;
            }
            Shot("wardrobe-default-full");
            lobby.Back();
        }
        IEnumerator Run(){
            var client=GetComponent<RiichiClient>();client.SessionPreviewOnly=true;
            client.BeginLobbyValidation("skin-loading-review");
            lobby=client.Lobby;
            report.baseline=SkinLoadingReview.Baseline;
            report.width=SkinEntranceReview.Size.x;report.height=SkinEntranceReview.Size.y;
            report.roles=SkinLoadingReview.Roles;
            yield return Until(()=>Screen.width==report.width&&Screen.height==report.height,"Game view resolution did not settle");
            yield return Until(()=>lobby.StartupPreloadDone,"Startup preload did not settle");
            for(int i=0;i<report.roles.Length;i++){
                CharacterRoster.Equip(report.roles[i],SkinLoadingReview.Skins[i]);
                CharacterRoster.Star(report.roles[i]);
            }
            lobby.OpenDorm();
            yield return Until(()=>lobby.ValidationTarget("dorm-favorites").width>0,"Dorm filter not visible");
            lobby.ValidationPress("dorm-favorites");
            yield return Until(()=>(bool)DormFilter.GetValue(lobby)&&report.roles.All(role=>lobby.ValidationTarget("dorm-character-"+role).width>0),
                "The four dynamic roles are not visible");
            // Confirm the grid's initial downloads have finished before measuring
            // either recording. Never touch the heads from the pressure checker.
            yield return Until(()=>SkinLoadingReview.Skins.All(skin=>!CharacterPackService.DisplayPending("Skins/"+skin+"/bighead")),
                "Initial visible bighead requests did not settle");
            yield return new WaitForEndOfFrame();
            yield return MeasureWardrobe();
            if(!report.baseline){
                yield return Until(()=>Heads.Count==report.roles.Length&&report.roles.All(role=>Heads.TryGetValue(role,out var image)&&
                    image!=null&&image!=CharacterPackService.Thumbnail(role)),"Initial grid still displays a fallback");
                foreach(string role in report.roles)initialHeads[role]=Heads[role];
                report.normal=new CachePass();yield return ExerciseDorm(report.normal,false);
                report.pressure=new CachePass();yield return ExerciseDorm(report.pressure,true);
                var before=Environment.GetEnvironmentVariable("YUNJIAN_R6_BASELINE_REPORT");
                if(!string.IsNullOrEmpty(before)){
                    var baseline=JsonUtility.FromJson<Report>(File.ReadAllText(before));
                    Check(baseline.baseline&&baseline.width==report.width&&baseline.height==report.height&&
                        baseline.timing.cards==report.timing.cards&&baseline.timing.cardFrames>0,"Baseline report must match the same size and visible cards");
                    report.before=baseline.timing;
                    report.cardFramesSaved=report.before.cardFrames-report.timing.cardFrames;
                    report.defaultFullFramesSaved=report.before.defaultFullFrames-report.timing.defaultFullFrames;
                    report.cardMillisecondsSaved=report.before.cardMilliseconds-report.timing.cardMilliseconds;
                    report.defaultFullMillisecondsSaved=report.before.defaultFullMilliseconds-report.timing.defaultFullMilliseconds;
                }
            }
            report.asyncBundleLoads=CharacterPackService.ReviewAsyncBundleLoads;
            report.syncBundleLoads=CharacterPackService.ReviewSyncBundleLoads;
            Check(CharacterPackService.RespectPreviewAvailability&&report.asyncBundleLoads>0,"Review requires real async bundle loads");
        }
        IEnumerator Start(){
            Application.runInBackground=true;
            var work=new Stack<IEnumerator>();
            work.Push(Run());
            Exception failure=null;
            while(work.Count>0){
                object item;
                try{
                    var step=work.Peek();
                    if(!step.MoveNext()){work.Pop();continue;}
                    item=step.Current;
                    if(item is IEnumerator child){work.Push(child);continue;}
                }catch(Exception error){failure=error;break;}
                yield return item;
            }
            File.WriteAllText(Path.Combine(SkinEntranceReview.Output,report.baseline?"loading-baseline.json":"loading-r6.json"),
                JsonUtility.ToJson(report,true));
            if(failure!=null){SkinLoadingReview.Fail(failure);yield break;}
            EditorApplication.Exit(0);
        }
    }
}
