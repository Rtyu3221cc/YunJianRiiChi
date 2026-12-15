using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;

namespace YunJian.Riichi
{
    public partial class RiichiClient
    {
        // Entry reuses the table-entry MatchIntroduction: it holds on 勝負 (IntroHold) while
        // packs are still warming and hands over to the table as its cards slide out (IntroReveal).
        // Exit fades to black like leaving a spectated table.
        const float ReplayIntroHold = 2.95f, ReplayIntroReveal = 3f, ReplayExitDuration = .3f;
        enum ReplayPhase { Loading, Table, Exiting }
        enum ReplayPopup { None, Wall, Hand, Turn }

        sealed class ReplaySession
        {
            public PaipuSummary summary;
            public PaipuReplayer timeline;
            public RoomView view;
            public ReplayPhase phase;
            public ReplayPopup popup;
            public float started, progress, next;
            public int frame, seat;
            public bool playing, waits, tools = true, favorite, silentResult, suspended;
            public string error;
            public readonly HashSet<string> characters = new HashSet<string>(), wardrobePacks = new HashSet<string>();
            public readonly Dictionary<(string character, int skin), (string character, int skin)> appearances =
                new Dictionary<(string, int), (string, int)>();
        }

        ReplaySession replay;
        public bool IsReplaying => replay != null;

        public void EnterPaipuReplay(PaipuSummary summary)
        {
            if (summary == null || IsReplaying || IsSpectating || active || Busy || DressPreviewing) return;
            CloseTableProfileMenu();
            lobby.ClearTableOverlay();
            page = "home";
            replay = new ReplaySession { summary = summary, seat = summary.ownSeat, favorite = summary.favorite,
                phase = ReplayPhase.Loading, progress = .01f, started = TableUiClock };
            resultDisplay.ReadOnlyClock = () => TableUiClock;
            introduction.Reset();
            StartCoroutine(LoadPaipuReplay(replay, PaipuStore.Default));
        }

        IEnumerator LoadPaipuReplay(ReplaySession session, PaipuStore store)
        {
            yield return null; // Render the loading screen before beginning I/O.
            var read = Task.Run(() => {
                if (!store.TryRead(session.summary.roomId, session.summary.matchSeq, out string json, out string error))
                    throw new InvalidDataException(error);
                return json;
            });
            while (!read.IsCompleted && Loading(session)) yield return null;
            if (!Loading(session)) yield break;
            if (read.IsFaulted) { FailReplay(session, read.Exception.GetBaseException()); yield break; }
            session.progress = .35f;
            var project = Task.Run(() => {
                var timeline = new PaipuReplayer(read.Result);
                int frame = timeline.OpeningFrame(0);
                if (timeline.RoomId != session.summary.roomId || timeline.MatchSeq != session.summary.matchSeq ||
                    session.seat < 0 || session.seat >= timeline.Seats)
                    throw new InvalidDataException("Invalid paipu identity or seat.");
                return (timeline, frame, view: timeline.ViewAt(frame, session.seat));
            });
            while (!project.IsCompleted && Loading(session)) yield return null;
            if (!Loading(session)) yield break;
            if (project.IsFaulted) { FailReplay(session, project.Exception.GetBaseException()); yield break; }
            var first = project.Result;
            session.timeline = first.timeline;
            session.frame = first.frame;
            session.progress = .55f;
            yield return WarmReplay(session, first.view);
            if (!Loading(session)) yield break;
            ResolveReplayAppearance(session, first.view);
            PresentReplay(session, first.view, true);
            session.progress = 1;
            introduction.HoldAt(ReplayIntroHold, false);
            while (Loading(session) && introduction.Active && introduction.Age < ReplayIntroReveal) yield return null;
            if (Loading(session)) session.phase = ReplayPhase.Table;
        }

        bool Loading(ReplaySession session) => replay == session && session.phase == ReplayPhase.Loading;

        IEnumerator WarmReplay(ReplaySession session, RoomView opening)
        {
            var roles = session.timeline.Appearances.Select(p => ReplayAppearance(session, p)).Distinct().ToArray();
            // MatchIntroduction composes each card from the I0 pose of its seat slot (which may use
            // reverse-full art), so warm every slot; a card built before its art arrives stays blank.
            var textures = roles.SelectMany(p => CharacterFraming.AppearancePaths(p.skin)
                .Concat(Enumerable.Range(0, 4).Select(slot => CharacterFraming.ScenePath(p.skin, "I0", slot)))).Distinct().ToArray();
            var voices = roles.Select(p => p.character).Distinct().SelectMany(character =>
                new[] { "act_rich", "act_drich", "act_ron", "act_tumo", "act_chi", "act_pon", "act_kan", "act_babei" }
                    .Select(cue => "Voice/" + character + "/" + cue)).ToArray();
            foreach (var role in roles)
                if (session.characters.Add(role.character)) CharacterPackService.Pin(role.character);
            foreach (string path in textures) CharacterRoster.DisplayTexture(path);
            foreach (string path in voices) CharacterPackService.DisplayAsset<AudioClip>(path);
            int characterAssets = textures.Length + voices.Length;
            while (Loading(session))
            {
                int pending = textures.Count(CharacterPackService.DisplayPending) + voices.Count(CharacterPackService.DisplayPending);
                session.progress = .55f + .27f * (1 - pending / (float)Math.Max(1, characterAssets));
                if (pending == 0) break;
                yield return null;
            }
            if (!Loading(session)) yield break;
            // Portraits are ready: start the table-entry intro over the black screen; the
            // wardrobe preload below continues behind it.
            ResolveReplayAppearance(session, opening);
            introduction.Reenter(opening, () => TableUiClock);
            var ids =session.timeline.Appearances.Where(p => p.wardrobe != null)
                .SelectMany(p => typeof(WardrobeLoadout).GetFields().Select(f => (string)f.GetValue(p.wardrobe)))
                .Where(id => !string.IsNullOrEmpty(id) && WardrobePackService.Installed(id)).Distinct().ToArray();
            foreach (string id in ids)
                foreach (string pack in WardrobePackService.PinItem(id))
                    if (!session.wardrobePacks.Add(pack)) WardrobePackService.Unpin(pack);
            // A failed preload only costs warm caches; it must never strand the loading screen.
            var preload = WardrobePackService.Preload(ids, (done, total, _) => {
                if (Loading(session)) session.progress = .82f + .15f * done / Mathf.Max(1, total);
            });
            while (Loading(session))
            {
                bool more;
                try { more = preload.MoveNext(); }
                catch (Exception error) { Debug.LogWarning("Paipu replay wardrobe preload: " + error.Message); break; }
                if (!more) break;
                yield return preload.Current;
            }
#if UNITY_EDITOR
            // Review hook: stretch the warmup to prove the intro holds on 勝負.
            while (Loading(session) && ReviewBlockReplayWarmup) yield return null;
#endif
            // A local bundle can disappear or fail validation while warming.
            session.appearances.Clear();
        }

        static (string character, int skin) ReplayAppearance(ReplaySession session, PlayerView player)
        {
            var key = (player.character, player.skin);
            if (session.appearances.TryGetValue(key, out var found)) return found;
            var role = CharacterRoster.Find(player.character);
            if (role == null || !CharacterRoster.CanDisplay(role.key)) role = CharacterRoster.Find("yiji");
            int requested = role.key == player.character && CharacterPackService.Supports(role.key, player.skin)
                ? player.skin : role.defaultSkin;
            var skin = CharacterRoster.Skin(role.key, requested);
            found = (role.key, skin.id);
            session.appearances[key] = found;
            return found;
        }

        static void ResolveReplayAppearance(ReplaySession session, RoomView view)
        {
            foreach (var player in view.players)
                (player.character, player.skin) = ReplayAppearance(session, player);
        }

        void FailReplay(ReplaySession session, Exception error)
        {
            Debug.LogWarning("Paipu replay: " + error.Message);
            session.error = "無法讀取這份牌譜。";
            ExitReplay();
        }

        void SeekReplay(int frame, bool forward = false)
        {
            var session = replay;
            if (session?.phase != ReplayPhase.Table || frame < 0 || frame >= session.timeline.FrameCount) return;
            if (!forward)
            {
                session.playing = false;
                CloseReplayPopup();
            }
            RoomView view;
            try { view = session.timeline.ViewAt(frame, session.seat); }
            catch (Exception error) { FailReplay(session, error); return; }
            ResolveReplayAppearance(session, view);
            bool handChanged = view.handSeq != session.view?.handSeq;
            session.frame = frame;
            PresentReplay(session, view, !forward || handChanged);
            if (frame == session.timeline.FrameCount - 1) session.playing = false;
        }

        void PresentReplay(ReplaySession session, RoomView view, bool snapshot)
        {
            if (snapshot || view.phase == "result" && session.view?.phase != "result") CloseTableProfileMenu();
            // GUI controls can request a new frame. Render on Update so tile
            // preview cameras are permitted to prewarm the changed face/back.
            pendingReplayView = view;
            replaySnapshot = snapshot;
        }

        RoomView pendingReplayView;
        bool replaySnapshot;
        void PresentPendingReplay()
        {
            var view = pendingReplayView;
            if (view == null) return;
            pendingReplayView = null;
            if (replaySnapshot) ResetReadOnlyPresentation();
            replay.view = view;
            if (view.phase == "result") replay.silentResult = replaySnapshot;
            PresentReadOnlyTable(view, true, replaySnapshot);
            if (view.phase == "result" && replaySnapshot) resultDisplay.ObserveReadOnlySnapshot(view);
        }

        void ChangeReplaySeat(int seat)
        {
            if (replay?.phase != ReplayPhase.Table || seat == replay.seat || seat < 0 || seat >= replay.timeline.Seats) return;
            replay.seat = seat;
            SeekReplay(replay.frame);
        }

        void ReplayApplicationPause(bool paused)
        {
            replay.suspended = paused;
            replay.playing = false;
            // The shared pause handler resets TableEffects on both transitions.
            if (replay.phase == ReplayPhase.Table) SeekReplay(replay.frame);
        }

        void ExitReplay()
        {
            var session = replay;
            if (session == null || session.phase == ReplayPhase.Exiting) return;
            session.phase = ReplayPhase.Exiting;
            session.started = TableUiClock;
            session.progress = 1;
            session.playing = false;
            pendingReplayView = null;
            introduction.Reset();
            CloseReplayPopup();
            CloseTableProfileMenu();
            lobby.ClearTableOverlay();
            page = "home";
        }

        // Runs once the exit fade is black, as FinishSpectatorExit does.
        void FinishReplayExit(ReplaySession session)
        {
            ResetReadOnlyPresentation();
            gameAudio.Reset();
            resultDisplay.ReadOnlyClock = null;
            session.view = null;
            ReleaseReplayPins(session);
            replay = null;
            lobby.ReturnToPaipu();
            if (session.error != null) lobby.ShowMediumNotice("牌譜", session.error);
        }

        static void ReleaseReplayPins(ReplaySession session)
        {
            foreach (string pack in session.characters) CharacterPackService.Unpin(pack);
            foreach (string pack in session.wardrobePacks) WardrobePackService.Unpin(pack);
            session.characters.Clear();
            session.wardrobePacks.Clear();
        }

        void TickReplay()
        {
            var session = replay;
            if (session.suspended) return;
            if (session.phase == ReplayPhase.Exiting)
            {
                if (TableUiClock - session.started >= ReplayExitDuration) FinishReplayExit(session);
                return;
            }
            // Hold before ticking: a long frame (or a stepped review clock) must not end the intro while loading.
            if (session.phase == ReplayPhase.Loading) introduction.HoldAt(ReplayIntroHold, session.progress < 1);
            introduction.Tick(gameAudio);
            PresentPendingReplay();
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (session.popup != ReplayPopup.None) CloseReplayPopup();
                else if (!CloseTableProfileMenu() && !LobbyCloseSettings())
                {
                    if (lobby.OverlayActive) lobby.BackFromTableOverlay();
                    else ExitReplay();
                }
                return;
            }
            if (session.phase != ReplayPhase.Table) return;
            if (Input.GetMouseButtonDown(0)) tap.Play(Input.mousePosition);
            ApplyAudioSettings();
            UpdateTableProfile();
            var view = session.view;
            GetComponent<CharacterVoicePlayback>()?.Tick(introduction.Active, lobby.OverlayActive || page == "settings");
            TickReadOnlyResult(view, session.silentResult);
            bool settling = ReplayResultNeedsTime(view);
            if (!session.playing || TableUiClock < session.next || settling || page == "settings" || lobby.OverlayActive || introduction.Active) return;
            ReplayNext();
        }

        void ReplayNext()
        {
            var session = replay;
            if (session.frame + 1 >= session.timeline.FrameCount) return;
            SeekReplay(session.frame + 1, forward: true);
            session.next = TableUiClock + ReplayDelay(session.timeline.EventKind(session.frame));
        }

        static float ReplayDelay(string kind) => kind switch {
            "d" => .78f, "m" => .23f, "c" => .78f, "n" => .70f, "r" => .65f, _ => .03f
        };

        bool ReplayResultNeedsTime(RoomView view)
        {
            if (view.phase != "result" || replay.silentResult) return false;
            if (effects.ShowWinPresentation) return true;
            return !resultDisplay.ShowingFinal && (!resultDisplay.ShowingScores ||
                resultDisplay.ElapsedAge < ResultPresentation.ScoreEnd(view.n) + .8f);
        }

        // The recorded seat of the player who owns this paipu; -1 outside a replay.
        public int ReplayOwnSeat => replay?.summary?.ownSeat ?? -1;

        void ToggleReplayFavorite()
        {
            var summary = replay.summary;
            bool next = !replay.favorite;
            if (PaipuStore.Default.TrySetFavorite(summary.roomId, summary.matchSeq, next, out string error))
            {
                replay.favorite = next;
                summary.favorite = next;
            }
            else
            {
                replay.playing = false;
                lobby.ShowMediumNotice("收藏", error);
            }
        }

        [System.Diagnostics.Conditional("UNITY_EDITOR")]
        void ReviewCountReplayNetwork()
        {
#if UNITY_EDITOR
            ReviewReplayNetworkRequests++;
#endif
        }
        [System.Diagnostics.Conditional("UNITY_EDITOR")]
        void ReviewCountReplayRecord()
        {
#if UNITY_EDITOR
            ReviewReplayRecordWrites++;
#endif
        }

#if UNITY_EDITOR
        public int ReviewReplayNetworkRequests { get; private set; }
        public int ReviewReplayRecordWrites { get; private set; }
        public PaipuReplayer ReviewReplayTimeline => replay?.timeline;
        public int ReviewReplayFrame => replay?.frame ?? -1;
        public bool ReviewReplayReady => replay?.phase == ReplayPhase.Table;
        public bool ReviewReplayExiting => replay?.phase == ReplayPhase.Exiting;
        public bool ReviewReplayPlaying => replay?.playing == true;
        public bool ReviewReplayTools => replay?.tools == true;
        public bool ReviewReplayWaits => replay?.waits == true;
        public bool ReviewReplayFavorite => replay?.favorite == true;
        public bool ReviewBlockReplayWarmup;
        public bool ReviewReplayIntroActive => replay != null && introduction.Active;
        public float ReviewReplayIntroAge => introduction.Age;
        public int ReviewReplayIntroPlayers => introduction.VisiblePlayers;
        public bool ReviewReplayPrimed => replay?.progress >= 1;
        public string ReviewReplayPopup => replay?.popup.ToString();
        public void ReviewReplaySeek(int frame) => SeekReplay(frame);
        public void ReviewReplayPause(bool pause) => OnApplicationPause(pause);
#endif
    }
}
