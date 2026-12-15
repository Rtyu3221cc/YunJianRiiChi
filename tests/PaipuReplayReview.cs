using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace YunJian.Riichi.Editor
{
    [InitializeOnLoad]
    public static class PaipuReplayReview
    {
        const string Pending = "PaipuReplayReview.Pending";
        const string OutputVariable = "YUNJIAN_PAIPU_REPLAY_PREVIEW";
        internal static string Output => Path.GetFullPath(Environment.GetEnvironmentVariable(OutputVariable)
            ?? throw new InvalidOperationException("Set " + OutputVariable + " before running the review."));
        internal static bool Wide => Environment.GetCommandLineArgs().Contains("-paipuReplayWide");
        internal static bool Exit => Environment.GetCommandLineArgs().Contains("-paipuReplayExit");

        static PaipuReplayReview()
        {
            EditorApplication.update += () =>
            {
                if (!EditorApplication.isPlaying || EditorApplication.isCompiling || !SessionState.GetBool(Pending, false)) return;
                var client = UnityEngine.Object.FindAnyObjectByType<RiichiClient>();
                if (client == null) return;
                SessionState.SetBool(Pending, false);
                client.gameObject.AddComponent<PaipuReplayReviewCapture>();
            };
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Isolate()
        {
            if (!SessionState.GetBool(Pending, false)) return;
            PlayerRecord.PreviewOnly = CharacterRoster.PreviewOnly = true;
            CharacterPackService.RespectPreviewAvailability = true;
            CharacterPackService.RootOverride = Path.Combine(Output, "unused-characters");
            WardrobePackService.RootOverride = Path.Combine(Output, "unused-wardrobes");
        }

        public static void Run()
        {
            Directory.CreateDirectory(Output);
            EditorSceneManager.OpenScene("Assets/Scenes/Table.unity");
            SessionState.SetBool(Pending, true);
            EditorApplication.isPlaying = true;
        }
    }

    public sealed class PaipuReplayReviewCapture : MonoBehaviour
    {
        [Serializable] sealed class Report
        {
            public int width, height, screenshots, animationFrames, networkRequests, recordWrites, unrequestedPaipuWrites;
            public string error;
            public List<string> passed = new List<string>();
        }

        readonly Report report = new Report();
        readonly Dictionary<string, PaipuSummary> samples = new Dictionary<string, PaipuSummary>();
        RiichiClient client;
        LobbyController lobby;
        TableRenderer table;
        TableEffects effects;
        PaipuStore store;
        string storeDir;
        float clock = 100;
        int networkBefore, writesBefore;

        void Check(bool expression, string name)
        {
            if (!expression) throw new InvalidOperationException(name);
            report.passed.Add(name);
        }

        void At(float next)
        {
            lobby.DesignPreviewClock = clock = next;
            effects.ValidationTime = next;
            table.ReviewRevealTime = next;
        }

        static IEnumerator Frames(int count = 3)
        { for (int i = 0; i < count; i++) yield return null; }

        static IEnumerator Until(Func<bool> test, string reason)
        {
            float deadline = Time.realtimeSinceStartup + 30;
            while (!test() && Time.realtimeSinceStartup < deadline) yield return null;
            if (!test()) throw new TimeoutException(reason);
        }

        IEnumerator Capture(string name, bool sequence = false)
        {
            yield return new WaitForEndOfFrame();
            string path = Path.Combine(PaipuReplayReview.Output, name + (sequence ? ".jpg" : ".png"));
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var screenshot = ScreenCapture.CaptureScreenshotAsTexture();
            try { File.WriteAllBytes(path, sequence ? screenshot.EncodeToJPG(88) : screenshot.EncodeToPNG()); }
            finally { Destroy(screenshot); }
            if (sequence) report.animationFrames++; else report.screenshots++;
        }

        IEnumerator Press(string id)
        {
            yield return Until(() => client.ReviewTableTarget(id).width > 0, id + " is visible");
            client.ReviewTablePress(id);
            yield return Frames(4);
        }

        IEnumerator FinishPopupFade()
        {
            At(clock + .13f);
            yield return Frames();
        }

        IEnumerator SampleToolbar(Action<Color32[]> sample)
        {
            yield return new WaitForEndOfFrame();
            var texture = ScreenCapture.CaptureScreenshotAsTexture();
            try
            {
                Vector2 center = client.ReviewReplayBarSample;
                sample(texture.GetPixels((int)center.x - 15, texture.height - (int)center.y - 15, 30, 30)
                    .Select(pixel => (Color32)pixel).Where(pixel => pixel.r > 200 && pixel.g > 120 && pixel.b < 130).ToArray());
            }
            finally { Destroy(texture); }
        }

        IEnumerator Seek(int frame)
        {
            client.ReviewReplaySeek(frame);
            yield return Frames(4);
            Check(client.ReviewReplayFrame == frame && !client.ReviewReplayPlaying && !effects.HasPendingActions,
                "Silent seek to " + frame);
        }

        void Seed()
        {
            var root = new DirectoryInfo(Application.dataPath);
            while (root != null && !Directory.Exists(Path.Combine(root.FullName, "tests", "fixtures", "paipu"))) root = root.Parent;
            string fixtureDir = Environment.GetEnvironmentVariable("YUNJIAN_PAIPU_REPLAY_FIXTURES")
                ?? (root == null ? null : Path.Combine(root.FullName, "tests", "fixtures", "paipu"));
            if (!Directory.Exists(fixtureDir)) throw new DirectoryNotFoundException("Set YUNJIAN_PAIPU_REPLAY_FIXTURES.");
            storeDir = Path.Combine(PaipuReplayReview.Output, "store-" + Guid.NewGuid().ToString("N"));
            store = new PaipuStore(storeDir, _ => long.MaxValue);
            PaipuStore.UseForValidation(store);
            var keys = new Dictionary<string, string>();
            foreach (string file in Directory.GetFiles(fixtureDir, "*.json.gz", SearchOption.AllDirectories).OrderBy(f => f))
            {
                string name = Path.GetFileName(file).Replace(".json.gz", "");
                using var zip = new GZipStream(File.OpenRead(file), CompressionMode.Decompress);
                using var reader = new StreamReader(zip);
                string json = reader.ReadToEnd();
                // Give the owner's seat built-in, non-default table items so a perspective switch
                // to an AI (default items) would visibly change them if the table followed the seat.
                if (name == "yonma-east-02")
                {
                    const string open = "\"wardrobe\":{";
                    int at = json.IndexOf(open, json.IndexOf("\"seats\"", StringComparison.Ordinal), StringComparison.Ordinal) + open.Length;
                    json = json.Insert(at, "\"cloth\":\"cloth-chigua\",\"tileBack\":\"mjp_2308event\",\"tileFace\":\"mjpface_2308event\",");
                }
                var timeline = new PaipuReplayer(json);
                int seat = name == "yonma-pao" ? 1 : 0;
                int? pt = name == "yonma-pao" ? -16 : name == "yonma-south" ? 0 : null;
                if (!store.TrySave(timeline.RoomId, timeline.MatchSeq, json, seat, pt, out string error))
                    throw new IOException(file + " " + error);
                keys[PaipuStore.MatchKey(timeline.RoomId, timeline.MatchSeq)] = name;
            }
            foreach (var summary in store.List()) samples.Add(keys[summary.key], summary);
            Check(samples.Count == 7 && samples["yonma-pao"].hasPt && samples["yonma-pao"].ownSeat == 1, "Seven isolated stored fixtures, including a salted comparison and nonzero seat with PT");
        }

        string[] StoreSnapshot()
        {
            using var sha = SHA256.Create();
            return Directory.GetFiles(storeDir).OrderBy(path => path).Select(path => Path.GetFileName(path) + "|" +
                File.GetLastWriteTimeUtc(path).Ticks + "|" + Convert.ToBase64String(sha.ComputeHash(File.ReadAllBytes(path)))).ToArray();
        }

        void CheckStore(string[] before)
        {
            var after = StoreSnapshot();
            report.unrequestedPaipuWrites += before.Except(after).Count() + after.Except(before).Count();
            Check(before.SequenceEqual(after), "Playback left paipu files and index untouched");
        }

        IEnumerator Enter(string name, bool captureLoading = false, bool throughList = false)
        {
            var sample = samples[name];
            // The first entry stretches the warmup to prove the intro holds on 勝負.
            client.ReviewBlockReplayWarmup = captureLoading;
            if (throughList)
            {
                lobby.ValidationPress("paipu-view-" + sample.key);
                yield return Until(() => client.IsReplaying, "List's 查看 opened replay");
            }
            else client.EnterPaipuReplay(sample);
            Check(client.IsReplaying && !client.IsSpectating && client.State == null, "Independent replay entry " + name);
            if (captureLoading) yield return Capture("01-entry-start");
            yield return Until(() => client.ReviewReplayIntroActive, "Table-entry intro starts once portraits are warm");
            Check(client.ReviewReplayIntroPlayers == client.ReviewReplayTimeline.Seats && !client.ReviewReplayReady,
                "Intro shows every seat of " + name + " before the table");
            float intro = clock;
            if (captureLoading)
            {
                At(intro + 1.6f);
                yield return Frames();
                Check(client.ReviewReplayIntroActive && !client.ReviewReplayReady, "勝負 intro covers replay loading");
                yield return Capture("02-entry-intro");
                At(intro + 6f);
                yield return Frames(6);
                Check(client.ReviewReplayIntroActive && Mathf.Abs(client.ReviewReplayIntroAge - 2.95f) < .001f && !client.ReviewReplayReady,
                    "Intro holds on 勝負 while packs are still loading");
                client.ReviewBlockReplayWarmup = false;
            }
            yield return Until(() => client.ReviewReplayPrimed, "Read, projection and local resource warmup");
            for (int i = 0; i < 200 && !client.ReviewReplayReady; i++)
            {
                At(clock + .05f);
                yield return Frames(1);
            }
            Check(client.ReviewReplayReady && client.ReviewReplayIntroAge >= 3f, "Table takes over as the intro cards slide out");
            if (captureLoading) yield return Capture("03-entry-reveal");
            At(clock + .6f);
            yield return Frames();
            Check(!client.ReviewReplayIntroActive, "Intro finished before playback");
            Check(client.TableView.you == sample.ownSeat && client.TableView.options.Length == 0, "Playback starts in recorded own seat " + name);
        }

        IEnumerator Leave(bool capture = false)
        {
            yield return Press("replay-exit");
            Check(client.ReviewReplayExiting, "Exit fades out like a spectated table");
            At(clock + .15f);
            yield return Frames();
            if (capture) yield return Capture("26-exit-fade");
            At(clock + .2f);
            yield return Until(() => !client.IsReplaying, "Return to list after exit fade");
            At(clock + .65f);
            yield return Frames();
            Check(lobby.Page == LobbyController.ScreenPage.Paipu && lobby.ValidationTarget("paipu-tab-0").width > 0, "Returned to live paipu list");
            if (capture) yield return Capture("27-returned-list");
        }

        static int FindFrame(PaipuReplayer timeline, Func<int, bool> predicate) =>
            Enumerable.Range(0, timeline.FrameCount).First(predicate);

        IEnumerator Review()
        {
            client = GetComponent<RiichiClient>();
            lobby = client.Lobby;
            table = GetComponent<TableRenderer>();
            effects = GetComponent<TableEffects>();
            AudioListener.volume = 0;
            client.SessionPreviewOnly = true;
            client.BeginLobbyValidation("paipu-review");
            effects.ValidationFreeze = effects.ValidationSequentialClock = true;
            Seed();
            var game = EditorWindow.GetWindow(Type.GetType("UnityEditor.GameView,UnityEditor"));
            game.GetType().GetMethod("SetCustomResolution", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(game,
                new object[] { new Vector2(1600, PaipuReplayReview.Wide ? 720 : 900), "Paipu Replay Review" });
            game.Focus();
            yield return Frames(70);
            report.width = Screen.width;
            report.height = Screen.height;
            Check(Mathf.Abs(Screen.width / (float)Screen.height - (PaipuReplayReview.Wide ? 20f/9 : 16f/9)) < .01f, "Requested Game View aspect");
            PlayerRecord.Replace(new PlayerRecordData { playerId = "100000000" });
            string profile = JsonUtility.ToJson(PlayerRecord.Data);
            string session = PlayerPrefs.GetString("riichi.currentSession");
            string recent = PlayerPrefs.GetString("riichi.recentOpponents.v1");
            networkBefore = client.ReviewReplayNetworkRequests;
            writesBefore = client.ReviewReplayRecordWrites;
            At(clock);
            lobby.ReturnToPaipu();
            At(clock + .7f);
            yield return Frames();
            string[] before = StoreSnapshot();

            string main = "yonma-east-02";
            bool viewVisible = lobby.ValidationTarget("paipu-view-" + samples[main].key).width > 0;
            yield return Enter(main, true, viewVisible);
            Check(client.ReviewReplayFonts(), "Font.HasCharacter covers all replay copy");
            yield return Capture("04-first-frame");
            var timeline = client.ReviewReplayTimeline;
            int seat = client.TableView.you;
            int initial = client.ReviewReplayFrame;
            yield return Press("replay-play");
            float origin = clock;
            bool discard = false, call = false;
            client.ReviewReplayChromeDisabledFrames = 0;
            for (int i = 0; i < 600; i++)
            {
                At(origin + i/60f);
                yield return Frames(2);
                if (!discard && effects.ValidationKind == "discard")
                {
                    discard = true;
                    yield return Capture("05-autoplay-discard");
                }
                if (!call && (effects.ValidationKind == "chi" || effects.ValidationKind == "pon"))
                {
                    call = true;
                    yield return Capture("06-autoplay-meld");
                }
                if (i == 216) yield return Capture("04b-early-play-f021");
                yield return Capture("frames/autoplay/" + i.ToString("D4"), true);
            }
            Check(discard && call && client.ReviewReplayFrame > initial, "10 seconds of autoplay include discard and meld motion");
            Check(client.ReviewReplayChromeDisabledFrames == 0, "Toolbar and HUD never grey out between autoplay steps (" + client.ReviewReplayChromeDisabledFrames + " disabled repaints)");

            yield return Press("replay-turn");
            Check(client.ReviewReplayPopup == "Turn" && !client.ReviewReplayPlaying, "Turn list pauses autoplay");
            yield return FinishPopupFade();
            Check(client.ReviewTableTarget("replay-turn-6").height > 0 && client.ReviewTableTarget("replay-turn-7").height == 0 &&
                client.ReviewTableTarget("replay-turn-up").width == 0 && client.ReviewTableTarget("replay-turn-down").width > 0,
                "Seven initial turn rows and only the lower arrow are visible");
            yield return Capture("07-turn-list");
            yield return Press("replay-turn-2");
            Check(timeline.TurnNumber(client.ReviewReplayFrame, seat) == 2 && client.ReviewReplayPopup == "None", "Turn row jumps to perspective anchor");
            Check(client.ReviewReplayPopupFading, "Turn jump keeps an outgoing fade");
            int seven = timeline.TurnFrame(0, seat, 7);
            yield return Seek(seven);
            yield return Capture("08-seven-turns");

            Color32[] plainIcon = null, modalIcon = null;
            yield return SampleToolbar(pixels => plainIcon = pixels);
            yield return Press("replay-wall");
            Check(client.ReviewReplayPopup == "Wall" && !client.ReviewReplayPlaying, "Wall opens and pauses playback");
            yield return FinishPopupFade();
            yield return SampleToolbar(pixels => modalIcon = pixels);
            Check(plainIcon.Length >= 8 && plainIcon.SequenceEqual(modalIcon), "Opaque toolbar arrow pixels retain brightness while wall blocks navigation");
            var wall = timeline.WallAt(seven, seat);
            Check(wall[0].Count(t => t.tint == PaipuReplayer.WallTint.OwnDeal) is 13 or 14 &&
                wall[0].Any(t => t.tint == PaipuReplayer.WallTint.OtherDeal), "Initial wall identifies both deal colors");
            yield return Capture("09-wall-tiles-dealt");
            client.ReviewReplayScrollTo(590);
            yield return Frames();
            Check(wall[1].Any(t => t.tint == PaipuReplayer.WallTint.Live) && wall[1].Any(t => t.tint == PaipuReplayer.WallTint.Spent), "Live wall indexes distinguish spent and unspent duplicates");
            yield return Capture("10-wall-live");
            NativePanel.ReviewOutsidePoint = client.ReviewTableTarget("replay-turn").center;
            yield return Press("replay-turn");
            Check(client.ReviewReplayPopup == "Turn", "A single turn press replaces the wall panel");
            NativePanel.ReviewOutsidePoint = null;
            yield return FinishPopupFade();
            client.ReviewReplayScrollTo(5000);
            yield return Frames();
            Check(client.ReviewTableTarget("replay-turn-down").width == 0 && client.ReviewTableTarget("replay-turn-up").width > 0,
                "At the end of the turn list only the upper arrow is visible");
            yield return Capture("07b-turn-list-bottom");
            yield return Press("replay-wall");
            yield return FinishPopupFade();
            NativePanel.ReviewOutsidePoint = new Vector2(1, 1);
            yield return Until(() => client.ReviewReplayPopup == "None", "Outside pointer closes wall");

            yield return Press("replay-hand");
            yield return FinishPopupFade();
            var first = timeline.Summary(0);
            Check(first.rows.Any(row => row.kind == "ron" && row.limit == "满贯" && row.delta > 0) &&
                first.rows.Any(row => row.kind == "deal-in" && row.delta < 0) &&
                first.rows.All(row => row.delta == timeline.ViewAt(timeline.LastFrame(0), seat).result.delta[row.seat]),
                "Hand card supplies win, limit, discharge and correct settlement deltas from the record");
            yield return Capture("11-hand-list");
            yield return Press("replay-hand-expand");
            Check(client.ReviewReplayHandsExpanded && first.dora.Count > 0 &&
                first.rows.Any(row => row.IsWin && row.tiles.Count > 0 && row.tile != null),
                "Win expansion supplies concealed tiles, winning tile and dora");
            yield return Capture("11b-hand-expanded");
            yield return Press("replay-hand-expand");
            Check(!client.ReviewReplayHandsExpanded, "Expansion can fold without seeking");
            yield return Press("replay-hand-down");
            Check(client.ReviewReplayScrollOffset > 0 && client.ReviewTableTarget("replay-hand-up").width > 0, "Hand list down arrow scrolls and reveals the upper arrow");
            yield return Press("replay-hand");
            yield return Press("replay-hand");
            yield return FinishPopupFade();
            Check(client.ReviewReplayScrollOffset == 0, "Reopening the hand list returns to the top");
            int beforeMotion = effects.PlayedEvents;
            yield return Press("replay-hand-1");
            Check(client.ReviewReplayFrame == timeline.OpeningFrame(1) && effects.PlayedEvents == beforeMotion, "Hand jump settles without replaying events");
            yield return Press("replay-step-next");
            Check(effects.ValidationKind == "discard" && effects.PlayedEvents == beforeMotion + 1, "First discard immediately after hand jump starts motion");
            At(clock + .22f);
            yield return Frames();
            yield return Capture("12-after-hand-jump-motion");
            yield return Press("replay-step-back");
            Check(!effects.HasPendingActions && client.ReviewReplayFrame == timeline.OpeningFrame(1), "Back clears motion and returns one action");
            yield return Capture("13-one-step-back");

            // TableEffects' eight second live stale timer uses actual Unity time.
            yield return new WaitForSecondsRealtime(8.15f);
            yield return Press("replay-step-next");
            Check(effects.ValidationKind == "discard", "First event plays after a real eight-second pause");
            int switchedFrame = client.ReviewReplayFrame;
            int other = (seat + 1) % client.TableView.n;
            // User feedback 2026-12-15: the lone camera sat beside or over the name plate.
            for (int s = 0; s < client.TableView.n; s++)
            {
                if (s == client.TableView.you) continue;
                yield return Press("table-head-" + s);
                var camera = client.ReviewTableTarget("table-view-" + s);
                Check(client.ReviewSeatPlate(s, out var avatar, out var plate) && camera.width > 0 &&
                    Mathf.Abs(camera.center.x - avatar.center.x) < 1 && camera.yMin >= plate.yMax - .5f,
                    "Seat " + s + " camera sits centred directly under the avatar, below its name and title");
                yield return Capture("14a-camera-seat-" + s);
                yield return Press("table-head-" + s);
            }
            int own = client.ReplayOwnSeat;
            string OwnTiles() => WardrobeRuntime.Item(client.TableView, own, "tileFace").id + "/" + WardrobeRuntime.Item(client.TableView, own, "tileBack").id;
            var ownCloth = WardrobeCatalog.Texture(WardrobeRuntime.Item(client.TableView, own, "cloth")?.texture);
            yield return Press("table-head-" + other);
            Check(client.ReviewTableTarget("table-info-" + other).width == 0, "Replay portraits omit player info");
            yield return Press("table-view-" + other);
            Check(client.TableView.you == other && client.ReviewReplayFrame == switchedFrame && !effects.HasPendingActions, "Perspective switch keeps the exact frame and clears motion");
            Check(OwnTiles() == "mjpface_2308event/mjp_2308event" && ownCloth != null &&
                WardrobeRuntime.Item(client.TableView, other, "tileBack").id != "mjp_2308event",
                "Fixture owner and AI seat resolve to different table items");
            Check(own == seat && table.ValidationTileWardrobeKey == OwnTiles() && table.ValidationCloth == ownCloth,
                "Another seat's perspective keeps the owner's recorded cloth, tile faces and backs");
            yield return Capture("14-other-perspective");
            client.ReviewReplayPause(true);
            client.ReviewReplayPause(false);
            yield return Frames();
            Check(client.ReviewReplayFrame == switchedFrame && !effects.HasPendingActions, "Pause/resume preserves offline cursor");

            int waits = FindFrame(timeline, i => timeline.ViewAt(i, other).waitDetails.Length > 0);
            yield return Seek(waits);
            yield return Press("replay-waits");
            Check(client.ReviewReplayWaits && client.CurrentWaitPanel.width > 0, "Wait toggle displays selected perspective's frozen waits");
            yield return Capture("15-wait-prompt");
            yield return Press("replay-waits");
            Check(client.CurrentWaitPanel.width == 0, "Turning waits off clears the prompt");
            Check(client.ReviewTableTarget("replay-wrench").width == 0, "Replay has no spectator wrench tab");
            yield return Press("replay-tools");
            Check(!client.ReviewReplayTools && client.ReviewTableTarget("replay-play").width == 0, "Bottom switch hides toolbar");
            yield return Capture("16-toolbar-hidden");
            yield return Press("replay-tools");
            Check(client.ReviewReplayTools, "Bottom switch restores toolbar");

            int riichi = FindFrame(timeline, i => timeline.EventKind(i) == "r");
            yield return Seek(riichi - 1);
            int beforeRiichi = effects.PlayedEvents;
            yield return Press("replay-step-next");
            Check(client.ReviewReplayFrame == riichi, "Step reaches riichi commit frame (" + client.ReviewReplayFrame + "/" + riichi + ")"); Check(client.TableView.audioEvents.Last().kind == "riichi-stick", "Riichi commit frame ends with stick sound (" + client.TableView.audioEvents.Last().kind + ")");             Check(effects.HasPendingActions || effects.PlayedEvents > beforeRiichi, "Riichi commit dispatches stick presentation");
            At(clock + .25f);
            yield return Frames();
            yield return Capture("17-riichi-stick");

            int ura = FindFrame(timeline, i => timeline.ViewAt(i, other).result?.details.Any(d => d.ura.Length > 0) == true);
            yield return Seek(ura);
            yield return Press("replay-wall");
            yield return FinishPopupFade();
            client.ReviewReplayScrollTo(1600);
            yield return Frames();
            var dead = timeline.WallAt(ura, other)[2];
            Check(dead.Any(t => t.tint == PaipuReplayer.WallTint.Dora) && dead.Any(t => t.tint == PaipuReplayer.WallTint.Ura), "Dead wall distinguishes blue dora and brown ura");
            yield return Capture("18-wall-dead");
            client.ReviewReplayScrollTo(5000);
            yield return Frames();
            int wallHand = timeline.HandIndex(ura);
            Check(timeline.WallSalt(wallHand) == null && timeline.WallCode(wallHand).Length == 272 &&
                client.ReviewTableTarget("replay-wall-help").width > 0, "Legacy wall shows the complete code and a missing salt at the scroll tail");
            yield return Capture("18b-wall-code-salt-missing");
            yield return Press("replay-wall");

            int draw = FindFrame(timeline, i => timeline.ViewAt(i, other).result?.draw == true);
            yield return Seek(draw - 1);
            yield return Press("replay-step-next");
            At(clock + .7f);
            yield return Frames();
            Check(client.TableView.result.draw && client.ValidationResult.ShowingDraw, "Recorded draw enters shared draw presentation");
            yield return Capture("19-exhaustive-draw");
            yield return Seek(timeline.FrameCount - 1);
            At(clock + 12);
            yield return Frames();
            Check(client.ReviewReplayReady && client.ValidationResult.ShowingFinal && client.ReviewReplayFrame == timeline.FrameCount - 1, "Terminal frame stays open");
            yield return Capture("20-terminal-stops");

            CheckStore(before);
            yield return Press("replay-favorite");
            Check(client.ReviewReplayFavorite && samples[main].favorite, "Favorite updates replay and saved summary");
            yield return Capture("21-favorite-on");
            yield return Press("replay-favorite");
            Check(!client.ReviewReplayFavorite && !samples[main].favorite, "Favorite toggles off");
            yield return Press("replay-favorite");
            yield return Leave();
            Check(store.List().Single(s => s.key == samples[main].key).favorite, "Favorite persisted and list can read it");

            before = StoreSnapshot();
            yield return Enter("yonma-pao");
            timeline = client.ReviewReplayTimeline;
            int win = timeline.FrameCount - 1;
            yield return Seek(win - 1);
            int bursts = effects.SpawnedWinEffects;
            yield return Press("replay-step-next");
            float winBegan = clock;
            for (int i = 0; i <= 6*60 && effects.SpawnedWinEffects == bursts; i++)
            {
                At(winBegan + i/60f);
                yield return Frames(2);
            }
            Check(effects.SpawnedWinEffects > bursts && effects.ShowWinPresentation, "Forward win emits a winning tile effect");
            At(clock + .30f);
            yield return Frames();
            yield return Capture("22-winning-effect");
            float deadline = winBegan + 24;
            while (effects.ShowWinPresentation && clock < deadline)
            {
                At(clock + .10f);
                yield return Frames(2);
            }
            Check(!effects.ShowWinPresentation && client.TableView.result.details[0].score.delta.SequenceEqual(new[] {48000,0,0,-48000}),
                "Pao leads to the recorded settlement without rescoring");
            yield return Frames(2);
            yield return Capture("23-pao-settlement");
            CheckStore(before);
            yield return Leave();

            before = StoreSnapshot();
            yield return Enter("yonma-pao-salt");
            timeline = client.ReviewReplayTimeline;
            Check(timeline.WallSalt(0)?.Length == 32, "Salted fixture retains all 32 recorded characters");
            yield return Press("replay-wall");
            yield return FinishPopupFade();
            client.ReviewReplayScrollTo(5000);
            yield return Frames();
            yield return Capture("23b-wall-code-salt-present");
            yield return Press("replay-wall-help");
            Check(lobby.OverlayActive, "Wall question mark opens the existing medium notice");
            yield return Capture("23c-wall-code-help");
            lobby.CloseModal();
            At(clock + .3f);
            yield return Frames();
            yield return Press("replay-wall");
            CheckStore(before);
            yield return Leave();

            before = StoreSnapshot();
            yield return Enter("unknown-cosmetics");
            Check(client.TableView.players[0].character == "yiji" &&
                client.TableView.players[0].skin == CharacterRoster.Find("yiji").defaultSkin &&
                WardrobeRuntime.Item(client.TableView, 0, "tileFace").id == WardrobePackService.Fallback("tileFace").id,
                "Unknown frozen character, skin and table face resolve to local defaults");
            yield return Capture("24-missing-resources-fallback");
            CheckStore(before);
            yield return Leave();

            before = StoreSnapshot();
            yield return Enter("sanma-east");
            Check(client.TableView.n == 3 && client.TableView.players.Length == 3, "Sanma renders exactly three seats");
            yield return Capture("25-sanma");
            CheckStore(before);
            yield return Leave(true);
            Check(profile == JsonUtility.ToJson(PlayerRecord.Data) && session == PlayerPrefs.GetString("riichi.currentSession") &&
                recent == PlayerPrefs.GetString("riichi.recentOpponents.v1"), "Player record, rank, session and recent opponents remain unchanged");
            UpdateCounters();
            Check(report.networkRequests == 0 && report.recordWrites == 0 && report.unrequestedPaipuWrites == 0,
                "Zero room requests and zero automatic record writes");
        }

        void UpdateCounters()
        {
            if (client == null) return;
            report.networkRequests = client.ReviewReplayNetworkRequests - networkBefore;
            report.recordWrites = client.ReviewReplayRecordWrites - writesBefore;
        }

        IEnumerator Start()
        {
            var steps = new Stack<IEnumerator>();
            steps.Push(Review());
            while (steps.Count > 0)
            {
                object next;
                try
                {
                    var step = steps.Peek();
                    if (!step.MoveNext()) { steps.Pop(); continue; }
                    next = step.Current;
                    if (next is IEnumerator child) { steps.Push(child); continue; }
                }
                catch (Exception error)
                {
                    report.error = error.ToString();
                    Debug.LogException(error);
                    break;
                }
                yield return next;
            }
            UpdateCounters();
            File.WriteAllText(Path.Combine(PaipuReplayReview.Output, "report.json"), JsonUtility.ToJson(report, true));
            if (PaipuReplayReview.Exit) EditorApplication.Exit(report.error == null ? 0 : 2);
            else EditorApplication.isPlaying = false;
        }
    }
}
