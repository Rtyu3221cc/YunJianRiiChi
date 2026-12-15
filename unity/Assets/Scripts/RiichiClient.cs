using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace YunJian.Riichi
{
    public partial class RiichiClient : MonoBehaviour
    {
        public RoomView State { get; private set; }
        public string SelectedAction { get; private set; }
        public int SelectedIndex { get; private set; } = -1;
        public bool RiichiMode { get; private set; }
        bool busy;
        public bool Busy { get => busy || pendingAutoPlay.HasValue || autoPlaySending; private set => busy = value; }
        public bool CommandBusy=>pendingAutoPlay.HasValue||autoPlaySending||busy&&!requestIsPoll;
        string requestOperation;
        // Membership and appearance updates do not change the local player's preparation state.
        // Appearance edits made while a request is pending are already coalesced by FlushCharacterSelection.
        public bool RoomCustomizationBlocked=>CommandBusy&&requestOperation!="addBot"&&requestOperation!="fillBots"&&requestOperation!="kick"&&requestOperation!="character"&&requestOperation!="profile";
        string endpoint = "http://127.0.0.1:8765", token = "", secret = "", nickname = "旅人", pin = "", recovery = "";
        string message = "", page = "home", addresses = "", hostError = "";
        int players = 3, rounds = 1, generation;
        bool active, red = true, showRoom, muted,pendingUserActivity;
        float nextPoll, volume = .8f;
        TableRenderer table;
        RoleVoice voice;
        GameAudio gameAudio;
        SettlementAudio settlementAudio;
        PlaylistAudio playlistAudio;
        NativeSettingsUi nativeSettings;
        bool resourceStartupOffered,resourceSelectionDirty;int resourceSelectionRevision=-1,wardrobeSelectionRevision=-1;
        int audioSettingsRevision = -1;
        bool musicMuted, effectsMuted;
        float musicVolume=.35f, effectsVolume=.8f;
        TableEffects effects;
        ScreenTapEffect tap;
        LobbyController lobby;
        public ScreenTapEffect Tap => tap;
        readonly ResultPresentation resultDisplay=new ResultPresentation();
        readonly MatchIntroduction introduction=new MatchIntroduction();
        readonly AllLastAnnouncement allLast=new AllLastAnnouncement();
        readonly TableEmotes tableEmotes=new TableEmotes();
        readonly YakumanAnnouncement yakuman=new YakumanAnnouncement();
        public float IntroRemaining=>introduction.Remaining;
#if UNITY_EDITOR
        public MatchIntroduction ValidationIntro=>introduction;
        public TableEmotes ValidationEmotes=>tableEmotes;
        public AllLastAnnouncement ValidationAllLast=>allLast;
        public YakumanAnnouncement ValidationYakuman=>yakuman;
#endif
#if UNITY_EDITOR
        public ResultPresentation ValidationResult => resultDisplay;
#endif
        string choosingKind;
        GUIStyle label, title, button, field, small;
        GUIStyle caption, centered, tableButton;
        TableViewport viewport;
        readonly Dictionary<string, Texture2D> skin = new Dictionary<string, Texture2D>();
        GUIStyle namePlateText,roomCaption;
        static readonly WaitDetail[] NoWaits=new WaitDetail[0];
        bool waitPressCaptured,waitPressCancelled,waitHoldVisible;
        string waitDecisionKey,waitHandKey;bool waitAutoShown;
        Rect waitButtonScreenRect,waitPanelScreenRect;
#if UNITY_EDITOR
        bool validationWaitInput;
#endif
        public bool OptionsReady => State!=null && !ProfilesBlockTable && !AutoPlaying && !pendingAutoPlay.HasValue && !lobby.OverlayActive && !introduction.Active && !allLast.Active && !table.ArrangingHand && !table.RevealingDraw && !effects.HasPendingActions;
        bool CanInspectWaits => active && !AutoPlaying && State!=null && (State.phase=="play" || State.phase=="reaction") && !showRoom && page!="settings" && !lobby.OverlayActive;
        public bool WaitIndicatorVisible => CanInspectWaits && ((State.waitDetails?.Length??0)>0 || State.phase=="play"&&State.turn==State.you&&(State.discardHints??new DiscardHint[0]).Any(h=>(h.waits?.Length??0)>0));
        DiscardHint ActiveWaitHint => State?.discardHints?.FirstOrDefault(h=>h.id==SelectedAction);
        bool PreviewingDiscard => CanInspectWaits && State.phase=="play" && State.turn==State.you && SelectedAction!=null && State.options.Any(o=>o.id==SelectedAction && (o.kind=="discard" || o.kind=="riichi"));
        // Keep the original wait-only popup. A prospective discard opens it
        // after that tile is selected; submitting the discard closes it.
        public WaitDetail[] CurrentWaitDetails => !CanInspectWaits || !waitHoldVisible ? NoWaits : PreviewingDiscard ? ActiveWaitHint?.waits??NoWaits : State.waitDetails??NoWaits;
        public DiscardHint[] CurrentDiscardWaits=>CanInspectWaits && waitHoldVisible && !PreviewingDiscard && CurrentWaitDetails.Length==0?(State.discardHints??new DiscardHint[0]).Where(h=>h.waits?.Length>0 && State.options.Any(o=>o.id==h.id && o.kind==(RiichiMode?"riichi":"discard"))).GroupBy(h=>State.options.First(o=>o.id==h.id).tile).Select(g=>g.First()).ToArray():new DiscardHint[0];
        public Rect CurrentWaitButton { get; private set; }
        public bool CurrentFuriten => ActiveWaitHint?.furiten??(State?.furiten??false);
        public Rect CurrentWaitPanel { get; private set; }
        public Rect CurrentFuritenPanel { get; private set; }
        readonly List<Rect> uiButtons = new List<Rect>();
        Font font;
        AndroidJavaClass bridge;
        bool validationSession;

#if UNITY_EDITOR
        public bool ValidationCaptureRequests;
        public readonly List<RequestBody> ValidationRequests=new List<RequestBody>();
        public sealed class HudReviewRow {public int seat;public Rect frame,name,title;}
        public readonly List<HudReviewRow> ReviewHudRows=new List<HudReviewRow>();
        public bool ValidationTableOnly;
        public bool SessionPreviewOnly;
        public void BeginLobbyValidation(string hostSecret)
        {
            EnterHome();validationSession=true;PlayerRecord.PreviewOnly=true;secret=hostSecret;token="";endpoint="http://127.0.0.1:8765";nickname="大厅验证";lobby.Home();
        }
        public void BeginValidationPractice(string hostSecret)
        {
            validationSession = true; endpoint = "http://127.0.0.1:8765";
            secret = hostSecret; token = ""; nickname = "Unity运行验证";
            players = 3; generation++;
            StartCoroutine(CreateValidationPractice());
        }
        IEnumerator CreateValidationPractice()
        {
            // This endpoint is the dedicated local test host, never a phone save.
            yield return Send(new RequestBody {op="recoverHost",host=secret});
            if(State!=null && State.host)yield return Send(new RequestBody {op="close"});
            yield return CreateOrRecover(true);
        }
        public void ShowValidationFixture(RoomView fixture)
        {
            CancelHandDrag(false);
            StopAllCoroutines(); Busy = false;requestIsPoll=false;requestOperation=null;ResetAutoPlay();fixture.Normalize(); State = fixture; active = true; page = "home";
            introduction.Reset();allLast.Reset();ResetWaitPress();validationWaitInput=false;
            nextPoll = float.PositiveInfinity; ClearSelection();localHand.Reset();
            table.Render(fixture);gameAudio.SetScene(fixture);
            effects.Reset();resultDisplay.Reset();choosingKind=null;waitDecisionKey=waitHandKey=null;ObserveWaitState();yakuman.Reset();yakuman.Observe(State);
        }
        public void ValidationApplyState(RoomView fixture){fixture.Normalize();State=fixture;ObserveHandDrag();ObserveWaitState();yakuman.Observe(fixture);introduction.Observe(fixture,true);allLast.Observe(fixture);RebindSelection();table.Render(fixture);gameAudio.SetScene(fixture);}
#endif

        void Awake()
        {
            AppPreferences.Load();
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            Screen.orientation = ScreenOrientation.LandscapeLeft;
            table = gameObject.AddComponent<TableRenderer>(); table.Client = this;
            effects = gameObject.AddComponent<TableEffects>();
            voice = gameObject.AddComponent<RoleVoice>();
            gameAudio = gameObject.AddComponent<GameAudio>();settlementAudio=gameObject.AddComponent<SettlementAudio>();
            playlistAudio = gameObject.AddComponent<PlaylistAudio>(); playlistAudio.Initialize(this);
            nativeSettings = new NativeSettingsUi(playlistAudio);
            gameObject.AddComponent<CharacterPackService>();CharacterResourceUi.Current=new CharacterResourceUi();
            gameObject.AddComponent<WardrobePackService>();WardrobeResourceUi.Current=new WardrobeResourceUi();gameObject.AddComponent<WardrobeResourceOverlay>();
            gameObject.AddComponent<ResourceRoomCoordinator>();
            tap = gameObject.AddComponent<ScreenTapEffect>();
            lobby=gameObject.AddComponent<LobbyController>();lobby.Initialize(this);
            musicMuted=PlayerPrefs.GetInt("riichi.musicMuted",0)!=0;effectsMuted=PlayerPrefs.GetInt("riichi.effectsMuted",0)!=0;
            musicVolume=PlayerPrefs.GetFloat("riichi.musicVolume",.35f);effectsVolume=PlayerPrefs.GetFloat("riichi.effectsVolume",.8f);
            gameAudio.Configure(!musicMuted,musicVolume,!effectsMuted,effectsVolume);
            nickname = PlayerPrefs.GetString("riichi.name", "旅人");
            endpoint = PlayerPrefs.GetString("riichi.server", endpoint);
            secret = PlayerPrefs.GetString("riichi.editorHost", "");
            volume = PlayerPrefs.GetFloat("riichi.volume", .8f);
            muted = PlayerPrefs.GetInt("riichi.muted", 0) != 0;
            token = PlayerPrefs.GetString("riichi.token:" + endpoint, "");
            LoadSession();
            voice.Configure(!muted, volume);settlementAudio.Configure(!muted,volume);
            ApplyAudioSettings();
            font = Resources.Load<Font>("Majsoul/Font/game") ?? Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "Noto Sans CJK SC", "sans-serif" }, 24);
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                bridge = new AndroidJavaClass("com.yunjian.riichi.UnityHostBridge");
                using (var unity = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                    bridge.CallStatic("start", unity.GetStatic<AndroidJavaObject>("currentActivity"));
                StartCoroutine(WaitForHost());
            }
            catch (Exception e) { message = "手机房主服务启动失败：" + e.Message; }
#endif
        }
        IEnumerator WaitForHost()
        {
            for (int i = 0; i < 60; i++)
            {
                var config = JsonUtility.FromJson<HostConfig>(bridge.CallStatic<string>("config"));
                secret = config.host; addresses = string.Join("\n", config.addresses ?? new string[0]);
                hostError = config.error ?? "";
                if (config.ready) yield break;
                yield return new WaitForSecondsRealtime(.25f);
            }
            message = "房主服务尚未就绪。" + hostError;
        }
        public static bool ValidEndpoint(string value)
        {
            if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) || uri.Scheme != "http" || uri.Port != 8765 || uri.AbsolutePath != "/" || !string.IsNullOrEmpty(uri.Query) || !string.IsNullOrEmpty(uri.Fragment) || !string.IsNullOrEmpty(uri.UserInfo)) return false;
            if (!IPAddress.TryParse(uri.Host, out var ip) || ip.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork) return false;
            var a = ip.GetAddressBytes();
            return a[0] == 127 || a[0] == 10 || (a[0] == 192 && a[1] == 168) || (a[0] == 172 && a[1] >= 16 && a[1] <= 31);
        }
        string selectedFace;int selectedCopy;
        void ClearSelection(){SelectedAction=null;SelectedIndex=-1;selectedFace=null;selectedCopy=0;selectedHandId=-1;}
        void RebindSelection()
        {
            if(selectedFace==null || State==null || (State.phase!="play" && State.phase!="reaction")){ClearSelection();return;}
            var hand=OrderedHand(State);int copy=0,index=localHand.IndexOf(selectedHandId);
            if(index<0&&selectedHandId<0)for(int i=0;i<hand.Count;i++)if(hand[i].Face==selectedFace && copy++==selectedCopy){index=i;break;}
            if(index<0){ClearSelection();return;}
            SelectedIndex=index;selectedHandId=hand[index].Id;bool drawn=hand[index].Drawn;
            var choices=State.options.Where(o=>o.kind==(RiichiMode?"riichi":"discard")).ToArray();
            SelectedAction=TableRenderer.HandChoice(State,selectedFace,drawn,RiichiMode)?.id;
            if(choices.Length>0 && SelectedAction==null&&!handGesture.Captured)ClearSelection();
        }
        public void SelectTile(int index, string action)
        {
            if(table.ArrangingHand || AutoPlaying || tableEmotes.BlocksTableInput || lobby.OverlayActive || State==null || (State.phase!="play" && State.phase!="reaction"))return;
            var hand=OrderedHand(State);if(index<0 || index>=hand.Count)return;
            bool legal=action!=null && State.options.Any(o=>o.id==action && (o.kind=="discard" || o.kind=="riichi"));
            bool choosing=State.options.Any(o=>o.kind==(RiichiMode?"riichi":"discard"));
            if(choosing && !legal)return;
            if(legal && OptionsReady && !Busy && SelectedIndex==index && SelectedAction==action){SubmitHandAction(action,hand[index].Id);return;}
            ChooseHand(index);
        }
        public void Act(string id) { if(!OptionsReady)return;CancelHandDrag(false);choosingKind=null;if(id.StartsWith("discard:")||id.StartsWith("riichi:"))ResetWaitPress();
#if UNITY_EDITOR
            if(ValidationCaptureActions){ValidationLastAction=id;ValidationActionCount++;return;}
#endif
            StartCoroutine(Send(new RequestBody { op = "action", action = id })); }
        public bool TrySendEmote(int emoji){if(!active||Busy||State==null||State.phase!="play"&&State.phase!="reaction"||tableEmotes.Cooldown>0)return false;var role=CharacterRoster.Find(State.players[State.you].character);if(role?.emojis.Contains("Emoji/"+role.key+"/"+emoji)!=true)return false;StartCoroutine(Send(new RequestBody{op="emote",emoji=emoji}));return true;}
        IEnumerator Send(RequestBody req, Action success = null, bool poll = false, Action<string> failure=null)
        {
            if (Busy || IsReplaying) yield break;
            if(req.op=="start"&&State?.resourceProtocol==1&&State.resourceSetup==null)req.op="prepareResources";
            if(req.op=="create"||req.op=="join"||req.op=="character"){CharacterRoster.FillRequest(req);req.wardrobe=WardrobeLoadout.Local();req.profile=PlayerRecord.Profile;}
            else if(req.op=="profile")req.profile=PlayerRecord.Profile;
            if(req.op=="create"||req.op=="join"||req.op=="profile")req.publicCard=PublicOpponentCard.FromLocal();
            if(req.op!="create"&&req.op!="join")req.recentOpponentsAck=RecentOpponents.Acknowledgement(State);
            if(req.op=="create"||req.op=="addBot"||req.op=="fillBots"||req.fillBots)CharacterRoster.FillBotRequest(req);
#if UNITY_EDITOR
            if(ValidationCaptureRequests){ValidationRequests.Add(req);success?.Invoke();yield break;}
#endif
            if (!ValidEndpoint(endpoint)) {if(req.op=="action")RestoreSubmittedHand(); message = "请输入局域网 IPv4 地址，端口固定为 8765"; yield break; }
            if(active&&pendingUserActivity){req.userActive=true;pendingUserActivity=false;}
            requestOperation=req.op;Busy = true;requestIsPoll=poll;
            int gen = generation, pollRevision = statePollRevision;
            bool statePoll = poll && req.op == "state";
            req.token = token; req.version = State != null ? State.version : -1;
            req.id = Guid.NewGuid().ToString("N");
            using (var web = new UnityWebRequest(endpoint + "/api", "POST"))
            {
                web.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(req.ToWireJson()));
                web.downloadHandler = new DownloadHandlerBuffer();
                web.SetRequestHeader("Content-Type", "application/json");
                web.timeout = 16; web.redirectLimit = 0;
                ReviewCountReplayNetwork();
                yield return web.SendWebRequest();
                Busy = false;requestIsPoll=false;requestOperation=null;
                if (IsReplaying || gen != generation || statePoll && !StatePollCurrent(pollRevision)) yield break;
                if (web.result != UnityWebRequest.Result.Success) {if(req.op=="action")RestoreSubmittedHand(); if(poll)resumingConnection=true;if(failure!=null)failure("连接中断："+web.error);else message = "连接中断，正在重连：" + web.error; yield break; }
                RoomReply reply;
                try { reply = RoomReply.Parse(web.downloadHandler.text); }
                catch (Exception e) {if(req.op=="action")RestoreSubmittedHand(); if(failure!=null)failure("房主响应无法解析");else message = "房主响应无法解析：" + e.Message; yield break; }
                if (reply == null || !reply.ok) {
                    if(req.op=="action")RestoreSubmittedHand();
                    if(reply?.code=="ROOM_ACTIVE"&&reply.state!=null){CacheSession(reply.state,endpoint,reply.token);message="";lobby.ShowPendingSession();}
                    else {message="";if(failure!=null)failure(reply?.error??"无效响应");else lobby.ShowMediumNotice("连接提示",reply?.error??"无效响应");}
                    yield break;
                }
                message = "";
                if (!string.IsNullOrEmpty(reply.token))
                {
                    token = reply.token;
                    if (!validationSession)
                    {
                        PlayerPrefs.SetString("riichi.token:" + endpoint, token);
                        PlayerPrefs.SetString("riichi.server", endpoint); PlayerPrefs.Save();
                    }
                }
                if (reply.state != null)
                {
                    bool gone=active&&(reply.state.phase=="empty"||reply.state.phase=="join");
                    if(gone){ForgetSession();EnterHome();lobby.Home();lobby.ShowSessionCancelled();}
                    else ApplyRoomState(reply.state,poll&&req.op=="resume");
                }
                if(req.op=="resume")resumingConnection=false;
                success?.Invoke();
            }
        }
        bool characterSelectionDirty;
        public void PublishCharacterSelection(){if(active&&State?.phase=="lobby"&&State.resourceSetup==null){characterSelectionDirty=true;FlushCharacterSelection();}}
        void FlushCharacterSelection(){
            if(!characterSelectionDirty)return;
            if(!active||State?.phase!="lobby"||State.resourceSetup!=null){characterSelectionDirty=false;return;}
            if(!Busy){characterSelectionDirty=false;StartCoroutine(Send(new RequestBody{op="character"}));}
        }
        // Rank and title shown to the other seats; refreshed after each recorded match.
        bool profileDirty;
        public void PublishRankProfile(){profileDirty=true;}
        void FlushRankProfile(){if(profileDirty&&active&&State!=null&&State.phase!="empty"&&State.phase!="join"&&!Busy){profileDirty=false;StartCoroutine(Send(new RequestBody{op="profile"}));}}
        public bool SendResourceRequest(RequestBody request,Action done=null){if(Busy||!active)return false;StartCoroutine(Send(request,done));return true;}
        void ResetWaitPress()
        {waitPressCaptured=false;waitPressCancelled=false;waitHoldVisible=false;}
        void ObserveWaitState()
        {
            string handKey=State==null?null:State.audioRoom+":"+State.matchSeq+":"+State.handSeq+":"+State.round+":"+State.honba+":"+State.you;
            if(handKey!=waitHandKey){waitHandKey=handKey;waitAutoShown=false;}
            bool discardDecision=State!=null&&State.phase=="play"&&State.turn==State.you&&State.options.Any(o=>o.kind=="discard"||o.kind=="riichi");
            bool hasWaits=State!=null&&((State.waitDetails?.Length??0)>0||discardDecision&&(State.discardHints??new DiscardHint[0]).Any(h=>(h.waits?.Length??0)>0));
            if(State==null||(State.phase!="play"&&State.phase!="reaction")||!hasWaits){
                waitDecisionKey=null;ResetWaitPress();return;
            }
            // A poll of the same ron/skip decision must preserve both an open
            // popup and its in-flight touch. Version changes also include
            // presence updates, so identify the actual public table decision.
            string next=State.audioRoom+":"+State.matchSeq+":"+State.handSeq+":"+State.phase+":"+State.turn+":"+string.Join(",",State.hand)+":"+State.drawn+":"+string.Join(";",State.players.Select(p=>p.river.Length+"/"+string.Join(",",p.melds)))+":"+State.pending?.from+":"+State.pending?.kind+":"+State.pending?.tile;
            if(next==waitDecisionKey)return;
            waitDecisionKey=next;waitPressCaptured=false;waitPressCancelled=false;
            // Turn changes and polling never open a popup. Only the first
            // prospective tenpai discard in this hand may open it automatically.
            waitHoldVisible=false;
        }
        // Capture the whole gesture, including release outside the button, so
        // dragging off this read-only control cannot accidentally discard a tile.
        bool UpdateWaitPointer(Vector2 point,bool down,bool held,bool up,float now)
        {
            bool consumed=waitPressCaptured;
            if(!WaitIndicatorVisible){ResetWaitPress();return consumed;}
            if(down&&waitHoldVisible&&!waitButtonScreenRect.Contains(point)){if(waitPanelScreenRect.Contains(point))return true;waitHoldVisible=false;}
            if(down && waitButtonScreenRect.Contains(point)){
                waitPressCaptured=true;waitPressCancelled=false;consumed=true;
            }
            if(!waitPressCaptured)return consumed;
            if(up || !held){bool toggle=!waitPressCancelled&&waitButtonScreenRect.Contains(point);waitPressCaptured=false;waitPressCancelled=false;if(toggle)waitHoldVisible=!waitHoldVisible;return true;}
            if(!new Rect(waitButtonScreenRect.x-10,waitButtonScreenRect.y-10,waitButtonScreenRect.width+20,waitButtonScreenRect.height+20).Contains(point))waitPressCancelled=true;
            return true;
        }
        void OnApplicationFocus(bool focused){if(!focused){CancelHandDrag(false);ResetWaitPress();}}
        void OnDisable(){CancelHandDrag(false);ResetWaitPress();}
        void Update()
        {
            if(IsReplaying){TickReplay();return;}
            if(IsSpectating){TickSpectator();return;}
            FlushAutoPlay();
            UpdateTableProfile();
            FlushCharacterSelection();
            tableEmotes.TickPointer();
            tableEmotes.Observe(State);
            if(wardrobeSelectionRevision!=WardrobeSelection.Revision){wardrobeSelectionRevision=WardrobeSelection.Revision;resourceSelectionDirty=true;}
            if(resourceSelectionRevision!=CharacterPackService.Revision){resourceSelectionRevision=CharacterPackService.Revision;resourceSelectionDirty=true;}if(resourceSelectionDirty&&active&&State?.phase=="lobby"&&State.resourceSetup==null&&!Busy){resourceSelectionDirty=false;PublishCharacterSelection();}
            if(!resourceStartupOffered&&!validationSession&&!CharacterRoster.PreviewOnly&&!active&&Time.timeSinceLevelLoad>3&&lobby.Page==LobbyController.ScreenPage.Home){resourceStartupOffered=true;CharacterResourceUi.Current.OfferStartup();}
            ApplyAudioSettings();
            introduction.Tick(gameAudio);
            GetComponent<CharacterVoicePlayback>()?.Tick(introduction.Active,DressPreviewing||lobby.OverlayActive||page=="settings");
            if(active&&(Input.anyKeyDown||Input.GetMouseButton(0)||Input.mouseScrollDelta.sqrMagnitude>0))pendingUserActivity=true;
            yakuman.Tick(active&&State!=null&&(State.phase=="play"||State.phase=="reaction")&&!introduction.Active&&!lobby.OverlayActive&&!showRoom&&page!="settings"&&!AutoPlaying,gameAudio);
            // Every press, on the table or the HUD, gets Majsoul's sakura tap burst.
            if(Input.GetMouseButtonDown(0))tap.Play(Input.mousePosition);
            if(DressPreviewing){}
            else if(State?.phase=="result" && (State.result.draw || !effects.ShowWinPresentation)){
                resultDisplay.Observe(State);settlementAudio.Tick(State,resultDisplay,true,gameAudio);
#if UNITY_EDITOR
                bool livePresentation=!SessionPreviewOnly;
#else
                bool livePresentation=true;
#endif
                if(livePresentation&&active&&!Busy&&!introduction.Active&&!effects.HasPendingActions&&!lobby.OverlayActive&&page!="settings"&&resultDisplay.Tick(State,AutoPlaying)==ResultPresentation.Action.Ready)
                    StartCoroutine(Send(new RequestBody{op="ready",handSeq=State.handSeq}));
            }
            else if(State?.phase!="result")settlementAudio.Reset();
            bool waitInputConsumed=waitPressCaptured;
#if UNITY_EDITOR
            if(!validationWaitInput)
#endif
            waitInputConsumed=UpdateWaitPointer(new Vector2(Input.mousePosition.x,Screen.height-Input.mousePosition.y),Input.GetMouseButtonDown(0),Input.GetMouseButton(0),Input.GetMouseButtonUp(0),Time.unscaledTime);
#if UNITY_EDITOR
            if(!SessionPreviewOnly)
#endif
            FlushRankProfile();
            FlushResultRequest();
            if (active && !Busy && Time.unscaledTime >= nextPoll) { nextPoll = Time.unscaledTime + .65f;
#if UNITY_EDITOR
                if(!SessionPreviewOnly)
#endif
                StartCoroutine(Send(new RequestBody { op = resumingConnection?"resume":"state",room=State?.audioRoom }, null, true)); }
            if(active&&State?.phase!="lobby"&&Input.GetKeyDown(KeyCode.Escape)){if(CloseTableProfileMenu()||tableEmotes.Back()){}else if(page=="settings")LobbyCloseSettings();else if(lobby.OverlayActive)lobby.BackFromTableOverlay();else lobby.ShowMatchExit();}
            if(DressPreviewing)return;
#if UNITY_EDITOR
            if(!validationHandInput)
#endif
            UpdateHandPointer(Input.mousePosition,Input.GetMouseButtonDown(0),Input.GetMouseButton(0),Input.GetMouseButtonUp(0),Time.unscaledTime,waitInputConsumed||NativePanel.DismissedPointer||Input.touchCount>1);
        }
        bool InUI(Vector3 mouse)
        {
            float x = mouse.x, y = Screen.height - mouse.y;
            return ProfilesBlockTable || showRoom || page == "settings" || tableEmotes.BlocksTableInput || lobby.OverlayActive || uiButtons.Any(r => r.Contains(new Vector2(x, y)));
        }
        void EnterHome()
        {
            CancelHandDrag(false);
            CloseTableProfileMenu();
            generation++; ResetAutoPlay(); active = false; State = null;tableEmotes.Observe(null); ClearSelection();localHand.Reset(); RiichiMode = false;showRoom=false;
            page = "home";introduction.Reset();allLast.Reset();ResetWaitPress();waitDecisionKey=null;table.Clear(); voice.Reset();gameAudio.Reset();settlementAudio.Reset();effects.Reset();resultDisplay.Reset();choosingKind=null;
            GetComponent<CharacterVoicePlayback>()?.ResetRoom();
        }
        void StartRoom(bool practice)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            endpoint = "http://127.0.0.1:8765";
#endif
            generation++; token = PlayerPrefs.GetString("riichi.token:" + endpoint, "");
            PlayerPrefs.SetString("riichi.name", nickname); PlayerPrefs.SetString("riichi.editorHost", secret); PlayerPrefs.Save();
            StartCoroutine(CreateOrRecover(practice));
        }
        IEnumerator CreateOrRecover(bool practice)
        {
            bool recovered = false;
            // Reuse a phone's existing room without discarding its save.
            yield return Send(new RequestBody { op = "recoverHost", host = secret }, () => recovered = true);
            if (recovered) yield break;
            yield return Send(new RequestBody { op = "create", host = secret, name = nickname, n = players, rounds = rounds, red = red, bots = practice },
                () => { if (practice) StartCoroutine(Send(new RequestBody { op = "start", fillBots = true })); });
        }
        void JoinRoom(string roomId=null, bool requireLobby=false, Action<string> failure=null)
        {
            string address = endpoint.Trim().TrimEnd('/');
            if (!address.StartsWith("http://")) address = "http://" + address;
            if (Uri.TryCreate(address, UriKind.Absolute, out var uri) && uri.IsDefaultPort) address += ":8765";
            if (!ValidEndpoint(address)) { if(failure!=null)failure("请输入同一局域网内的房主 IPv4 地址");else lobby.ShowMediumNotice("加入房间","请输入同一局域网内的房主 IPv4 地址"); return; }
            endpoint = address; generation++; token = PlayerPrefs.GetString("riichi.token:" + endpoint, "");
            StartCoroutine(Send(new RequestBody { op = "join", name = nickname, pin = pin, roomId=roomId, requireLobby=requireLobby },
                ()=>{if(State!=null&&State.phase!="lobby")introduction.Reenter(State);},failure:failure));
        }
        // Narrow lobby adapter. The existing action/selection/rendering path
        // remains owned by this client and is not called by the new screens.
        public LobbyController Lobby => lobby;
        public bool LobbyActive => active;
        public bool LobbyPlaying => IsReplaying || IsSpectating || active && State!=null && State.phase!="lobby";
        public bool LobbyOverlayVisible => showRoom || page=="settings" || CharacterResourceUi.Current?.ModalOpen==true || WardrobeResourceUi.Current?.ModalOpen==true || State?.resourceSetup!=null;
        public bool LobbyCloseSettings(){if(page!="settings")return false;if(nativeSettings.Back())page="home";return true;}
        public string LobbyNickname { get=>nickname;set{nickname=value;PlayerPrefs.SetString("riichi.name",value);PlayerPrefs.Save();} }
        public string LobbyEndpoint => endpoint;
        public string InvitationPayload {
            get {
                if(string.IsNullOrEmpty(State?.pin))return "";
                var hosts=State.host&&!string.IsNullOrWhiteSpace(addresses)?addresses.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries):new[]{endpoint};
                return RoomQr.EncodeInvite(State.pin,hosts.Where(ValidEndpoint).Where(host=>Application.isEditor||!new Uri(host).IsLoopback));
            }
        }
        public string LobbyInviteText => "房间号："+(State?.pin??"")+"\n房主地址：\n"+(string.IsNullOrEmpty(addresses)?endpoint:addresses)+"\n连接同一局域网后输入房间号加入，也可接替电脑座位。";
        public void LobbyOpenSettings(){CancelHandDrag();CloseTableProfileMenu();tableEmotes.Close();nativeSettings.Open();page="settings";}
        void UseLocalHost()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            endpoint="http://127.0.0.1:8765";
#endif
            generation++;token=PlayerPrefs.GetString("riichi.token:"+endpoint,"");
        }
        public void LobbyCreate(int count,int length,bool useRed,string category,int idleSeconds=120,int aiLevel=1,int spectate=0)
        {
            if(Busy)return;
            if(string.IsNullOrWhiteSpace(nickname)){message="请先在个人设置中填写昵称";return;}
            UseLocalHost();players=count;rounds=length;red=useRed;
            StartCoroutine(Send(new RequestBody{op="create",host=secret,name=nickname,n=count,rounds=length,idleSeconds=idleSeconds,aiLevel=aiLevel,red=useRed,category=category,lobbyFlow=true,spectate=spectate}));
        }
        public void LobbyRecover(){if(Busy)return;UseLocalHost();StartCoroutine(Send(new RequestBody{op="recoverHost",host=secret}));}
        public void LobbyJoin(string address,string code,string restore,string roomId=null,bool requireLobby=false,Action<string> failure=null)
        {
            if(Busy)return;endpoint=address;pin=code;recovery=restore;JoinRoom(roomId,requireLobby,failure);
        }
        public void LobbyCommand(string operation,int seat=0)
        {
            if(Busy||State?.phase!="lobby")return;
            StartCoroutine(Send(new RequestBody{op=operation,seat=seat}));
        }
        public void LobbyReady(bool ready){if(!Busy&&State?.phase=="lobby")StartCoroutine(Send(new RequestBody{op="lobbyReady",ready=ready}));}
        public void LobbyLeave()
        {
            if(Busy||State?.phase!="lobby")return;string oldEndpoint=endpoint;
            StartCoroutine(Send(new RequestBody{op=State.host?"closeLobby":"leaveLobby"},()=>{
                ForgetSession();EnterHome();lobby.Home();
            }));
        }
        void Styles()
        {
            if (label != null) return;
            label = new GUIStyle(GUI.skin.label) { font = font, fontSize = 22, wordWrap = true };
            label.normal.textColor = new Color(.96f, .93f, .84f);
            small = new GUIStyle(label) { fontSize = 17 };
            title = new GUIStyle(label) { fontSize = 35, fontStyle = FontStyle.Bold };
            button = new GUIStyle(GUI.skin.button) { font = font, fontSize = 23, padding = new RectOffset(10, 10, 7, 7) };
            field = new GUIStyle(GUI.skin.textField) { font = font, fontSize = 23 };
            caption = new GUIStyle(small) { fontSize = 12, wordWrap = false, clipping = TextClipping.Clip };
            centered = new GUIStyle(caption) { alignment = TextAnchor.MiddleCenter };
            tableButton = new GUIStyle(centered) { fontSize = 18 };
        }
        static void Fill(Rect r, Color color) { var old = GUI.color; GUI.color = color; GUI.DrawTexture(r, Texture2D.whiteTexture); GUI.color = old; }
        bool Button(Rect r, string text)
        {
            Vector3 a = GUI.matrix.MultiplyPoint3x4(new Vector3(r.x, r.y, 0)), b = GUI.matrix.MultiplyPoint3x4(new Vector3(r.xMax, r.yMax, 0));
            uiButtons.Add(Rect.MinMaxRect(a.x, a.y, b.x, b.y));
            bool old = GUI.enabled; GUI.enabled = old && !Busy;
            Fill(r, new Color(.48f, .4f, .27f, .95f));
            Fill(new Rect(r.x + 1, r.y + 1, r.width - 2, r.height - 2), new Color(.065f, .105f, .17f, .96f));
            bool pressed = GUI.Button(r, text, tableButton); GUI.enabled = old; return pressed;
        }
        bool ResultButton(Rect r,string value)
        {
            var a=GUI.matrix.MultiplyPoint3x4(new Vector3(r.x,r.y,0));var b=GUI.matrix.MultiplyPoint3x4(new Vector3(r.xMax,r.yMax,0));
            uiButtons.Add(Rect.MinMaxRect(a.x,a.y,b.x,b.y));
            // A background state poll must not swallow the press; its request is queued below.
            bool enabled=GUI.enabled;GUI.enabled&=!CommandBusy&&pendingResultRequest==null;
            bool pressed=GUI.Button(r,"",GUIStyle.none);GUI.enabled=enabled;return pressed;
        }
        void Panel(Rect r)
        {
            Fill(r, new Color(.48f, .4f, .27f, .95f));
            Fill(new Rect(r.x + 1, r.y + 1, r.width - 2, r.height - 2), new Color(.045f, .065f, .10f, .95f));
        }
        Texture2D Skin(string name)
        {
            if (!skin.TryGetValue(name, out var texture)) { texture = Resources.Load<Texture2D>("Majsoul/UI/" + name)??Resources.Load<Texture2D>("Majsoul/TablePolish/"+name)??Resources.Load<Texture2D>("Majsoul/TableLook/Sprites/"+name); skin[name] = texture; }
            return texture;
        }
        bool SkinButton(Rect r, string sprite, string tooltip)
        {
            Vector3 a = GUI.matrix.MultiplyPoint3x4(new Vector3(r.x, r.y, 0)), b = GUI.matrix.MultiplyPoint3x4(new Vector3(r.xMax, r.yMax, 0));
            uiButtons.Add(Rect.MinMaxRect(a.x, a.y, b.x, b.y));
            var texture = Skin(sprite); if (texture != null) GUI.DrawTexture(r, texture, ScaleMode.ScaleToFit);
            bool enabled = GUI.enabled; GUI.enabled &= !Busy;
            bool clicked = GUI.Button(r, new GUIContent("", tooltip), GUIStyle.none); GUI.enabled = enabled; return clicked;
        }
        void ShadowLabel(Rect r, string text, GUIStyle style, Color color)
        {
            Color old = GUI.color; GUI.color = new Color(0, 0, 0, .85f); GUI.Label(new Rect(r.x + 1, r.y + 1, r.width, r.height), text, style);
            GUI.color = color; GUI.Label(r, text, style); GUI.color = old;
        }
        void PortraitFrame(Rect r, bool current,int seat=-1)
        {
            var chosen=WardrobeRuntime.Item(TableView,seat,"headFrame");
            if(chosen!=null&&chosen.id!="headframe_default"){
                var frame=WardrobeCatalog.Texture(chosen.texture);if(frame!=null){GUI.DrawTexture(WardrobeCatalog.AvatarFrameRect(new Rect(r.x+3,r.y+3,r.width-6,r.height-6),chosen),frame,ScaleMode.ScaleToFit,true);return;}
            }
            var texture = Skin("headframe-default"); if (texture == null) return;
            Color old = GUI.color; GUI.color = current ? new Color(1, .70f, .60f) : Color.white;
            float[] x = { r.x, r.x + 4, r.xMax - 4, r.xMax }, y = { r.y, r.y + 4, r.yMax - 4, r.yMax };
            float edge = 18f / texture.width; float[] uv = { 0, edge, 1 - edge, 1 };
            for (int iy = 0; iy < 3; iy++) for (int ix = 0; ix < 3; ix++)
            {
                if (ix == 1 && iy == 1) continue;
                GUI.DrawTextureWithTexCoords(Rect.MinMaxRect(x[ix], y[iy], x[ix + 1], y[iy + 1]), texture, new Rect(uv[ix], 1 - uv[iy + 1], uv[ix + 1] - uv[ix], uv[iy + 1] - uv[iy]));
            }
            GUI.color = old;
        }
        void OnGUI()
        {
            GUI.depth=0;
#if UNITY_EDITOR
            reviewTableControls.Clear();
#endif
            OriginalTiles.InGui = true;
            try { DrawGui(); } finally { OriginalTiles.InGui = false; }
            if((IsReplaying||IsSpectating||active&&State?.phase!="lobby")&&!introduction.Active)lobby.DrawTableOverlay();
            DrawSpectateFade();
            tap.Render();
        }
        void DrawGui()
        {
            if(IsReplaying){DrawReplay();return;}
            if(IsSpectating){DrawSpectatorTable();return;}
            if(introduction.Active){introduction.Draw();return;}
            Styles(); uiButtons.Clear(); var previous = GUI.matrix;
            CurrentWaitPanel=new Rect();CurrentWaitButton=new Rect();waitButtonScreenRect=new Rect();
            if(State?.phase!="result")resultDisplay.Reset();
            bool playing = active && State != null && (State.phase == "play" || State.phase == "reaction" || (State.phase == "result" && effects.ShowWinPresentation));
            viewport = TableViewport.Fit(Screen.width, Screen.height, Screen.safeArea, playing);
            GUI.matrix = viewport.Matrix;
            if(DressPreviewing){
                // Table HUD without controls, then the preview chrome from the lobby.
                viewport=TableViewport.Fit(Screen.width,Screen.height,Screen.safeArea,true);GUI.matrix=viewport.Matrix;
                bool interactive=GUI.enabled;GUI.enabled=false;if(State!=null)DrawTableUI(true);GUI.enabled=interactive;
                GUI.matrix=previous;lobby.DrawDressPreviewOverlay();return;
            }
            bool beforeSettings = GUI.enabled; GUI.enabled &= page != "settings" && CharacterResourceUi.Current?.ModalOpen!=true && WardrobeResourceUi.Current?.ModalOpen!=true && State?.resourceSetup==null;
            if (State == null || !active) DrawHome();
            else if (State.phase == "lobby") DrawLobby();
            else if (State.phase == "result" && !effects.ShowWinPresentation) {bool enabled=GUI.enabled;GUI.enabled&=!lobby.OverlayActive;DrawResult();GUI.enabled=enabled;}
            else {bool enabled=GUI.enabled;GUI.enabled&=!lobby.OverlayActive;DrawTableUI();GUI.enabled=enabled;}
            GUI.enabled = beforeSettings;
            // Dialogs retain their own centered, uniformly scaled canvas.
            GUI.matrix = TableViewport.Fit(Screen.width, Screen.height, Screen.safeArea, false).Matrix;
            if (!lobby.SkinPreviewOpen && !string.IsNullOrEmpty(message)) { Panel(new Rect(190, 658, 900, 52)); GUI.Label(new Rect(205, 670, 870, 32), message, small); }
            if (showRoom) DrawRoom();
            if (page == "settings") DrawSettings();
            GUI.matrix = previous;
        }
        void HudNumber(int value, float x, float y, float scale)
        {
            string text = value.ToString();
            for (int i=0;i<text.Length;i++)
            {
                var digit = Resources.Load<Texture2D>("Majsoul/Hud/w_" + text[i]);
                if (digit != null) GUI.DrawTexture(new Rect(x+i*25*scale,y,24*scale,36*scale),digit,ScaleMode.ScaleToFit);
            }
        }
        void DrawHome()
        {
            lobby.Draw();
        }
        void DrawLobby()
        {
            lobby.Draw();
        }
        void DrawTableUI(bool passive=false)
        {
            float w = viewport.Width, h = viewport.Height;
            if(!passive)DismissTableProfileOutside(State);
            // The wardrobe preview table has only its own close button.
            if (!DressPreviewing) {
            if (SkinButton(new Rect(w - 175, 20, 40, 40), "replay_collect", "邀请好友")) lobby.OpenInvitation(true);
            if (SkinButton(new Rect(w - 117, 20, 40, 40), "btn_settings", "设置")) LobbyOpenSettings();
            if (SkinButton(new Rect(w - 59, 20, 40, 40), "btn_leave", "退出牌局")) { lobby.ShowMatchExit(); return; }
            }
            DrawTableHud(State, !passive && !tableEmotes.BlocksTableInput);
            if(passive)return;
            DrawPlayerTableControls(w,h);
        }
        void DrawTableHud(RoomView view, bool clickable)
        {
            float w=viewport.Width, h=viewport.Height;
            // Original UI_DesktopInfo top-left node coordinates, uniformly scaled.
            const float k = .55f, ox = 34, oy = .6f;
            GUI.DrawTexture(new Rect(ox + 11*k, oy + 28*k, 313*k, 158*k), Skin("left_top"), ScaleMode.ScaleToFit);
            for (int i = 0; i < 5; i++)
            {
                Rect tile = new Rect(ox + (28+i*56)*k, oy + 44*k, 54*k, 81*k);
                string indicator=i<view.indicators.Length?view.indicators[i]:null;
                var preview=table.DoraTexture(indicator,table.IsMatchingTile(indicator));if(preview!=null)GUI.DrawTexture(tile,preview,ScaleMode.ScaleToFit);
            }
            HudNumber(view.sticks, ox + 117*k, oy + 139*k, k);
            HudNumber(view.honba, ox + 256*k, oy + 139*k, k);
            // The brush font's ascenders exceed its line box; never clip the caption.
            if(roomCaption==null){roomCaption=new GUIStyle(centered){font=Resources.Load<Font>("Majsoul/Settlement/round-font-chs"),fontSize=24,clipping=TextClipping.Overflow};namePlateText=new GUIStyle(centered){font=Resources.Load<Font>("Majsoul/TablePolish/name-font"),fontSize=11};}
            // container_lefttop/gamemode: bg_type band (23,186,290,51); lb_mode 309 wide, colour (.91,.686,.443).
            var band=new Rect(ox + 23*k, oy + 186*k, 290*k, 51*k);GUI.DrawTexture(band, Skin("bg_type"), ScaleMode.StretchToFill);
            string mode=view.lobby?.category=="ranked"?"段位场":view.lobby?.category=="competition"?"比赛场":"友人场";
            ShadowLabel(new Rect(band.center.x - 309*k/2, band.y, 309*k, band.height), mode+" · " + (view.n == 3 ? "三人" : "四人") + (view.rounds == 1 ? "东" : view.rounds==4?"整庄":"南"), roomCaption, new Color(.91f, .686f, .443f));
#if UNITY_EDITOR
            ReviewHudRows.Clear();
#endif
            foreach (var p in view.players.Select((v, i) => new { v, i }))
            {
                int physical = TableRenderer.PhysicalSeat(p.i, view.you);
                Vector2 anchor = TablePortraitAnchor(view,physical);
                bool turn = view.turn == p.i;
                var equippedFrame=WardrobeRuntime.Item(view,p.i,"headFrame");bool customFrame=equippedFrame!=null&&equippedFrame.id!="headframe_default";
                GUI.DrawTexture(customFrame?new Rect(anchor.x-1,anchor.y-1,64,64):new Rect(anchor.x,anchor.y,62,62),table.Portrait(p.v),ScaleMode.ScaleAndCrop);
                PortraitFrame(new Rect(anchor.x - 3, anchor.y - 3, 68, 68), turn,p.i);
                if(p.v.takeoverMask)NativeTakeoverBadge.Draw(new Rect(anchor.x,anchor.y,62,62));
                // UI_DesktopInfo container_name: bg_name_1 180x30 x.9, label 32pt x.7 x.9;
                // title 208x40 x.9 directly below. Same .55 canvas factor as the dora panel.
                TableNamePlate(view,p.i,anchor,out var frameBounds,out var nameRect,out var titleRect);GUI.DrawTexture(nameRect,Skin("bg_name_1"),ScaleMode.StretchToFill);
                string playerName=p.v.name??"";namePlateText.fontSize=playerName.Length>11?9:playerName.Length>8?10:11;ShadowLabel(nameRect,playerName,namePlateText,Color.white);
                // Players without a title show the official extendRes/title/notitle image.
                string titleName=RankRules.TitleOf(p.v);
#if UNITY_EDITOR
                ReviewHudRows.Add(new HudReviewRow{seat=p.i,frame=frameBounds,name=nameRect,title=titleRect});
#endif
                if(string.IsNullOrEmpty(titleName))PlayerTitles.DrawTitle(titleRect,PlayerTitles.Default,namePlateText);else PlayerTitles.DrawPill(titleRect,titleName,namePlateText,p.v.profile?.titleId);
                if(clickable)DrawTableProfileTarget(view,p.i,anchor);
            }
            if(clickable)DrawTableProfileMenu(view);
        }
        void DrawPlayerTableControls(float w,float h)
        {
            tableEmotes.Draw(State,w,h,TrySendEmote,Busy,r=>{var a=GUI.matrix.MultiplyPoint3x4(r.position);var b=GUI.matrix.MultiplyPoint3x4(new Vector3(r.xMax,r.yMax));uiButtons.Add(Rect.MinMaxRect(a.x,a.y,b.x,b.y));});
            DrawAutoPlay(w,h);
            string status = State.phase == "result" ? State.result.title : State.phase == "reaction" ? (State.options.Length > 0 ? "请选择操作" : "等待其他玩家响应") : State.turn == State.you ? "轮到你出牌" : State.players[State.turn].name + " 的回合";
            // With choices the centred button row speaks for itself; it occupies this band.
            // No response-waiting overlay on the table.
            if (RiichiMode) GUI.Label(new Rect(w * .5f - 210, h - 105, 420, 22), "选牌后再点一次 · 立直打出", centered);
            var bounds=table.HandScreenBounds(true);
            var top=viewport.FromScreen(new Vector2(bounds.xMin,bounds.yMax),Screen.height);
            var bottom=viewport.FromScreen(new Vector2(bounds.xMax,bounds.yMin),Screen.height);
            CurrentFuritenPanel=new Rect();
            if(CurrentFuriten && bounds.width>0){
                var badge=TableIndicators.Art("pic_zhengting");float bh=Mathf.Clamp(bottom.y-top.y,55,76),bw=bh*badge.width/badge.height;
                CurrentFuritenPanel=new Rect(top.x-bw-4,(top.y+bottom.y-bh)/2,bw,bh);
                TableIndicators.Image("pic_zhengting",CurrentFuritenPanel);
            }
            CurrentWaitButton=new Rect();waitButtonScreenRect=new Rect();
            if(WaitIndicatorVisible)DrawWaitButton(new Rect(23,h-157,64,64));
            CurrentWaitPanel=new Rect();waitPanelScreenRect=new Rect();
            if(CurrentWaitDetails.Length>0 && bounds.width>0){
                CurrentWaitPanel=TableIndicators.WaitRect(CurrentWaitDetails.Length,new Vector2((top.x+bottom.x)/2,0),top.y-10,w*.70f);
                TableIndicators.Waits(table,CurrentWaitDetails,CurrentWaitPanel);
                var a=GUI.matrix.MultiplyPoint3x4(CurrentWaitPanel.position);var b=GUI.matrix.MultiplyPoint3x4(new Vector3(CurrentWaitPanel.xMax,CurrentWaitPanel.yMax));waitPanelScreenRect=Rect.MinMaxRect(a.x,a.y,b.x,b.y);uiButtons.Add(waitPanelScreenRect);
            }
            if(!AutoPlaying)DrawActionButtons(w,h);
            effects.DrawCall(w,h);
            allLast.Draw(w,h);
        }
        void DrawWaitButton(Rect r)
        {
            CurrentWaitButton=r;
            var a=GUI.matrix.MultiplyPoint3x4(new Vector3(r.x,r.y,0));var b=GUI.matrix.MultiplyPoint3x4(new Vector3(r.xMax,r.yMax,0));
            waitButtonScreenRect=Rect.MinMaxRect(a.x,a.y,b.x,b.y);uiButtons.Add(waitButtonScreenRect);
            var icon=new Rect(r.x+6,r.y,52,48);
            GUI.DrawTexture(icon,Skin(waitHoldVisible?"ob_ting_on_btn":"ob_ting_off_btn"),ScaleMode.ScaleToFit);
            NativeUiChrome.CaptionBar(new Rect(r.x,r.y+44,64,16));
            var style=new GUIStyle(centered){font=Resources.Load<Font>("Majsoul/Lobby/Fonts/advanced"),fontSize=13,fontStyle=FontStyle.Normal};style.normal.textColor=new Color(.69804f,.73333f,.80784f);
            GUI.Label(new Rect(r.x,r.y+41,64,22),"听牌",style);
            GUI.Label(r,new GUIContent("",waitHoldVisible?"点击收起听牌":"点击查看听牌"),GUIStyle.none);
        }
        bool ActionButton(Rect r,string sprite,string tooltip)
        {
            var a=GUI.matrix.MultiplyPoint3x4(new Vector3(r.x,r.y,0));var b=GUI.matrix.MultiplyPoint3x4(new Vector3(r.xMax,r.yMax,0));
            uiButtons.Add(Rect.MinMaxRect(a.x,a.y,b.x,b.y));
            var image=effects.Art(sprite);if(image!=null)GUI.DrawTexture(r,image,ScaleMode.ScaleToFit);
            bool old=GUI.enabled;GUI.enabled&=!Busy;bool clicked=GUI.Button(r,new GUIContent("",tooltip),GUIStyle.none);GUI.enabled=old;return clicked;
        }
        public Rect[] ActionRects(float width,float height)
        {
            int count=State.options.Where(x=>x.kind!="discard" && x.kind!="riichi").Select(x=>x.kind).Distinct().Count()+(State.options.Any(x=>x.kind=="riichi")?1:0);
            // UI_ChiPengHu / UI_LiqiZimo container_btns: (-317,-230) from the centre, scale .7;
            // 384x186 buttons, pivot (.5,.2), filled from the container's right edge.
            float u=Mathf.Min(width/1920f,height/1080f),bw=384*.7f*u,bh=186*.7f*u,py=height/2+(230+(75+55.8f)*.7f)*u;
            return Enumerable.Range(0,count).Select(i=>{int slot=count-1-i;float px=width/2+(-317+(1152-192-384*slot)*.7f)*u;return new Rect(px-bw/2,py-bh*.8f,bw,bh);}).ToArray();
        }
        void ChooseActionKind(string kind)
        {
            if(Busy || !OptionsReady)return;
            var choices=State.options.Where(x=>x.kind==kind).ToArray();
            if(choices.Length==1)Act(choices[0].id);
            else if(choices.Length>1)choosingKind=choosingKind==kind?null:kind;
        }
#if UNITY_EDITOR
        public bool ValidationWaitPointer(Vector2 canvasPoint,bool down,bool held,bool up,float now)
        {
            validationWaitInput=true;var point=viewport.Matrix.MultiplyPoint3x4(canvasPoint);
            return UpdateWaitPointer(new Vector2(point.x,point.y),down,held,up,now);
        }
        public void ValidationEndWaitPointer(){validationWaitInput=false;ResetWaitPress();}
        public string ValidationChoosingKind => choosingKind;
        public void ValidationChooseActionKind(string kind) => ChooseActionKind(kind);
        public void ValidationToggleRiichi(bool on) {CancelHandDrag();RiichiMode = on;ClearSelection();table.Render(State);}
#endif
        void DrawActionButtons(float width,float height)
        {
            if(!OptionsReady)return;
            var groups=State.options.Where(x=>x.kind!="discard" && x.kind!="riichi").GroupBy(x=>x.kind).OrderBy(g=>g.Key=="pass"?1:0).ToArray();
            var rects=ActionRects(width,height);int index=0;
            if(State.options.Any(x=>x.kind=="riichi"))
            {
                if(ActionButton(rects[index++],"op_lizhi",RiichiMode?"取消立直":"立直")) {CancelHandDrag();RiichiMode=!RiichiMode;ClearSelection();table.Render(State);}
            }
            foreach(var group in groups)
            {
                string sprite=group.Key=="chi"?"op_chi":group.Key=="pon"?"op_peng":group.Key=="kan"||group.Key=="minkan"?"op_gang":group.Key=="ron"?"op_hu":group.Key=="tsumo"?"op_zimo":group.Key=="nuki"?"op_babei":group.Key=="abort9"?"op_liuju":"op_x";
                if(ActionButton(rects[index++],sprite,ActionName(group.Key)))
                {
                    ChooseActionKind(group.Key);
                }
            }
            string previewKind=choosingKind??(State.options.Any(o=>o.kind=="chi")?"chi":null);
            if(previewKind==null)return;
            var choices=State.options.Where(x=>x.kind==previewKind).ToArray();if(choices.Length==0)return;
            float choiceWidth=134;float total=Mathf.Min(width*.82f,choices.Length*choiceWidth);
            // Keep the combination panel above the button row, right-aligned with it.
            float x=Mathf.Max(28,rects[rects.Length-1].xMax-total),y=rects[0].y-90;
            TableIndicators.Panel(new Rect(x-28,y-24,total+56,112),containTiles:true);
            for(int i=0;i<choices.Length;i++)
            {
                Rect r=new Rect(x+i*total/choices.Length,y,total/choices.Length-4,66);
                var a=GUI.matrix.MultiplyPoint3x4(new Vector3(r.x,r.y,0));var b=GUI.matrix.MultiplyPoint3x4(new Vector3(r.xMax,r.yMax,0));uiButtons.Add(Rect.MinMaxRect(a.x,a.y,b.x,b.y));
                var meld=choices[i].meld;var digits=meld.Skip(1).Where(char.IsDigit).ToArray();float tw=Mathf.Min(38,(r.width-8)/Mathf.Max(1,digits.Length));
                for(int j=0;j<digits.Length;j++)GUI.DrawTexture(new Rect(r.center.x-digits.Length*tw/2+j*tw,r.y+5,tw-1,tw*1.5f),table.HandTexture(meld[0].ToString()+digits[j]),ScaleMode.ScaleToFit);
                bool old=GUI.enabled;GUI.enabled&=!Busy;if(GUI.Button(r,"",GUIStyle.none))Act(choices[i].id);GUI.enabled=old;
            }
        }
        void DrawResult()
        {
            var resultMatrix=GUI.matrix;var resultColor=GUI.color;
            {
                viewport=TableViewport.Fit(Screen.width,Screen.height,Screen.safeArea,true);GUI.matrix=viewport.Matrix;
                bool enabled=GUI.enabled;GUI.enabled=false;DrawTableUI(true);GUI.enabled=enabled;
                viewport=TableViewport.Fit(Screen.width,Screen.height,Screen.safeArea,false);GUI.matrix=resultMatrix;
            }
#if UNITY_EDITOR
            if(ValidationTableOnly)return;
#endif
            GUI.matrix=Matrix4x4.identity;GUI.color=new Color(0,0,0,resultDisplay.ShowingFinal ? .72f : State.result.draw ? .38f : .68f);GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),Texture2D.whiteTexture);GUI.color=resultColor;GUI.matrix=resultMatrix;
            var action=resultDisplay.Draw(State,table,effects,font,ResultButton);
#if UNITY_EDITOR
            if(SessionPreviewOnly)return;
#endif
            // A pressed confirm is the player's own acknowledgement, so the host may continue a match it ended under AI takeover.
            if(action==ResultPresentation.Action.Ready)pendingResultRequest=new RequestBody{op="ready",handSeq=State.handSeq,userActive=true};
            else if(action==ResultPresentation.Action.Next)pendingResultRequest=new RequestBody{op="next"};
            else if(action==ResultPresentation.Action.Home)EndCurrentMatch();
        }
        RequestBody pendingResultRequest;
        // Result buttons stay live during state polls; send the press once that poll returns.
        void FlushResultRequest()
        {
            var request=pendingResultRequest;
            if(request==null||Busy)return;
            pendingResultRequest=null;
            if(!active||State?.phase!="result"||request.op=="ready"&&request.handSeq!=State.handSeq)return;
            StartCoroutine(Send(request));
        }
        void DrawRoom()
        {
            if(NativePanel.DismissOutside(new Rect(270,120,740,450),()=>showRoom=false))return;
            Panel(new Rect(270, 120, 740, 450)); GUI.Label(new Rect(305, 145, 650, 50), "房间信息", title);
            GUI.Label(new Rect(305, 210, 650, 60), "房间号：" + State?.pin + "\n可在同一局域网下通过房间号加入。", label);
            GUI.Label(new Rect(305, 295, 650, 100), string.IsNullOrEmpty(addresses) ? endpoint : addresses, label);
            if (Button(new Rect(305, 455, 210, 55), "关闭")) showRoom = false;
            if (State != null && Button(new Rect(535, 455, 210, 55), "退出牌局")) { showRoom = false; lobby.ShowMatchExit(); }
        }
        void DrawSettings()
        {
            bool enabled=GUI.enabled;GUI.enabled&=CharacterResourceUi.Current?.ModalOpen!=true&&WardrobeResourceUi.Current?.ModalOpen!=true&&State?.resourceSetup==null;nativeSettings.Draw(()=>page="home",IsSpectating||IsReplaying);GUI.enabled=enabled;
        }
        void ApplyAudioSettings() {
            if(audioSettingsRevision==AppPreferences.Revision)return;audioSettingsRevision=AppPreferences.Revision;
            float speech=AppPreferences.Gain(4),sfx=AppPreferences.Gain(2);
            voice.Configure(speech>0,speech);settlementAudio.Configure(speech>0,speech);
            gameAudio.Configure(false,0,sfx>0,sfx);
        }
        public static string TileName(string p)
        {
            if (string.IsNullOrEmpty(p) || p.Length < 2) return "";
            if (p[0] == 'z') return "东南西北白发中"[p[1] - '1'].ToString();
            return (p[1] == '0' ? "赤5" : p[1].ToString()) + (p[0] == 'm' ? "万" : p[0] == 'p' ? "筒" : "索");
        }
        static string MeldName(string m) { return string.Join("", m.Skip(1).Where(char.IsDigit).Select(n => TileName(m[0].ToString() + n))); }
        static string ActionName(string kind)
        {
            switch (kind) { case "ron": return "荣和"; case "tsumo": return "自摸"; case "pon": return "碰"; case "chi": return "吃"; case "kan": case "minkan": return "杠"; case "nuki": return "拔北"; case "abort9": return "九种九牌"; case "pass": return "过"; default: return kind; }
        }
        void OnApplicationPause(bool pause) { if(pause){CancelHandDrag(false);introduction.Reset();resultDisplay.ClearEffects();ResetWaitPress();tap.Clear();}GetComponent<CharacterVoicePlayback>()?.Suspend(pause);voice.Suspend(pause);settlementAudio.Suspend(pause);gameAudio.Suspend(pause);if(pause)table.Opening.Cancel();effects.Reset();if(IsReplaying)ReplayApplicationPause(pause);else SessionPause(pause); }
        void OnDestroy() { if(replay!=null)ReleaseReplayPins(replay);tableEmotes.Dispose();introduction.Reset();resultDisplay.Reset();yakuman.Reset();bridge?.Dispose(); }
    }
}
