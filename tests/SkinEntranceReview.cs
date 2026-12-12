using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

namespace YunJian.Riichi.Editor {
    [InitializeOnLoad] public static class SkinEntranceReview {
        const string Session="SkinEntranceReview";
        const string AuditSession=Session+"Audit";
        internal const string Scene="Assets/Scenes/Table.unity";
        internal const string Key="youbeier";
        internal const int Skin=40013103;
        internal static string Output=>Path.GetFullPath(Environment.GetEnvironmentVariable("YUNJIAN_SKIN_ENTRANCE_OUT")??throw new InvalidOperationException("Set YUNJIAN_SKIN_ENTRANCE_OUT."));
        static string Packs=>Path.GetFullPath(Environment.GetEnvironmentVariable("YUNJIAN_SKIN_ENTRANCE_PACKS")??throw new InvalidOperationException("Set YUNJIAN_SKIN_ENTRANCE_PACKS."));
        static string Repo=>Environment.GetEnvironmentVariable("YUNJIAN_SKIN_ENTRANCE_REPO")??throw new InvalidOperationException("Set YUNJIAN_SKIN_ENTRANCE_REPO.");
        internal static string ClientPath(string entry,string id)=>
            Path.Combine(Repo,"build","skin-entrance","r5-clients",entry,"client-"+id);
        internal static string Isolation=>ClientPath("transport",SessionState.GetString(Session+"Id",""));
        internal static string Attachment {
            get {
                const string file="youbeier-entrance-v1-windows.bundle";
                string path=Path.Combine(Packs,"windows",file);
                return File.Exists(path)?path:Path.Combine(Packs,file);
            }
        }
        static string Body=>Path.Combine(Repo,"build/rank-stick-r10/characters/windows","youbeier-v1-windows.bundle");
        internal static Vector2Int Size {
            get {
                var parts=(Environment.GetEnvironmentVariable("YUNJIAN_SKIN_ENTRANCE_SIZE")??"1600x900").Split('x');
                return new Vector2Int(int.Parse(parts[0]),int.Parse(parts[1]));
            }
        }
        static SkinEntranceReview(){
            EditorApplication.update+=()=>{
                if(!EditorApplication.isPlaying||EditorApplication.isCompiling)return;
                if(SessionState.GetBool(Session,false)){
                    SessionState.SetBool(Session,false);
                    new GameObject("Skin entrance review").AddComponent<SkinEntranceCapture>();
                }
                if(SessionState.GetBool(AuditSession,false)){
                    SessionState.SetBool(AuditSession,false);
                    new GameObject("Skin entrance effect audit").AddComponent<SkinEntranceAuditCapture>();
                }
            };
        }
        internal static void ConfigureGameView(Vector2Int size){
            var gameView=EditorWindow.GetWindow(Type.GetType("UnityEditor.GameView,UnityEditor"));
            var resolution=gameView.GetType().GetMethod("SetCustomResolution",BindingFlags.Instance|BindingFlags.NonPublic)
                ??throw new MissingMethodException("GameView.SetCustomResolution");
            resolution.Invoke(gameView,new object[]{(Vector2)size,"Skin entrance "+size.x+"x"+size.y});
            gameView.Focus();
        }
        public static void Run(){
            Directory.CreateDirectory(Output);
            string failed=Path.Combine(Output,"failed.txt");
            if(File.Exists(failed))File.Delete(failed);
            try{
                if(!File.Exists(Attachment)||!File.Exists(Body))throw new FileNotFoundException("The real R10 role pack and a Windows entrance build are required.");
                var size=Size;
                if(size.x*9!=size.y*16&&size.x*9!=size.y*20)throw new ArgumentException("Use a 16:9 or 20:9 size.");
                ConfigureGameView(size);
                EditorSceneManager.OpenScene(Scene);
                SessionState.SetString(Session+"Id",Guid.NewGuid().ToString("N"));
                SessionState.SetBool(Session,true);
                EditorApplication.isPlaying=true;
            }catch(Exception error){File.WriteAllText(failed,error.ToString());Debug.LogException(error);EditorApplication.Exit(1);}
        }
        public static void RunAllEffects(){
            Directory.CreateDirectory(Output);
            try{
                ConfigureGameView(Size);
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
                SessionState.SetBool(AuditSession,true);
                EditorApplication.isPlaying=true;
            }catch(Exception error){
                File.WriteAllText(Path.Combine(Output,"failed.txt"),error.ToString());
                Debug.LogException(error);
                EditorApplication.Exit(1);
            }
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Bootstrap(){
            if(!SessionState.GetBool(Session,false))return;
            try{
                PlayerRecord.PreviewOnly=true;
                CharacterPackService.ReviewEntranceLogDirectory=Isolation;
                WardrobeSelection.BeginPreview();
                WardrobePackService.RespectPreviewAvailability=true;
                WardrobePackService.RootOverride=Path.Combine(Isolation,"wardrobes");
                CharacterPackService.ReviewCatalogJson=Catalog();
                LobbyController.ReviewForceStartupCover=true;
                PrepareClient("installed",Skin,true,true,true);
            }catch(Exception error){File.WriteAllText(Path.Combine(Output,"failed.txt"),error.ToString());Debug.LogException(error);EditorApplication.Exit(1);}
        }
        static string Catalog(){
            var text=Resources.Load<TextAsset>("Majsoul/CharacterDirectory/packs-windows");
            var catalog=JsonUtility.FromJson<CharacterPackCatalog>(text.text);
            var p=catalog.packs.Single(row=>row.key==Key);
            string hash=CharacterPackService.HashFile(Body);
            if(p.sha256!=hash||p.bytes!=new FileInfo(Body).Length)throw new InvalidDataException("R10 Windows role pack differs from the current catalog.");
            // Only this role has attachments in the isolated scenario, even
            // after the real catalog is eventually approved and merged.
            foreach(var role in catalog.packs)role.entrance=null;
            p.entrance=new CharacterEntranceRecord {version=1,file=Path.GetFileName(Attachment),
                sha256=CharacterPackService.HashFile(Attachment),bytes=new FileInfo(Attachment).Length,
                skins=new[]{Skin},url=new Uri(Attachment).AbsoluteUri};
            return JsonUtility.ToJson(catalog);
        }
        static void Install(string source,string destination,string digest){
            Directory.CreateDirectory(Path.GetDirectoryName(destination));
            File.Copy(source,destination,true);
            File.WriteAllText(destination+".ok",digest);
        }
        internal static void PrepareClient(string name,int skin,bool dynamic,bool installBody,bool installEntrance){
            CharacterPackService.RootOverride=Path.Combine(Isolation,name);
            CharacterPackService.RespectPreviewAvailability=true;
            CharacterPackService.ResetForReview();
            var pack=CharacterPackService.Find(Key);
            if(installBody)Install(Body,CharacterPackService.FilePath(pack),pack.sha256);
            if(installEntrance)Install(Attachment,CharacterPackService.EntrancePath(pack),pack.entrance.sha256);
            CharacterPackService.MarkStartupSeen();
            CharacterRoster.BeginPreview();
            CharacterRoster.Use(Key,skin);
            AppPreferences.SetDynamicOutfits(dynamic);
            AppPreferences.SetInset(0);
        }
        internal static string BodyUrl=>new Uri(Body).AbsoluteUri;
        internal static void InstallReviewBody(CharacterPackRecord pack)=>Install(Body,CharacterPackService.FilePath(pack),pack.sha256);
    }

    public sealed class SkinEntranceAuditCapture : MonoBehaviour {
        static readonly float[] Samples={0,.3f,.6f,.9f,1.2f,1.5f,2f};
        const int TileWidth=400;
        [Serializable] sealed class Sample {
            public string label;
            public int liveParticles;
        }
        [Serializable] sealed class Segment {
            public int afterLayer,afterPart,renderers,splitRenderers;
        }
        [Serializable] sealed class Audit {
            public string key,error;
            public int skin,nodes,particles,renderers,greetingBranches;
            public float greetingDuration;
            public bool greetingInitAvailable;
            public string spineScreenshot;
            public string[] shaderErrors,missingTextures;
            public SkinEntranceOrder.Layer[] spineLayers;
            public Segment[] segments;
            public List<Sample> samples=new List<Sample>();
        }
        [Serializable] sealed class Summary {
            public int expected,rendered;
            public List<Audit> skins=new List<Audit>();
        }
        readonly CharacterIllustration art=new CharacterIllustration();
        SkinEntranceVisual visual;
        SkinEntranceAsset attachment;
        CharacterSkin skin;
        bool greeting,spineOnly;
        float clock;
        string label;
        int repaints;

        void OnGUI(){
            if(skin==null||Event.current.type!=EventType.Repaint)return;
            var full=new Rect(0,0,Screen.width,Screen.height);
            var tint=GUI.color;
            GUI.color=new Color(.16f,.18f,.23f);
            GUI.DrawTexture(full,Texture2D.whiteTexture);
            GUI.color=tint;
            // The same aspect-fit projection and Spine/EffectRoot order as
            // the lobby, over an even background to make alpha and edges visible.
            float height=Screen.height*1.25f;
            var portrait=new Rect((Screen.width-height)*.5f,-Screen.height*.15f,height,height);
            if(visual!=null&&!spineOnly)art.DrawEntrance(portrait,skin,clock,false,visual,clock,greeting);
            else CharacterIllustration.DrawTexture(portrait,art.Art(skin,clock,attachment),false);
            GUI.Label(new Rect(14,12,400,36),label);
            repaints++;
        }

        static bool BadShader(Shader shader)=>shader==null||!shader.isSupported||ShaderUtil.ShaderHasError(shader);
        void Capture(Texture2D montage,int index,int tileHeight){
            var frame=ScreenCapture.CaptureScreenshotAsTexture();
            var temporary=RenderTexture.GetTemporary(TileWidth,tileHeight,0,RenderTextureFormat.ARGB32);
            var previous=RenderTexture.active;
            try{
                Graphics.Blit(frame,temporary);
                RenderTexture.active=temporary;
                montage.ReadPixels(new Rect(0,0,TileWidth,tileHeight),index%4*TileWidth,(1-index/4)*tileHeight,false);
            }finally{
                RenderTexture.active=previous;
                RenderTexture.ReleaseTemporary(temporary);
                Destroy(frame);
            }
        }
        IEnumerator<object> Render(SkinEntranceBuild.Target target,Audit report){
            attachment=AssetDatabase.LoadAssetAtPath<SkinEntranceAsset>(SkinEntranceBuild.Imported(target)+"Entrance.asset");
            if(attachment==null&&(target.effectRoot||target.builtin))
                throw new InvalidOperationException("Run SkinEntranceBuild.Import for "+target.skin);
            if(target.effectRoot){
                if(attachment.effectRoot==null)throw new InvalidOperationException("EffectRoot missing for "+target.skin);
                var root=attachment.effectRoot;
                report.nodes=root.GetComponentsInChildren<Transform>(true).Length;
                report.particles=root.GetComponentsInChildren<ParticleSystem>(true).Length;
                report.greetingBranches=root.transform.Cast<Transform>().SelectMany(group=>group.Cast<Transform>())
                    .Count(branch=>branch.name=="greeting");
                var renderers=root.GetComponentsInChildren<Renderer>(true);
                report.renderers=renderers.Length;
                if(attachment.order?.layers?.Length is not >0||attachment.order.segments?.Length is not >0)
                    throw new InvalidOperationException("R3 draw order missing for "+target.skin);
                report.spineLayers=attachment.order.layers;
                report.segments=attachment.order.segments.Select(group=>new Segment{
                    afterLayer=group.afterLayer,afterPart=group.afterPart,renderers=group.renderers.Length,
                    splitRenderers=group.renderers.Count(r=>r.slots?.Length>0)
                }).ToArray();
                var materials=renderers.SelectMany(r=>r.sharedMaterials).Where(material=>material!=null).Distinct().ToArray();
                report.shaderErrors=materials.Select(material=>material.shader)
                    .Append(Resources.Load<Shader>("Majsoul/SkinEntranceComposite"))
                    .Where(BadShader).Select(shader=>shader!=null?shader.name:"Missing shader").Distinct().ToArray();
                report.missingTextures=SkinEntranceBuild.MissingTextures(target,materials);
            }
            var candidate=CharacterRoster.Skin(target.key,target.skin);
            if(candidate.id!=target.skin||!art.PrepareGreeting(candidate))
                throw new InvalidOperationException("PreviewOnly Spine source missing for "+target.key+"/"+target.skin);
            if(target.effectRoot&&!report.spineLayers.Select(layer=>layer.part).OrderBy(p=>p)
                .SequenceEqual(candidate.parts.OrderBy(p=>p)))
                throw new InvalidOperationException("Spine layer mapping differs from the character catalog: "+target.skin);
            if((target.skin==40012303||target.skin==40012403)&&!report.segments.Any(s=>s.afterPart==0&&s.renderers>0))
                throw new InvalidOperationException("Water background segment missing: "+target.skin);
            clock=0;
            report.greetingInitAvailable=art.ReviewHasAnimation(candidate.id,"greeting_init");
            report.greetingDuration=art.BeginGreeting(candidate,null);
            if(report.greetingDuration<=0||art.ReviewTracks(candidate.id).Length!=candidate.parts.Length||
               art.ReviewTracks(candidate.id).All(track=>track?.Animation.Name!="greeting"))
                throw new InvalidOperationException("Greeting track did not begin for "+target.skin);
            if(target.skin==400506&&candidate.parts.Length!=3)
                throw new InvalidOperationException("400506 must exercise all three Spine layers.");
            if(target.skin==402904&&!report.greetingInitAvailable)
                throw new InvalidOperationException("402904 must exercise a Spine with greeting_init.");
            if(target.builtin&&attachment.audio.All(clip=>clip.clip==null||clip.eventName!="greeting"))
                throw new InvalidOperationException("Built-in greeting audio missing for "+target.skin);
            if(attachment?.effectRoot!=null)visual=new SkinEntranceVisual(attachment);
            greeting=true;
            skin=candidate;
            int height=Mathf.RoundToInt(TileWidth*(float)Screen.height/Screen.width);
            var montage=new Texture2D(TileWidth*4,height*2,TextureFormat.RGB24,false);
            try{
                float[] timeline=Samples.Append(Mathf.Max(2,report.greetingDuration)+.25f).ToArray();
                int frame=0;
                for(int i=0;i<timeline.Length;i++){
                    bool idle=i==Samples.Length;
                    label=target.skin+"  "+(idle?"idle":("+"+timeline[i].ToString("0.0",CultureInfo.InvariantCulture)+" s"));
                    int end=Mathf.RoundToInt(timeline[i]*60);
                    for(;frame<=end;frame++){
                        clock=frame/60f;
                        greeting=clock<report.greetingDuration;
                        int previousRepaint=repaints;
                        yield return new WaitForEndOfFrame();
                        if(repaints==previousRepaint)throw new InvalidOperationException("Game view did not repaint.");
                    }
                    report.samples.Add(new Sample{label=label,liveParticles=visual?.ReviewParticleCount??0});
                    Capture(montage,i,height);
                    yield return null;
                }
                montage.Apply(false);
                File.WriteAllBytes(Path.Combine(SkinEntranceReview.Output,target.skin+".png"),montage.EncodeToPNG());
                spineOnly=true;
                label=target.skin+"  Spine idle";
                int previousSpineRepaint=repaints;
                yield return new WaitForEndOfFrame();
                if(repaints==previousSpineRepaint)throw new InvalidOperationException("Spine-only view did not repaint.");
                var spine=ScreenCapture.CaptureScreenshotAsTexture();
                try{
                    report.spineScreenshot=target.skin+"-spine.png";
                    File.WriteAllBytes(Path.Combine(SkinEntranceReview.Output,report.spineScreenshot),spine.EncodeToPNG());
                }finally{Destroy(spine);}
            }finally{Destroy(montage);}
        }
        IEnumerator Start(){
            CharacterPackService.RespectPreviewAvailability=false;
            CharacterRoster.BeginPreview();
            AppPreferences.SetDynamicOutfits(true);
            var backdrop=new GameObject("Review camera").AddComponent<Camera>();
            backdrop.cullingMask=0;
            var targets=SkinEntranceBuild.Targets().Where(t=>t.effectRoot).ToList();
            var summary=new Summary{expected=targets.Count};
            // 402904 has greeting_init and exercises the original direct
            // lobby greeting with no attachment under PreviewOnly.
            targets.Add(new SkinEntranceBuild.Target{key="huiyeji",skin=402904});
            targets.Add(SkinEntranceBuild.Targets().Single(t=>t.skin==400107));
            foreach(var target in targets){
                var report=new Audit{key=target.key,skin=target.skin};
                summary.skins.Add(report);
                using(var work=Render(target,report)){
                    while(true){
                        object next;
                        try{if(!work.MoveNext())break;next=work.Current;}
                        catch(Exception error){report.error=error.ToString();Debug.LogException(error);break;}
                        yield return next;
                    }
                }
                skin=null;
                spineOnly=false;
                visual?.Dispose();
                visual=null;
                attachment=null;
                art.Dispose();
                if(target.effectRoot&&report.error==null)summary.rendered++;
                File.WriteAllText(Path.Combine(SkinEntranceReview.Output,target.skin+".json"),JsonUtility.ToJson(report,true));
                yield return null;
            }
            File.WriteAllText(Path.Combine(SkinEntranceReview.Output,"report.json"),JsonUtility.ToJson(summary,true));
            CharacterRoster.EndPreview();
            bool failed=summary.rendered!=28||summary.skins.Any(row=>row.error!=null||row.shaderErrors?.Length>0||row.missingTextures?.Length>0);
            EditorApplication.Exit(failed?1:0);
        }
        void OnDestroy(){visual?.Dispose();art.Dispose();}
    }

    public sealed class SkinEntranceCapture : MonoBehaviour {
        [Serializable] sealed class Report {
            public int width,height,passed;
            public List<string> checks=new List<string>();
            public List<string> screenshots=new List<string>();
        }
        readonly Report report=new Report();
        LobbyController lobby;
        CharacterPackService service;
        CharacterPackRecord pack;
        float clock;

        void Check(bool condition,string label){
            if(!condition)throw new InvalidOperationException(label);
            report.checks.Add(label);
            report.passed++;
        }
        void Attach(){
            var client=FindAnyObjectByType<RiichiClient>();
            if(client==null)throw new InvalidOperationException("Table scene did not spawn RiichiClient.");
            client.SessionPreviewOnly=true;
            client.BeginLobbyValidation("skin-entrance-review");
            lobby=client.Lobby;
            service=CharacterPackService.Instance;
            pack=CharacterPackService.Find(SkinEntranceReview.Key);
            clock=Time.unscaledTime;
            lobby.DesignPreviewClock=clock;
        }
        IEnumerator Until(Func<bool> condition,string name,float seconds=20){
            float deadline=Time.realtimeSinceStartup+seconds;
            while(!condition()){
                if(Time.realtimeSinceStartup>deadline)throw new TimeoutException(name);
                lobby.DesignPreviewClock=clock+=1/60f;
                yield return null;
            }
        }
        void Shot(string name){
            var image=ScreenCapture.CaptureScreenshotAsTexture();
            try{
                Check(image.width==report.width&&image.height==report.height,"Screenshot dimensions "+name);
                File.WriteAllBytes(Path.Combine(SkinEntranceReview.Output,name+".png"),image.EncodeToPNG());
                report.screenshots.Add(name+".png");
            }finally{Destroy(image);}
        }
        bool EffectHasPixels(){
            var texture=lobby.ReviewEntranceTexture;
            if(texture==null)return false;
            var previous=RenderTexture.active;
            var format=texture.format==RenderTextureFormat.ARGBHalf?TextureFormat.RGBAHalf:TextureFormat.RGBA32;
            var readback=new Texture2D(texture.width,texture.height,format,false);
            try{
                RenderTexture.active=texture;
                readback.ReadPixels(new Rect(0,0,texture.width,texture.height),0,0);
                return readback.GetPixels32().Any(p=>p.r>8||p.g>8||p.b>8||p.a>8);
            }finally{RenderTexture.active=previous;Destroy(readback);}
        }
        IEnumerator Reboot(string name,int skin,bool dynamic,bool body,bool entrance,string url=null){
            var previous=SceneManager.GetActiveScene();
            var empty=SceneManager.CreateScene("Entrance restart");
            SceneManager.SetActiveScene(empty);
            yield return SceneManager.UnloadSceneAsync(previous);
            CharacterPackService.ResetForReview();
            WardrobePackService.ResetForReview();
            AssetBundle.UnloadAllAssetBundles(true);
            SkinEntranceReview.PrepareClient(name,skin,dynamic,body,entrance);
            EditorSceneManager.LoadSceneInPlayMode(SkinEntranceReview.Scene,new LoadSceneParameters(LoadSceneMode.Single));
            if(url!=null&&CharacterPackService.Instance!=null)CharacterPackService.Instance.OverrideEntranceUrl=_=>url;
            yield return null;
            Attach();
            if(url!=null)service.OverrideEntranceUrl=_=>url;
        }
        string AttachmentPath=>CharacterPackService.EntrancePath(pack);
        void CheckReceipt(){
            Check(File.Exists(AttachmentPath+".ok")&&File.ReadAllText(AttachmentPath+".ok")==pack.entrance.sha256,"Attachment receipt contains expected SHA-256");
            Check(CharacterPackService.HashFile(AttachmentPath)==pack.entrance.sha256,"Installed attachment bytes match catalog");
            Check(!File.Exists(AttachmentPath+".part"),"Completed download removes the partial");
        }
        IEnumerator FirstGreeting(){
            yield return Until(()=>!lobby.StartupCovered,"Startup cover did not finish");
            yield return new WaitForEndOfFrame();
            Check(lobby.ReviewGreetingStarts==1&&Mathf.Abs(lobby.ReviewGreetingAge)<.001f,"Greeting starts on the first uncovered repaint");
            var track=lobby.ReviewEntranceTrack(SkinEntranceReview.Skin);
            Check(track?.Animation.Name=="greeting"&&track.TrackTime==0&&track.MixingFrom==null&&track.MixDuration==0,"Spine greeting at frame zero with no idle mix");
            Check(Mathf.Abs(lobby.ReviewGreetingDuration-4.7f)<.02f,"Original greeting lasts 4.700 seconds");
            Check(lobby.ReviewEntranceEffectFrames>0,"EffectRoot rendered on the same repaint");
            Check(lobby.ReviewLoadedEntrance!=null,"Product bundle loader returned SkinEntranceAsset");
            Check(lobby.ReviewEntranceSounds==1,"Frame-zero Spine event dispatched the original greeting clip once");
            Shot("greeting-0.0");
            float start=lobby.DesignPreviewClock;
            bool effectPixels=false;
            for(int frame=1;frame<=294;frame++){
                float time=frame/60f;
                lobby.DesignPreviewClock=start+time;
                yield return null;
                bool regular=(frame<=180&&frame%12==0)||frame==282||frame==294;
                bool dense=frame>=72&&frame<=102;
                if(regular||dense){
                    yield return new WaitForEndOfFrame();
                    if(regular)Shot("greeting-"+time.ToString(frame<=180?"0.0":"0.00",CultureInfo.InvariantCulture));
                    if(dense)Shot("dense-"+time.ToString("0.000",CultureInfo.InvariantCulture));
                    if(frame>=12&&frame<=108&&!effectPixels)effectPixels=EffectHasPixels();
                }
            }
            Check(effectPixels,"EffectRoot produces visible pixels during the reveal");
            Check(lobby.ReviewEntranceTrack(SkinEntranceReview.Skin)?.Animation.Name=="idle","Spine returned to idle after greeting");
            Check(lobby.ReviewGreetingStarts==1&&lobby.ReviewEntranceSounds==1,"Entrance and greeting sound do not repeat during idle");
        }
        IEnumerator CheckRepair(string scenario,Func<long> freeBytes){
            bool queried=false;
            CharacterPackService.ReviewEntranceFreeBytes=path=>{
                queried=Directory.Exists(path)&&CharacterPackService.Instance.EntrancePending(SkinEntranceReview.Key)&&
                    CharacterResourceUi.ReviewResourceState(SkinEntranceReview.Key)=="进场附件下载中";
                return freeBytes();
            };
            yield return Reboot(scenario,SkinEntranceReview.Skin,true,true,false,new Uri(SkinEntranceReview.Attachment).AbsoluteUri);
            yield return Until(()=>service.ReviewEntranceScanDone,"Automatic attachment transfer timed out",60);
            CharacterPackService.ReviewEntranceFreeBytes=null;
            Check(queried,"Existing writable destination queried while the resource row and loader see a pending download");
            Check(service.ReviewEntranceRepairAttempts==1&&!service.Busy,"Startup schedules a single background transfer");
            CheckReceipt();
            yield return Until(()=>lobby.ReviewEntranceSounds==1&&lobby.ReviewEntranceTexture!=null,
                "Repaired attachment did not dispatch sound and render during this launch");
            yield return Until(EffectHasPixels,"Downloaded attachment never drew nontransparent EffectRoot pixels");
            Check(CharacterPackService.RespectPreviewAvailability&&lobby.ReviewLoadedEntrance!=null,
                "Repaired attachment reached the production lobby loader with AssetDatabase bypass disabled");
            Check(CharacterResourceUi.ReviewResourceState(pack.key)=="已安装","Successful repair clears the resource-row attachment warning");
        }
        IEnumerator CheckLateRepair(){
            bool release=false;
            IEnumerator Hold(){while(!release)yield return null;}
            CharacterPackService.ReviewEntranceBeforeDownload=Hold;
            yield return Reboot("late-repair",SkinEntranceReview.Skin,true,true,false,new Uri(SkinEntranceReview.Attachment).AbsoluteUri);
            yield return Until(()=>lobby.ReviewGreetingStarts==1,"Pending attachment prevented the lobby from ever starting greeting");
            Check(service.EntrancePending(pack.key)&&lobby.ReviewLoadedEntrance==null,"Lobby starts the Spine greeting after its wait budget");
            release=true;
            yield return Until(()=>service.ReviewEntranceScanDone,"Late attachment did not finish transferring",60);
            CharacterPackService.ReviewEntranceBeforeDownload=null;
            CheckReceipt();
            yield return new WaitForEndOfFrame();
            Check(lobby.ReviewEntranceEffectFrames==0&&lobby.ReviewEntranceSounds==0,"Late transfer does not insert an effect or sound into an active greeting");
        }
        IEnumerator Run(){
            Attach();
            yield return FirstGreeting();
            var verified=(HashSet<string>)typeof(CharacterPackService).GetField("entranceVerified",BindingFlags.Instance|BindingFlags.NonPublic)
                .GetValue(service);
            verified.Remove(pack.key);
            service.Download(pack.key);
            yield return Until(()=>!service.Busy,"Same-process attachment replacement timed out",60);
            Check(string.IsNullOrEmpty(service.Error),"Replacement validates even when this lobby loaded the old attachment");
            CheckReceipt();

            yield return CheckRepair("unauthorized",()=>throw new UnauthorizedAccessException("simulated Android free-space query"));
            yield return CheckRepair("automatic",()=>0);
            yield return CheckLateRepair();
            yield return Reboot("automatic",SkinEntranceReview.Skin,true,false,false);
            yield return Until(()=>lobby.ReviewEntranceEffectFrames>0,"Repaired attachment did not load next launch");
            Check(service.ReviewEntranceRepairAttempts==0,"Next launch uses existing repaired attachment");
            string installedAttachment=AttachmentPath;
            yield return Reboot("static",40013101,true,true,true);
            yield return Until(()=>!lobby.StartupCovered,"Static home startup");
            yield return new WaitForEndOfFrame();
            Check(lobby.ReviewGreetingStarts==0&&lobby.ReviewEntranceEffectFrames==0,"Static outfit uses the normal lobby portrait");
            Shot("static-skin");

            var corrupt=Path.Combine(SkinEntranceReview.Isolation,"corrupt.bundle");
            File.Copy(SkinEntranceReview.Attachment,corrupt,true);
            using(var file=File.Open(corrupt,FileMode.Open,FileAccess.ReadWrite)){
                file.Position=file.Length-1;
                int last=file.ReadByte();
                file.Position--;
                file.WriteByte((byte)(last^1));
            }
            // Same size and the former receipt survive. The startup full hash
            // needs to catch this independently of the receipt check.
            File.Copy(corrupt,installedAttachment,true);
            yield return Reboot("automatic",SkinEntranceReview.Skin,true,false,false,new Uri(corrupt).AbsoluteUri);
            yield return Until(()=>service.ReviewEntranceScanDone,"Corrupt attachment check timed out",60);
            Check(service.ReviewEntranceRepairAttempts==1&&!service.EntranceVerified(pack.key)&&CharacterPackService.Installed(pack.key),"Bad digest leaves the role installed");
            Check(!File.Exists(AttachmentPath+".part"),"Bad download digest discards corrupt partial");
            Check(!File.Exists(AttachmentPath+".ok"),"Invalid attachment receipt is removed");
            Check(!File.Exists(AttachmentPath),"Corrupt final attachment is removed");

            yield return Reboot("automatic",SkinEntranceReview.Skin,true,false,false,new Uri(Path.Combine(SkinEntranceReview.Isolation,"missing.bundle")).AbsoluteUri);
            yield return Until(()=>service.ReviewEntranceScanDone,"Failed transport did not complete",60);
            Check(service.ReviewEntranceRepairAttempts==1&&CharacterPackService.Installed(pack.key),"Transfer failure leaves the role installed and schedules on the next launch");
            Check(CharacterResourceUi.ReviewResourceState(pack.key).StartsWith("进场附件失败：")&&service.EntranceRetry(pack.key),
                "Failed background repair exposes its reason and a manual retry");
            string diagnostic=Path.Combine(SkinEntranceReview.Isolation,"skin-entrance-failures.jsonl");
            string failureLine=File.ReadLines(diagnostic).Last();
            Check(failureLine.Contains("\"key\":\"youbeier\"")&&failureLine.Contains("\"version\":1")&&failureLine.Contains("\"stage\":\"下载进场附件\"")
                &&failureLine.Contains("\"error\":")&&failureLine.Contains("\"time\":")&&!failureLine.Contains("missing.bundle"),
                "Failure diagnostics include version, stage, reason and time without exposing the source path");
            service.OverrideEntranceUrl=_=>new Uri(SkinEntranceReview.Attachment).AbsoluteUri;
            var resourceUi=CharacterResourceUi.Current;
            resourceUi.Open(pack.key);
            yield return new WaitForEndOfFrame();
            Check(resourceUi.Targets.ContainsKey("resource-entrance-"+pack.key),"The resource row shows a retry button");
            Shot("resource-entrance-failure");
            resourceUi.ReviewPress="resource-entrance-"+pack.key;
            yield return Until(()=>resourceUi.Targets.ContainsKey("resource-prompt-download"),"Retry did not open the download prompt");
            resourceUi.ReviewPress="resource-prompt-download";
            yield return Until(()=>service.Busy||service.EntranceVerified(pack.key),"Resource retry did not start");
            yield return Until(()=>!service.Busy,"Manual repair after transfer failure timed out",60);
            resourceUi.Close();
            CheckReceipt();
            Check(CharacterResourceUi.ReviewResourceState(pack.key)=="已安装","Manual attachment retry restores the resource row");
            yield return Reboot("retry-on-restart",SkinEntranceReview.Skin,true,true,false);
            yield return Until(()=>service.ReviewEntranceScanDone,"Retry after transfer failure did not complete",60);
            Check(service.ReviewEntranceRepairAttempts==1,"Next launch retries once");
            CheckReceipt();

            yield return Reboot("disabled",SkinEntranceReview.Skin,false,true,true);
            yield return Until(()=>!lobby.StartupCovered,"Dynamic-off startup");
            yield return new WaitForEndOfFrame();
            Check(lobby.ReviewGreetingStarts==0&&lobby.ReviewEntranceTrack(SkinEntranceReview.Skin)==null&&lobby.ReviewEntranceEffectFrames==0,"Dynamic-off shows no Spine track or EffectRoot");
            Shot("dynamic-off");

            yield return Reboot("foreground",40013101,false,false,false);
            service.OverrideUrl=_=>SkinEntranceReview.BodyUrl;
            service.Download(pack.key);
            Check(service.Busy,"One foreground job starts for role and attachment");
            yield return Until(()=>!service.Busy,"Foreground installation timed out",60);
            Check(CharacterPackService.Installed(pack.key)&&string.IsNullOrEmpty(service.Error),"Foreground job installs the character body");
            CheckReceipt();
            Check(CharacterPackService.Delete(pack.key,out _)&&!File.Exists(AttachmentPath)&&!File.Exists(AttachmentPath+".ok"),"Deleting the character also deletes the attachment and receipt");
            SkinEntranceReview.InstallReviewBody(pack);
            CharacterPackService.RefreshInstalledCache();
            Check(CharacterResourceUi.ReviewResourceState(pack.key)=="进场附件待下载","Installed body awaiting attachment shows the waiting status");
        }
        IEnumerator Start(){
            DontDestroyOnLoad(gameObject);
            AppPreferences.Load();
            AppPreferences.Muted[0]=AppPreferences.Muted[2]=false;
            AppPreferences.Volume[0]=1;AppPreferences.Volume[2]=.5f;
            AudioListener.volume=0;
            var size=SkinEntranceReview.Size;
            report.width=size.x;report.height=size.y;
            var stack=new Stack<IEnumerator>();
            stack.Push(Run());
            while(stack.Count>0){
                object next;
                try{
                    var work=stack.Peek();
                    if(!work.MoveNext()){stack.Pop();continue;}
                    next=work.Current;
                    if(next is IEnumerator child){stack.Push(child);continue;}
                }catch(Exception error){
                    File.WriteAllText(Path.Combine(SkinEntranceReview.Output,"failed.txt"),error.ToString());
                    Finish(1);
                    yield break;
                }
                yield return next;
            }
            Finish(0);
        }
        void Finish(int code){
            File.WriteAllText(Path.Combine(SkinEntranceReview.Output,"report.json"),JsonUtility.ToJson(report,true));
            EditorApplication.Exit(code);
        }
    }
}
