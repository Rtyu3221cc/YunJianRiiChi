using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace YunJian.Riichi.Editor {
    [InitializeOnLoad] public static class SkinCelebrateReview {
        const string Session="SkinCelebrateReview";
        internal static string Output=>SkinEntranceReview.Output;
        internal static string Repo=>Environment.GetEnvironmentVariable("YUNJIAN_SKIN_ENTRANCE_REPO")
            ??throw new InvalidOperationException("Set YUNJIAN_SKIN_ENTRANCE_REPO.");
        static string Work=>Path.Combine(Repo,"build/skin-entrance");
        static string Candidate=>Path.Combine(Work,"candidate-v2");
        internal static bool All=>SessionState.GetBool(Session+"All",false);

        static SkinCelebrateReview(){
            EditorApplication.update+=()=>{
                if(!EditorApplication.isPlaying||!SessionState.GetBool(Session,false))return;
                var client=UnityEngine.Object.FindAnyObjectByType<RiichiClient>();
                if(client==null)return;
                SessionState.SetBool(Session,false);
                client.gameObject.AddComponent<SkinCelebrateCapture>();
            };
        }
        public static void Run()=>Enter(false);
        public static void RunAllEffects()=>Enter(true);
        static void Enter(bool all){
            try{
                Directory.CreateDirectory(Output);
                string failure=Path.Combine(Output,"failed.txt");
                if(File.Exists(failure))File.Delete(failure);
                SkinEntranceReview.ConfigureGameView(SkinEntranceReview.Size);
                EditorSceneManager.OpenScene(SkinEntranceReview.Scene);
                SessionState.SetString(Session+"Id",Guid.NewGuid().ToString("N"));
                SessionState.SetBool(Session+"All",all);
                SessionState.SetBool(Session,true);
                EditorApplication.isPlaying=true;
            }catch(Exception ex){Fail(ex);}
        }
        internal static void Fail(Exception ex){
            File.WriteAllText(Path.Combine(Output,"failed.txt"),ex.ToString());
            Debug.LogException(ex);EditorApplication.Exit(1);
        }
        static void Install(string source,string destination,long bytes,string digest){
            if(new FileInfo(source).Length!=bytes||CharacterPackService.HashFile(source)!=digest)
                throw new InvalidDataException("Review bundle differs from its catalog: "+source);
            Directory.CreateDirectory(Path.GetDirectoryName(destination));
            File.Copy(source,destination,true);File.WriteAllText(destination+".ok",digest);
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Bootstrap(){
            if(!SessionState.GetBool(Session,false))return;
            try{
                string local=SkinEntranceReview.ClientPath("result",SessionState.GetString(Session+"Id",""));
                CharacterPackService.ReviewEntranceLogDirectory=local;
                PlayerRecord.PreviewOnly=CharacterRoster.PreviewOnly=true;
                CharacterPackService.RootOverride=Path.Combine(local,"characters");
                CharacterPackService.RespectPreviewAvailability=!All;
                WardrobeSelection.BeginPreview();
                WardrobePackService.RootOverride=Path.Combine(local,"wardrobes");
                WardrobePackService.RespectPreviewAvailability=true;
                var catalog=JsonUtility.FromJson<CharacterPackCatalog>(Resources.Load<TextAsset>(
                    "Majsoul/CharacterDirectory/packs-windows").text);
                var attachments=catalog.packs.ToDictionary(row=>row.key,row=>row.entrance);
                foreach(var row in catalog.packs)row.entrance=null;
                if(!All){
                    var candidate=JsonUtility.FromJson<CharacterPackCatalog>(File.ReadAllText(Path.Combine(Candidate,"packs-windows.json")));
                    foreach(string key in new[]{"youbeier","ailisha"}){
                        var row=catalog.packs.Single(p=>p.key==key);
                        string body=Path.Combine(Repo,key=="youbeier"?"build/rank-stick-r10/characters/windows":"build/character-resources-all/windows",row.file);
                        Install(body,CharacterPackService.FilePath(row),row.bytes,row.sha256);
                        row.entrance=key=="youbeier"?attachments[key]:candidate.packs.Single(p=>p.key==key).entrance;
                        var attachment=row.entrance;
                        if(attachment.version!=(key=="youbeier"?1:2))throw new InvalidDataException("Unexpected review attachment version for "+key);
                        string root=key=="youbeier"?Work:Candidate;
                        Install(Path.Combine(root,"windows",attachment.file),CharacterPackService.EntrancePath(row),attachment.bytes,attachment.sha256);
                    }
                }
                CharacterPackService.ReviewCatalogJson=JsonUtility.ToJson(catalog);
                CharacterRoster.BeginPreview();
                CharacterPackService.MarkStartupSeen();
                AppPreferences.SetInset(0);
                foreach(int channel in new[]{0,2,4}){
                    AppPreferences.Muted[channel]=false;
                    AppPreferences.SetVolume(channel,.5f);
                }
            }catch(Exception ex){Fail(ex);}
        }
    }

    public sealed class SkinCelebrateCapture : MonoBehaviour {
        [Serializable] sealed class AnimationInfo {public int durationMs;public int[] eventMs;}
        [Serializable] sealed class Track {public AnimationInfo celebrate,celebrate_idle;}
        [Serializable] sealed class Skin {
            public int skin,celebrateDelay;public string key;public bool effectRoot;
            public string[] effectRootStates;public Track[] tracks;
        }
        [Serializable] sealed class Inventory {public Skin[] skins;}
        [Serializable] sealed class Frame {
            public float at,startedAt,soundAt,voiceAt;
            public int seat,skin,soundEvents;
            public bool rankPage,hasEffectRoot,voicePlayed;
            public string character,animator,voice,screen;
            public string[] spine;
            public float[] trackTime;
        }
        [Serializable] sealed class Case {public string name;public bool passed;public List<Frame> frames=new List<Frame>();}
        [Serializable] sealed class Report {public int width,height;public List<Case> cases=new List<Case>();}
        readonly Report report=new Report();
        RiichiClient client;
        ResultPresentation display;
        SettlementAudio audio;
        GameAudio gameAudio;
        int sequence;

        static void Check(bool condition,string message){if(!condition)throw new InvalidOperationException(message);}
        RoomView Fixture(int players,int top,string key,int skin,bool spectator){
            const int viewer=0;
            var ranks=Enumerable.Range(0,players).OrderBy(seat=>seat!=top).ToArray();
            var scores=Enumerable.Range(0,players).Select(i=>i==0?(players==3?76000:55000):15000-i*1000).ToArray();
            return new RoomView {
                audioRoom="skin-celebrate",phase="result",matchSeq=++sequence,handSeq=1,rounds=2,round=players*2-1,
                n=players,you=viewer,host=!spectator,spectator=spectator,
                players=Enumerable.Range(0,players).Select(seat=>new PlayerView {
                    name="Player "+(seat+1),character=seat==top?key:"yiji",skin=seat==top?skin:400101,
                    score=scores[Array.IndexOf(ranks,seat)],wind=seat,count=13,online=true
                }).ToArray(),
                indicators=new[]{"p4"},hand=spectator?Array.Empty<string>():new[]{"m1","m9","p2","p3","p4","p6","p7","s2","s3","s4","s6","z1","z1"},
                result=new ResultView {title="流局",draw=true,matchOver=true,delta=new int[players],
                    details=Array.Empty<WinDetail>(),standings=ranks.Select((seat,rank)=>new StandingView {
                        seat=seat,place=rank+1,score=scores[rank]
                    }).ToArray(),rules=new ResultRules{category="friend",n=players,rounds=2,start=players==3?35000:25000}}
            };
        }
        static IEnumerator Until(Func<bool> condition,string message){
            float deadline=Time.realtimeSinceStartup+30;
            while(!condition()){
                Check(Time.realtimeSinceStartup<deadline,message);
                yield return null;
            }
        }
        Frame Inspect(RoomView view,float time,string screenshot)=>new Frame {
            at=time,seat=display.ReviewFinalSeat,skin=display.ReviewFinalSkin,
            character=view.players[display.ReviewFinalSeat].character,spine=display.ReviewFinalTracks.Select(t=>t?.Animation.Name??"").ToArray(),
            trackTime=display.ReviewFinalTracks.Select(t=>t?.TrackTime??-1).ToArray(),
            animator=display.ReviewCelebrateAnimator,startedAt=display.ReviewCelebrateStart,hasEffectRoot=display.ReviewCelebrateVisual,
            soundEvents=display.ReviewCelebrateSounds,soundAt=display.ReviewCelebrateSoundAt,voiceAt=audio.ReviewTopVoiceAt,
            voice=audio.ReviewTopVoiceKey,voicePlayed=audio.ReviewTopVoicePlayed,rankPage=display.ShowingRank,screen=screenshot
        };
        void Screenshot(string folder,string file){
            var image=ScreenCapture.CaptureScreenshotAsTexture();
            try{
                Check(image.width==report.width&&image.height==report.height,"Unexpected Game view size");
                File.WriteAllBytes(Path.Combine(folder,file),image.EncodeToPNG());
            }finally{Destroy(image);}
        }

        IEnumerator CaptureCase(string name,Skin skin,int players,int top,bool dynamic=true,bool spectator=false,bool rank=false,
            bool overview=false,int fallback=0){
            var row=new Case{name=name};report.cases.Add(row);
            var fixture=Fixture(players,top,skin.key,skin.skin,spectator);
            AppPreferences.SetDynamicOutfits(dynamic);
            audio.Reset();
            if(spectator)client.ShowValidationSpectatorFixture(fixture);else client.ShowValidationFixture(fixture);
            display.Observe(fixture);
            display.Freeze=true;display.FrozenAge=0;
            bool animate=dynamic&&skin.tracks?.Length>0&&fallback==0;
            bool celebrate=animate&&!spectator;
            if(animate)yield return Until(()=>display.ReviewCelebrateReady,name+" skeleton or attachment preload did not finish");
            if(rank)Check(PlayerRecord.Record(fixture)!=null,"Rank fixture did not generate a rank change");
            display.FrozenAge=ResultPresentation.ScoreEnd(players)+.1f;
            display.Advance(fixture);
            Check(display.ShowingFinal,name+" did not enter final settlement");
            string folder=Path.Combine(SkinCelebrateReview.Output,name);Directory.CreateDirectory(folder);
            float voiceAt=1.3f+.8f*players,celebrateAt=skin.celebrateDelay==1?voiceAt:0;
            int startFrame=Mathf.RoundToInt(celebrateAt*60);
            float duration=animate?skin.tracks.Max(track=>(track.celebrate?.durationMs??0)/1000f):0;
            // Cover one full celebrate_idle loop: the end screen usually sits in it.
            float idle=animate?skin.tracks.Max(track=>(track.celebrate_idle?.durationMs??0)/1000f):0;
            int last=overview?startFrame+132:Mathf.CeilToInt(Mathf.Max(5,celebrate?celebrateAt+duration+idle+.6f:0)*5)*12;
            const int rankFrame=6*60;
            for(int frame=0;frame<=last;frame++){
                if(rank&&frame==rankFrame)display.ReviewEnterRank(fixture);
                display.FrozenAge=(float)(rank&&frame>=rankFrame?frame-rankFrame:frame)/60;
                audio.Tick(fixture,display,true,gameAudio,validation:true);
                yield return new WaitForEndOfFrame();
                if(overview?frame!=0&&frame!=startFrame+48&&frame!=last:frame%12!=0)continue;
                string file=(frame/60f).ToString("0.00",System.Globalization.CultureInfo.InvariantCulture)+".png";
                Screenshot(folder,file);
                var sample=Inspect(fixture,frame/60f,file);row.frames.Add(sample);
                Check(sample.seat==top&&sample.skin==(fallback==0?skin.skin:fallback),name+" wrong character or skin");
                if(!animate)Check(sample.spine.Length==0&&!sample.hasEffectRoot,name+" expected a static picture");
                if(!celebrate||frame<startFrame)Check(!sample.spine.Any(a=>a.StartsWith("celebrate",StringComparison.Ordinal))&&sample.soundEvents==0,
                    name+" played a celebration before it was allowed");
            }
            if(celebrate){
                Check(row.frames.Any(f=>f.spine.Contains("celebrate")),name+" did not play celebrate");
                Check(row.frames.Last().startedAt>=celebrateAt-.02f&&row.frames.Last().startedAt<=celebrateAt+.04f,name+" celebration start is out of time");
                Check(!skin.effectRoot||row.frames.Any(f=>f.hasEffectRoot),name+" missing EffectRoot");
                if(skin.effectRootStates?.Contains("celebrate")==true)
                    Check(row.frames.Any(f=>f.spine.Contains("celebrate")&&f.animator=="celebrate"),name+" missing Animator celebrate state");
                // When another player wins, the rank page swaps to the local skin
                // before the winner's celebrate track ends; self-first-and-rank
                // covers the idle loop on that page.
                if(!overview&&!(rank&&top!=0)){
                    var lastFrame=row.frames.Last();
                    Check(lastFrame.spine.Contains("celebrate_idle"),name+" did not enter celebrate_idle");
                    if(skin.effectRootStates?.Contains("celebrate")==true)
                        Check(lastFrame.animator=="celebrate",name+" dropped the celebrate state in the idle loop");
                    Check(lastFrame.soundEvents>0,name+" did not dispatch an installed event clip");
                    if(skin.tracks.Sum(track=>track.celebrate?.eventMs?.Length??0)==1)
                        Check(lastFrame.soundEvents==1&&Mathf.Abs(lastFrame.soundAt-celebrateAt)<.04f,name+" event at track start was missing or repeated");
                }
            }
            if(!overview){
                var end=row.frames.Last();
                if(spectator)Check(end.voiceAt<0&&end.voice==null,name+" played a voice in spectator mode");
                else Check(end.voiceAt>=voiceAt-.001f&&end.voiceAt<=voiceAt+.034f&&end.voicePlayed,name+" first-place voice timing/playback failed");
                // UI_GameEnd:_closeRankList keeps the winner's timeline only when the
                // winner is this player; otherwise it swaps to the local skin at 0.3 s.
                if(rank&&top==0)Check(row.frames.Any(f=>f.rankPage&&f.spine.Any(a=>a.StartsWith("celebrate",StringComparison.Ordinal))),name+" rank page did not continue the same track");
                if(rank&&top!=0)Check(row.frames.Any(f=>f.rankPage)&&row.frames.Where(f=>f.rankPage&&f.at>=rankFrame/60f+.3f).All(f=>f.spine.Length==0&&!f.hasEffectRoot),
                    name+" rank page kept the other winner instead of the local player's skin");
            }
            display.Reset();
            Check(!display.ReviewCelebrateVisual&&display.ReviewFinalTracks.Length==0,name+" retained an effect or track after leaving");
            row.passed=true;
        }

        IEnumerator Run(){
            client=GetComponent<RiichiClient>();client.SessionPreviewOnly=true;
            display=client.ValidationResult;audio=GetComponent<SettlementAudio>();gameAudio=GetComponent<GameAudio>();
            report.width=SkinEntranceReview.Size.x;report.height=SkinEntranceReview.Size.y;
            var inventory=JsonUtility.FromJson<Inventory>(File.ReadAllText(Path.Combine(SkinCelebrateReview.Repo,
                "docs/reference/skin-entrance/celebrate-inventory.json"))).skins;
            Skin Find(int id)=>inventory.Single(row=>row.skin==id);
            yield return Until(()=>Screen.width==report.width&&Screen.height==report.height,"Game view resize did not finish");
            if(SkinCelebrateReview.All){
                var effects=inventory.Where(row=>row.effectRoot).ToArray();
                Check(effects.Length==28,"Expected 28 EffectRoot fixtures");
                // A long single editor session can exhaust integrated-GPU memory;
                // YUNJIAN_SKIN_CELEBRATE_FROM resumes the overview in a fresh process.
                int.TryParse(Environment.GetEnvironmentVariable("YUNJIAN_SKIN_CELEBRATE_FROM"),out int from);
                foreach(var row in effects.Skip(from))yield return CaptureCase(row.skin.ToString(),row,4,0,overview:true);
                ContactSheet();
            }else{
                yield return Until(()=>CharacterPackService.Instance.ReviewEntranceScanDone,"Local attachment verification did not finish");
                var ubel=Find(40013103);
                yield return CaptureCase("ubel-four-v1",ubel,4,0);
                yield return CaptureCase("ubel-three-v1",ubel,3,0);
                yield return CaptureCase("self-first-and-rank",ubel,4,0,rank:true);
                yield return CaptureCase("other-first-and-rank",ubel,4,1,rank:true);
                yield return CaptureCase("delayed-v2",Find(403206),3,0);
                yield return CaptureCase("static-skin",new Skin{skin=400101,key="yiji"},4,0);
                yield return CaptureCase("dynamic-off",ubel,4,0,dynamic:false);
                yield return CaptureCase("not-installed",Find(40012803),4,1,fallback:400101);
                yield return CaptureCase("spectator-final",ubel,3,1,spectator:true);
            }
        }

        void ContactSheet(){
            const int columns=4,tileWidth=320;
            int tileHeight=report.height*tileWidth/report.width,rows=(report.cases.Count+columns-1)/columns;
            var target=RenderTexture.GetTemporary(columns*tileWidth,rows*tileHeight,0,RenderTextureFormat.ARGB32);
            var previous=RenderTexture.active;
            var source=new Texture2D(2,2);
            var sheet=new Texture2D(target.width,target.height,TextureFormat.RGB24,false);
            try{
                RenderTexture.active=target;GL.PushMatrix();
                try{
                    GL.LoadPixelMatrix(0,target.width,target.height,0);GL.Clear(true,true,Color.black);
                    for(int i=0;i<report.cases.Count;i++){
                        var row=report.cases[i];
                        source.LoadImage(File.ReadAllBytes(Path.Combine(SkinCelebrateReview.Output,row.name,row.frames[1].screen)));
                        Graphics.DrawTexture(new Rect(i%columns*tileWidth,i/columns*tileHeight,tileWidth,tileHeight),source);
                    }
                }finally{GL.PopMatrix();}
                sheet.ReadPixels(new Rect(0,0,target.width,target.height),0,0);sheet.Apply();
                File.WriteAllBytes(Path.Combine(SkinCelebrateReview.Output,"contact-sheet.png"),sheet.EncodeToPNG());
            }finally{
                RenderTexture.active=previous;RenderTexture.ReleaseTemporary(target);Destroy(source);Destroy(sheet);
            }
        }

        IEnumerator Start(){
            Application.runInBackground=true;
            var work=new Stack<IEnumerator>();work.Push(Run());
            Exception failure=null;
            while(work.Count>0){
                object item;
                try{
                    var step=work.Peek();if(!step.MoveNext()){work.Pop();continue;}
                    item=step.Current;
                    if(item is IEnumerator child){work.Push(child);continue;}
                }catch(Exception ex){failure=ex;break;}
                yield return item;
            }
            File.WriteAllText(Path.Combine(SkinCelebrateReview.Output,"report.json"),JsonUtility.ToJson(report,true));
            if(failure!=null){SkinCelebrateReview.Fail(failure);yield break;}
            EditorApplication.Exit(0);
        }
    }
}
