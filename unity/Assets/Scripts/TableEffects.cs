using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace YunJian.Riichi
{
    // Original source mesh and bone curves are baked at 30 Hz by the importer.
    // Public committed events drive presentation; no opponent hand is inspected.
    public sealed class TableEffects : MonoBehaviour
    {
        [Serializable] class HandData { public int vertices, frames, fps; public float duration, landTime; public float[] uv, tilePoints,tileRotations; public int[] body, nails; }
        // Every clip is baked from the same public mesh, UVs and triangle groups; only
        // the sampled frames, the carried-object path and the timing differ.
        sealed class Clip { public HandData data; public CharacterHandClip native; public Vector3[][] vertices, normals; public Vector3[] frameVertices, frameNormals; public float[] armWeight; public int[] armNear, armFar; }
        // The authored forearm stops ~.47 source units from the palm. On 20:9 phones
        // the side players' sleeve end comes into view, so the far forearm is pushed
        // further along its own axis each frame; palm and wrist stay as authored.
        public const float ArmExtension=.6f;
#if UNITY_EDITOR
        public static bool ValidationAuthoredArm;
#endif
        static void MeasureArm(Clip clip){
            var data=clip.data;int n=data.vertices;var parent=new int[n];for(int i=0;i<n;i++)parent[i]=i;
            int Find(int x){while(parent[x]!=x){parent[x]=parent[parent[x]];x=parent[x];}return x;}
            for(int i=0;i+2<data.body.Length;i+=3){parent[Find(data.body[i+1])]=Find(data.body[i]);parent[Find(data.body[i+2])]=Find(data.body[i]);}
            var size=new Dictionary<int,int>();foreach(int v in data.body.Distinct()){int r=Find(v);size[r]=size.TryGetValue(r,out var c)?c+1:1;}
            // Measure from the carried tile on the frame where the palm holds it: paws
            // have no nail group and are one mesh with the arm. Tiny stray pieces are ignored.
            var solid=new bool[n];for(int i=0;i<n;i++)solid[i]=size.TryGetValue(Find(i),out var c)&&c>=8;
            int held=0;float closest=float.MaxValue;
            for(int f=0;f<data.frames;f++){var tile=new Vector3(data.tilePoints[f*3],data.tilePoints[f*3+1],data.tilePoints[f*3+2]);for(int i=0;i<n;i++)if(solid[i]){float d=(clip.vertices[f][i]-tile).sqrMagnitude;if(d<closest){closest=d;held=f;}}}
            var rest=clip.vertices[held];var centre=new Vector3(data.tilePoints[held*3],data.tilePoints[held*3+1],data.tilePoints[held*3+2]);
            var distance=new float[n];float reach=0;
            for(int i=0;i<n;i++){distance[i]=solid[i]?Vector3.Distance(rest[i],centre):-1;reach=Mathf.Max(reach,distance[i]);}
            var weight=new float[n];var near=new List<int>();var far=new List<int>();
            for(int i=0;i<n;i++){if(distance[i]<0)continue;weight[i]=Mathf.SmoothStep(0,1,Mathf.InverseLerp(reach*.55f,reach*.85f,distance[i]));
                if(weight[i]>=.999f)far.Add(i);else if(distance[i]>=reach*.35f&&distance[i]<reach*.55f)near.Add(i);}
            if(near.Count==0||far.Count==0)return;clip.armWeight=weight;clip.armNear=near.ToArray();clip.armFar=far.ToArray();
        }
        static void ExtendArm(Clip clip){
            if(clip.armWeight==null)return;
#if UNITY_EDITOR
            if(ValidationAuthoredArm)return;
#endif
            var v=clip.frameVertices;Vector3 far=Vector3.zero,near=Vector3.zero;
            foreach(int i in clip.armFar)far+=v[i];foreach(int i in clip.armNear)near+=v[i];
            var axis=(far/clip.armFar.Length-near/clip.armNear.Length).normalized*ArmExtension;
            for(int i=0;i<v.Length;i++)if(clip.armWeight[i]>0)v[i]+=axis*clip.armWeight[i];
        }
        const string NormalClip="discard-hand", RiichiClip="riichi-hand", StickClip="lizhi-hand", MeldClip="fulu-hand", TsumoClip="tsumo-hand";
        // Authored proportion: the recorded own tsumo shows the palm about five
        // tile widths wide at contact, which is scale 1. At .48 the hand lay flat
        // at table level and its fingers cut through the standing tile.
        public const float TsumoHandScale=1f;
        // Majsoul ships no dedicated nuki clip (the hand set is exactly Dapai, LiQiPai,
        // Zimo, Fulu and LiZhi), so extracting North reuses the meld motion.
        static readonly string[] MeldKinds={"chi","pon","kan","nuki"};
        readonly Dictionary<string, Clip> clips = new Dictionary<string, Clip>();
        // The hand and the call banner are independent channels: a declaration shout has
        // to run while the discard hand is still moving, not after it.
        readonly Queue<PublicSound> handEvents = new Queue<PublicSound>();
        readonly Queue<PublicSound> callEvents = new Queue<PublicSound>();
        readonly Dictionary<string, Texture2D> art = new Dictionary<string, Texture2D>();
        string room;
        int cursor;
        float last, started, callStarted;
        PublicSound current, call;
        TableRenderer table;
        Clip clip;
        Mesh mesh;
        Material body, nails;
        CharacterHandVisual characterHand;
        Transform motion, animatedTile, targetTile, targetStick, meldTarget, northTarget, impact;
        TableRenderer.MeldVisual movingMeld;Vector3 meldFinal;Quaternion meldRotation;
        bool GroupCall=>current!=null && (current.kind=="chi" || current.kind=="pon" || current.kind=="kan");
        readonly List<WinTileEffect> winEffects = new List<WinTileEffect>();
        readonly HashSet<string> winningBursts = new HashSet<string>();
        // Bursts that have played (key from:winSource:tile). Another player's
        // tsumo keeps the hand standing until its burst (other-player tsumo recording).
        readonly HashSet<string> firedBursts = new HashSet<string>();
        public bool BurstFired(string key)=>firedBursts.Contains(key);
        readonly HashSet<string> riichiCalls=new HashSet<string>();
        readonly WinCutIn winCutIn=new WinCutIn();
        YakumanCinematic yakumanCinematic;float yakumanStartedAt;
        public YakumanCinematic Cinematic=>yakumanCinematic;
        float winResultReadyAt;
        readonly NativeCallouts nativeCallouts=new NativeCallouts();
        public WinCutIn CutIn=>winCutIn;
        public int SpawnedWinEffects { get; private set; }
        static bool IsWin(PublicSound e) => e!=null && (e.kind=="ron" || e.kind=="tsumo");
        public bool ShowWinPresentation => yakumanCinematic!=null || IsWin(current) || IsWin(call) || cutIns.Count>0 || handEvents.Any(IsWin) || callEvents.Any(IsWin) || (ValidationFreeze?ValidationTime:Time.unscaledTime)<winResultReadyAt || winCutIn.Active || WinEffectPlaying;
        // The source opens the settlement 3.3 s into new-style effects such as
        // 咒层界 while the effect itself runs to its 6 s lifetime; players saw it cut
        // off. Keep the table for each effect's own playback length. Waiting for the
        // particle count to reach zero (0.6.29) also waited for invisible faded
        // particles, leaving an empty table for seconds before the settlement.
        public const float MaxWinEffectHold=10f;
        // Native effects all carry the source's fixed six-second lifetime, while most
        // are visually over after two or three; waiting for the lifetime left an empty
        // table. Together with winResultReadyAt (the source's own result time) the
        // settlement now opens at the later of that time and the last visible particle.
        public bool WinEffectPlaying{get{float now=ValidationFreeze?ValidationTime:Time.unscaledTime;return winEffects.Any(e=>{if(e==null)return false;float age=now-e.StartedAt;return age<Mathf.Min(e.PlaybackDuration,MaxWinEffectHold)&&(age<.3f||e.ParticleCount>0);});}}
        public bool WinActionStarted=>IsWin(current) || call?.kind=="ron";
        readonly List<NorthPetals> northEffects = new List<NorthPetals>();
        bool handedOff,impactQueued;
        SourceHandAction tsumoPlan,nativeHandPlan;float tsumoContact;bool tsumoSoundPlayed;
        public int SpawnedNorthEffects { get; private set; }
        float impactStarted;
        NativeParticleEffect nativeImpact;
        RiichiDiscardVisual riichiVisual;
        bool riichiVisualAttempted;
        Camera overlay;
        public int PlayedEvents { get; private set; }
        public bool IsAnimating => current != null || call != null;
        public bool HasPendingActions => IsAnimating || handEvents.Count>0 || callEvents.Count>0;
        public bool AwaitingDiscard(int seat,int index)=>current?.kind=="discard"&&current.seat==seat&&current.riverIndex==index&&!handedOff||handEvents.Any(e=>e.kind=="discard"&&e.seat==seat&&e.riverIndex==index);
        public bool ValidationFreeze;
        public float ValidationTime;
        // Wardrobe preview: play hands and table effects without shouts, cut-ins or voices.
        public bool SuppressShouts;
#if UNITY_EDITOR
        public bool ValidationSequentialClock;
        public float ValidationTsumoHandScale=-1;
        float validationHandBegan,validationCallBegan,validationCutInBegan=-1;
#endif
        float HandAge {
            get {if(!ValidationFreeze)return Time.unscaledTime-started;
#if UNITY_EDITOR
                if(ValidationSequentialClock)return ValidationTime-validationHandBegan;
#endif
                return ValidationTime;}
        }
        float CallAge {
            get {if(!ValidationFreeze)return Time.unscaledTime-callStarted;
#if UNITY_EDITOR
                if(ValidationSequentialClock)return ValidationTime-validationCallBegan;
#endif
                return ValidationTime;}
        }
        public int ActiveSeat => current == null ? -1 : current.seat;
        // A discard keeps the source keyframes but is retimed to 0.62 s; the declaration,
        // the stick placement and the meld motion play at their own baked length.
        bool PlainDiscard => current != null && current.kind == "discard" && !current.riichi;
        bool IsDeclaration=>current?.kind=="discard"&&current.riichi;
        SourceHandAction DeclarationPlan=>IsDeclaration?SourcePlaybackContracts.Declaration(DeclarationHand,WardrobeRuntime.Item(table.Client.TableView,current.seat,"riichiEffect")):null;
        bool SidewaysDeclaration=>IsDeclaration&&DeclarationPlan.action=="LiQiPai";
        WardrobeItem DeclarationHand=>WardrobeRuntime.Item(table.Client.TableView,current.seat,"hand");
        float DeclarationSpeed=>DeclarationPlan?.speed??1;
        float ClipLength => current?.kind=="kan"?.45f:(PlainDiscard || clip == null || clip.data.duration <= 0) ? .62f : clip.data.duration/(tsumoPlan?.speed??nativeHandPlan?.speed??DeclarationSpeed);
        // The carried object stops moving when the real river tile / stick / meld takes over.
        float SourceHandoff => current?.kind=="tsumo"?tsumoContact:DeclarationPlan?.release??nativeHandPlan?.release??(current?.kind=="kan"?.35f:(PlainDiscard || clip == null || clip.data.landTime <= 0) ? .40f : clip.data.landTime/DeclarationSpeed);
        float PlayLength => tsumoPlan?.lifetime??DeclarationPlan?.lifetime??nativeHandPlan?.lifetime??ClipLength;
        float Handoff => SourceHandoff;
        float RiichiEffectAt {
            get {if(DeclarationPlan!=null)return DeclarationPlan.cue;return Mathf.Max(0,Handoff-.32f);}
        }
        static string ClipFor(PublicSound item)
        {
            if (item.kind == "discard") return item.riichi ? RiichiClip : NormalClip;
            if (item.kind == "riichi-stick") return StickClip;
            if (item.kind == "tsumo") return TsumoClip;
            if(item.kind=="nuki")return NormalClip;
            return MeldKinds.Contains(item.kind) ? MeldClip : null;
        }

        void Awake() { table = GetComponent<TableRenderer>();riichiVisual=gameObject.AddComponent<RiichiDiscardVisual>();gameObject.AddComponent<WardrobeResponseIndicator>(); }
        public Texture2D Art(string name)
        {
            if (!art.TryGetValue(name, out var image)) { image = Resources.Load<Texture2D>("Majsoul/Actions/"+name); art[name] = image; }
            return image;
        }
        public void Reset()
        {
#if UNITY_EDITOR
            validationCutInBegan=-1;
#endif
            riichiVisual?.StopVisuals();EndTsumoTopple();
            Finish(); FinishCall(); EndImpact(); EndNorthEffects(); EndWinEffects(); winningBursts.Clear();firedBursts.Clear();riichiCalls.Clear();winCutIn.Reset();cutIns.Clear(); ClearQueuedHands(); callEvents.Clear(); room = null; cursor = 0;spokenEvent=-1; last = Time.unscaledTime;
        }
        public void Accept(RoomView view)
        {
            // Offline actions are intentionally delivered even after a long pause.
            bool stale = !view.replay && Time.unscaledTime-last >= 8;
            riichiVisual.Observe(view,room!=view.audioRoom||stale);
            if (string.IsNullOrEmpty(view.audioRoom)) { Reset(); return; }
            if (room != view.audioRoom) { Reset(); room = view.audioRoom; cursor = view.audioSeq; return; }
            last = Time.unscaledTime;
            var fresh = (view.audioEvents ?? new PublicSound[0]).Where(e => e.id > cursor).OrderBy(e => e.id).ToArray();
            cursor = Math.Max(cursor, view.audioSeq);
            if (stale) { Finish(); FinishCall(); EndNorthEffects(); EndWinEffects();winCutIn.Reset();cutIns.Clear();winningBursts.Clear();firedBursts.Clear(); ClearQueuedHands(); callEvents.Clear(); return; }
            if(view.phase!="result" && !ShowWinPresentation){winningBursts.Clear();firedBursts.Clear();}
            // A newly received win is queued behind unfinished discard/declaration hands.
            foreach (var item in fresh)
            {
                if (item.seat < 0 || item.seat >= view.n) continue;
                if(IsWin(item) && string.IsNullOrEmpty(item.tile))
                {
                    var detail=view.result?.details?.FirstOrDefault(d=>d.seat==item.seat);
                    if(detail!=null){item.tile=detail.tile;item.from=detail.ron?(view.last?.from??detail.from):item.seat;item.winSource=detail.winSource;}
                }
                if (ClipFor(item) != null && (item.kind!="discard" || table.FindDiscard(item.seat,item.tile,item.riverIndex)!=null)) handEvents.Enqueue(item);
                string declaration=view.handSeq+":"+view.round+":"+view.honba+":"+item.seat;
                if(SuppressShouts)continue;
                if(item.kind=="discard" && item.riichi && riichiCalls.Add(declaration))
                    callEvents.Enqueue(new PublicSound{id=item.id,seat=item.seat,kind=view.players[item.seat].riichi==2?"double-riichi":"riichi"});
                if (CallArt(item.kind) != null && (!(item.kind=="riichi"||item.kind=="double-riichi") || riichiCalls.Add(declaration))) callEvents.Enqueue(item);
            }
            while (handEvents.Count > 8) handEvents.Dequeue();
            while (callEvents.Count > 4) callEvents.Dequeue();
            // Re-rendering a state does not restart the event currently playing, but it
            // does rebuild the table, so the replaced object has to be hidden again.
            // Start and hide before rendering this accepted state, rather than waiting
            // for Update next frame. Queued discards stay hidden until their hand-off.
            StartQueued();
            if (current != null) HideTarget();
            foreach(var pending in handEvents)if(pending.kind=="discard"){
                var tile=table.FindDiscard(pending.seat,pending.tile,pending.riverIndex);if(tile!=null)tile.gameObject.SetActive(false);
            }
            foreach(var pending in handEvents.Where(e=>e.kind=="chi"||e.kind=="pon"||e.kind=="kan")){
                var meld=table.EventMeld(pending);if(meld!=null)(pending.meldKind=="kakan"?meld.extra:meld.group)?.gameObject.SetActive(false);
            }
            foreach(var pending in handEvents.Where(e=>e.kind=="riichi-stick")){
                var stick=table.StickTarget(pending.seat);if(stick!=null)stick.gameObject.SetActive(false);
            }
            foreach(var pending in handEvents.Where(e=>e.kind=="tsumo"))table.WinningTarget(pending)?.gameObject.SetActive(false);
            foreach(var pending in handEvents.Where(e=>e.kind=="nuki"))table.NorthTarget(pending.seat,pending.nuki)?.gameObject.SetActive(false);
        }
        void ClearQueuedHands()
        {
            foreach(var e in handEvents)if(e.kind=="discard"){
                var target=table.FindDiscard(e.seat,e.tile,e.riverIndex);if(target!=null)target.gameObject.SetActive(true);
            }
            foreach(var e in handEvents.Where(e=>e.kind=="riichi-stick"))table.StickTarget(e.seat)?.gameObject.SetActive(true);
            foreach(var e in handEvents.Where(e=>e.kind=="tsumo"))table.WinningTarget(e)?.gameObject.SetActive(true);
            foreach(var e in handEvents.Where(e=>e.kind=="nuki"))table.NorthTarget(e.seat,e.nuki)?.gameObject.SetActive(true);
            handEvents.Clear();
        }
        string handStyle,activeMotionResource;
        void LoadClip(string stem)
        {
            var choice=WardrobeRuntime.Item(table.Client.TableView,current.seat,"hand");
            nativeHandPlan=null;
            tsumoPlan=current.kind=="tsumo"?SourcePlaybackContracts.HandAction(choice,"Zimo"):null;
            if(IsDeclaration)stem=DeclarationPlan.action=="Dapai"?NormalClip:RiichiClip;
            if(!string.IsNullOrEmpty(choice.nativeHand)){
                string action=stem==NormalClip?"Dapai":stem==RiichiClip?"LiQiPai":stem==StickClip?"LiZhi":stem==TsumoClip?"Zimo":"Fulu";
                if(!PlainDiscard&&!IsDeclaration&&current.kind!="tsumo")nativeHandPlan=CharacterHands.Action(choice,action);
                int physical=table.PhysicalSeat(current.seat);var native=CharacterHands.Clip(choice,physical,action);
                clip=new Clip{native=native,data=new HandData{frames=native.frames,fps=native.fps,duration=native.duration,landTime=native.landTime,tilePoints=native.tilePoints,tileRotations=native.tileRotations}};activeMotionResource=native.prefab+"-"+action;return;
            }
            stem=WardrobeRuntime.Motion(choice,stem);
            activeMotionResource=stem;
            if (!clips.TryGetValue(stem, out clip)) {
            var data = JsonUtility.FromJson<HandData>(Resources.Load<TextAsset>(stem).text);
            byte[] bytes = Resources.Load<TextAsset>(stem+"-frames").bytes;
            var values = new float[bytes.Length/4]; Buffer.BlockCopy(bytes,0,values,0,bytes.Length);
            clip = new Clip { data = data, vertices = new Vector3[data.frames][], normals = new Vector3[data.frames][],
                              frameVertices = new Vector3[data.vertices], frameNormals = new Vector3[data.vertices] };
            for (int f=0;f<data.frames;f++)
            {
                clip.vertices[f] = new Vector3[data.vertices]; clip.normals[f] = new Vector3[data.vertices];
                for (int i=0;i<data.vertices;i++)
                {
                    int p=(f*2*data.vertices+i)*3, n=p+data.vertices*3;
                    clip.vertices[f][i]=new Vector3(values[p],values[p+1],values[p+2]);
                    clip.normals[f][i]=new Vector3(values[n],values[n+1],values[n+2]);
                }
            }
            MeasureArm(clip);
            clips[stem] = clip;
            }
            var surface=clip.data;
            if (mesh == null || handStyle!=choice.id)
            {
                if(mesh!=null)Destroy(mesh);if(body!=null)Destroy(body);if(nails!=null)Destroy(nails);handStyle=choice.id;
                var uv=new Vector2[surface.vertices]; for(int i=0;i<uv.Length;i++) uv[i]=new Vector2(surface.uv[i*2],1-surface.uv[i*2+1]);
                mesh=new Mesh { name="Original animated hand", vertices=clip.vertices[0], normals=clip.normals[0], uv=uv, subMeshCount=2 };
                mesh.SetTriangles(surface.body,0); mesh.SetTriangles(surface.nails,1); mesh.MarkDynamic();
                body=new Material(Shader.Find("Unlit/Texture")) { mainTexture=WardrobeCatalog.Texture(choice.texture) };
                nails=new Material(Shader.Find("Unlit/Texture")) { mainTexture=WardrobeCatalog.Texture(string.IsNullOrEmpty(choice.nailTexture)?choice.texture:choice.nailTexture) };
            }
        }
        int spokenEvent=-1;
        void StartQueued(){
            if(current!=null || call!=null || cutIns.Count>0 || winCutIn.Active || winEffects.Count>0 || yakumanCinematic!=null || table.ArrangingHand)return;
            int hand=handEvents.Count>0?handEvents.Peek().id:int.MaxValue,shout=callEvents.Count>0?callEvents.Peek().id:int.MaxValue,id=Math.Min(hand,shout);
            if(id==int.MaxValue)return;
            if(hand==id && shout==id && handEvents.Peek().kind=="tsumo"){
                var win=callEvents.Dequeue();BeginCall(win);
                if(win.id!=spokenEvent){spokenEvent=win.id;GetComponent<RoleVoice>()?.QueuePresented(room,win);}return;
            }
            PublicSound item=null;if(hand==id){item=handEvents.Dequeue();Begin(item);}if(shout==id){item=callEvents.Dequeue();BeginCall(item);}
            if(item!=null && item.id!=spokenEvent && !SuppressShouts){spokenEvent=item.id;GetComponent<RoleVoice>()?.QueuePresented(room,item);}
        }
        void Begin(PublicSound item)
        {
            if(item.kind=="discard" && item.riverIndex>0 && table.FindDiscard(item.seat,item.tile,item.riverIndex)==null)return;
            current=item; started=Time.unscaledTime; handedOff=false;impactQueued=false;riichiVisualAttempted=false;tsumoSoundPlayed=false; PlayedEvents++;
#if UNITY_EDITOR
            validationHandBegan=ValidationTime;
#endif
            string stem=ClipFor(item); if (stem==null) return;
            LoadClip(stem);
            if(tsumoPlan!=null)tsumoContact=FindTsumoContact();
            bool stick=item.kind=="riichi-stick";
            motion = new GameObject("Original hand seat "+item.seat).transform;
            if(overlay==null) {overlay=new GameObject("Discard hand overlay camera").AddComponent<Camera>();overlay.transform.SetParent(table.Camera.transform,false);}
            ConfigureOverlay();overlay.enabled=true;
            Vector3 anchor=item.kind=="tsumo" ? table.WinningPoint(item) : stick ? table.StickPoint(item.seat) : item.kind=="nuki" ? table.NorthPoint(item.seat,item.nuki) : MeldKinds.Contains(item.kind) ? table.MeldPoint(item.seat) : table.DiscardPoint(item.seat,item.tile,item.riverIndex);
            motion.position=anchor+Vector3.up*.12f;
            motion.rotation=Quaternion.Euler(0,table.SeatAngle(item.seat)+180,0);
            // Keep the original arm motion and a moderate reduction from authored
            // scale; the former .36 made the palm too small beside the table tiles.
            float handScale=item.kind=="tsumo"?TsumoHandScale:.9f;
#if UNITY_EDITOR
            if(item.kind=="tsumo"&&ValidationTsumoHandScale>0)handScale=ValidationTsumoHandScale;
#endif
            motion.localScale=Vector3.one*(TableTileGeometry.SourceUnits*handScale);
            // Fulu's node_tile is offset from its root; align its settle keyframe
            // with the event's North tile, including the inward-facing glyph.
            if (item.kind=="discard" || item.kind=="riichi-stick" || item.kind=="nuki" || item.kind=="tsumo") motion.position -= motion.TransformVector(TilePoint(SourceHandoff));
            var hand=new GameObject("Source hand mesh");hand.layer=14;hand.transform.SetParent(motion,false);
            if(clip.native!=null){characterHand=hand.AddComponent<CharacterHandVisual>();characterHand.Initialize(clip.native);}
            else{
            hand.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=hand.AddComponent<MeshRenderer>();renderer.sharedMaterials=new[]{body,nails};renderer.shadowCastingMode=ShadowCastingMode.Off;
            }
            movingMeld=GroupCall?table.EventMeld(item):null;
            animatedTile = GroupCall?null:stick ? table.CreateEffectStick(item.seat)
                        : item.kind=="nuki" ? table.CreateEffectTile("z4",table.NorthTarget(item.seat,item.nuki))
                        : string.IsNullOrEmpty(item.tile) ? null : table.CreateEffectTile(item.tile,item.kind=="tsumo"?table.WinningTarget(item):table.FindDiscard(item.seat,item.tile,item.riverIndex));
            if (animatedTile != null)
            {
                // The carried self-draw tile shares table depth with its neighbours;
                // only the arm uses the overlay camera that clears scene depth.
                foreach(var child in animatedTile.GetComponentsInChildren<Transform>())child.gameObject.layer=item.kind=="tsumo"||item.kind=="discard"?0:14;
                foreach(var collider in animatedTile.GetComponentsInChildren<Collider>())collider.enabled=false;
            }
            if(clip.native==null){mesh.vertices=clip.vertices[0];mesh.normals=clip.normals[0];mesh.RecalculateBounds();}
            if(animatedTile!=null){
                PositionCarriedTile(TilePoint(0));
                animatedTile.rotation=item.kind=="nuki"?table.NorthTarget(item.seat,item.nuki).rotation:Quaternion.Euler(0,table.SeatAngle(item.seat)+(!stick&&item.riichi?90:0),0);
                if(item.kind=="tsumo"){
                    var target=table.WinningTarget(item);if(target!=null)animatedTile.rotation=target.rotation;
                }
            }
            if(movingMeld!=null){meldTarget=item.meldKind=="kakan"?movingMeld.extra:movingMeld.group;meldFinal=meldTarget.position;meldRotation=meldTarget.rotation;motion.position-=motion.TransformVector(TilePoint(SourceHandoff));}
            HideTarget();
        }
        void HideTarget()
        {
            float elapsed=HandAge;
            if (current.kind=="riichi-stick") targetStick=table.StickTarget(current.seat);
            else if (current.kind=="tsumo") targetTile=table.WinningTarget(current);
            else if (current.kind=="nuki") northTarget=table.NorthTarget(current.seat,current.nuki);
            else if (GroupCall){
                var rebuilt=table.EventMeld(current);var target=rebuilt==null?table.MeldTarget(current.seat):current.meldKind=="kakan"?rebuilt.extra:rebuilt.group;
                if(target!=meldTarget){movingMeld=rebuilt;meldTarget=target;if(target!=null){meldFinal=target.position;meldRotation=target.rotation;}}
            }
            else targetTile=table.FindDiscard(current.seat,current.tile,current.riverIndex);
            if(elapsed>=Handoff) return;
            if (targetTile!=null) targetTile.gameObject.SetActive(false);
            if (targetStick!=null) targetStick.gameObject.SetActive(false);
            if (meldTarget!=null) meldTarget.gameObject.SetActive(false);
            if (northTarget!=null) northTarget.gameObject.SetActive(false);
        }
        void Finish()
        {
            if (targetTile!=null) targetTile.gameObject.SetActive(true);
            if (targetStick!=null) targetStick.gameObject.SetActive(true);
            if (meldTarget!=null) meldTarget.gameObject.SetActive(true);
            if(meldTarget!=null && movingMeld!=null){meldTarget.position=meldFinal;meldTarget.rotation=meldRotation;foreach(var t in meldTarget.GetComponentsInChildren<Transform>())t.gameObject.layer=0;}
            if (northTarget!=null) northTarget.gameObject.SetActive(true);
            if (motion!=null) { motion.gameObject.SetActive(false); Destroy(motion.gameObject); }
            if (animatedTile!=null) { animatedTile.gameObject.SetActive(false); Destroy(animatedTile.gameObject); }
            motion=null;characterHand=null;animatedTile=null;targetTile=null;targetStick=null;meldTarget=null;northTarget=null;movingMeld=null;current=null;
            if(overlay!=null)overlay.enabled=false;
        }
        Vector3 TilePoint(float elapsed)
        {
            float frame=Mathf.Clamp01(elapsed/ClipLength)*(clip.data.frames-1);
            int a=(int)frame,b=Mathf.Min(a+1,clip.data.frames-1); float t=frame-a;
            return Vector3.Lerp(new Vector3(clip.data.tilePoints[a*3],clip.data.tilePoints[a*3+1],clip.data.tilePoints[a*3+2]),new Vector3(clip.data.tilePoints[b*3],clip.data.tilePoints[b*3+1],clip.data.tilePoints[b*3+2]),t);
        }
        Quaternion TileRotation(float elapsed){
            var q=clip.data.tileRotations;float f=Mathf.Clamp01(elapsed/ClipLength)*(clip.data.frames-1);int a=(int)f,b=Mathf.Min(a+1,clip.data.frames-1);
            return Quaternion.Slerp(new Quaternion(q[a*4],q[a*4+1],q[a*4+2],q[a*4+3]),new Quaternion(q[b*4],q[b*4+1],q[b*4+2],q[b*4+3]),f-a);
        }
        float FindTsumoContact(){
            // Zimo's node continues toward its rig-rest pose after the slap.
            // Stop carrying the card at the first post-cue frame within one tile
            // thickness of rest, then let only the hand finish that return.
            var data=clip.data;int last=data.frames-1;
            int begin=Mathf.Clamp(Mathf.CeilToInt(tsumoPlan.cue/ClipLength*last),0,last);
            int end=Mathf.Clamp(Mathf.CeilToInt(tsumoPlan.release/ClipLength*last),begin,last);
            float tableHeight=data.tilePoints[last*3+1]+TableTileGeometry.SourceDepth;
            for(int i=begin;i<=end;i++)if(data.tilePoints[i*3+1]<=tableHeight)return i*ClipLength/last;
            return Mathf.Min(tsumoPlan.release,ClipLength);
        }
        void PlayLandingSound(){
            if(current.kind=="tsumo"){if(tsumoSoundPlayed)return;tsumoSoundPlayed=true;}
            GetComponent<GameAudio>()?.Landing(current.kind);
        }
        void PositionCarriedTile(Vector3 point)
        {
            var position=motion.TransformPoint(point)-Vector3.up*.12f;
            if(current.kind=="tsumo"){
                // Follow Zimo's own arc: the hand lifts toward the winner, then swings
                // down onto the slot (the contact keyframe maps to the slot in Begin).
                // Pinning the tile over its slot turned this into a vertical drop.
                // Only keep the standing tile from sinking below the table.
                var target=table.WinningTarget(current);
                if(target!=null)position.y=Mathf.Max(target.position.y+StandingLift(target),position.y);
            }
            animatedTile.position=position;
        }
        // Recorded own tsumo: the slapped tile stands ~0.10s, falls toward the
        // winner face up in ~0.10s (accelerating), then rebounds a few degrees
        // for ~0.05s. See docs/research-2026-11-07-presets-and-tile-motion.md.
        public const float ToppleHold=.10f,ToppleFall=.10f,ToppleBounce=.05f,ToppleBounceDegrees=4f;
        Transform toppleTile;Vector3 topplePosition;Quaternion toppleRotation;float toppleBegan=-1;
        static float StandingLift(Transform tile){var box=tile!=null?tile.GetComponent<BoxCollider>():null;return box==null?0:box.size.z*.5f*tile.lossyScale.z;}
        public static float ToppleAngle(float age){
            if(age<ToppleHold)return 90;
            if(age<ToppleHold+ToppleFall){float u=(age-ToppleHold)/ToppleFall;return 90*(1-u*u);}
            if(age<ToppleHold+ToppleFall+ToppleBounce)return ToppleBounceDegrees*Mathf.Sin(Mathf.PI*(age-ToppleHold-ToppleFall)/ToppleBounce);
            return 0;
        }
        void BeginTsumoTopple(Transform tile){
            EndTsumoTopple();if(tile==null)return;
            toppleTile=tile;topplePosition=tile.localPosition;toppleRotation=tile.localRotation;toppleBegan=ValidationFreeze?ValidationTime:Time.unscaledTime;UpdateTsumoTopple();
        }
        void UpdateTsumoTopple(){
            if(toppleTile==null){toppleBegan=-1;return;}
            float age=(ValidationFreeze?ValidationTime:Time.unscaledTime)-toppleBegan,angle=ToppleAngle(age);
            var box=toppleTile.GetComponent<BoxCollider>();float half=box!=null?box.size.z*.5f:0;
            toppleTile.localRotation=toppleRotation*Quaternion.Euler(angle,0,0);
            toppleTile.localPosition=topplePosition+Vector3.up*half*Mathf.Sin(angle*Mathf.Deg2Rad);
            if(age>=ToppleHold+ToppleFall+ToppleBounce)EndTsumoTopple();
        }
        void EndTsumoTopple(){if(toppleTile!=null){toppleTile.localPosition=topplePosition;toppleTile.localRotation=toppleRotation;}toppleTile=null;toppleBegan=-1;}
        void CompleteHandoff()
        {
            if (handedOff) return; handedOff=true;
            // A long frame can cross both the declaration keypoint and the hand
            // lifetime. Start the accepted effect before finishing that hand.
            if(current?.kind=="discard"&&current.riichi&&!riichiVisualAttempted&&HandAge>=RiichiEffectAt){
                riichiVisualAttempted=true;riichiVisual.TryPlay(current,targetTile!=null?targetTile:animatedTile,ValidationFreeze?ValidationTime:Time.unscaledTime);
            }
            riichiVisual?.Settle(current);
            PlayLandingSound();
            if (animatedTile!=null) animatedTile.gameObject.SetActive(false);
            if (targetTile!=null) targetTile.gameObject.SetActive(true);
            if (targetStick!=null) targetStick.gameObject.SetActive(true);
            if (meldTarget!=null) meldTarget.gameObject.SetActive(true);
            if(meldTarget!=null && movingMeld!=null){meldTarget.position=meldFinal;meldTarget.rotation=meldRotation;foreach(var t in meldTarget.GetComponentsInChildren<Transform>())t.gameObject.layer=0;}
            if (northTarget!=null) northTarget.gameObject.SetActive(true);
            if (current.kind=="nuki")
            {
                // The supplied sakura burst belongs to pointer clicks, not North.
            }
            else if (current.kind=="tsumo") {
                BeginTsumoTopple(targetTile);
                // ViewPlayer_Other._Hule releases the rig at keypoint[2], then
                // calls ShowHuleEffect after .1s. Contact must not start it early.
                float at=ValidationFreeze?tsumoPlan.release:started+tsumoPlan.release;
#if UNITY_EDITOR
                if(ValidationFreeze&&ValidationSequentialClock)at+=validationHandBegan;
#endif
                SpawnWin(current,at);
            }
            else if (MeldKinds.Contains(current.kind) && !impactQueued){SpawnImpact();impactQueued=true;}
        }
        void SpawnWin(PublicSound item,float now)
        {
            if(string.IsNullOrEmpty(item.tile))return;
            string key=table.Client.TableView.handSeq+":"+item.seat+":"+item.from+":"+item.winSource+":"+item.tile;
            if(!winningBursts.Add(key))return;
            var effect=new GameObject("Original winning tile effect "+key).AddComponent<WinTileEffect>();effect.transform.SetParent(transform,false);
            var choice=WardrobeRuntime.Item(table.Client.TableView,item.seat,"winEffect");
            effect.Initialize(table.WinningPoint(item),table.SeatAngle(item.kind=="ron"?item.from:item.seat),now+.10f,(uint)(item.id+1),choice.effect,choice.effectScale>0?choice.effectScale:1);effect.SoundCue=choice.cue;
            effect.WinningEvent=item;effect.BindWinningTile(table.WinningTarget(item));
            // ActionHule waits 2+RonDelay for ron; tsumo waits 2.8+RonDelay
            // from the hand's start. Prefab destruction (six seconds) is separate.
            float hold=effect.PlaybackDuration;if(effect.SourceResultDelay.HasValue){float lead=2;if(item.kind=="tsumo"){var hand=WardrobeRuntime.Item(table.Client.TableView,item.seat,"hand");lead=2.8f-SourcePlaybackContracts.HandAction(hand,"Zimo").release-.1f;}hold=Mathf.Max(0,lead)+effect.SourceResultDelay.Value;}winResultReadyAt=Mathf.Max(winResultReadyAt,effect.StartedAt+hold);
            winEffects.Add(effect);SpawnedWinEffects++;
            if(!SuppressShouts&&yakumanCinematic==null){
                var detail=YakumanCinematic.Select(table.Client.TableView,item.seat);
                if(detail!=null){var action=new PublicSound{seat=detail.seat,from=detail.from,tile=detail.tile,kind=detail.ron?"ron":"tsumo",winSource=detail.winSource};yakumanCinematic=new YakumanCinematic();yakumanCinematic.Play(table,detail,action);yakumanStartedAt=effect.StartedAt+2+(effect.SourceResultDelay??0);winResultReadyAt=Mathf.Max(winResultReadyAt,yakumanStartedAt+YakumanCinematic.Duration);}
            }
        }
        void EndWinEffects(){yakumanCinematic?.Dispose();yakumanCinematic=null;foreach(var e in winEffects)if(e!=null){e.gameObject.SetActive(false);Destroy(e.gameObject);}winEffects.Clear();winResultReadyAt=0;}
        void UpdateWinEffects()
        {
            float now=ValidationFreeze?ValidationTime:Time.unscaledTime;
            if(yakumanCinematic!=null){float age=now-yakumanStartedAt;if(age>=YakumanCinematic.Duration){yakumanCinematic.Dispose();yakumanCinematic=null;}else yakumanCinematic.Sample(age);}
            for(int i=winEffects.Count-1;i>=0;i--){
                var e=winEffects[i];if(e==null){winEffects.RemoveAt(i);continue;}
                float age=now-e.StartedAt;
                if(e.NeedsWinningTileBinding)e.BindWinningTile(table.WinningTarget(e.WinningEvent));
                if(age>=0&&!e.SoundTriggered){e.SoundTriggered=true;GetComponent<GameAudio>()?.Cue(e.SoundCue);var w=e.WinningEvent;if(w!=null)firedBursts.Add(w.from+":"+w.winSource+":"+w.tile);}
                e.Sample(age);
                // Continuous emitters have a particle tail beyond the old 1.8 s
                // cutoff. Keep the table visible until that tail really ends.
                if(age>=e.PlaybackDuration&&(e.FixedSourceLifetime||e.ParticleCount==0)||age>=MaxWinEffectHold){e.gameObject.SetActive(false);Destroy(e.gameObject);winEffects.RemoveAt(i);}
            }
        }
        void EndNorthEffects()
        {
            foreach(var petals in northEffects) if(petals!=null) {petals.gameObject.SetActive(false);Destroy(petals.gameObject);}
            northEffects.Clear();
        }
        void UpdateNorthEffects()
        {
            float now=ValidationFreeze?ValidationTime:Time.unscaledTime;
            for(int i=northEffects.Count-1;i>=0;i--)
            {
                var petals=northEffects[i]; float age=petals==null?NorthPetals.Lifetime:now-petals.StartedAt;
                if(age>=NorthPetals.Lifetime) {if(petals!=null){petals.gameObject.SetActive(false);Destroy(petals.gameObject);}northEffects.RemoveAt(i);}
                else petals.Sample(age);
            }
        }
        // A meld lands with the original additive impact flash; it outlives the hand.
        Vector3 MeldImpactPoint(){
            if(current!=null && movingMeld!=null){
                if(current.meldKind=="kakan" && movingMeld.extra!=null)return movingMeld.extra.position+Vector3.up*.06f;
                var right=Quaternion.Euler(0,table.SeatAngle(current.seat),0)*Vector3.right;
                var edge=movingMeld.group.GetComponentsInChildren<BoxCollider>(true).OrderByDescending(c=>Vector3.Dot(c.transform.position,right)).FirstOrDefault();
                if(edge!=null)return edge.transform.position+right*.18f+Vector3.up*.06f;
            }
            return table.MeldPoint(current.seat)+Vector3.up*.06f;
        }
        void SpawnImpact()
        {
            EndImpact();
            impact=new GameObject("APK meld impact").transform;impact.SetParent(transform,false);nativeImpact=impact.gameObject.AddComponent<NativeParticleEffect>();nativeImpact.Initialize("effect_chipeng",(uint)(current.id+1));
            impact.position = MeldImpactPoint();
            impact.rotation = Quaternion.Euler(0,table.SeatAngle(current.seat),0);impact.localScale=Vector3.one*(TableTileGeometry.SourceUnits);
            impactStarted = ValidationFreeze ? ValidationTime : Time.unscaledTime;
        }
        void EndImpact()
        {
            if (impact == null) return;
            var impactRenderer = impact.GetComponent<MeshRenderer>();
            if (impactRenderer != null && impactRenderer.sharedMaterial != null) Destroy(impactRenderer.sharedMaterial);
            Destroy(impact.gameObject); impact = null;nativeImpact=null;
        }
        void UpdateImpact()
        {
            if (impact == null) return;
            float time = (ValidationFreeze ? ValidationTime : Time.unscaledTime) - impactStarted;
            if(nativeImpact!=null){if(current!=null&&movingMeld!=null)impact.position=MeldImpactPoint();nativeImpact.Sample(time);if(time>=1.5f)EndImpact();return;}
            if (time >= .38f) { EndImpact(); return; }
            float k = time / .38f;
            impact.localScale = Vector3.one * Mathf.Lerp(.25f, 1.15f, Mathf.Sqrt(k));
            float fade = 1f - k * k;
            var impactRenderer = impact.GetComponent<MeshRenderer>();
            if (impactRenderer != null && impactRenderer.sharedMaterial != null)
                impactRenderer.sharedMaterial.SetColor("_Tint", new Color(fade, fade * .95f, fade * .82f, 1f));
            impact.rotation = Quaternion.LookRotation(impact.position - table.Camera.transform.position, Vector3.up);
        }
        // Multiple ron (一炮多响.mp4): every winner on the same discard shouts 和 at
        // once. Each winner then gets their own cut-in, equipped effect and
        // cinematic in committed event order before settlement can open.
        readonly Queue<PublicSound> cutIns=new Queue<PublicSound>();
        readonly List<PublicSound> winShouts=new List<PublicSound>();
        void BeginCall(PublicSound item) { call=item; callStarted=Time.unscaledTime;
#if UNITY_EDITOR
            validationCallBegan=ValidationTime;
#endif
            winShouts.Clear();
            if(!IsWin(item))return;
            winShouts.Add(item);
            if(item.kind=="ron"){
                while(callEvents.Count>0&&callEvents.Peek().kind=="ron"&&callEvents.Peek().from==item.from&&callEvents.Peek().tile==item.tile){
                    var other=callEvents.Dequeue();winShouts.Add(other);
                    if(!SuppressShouts&&other.id!=spokenEvent){spokenEvent=other.id;GetComponent<RoleVoice>()?.QueuePresented(room,other);}
                }
            }
            foreach(var w in winShouts)cutIns.Enqueue(w);
        }
        void FinishCall() { call=null;winShouts.Clear(); }
        void ConfigureOverlay()
        {
            overlay.CopyFrom(table.Camera);overlay.cullingMask=1<<14;overlay.clearFlags=CameraClearFlags.Depth;overlay.depth=table.HandCamera.depth+1;
        }
        void LateUpdate() {
            if(overlay!=null && current!=null)ConfigureOverlay();
            winCutIn.Render();
            yakumanCinematic?.Render();
        }
        public void RenderOverlay(RenderTexture texture)
        {
            if(overlay==null || !overlay.enabled)return;ConfigureOverlay();overlay.targetTexture=texture;overlay.Render();overlay.targetTexture=null;
        }
        void Update()
        {
#if UNITY_EDITOR
            if(ValidationSequentialClock&&validationCutInBegan>=0){winCutIn.Freeze=true;winCutIn.FrozenAge=ValidationTime-validationCutInBegan;}
#endif
            StartQueued();
            UpdateImpact(); UpdateNorthEffects(); UpdateWinEffects(); UpdateTsumoTopple();
            float elapsed=HandAge;
            if(current?.kind=="tsumo"&&elapsed>=tsumoPlan.cue&&!tsumoSoundPlayed)PlayLandingSound();
            if (current!=null && elapsed >= PlayLength) { CompleteHandoff(); Finish(); }
            if(cutIns.Count>0 && CallAge>=1.05f && !winCutIn.Active && (cutIns.Peek().kind!="ron" || !WinEffectPlaying && yakumanCinematic==null && (ValidationFreeze?ValidationTime:Time.unscaledTime)>=winResultReadyAt)){
                if(cutIns.Peek().kind=="ron")EndWinEffects();
                var w=cutIns.Dequeue();
                var view=GetComponent<RiichiClient>().TableView;bool banner=WinCutIn.Eligible(view,w.seat);
                var players=view?.players;
                if(banner){winCutIn.Play(players!=null&&w.seat<players.Length?players[w.seat]:null);GetComponent<GameAudio>()?.Cue("cutin");}
                float at=ValidationFreeze?0:Time.unscaledTime;
#if UNITY_EDITOR
                if(ValidationSequentialClock){at=ValidationTime;if(banner){validationCutInBegan=ValidationTime;winCutIn.Freeze=true;winCutIn.FrozenAge=0;}}
#endif
                if(w.kind=="ron")SpawnWin(w,at+(banner?WinCutIn.Duration+.18f:0));
            }
            if (call!=null && CallAge >= 1.05f) FinishCall();
            if (current==null || motion==null || clip==null) return;
            elapsed=HandAge;
            if(GroupCall && meldTarget!=null && !handedOff){
                if(elapsed>=.033f&&!impactQueued){SpawnImpact();impactQueued=true;}
                bool visible=elapsed>=.10f;meldTarget.gameObject.SetActive(visible);
                foreach(var child in meldTarget.GetComponentsInChildren<Transform>())child.gameObject.layer=14;
                Vector3 delta=motion.TransformVector(TilePoint(Mathf.Min(elapsed,Handoff))-TilePoint(SourceHandoff));meldTarget.position=meldFinal+delta;meldTarget.rotation=meldRotation;
            }
            float frame=Mathf.Clamp01(elapsed/ClipLength)*(clip.data.frames-1);int a=(int)frame,b=Mathf.Min(a+1,clip.data.frames-1);float t=frame-a;
            if(characterHand!=null)characterHand.SampleFrame(frame);
            else{
            for(int i=0;i<clip.data.vertices;i++) {clip.frameVertices[i]=Vector3.Lerp(clip.vertices[a][i],clip.vertices[b][i],t);clip.frameNormals[i]=Vector3.Lerp(clip.normals[a][i],clip.normals[b][i],t);}
            ExtendArm(clip);
            mesh.vertices=clip.frameVertices;mesh.normals=clip.frameNormals;mesh.RecalculateBounds();
            }
            if(animatedTile!=null&&(!handedOff||current.kind!="tsumo"))
            {
                // A frame can cross the handoff time. Clamp every carried object
                // to the contact keyframe before revealing its deposited counterpart.
                Vector3 p=TilePoint(Mathf.Min(elapsed,SourceHandoff));
                PositionCarriedTile(p);
                // A declared riichi tile lies sideways in the river, matching CreateTable.
                bool stick=current.kind=="riichi-stick";
                animatedTile.rotation=current.kind=="discard"&&targetTile!=null?targetTile.rotation:current.kind=="nuki" && table.NorthTarget(current.seat,current.nuki)!=null
                    ? table.NorthTarget(current.seat,current.nuki).rotation
                    : current.kind=="tsumo" && targetTile!=null?targetTile.rotation*Quaternion.Euler(90,0,0):Quaternion.Euler(0,table.SeatAngle(current.seat)+(!stick&&current.riichi?90f:0f),0);
                if(current.kind=="discard"&&current.riichi&&clip.data.tileRotations?.Length==clip.data.frames*4){
                    var turn=TileRotation(Mathf.Min(elapsed,SourceHandoff))*Quaternion.Inverse(TileRotation(SourceHandoff));
                    animatedTile.rotation=motion.rotation*turn*Quaternion.Inverse(motion.rotation)*animatedTile.rotation;
                }
                // Tsumo carries the tile standing with its back to the winner; after
                // contact it topples toward the winner face up (UpdateTsumoTopple).
            }
            if(current.kind=="discard"&&current.riichi&&!riichiVisualAttempted&&elapsed>=RiichiEffectAt){
                riichiVisualAttempted=true;riichiVisual.TryPlay(current,animatedTile,ValidationFreeze?ValidationTime:Time.unscaledTime);
            }
            if (elapsed>=Handoff) CompleteHandoff();
        }
        static string CallArt(string kind)
        {
            switch(kind) {case "chi":return "shout_chi";case "pon":return "shout_peng";case "kan":return "shout_gang";case "nuki":return "shout_babei";case "riichi":case "double-riichi":return "shout_lizhi";case "ron":return "show_rong";case "tsumo":return "show_zimo";default:return null;}
        }
        public void DrawCall(float width,float height)
        {
            if(yakumanCinematic?.Fullscreen==true){yakumanCinematic.Draw();return;}
            if(winCutIn.Active){winCutIn.Draw();return;}
            if (call==null) return;
            if(IsWin(call)){
                if(winShouts.Count==0)NativeAnnouncements.DrawWin(call.kind,table.PhysicalSeat(call.seat),width,height,CallAge);
                else for(int i=0;i<winShouts.Count;i++)NativeAnnouncements.DrawWin(winShouts[i].kind,table.PhysicalSeat(winShouts[i].seat),width,height,CallAge,i==0);
                return;}
            string name=CallArt(call.kind);if(name==null)return;
            float time=CallAge;
            var players=GetComponent<RiichiClient>().TableView?.players;
            nativeCallouts.Draw(name,table.PhysicalSeat(call.seat),width,height,time,players!=null&&call.seat<players.Length?players[call.seat]:null);
        }
#if UNITY_EDITOR
        public void ValidationPlay(int seat,string kind,string tile=null,bool riichi=false,int riverIndex=0)
        {
            Finish();FinishCall();winCutIn.Reset();cutIns.Clear();EndNorthEffects();EndWinEffects();winningBursts.Clear();firedBursts.Clear();ClearQueuedHands();callEvents.Clear();ValidationFreeze=true;ValidationTime=.28f;
            Begin(new PublicSound {seat=seat,kind=kind,tile=tile,riichi=riichi,riverIndex=riverIndex});
            if (CallArt(kind)!=null) BeginCall(new PublicSound {seat=seat,kind=kind,tile=tile,riichi=riichi});
        }
        public bool ValidationRiichiDiscard => current != null && current.kind=="discard" && current.riichi;
        public string ValidationKind => current==null?null:current.kind;
        public float ValidationPlayLength => PlayLength;
        public float ValidationHandoff => Handoff;
        public float ValidationTsumoCue=>tsumoPlan?.cue??0;
        public float ValidationTsumoRelease=>tsumoPlan?.release??0;
        public bool ValidationHandedOff=>handedOff;
        public float ValidationRiichiCue => RiichiEffectAt;
        public Transform ValidationAnimatedTile => animatedTile;
        public Transform ValidationImpact => impact;
        public Transform ValidationTarget => targetTile!=null?targetTile:targetStick!=null?targetStick:northTarget!=null?northTarget:meldTarget;
        public WinTileEffect ValidationWin => winEffects.LastOrDefault();
        public NorthPetals ValidationPetals => northEffects.LastOrDefault();
        public string ValidationCallKind => call==null?null:call.kind;
        public float ValidationCallAlpha => call==null?0f:Mathf.Clamp01(CallAge/.12f);
        public string ValidationMotion=>current==null?null:activeMotionResource;
#endif
        void OnDestroy() {nativeCallouts.Dispose();winCutIn.Reset(); Finish();FinishCall();EndImpact();EndNorthEffects();EndWinEffects();if(overlay!=null)Destroy(overlay.gameObject);if(mesh!=null)Destroy(mesh);if(body!=null)Destroy(body);if(nails!=null)Destroy(nails); }
    }
}
