using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;

namespace YunJian.Riichi.Editor {
    [InitializeOnLoad] public static class SkinPreviewReview {
        const string Session="SkinPreviewReview";
        internal static string Mode=>SessionState.GetString(Session+"Mode","");
        internal static string Output=>SkinEntranceReview.Output;
        static string Repo=>Environment.GetEnvironmentVariable("YUNJIAN_SKIN_ENTRANCE_REPO")
            ??throw new InvalidOperationException("Set YUNJIAN_SKIN_ENTRANCE_REPO.");
        [Serializable] internal sealed class Outfit {public int skin;public string key;public bool effectRoot;}
        [Serializable] sealed class Inventory {public Outfit[] skins;}
        internal static readonly Outfit[] LoadingFraming={
            new Outfit{key="yuanbanlin",skin=40010903,effectRoot=true},
            new Outfit{key="fuji",skin=403807,effectRoot=true},
            new Outfit{key="qingluan",skin=406704,effectRoot=true},
            new Outfit{key="youbeier",skin=40013103,effectRoot=true},
            new Outfit{key="saber",skin=40011003,effectRoot=true}
        };
        internal static Outfit[] Effects()=>JsonUtility.FromJson<Inventory>(File.ReadAllText(Path.Combine(Repo,
            "docs/reference/skin-entrance/skin-inventory.json"))).skins.Where(s=>s.effectRoot).ToArray();
        static SkinPreviewReview(){
            EditorApplication.update+=()=>{
                if(!EditorApplication.isPlaying||!SessionState.GetBool(Session,false))return;
                var client=Object.FindAnyObjectByType<RiichiClient>();
                if(client==null)return;
                SessionState.SetBool(Session,false);
                client.gameObject.AddComponent<SkinPreviewCapture>();
            };
        }
        public static void Run()=>Enter("preview");
        public static void RunMissing()=>Enter("missing");
        public static void RunAllEffects()=>Enter("overview");
        public static void RunLoadingFraming()=>Enter("loading-framing");
        static void Enter(string mode){
            try{
                Directory.CreateDirectory(Output);
                string failure=Path.Combine(Output,"failed.txt");
                if(File.Exists(failure))File.Delete(failure);
                SkinEntranceReview.ConfigureGameView(SkinEntranceReview.Size);
                EditorSceneManager.OpenScene(SkinEntranceReview.Scene);
                SessionState.SetString(Session+"Mode",mode);
                SessionState.SetString(Session+"Id",Guid.NewGuid().ToString("N"));
                SessionState.SetBool(Session,true);
                EditorApplication.isPlaying=true;
            }catch(Exception error){Fail(error);}
        }
        internal static void Fail(Exception error){
            File.WriteAllText(Path.Combine(Output,"failed.txt"),error.ToString());
            Debug.LogException(error);
            EditorApplication.Exit(1);
        }
        static void Install(string source,string destination,long bytes,string digest){
            if(new FileInfo(source).Length!=bytes||CharacterPackService.HashFile(source)!=digest)
                throw new InvalidDataException("Fixture does not match the resource directory: "+source);
            Directory.CreateDirectory(Path.GetDirectoryName(destination));
            File.Copy(source,destination);
            File.WriteAllText(destination+".ok",digest);
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Bootstrap(){
            if(!SessionState.GetBool(Session,false))return;
            try{
                if(Mode=="loading-framing"){
                    var fixtures=SkinLoadingReview.PrepareClient(Mode,SessionState.GetString(Session+"Id",""));
                    foreach(var pack in fixtures.packs){
                        if(LoadingFraming.Any(item=>item.key==pack.key)){
                            SkinLoadingReview.InstallBody(pack);
                            SkinLoadingReview.InstallEntrance(pack);
                        }else pack.entrance=null;
                    }
                    CharacterPackService.ReviewCatalogJson=JsonUtility.ToJson(fixtures);
                    CharacterRoster.BeginPreview();
                    CharacterPackService.MarkStartupSeen();
                    AppPreferences.SetInset(0);
                    AppPreferences.SetDynamicOutfits(false);
                    AudioListener.volume=0;
                    return;
                }
                string local=SkinEntranceReview.ClientPath(Mode,SessionState.GetString(Session+"Id",""));
                bool all=Mode=="overview";
                PlayerRecord.PreviewOnly=true;
                CharacterPackService.RespectPreviewAvailability=!all;
                CharacterPackService.RootOverride=Path.Combine(local,"characters");
                CharacterPackService.ReviewEntranceLogDirectory=local;
                WardrobePackService.RootOverride=Path.Combine(local,"wardrobe");
                WardrobePackService.RespectPreviewAvailability=true;
                WardrobeSelection.BeginPreview();
                var catalog=JsonUtility.FromJson<CharacterPackCatalog>(Resources.Load<TextAsset>(
                    "Majsoul/CharacterDirectory/packs-windows").text);
                if(all){
                    // This pass uses local imported assets and never starts network repairs.
                    foreach(var pack in catalog.packs)pack.entrance=null;
                }else{
                    foreach(string key in Mode=="missing"?new[]{"youbeier"}:new[]{"youbeier","xiyuansiyiyu"}){
                        var pack=catalog.packs.Single(p=>p.key==key);
                        var folder=key=="youbeier"?"build/rank-stick-r10/characters/windows":"build/character-resources-all/windows";
                        Install(Path.Combine(Repo,folder,pack.file),CharacterPackService.FilePath(pack),pack.bytes,pack.sha256);
                        if(key!="youbeier")continue;
                        string attachment=CharacterPackService.EntrancePath(pack);
                        if(Mode=="missing")pack.entrance.url=new Uri(Path.Combine(local,"missing.bundle")).AbsoluteUri;
                        else Install(SkinEntranceReview.Attachment,attachment,pack.entrance.bytes,pack.entrance.sha256);
                    }
                }
                CharacterPackService.ReviewCatalogJson=JsonUtility.ToJson(catalog);
                CharacterRoster.BeginPreview();
                CharacterPackService.MarkStartupSeen();
                AppPreferences.SetInset(0);
                AppPreferences.SetDynamicOutfits(false);
                foreach(int channel in new[]{0,2}){
                    AppPreferences.Muted[channel]=false;
                    AppPreferences.SetVolume(channel,.5f);
                }
                AudioListener.volume=0;
            }catch(Exception error){Fail(error);}
        }
        public static void MakeOverview(){
            try{
                var effects=Effects();
                if(effects.Length!=28)throw new InvalidDataException("Expected 28 effect outfits");
                const int width=320,columns=4;
                var size=SkinEntranceReview.Size;
                int height=size.y*width/size.x;
                var atlas=RenderTexture.GetTemporary(columns*width,effects.Length*height,0,RenderTextureFormat.ARGB32);
                var previous=RenderTexture.active;
                var source=new Texture2D(2,2);
                var sheet=new Texture2D(atlas.width,atlas.height,TextureFormat.RGB24,false);
                try{
                    RenderTexture.active=atlas;GL.PushMatrix();
                    try{
                        GL.LoadPixelMatrix(0,atlas.width,atlas.height,0);GL.Clear(true,true,Color.black);
                        for(int row=0;row<effects.Length;row++)for(int tab=0;tab<columns;tab++){
                            var path=Path.Combine(Output,effects[row].skin.ToString(),"tab-"+tab+".png");
                            if(!source.LoadImage(File.ReadAllBytes(path)))throw new InvalidDataException(path);
                            Graphics.DrawTexture(new Rect(tab*width,row*height,width,height),source);
                        }
                    }finally{GL.PopMatrix();}
                    sheet.ReadPixels(new Rect(0,0,atlas.width,atlas.height),0,0);sheet.Apply();
                    File.WriteAllBytes(Path.Combine(Output,"contact-sheet.png"),sheet.EncodeToPNG());
                }finally{
                    RenderTexture.active=previous;RenderTexture.ReleaseTemporary(atlas);
                    Object.DestroyImmediate(source);Object.DestroyImmediate(sheet);
                }
                EditorApplication.Exit(0);
            }catch(Exception error){Fail(error);}
        }
    }

    public sealed class SkinPreviewCapture : MonoBehaviour {
        static readonly string[] Animations={"idle","greeting","click","celebrate"};
        [Serializable] sealed class Frame {
            public float at,age;public int cycle;public string screen,effect,animator;
            public bool effectFrame,attachmentMissing;public string[] spine;public float[] trackTime;
        }
        [Serializable] sealed class WardrobeFrame {
            public int skin,cards,loadedCards;
            public bool illustration;
            public Rect equip,preview;
            public string screen;
        }
        [Serializable] sealed class Sound {public string animation;public float at,age;}
        [Serializable] sealed class Tab {
            public int skin,tab;
            public float duration;
            public bool passed;
            public List<Frame> frames=new List<Frame>();
            public List<Sound> sounds=new List<Sound>();
            public List<float> restarts=new List<float>();
        }
        [Serializable] sealed class Framing {
            public int skin;
            public string key,idle,greeting;
            public Rect viewport,subjectInk,allSpineInk,effectEstimate,fitted;
            public float fillsHeight,withEffectsFillsHeight;
        }
        [Serializable] sealed class Report {
            public int width,height;
            public Rect viewport,portrait,fittedContent;
            public List<string> checks=new List<string>();
            public List<Tab> tabs=new List<Tab>();
            public List<WardrobeFrame> wardrobe=new List<WardrobeFrame>();
            public List<Framing> framing=new List<Framing>();
        }
        readonly Report report=new Report();
        LobbyController lobby;
        SkinPreview preview;
        float clock=50;
        static void Check(bool condition,string message){if(!condition)throw new InvalidOperationException(message);}
        IEnumerator Until(Func<bool> condition,string message){
            var deadline=Time.realtimeSinceStartup+45;
            while(!condition()){
                Check(Time.realtimeSinceStartup<deadline,message);
                yield return null;
            }
        }
        void Clock(float time){lobby.DesignPreviewClock=time;}
        string Shot(string folder,string name){
            var path=Path.Combine(SkinPreviewReview.Output,folder,name+".png");
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var screenshot=ScreenCapture.CaptureScreenshotAsTexture();
            try{
                Check(screenshot.width==report.width&&screenshot.height==report.height,"Screen dimensions "+name);
                File.WriteAllBytes(path,screenshot.EncodeToPNG());
            }finally{Destroy(screenshot);}
            return folder+"/"+name+".png";
        }
        IEnumerator Browse(string key,int skin,bool expected,string screenshot=null){
            if(expected&&screenshot!=null)AppPreferences.SetDynamicOutfits(true);
            lobby.PreviewDorm(key,0,"skins");
            lobby.PreviewSkin(Array.FindIndex(CharacterRoster.Find(key).skins,s=>s.id==skin));
            lobby.ReviewSettleDorm();
            yield return new WaitForEndOfFrame();
            Check((lobby.ValidationTarget("skin-preview-open").width>0)==expected,"Preview icon visibility for "+skin);
            if(screenshot==null)yield break;
            bool WardrobeDrawn()=>lobby.ReviewWardrobeSkin==skin&&lobby.ReviewWardrobePortraitReady&&
                lobby.ReviewWardrobePortrait!=null&&lobby.ReviewWardrobeCards>0&&
                lobby.ReviewWardrobeCards==lobby.ReviewWardrobeLoadedCards;
            yield return Until(WardrobeDrawn,"Wardrobe has not drawn all textures for "+skin);
            yield return new WaitForEndOfFrame();
            Check(WardrobeDrawn(),"Wardrobe screenshot requires a drawn illustration and all visible card textures");
            var equip=lobby.ValidationTarget("equip-skin");
            var icon=lobby.ValidationTarget("skin-preview-open");
            Check(equip.width>0,"Equip button is visible");
            if(expected){
                float scale=equip.height/93;
                Check(Mathf.Abs(icon.xMin-equip.xMax-20*scale)<.1f&&
                    Mathf.Abs(icon.center.y-equip.center.y)<.1f&&
                    Mathf.Abs(icon.width-80*scale)<.1f&&Mathf.Abs(icon.height-80*scale)<.1f,
                    "Magnifier is an 80-unit square, 20 units right of equip, and vertically centered");
            }
            report.wardrobe.Add(new WardrobeFrame{skin=skin,illustration=lobby.ReviewWardrobePortrait!=null,
                cards=lobby.ReviewWardrobeCards,loadedCards=lobby.ReviewWardrobeLoadedCards,
                equip=equip,preview=icon,screen=Shot("checks",screenshot)});
            if(expected)AppPreferences.SetDynamicOutfits(false);
        }
        IEnumerator Open(string key,int skin,bool hasAttachment,string wardrobeScreenshot=null){
            int equipped=CharacterRoster.Outfit(key);
            yield return Browse(key,skin,true,wardrobeScreenshot);
            lobby.ValidationPress("skin-preview-open");
            yield return Until(()=>lobby.ReviewSkinPreview!=null,"Preview button did not open the layer");
            preview=lobby.ReviewSkinPreview;
            yield return Until(()=>preview.ReviewTracks.Any(t=>t!=null)&&(!hasAttachment||preview.ReviewHasAttachment),
                "Preview did not load the Spine and expected attachment for "+skin);
            Check(preview.Skin.id==skin&&CharacterRoster.Outfit(key)==equipped,"Preview must use the browsed skin without equipping it");
            Check(!AppPreferences.DynamicOutfits,"Preview did not change global animation settings");
            var close=lobby.ValidationTarget("skin-preview-close");
            var last=lobby.ValidationTarget("skin-preview-tab-3");
            Check(close.yMin>=0&&close.xMax<=Screen.width&&last.yMax<=Screen.height,"Close and tabs are inside the screen");
            var screenView=preview.ReviewScreenViewport;
            Check(close.yMax<=screenView.yMin&&last.yMin>=screenView.yMax,"Preview camera viewport is clear of the title band and tabs");
            var view=preview.ReviewViewport;
            var content=preview.ReviewFittedContent;
            Check(content.width>0&&content.height>0&&
                content.xMin>=view.xMin+23.9f&&content.xMax<=view.xMax-23.9f&&
                content.yMin>=view.yMin+23.9f&&content.yMax<=view.yMax-23.9f&&
                Mathf.Min(Mathf.Abs(view.height-content.height-48),Mathf.Abs(view.width-content.width-48))<.1f,
                "Measured content fits one viewport axis with 24-unit margins");
            if(skin==40013103){
                Check(content.height>=view.height*.9f,"Youbeier fills the vertical viewport");
                report.viewport=view;report.portrait=preview.ReviewPortrait;report.fittedContent=content;
            }
        }
        IEnumerator Close(bool back){
            var target=preview.ReviewEffectTexture;
            var camera=preview.ReviewEffectCamera;
            var sound=preview.ReviewSoundSource;
            if(back)lobby.Back();else lobby.ValidationPress("skin-preview-close");
            yield return Until(()=>lobby.ReviewSkinPreview==null,"Preview did not close");
            yield return null;
            yield return new WaitForEndOfFrame();
            Check((target==null||!target.IsCreated())&&camera==null&&sound==null&&!preview.ReviewBundleOpen,"Preview retained GPU, audio or attachment after close");
            Check(lobby.ValidationTarget("skin-preview-open").width>0,"Close returns to the wardrobe");
            preview=null;
        }
        IEnumerator Capture(int index,string folder,bool effect,bool overview,bool expectSound=false,
            bool alternate=false,bool missing=false,bool fullCycle=true){
            var framing=preview.ReviewPortrait;
            var tab=new Tab{skin=preview.Skin.id,tab=index};
            report.tabs.Add(tab);
            float at=0;
            void RecordSound(string animation,float age)=>tab.sounds.Add(new Sound{animation=animation,at=at,age=age});
            preview.ReviewSound+=RecordSound;
            int starts=preview.ReviewStarts;
            if(index!=preview.Tab){
                lobby.ValidationPress("skin-preview-tab-"+index);
                yield return Until(()=>preview.Tab==index&&preview.ReviewStarts>starts,"Preview tab did not start");
            }
            starts=preview.ReviewStarts;
            float duration=preview.ReviewDuration;
            tab.duration=float.IsInfinity(duration)?0:duration;
            var expected=Animations[index];
            bool sawStart=false,sawEffect=false,sawIdle=false,completedIdle=false,sawAlternate=false;
            int previous=starts;
            int steps=overview?24:index==0||!fullCycle?24:Mathf.CeilToInt((duration+.3f)*20);
            for(int step=0;step<=steps;step++){
                at=step/20f;
                Clock(clock+at);
                yield return new WaitForEndOfFrame();
                Check(preview.ReviewPortrait==framing,"Switching tabs or looping changed the preview framing");
                var tracks=preview.ReviewTracks;
                var names=tracks.Select(t=>t?.Animation.Name??"").ToArray();
                sawStart|=names.Contains(expected);
                sawIdle|=names.Contains(index==3?"celebrate_idle":"idle");
                completedIdle|=tracks.Any(t=>t?.Animation.Name=="celebrate_idle"&&t.TrackTime+.1f>=t.Animation.Duration);
                sawAlternate|=names.Contains("click2");
                sawEffect|=preview.ReviewEffectState==expected;
                if(previous!=preview.ReviewStarts){tab.restarts.Add(at);previous=preview.ReviewStarts;}
                if((overview&&step==steps)||(!overview&&step%4==0)){
                    var name=overview?"tab-"+index:("tab-"+index+"-"+at.ToString("00.0",CultureInfo.InvariantCulture));
                    tab.frames.Add(new Frame{at=at,age=preview.ReviewAge,cycle=previous-starts,
                        spine=names,trackTime=tracks.Select(t=>t?.TrackTime??-1).ToArray(),
                        effect=preview.ReviewEffectState,animator=preview.ReviewAnimator,effectFrame=preview.ReviewEffectFrame,
                        attachmentMissing=preview.AttachmentMissing,screen=Shot(folder,name)});
                }
                yield return null;
            }
            clock+=at;
            preview.ReviewSound-=RecordSound;
            Check(sawStart,"Spine never played "+expected+" for "+tab.skin);
            Check(effect?sawEffect:tab.frames.All(f=>string.IsNullOrEmpty(f.effect)),"EffectRoot state for "+tab.skin+"/"+expected);
            Check(preview.AttachmentMissing==missing,"Attachment warning for "+tab.skin);
            if(!overview&&fullCycle&&index!=0){
                Check(sawIdle&&tab.restarts.Count>0&&Mathf.Abs(tab.restarts[0]-duration)<.16f,"Idle and first replay for "+expected);
                if(index==3)Check(completedIdle,"celebrate_idle did not complete before restarting");
                if(alternate)Check(sawAlternate,"Second interaction did not alternate to click2");
            }
            if(expectSound)Check(tab.sounds.Any(s=>s.animation==expected),"Missing effect sound for "+expected);
            if(effect&&tab.skin==40013103){
                Check(tab.frames.Any(f=>f.animator==expected),"Youbeier EffectRoot Animator did not enter "+expected);
                if(index!=0)Check(tab.frames.Any(f=>f.effectFrame&&f.effect==expected),"Youbeier EffectRoot did not render "+expected);
            }
            if(missing)Check(tab.sounds.Count==0,"An unavailable attachment emitted sound");
            tab.passed=true;
        }
        Touch TouchAt(int id,Vector2 point,TouchPhase phase){
            Rect screen=preview.ReviewScreenViewport,view=preview.ReviewViewport;
            var unit=(point-view.min);
            var top=screen.min+Vector2.Scale(unit,new Vector2(screen.width/view.width,screen.height/view.height));
            return new Touch{fingerId=id,phase=phase,position=new Vector2(top.x,Screen.height-top.y)};
        }
        IEnumerator Gesture(params Touch[] touches){
            preview.ReviewQueueTouches(touches);
            Clock(clock+.04f);
            yield return null;
            yield return new WaitForEndOfFrame();
        }
        void Near(Vector2 actual,Vector2 expected,string message)=>Check(Vector2.Distance(actual,expected)<.2f,message);
        IEnumerator ReviewZoom(){
            var view=preview.ReviewViewport;
            var center=view.center;
            var anchor=center+new Vector2(55,-45);
            var step=new Vector2(60,0);
            var tab=lobby.ValidationTarget("skin-preview-tab-2");
            var close=lobby.ValidationTarget("skin-preview-close");
            Check(preview.ReviewZoom==1&&preview.ReviewPan==Vector2.zero,"New preview starts at 1x");
            Shot("zoom","1x");
            yield return Gesture(TouchAt(10,anchor-step,TouchPhase.Began),TouchAt(12,anchor+step,TouchPhase.Began));
            yield return Gesture(TouchAt(12,anchor+step*2,TouchPhase.Moved),TouchAt(10,anchor-step*2,TouchPhase.Moved));
            Check(Mathf.Abs(preview.ReviewZoom-2)<.01f,"Pinch doubles the zoom even when finger order changes");
            Near(preview.ReviewPan,center-anchor,"Pinch midpoint should remain anchored");
            Shot("zoom","2x");
            var movingCenter=anchor+new Vector2(40,27);
            yield return Gesture(TouchAt(10,movingCenter-step*2,TouchPhase.Moved),TouchAt(12,movingCenter+step*2,TouchPhase.Moved));
            Near(preview.ReviewPan,center-anchor+movingCenter-anchor,"Pinch follows the moving midpoint");
            yield return Gesture();
            var beforeDrag=preview.ReviewPan;
            var drag=new Vector2(-126,87);
            yield return Gesture(TouchAt(15,center,TouchPhase.Began));
            yield return Gesture(TouchAt(15,center+drag,TouchPhase.Moved));
            Near(preview.ReviewPan,beforeDrag+drag,"One finger drags the zoomed illustration");
            Shot("zoom","dragged");
            yield return Gesture(TouchAt(15,center+view.size*3,TouchPhase.Moved));
            var content=preview.ReviewTransformedContent;
            Check(content.Overlaps(view)&&view.Contains(content.center-content.size*.2f),
                "Extreme diagonal drag leaves the interior of the subject inside the view");
            yield return Gesture(TouchAt(15,center+view.size*3,TouchPhase.Ended));
            var panned=preview.ReviewPan;
            var tabTouch=new Touch{fingerId=20,phase=TouchPhase.Began,position=new Vector2(tab.center.x,Screen.height-tab.center.y)};
            yield return Gesture(tabTouch);
            yield return Gesture(TouchAt(20,center+drag,TouchPhase.Moved));
            Near(preview.ReviewPan,panned,"A pointer beginning on the tab bar is never a pan");
            yield return Gesture();
            lobby.ValidationPress("skin-preview-tab-2");
            yield return Until(()=>preview.Tab==2,"Could not select another preview tab");
            yield return new WaitForEndOfFrame();
            Check(Mathf.Abs(preview.ReviewZoom-2)<.01f,"Changing tabs keeps zoom");
            Near(preview.ReviewPan,panned,"Changing tabs keeps pan");
            Check(lobby.ValidationTarget("skin-preview-tab-2")==tab&&lobby.ValidationTarget("skin-preview-close")==close,
                "Tab and close hit rectangles are invariant under zoom and pan");
            for(int tap=0;tap<2;tap++){
                yield return Gesture(TouchAt(18,center,TouchPhase.Began));
                yield return Gesture(TouchAt(18,center,TouchPhase.Ended));
            }
            Check(preview.ReviewZoom==1&&preview.ReviewPan==Vector2.zero,"Double tap resets zoom and pan");
            yield return Gesture(TouchAt(10,center-step,TouchPhase.Began),TouchAt(12,center+step,TouchPhase.Began));
            yield return Gesture(TouchAt(10,center-step*4,TouchPhase.Moved),TouchAt(12,center+step*4,TouchPhase.Moved));
            Check(preview.ReviewZoom==3,"Pinch is capped at 3x");
            yield return Gesture(TouchAt(10,center-step/2,TouchPhase.Moved),TouchAt(12,center+step/2,TouchPhase.Moved));
            Check(preview.ReviewZoom==1&&preview.ReviewPan==Vector2.zero,"Pinch is capped at 1x");
            yield return Gesture(TouchAt(10,center-step,TouchPhase.Moved),TouchAt(12,center+step,TouchPhase.Moved));
            Check(preview.ReviewZoom>1,"Leave the preview zoomed before close");
            report.checks.Add("Pinch uses design coordinates at the actual game size. Anchor, moving midpoint, drag, clamp, tab targets, reset, and zoom limits passed.");
        }
        IEnumerator ReviewLoadingFraming(){
            foreach(var outfit in SkinPreviewReview.LoadingFraming){
                yield return Open(outfit.key,outfit.skin,true);
                yield return new WaitForEndOfFrame();
                var view=preview.ReviewViewport;
                var drawing=preview.ReviewFittedContent;
                var withEffects=preview.ReviewSpineWithEffects;
                float withEffectsScale=Mathf.Min((view.width-48)/withEffects.width,(view.height-48)/withEffects.height);
                var sample=new Framing{skin=outfit.skin,key=outfit.key,viewport=view,fitted=drawing,subjectInk=preview.ReviewSubjectInk,
                    allSpineInk=preview.ReviewAllSpineInk,effectEstimate=withEffects,fillsHeight=drawing.height/view.height,
                    withEffectsFillsHeight=preview.ReviewAllSpineInk.height*withEffectsScale/view.height};
                report.framing.Add(sample);
                Check(sample.fillsHeight>=.7f,"1x subject undersized: "+outfit.skin);
                if(outfit.skin==40010903)Check(sample.fillsHeight>=.9f,"Rin subject and backdrop must fill the vertical viewport at 1x");
                string name=outfit.skin.ToString(CultureInfo.InvariantCulture);
                sample.idle=Shot("framing",name+"-1x-idle");
                // Each outfit starts its greeting on a fresh clock; otherwise later
                // outfits begin at the previous capture time and are shot at age 0.
                clock+=10;Clock(clock);
                lobby.ValidationPress("skin-preview-tab-1");
                yield return Until(()=>preview.Tab==1&&preview.ReviewAge>=0,"Could not start greeting at 1x");
                Clock(clock+1.2f);
                yield return null;yield return new WaitForEndOfFrame();
                Check(Mathf.Abs(preview.ReviewAge-1.2f)<.05f,"Greeting capture must be at 1.2 s, got "+preview.ReviewAge+" for "+outfit.skin);
                sample.greeting=Shot("framing",name+"-1x-greeting");
                if(outfit.skin==40010903)yield return ReviewZoom();
                yield return Close(false);
                if(outfit.skin!=40010903)continue;
                yield return Open(outfit.key,outfit.skin,true);
                Check(preview.ReviewZoom==1&&preview.ReviewPan==Vector2.zero,"Reopening the preview restores 1x");
                yield return Close(false);
            }
        }
        IEnumerator Run(){
            var client=GetComponent<RiichiClient>();client.SessionPreviewOnly=true;
            client.BeginLobbyValidation("skin-preview-review");
            lobby=client.Lobby;
            Clock(clock);
            report.width=SkinEntranceReview.Size.x;report.height=SkinEntranceReview.Size.y;
            yield return Until(()=>Screen.width==report.width&&Screen.height==report.height,"Game view resolution did not settle");
            yield return Until(()=>CharacterPackService.Instance.ReviewEntranceScanDone,"Local attachments did not finish verifying");
            if(SkinPreviewReview.Mode=="loading-framing"){
                yield return ReviewLoadingFraming();
                yield break;
            }
            if(SkinPreviewReview.Mode=="overview"){
                var effects=SkinPreviewReview.Effects();
                Check(effects.Length==28,"Expected 28 effect outfits");
                int.TryParse(Environment.GetEnvironmentVariable("YUNJIAN_SKIN_PREVIEW_FROM"),out int from);
                if(!int.TryParse(Environment.GetEnvironmentVariable("YUNJIAN_SKIN_PREVIEW_COUNT"),out int count))count=effects.Length;
                foreach(var item in effects.Skip(from).Take(count)){
                    yield return Open(item.key,item.skin,true);
                    for(int tab=0;tab<4;tab++)yield return Capture(tab,item.skin.ToString(),true,true);
                    yield return Close(true);
                    yield return Resources.UnloadUnusedAssets();
                }
                yield break;
            }
            yield return Browse("youbeier",40013101,false,"static-no-icon");
            Check(!lobby.ReviewCanPreviewSkin("fulilian",40012803),"Uninstalled dynamic skin must not offer preview");
            report.checks.Add("Static and uninstalled skins do not offer preview.");
            bool missing=SkinPreviewReview.Mode=="missing";
            yield return Open("youbeier",40013103,!missing,"dynamic-with-icon");
            for(int tab=0;tab<4;tab++)
                yield return Capture(tab,"youbeier",!missing,false,expectSound:!missing&&tab>0,missing:missing,fullCycle:!missing);
            yield return Close(false);
            if(!missing){
                yield return Open("xiyuansiyiyu",405202,false);
                yield return Capture(2,"click2-405202",false,false,alternate:true);
                yield return Close(true);
                yield return Open("yiji",400107,true);
                yield return Capture(1,"no-effect-root-400107",false,false,expectSound:true,fullCycle:false);
                yield return Close(true);
            }
            report.checks.Add("Closing releases render targets, cameras, attachment bundles and preview audio.");
            report.checks.Add("Preview leaves equipment and the global dynamic setting unchanged.");
        }
        IEnumerator Start(){
            Application.runInBackground=true;
            var work=new Stack<IEnumerator>();work.Push(Run());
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
            string suffix=SkinPreviewReview.Mode=="overview"?"-"+(Environment.GetEnvironmentVariable("YUNJIAN_SKIN_PREVIEW_FROM")??"0"):"";
            File.WriteAllText(Path.Combine(SkinPreviewReview.Output,"report-"+SkinPreviewReview.Mode+suffix+".json"),JsonUtility.ToJson(report,true));
            if(failure!=null){SkinPreviewReview.Fail(failure);yield break;}
            EditorApplication.Exit(0);
        }
    }
}
