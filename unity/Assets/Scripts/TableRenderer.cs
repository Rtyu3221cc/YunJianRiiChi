using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace YunJian.Riichi
{
    public class TableRenderer : MonoBehaviour
    {
        public RiichiClient Client;
        public Camera Camera { get; private set; }
        public Camera HandCamera { get; private set; }
        OriginalTiles original;
        string wardrobeTileKey;
        Transform clothSurface;
#if UNITY_EDITOR
        public Texture ValidationCloth=>felt.mainTexture;
        public string ValidationTileWardrobeKey=>wardrobeTileKey;
        public bool ValidationHandVisible(int index)=>handTiles[index].gameObject.activeSelf;
        public float ReviewHandDelta=-1;
#endif
        public TableTileGeometry Geometry => original.Geometry;
        readonly ReferenceScoreHub scoreHub = new ReferenceScoreHub();
        // Outside OnGUI this also re-renders a shining preview; inside it only reads.
        public Texture DoraTexture(string tile,bool match=false) => original.DoraTexture(tile,match,state!=null&&IsDora(tile),!OriginalTiles.InGui);
        // Render the indicator and settlement dora/ura previews before the GUI pass reads them.
        void RefreshDoraPreviews()
        {
            if(state==null || (state.phase!="play" && state.phase!="reaction" && state.phase!="result"))return;
            original.DoraTexture(null,false,false,true);
            foreach(string indicator in state.indicators??new string[0])original.DoraTexture(indicator,IsMatchingTile(indicator),IsDora(indicator),true);
            foreach(var detail in state.result?.details??new WinDetail[0])foreach(string tile in detail.ura??new string[0])original.DoraTexture(tile,false,IsDora(tile),true);
        }
        static readonly string[] AllFaces="m0 m1 m2 m3 m4 m5 m6 m7 m8 m9 p0 p1 p2 p3 p4 p5 p6 p7 p8 p9 s0 s1 s2 s3 s4 s5 s6 s7 s8 s9 z1 z2 z3 z4 z5 z6 z7".Split(' ');
        public bool IsDora(string tile){
            if(string.IsNullOrEmpty(tile))return false;if(tile.Length>1&&tile[1]=='0')return true;
            foreach(string indicator in state.indicators??new string[0]){
                int value=indicator[1]-'0';if(value==0)value=5;int next=indicator[0]=='z'?(value<=4?value%4+1:(value-4)%3+5):state.n==3&&indicator[0]=='m'?(value==1?9:1):value%9+1;
                if(tile==indicator[0].ToString()+next)return true;
            }return false;
        }
        public Texture HandTexture(string tile) => original.HandTexture(tile);
        Transform content;
        RoomView state;
        readonly Dictionary<string, Material> faces = new Dictionary<string, Material>();
        readonly Dictionary<string, Texture2D> portraits = new Dictionary<string, Texture2D>();
        readonly List<Transform> handTiles = new List<Transform>();
        readonly List<int> handTileIds=new List<int>();
        readonly HashSet<int> submittedHidden=new HashSet<int>();
        bool handDrawGap;
        readonly List<Vector3> handBase = new List<Vector3>();
        readonly HandOpening opening = new HandOpening();
        public bool ArrangingHand => opening.Active;
        public HandOpening Opening => opening;
        Material ivory, frame, felt, red, gold, contactShadow;
        Mesh shadowQuad;
        Vector2 shadowFootprint;
        Font font;
        Transform cameraHand;
        Transform responseTarget;
        Transform responseGlow;int responseSeat,responseIndex;
        readonly List<Tuple<Transform,string>> exposedTiles=new List<Tuple<Transform,string>>();
        string selectedTile;
        public bool IsMatchingTile(string tile) => selectedTile!=null && TileKind(tile)==selectedTile;
        static string TileKind(string tile) => string.IsNullOrEmpty(tile)?null:tile.Replace("0","5");
        string drawKey;float drawBegan;
#if UNITY_EDITOR
        public float ReviewRevealTime=-1;
#endif
        float RevealNow {
            get {
#if UNITY_EDITOR
                if(ReviewRevealTime>=0)return ReviewRevealTime;
#endif
                return Time.unscaledTime;
            }
        }
        readonly List<Tuple<Transform,Vector3>> drawTiles=new List<Tuple<Transform,Vector3>>();
        // Per-tile start delay (same index as drawTiles): exhaustive draw lays hands down seat by seat.
        readonly List<float> drawDelays=new List<float>();
        // Standing angle about the row axis before lay-down (same index as drawTiles).
        // Shown tiles stand at -90 and fall back face up. Concealed (noten) tiles
        // stand at +90 with their face toward their owner and tip forward face
        // down, so other players never see the faces.
        readonly List<float> drawStanding=new List<float>();
        readonly List<Transform> winningRows=new List<Transform>();
        readonly Dictionary<int,Transform> standingHands=new Dictionary<int,Transform>();
        sealed class OpponentRow {public Transform root;public int seat,count;public bool selfDraw;}
        readonly List<OpponentRow> opponentRows=new List<OpponentRow>();
        public Rect HandScreenBounds(bool stable=false)
        {
            if(handTiles.Count==0)return new Rect();
            Vector2 min=new Vector2(float.MaxValue,float.MaxValue),max=new Vector2(float.MinValue,float.MinValue);
            for(int i=0;i<handTiles.Count;i++){var hand=handTiles[i];var b=hand.GetComponent<Renderer>().bounds;
                if(stable&&cameraHand!=null&&i<handBase.Count)b.center+=cameraHand.TransformPoint(handBase[i])-hand.position;
                foreach(int x in new[]{-1,1})foreach(int y in new[]{-1,1}){
                    var p=HandCamera.WorldToScreenPoint(b.center+Vector3.Scale(b.extents,new Vector3(x,y,0)));
                    min=Vector2.Min(min,p);max=Vector2.Max(max,p);
                }
            }
            return Rect.MinMaxRect(min.x,min.y,max.x,max.y);
        }
        void UpdateDrawReveal()
        {
            if(drawTiles.Count==0)return;
            var fx=GetComponent<TableEffects>();
            if(drawBegan<0){
                // Another player's tsumo: the slam lands on a standing hand and the
                // row is shown with the burst (or once the presentation ends).
                var wins=state?.phase=="result"&&state.result!=null&&!state.result.draw?state.result.details??new WinDetail[0]:new WinDetail[0];
                bool opponentTsumo=wins.Length>0&&wins.All(d=>!d.ron&&d.seat!=state.you);
                bool waiting=opponentTsumo?!wins.Any(d=>fx.BurstFired(d.seat+":"+d.winSource+":"+d.tile))&&fx.ShowWinPresentation:fx.HasPendingActions && !fx.WinActionStarted;
                if(waiting){SampleDrawReveal(0,false);return;}drawBegan=RevealNow;GetComponent<GameAudio>()?.DrawReveal(drawKey);}
            SampleDrawReveal(RevealNow-drawBegan,true);
        }
        void SampleDrawReveal(float age,bool started)
        {
            bool selfWinner=state?.phase=="result" && (state.result?.details??new WinDetail[0]).Any(d=>d.seat==state.you);
            // The camera-space hand and the table row swap on the same frame
            // (no fade): the recordings show a cut from standing to flat.
            if(started&&cameraHand!=null && selfWinner)cameraHand.gameObject.SetActive(false);
            if(started){
                foreach(var detail in state.result?.details??new WinDetail[0])if(standingHands.TryGetValue(detail.seat,out var standing))standing.gameObject.SetActive(false);
                foreach(var row in winningRows)row.gameObject.SetActive(true);
            }
            for(int i=0;i<drawTiles.Count;i++){
                var tile=drawTiles[i];float t=HandRevealMotion.Progress(age-(i<drawDelays.Count?drawDelays[i]:0));
                tile.Item1.localRotation=Quaternion.Euler((i<drawStanding.Count?drawStanding[i]:-90)*(1-t),0,0);
                tile.Item1.localPosition=tile.Item2+Vector3.up*tile.Item1.GetComponent<BoxCollider>().size.z*.5f*Mathf.Max(0,1-t);
            }
        }
        Transform selfMelds;
        readonly List<Transform> exposedGroups=new List<Transform>();
        readonly Dictionary<Mesh,Vector3[]> tileVertices=new Dictionary<Mesh,Vector3[]>();
        readonly Dictionary<int, List<Transform>> riverTiles = new Dictionary<int, List<Transform>>();
        readonly Dictionary<int, Transform> stickAnchors = new Dictionary<int, Transform>();
        readonly Dictionary<int, Transform> meldAnchors = new Dictionary<int, Transform>();
        public sealed class MeldVisual {public Transform group,anchor,extra;public string value;public Vector3 extraRest;}
        readonly Dictionary<int,List<MeldVisual>> meldGroups=new Dictionary<int,List<MeldVisual>>();
        public MeldVisual EventMeld(PublicSound e){
            if(!meldGroups.TryGetValue(e.seat,out var list)||list.Count==0)return null;
            if(!string.IsNullOrEmpty(e.meld)){var exact=list.FirstOrDefault(m=>m.value==e.meld);if(exact!=null)return exact;}
            return list[list.Count-1];
        }
        readonly Dictionary<int, List<Transform>> northTiles = new Dictionary<int, List<Transform>>();
        readonly Dictionary<int, Transform> winningTiles = new Dictionary<int, Transform>();

        void Awake()
        {
            var cameraObject = new GameObject("TableCamera"); Camera = cameraObject.AddComponent<Camera>();
            cameraObject.AddComponent<AudioListener>();
            const float sourceUnits = TableTileGeometry.SourceUnits;
            Camera.transform.position = new Vector3(0, .846f, -.882f) * sourceUnits;
            Camera.transform.rotation = new Quaternion(.398749113f, 0, 0, .917060137f);
            Camera.fieldOfView = 28; Camera.nearClipPlane = .1f; Camera.farClipPlane = 50;
            Camera.clearFlags = CameraClearFlags.SolidColor; Camera.backgroundColor = Color.black;
            Camera.allowMSAA = true; QualitySettings.antiAliasing = 4;
            QualitySettings.anisotropicFiltering=AnisotropicFiltering.ForceEnable;
            Camera.cullingMask &= ~((1 << 12) | (1 << 13) | (1 << 14) | (1 << 15) | (1 << WinCutIn.CompositionLayer));
            HandCamera = new GameObject("Original orthographic hand camera").AddComponent<Camera>();
            HandCamera.transform.position = new Vector3(0, 0, -30);
            HandCamera.orthographic = true; HandCamera.orthographicSize = 9;
            HandCamera.clearFlags = CameraClearFlags.Depth; HandCamera.depth = Camera.depth + 1;
            HandCamera.cullingMask = 1 << 12; HandCamera.allowMSAA = true;
            // The Catfood tile shaders only read the direction of scene_mj/light.
            Shader.SetGlobalVector("_MjLightDir", TableLook.LightDirection);
            original = new OriginalTiles();
            wardrobeTileKey=WardrobeSelection.Get("tileFace").id+"/"+WardrobeSelection.Get("tileBack").id;
            // GUI panels (chi choices, waits, settlement) read these; render them up front.
            original.HandTexture(null); foreach (var face in AllFaces) original.HandTexture(face);
            new GameObject("Original room sun_shine").AddComponent<SunShine>();
            var lamp = new GameObject("SoftLight").AddComponent<Light>(); lamp.type = LightType.Directional;
            lamp.transform.rotation = Quaternion.Euler(65, -22, 0); lamp.intensity = .8f;
            lamp.shadows = LightShadows.Soft; lamp.shadowStrength = .6f; lamp.shadowBias = .015f;
            QualitySettings.shadowDistance = 25;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.42f, .40f, .38f);
            ivory = Material("Ivory", new Color(.90f, .89f, .85f));
            var tileShadow = TableLook.TileShadow; shadowFootprint = TableLook.ShadowFootprint;
            contactShadow = new Material(Shader.Find("YunJian/TileShadow")) { mainTexture = Resources.Load<Texture2D>("Majsoul/TableLook/" + tileShadow.texture) };
            contactShadow.SetColor("_Tint", TableLook.ColorOf(tileShadow.tint));
            shadowQuad = new Mesh { name = "Original effect_shadow plane",
                vertices = new[] { new Vector3(-.5f,0,-.5f), new Vector3(-.5f,0,.5f), new Vector3(.5f,0,.5f), new Vector3(.5f,0,-.5f) },
                uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right }, triangles = new[] { 0,1,2,0,2,3 } };
            shadowQuad.RecalculateBounds();
            frame = Material("Frame", new Color(.13f, .08f, .12f));
            red = Material("RiichiDot", new Color(.76f, .09f, .12f)); gold = Material("Selection", new Color(1, .73f, .2f));
            felt = new Material(Shader.Find("YunJian/TableCloth"));
            var texture = WardrobeCatalog.Texture(WardrobeSelection.Get("cloth")?.texture)??Resources.Load<Texture2D>("Majsoul/Table/cloth-chigua");
            if (texture != null) { felt.mainTexture = texture; felt.mainTextureScale = new Vector2(-1, -1); felt.mainTextureOffset = Vector2.one; }
            var baseRoot = new GameObject("Table").transform;
            // Extend the surface beyond the camera, like a seated player's view.
            // The original texture was forced onto a rectangle; keep its source aspect.
            Cube("Wood frame", baseRoot, new Vector3(0, -.22f, 0), new Vector3(15.8f, .3f, 15.8f), frame);
            float clothAspect = texture != null ? texture.width / (float)texture.height : 1;
            clothSurface=Cube("Cloth", baseRoot, new Vector3(0, -.045f, 0), new Vector3(15.8f, .09f, 15.8f / clothAspect), felt).transform;
            font = Resources.Load<Font>("Majsoul/Font/game") ?? Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "Noto Sans CJK SC", "sans-serif" }, 32);
            content = new GameObject("PublicTableState").transform;
        }
        Material Material(string name, Color color)
        {
            var shader = Shader.Find("Standard") ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Unlit/Color");
            var mat = new Material(shader) { name = name, color = color };
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", .18f);
            return mat;
        }
        GameObject Cube(string name, Transform parent, Vector3 position, Vector3 size, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube); go.name = name; go.transform.SetParent(parent, false);
            go.transform.localPosition = position; go.transform.localScale = size; go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }
        public Texture2D TileTexture(string tile) => Resources.Load<Texture2D>("Majsoul/TableTiles/" + tile) ?? Resources.Load<Texture2D>("Majsoul/Tiles/" + tile);
        public Texture2D Portrait(PlayerView p)
        {
            if (!string.IsNullOrEmpty(p.avatar))
            {
                if (portraits.TryGetValue(p.avatar, out var cached)) return cached;
                try
                {
                    if (!p.avatar.StartsWith("data:image/jpeg;base64,") || p.avatar.Length > 12288) throw new Exception();
                    var t = new Texture2D(2, 2); if (!t.LoadImage(Convert.FromBase64String(p.avatar.Substring(p.avatar.IndexOf(',') + 1)))) throw new Exception();
                    portraits[p.avatar] = t; return t;
                }
                catch { /* Keep default avatar for malformed saved data. */ }
            }
            var skin=CharacterRoster.Skin(p.character,p.skin);
            return CharacterRoster.DisplayTexture("Skins/"+skin.id+"/smallhead",true)??CharacterPackService.Thumbnail(p.character)??CharacterPackService.Thumbnail("yiji");
        }
        public void Clear(bool resetOpening=true,bool keepHand=false)
        {
            if(resetOpening){opening.Reset();foreach(var standing in standingHands.Values)if(standing!=null){standing.gameObject.SetActive(false);Destroy(standing.gameObject);}standingHands.Clear();}
            opponentRows.RemoveAll(row=>row.root==null || !standingHands.Values.Contains(row.root));
            foreach (Transform t in content) { if(keepHand && t==cameraHand || standingHands.Values.Contains(t))continue;t.gameObject.SetActive(false); Destroy(t.gameObject); }
            exposedTiles.Clear();exposedGroups.Clear();selectedTile=null;if(!keepHand){handTiles.Clear();handTileIds.Clear();submittedHidden.Clear();handBase.Clear();cameraHand=null;}drawTiles.Clear();drawDelays.Clear();drawStanding.Clear();winningRows.Clear(); riverTiles.Clear(); stickAnchors.Clear(); meldAnchors.Clear(); northTiles.Clear(); northBase.Clear(); winningTiles.Clear(); responseTarget = null; selfMelds = null; state = null;
        }
        // Seats occupy fixed chairs. Sanma leaves chair 3 unoccupied.
        public static int PhysicalSeat(int seat, int you) => (seat - you + 4) % 4;
        public int PhysicalSeat(int seat) => PhysicalSeat(seat, state.you);
        float Angle(int seat)
        {
            switch (PhysicalSeat(seat))
            {
                case 1: return -90;
                case 2: return 180;
                case 3: return 90;
                default: return 0;
            }
        }
        public float SeatAngle(int i) => Angle(i);
        public Transform CreateEffectTile(string tile,Transform target=null){var result=original.CreateTable(null,tile,Vector3.zero);if(target!=null)TableTileGeometry.CopyShape(target,result);return result;}
        // Original effect_chipeng ('ci' particle, effect_fulu/bang) is an additive flash;
        // the shader's _Tint scales it to nothing for the fade-out. See
        // Actions/meld-effect-provenance.json.
        Mesh impactMesh;
        public Transform CreateMeldImpact()
        {
            if (impactMesh == null)
            {
                impactMesh = new Mesh { name = "Meld impact quad",
                    vertices = new[] { new Vector3(-.5f,-.5f,0), new Vector3(-.5f,.5f,0), new Vector3(.5f,.5f,0), new Vector3(.5f,-.5f,0) },
                    uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right },
                    triangles = new[] { 0,1,2,0,2,3 } };
                impactMesh.RecalculateBounds();
            }
            var root = new GameObject("Meld impact").transform;
            root.gameObject.AddComponent<MeshFilter>().sharedMesh = impactMesh;
            var renderer = root.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = new Material(Shader.Find("YunJian/ResponseGlow")) { mainTexture = Resources.Load<Texture2D>("Majsoul/Actions/meld-bang") };
            renderer.shadowCastingMode = ShadowCastingMode.Off; renderer.receiveShadows = false;
            return root;
        }
        // The carried stick mirrors the deposited one so the hand-off is seamless.
        Vector3 StickSlot(int seat){
            // Centres of the four recessed tracks in the original 256px plate.
            var dir=Quaternion.Euler(0,Angle(seat),0)*Vector3.back;
            var pixel=Mathf.Abs(dir.x)>.5f?new Vector2(dir.x>0?232:26,128):new Vector2(128,dir.z>0?27:232);
            return content.TransformPoint(new Vector3((pixel.x/256-.5f)*ReferenceScoreHub.Size,.105f,(.5f-pixel.y/256)*ReferenceScoreHub.Size));
        }
        void CenterStickInSlot(Transform stick)
        {
            var meshes=stick.GetComponentsInChildren<MeshRenderer>().Where(r=>r.enabled&&r.gameObject.activeInHierarchy&&!WardrobeModelVisual.IsShadow(r)).ToArray();
            if(meshes.Length==0)return;
            var solids=meshes.Where(r=>r.sharedMaterials.Any(m=>m!=null&&m.renderQueue<3000)).ToArray();
            var body=solids.Length>0?solids:meshes;var b=body[0].bounds;foreach(var r in body.Skip(1))b.Encapsulate(r.bounds);
            var target=stick.position;var eye=Camera.transform.position;
            // A thick ornament sits above the plane. Follow the camera ray so its visible
            // centre stays on the plate's slot instead of drifting upwards on the far side.
            var desired=eye+(target-eye)*((b.center.y-eye.y)/(target.y-eye.y));
            var shift=desired-b.center;shift.y=0;stick.position+=shift;
        }
        public Transform CreateEffectStick(int seat=-1)
        {
            var root = new GameObject("Carried riichi stick").transform;
            var choice=WardrobeRuntime.Item(Client.TableView,seat,"stick");if(choice?.HasModel==true){
                // A pack that vanished after verification must not abort the whole table render.
                var visual=root.gameObject.AddComponent<WardrobeModelVisual>();
                try{visual.Initialize(choice,.74f);return root;}
                catch(InvalidOperationException error){Debug.LogWarning(error.Message);Destroy(visual);}
            }
            Cube("Riichi 1000", root, Vector3.zero, new Vector3(.74f, .045f, .075f), ivory);
            Cube("Red dot", root, new Vector3(0, .024f, 0), new Vector3(.045f, .004f, .045f), red);
            return root;
        }
        public Transform FindDiscard(int seat, string tile, int riverIndex=0)
        {
            // New hosts identify the exact committed river slot (one-based), including
            // multiple discards queued between two polls. Called tiles never qualify.
            if(state==null || seat<0 || seat>=state.players.Length)return null;
            if(riverIndex>0){
                var history=state.players[seat].river;int raw=riverIndex-1;
                if(raw>=history.Length || history[raw].called || history[raw].tile!=tile)return null;
                int visible=history.Take(raw).Count(t=>!t.called);
                return riverTiles.TryGetValue(seat,out var rendered) && visible<rendered.Count?rendered[visible]:null;
            }
            // Legacy hosts can only identify the current last discard.
            if(state.last==null || state.last.from!=seat || state.last.tile!=tile) return null;
            var river=state.players[seat].river;
            if(river.Length==0 || river[river.Length-1].called || river[river.Length-1].tile!=tile) return null;
            if (!riverTiles.TryGetValue(seat,out var tiles)) return null;
            return tiles.LastOrDefault(t=>t!=null && t.name.EndsWith(" "+tile,StringComparison.Ordinal));
        }
        public Vector3 DiscardPoint(int seat,string tile,int riverIndex=0)
        {
            Transform target=riverIndex>0?FindDiscard(seat,tile,riverIndex):null;
            if(riverIndex==0 && riverTiles.TryGetValue(seat,out var tiles))target=tiles.LastOrDefault(t=>t!=null && t.name.EndsWith(" "+tile,StringComparison.Ordinal));
            return target!=null?target.position:Quaternion.Euler(0,Angle(seat),0)*new Vector3(-.895f,0,-1.48f);
        }
        public Transform ResponseTarget => responseTarget!=null&&responseTarget.gameObject.activeInHierarchy&&!GetComponent<TableEffects>().AwaitingDiscard(responseSeat,responseIndex)?responseTarget:null;
#if UNITY_EDITOR
        public bool ValidationLegacyMeldFit;
        public bool ValidationPreviousMeldPosition;
        public bool ValidationPrevious0533Layout;
        public Rect? ValidationSafeArea;
        public bool ValidationStandingHandVisible=>cameraHand!=null && cameraHand.gameObject.activeInHierarchy;
        public bool ValidationWinningRowVisible=>winningRows.Any(r=>r!=null && r.gameObject.activeInHierarchy);
        // 0 = playable, 1 = dimmed by the riichi declaration filter.
        public float ValidationHandDim(int index)
        {
            if (index < 0 || index >= handTiles.Count) return -1f;
            var renderer = handTiles[index].GetComponentInChildren<MeshRenderer>();
            if (renderer == null) return -1f;
            var block = new MaterialPropertyBlock(); renderer.GetPropertyBlock(block);
            return block.GetFloat("_Dim");
        }
        public Vector3 ValidationHandPosition(int index)=>handTiles[index].localPosition;
        public Vector3 ValidationHandBase(int index)=>handBase[index];
        public float ValidationHandOpacity(int index){var b=new MaterialPropertyBlock();handTiles[index].GetComponent<MeshRenderer>().GetPropertyBlock(b);return b.GetFloat("_Opacity");}
        public int ValidationHandCount => handTiles.Count;
        public int ValidationMatchCount => exposedTiles.Count(x=>OriginalTiles.IsMatchedModel(x.Item1));
        public bool ValidationMatchesOnlyFaces => exposedTiles.Where(x=>OriginalTiles.IsMatchedModel(x.Item1)).All(x=>x.Item1.Find("Original tile").localRotation==Quaternion.identity);
#endif
        // Room.view() returns options for this client alone, and the engine creates
        // them only when a call is legal; a lone 'pass' is not a call.
        bool SelfCanCall => state.options != null && state.options.Any(o => o.kind != "pass");
        // The deposited riichi stick and the newest meld are the anchors that the hand
        // animations carry their object to.
        public Transform StickTarget(int seat) => stickAnchors.TryGetValue(seat, out var stick) ? stick : null;
        public Vector3 StickPoint(int seat) { var stick = StickTarget(seat); return stick != null ? stick.position : StickSlot(seat); }
        // A committed nuki event carries a one-based extraction count. Older hosts
        // omit it, in which case their newest North remains a compatible target.
        public Transform NorthTarget(int seat, int extraction = 0)
        {
            if (!northTiles.TryGetValue(seat, out var tiles) || tiles.Count == 0) return null;
            int index = extraction > 0 ? extraction - 1 : tiles.Count - 1;
            return index >= 0 && index < tiles.Count ? tiles[index] : null;
        }
        public Vector3 NorthPoint(int seat, int extraction = 0)
        {
            var tile = NorthTarget(seat, extraction);
            return tile != null ? tile.position : Quaternion.Euler(0, Angle(seat), 0) * new Vector3(-2.95f, .02f, -3.10f);
        }
        public Transform MeldTarget(int seat) => meldAnchors.TryGetValue(seat, out var meld) ? meld : null;
        public Vector3 MeldPoint(int seat) { var meld = MeldTarget(seat); return meld != null ? meld.position : Quaternion.Euler(0, Angle(seat), 0) * new Vector3(0, .02f, -4.15f); }
        public static RiverTile[] VisibleRiver(PlayerView player) => player.river.Where(r=>!r.called).ToArray();
        public static bool RiichiSideways(PlayerView player,int rawIndex){
            bool pending=false;for(int i=0;i<player.river.Length;i++){var tile=player.river[i];if(tile.riichi)pending=true;if(i==rawIndex)return pending;if(pending&&!tile.called)pending=false;}return false;
        }
        Transform Seat(int i)
        {
            var t = new GameObject("Seat " + i).transform; t.SetParent(content, false); t.localRotation = Quaternion.Euler(0, Angle(i), 0); return t;
        }
        public Vector3 SeatAnchor(int i)
        {
            float angle = Angle(i);
            var local = i == state.you ? new Vector3(-3.8f, .15f, -2.8f) : new Vector3(-2.9f, .15f, -3.7f);
            return Quaternion.Euler(0, angle, 0) * local;
        }
        void LateUpdate() {ReflowHandOrder(); opening.Apply(handTiles,handBase,GetComponent<GameAudio>());UpdateDrawReveal();ApplyDeferredDraw();TickHandLayout();RefreshHandChoices();FitCamera(Screen.width / (float)Screen.height);Client?.RefreshHandDragVisual();RefreshDoraPreviews();if(responseGlow!=null)responseGlow.gameObject.SetActive(ResponseTarget!=null); }
        public bool DrawDeferred {get;private set;}
        public bool RevealingDraw {get;private set;}
        string ownDrawKey;float ownDrawAt=-1;
        bool snapOwnDraw;
        void ApplyDeferredDraw(){
            bool snapshot=snapOwnDraw;snapOwnDraw=false;
            if(state?.phase=="result"){RevealingDraw=false;DrawDeferred=false;return;}
            DrawDeferred=state!=null && state.phase=="play" && state.turn==state.you && !string.IsNullOrEmpty(state.drawn) && !opening.Active && GetComponent<TableEffects>().HasPendingActions;
            RevealingDraw=false;
            if(state==null || state.phase!="play" || state.turn!=state.you || string.IsNullOrEmpty(state.drawn) || handTiles.Count==0){ownDrawKey=null;ownDrawAt=-1;return;}
            string next=state.audioRoom+":"+state.handSeq+":"+state.round+":"+state.honba+":"+state.players.Sum(p=>p.river.Length)+":"+state.players[state.you].nuki+":"+state.players[state.you].melds.Length+":"+state.drawn;
            if(next!=ownDrawKey){ownDrawKey=next;ownDrawAt=-1;}
            float now=state.replay?RevealNow:Time.unscaledTime;
            if(opening.Active){ownDrawAt=now-.16f;return;}
            if(snapshot){DrawDeferred=false;ownDrawAt=now-.17f;}
            else if(DrawDeferred)ownDrawAt=-1;else if(ownDrawAt<0)ownDrawAt=now;
            float t=DrawDeferred?0:Mathf.Clamp01((now-ownDrawAt)/.16f);RevealingDraw=DrawDeferred || t<1;
            int drawnIndex=state.spectator?handTiles.Count-1:Client.LocalDrawnIndex;if(drawnIndex<0||drawnIndex>=handTiles.Count)return;
            var tile=handTiles[drawnIndex];var renderer=tile.GetComponent<MeshRenderer>();var block=new MaterialPropertyBlock();renderer.GetPropertyBlock(block);block.SetFloat("_Opacity",t);renderer.SetPropertyBlock(block);
            if(!Client.IsDraggingHandId(handTileIds[drawnIndex])){var pos=tile.localPosition;pos.x=handBase[drawnIndex].x+.4f*(1-Mathf.SmoothStep(0,1,t));tile.localPosition=pos;}
        }
        public static Choice HandChoice(RoomView view,string face,bool drawn,bool riichiMode){
            var options=view.options??new Choice[0];bool riichi=riichiMode && options.Any(o=>o.kind=="riichi");
            var matching=options.Where(o=>o.kind==(riichi?"riichi":"discard") && o.tile==face).ToArray();
            var exact=matching.FirstOrDefault(o=>(o.id??"").TrimEnd('*').EndsWith("_",StringComparison.Ordinal)==drawn);
            // A unique physical tile is unambiguous even when an older host omits
            // the tsumogiri marker; never manufacture an action absent from options.
            return exact??(drawn && view.hand.Count(t=>t==face)==1?matching.FirstOrDefault():null);
        }
        void RefreshHandChoices(){
            if(state==null || state.spectator || (state.phase!="play" && state.phase!="reaction"))return;
            var view=Client.State??state;bool choosing=(view.options??new Choice[0]).Any(o=>o.kind==(Client.RiichiMode && view.options.Any(a=>a.kind=="riichi")?"riichi":"discard"));
            bool ready=!opening.Active && !GetComponent<TableEffects>().HasPendingActions && !RevealingDraw;
            for(int i=0;i<handTiles.Count;i++){
                bool drawn=Client.LocalHandIsDrawn(i);string face=HandFace(i);var choice=HandChoice(view,face,drawn,Client.RiichiMode);
                bool special=view.players[view.you].riichi>0 && (drawn || view.options.Any(o=>(o.kind=="kan" && (o.meld??"").Skip(1).Any(d=>char.IsDigit(d)&&TileKind(o.meld[0].ToString()+d)==TileKind(face))) || (o.kind=="nuki" && face=="z4")));
                var renderer=handTiles[i].GetComponent<MeshRenderer>();var block=new MaterialPropertyBlock();renderer.GetPropertyBlock(block);block.SetFloat("_Dim",ready && choosing && choice==null && !special?1:0);renderer.SetPropertyBlock(block);
                var target=handTiles[i].GetComponent<TileTarget>();if(target==null)target=handTiles[i].gameObject.AddComponent<TileTarget>();target.Index=i;target.Action=choice?.id;
                foreach(var collider in handTiles[i].GetComponentsInChildren<Collider>())collider.enabled=ready;
            }
        }
        public void FitCamera(float aspect)
        {
            // Preserve vertical composition on phones; fit the side hands on 16:9.
            Camera.fieldOfView = 2 * Mathf.Atan(Mathf.Tan(28 * Mathf.Deg2Rad / 2) * Mathf.Max(1, 1.9f / aspect)) * Mathf.Rad2Deg;
            // Without a foreground hand no group is moved, so the native positions apply.
            if (cameraHand == null) {AlignOpponentRows();return;}
            Rect safe = Screen.safeArea;
#if UNITY_EDITOR
            if(ValidationSafeArea.HasValue)safe=ValidationSafeArea.Value;
#endif
            float safeWidth = safe.width / Screen.width, safeHeight = safe.height / Screen.height;
            float handSpan = Mathf.Max(1, handTiles.Count) * OriginalTiles.HandWidth + .4f;
            // Source hand camera: orthographic size 9, 2.54-high quad, x scale .62.
            HandCamera.orthographicSize = 9;
            float scale = Mathf.Min(safeHeight, 18 * aspect * safeWidth * .9f / handSpan);
            // The cloth/hub camera uses the whole viewport. An asymmetric phone
            // safe area must constrain clipping, rather than move the table axis.
            float centerX = Camera.WorldToScreenPoint(Vector3.zero).x;
#if UNITY_EDITOR
            if(ValidationPrevious0533Layout)centerX=safe.center.x;
#endif
            // Keep the native quad height. Public edge groups yield space when
            // their silhouettes would otherwise force the foreground hand to shrink.
            var restored=new List<Tuple<Transform,Vector3>>();
            if(meldGroups.TryGetValue(state.you,out var ownGroups))foreach(var meld in ownGroups){restored.Add(Tuple.Create(meld.group,meld.group.localPosition));meld.group.localPosition=Vector3.zero;if(meld.extra!=null){restored.Add(Tuple.Create(meld.extra,meld.extra.localPosition));meld.extra.localPosition=meld.extraRest;}}
            foreach(var group in exposedGroups){group.localPosition=Vector3.zero;group.localScale=Vector3.one;}
            float meldBottom=.85f;
#if UNITY_EDITOR
            if(ValidationLegacyMeldFit)meldBottom=.32f;
#endif
            float meldBottomPixel=safe.yMin+meldBottom*scale/18*Screen.height-15;
#if UNITY_EDITOR
            if(ValidationPreviousMeldPosition)meldBottomPixel+=7;
            if(ValidationPrevious0533Layout)meldBottomPixel+=8;
#endif
            AlignSelfMelds(Mathf.Max(safe.yMin,meldBottomPixel),safe.xMax-64*Screen.height/600f);
            float left=safe.xMin+safe.width*.05f,right=safe.xMax-safe.width*.05f;
            float handTop=safe.yMin+(OriginalTiles.HandHeight+.42f)*scale/18*Screen.height;
            float margin=10*Screen.height/780f;
            float half=handSpan*scale/(18*aspect)*Screen.width*.5f;
            foreach(var group in exposedGroups)
            {
                if(!ProjectedBounds(group,out var bounds) || bounds.yMin>handTop || bounds.yMax<safe.yMin)continue;
                if(group==selfMelds || bounds.center.x>=safe.center.x)right=Mathf.Min(right,bounds.xMin-margin);
                else left=Mathf.Max(left,bounds.xMax+margin);
            }
            bool handFits=right-left>=half*2;
            if(handFits)centerX=Mathf.Clamp(centerX,left+half,right-half);
            else {centerX=Mathf.Max(safe.xMin+half+margin,right-half);}
            var handBand=Rect.MinMaxRect(centerX-half,safe.yMin,centerX+half,handTop);
            var hud=TableViewport.Fit(Screen.width,Screen.height,safe,true);
            float avatarLeft=hud.Origin.x+(hud.Width*.26f-3)*hud.Scale,avatarRight=avatarLeft+68*hud.Scale;
            float avatarTop=Screen.height-(hud.Origin.y+(hud.Height*.83f-107)*hud.Scale);
            foreach(var group in exposedGroups){
                if((group!=selfMelds || !handFits) && ProjectedBounds(group,out var bounds) && handBand.Overlaps(bounds)){
                    float clearance=handTop+margin;
                    if(group==selfMelds && bounds.xMin<avatarRight && bounds.xMax>avatarLeft)clearance=Mathf.Max(clearance,avatarTop+margin);
                    MoveAboveHand(group,clearance);
                }
            }
            float x = ((centerX / Screen.width) - .5f) * 18 * aspect;
            float bottom = -9 + safe.y / Screen.height * 18;
            cameraHand.position = new Vector3(x, bottom + (OriginalTiles.HandHeight / 2 + .12f) * scale, 0);
            cameraHand.rotation = Quaternion.identity;
            cameraHand.localScale = Vector3.one * scale;
            foreach(var saved in restored)if(saved.Item1!=null)saved.Item1.localPosition=saved.Item2;
            AlignOpponentRows();
        }
        public const float MeldWidth=TableTileGeometry.Width;
#if UNITY_EDITOR
        public float ValidationMeldFaceWidth(int seat)=>Mathf.Min(MeldFaceWidth(state.you),MeldFaceWidth(seat));        public float ValidationFaceWidth(Transform tile)=>FaceWidth(tile);
        public Rect ValidationTileOutline(Transform tile)=>ProjectedTileOutline(tile);
#endif
        // Native meld corner (DrawMelds' first group) in seat space, before any screen fitting.
        Vector3 NativeMeldPoint(int seat){float angle=Angle(seat);float cursor=angle<-45?3.50f:4.20f;float z=Mathf.Abs(angle)>135?-3.50f:seat==state.you?-4.10f:-4.20f;return Quaternion.Euler(0,angle,0)*new Vector3(cursor-.55f,.02f,z);}
        // Apparent size of a tile's top face: square root of its projected area, so screen
        // position, perspective skew and the seat's rotation do not bias the comparison.
        float FaceWidth(Vector3 foot,Quaternion rotation,float width)
        {
            float top=original.TableDepth*width,length=original.TableLength*width;
            var p=new Vector2[4];int i=0;foreach(var c in new[]{new Vector2(-1,-1),new Vector2(1,-1),new Vector2(1,1),new Vector2(-1,1)})p[i++]=Camera.WorldToScreenPoint(foot+rotation*new Vector3(c.x*width/2,top,c.y*length/2));
            float area=0;for(int k=0;k<4;k++){var a=p[k];var b=p[(k+1)%4];area+=a.x*b.y-b.x*a.y;}
            return Mathf.Sqrt(Mathf.Abs(area)/2);
        }
        float FaceWidth(Transform tile)=>FaceWidth(tile.position,tile.rotation,TableTileGeometry.WorldWidth(tile));
        // That seat's displayed upright meld tile, or the native meld corner without melds.
        float MeldFaceWidth(int seat)
        {
            if(meldGroups.TryGetValue(seat,out var groups)){
                var tile=groups.SelectMany(g=>g.group.GetComponentsInChildren<BoxCollider>(true)).Select(c=>c.transform).Where(t=>t.gameObject.activeInHierarchy)
                    .OrderBy(t=>Mathf.Abs(Mathf.DeltaAngle(t.localRotation.eulerAngles.y,0))).FirstOrDefault();
                if(tile!=null)return FaceWidth(tile);
            }
            return FaceWidth(NativeMeldPoint(seat),Quaternion.Euler(0,Angle(seat),0),MeldWidth);
        }
        // Retain the approved screen-space corner using translation on the cloth.
        // No parent scaling: every tile keeps the shared physical dimensions.
        void AlignSelfMelds(float bottom,float right){
            if(selfMelds==null)return;
            for(int pass=0;pass<4;pass++){
                if(!ProjectedBounds(selfMelds,out var bounds))return;
                TranslateOnCloth(selfMelds,new Vector2(right-bounds.xMax,bottom-bounds.yMin));
            }
        }
        Rect ProjectedTileOutline(Transform tile){
            Vector2 min=new Vector2(float.MaxValue,float.MaxValue),max=new Vector2(float.MinValue,float.MinValue);bool any=false;
            var model=tile.Find("Original tile");if(model==null)return new Rect();
            var projection=Camera.projectionMatrix*Camera.worldToCameraMatrix;var viewport=Camera.pixelRect;
            foreach(var filter in model.GetComponentsInChildren<MeshFilter>(true)){
                if(filter.name!="Original tile" && filter.name!="Original tile outline")continue;
                var mesh=filter.sharedMesh;if(mesh==null)continue;
                if(!tileVertices.TryGetValue(mesh,out var vertices))tileVertices[mesh]=vertices=mesh.vertices;
                var matrix=projection*filter.transform.localToWorldMatrix;
                foreach(var vertex in vertices){var clip=matrix*new Vector4(vertex.x,vertex.y,vertex.z,1);if(clip.w<=0)continue;var p=new Vector2(viewport.x+(clip.x/clip.w*.5f+.5f)*viewport.width,viewport.y+(clip.y/clip.w*.5f+.5f)*viewport.height);min=Vector2.Min(min,p);max=Vector2.Max(max,p);any=true;}
            }
            return any?Rect.MinMaxRect(min.x,min.y,max.x,max.y):new Rect();
        }
        void TranslateOnCloth(Transform group,Vector2 pixels){
            float lowest=float.MaxValue;Vector3 point=Vector3.zero,screen=Vector3.zero;
            foreach(var box in group.GetComponentsInChildren<BoxCollider>(true))for(int corner=0;corner<8;corner++){
                var offset=Vector3.Scale(box.size*.5f,new Vector3((corner&1)==0?-1:1,(corner&2)==0?-1:1,(corner&4)==0?-1:1));var world=box.transform.TransformPoint(box.center+offset);var p=Camera.WorldToScreenPoint(world);if(p.z>0&&p.y<lowest){lowest=p.y;point=world;screen=p;}
            }
            if(lowest==float.MaxValue)return;var ray=Camera.ScreenPointToRay(new Vector3(screen.x+pixels.x,screen.y+pixels.y,0));if(new Plane(Vector3.up,point).Raycast(ray,out float distance)){var delta=ray.GetPoint(distance)-point;delta.y=0;group.position+=delta;}
        }
        void MoveAboveHand(Transform group,float bottom)
        {
            // Translate only along the cloth plane; no rescaling or orientation change.
            // The lowest projected corner gives an exact ray/plane target at each size.
            for(int pass=0;pass<4;pass++)
            {
                float lowest=float.MaxValue;Vector3 point=Vector3.zero,screen=Vector3.zero;
                foreach(var box in group.GetComponentsInChildren<BoxCollider>(true))for(int corner=0;corner<8;corner++)
                {
                    var offset=Vector3.Scale(box.size*.5f,new Vector3((corner&1)==0?-1:1,(corner&2)==0?-1:1,(corner&4)==0?-1:1));
                    var world=box.transform.TransformPoint(box.center+offset);var p=Camera.WorldToScreenPoint(world);
                    if(p.z>0 && p.y<lowest){lowest=p.y;point=world;screen=p;}
                }
                if(lowest>=bottom || lowest==float.MaxValue)return;
                var ray=Camera.ScreenPointToRay(new Vector3(screen.x,bottom,0));
                if(!new Plane(Vector3.up,point).Raycast(ray,out float distance))return;
                var delta=ray.GetPoint(distance)-point;delta.y=0;group.position+=delta;
            }
        }
        bool ProjectedBounds(Transform group,out Rect bounds)
        {
            Vector2 min=new Vector2(float.MaxValue,float.MaxValue),max=new Vector2(float.MinValue,float.MinValue);bool any=false;
            foreach(var box in group.GetComponentsInChildren<BoxCollider>(true))
            for(int corner=0;corner<8;corner++)
            {
                var offset=Vector3.Scale(box.size*.5f,new Vector3((corner&1)==0?-1:1,(corner&2)==0?-1:1,(corner&4)==0?-1:1));
                var p=Camera.WorldToScreenPoint(box.transform.TransformPoint(box.center+offset));
                if(p.z<=0)continue;any=true;min=Vector2.Min(min,p);max=Vector2.Max(max,p);
            }
            bounds=any?Rect.MinMaxRect(min.x,min.y,max.x,max.y):new Rect();return any;
        }
        Transform Tile(Transform parent, string tile, Vector3 position, bool hidden = false, bool sideways = false, float opacity = 1)
        {
            var root = original.CreateTable(parent, tile, position, hidden, sideways, opacity);
            if(!hidden){exposedTiles.Add(Tuple.Create(root,tile));if(IsDora(tile))OriginalTiles.AddShine(root,false);}
            ContactShadow(root, .002f - position.y, TableTileGeometry.Width, Geometry.Length);
            return root;
        }
        // Original mjp_new/effect_shadow: soft shadow.png centred under the tile footprint.
        void ContactShadow(Transform parent, float y, float width, float length)
        {
            var shadow = new GameObject("Contact shadow"); shadow.transform.SetParent(parent, false);
            shadow.transform.localPosition = new Vector3(0, y, 0);
            shadow.transform.localScale = new Vector3(width * shadowFootprint.x, 1, length * shadowFootprint.y);
            shadow.AddComponent<MeshFilter>().sharedMesh = shadowQuad;
            var sr = shadow.AddComponent<MeshRenderer>(); sr.sharedMaterial = contactShadow; sr.shadowCastingMode = ShadowCastingMode.Off; sr.receiveShadows = false;
        }
        void Text(Transform parent, string text, Vector3 position, float size, Color color, float angle = 0)
        {
            var go = new GameObject(text); go.transform.SetParent(parent, false); go.transform.localPosition = position;
            go.transform.localRotation = Quaternion.Euler(90, angle, 0);
            var tm = go.AddComponent<TextMesh>(); tm.text = text; tm.font = font; tm.fontSize = 64; tm.characterSize = size / 400;
            tm.anchor = TextAnchor.MiddleCenter; tm.alignment = TextAlignment.Center; tm.color = color;
            go.GetComponent<Renderer>().sharedMaterial = font.material;
        }
        // Cloth, tile faces and tile backs follow the viewer, not the seat being watched
        // (project rule since 0.6.13, as in the original). A replay keeps the recorded
        // outfit of the player's own seat; a spectator sees their own local choice.
        public WardrobeItem ViewerLook(RoomView view,string category)
        {
            if(view.replay){
                int own=Client!=null?Client.ReplayOwnSeat:-1;
                return WardrobeRuntime.Item(view,own>=0&&own<view.players.Length?own:view.you,category);
            }
            if(view.spectator){
                var item=WardrobeSelection.Get(category);
                if(item==null||item.category!=category||!WardrobePackService.Installed(item.id)||WardrobePackService.RemoteFallbackIds.Contains(item.id))item=WardrobePackService.Fallback(category);
                return item;
            }
            return WardrobeRuntime.Item(view,view.you,category);
        }
        public void Render(RoomView view, bool snapshot = false)
        {
            var keepSeats=view.phase=="result" && view.result!=null && !view.result.draw && state?.you==view.you?(view.result.details??new WinDetail[0]).Select(d=>d.seat).ToArray():new int[0];
            foreach(var pair in standingHands.ToArray()){
                if(keepSeats.Contains(pair.Key)&&pair.Value!=null)pair.Value.SetParent(content,true);
                else {if(pair.Value!=null){pair.Value.gameObject.SetActive(false);Destroy(pair.Value.gameObject);}standingHands.Remove(pair.Key);}
            }
            bool keepHand=view.phase=="result" && view.result!=null && !view.result.draw && cameraHand!=null && handTiles.Count>0;
            Clear(false,keepHand);state=view;snapOwnDraw=snapshot;
            if(!view.spectator)opening.Observe(view,GetComponent<RiichiClient>()?.IntroRemaining??0);
            var wardrobeLease=new GameObject("Table wardrobe resource lifetime");wardrobeLease.transform.SetParent(content,false);
            var lease=wardrobeLease.AddComponent<WardrobePackLease>();foreach(var player in view.players)if(player.wardrobe!=null)foreach(var field in typeof(WardrobeLoadout).GetFields()){
                string id=field.GetValue(player.wardrobe)as string;if(!string.IsNullOrEmpty(id)&&WardrobePackService.Installed(id)){var pack=WardrobePackService.ForItem(id);if(pack!=null)lease.Add(WardrobePackService.Closure(pack.key));}
            }
            if(!keepHand){
                var faceChoice=ViewerLook(view,"tileFace");var backChoice=ViewerLook(view,"tileBack");
                string key=faceChoice.id+"/"+backChoice.id;
                if(key!=wardrobeTileKey){original.Dispose();original=new OriginalTiles(faceChoice,backChoice);original.HandTexture(null);foreach(var face in AllFaces)original.HandTexture(face);wardrobeTileKey=key;}
                var cloth=WardrobeCatalog.Texture(ViewerLook(view,"cloth")?.texture);
                felt.mainTexture=cloth;if(cloth!=null&&clothSurface!=null)clothSurface.localScale=new Vector3(15.8f,.09f,15.8f*cloth.height/cloth.width);
            }
            bool exhausted=state.phase=="result" && state.result!=null && state.result.draw && !state.result.abort && (state.result.drawDetails?.Length??0)>0;
            bool terminals=state.result!=null && state.result.abort && (state.result.abortHand?.tiles?.Length??0)>0;
            if(exhausted || terminals || state.phase=="result" && (state.result?.details?.Length??0)>0){string next=state.audioRoom+":"+state.handSeq+":"+state.round+":"+state.honba+":"+state.result.title;
                if(snapshot){drawKey=next;drawBegan=RevealNow-10;}
                else if(next!=drawKey){drawKey=next;drawBegan=-1;}
            }else drawKey=null;
            if (state.phase != "play" && state.phase != "reaction" && state.phase != "result") return;
            var hub = scoreHub.Create(content, state);
            for (int i = 0; i < state.players.Length; i++)
            {
                var p = state.players[i]; var seat = Seat(i);
                scoreHub.Seat(hub, p, Angle(i), state.turn == i);
                DrawRiver(seat, p, i);
                bool deposited = p.riichi > 0 && (view.replay ? p.riichiOrder > 0 :
                    !(state.pending != null && state.pending.riichi && state.pending.from == i));
                if (deposited)
                {
                    // Grouped per seat so a placement animation can hide and reveal it.
                    var stick = CreateEffectStick(i);stick.name="Riichi stick seat "+i;stick.SetParent(seat, false);
                    // The plate's lower recessed slot holds the deposited stick; it has to sit
                    // above the plate surface (hub root y = .092) instead of on the table.
                    stick.position = StickSlot(i);
                    CenterStickInSlot(stick);

                    stickAnchors[i] = stick;
                }
                DrawMelds(seat, p);
                var shown=state.phase=="result"?state.result?.details?.FirstOrDefault(d=>d.seat==i && d.tiles!=null):null;
                if(exhausted){
                    var d=state.result.drawDetails.FirstOrDefault(x=>x.seat==i);
                    var hand=new GameObject("Draw hand seat "+i).transform;hand.SetParent(seat,false);
                    int count=d!=null && d.tenpai?d.tiles.Length:p.count;bool self=i==state.you;float pitch=Geometry.Pitch;
                    PlaceOpponentRow(hand,seat,i,count);
                    float edge=self?(d!=null&&d.tenpai?4.05f:4.34f):Mathf.Abs(Mathf.Sin(Angle(i)*Mathf.Deg2Rad))>.5f?4f:3.35f;
                    bool tenpai=d!=null&&d.tenpai;
                    float delay=self?HandRevealMotion.SelfDelay:HandRevealMotion.SeatDelay(PhysicalSeat(i));
                    // The viewer's own noten hand stands facing them with its real faces, then tips face down.
                    var own=self&&!tenpai&&state.hand!=null&&state.hand.Length>=count?state.hand:null;
                    for(int j=0;j<count;j++){
                        var position=new Vector3(self?-2.22f+j*pitch:(j-(count-1)*.5f)*pitch,.02f,-edge);
                        Transform tile;
                        if(own!=null){tile=original.CreateTable(hand,"z5",position,true,false,1,own[j]);ContactShadow(tile,.002f-position.y,TableTileGeometry.Width,Geometry.Length);}
                        else tile=Tile(hand,tenpai?d.tiles[j]:"z5",position,!tenpai);
                        drawTiles.Add(Tuple.Create(tile,tile.localPosition));drawDelays.Add(delay);drawStanding.Add(tenpai?-90:90);
                    }
                }
                else if(state.phase=="result" && terminals && state.result.abortHand.seat==i){
                    var reveal=new GameObject("Nine terminals hand seat "+i).transform;reveal.SetParent(seat,false);
                    var tiles=state.result.abortHand.tiles;bool self=i==state.you;float pitch=Geometry.Pitch;
                    PlaceOpponentRow(reveal,seat,i,tiles.Length);
                    float edge=self?4.10f:Mathf.Abs(Mathf.Sin(Angle(i)*Mathf.Deg2Rad))>.5f?4f:3.35f;
                    for(int j=0;j<tiles.Length;j++){
                        var tile=Tile(reveal,tiles[j],new Vector3((j-(tiles.Length-1)*.5f)*pitch,.02f,-edge));
                        drawTiles.Add(Tuple.Create(tile,tile.localPosition));drawDelays.Add(self?HandRevealMotion.SelfDelay:0);drawStanding.Add(-90);
                    }
                }
                else if(shown!=null){
                    if(i!=state.you && !standingHands.ContainsKey(i))CreateStandingHand(seat,i,shown.tiles.Length);
                    var revealed=new GameObject("Revealed winning hand").transform;revealed.SetParent(seat,false);revealed.gameObject.SetActive(false);winningRows.Add(revealed);
                    PlaceOpponentRow(revealed,seat,i,shown.tiles.Length,!shown.ron);
                    float pitch=Geometry.Pitch;float edge=Mathf.Abs(Mathf.Sin(Angle(i)*Mathf.Deg2Rad))>.5f?4.0f:2.95f;
                    if(i==state.you)edge=4.05f;
                    for(int j=0;j<shown.tiles.Length;j++){
                        var tile=Tile(revealed,shown.tiles[j],new Vector3((j-(shown.tiles.Length-1)*.5f)*pitch,.02f,-edge));
                        drawTiles.Add(Tuple.Create(tile,tile.localPosition));drawDelays.Add(0);drawStanding.Add(-90);
                    }
                }
                else if (i == state.you) {if(!keepHand)DrawHand();}
                else CreateStandingHand(seat,i,p.count);
            }
            DrawWinningTiles();
            // New meshes must have their current pose before any camera can
            // render them. Polling rebuilds reuse the existing reveal clock.
            if(drawTiles.Count>0)SampleDrawReveal(drawBegan<0?0:RevealNow-drawBegan,drawBegan>=0);
            SelectHand(Client.SelectedIndex);
        }
        WinDetail SelfDrawWinner(int seat) => state.phase=="result" ? state.result?.details?.FirstOrDefault(d=>d.seat==seat && !d.ron) : null;
        void CreateStandingHand(Transform seat,int index,int count){
            var root=new GameObject("Standing hand seat "+index).transform;root.SetParent(seat,false);standingHands[index]=root;
            PlaceOpponentRow(root,seat,index,count);
            for(int j=0;j<count;j++){
                float edge=Mathf.Abs(Mathf.Sin(Angle(index)*Mathf.Deg2Rad))>.5f?4.34f:3.35f;
                var tile=original.CreateStandingBack(root,new Vector3((j-(count-1)*.5f)*Geometry.Pitch,0,-edge));ContactShadow(tile,.002f,TableTileGeometry.Width,Geometry.Depth);
            }
        }
        void PlaceOpponentRow(Transform root,Transform seat,int index,int count,bool selfDraw=false){
            if(index==state.you)return;
            opponentRows.Add(new OpponentRow{root=root,seat=index,count=count,selfDraw=selfDraw});
            root.localPosition=Vector3.right*OpponentHandOffset(seat,index,count,selfDraw);
        }
        void AlignOpponentRows(){
            if(state==null)return;
            foreach(var row in opponentRows){
                if(row.root==null || row.seat==state.you || !meldGroups.TryGetValue(row.seat,out var groups) || groups.Count==0)continue;
                var seat=groups[0].group.parent.parent;
                row.root.position=seat.TransformPoint(Vector3.right*OpponentHandOffset(seat,row.seat,row.count,row.selfDraw));
                row.root.rotation=seat.rotation;
            }
            foreach(var detail in state.result?.details??new WinDetail[0])
                if(!detail.ron && detail.seat!=state.you && winningTiles.TryGetValue(detail.seat,out var target))target.position=SelfDrawPoint(detail.seat);
            AlignOwnRevealedRow();
            ClearNorthTiles();
        }
        // The viewer's revealed rows lie flat in the meld row (edge 4.05). FitCamera
        // parks the melds by the screen edge, so on 20:9 phones three melds reach the
        // centred row and its self-draw tile. Keep both left of the melds; only x/z
        // of the tile is written so the tsumo topple lift is left alone.
        void AlignOwnRevealedRow(){
            if(state==null||!meldGroups.TryGetValue(state.you,out var groups)||groups.Count==0)return;
            var seat=groups[0].group.parent.parent;
            var rows=drawTiles.Where(d=>d.Item1!=null&&d.Item1.parent!=null&&d.Item1.parent.parent==seat).Select(d=>d.Item1.parent).Distinct().ToList();
            if(rows.Count==0)return;
            float meldLeft=float.MaxValue;
            foreach(var g in groups)if(g.group!=null)foreach(var box in g.group.GetComponentsInChildren<BoxCollider>(true)){SeatBounds(seat,box,out var lo,out _);meldLeft=Mathf.Min(meldLeft,lo.x);}
            if(meldLeft==float.MaxValue)return;
            float right=float.MinValue;
            foreach(var draw in drawTiles){
                if(draw.Item1==null||!rows.Contains(draw.Item1.parent))continue;var box=draw.Item1.GetComponent<BoxCollider>();if(box==null)continue;
                var p=draw.Item1.localPosition;var r=draw.Item1.localRotation;var rowAt=draw.Item1.parent.localPosition;
                draw.Item1.parent.localPosition=Vector3.zero;draw.Item1.localPosition=draw.Item2;draw.Item1.localRotation=Quaternion.identity;
                SeatBounds(seat,box,out _,out var hi);right=Mathf.Max(right,hi.x);
                draw.Item1.localPosition=p;draw.Item1.localRotation=r;draw.Item1.parent.localPosition=rowAt;
            }
            Transform won=SelfDrawWinner(state.you)!=null&&winningTiles.TryGetValue(state.you,out var t)?t:null;
            Vector3 wonAt=Vector3.zero;
            if(won!=null&&won.GetComponent<BoxCollider>() is BoxCollider wonBox){
                var keep=won.position;wonAt=SelfDrawPoint(state.you);won.position=new Vector3(wonAt.x,keep.y,wonAt.z);
                SeatBounds(seat,wonBox,out _,out var hi);right=Mathf.Max(right,hi.x);won.position=keep;
            }
            if(right==float.MinValue)return;
            float shift=Mathf.Min(0,meldLeft-Geometry.GroupGap*3-right);
            foreach(var row in rows)row.localPosition=Vector3.right*shift;
            if(won!=null){var at=wonAt+seat.TransformVector(Vector3.right*shift);won.position=new Vector3(at.x,won.position.y,at.z);}
        }
        // The source kita anchor sits ~.35 inward of the meld row and level with a
        // revealed side hand, while a flat tile is ~.45 deep. Long meld rows, the
        // flat winning hand and its self-draw tile then cut into the kita tiles.
        // Like the recorded tables, slide the kita row inward just far enough to
        // clear that seat's own tiles (measured in their final flat pose).
        readonly Dictionary<Transform,Vector3> northBase=new Dictionary<Transform,Vector3>();
        public const float NorthClearance=.06f;
        static void SeatBounds(Transform seat,BoxCollider box,out Vector3 lo,out Vector3 hi){
            lo=Vector3.one*float.MaxValue;hi=Vector3.one*float.MinValue;var h=box.size*.5f;
            for(int i=0;i<8;i++){var p=seat.InverseTransformPoint(box.transform.TransformPoint(box.center+Vector3.Scale(h,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1))));lo=Vector3.Min(lo,p);hi=Vector3.Max(hi,p);}
        }
        void ClearNorthTiles(){
            if(state==null)return;
            foreach(var pair in northTiles){
                var tiles=pair.Value;if(tiles==null||tiles.Count==0||tiles[0]==null)continue;
                var group=tiles[0].parent;var seat=group.parent;
                foreach(var tile in tiles)if(tile!=null&&northBase.TryGetValue(tile,out var rest))tile.localPosition=rest;
                // Revealed rows are measured lying flat, as they end up.
                var posed=new List<Tuple<Transform,Vector3,Quaternion>>();
                foreach(var draw in drawTiles)if(draw.Item1!=null&&draw.Item1.IsChildOf(seat)){posed.Add(Tuple.Create(draw.Item1,draw.Item1.localPosition,draw.Item1.localRotation));draw.Item1.localPosition=draw.Item2;draw.Item1.localRotation=Quaternion.identity;}
                var obstacles=new List<Tuple<Vector3,Vector3>>();
                foreach(var box in seat.GetComponentsInChildren<BoxCollider>(true))if(!box.transform.IsChildOf(group)){SeatBounds(seat,box,out var lo,out var hi);obstacles.Add(Tuple.Create(lo,hi));}
                if(winningTiles.TryGetValue(pair.Key,out var won)&&won!=null&&won.GetComponent<BoxCollider>() is BoxCollider winBox){SeatBounds(seat,winBox,out var lo,out var hi);obstacles.Add(Tuple.Create(lo,hi));}
                foreach(var p in posed){p.Item1.localPosition=p.Item2;p.Item1.localRotation=p.Item3;}
                // Reserve this seat's flat winning row and its self-draw slot from the
                // first frame, so the kita tiles never get nudged when the hand is shown.
                if(pair.Key!=state.you&&pair.Key<state.players.Length){
                    var shown=state.result?.details?.FirstOrDefault(d=>d.seat==pair.Key&&d.tiles!=null);int count=shown!=null?shown.tiles.Length:state.players[pair.Key].count;
                    if(shown==null&&count%3==2)count--;
                    if(count>0){
                        float edge=Mathf.Abs(Mathf.Sin(Angle(pair.Key)*Mathf.Deg2Rad))>.5f?4.0f:2.95f,offset=OpponentHandOffset(seat,pair.Key,count,true),half=(count-1)*Geometry.Pitch*.5f;
                        obstacles.Add(Tuple.Create(new Vector3(offset-half-Geometry.Pitch*.5f,0,-edge-Geometry.Length*.5f),new Vector3(offset+half+Geometry.Pitch*1.5f+Geometry.GroupGap,Geometry.Depth+.05f,-edge+Geometry.Length*.5f)));
                    }
                }
                var own=tiles.Where(t=>t!=null&&t.GetComponent<BoxCollider>()!=null).Select(t=>{SeatBounds(seat,t.GetComponent<BoxCollider>(),out var lo,out var hi);return Tuple.Create(lo,hi);}).ToList();
                bool Clear(float shift)=>!own.Any(n=>obstacles.Any(o=>n.Item1.x<o.Item2.x-.004f&&n.Item2.x>o.Item1.x+.004f&&n.Item1.y<o.Item2.y-.004f&&n.Item2.y>o.Item1.y+.004f&&n.Item1.z+shift<o.Item2.z+NorthClearance&&n.Item2.z+shift>o.Item1.z-NorthClearance));
                if(Clear(0))continue;
                for(float shift=.025f;shift<=1.2f;shift+=.025f){
                    if(!Clear(shift))continue;
                    var step=group.InverseTransformVector(seat.TransformVector(Vector3.forward*shift));
                    foreach(var tile in tiles)if(tile!=null)tile.localPosition+=step;
                    break;
                }
            }
        }
        // Melds occupy the player's right end of the same row. Keep the concealed
        // hand at its usual centre unless its visible edge enters that occupied span.
        // Translate only along the player's row, preserving scale and table-edge depth.
        float OpponentHandOffset(Transform seat,int index,int count,bool selfDraw=false){
            if(index==state.you || count<=0 || !meldGroups.TryGetValue(index,out var groups) || groups.Count==0)return 0;
            float left=float.MaxValue;
            foreach(var group in groups)foreach(var box in group.group.GetComponentsInChildren<BoxCollider>(true)){
                if(box.transform==group.extra)continue;
                var model=box.transform.Find("Original tile");if(model==null)continue;
                foreach(var mesh in model.GetComponentsInChildren<MeshFilter>(true)){
                    if(mesh.name!="Original tile" && mesh.name!="Original tile outline")continue;
                    var bounds=mesh.sharedMesh.bounds;var toSeat=seat.worldToLocalMatrix*mesh.transform.localToWorldMatrix;
                    // Use the resting meld position rather than its temporary call-hand offset.
                    float animatedX=seat.InverseTransformVector(group.group.parent.TransformVector(group.group.localPosition)).x;
                    for(int corner=0;corner<8;corner++){
                        var offset=Vector3.Scale(bounds.extents,new Vector3((corner&1)==0?-1:1,(corner&2)==0?-1:1,(corner&4)==0?-1:1));
                        left=Mathf.Min(left,toSeat.MultiplyPoint3x4(bounds.center+offset).x-animatedX);
                    }
                }
            }
            if(left==float.MaxValue)return 0;
            float handRight=(count-1)*Geometry.Pitch*.5f+Geometry.MeldSlot(false)*.5f;
            if(selfDraw)handRight+=Geometry.Pitch+Geometry.GroupGap;
            // A standing tile also projects beyond its footprint at side angles.
            // Leave a small visual separation after clearing the physical overlap.
            return Mathf.Min(0,left-Geometry.GroupGap*3-handRight);
        }
        public Transform WinningTarget(PublicSound item)
        {
            if(item.kind=="ron" && (string.IsNullOrEmpty(item.winSource) || item.winSource=="discard"))return FindDiscard(item.from,item.tile);
            return winningTiles.TryGetValue(item.seat,out var tile)?tile:null;
        }
        public Vector3 WinningPoint(PublicSound item)
        {
            var tile=WinningTarget(item);if(tile!=null)return tile.position;
            int seat=item.kind=="ron"?item.from:item.seat;
            return item.kind=="ron"?DiscardPoint(seat,item.tile):SelfDrawPoint(seat);
        }
        Vector3 SelfDrawPoint(int seat)=>AppendPoint(seat,SelfDrawWinner(seat));
        // Ron from a discard leaves the tile in the discarder's river: the
        // recorded own ron reveals only the 13-tile hand, nothing beside it.
        Vector3 AppendPoint(int seat,WinDetail detail){
            int count=detail?.tiles?.Length??13;
            float pitch=Geometry.Pitch;
            float edge=seat==state.you?4.05f:Mathf.Abs(Mathf.Sin(Angle(seat)*Mathf.Deg2Rad))>.5f?4f:2.95f;
            // One tile past the right end of the exposed hand, on the same seat axis.
            var parent=meldGroups.TryGetValue(seat,out var groups) && groups.Count>0?groups[0].group.parent.parent:null;
            float shift=parent==null?0:OpponentHandOffset(parent,seat,count,true);
            return Quaternion.Euler(0,Angle(seat),0)*new Vector3(shift+(count-1)*pitch/2+Geometry.Pitch+Geometry.GroupGap,.02f,-edge);
        }
        void DrawWinningTiles()
        {
            if(state.phase!="result" || state.result?.details==null)return;
            var robbed=new Dictionary<string,Transform>();
            foreach(var d in state.result.details)
            {
                if(string.IsNullOrEmpty(d.tile) || d.seat<0 || d.seat>=state.n)continue;
                if(d.ron && (string.IsNullOrEmpty(d.winSource) || d.winSource=="discard"))continue;
                string key=d.from+":"+d.winSource+":"+d.tile;
                if(d.ron && robbed.TryGetValue(key,out var shared)){winningTiles[d.seat]=shared;continue;}
                int seat=d.ron?d.from:d.seat;
                Vector3 point=d.ron ? (d.winSource=="nuki"?NorthPoint(seat)+Quaternion.Euler(0,Angle(seat),0)*new Vector3(0,0,.4f):MeldPoint(seat)+Vector3.up*.16f) : SelfDrawPoint(seat);
                var tile=original.CreateTable(content,d.tile,point);
                tile.name="Winning tile "+d.seat+" "+d.tile;tile.rotation=Quaternion.Euler(0,Angle(seat),0);winningTiles[d.seat]=tile;
                if(d.ron)robbed[key]=tile;
            }
        }
        // Stable per-discard offset (x, z) and yaw in degrees. 0.5.26 (.005/.012/1.2) read as
        // too orderly and 0.5.28 (.010/.014/2.0) as too messy; this is ~70% of the latter.
        public static Vector3 RiverScatter(int seat,int rawIndex,int round,int honba){
            uint seed=unchecked((uint)((seat+1)*1973+(rawIndex+1)*9277+round*7919+honba*313));
            float next(){seed=1664525u*seed+1013904223u;return (seed>>8)/16777215f*2-1;}
            return new Vector3(next()*.007f,next()*.010f,next()*1.4f);
        }
        void DrawRiver(Transform parent, PlayerView p, int seatIndex)
        {
            var visible = VisibleRiver(p); var rendered = new List<Transform>();riverTiles[seatIndex]=rendered;
            for (int start = 0; start < visible.Length; start += 6)
            {
                var row = visible.Skip(start).Take(6).ToArray();
                float cursor = -1.06f;
                for (int j = 0; j < row.Length; j++)
                {
                    var r = row[j];int raw=Array.IndexOf(p.river,r);bool sideways=RiichiSideways(p,raw);float width=Geometry.Slot(sideways);
                    var scatter=RiverScatter(seatIndex,raw,state.round,state.honba);
                    var tile=Tile(parent, r.tile, new Vector3(cursor + width / 2+scatter.x, 0, -1.48f - start / 6 * Geometry.RiverRowPitch+scatter.y), false, sideways);
                    tile.localRotation=Quaternion.Euler(0,(sideways?90:0)+scatter.z,0);
                    tile.name="River "+(start+j)+" "+r.tile;rendered.Add(tile);
                    // The marker belongs to the seat that can actually call, not to
                    // every discard while any seat still has a pending decision.
                    if(SelfCanCall && state.phase=="reaction" && state.pending!=null && state.pending.kind=="discard" && state.pending.from==seatIndex && raw==p.river.Length-1 && r.tile==state.pending.tile)
                    {
                        responseTarget=tile;
                        responseSeat=seatIndex;responseIndex=raw+1;
                        // The native equipped indicator is managed across polling rebuilds.
                    }
                    cursor += width;
                }
            }
        }
        public static System.Collections.Generic.List<string> DisplayHand(RoomView view)
        {
            var hand=view.hand.ToList();
            if(!string.IsNullOrEmpty(view.drawn)){int at=hand.LastIndexOf(view.drawn);if(at>=0){hand.RemoveAt(at);hand.Add(view.drawn);}}
            return hand;
        }
        public string HandFace(int index)=>index>=0 && index<handTiles.Count?handTiles[index].name.Substring(5):null;
        public Rect HandSafeArea {
            get {
#if UNITY_EDITOR
                if(ValidationSafeArea.HasValue)return ValidationSafeArea.Value;
#endif
                return Screen.safeArea;
            }
        }
        public Vector2 HandTileScreenPoint(int index)=>HandCamera.WorldToScreenPoint(handTiles[index].position);
        public HandPointerGeometry HandInputGeometry(){
            if(cameraHand==null||handBase.Count==0)return new HandPointerGeometry{Pitch=1};
            var origin=HandCamera.WorldToScreenPoint(cameraHand.TransformPoint(new Vector3(handBase[0].x,0,0)));
            var upper=HandCamera.WorldToScreenPoint(cameraHand.TransformPoint(new Vector3(handBase[0].x,3.75f,0)));
            var lower=HandCamera.WorldToScreenPoint(cameraHand.TransformPoint(new Vector3(handBase[0].x,-1.25f,0)));
            var next=HandCamera.WorldToScreenPoint(cameraHand.TransformPoint(new Vector3(handBase[0].x+OriginalTiles.HandWidth,0,0)));
            return new HandPointerGeometry{OriginX=origin.x,Pitch=next.x-origin.x,BoundaryY=OriginalHandInputRules.Boundary(origin.y,upper.y,lower.y),Count=handTiles.Count};
        }
        public void DragHandTile(int index,Vector2 screen){if(index<0||index>=handTiles.Count)return;var tile=handTiles[index];var p=HandCamera.ScreenToWorldPoint(new Vector3(screen.x,screen.y,.5f));p.z=-10;tile.position=p;}
        public void RefreshSubmittedHand(){for(int i=0;i<handTiles.Count;i++){int id=handTileIds[i];if(id==Client.PendingHandDiscard){handTiles[i].gameObject.SetActive(false);submittedHidden.Add(id);}else if(submittedHidden.Remove(id))handTiles[i].gameObject.SetActive(true);}}
        public void ReflowHandOrder(){
            if(cameraHand==null||Client==null||state==null||state!=Client.State||(state.phase!="play"&&state.phase!="reaction"))return;
            var slots=Client.OrderedHand(state);if(slots.Count!=handTiles.Count||slots.Any(t=>!handTileIds.Contains(t.Id)))return;
            bool gap=Client.LocalDrawGap;
            if(handTileIds.SequenceEqual(slots.Select(t=>t.Id))&&gap==handDrawGap)return;
            var byId=handTileIds.Select((id,i)=>(id,tile:handTiles[i])).ToDictionary(p=>p.id,p=>p.tile);
            handTiles.Clear();handTileIds.Clear();handBase.Clear();handDrawGap=gap;
            float width=(slots.Count-1)*OriginalTiles.HandWidth+(gap ? .4f : 0);
            for(int i=0;i<slots.Count;i++){var slot=slots[i];handTiles.Add(byId[slot.Id]);handTileIds.Add(slot.Id);handBase.Add(new Vector3(-width/2+i*OriginalTiles.HandWidth+(gap&&slot.Drawn ? .4f : 0),0,0));}
            Client.RefreshLocalHandSelection();SelectHand(Client.SelectedIndex,true);
        }
        void TickHandLayout(){
            if(cameraHand==null||Client==null||opening.Active)return;
            float delta=Time.unscaledDeltaTime;
#if UNITY_EDITOR
            if(ReviewHandDelta>=0)delta=ReviewHandDelta;
#endif
            float step=OriginalTiles.HandWidth/2.55f*(2.5f*25)*delta;
            for(int i=0;i<handTiles.Count;i++){
                if(Client.IsDraggingHandId(handTileIds[i])||RevealingDraw&&Client.LocalDrawnIndex==i)continue;
                var target=handBase[i]+(Client.SelectedIndex==i?Vector3.up*OriginalHandInputRules.SelectedLift:Vector3.zero);var pos=handTiles[i].localPosition;
                pos.x=Mathf.MoveTowards(pos.x,target.x,step);pos.y=target.y;pos.z=target.z;handTiles[i].localPosition=pos;
            }
        }
        void DrawHand()
        {
            cameraHand = new GameObject("Camera-facing hand").transform; cameraHand.SetParent(content, false);
            var slots=Client.OrderedHand(state).ToList();
            var winner=SelfDrawWinner(state.you);if(winner!=null){int winAt=slots.FindLastIndex(t=>t.Face==winner.tile);if(winAt>=0)slots.RemoveAt(winAt);}
            var hand=slots.Select(t=>t.Face).ToList();
            const float pitch = OriginalTiles.HandWidth;
            handDrawGap=state.spectator?!string.IsNullOrEmpty(state.drawn):Client.LocalDrawGap;
            float width = (hand.Count - 1) * pitch + (handDrawGap ? .4f : 0);
            var choices = state.options.Where(x => x.kind == (Client.RiichiMode && state.options.Any(o=>o.kind=="riichi") ? "riichi" : "discard")).ToArray();
            // Only a seat that actually has a discard decision dims the tiles it cannot
            // play; while another seat is acting every tile keeps its normal look.
            bool choosing = choices.Length > 0;
            for (int i = 0; i < hand.Count; i++)
            {
                bool drawn = winner==null && slots[i].Drawn;
                var choice = HandChoice(state,hand[i],drawn,Client.RiichiMode);
                Vector3 pos = new Vector3(-width / 2 + i * pitch + (drawn&&handDrawGap ? .4f : 0), 0, 0);
                var tile = original.CreateHand(cameraHand, hand[i], pos);
                if(IsDora(hand[i]))OriginalTiles.AddShine(tile,true);
                // A presentation hand must not cast a giant floating shadow onto the table.
                foreach (var renderer in tile.GetComponentsInChildren<Renderer>()) { renderer.shadowCastingMode = ShadowCastingMode.Off; renderer.receiveShadows = false; }
                handTiles.Add(tile);handTileIds.Add(slots[i].Id); handBase.Add(pos);
                if (!state.spectator && (state.phase=="play" || state.phase=="reaction")) { var target = tile.gameObject.AddComponent<TileTarget>(); target.Index = i; target.Action = choice?.id; }
                else
                {
                    // The action target is unavailable; LateUpdate applies colour only
                    // after queued actions and the drawn-tile reveal have completed.
                    foreach (var collider in tile.GetComponentsInChildren<Collider>()) collider.enabled = false;
                }
            }
            SelectHand(Client.SelectedIndex);
            FitCamera(Camera.aspect);
            if(!state.spectator)RefreshSubmittedHand();
        }
        public void SelectHand(int index,bool animate=false)
        {
            if(opening.Active){opening.Apply(handTiles,handBase,GetComponent<GameAudio>());return;}
            selectedTile=index>=0 && index<handTiles.Count?TileKind(handTiles[index].name.Substring(5)):null;
            for (int i = 0; i < handTiles.Count; i++){
                var target=handBase[i]+(i==index?Vector3.up*OriginalHandInputRules.SelectedLift:Vector3.zero);
                if(!Client.IsDraggingHandId(handTileIds[i])){if(animate){var pos=handTiles[i].localPosition;pos.y=target.y;pos.z=target.z;handTiles[i].localPosition=pos;}else handTiles[i].localPosition=target;}
                var collider=handTiles[i].GetComponent<BoxCollider>();if(collider!=null){collider.center=i==index?new Vector3(0,-.4f,0):Vector3.zero;collider.size=new Vector3(OriginalTiles.HandWidth,i==index?3.4f:OriginalTiles.HandHeight,.04f);}
            }
            foreach(var entry in exposedTiles){
                OriginalTiles.MatchModel(entry.Item1,IsMatchingTile(entry.Item2));
            }
        }
        void DrawMelds(Transform parent, PlayerView p)
        {
            // Source scene_mj ming anchors: .375/.377 metres, scaled to tile width.
            int index=Array.IndexOf(state.players,p);float angle=Angle(index);
            float cursor = angle < -45 ? 3.50f : 4.20f;
            float meldZ = Mathf.Abs(angle)>135 ? -3.50f : p == state.players[state.you] ? -4.10f : -4.20f;
            Transform anchor=null;
            var root=new GameObject("Exposed melds").transform;root.SetParent(parent,false);parent=root;
            var groups=new List<MeldVisual>();meldGroups[index]=groups;
            if (index == state.you) selfMelds = root;
            exposedGroups.Add(root);
            // Read backwards so the first meld remains nearest the player's right edge.
            foreach (string meld in p.melds)
            {
                var group=new GameObject("Meld "+groups.Count).transform;group.SetParent(root,false);parent=group;
                var visual=new MeldVisual{group=group,value=meld};groups.Add(visual);
                var digits = meld.Skip(1).Where(char.IsDigit).ToList(); int marker = meld.IndexOfAny(new[] { '-', '=', '+' });
                char direction = marker >= 0 ? meld[marker] : '\0';
                int called = marker >= 0 ? meld.Substring(1, marker - 1).Count(char.IsDigit) - 1 : -1;
                bool added = marker >= 0 && marker < meld.Length - 1 && digits.Count == 4;
                var pieces = new List<Tuple<char, bool, bool>>();
                if (marker < 0)
                {
                    for (int j = 0; j < digits.Count; j++) pieces.Add(Tuple.Create(digits[j], false, j == 0 || j == 3));
                }
                else
                {
                    char claimed = digits[called]; digits.RemoveAt(called); char extra = added ? digits[digits.Count - 1] : '\0'; if (added) digits.RemoveAt(digits.Count - 1);
                    pieces.AddRange(digits.Select(d => Tuple.Create(d, false, false)));
                    int slot = direction == '-' ? 0 : direction == '=' ? 1 : pieces.Count;
                    pieces.Insert(slot, Tuple.Create(claimed, true, false));
                    float start = cursor - pieces.Sum(x => Geometry.MeldSlot(x.Item2));
                    float x = start;
                    foreach (var piece in pieces)
                    {
                        float w = Geometry.MeldSlot(piece.Item2);
                        var calledTile = Tile(parent, meld[0].ToString() + piece.Item1, new Vector3(x + w / 2, .02f, meldZ), false, piece.Item2);
                        if(visual.anchor==null || piece.Item2)visual.anchor=calledTile;
                        if (piece.Item2) anchor = calledTile;
                        if (added && piece.Item2){visual.extra=Tile(parent, meld[0].ToString() + extra, new Vector3(x + w / 2, .02f+Geometry.StackRise, meldZ), false, true);visual.extraRest=visual.extra.localPosition;}
                        x += w;
                    }
                    cursor = start; continue;
                }
                cursor -= pieces.Count * Geometry.MeldSlot(false);
                for (int j = 0; j < pieces.Count; j++)
                {
                    var concealed = Tile(parent, meld[0].ToString() + pieces[j].Item1, new Vector3(cursor + (j+.5f) * Geometry.MeldSlot(false), .02f, meldZ), pieces[j].Item3);
                    if (anchor == null) anchor = concealed;
                    if(visual.anchor==null)visual.anchor=concealed;
                }
            }
            if (anchor != null) meldAnchors[index] = anchor;
            // Source babei anchor lies inward of, and separate from, the meld corner.
            var north=new GameObject("Extracted North").transform;north.SetParent(root.parent,false);
            exposedGroups.Add(north);
            bool self=index==state.you;
            var extracted = new List<Transform>(); northTiles[index] = extracted;
            for (int i = 0; i < p.nuki; i++)
            {
                var tile = Tile(north, "z4", NativeReviewLayout.NorthLocal(PhysicalSeat(index),0,angle)-new Vector3(i*Geometry.NorthPitch,0,0));
                tile.localRotation = Quaternion.identity;
                extracted.Add(tile);northBase[tile]=tile.localPosition;
            }
        }
        void OnDestroy()
        {
            original?.Dispose(); scoreHub.Dispose();
            foreach (var mat in faces.Values) Destroy(mat);
            foreach (var texture in portraits.Values) Destroy(texture);
            foreach (var mat in new[] { ivory, frame, felt, red, gold, contactShadow }) if (mat != null) Destroy(mat);
            if (shadowQuad != null) Destroy(shadowQuad);
        }
    }
}
