using System;
using System.Linq;
using UnityEngine;

namespace YunJian.Riichi {
    sealed class ResultCelebration : IDisposable {
        [Serializable] sealed class Settings {public int[] delayed;}
        static Settings settings;
        static readonly Rect Portrait=new Rect(-15,80,600,755);
        readonly CharacterIllustration art=new CharacterIllustration();
        readonly SkinEntranceSound sound=new SkinEntranceSound();
        SkinEntranceLoad load;
        SkinEntranceVisual visual;
        int skinId;
        float drawingAge;
        float attachmentDeadline=-1;
        bool attachmentConsidered, attempted;
#if UNITY_EDITOR
        internal int Seat {get;private set;}
        internal int Skin=>skinId;
        internal float StartedAt {get;private set;}=-1;
        internal int SoundCount {get;private set;}
        internal float LastSoundAt {get;private set;}=-1;
        internal string AnimatorState=>visual?.ReviewRootState;
        internal Spine.TrackEntry[] Tracks=>art.ReviewTracks(skinId);
        internal bool HasVisual=>visual!=null;
        internal bool Ready=>art.SpineBounds(skinId).width>0&&attachmentConsidered&&load?.Done!=false;
#endif
        internal static float Delay(int players)=>1.3f+.8f*players;
        internal static int FirstSeat(RoomView view)=>Enumerable.Range(0,view.n)
            .OrderBy(seat=>ResultPresentation.Rank(view,seat,false)).First();

        CharacterSkin Prepare(RoomView view,int seat){
            var player=view.players[seat];
            var skin=CharacterRoster.Skin(player.character,player.skin);
            if(skinId!=skin.id){Dispose();skinId=skin.id;}
            if(!skin.dynamic||!art.AnimationEnabled){Release();return skin;}
            art.PrepareGreeting(skin);
            if(!attachmentConsidered)
                attachmentConsidered=SkinEntranceLoad.TryPrepare(CharacterPackService.Owner("Skins/"+skin.id+"/full"),skin.id,out load);
            return skin;
        }

        internal void Warm(RoomView view){
            if(!view.result.matchOver)return;
            var skin=Prepare(view,FirstSeat(view));
            if(!skin.dynamic||!art.AnimationEnabled||!art.Ready(skin))
                CharacterFraming.SceneTexture(skin.id,"B2",asynchronous:true);
        }

        internal void Draw(RoomView view,float age,GameObject owner){
            if(Event.current.type!=EventType.Repaint)return;
            int seat=FirstSeat(view);
            var player=view.players[seat];
            var skin=Prepare(view,seat);
            var portrait=CharacterFraming.FrameRect(skin.id,"B2",Portrait,out bool flip);
#if UNITY_EDITOR
            Seat=seat;
#endif
            if(skin.dynamic&&art.AnimationEnabled&&art.SpineBounds(skin.id).width>0){
                drawingAge=age;
                var attachment=load?.Asset;
                if(!attempted&&!view.spectator&&!player.bot&&player.skin==skin.id){
                    if(settings==null){
                        var text=Resources.Load<TextAsset>("Majsoul/SkinEntrance/celebrate-settings");
                        settings=text!=null?JsonUtility.FromJson<Settings>(text.text):new Settings();
                    }
                    float at=settings.delayed?.Contains(skin.id)==true?Delay(view.n):0;
                    bool ready=attachmentConsidered&&load?.Done!=false;
                    if(age>=at&&attachmentDeadline<0)attachmentDeadline=age+LobbyController.GreetingWait;
                    if(age>=at&&(ready||age>=attachmentDeadline)){
                        attempted=true;
                        if(!ready){
                            load?.Dispose();load=null;attachment=null;attachmentConsidered=true;
                        }
                        bool started=art.BeginCelebration(skin,age,(animation,time)=>{
                            if(animation!="celebrate"&&animation!="celebrate_idle")return;
                            if(!sound.Play(owner,load?.Asset,animation,time))return;
#if UNITY_EDITOR
                            SoundCount++;LastSoundAt=drawingAge;
#endif
                        });
#if UNITY_EDITOR
                        if(started)StartedAt=age;
#endif
                    }
                }
                if(attachment?.effectRoot!=null)visual??=new SkinEntranceVisual(attachment);
                else if(visual!=null){visual.Dispose();visual=null;}
                if(art.DrawFinal(portrait,skin,age,flip,visual))return;
            }
            var still=CharacterFraming.SceneTexture(skin.id,"B2",asynchronous:true);
            if(still==null&&skin.id!=400101){
                portrait=CharacterFraming.FrameRect(400101,"B2",Portrait,out flip);
                still=CharacterFraming.SceneTexture(400101,"B2",asynchronous:true);
            }
            if(still!=null)GUI.DrawTextureWithTexCoords(portrait,still,new Rect(flip?1:0,0,flip?-1:1,1));
        }

        internal void Release(){
            art.Dispose();sound.Dispose();
            visual?.Dispose();visual=null;
            load?.Dispose();load=null;
            attachmentConsidered=false;attachmentDeadline=-1;
        }
        public void Dispose(){
            Release();skinId=0;attempted=false;
#if UNITY_EDITOR
            Seat=-1;StartedAt=-1;SoundCount=0;LastSoundAt=-1;
#endif
        }
    }
}
