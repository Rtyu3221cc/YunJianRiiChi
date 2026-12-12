using System;
using System.Collections.Generic;
using UnityEngine;

namespace YunJian.Riichi {
    public sealed partial class LobbyController {
        static readonly string[] SkinPreviewTabs={"待机","进入大厅","点击互动","终局首位"};
        SkinPreview skinPreview;
        internal bool SkinPreviewOpen=>skinPreview!=null;

        bool CanPreviewSkin(string key,CharacterSkin skin)=>skin.dynamic&&CharacterPackService.Installed(key);

        void DrawSkinPreviewButton(Rect equip,string key,CharacterSkin skin){
            if(!CanPreviewSkin(key,skin))return;
            var eye=new Rect(equip.xMax+20,equip.center.y-40,80,80);
            CImage(eye,"sushe_enlarge_button");
            if(!Hit(eye,"skin-preview-open"))return;
            StopCharacterVoicePreview();
            GetComponent<CharacterVoicePlayback>()?.Cancel();
            ReleaseHomeEntrance();
            skinPreview=new SkinPreview(key,skin);
        }
        void CloseSkinPreview(){
            skinPreview?.Dispose();
            skinPreview=null;
        }
        void DrawSkinPreview(){
            var preview=skinPreview;
            var viewport=new Rect(bleedLeft,86,bleedWidth,858);
            var close=new Rect(width-115,10,76,68);
            preview.HandleInput(viewport,Now);
            if(Event.current.type==EventType.Repaint){
                Image(viewport,"indoor",ScaleMode.ScaleAndCrop);
                preview.Draw(gameObject,viewport,Now);
            }
            Label(new Rect(100,7,width-220,73),preview.Skin.name,NText("skin-title",40),CharacterGold);
            CImage(close,"bf_close");
            if(Hit(close,"skin-preview-close")){CloseSkinPreview();return;}
            if(!preview.Framed)
                Label(viewport,"正在加载立绘",NText("skin-body",28),Color.white);
            else if(preview.AttachmentMissing)
                Label(new Rect(0,945,width,39),"进场附件未就绪，仅显示人物动作",NText("skin-body",26),Color.white);
            for(int tab=0;tab<SkinPreviewTabs.Length;tab++){
                const float pitch=250;
                var button=new Rect(width/2-2*pitch+tab*pitch+7,990,pitch-14,70);
                bool selected=tab==preview.Tab;
                NativeUiChrome.CharacterButton(button,false);
                if(selected)CharacterCorners(button,.45f);
                Label(button,SkinPreviewTabs[tab],NText("skin-title",34),selected?CharacterGold:Color.white);
                if(Hit(button,"skin-preview-tab-"+tab))preview.Select(tab);
            }
        }

#if UNITY_EDITOR
        public SkinPreview ReviewSkinPreview=>skinPreview;
        public bool ReviewCanPreviewSkin(string key,int skin)=>CanPreviewSkin(key,Array.Find(CharacterRoster.Find(key).skins,s=>s.id==skin));
#endif
    }

#if UNITY_EDITOR
    public
#else
    internal
#endif
    sealed class SkinPreview : IDisposable {
        readonly string key;
        readonly CharacterIllustration art=new CharacterIllustration(forceAnimation:true);
        readonly SkinEntranceSound sound=new SkinEntranceSound();
        readonly bool expectsAttachment,flip;
        SkinEntranceLoad load;
        SkinEntranceAsset cycleAsset;
        SkinEntranceVisual effect;
        Rect framing;
        Rect fitted;
        float zoom=1,lastTap=float.NegativeInfinity;
        Vector2 pan,tapPoint,pressPoint,previousPoint,pinchMidpoint;
        float pinchDistance;
        int singleFinger=-1,pinchFirst=-1,pinchSecond=-1,touchFrame=-1;
        bool touchTap,mouseDrag,pointerMoved;
        bool considered,started,completed,alternateClick,disposed;
        float began,actionDuration,cycleDuration,age;
        string action;
        public readonly CharacterSkin Skin;
        public int Tab {get;private set;}
        public bool Framed=>framing.width>0;
        public bool AttachmentMissing=>expectsAttachment&&cycleAsset==null;
#if UNITY_EDITOR
        public Spine.TrackEntry[] ReviewTracks=>art.ReviewTracks(Skin.id);
        public string ReviewEffectState=>effect?.ReviewRequestedState;
        public string ReviewAnimator=>effect?.ReviewRootState;
        public bool ReviewEffectFrame=>effect?.ReviewImage!=null;
        public bool ReviewHasAttachment=>cycleAsset!=null;
        public RenderTexture ReviewEffectTexture=>effect?.ReviewImage;
        public Camera ReviewEffectCamera=>effect?.ReviewCamera;
        public AudioSource ReviewSoundSource=>sound.ReviewOutput;
        public bool ReviewBundleOpen=>SkinEntranceLoad.IsOpen(key);
        public float ReviewAge=>started?age:-1;
        public float ReviewDuration=>cycleDuration;
        public int ReviewStarts {get;private set;}
        public Rect ReviewPortrait {get;private set;}
        public Rect ReviewViewport {get;private set;}
        public Rect ReviewScreenViewport {get;private set;}
        public Rect ReviewFittedContent {get;private set;}
        public Rect ReviewTransformedContent {get;private set;}
        public Rect ReviewAllSpineInk {get;private set;}
        public Rect ReviewSubjectInk=>framing;
        public Rect ReviewSpineWithEffects {get;private set;}
        public float ReviewZoom=>zoom;
        public Vector2 ReviewPan=>pan;
        readonly Queue<Touch[]> reviewTouches=new Queue<Touch[]>();
        public void ReviewQueueTouches(params Touch[] touches)=>reviewTouches.Enqueue(touches);
        public event Action<string,float> ReviewSound;
#endif
        public SkinPreview(string key,CharacterSkin skin){
            this.key=key;Skin=skin;
            CharacterFraming.NativeLocal(skin.id,"B0",0,new Rect(0,0,1,1),out flip);
            var pack=CharacterPackService.Find(key);
            expectsAttachment=Array.IndexOf(CharacterPackService.EntranceRecord(pack)?.skins??Array.Empty<int>(),skin.id)>=0||
                (pack?.builtin==true&&skin.id==400107);
            CharacterPackService.Pin(key);
        }
        public void Select(int tab){
            if(tab==Tab)return;
            Tab=tab;
            started=completed=alternateClick=false;
            sound.Stop();
        }
        static Vector2 TouchPoint(Touch touch,Matrix4x4 inverse)=>
            inverse.MultiplyPoint3x4(new Vector3(touch.position.x,Screen.height-touch.position.y));
        internal void HandleInput(Rect viewport,float now){
            var ev=Event.current;
            if(ev.type==EventType.Repaint&&touchFrame!=Time.frameCount){
                touchFrame=Time.frameCount;
#if UNITY_EDITOR
                var touches=reviewTouches.Count>0?reviewTouches.Dequeue():Input.touchCount==0?Array.Empty<Touch>():Input.touches;
#else
                var touches=Input.touchCount==0?Array.Empty<Touch>():Input.touches;
#endif
                HandleTouches(viewport,touches,GUI.matrix.inverse,now);
            }
            if(!Framed||Application.isMobilePlatform||Input.touchCount>0)return;
            Vector2 point=ev.mousePosition;
            if(ev.type==EventType.ScrollWheel&&viewport.Contains(point)){
                ChangeZoom(viewport,point,point,Mathf.Pow(1.12f,-ev.delta.y));
                ev.Use();
            }else if(ev.type==EventType.MouseDown&&ev.button==0&&viewport.Contains(point)){
                mouseDrag=true;BeginPointer(point);ev.Use();
            }else if(ev.type==EventType.MouseDrag&&mouseDrag){
                DragPointer(viewport,point);ev.Use();
            }else if(ev.type==EventType.MouseUp&&ev.button==0&&mouseDrag){
                mouseDrag=false;
                if(!pointerMoved&&viewport.Contains(point))Tap(point,now);
                ev.Use();
            }
        }
        void HandleTouches(Rect viewport,Touch[] touches,Matrix4x4 inverse,float now){
            if(!Framed)return;
            if(touches.Length==2&&Live(touches[0])&&Live(touches[1])){
                var first=touches[0];var second=touches[1];
                if(first.fingerId>second.fingerId)(first,second)=(second,first);
                var a=TouchPoint(first,inverse);var b=TouchPoint(second,inverse);
                var middle=(a+b)*.5f;
                float distance=Vector2.Distance(a,b);
                if(pinchFirst==first.fingerId&&pinchSecond==second.fingerId&&pinchDistance>1)
                    ChangeZoom(viewport,pinchMidpoint,middle,distance/pinchDistance);
                else if(!viewport.Contains(a)||!viewport.Contains(b)){singleFinger=-1;return;}
                pinchFirst=first.fingerId;pinchSecond=second.fingerId;
                pinchMidpoint=middle;pinchDistance=distance;
                singleFinger=-1;touchTap=false;lastTap=float.NegativeInfinity;
                return;
            }
            bool fromPinch=pinchFirst>=0;
            pinchFirst=pinchSecond=-1;
            if(touches.Length!=1){singleFinger=-1;return;}
            var touch=touches[0];
            var point=TouchPoint(touch,inverse);
            if(singleFinger!=touch.fingerId){
                if(!Live(touch)||!viewport.Contains(point)||(touch.phase!=TouchPhase.Began&&!fromPinch))return;
                singleFinger=touch.fingerId;BeginPointer(point);
                touchTap=touch.phase==TouchPhase.Began&&!fromPinch;
            }
            if(Live(touch))DragPointer(viewport,point);
            else{
                if(touchTap&&touch.phase==TouchPhase.Ended&&!pointerMoved&&viewport.Contains(point))Tap(point,now);
                singleFinger=-1;
            }
        }
        static bool Live(Touch touch)=>touch.phase!=TouchPhase.Ended&&touch.phase!=TouchPhase.Canceled;
        void BeginPointer(Vector2 point){pressPoint=previousPoint=point;pointerMoved=false;}
        void DragPointer(Rect viewport,Vector2 point){
            if(!pointerMoved&&(point-pressPoint).sqrMagnitude<100)return;
            pointerMoved=true;
            pan=ClampPan(viewport,pan+point-previousPoint);
            previousPoint=point;
        }
        void Tap(Vector2 point,float now){
            if(now-lastTap<=.32f&&(point-tapPoint).sqrMagnitude<=44*44){
                zoom=1;pan=Vector2.zero;lastTap=float.NegativeInfinity;
            }else{tapPoint=point;lastTap=now;}
        }
        void ChangeZoom(Rect viewport,Vector2 before,Vector2 after,float factor){
            float next=Mathf.Clamp(zoom*factor,1,3);
            var origin=viewport.center;
            var offset=after-origin-(before-origin-pan)*(next/zoom);
            zoom=next;
            pan=ClampPan(viewport,offset);
        }
        Vector2 ClampPan(Rect viewport,Vector2 offset){
            if(zoom<=1)return Vector2.zero;
            // Keep the interior of the subject reachable even at diagonal extremes.
            var extent=fitted.size*zoom*.5f;
            var overlap=Vector2.Min(fitted.size,viewport.size)*.25f;
            var limit=viewport.size*.5f+extent*.4f-overlap;
            return new Vector2(Mathf.Clamp(offset.x,-limit.x,limit.x),Mathf.Clamp(offset.y,-limit.y,limit.y));
        }
        void LoadAttachment(){
            if(load?.Done==true&&load.Asset==null){load.Dispose();load=null;}
            if(load==null&&(!considered||expectsAttachment&&CharacterPackService.Instance?.EntranceVerified(key)==true))
                considered=SkinEntranceLoad.TryPrepare(key,Skin.id,out load);
        }
        void SetEffect(){
            var asset=load?.Asset;
            if(asset==cycleAsset)return;
            effect?.Dispose();
            effect=asset?.effectRoot!=null?new SkinEntranceVisual(asset):null;
            cycleAsset=asset;
#if UNITY_EDITOR
            if(ReviewAllSpineInk.width>0)
                ReviewSpineWithEffects=effect?.IncludePreviewEffects(ReviewAllSpineInk)??ReviewAllSpineInk;
#endif
        }
        void BeginCycle(GameObject owner,float now){
            SetEffect();
            effect?.Restart();
            sound.Stop();
            art.EndGreeting(Skin.id);
            Action<string,float> play=(animation,time)=>{
                if(!sound.Play(owner,cycleAsset,animation,time))return;
#if UNITY_EDITOR
                ReviewSound?.Invoke(animation,age);
#endif
            };
            started=true;completed=false;began=now;age=0;actionDuration=0;
            cycleDuration=float.PositiveInfinity;
            action="idle";
            if(Tab==3){
                if(art.BeginCelebration(Skin,0,play))cycleDuration=art.CelebrationCycle(Skin.id);
            }else if(Tab!=0){
                if(Tab==2){
                    action=alternateClick?"click2":"click";
                    if(art.HasAnimation(Skin.id,"click2"))alternateClick=!alternateClick;
                }else action="greeting";
                actionDuration=art.BeginAction(Skin,action,(animation,_,time)=>play(animation,time));
                cycleDuration=actionDuration+(Tab==1?1f:1.5f);
            }
#if UNITY_EDITOR
            ReviewStarts++;
#endif
        }
        public void Draw(GameObject owner,Rect viewport,float now){
            LoadAttachment();
            if(!art.PrepareGreeting(Skin)||!Framed&&load?.Done==false)return;
            if(!Framed){
                SetEffect();
                framing=art.MeasurePreviewSpine(Skin.id,cycleAsset,out var allInk);
                if(!Framed)return;
#if UNITY_EDITOR
                ReviewAllSpineInk=allInk;
                ReviewSpineWithEffects=effect?.IncludePreviewEffects(allInk)??allInk;
#endif
            }
            var canvas=art.SpineBounds(Skin.id);
            const float padding=24;
            float scale=Mathf.Min((viewport.width-2*padding)/framing.width,(viewport.height-2*padding)/framing.height);
            var offset=(framing.center-canvas.center)*scale;
            var portrait=new Rect(Vector2.zero,canvas.size*scale);
            portrait.center=viewport.center+new Vector2(flip?offset.x:-offset.x,offset.y);
            var fittedSize=framing.size*scale;
            fitted=new Rect(viewport.center-fittedSize/2,fittedSize);
            pan=ClampPan(viewport,pan);
            var center=viewport.center+(portrait.center-viewport.center)*zoom+pan;
            portrait.size*=zoom;
            portrait.center=center;
#if UNITY_EDITOR
            ReviewPortrait=portrait;ReviewViewport=viewport;
            var lower=GUI.matrix.MultiplyPoint3x4(viewport.min);
            var upper=GUI.matrix.MultiplyPoint3x4(viewport.max);
            ReviewScreenViewport=Rect.MinMaxRect(lower.x,lower.y,upper.x,upper.y);
            ReviewFittedContent=fitted;
            ReviewTransformedContent=new Rect(viewport.center+pan-fittedSize*zoom/2,fittedSize*zoom);
#endif
            if(!started||completed)BeginCycle(owner,now);
            if(Tab==0)SetEffect();
            age=Mathf.Min(now-began,cycleDuration);
            // Evaluate the end of the cycle before rewinding the tracks.
            string state=Tab==3?null:age<actionDuration?action:"idle";
            art.DrawFinal(portrait,Skin,age,flip,effect,viewport,state);
            completed=age>=cycleDuration;
        }
        public void Dispose(){
            if(disposed)return;
            disposed=true;
            sound.Dispose();
            art.Dispose();
            effect?.Dispose();
            load?.Dispose();
            CharacterPackService.Unpin(key);
        }
    }
}
