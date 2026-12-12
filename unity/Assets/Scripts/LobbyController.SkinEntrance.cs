using UnityEngine;

namespace YunJian.Riichi {
    public sealed partial class LobbyController {
        internal const float GreetingWait=3;
        readonly SkinEntranceSound entranceSound=new SkinEntranceSound();
        SkinEntranceLoad entranceLoad;
        SkinEntranceVisual entranceVisual;
        int entranceSkin, greetingSkin, suppressedEntranceSkin;
        string entranceOwner;
        bool entranceConsidered;
        float greetingDeadline=-1, greetingStart, greetingDuration, entranceIdleStart=-1;
        bool HomeEntranceVisible=>Visible&&!client.LobbyActive&&Page==ScreenPage.Home&&!dormOpen&&!DressTableOpen;
#if UNITY_EDITOR
        public static bool ReviewForceStartupCover;
        public int ReviewGreetingStarts {get;private set;}
        public int ReviewEntranceEffectFrames {get;private set;}
        public int ReviewEntranceSounds {get;private set;}
        public RenderTexture ReviewEntranceTexture=>entranceVisual?.ReviewImage;
        public SkinEntranceAsset ReviewLoadedEntrance=>entranceLoad?.Asset;
        public float ReviewGreetingAge=>greetingSkin!=0?Now-greetingStart:-1;
        public float ReviewGreetingDuration=>greetingDuration;
        public Spine.TrackEntry ReviewEntranceTrack(int skin)=>characterArt.ReviewTrack(skin);
#endif
        bool EligibleGreeting(CharacterSkin skin)=>skin.dynamic&&characterArt.AnimationEnabled;
        bool WarmEntranceAttachment(string key,CharacterSkin skin){
            if(entranceLoad!=null&&entranceSkin==skin.id&&entranceOwner==key)return entranceLoad.Done;
            if(suppressedEntranceSkin==skin.id)return true;
            if(!SkinEntranceLoad.TryPrepare(key,skin.id,out var load))return false;
            if(load==null)return true;
            entranceSkin=skin.id;entranceOwner=key;entranceLoad=load;
            return load.Done;
        }
        void TickHomeEntrance(){
            if(!HomeEntranceVisible){ReleaseHomeEntrance();return;}
            var choice=CharacterRoster.Active;
            if(!characterArt.AnimationEnabled||(greetingSkin!=0&&choice.skin!=greetingSkin)||
               (entranceLoad!=null&&(entranceSkin!=choice.skin||entranceOwner!=choice.character)))
                ReleaseHomeEntrance();
        }
        void ReleaseHomeEntrance(){
            if(greetingSkin!=0&&Now-greetingStart<=greetingDuration)characterArt.EndGreeting(greetingSkin);
            greetingSkin=0;
            greetingDeadline=-1;
            entranceIdleStart=-1;
            entranceSound.Stop();
            entranceVisual?.Dispose();entranceVisual=null;
            entranceLoad?.Dispose();entranceLoad=null;
            entranceSkin=0;
        }
        void PlayEntranceSound(string name,string _,float time){
            if(!entranceSound.Play(gameObject,entranceLoad?.Asset,name,time))return;
#if UNITY_EDITOR
            ReviewEntranceSounds++;
#endif
        }
        Texture HomeEntranceArt(string key,CharacterSkin skin){
            if(!HomeEntranceVisible||!EligibleGreeting(skin)){
                if(HomeEntranceVisible&&!StartupCovered)entranceConsidered=true;
                return characterArt.Art(skin,Now);
            }
            if(!entranceConsidered&&StartupCovered)return null;
            if(!entranceConsidered){entranceConsidered=true;greetingDeadline=Time.realtimeSinceStartup+GreetingWait;}
            bool ready=characterArt.PrepareGreeting(skin);
            bool attachmentReady=WarmEntranceAttachment(key,skin);
            if(greetingDeadline>=0){
                if((!ready||!attachmentReady)&&Time.realtimeSinceStartup<greetingDeadline)
                    return CharacterRoster.DisplayTexture("Skins/"+skin.id+"/full",true);
                greetingDeadline=-1;
                if(!attachmentReady){
                    entranceLoad?.Dispose();entranceLoad=null;
                    // This launch has already allowed the attachment its full
                    // preload budget. Do not add it partway into the greeting.
                    suppressedEntranceSkin=skin.id;
                }
                if(ready){
                    greetingDuration=characterArt.BeginGreeting(skin,PlayEntranceSound);
                    if(greetingDuration>0){
                        greetingSkin=skin.id;greetingStart=Now;
#if UNITY_EDITOR
                        ReviewGreetingStarts++;
#endif
                    }
                }
            }
            return characterArt.Art(skin,Now,entranceLoad?.Asset);
        }
        bool DrawHomeEntranceEffect(Rect portrait,CharacterSkin skin,bool flip,Texture art){
            if(entranceLoad?.Asset?.effectRoot==null){entranceVisual?.Dispose();entranceVisual=null;return false;}
            if(art==null||!HomeEntranceVisible||!EligibleGreeting(skin)||greetingDeadline>=0)return false;
            var bounds=characterArt.SpineBounds(skin.id);
            if(bounds.width<=0)return false;
            entranceVisual??=new SkinEntranceVisual(entranceLoad.Asset);
            if(entranceIdleStart<0)entranceIdleStart=Now;
            bool greeting=greetingSkin==skin.id&&Now-greetingStart<greetingDuration;
            float clock=Now-(greetingSkin==skin.id?greetingStart:entranceIdleStart);
            characterArt.DrawEntrance(portrait,skin,Now,flip,entranceVisual,clock,greeting,art);
#if UNITY_EDITOR
            ReviewEntranceEffectFrames++;
#endif
            return true;
        }
    }
}
