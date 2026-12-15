using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Networking;

namespace YunJian.Riichi.Editor
{
    [InitializeOnLoad]
    public static class SpectateTableReview
    {
        const string Pending = "YunJianSpectateTableReview";
        internal static string Output => Environment.GetEnvironmentVariable("YUNJIAN_SPECTATE_TABLE_PREVIEW");
        internal static bool Wide => Environment.GetCommandLineArgs().Contains("-spectateTableWide");
        internal static bool ExitOnFinish => Environment.GetCommandLineArgs().Contains("-spectateTableExit");

        static SpectateTableReview()
        {
            EditorApplication.update += () => {
                if (!EditorApplication.isPlaying || EditorApplication.isCompiling || !SessionState.GetBool(Pending, false))
                    return;
                var client = UnityEngine.Object.FindAnyObjectByType<RiichiClient>();
                if (client == null) return;
                SessionState.SetBool(Pending, false);
                client.gameObject.AddComponent<SpectateTableReviewCapture>();
            };
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Isolate()
        {
            if (!SessionState.GetBool(Pending, false)) return;
            PlayerRecord.PreviewOnly = CharacterRoster.PreviewOnly = true;
            CharacterPackService.RootOverride = Path.Combine(Output, "unused-characters");
            WardrobePackService.RootOverride = Path.Combine(Output, "unused-wardrobes");
        }

        public static void Run()
        {
            if (string.IsNullOrEmpty(Output))
                throw new InvalidOperationException("Set YUNJIAN_SPECTATE_TABLE_PREVIEW.");
            EditorSceneManager.OpenScene("Assets/Scenes/Table.unity");
            SessionState.SetBool(Pending, true);
            EditorApplication.isPlaying = true;
        }
    }

    public sealed class SpectateTableReviewCapture : MonoBehaviour
    {
        const string Endpoint = "http://127.0.0.1:8765";
        [Serializable] sealed class Command { public string op; public int n; }
        [Serializable] sealed class ReviewReply
        {
            public bool ok, cardHeld;
            public string error;
            public RoomListing listing;
            public RoomView state;
            public int humanSeat, botSeat, actions, ready, leaves, cards, waitOn, waitOff;
            public long audioSeq;
        }
        [Serializable] sealed class Report
        {
            public int width, height, screenshots, animationFrames;
            public string error;
            public List<string> passed = new List<string>();
        }
        readonly Report report = new Report();
        RiichiClient client;
        LobbyController lobby;
        TableRenderer table;
        GameAudio audio;
        ReviewReply response;
        float clock = 100;

        void Check(bool value, string message)
        {
            if (!value) throw new InvalidOperationException(message);
            report.passed.Add(message);
        }

        static IEnumerator Frames(int count = 3)
        {
            for (int i = 0; i < count; i++) yield return null;
        }

        static IEnumerator Until(Func<bool> ready, string description, float timeout = 15)
        {
            float end = Time.realtimeSinceStartup + timeout;
            while (!ready()) {
                if (Time.realtimeSinceStartup >= end) throw new TimeoutException(description);
                yield return null;
            }
        }

        void At(float time) => lobby.DesignPreviewClock = clock = time;
        bool TableControl(string id) => client.ReviewTableTarget(id).width > 0;
        // Head actions must not cover the seat's name or title plate: a lone action is centred
        // under the avatar, a pair straddles it, both below the plate.
        bool ActionsClearPlate(int seat, bool lone)
        {
            if (!client.ReviewSeatPlate(seat, out var avatar, out var title)) return false;
            var camera = client.ReviewTableTarget(Camera(seat));
            if (camera.width <= 0 || camera.yMin < title.yMax - .5f) return false;
            if (lone) return Mathf.Abs(camera.center.x - avatar.center.x) < 1;
            var info = client.ReviewTableTarget(Info(seat));
            return info.width > 0 && info.yMin >= title.yMax - .5f && info.center.x < avatar.center.x && avatar.center.x < camera.center.x;
        }
        static string Head(int seat) => "table-head-" + seat;
        static string Info(int seat) => "table-info-" + seat;
        static string Camera(int seat) => "table-view-" + seat;

        IEnumerator PressTable(string id)
        {
            Check(TableControl(id), "Visible table control " + id);
            client.ReviewTablePress(id);
            yield return Frames();
        }

        IEnumerator PressLobby(string id)
        {
            Check(lobby.ValidationTarget(id).width > 0, "Visible lobby control " + id);
            lobby.ValidationPress(id);
            yield return Frames();
        }

        IEnumerator Request(string action, int seats = 0)
        {
            using (var web = new UnityWebRequest(Endpoint + "/review", "POST")) {
                web.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(JsonUtility.ToJson(new Command { op = action, n = seats })));
                web.downloadHandler = new DownloadHandlerBuffer();
                web.SetRequestHeader("Content-Type", "application/json");
                web.timeout = 5;
                yield return web.SendWebRequest();
                if (web.result != UnityWebRequest.Result.Success) throw new IOException(action + ": " + web.error);
                response = JsonUtility.FromJson<ReviewReply>(web.downloadHandler.text);
                if (response?.ok != true) throw new InvalidOperationException(action + ": " + response?.error);
            }
        }

        IEnumerator Capture(string name, bool animation = false)
        {
            yield return new WaitForEndOfFrame();
            var image = ScreenCapture.CaptureScreenshotAsTexture();
            string file = Path.Combine(SpectateTableReview.Output, name + (animation ? ".jpg" : ".png"));
            if (animation) Directory.CreateDirectory(Path.GetDirectoryName(file));
            File.WriteAllBytes(file, animation ? image.EncodeToJPG(90) : image.EncodeToPNG());
            Destroy(image);
            if (animation) report.animationFrames++;
            else report.screenshots++;
        }

        IEnumerator Sequence(string name, int last, Func<int, IEnumerator> beforeFrame = null)
        {
            float start = clock;
            for (int frame = 0; frame <= last; frame++) {
                At(start + frame / 60f);
                if (beforeFrame != null) yield return beforeFrame(frame);
                yield return Frames(2);
                yield return Capture("frames/" + name + "/" + frame.ToString("D3"), true);
            }
        }

        IEnumerator Enter(RoomListing listing)
        {
            listing.endpoint = Endpoint;
            lobby.ReviewLoadSpectateListings(new[] { listing });
            lobby.ValidationScreen(LobbyController.ScreenPage.Spectate);
            // The clock is frozen; step past the shared garden-to-room fade so the rows are drawn.
            At(clock + .6f);
            yield return Frames();
            yield return PressLobby("spectate-room-" + listing.roomId);
            yield return Until(() => client.IsSpectating, "Spectator join via /api");
        }

        IEnumerator Card(int seat, bool animated, string prefix)
        {
            if (animated) yield return Request("hold-card");
            float opening = clock;
            yield return PressTable(Info(seat));
            Check(lobby.ReviewTableCardOpen && !lobby.ReviewTableCardBody, "Icon immediately opens the animated shell");
            if (animated) yield return AwaitCardHold();
            else yield return Until(() => lobby.ReviewTableCardName != null, "Fast player card reply");
            At(opening + .05f);
            yield return Frames();
            Check(!lobby.ReviewTableCardBody, "Body waits for the opening animation");
            yield return Capture(prefix + "-card-opening");
            At(opening);
            if (animated) yield return Sequence("card-open", 26, CardOpenFrame);
            else {
                At(opening + .10f);
                yield return Frames();
                Check(lobby.ReviewTableCardBody && !lobby.ReviewTableCardPortrait, "Fast reply shows the body when the shell settles");
                At(opening + .14f);
            }
            yield return Frames();
            Check(lobby.ReviewTableCardPortrait && lobby.ValidationTarget("infoRemark").width == 0,
                "Card body and portrait visible without an edit control");
            yield return Capture(prefix + "-card-open");
            yield return PressLobby("infoTab1");
            yield return Capture(prefix + "-card-friend-stats");
            yield return PressLobby("closeModal");
            if (animated) yield return Sequence("card-close", 9);
            else At(clock + .17f);
            yield return Frames();
            Check(string.IsNullOrEmpty(lobby.Modal) && lobby.ReviewTableCardName == null, "Card closes on the live table");
            yield return Capture(prefix + "-card-closed");
        }

        IEnumerator AwaitCardHold()
        {
            float deadline = Time.realtimeSinceStartup + 2;
            do {
                yield return Request("counts");
                if (response.cardHeld) yield break;
                yield return null;
            } while (Time.realtimeSinceStartup < deadline);
            throw new TimeoutException("The player card request did not reach the loopback host");
        }

        IEnumerator CardOpenFrame(int frame)
        {
            if (frame == 8) {
                Check(lobby.ReviewTableCardOpen && lobby.ReviewTableCardName == null && !lobby.ReviewTableCardBody,
                    "Fully open shell waits for the held reply");
                yield return Capture("05-observer-card-waiting");
            } else if (frame == 10) {
                yield return Request("release-card");
                yield return Until(() => lobby.ReviewTableCardName != null, "Released player card reply");
                Check(lobby.ReviewTableCardBody && !lobby.ReviewTableCardPortrait, "Late reply reveals the body immediately");
            } else if (frame == 12) {
                Check(lobby.ReviewTableCardPortrait, "Portrait follows after two 60 Hz frames");
            }
        }

        IEnumerator CompareScoreAnimation(string capturePrefix)
        {
            var observed = client.TableView;
            int n = observed.n;
            yield return Request("player-state");
            var player = response.state;
            Check(player?.phase == "result" && player.version == observed.version &&
                player.audioRoom == observed.audioRoom && player.handSeq == observed.handSeq && player.n == n &&
                player.result.delta.SequenceEqual(observed.result.delta),
                n + " seats use the same committed settlement and deltas");
            var animation = client.ValidationResult;
            animation.Freeze = true;
            var points = new[] { 0f, 1.65f, ResultPresentation.ScoreCountEnd, 3.1f, ResultPresentation.ScoreEnd(n) };
            foreach (float age in points) {
                animation.FrozenAge = age;
                yield return Frames();
                var cards = animation.ReviewScoreCards;
                bool before = age < ResultPresentation.ScoreCountEnd;
                Check(cards.Count == n && cards.All(card => {
                    int seat = card.seat, physical = (seat - observed.you + 4) % 4;
                    return card.slot == physical &&
                        observed.players[seat].name == player.players[seat].name &&
                        observed.players[seat].score == player.players[seat].score &&
                        animation.DisplayScore(observed, seat) == animation.DisplayScore(player, seat) &&
                        ResultPresentation.Rank(observed, seat, before) == ResultPresentation.Rank(player, seat, before) &&
                        animation.RankVisible(observed, seat) == animation.RankVisible(player, seat);
                }), n + " seats have matching points, ranks and rotated slots at " + age + " s");
                if (age == points[0]) yield return Capture(capturePrefix);
                if (age == points[points.Length - 1]) yield return Capture(capturePrefix + "-final");
            }
            int winner = Array.FindIndex(player.result.delta, delta => delta > 0);
            Check(winner >= 0 && ResultPresentation.Rank(player, winner, true) > 1 &&
                ResultPresentation.Rank(observed, winner, false) == 1,
                n + " seats show the gain recipient move to first place after transfer");
            animation.Freeze = false;
        }

        IEnumerator Review()
        {
            client = GetComponent<RiichiClient>();
            table = GetComponent<TableRenderer>();
            audio = GetComponent<GameAudio>();
            client.SessionPreviewOnly = true;
            client.BeginLobbyValidation("spectate-review-local");
            lobby = client.Lobby;
            GetComponent<ResourceRoomCoordinator>().enabled = false;
            GetComponent<CharacterPackService>().StopAllCoroutines();
            GetComponent<WardrobePackService>().StopAllCoroutines();
            AudioListener.volume = 0;

            var game = EditorWindow.GetWindow(Type.GetType("UnityEditor.GameView,UnityEditor"));
            game.GetType().GetMethod("SetCustomResolution", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(game, new object[] {
                new Vector2(1600, SpectateTableReview.Wide ? 720 : 900), "Spectate Table Review"
            });
            game.Focus();
            yield return Frames(70);
            report.width = Screen.width;
            report.height = Screen.height;
            Check(Mathf.Abs(report.width / (float)report.height - (SpectateTableReview.Wide ? 20f / 9 : 16f / 9)) < .01f,
                "Expected Game View aspect");
            var local = new PlayerRecordData { playerId = "100000000" };
            PlayerRecord.Replace(local);
            string recordBefore = JsonUtility.ToJson(PlayerRecord.Data);
            At(clock);

            yield return Request("fixture", 4);
            var four = response.listing;
            int human = response.humanSeat, bot = response.botSeat;
            yield return Enter(four);
            yield return Sequence("enter-four", 16);
            int first = client.TableView.you;
            Check(first == 0 && client.TableView.n == 4 && client.TableView.spectator, "Four-player host perspective");
            Check(client.TableView.options.Length == 0 && client.State == null, "Spectator has no player state or actions");
            Check(TableControl("spectator-settings") && TableControl("spectator-exit"), "Spectator settings and exit visible");
            Check(!client.ValidationHandPointer(table.HandTileScreenPoint(0), true, true, false, Time.unscaledTime),
                "Spectator hand rejects pointer");
            client.ValidationEndHandPointer();
            yield return Capture("01-four-waits-off");
            yield return PressTable("spectator-settings");
            Check(client.LobbyOverlayVisible, "Gear opens the native settings panel");
            yield return new WaitForSecondsRealtime(.2f);
            yield return Capture("01-four-settings");
            client.LobbyCloseSettings();
            yield return Frames();
            yield return PressTable("spectator-waits");
            yield return Until(() => client.CurrentWaitPanel.width > 0, "Wait tiles rendered for watched hand");
            Check(client.ReviewSpectatorWaits && client.TableView.waitDetails.Length > 0, "ON shows watched hand waits");
            yield return Capture("02-four-waits-on");
            yield return PressTable("spectator-waits");
            yield return Until(() => !client.ReviewSpectatorWaits && client.TableView.waitDetails.Length == 0,
                "OFF clears server wait data");
            Check(client.CurrentWaitPanel.width == 0, "OFF hides waits");
            yield return Request("counts");
            Check(response.waitOn > 0 && response.waitOff > 0, "Polling sends both wait preferences");

            yield return PressTable(Head(first));
            Check(TableControl(Info(first)) && !TableControl(Camera(first)), "Current human seat offers info only");
            yield return Capture("03-current-human");
            yield return PressTable(Head(first));
            Check(client.ReviewProfileSeat < 0, "Tapping the same head dismisses");
            yield return PressTable(Head(human));
            Check(TableControl(Info(human)) && TableControl(Camera(human)), "Other human offers both actions");
            Check(ActionsClearPlate(human, false), "Human pair straddles the avatar below its name and title");
            yield return Capture("04-other-human");
            yield return Card(human, true, "05-observer");
            yield return PressTable(Head(human));
            yield return Request("hold-card");
            yield return PressTable(Info(human));
            yield return AwaitCardHold();
            yield return PressLobby("closeModal");
            At(clock + .12f);
            yield return Frames();
            yield return PressTable(Head(human));
            long seq = client.ReviewSpectatorSeq;
            var firstHand = client.TableView.hand.ToArray();
            yield return PressTable(Camera(human));
            yield return Until(() => client.TableView.you == human && client.TableView.hand.Length > 0, "Human perspective switch");
            Check(client.ReviewSpectatorSeq == seq && !firstHand.SequenceEqual(client.TableView.hand) &&
                client.ReviewProfileSeat < 0, "Same frame repainted with the new hand, menu reset");
            yield return Request("release-card");
            yield return Frames(12);
            Check(!lobby.OverlayActive, "A reply released after closing and switching perspective is ignored");
            yield return Capture("06-perspective-human");
            yield return PressTable(Head(bot));
            Check(!TableControl(Info(bot)) && TableControl(Camera(bot)), "AI offers camera only");
            Check(ActionsClearPlate(bot, true), "Lone AI camera sits centred directly under the avatar, below its title");
            yield return Capture("07-ai-menu");
            var tableLook = client.GetComponent<TableRenderer>();
            string tilesBefore = tableLook.ValidationTileWardrobeKey;
            var clothBefore = tableLook.ValidationCloth;
            yield return PressTable(Camera(bot));
            yield return Until(() => client.TableView.you == bot && client.TableView.hand.Length > 0, "AI perspective switch");
            Check(!TableControl(Head(bot)), "Current AI seat has no menu");
            Check(tableLook.ValidationTileWardrobeKey == tilesBefore && tableLook.ValidationCloth == clothBefore &&
                tilesBefore == tableLook.ViewerLook(client.TableView, "tileFace").id + "/" + tableLook.ViewerLook(client.TableView, "tileBack").id,
                "Watching an AI keeps the observer's own cloth, tile faces and backs");
            yield return Capture("08-perspective-ai");

            int sounds = audio.LandingSounds;
            yield return Request("discard");
            long audioSeq = response.audioSeq;
            yield return Until(() => client.TableView.audioSeq >= audioSeq && audio.LandingSounds > sounds, "Observed discard landing audio");
            Check(audio.LandingSounds > sounds, "Observed discard goes through table audio");
            yield return Request("draw");
            yield return Until(() => client.ValidationResult.ShowingDraw, "Read-only draw result");
            yield return Capture("09-readonly-draw");
            yield return Until(() => client.ValidationResult.ShowingScores, "Read-only draw advances to scores");
            yield return CompareScoreAnimation("10-readonly-scores");
            yield return Request("advance");
            yield return Until(() => client.TableView.phase == "play", "Next hand supplied by host");
            yield return PressTable("spectator-exit");
            yield return Sequence("exit-to-list", 23);
            Check(!client.IsSpectating && lobby.Page == LobbyController.ScreenPage.Spectate, "Manual exit returns to the list");
            yield return Capture("11-list-after-exit");
            yield return Request("counts");
            Check(response.leaves == 1 && response.actions == 0 && response.ready == 0 && response.cards == 2,
                "Observer sent one leave and two card requests, with no player actions");

            yield return Request("fixture", 3);
            bot = response.botSeat;
            yield return Enter(response.listing);
            At(clock + .26f);
            yield return Frames();
            Check(client.TableView.n == 3 && client.TableView.players.Length == 3, "Three-player table has three seats");
            yield return Capture("12-three");
            yield return PressTable(Head(bot));
            yield return PressTable(Camera(bot));
            yield return Until(() => client.TableView.you == bot && client.TableView.hand.Length > 0, "Three-player perspective switch");
            yield return Request("draw");
            yield return Until(() => client.ValidationResult.ShowingScores, "Three-player draw advances to scores");
            yield return CompareScoreAnimation("12-three-readonly-scores");
            yield return Request("advance");
            yield return Until(() => client.TableView.phase == "play", "Three-player next hand supplied by host");
            yield return Request("end");
            yield return Until(() => client.ValidationResult.ShowingFinal, "Terminal result shown");
            yield return Capture("13-terminal");
            yield return Until(() => client.ReviewSpectatorExiting, "Terminal result leaves automatically");
            At(clock + .16f);
            yield return Frames();
            At(clock + .48f);
            yield return Frames();
            Check(!client.IsSpectating && lobby.Page == LobbyController.ScreenPage.Spectate &&
                !string.IsNullOrEmpty(lobby.Modal), "Terminal exit returns with a notice");
            Check(recordBefore == JsonUtility.ToJson(PlayerRecord.Data), "Observer leaves the local player record untouched");
            yield return Capture("14-terminal-notice");
            yield return Request("counts");
            Check(response.leaves == 1 && response.ready == 0 && response.actions == 0, "Final result never acknowledges as a player");

            yield return Request("fixture", 3);
            yield return Enter(response.listing);
            At(clock + .26f);
            yield return Frames();
            yield return Request("close");
            yield return Until(() => client.ReviewSpectatorExiting, "Closed room invalidates the observer");
            At(clock + .16f);
            yield return Frames();
            At(clock + .48f);
            yield return Frames();
            Check(!client.IsSpectating && lobby.Page == LobbyController.ScreenPage.Spectate &&
                !string.IsNullOrEmpty(lobby.Modal), "Closed room returns to the list with a notice");
            yield return Capture("14-closed-room-notice");

            yield return Request("fixture", 4);
            human = response.humanSeat;
            client.BeginLobbyValidation("spectate-review-local");
            client.LobbyJoin(Endpoint, response.listing.pin, "");
            yield return Until(() => client.State?.phase == "play" && !client.ValidationIntro.Active, "Normal client joins live table");
            yield return Frames();
            bot = Array.FindIndex(client.State.players, player => player.bot);
            Check(bot >= 0 && !TableControl(Head(bot)) && !TableControl(Head(client.State.you)), "Normal AI and own heads have no menu");
            yield return Capture("15-normal-table");
            yield return PressTable(Head(human));
            Check(TableControl(Info(human)) && !TableControl(Camera(human)), "Normal peer offers info only");
            yield return Capture("16-normal-human-menu");
            Check(client.State.turn == client.State.you && client.State.options.Any(o => o.kind == "discard"),
                "Normal player can discard before testing dismissal");
            var point = table.HandTileScreenPoint(0);
            Check(!client.ValidationHandPointer(point, true, true, false, Time.unscaledTime),
                "Open menu blocks a press on an actionable tile");
            NativePanel.ReviewOutsidePoint = new Vector2(point.x, Screen.height - point.y);
            yield return Until(() => client.ReviewProfileSeat < 0, "Tile press dismisses the menu");
            client.ValidationHandPointer(point + Vector2.up * 120, false, false, true, Time.unscaledTime);
            client.ValidationEndHandPointer();
            yield return Request("counts");
            Check(response.actions == 0, "Menu dismissal sent no discard");
            yield return PressTable(Head(human));
            yield return Card(human, false, "17-normal");
            yield return Request("counts");
            Check(response.cards == 1, "Normal card fetched once from the same engine");
            yield return PressTable(Head(human));
            yield return Request("hold-card");
            yield return PressTable(Info(human));
            yield return AwaitCardHold();
            yield return Request("fail-card");
            yield return Until(() => lobby.Modal == "advanced-help", "Failed card request replaces the shell with a notice");
            At(clock + .2f);
            yield return Capture("17-normal-card-error");
        }

        IEnumerator Start()
        {
            Directory.CreateDirectory(SpectateTableReview.Output);
            var steps = new Stack<IEnumerator>();
            steps.Push(Review());
            while (steps.Count > 0) {
                object next;
                try {
                    var step = steps.Peek();
                    if (!step.MoveNext()) { steps.Pop(); continue; }
                    next = step.Current;
                    if (next is IEnumerator child) { steps.Push(child); continue; }
                } catch (Exception error) {
                    report.error = error.ToString();
                    Debug.LogException(error);
                    break;
                }
                yield return next;
            }
            File.WriteAllText(Path.Combine(SpectateTableReview.Output, "report.json"), JsonUtility.ToJson(report, true));
            if (SpectateTableReview.ExitOnFinish) EditorApplication.Exit(report.error == null ? 0 : 2);
            else EditorApplication.isPlaying = false;
        }
    }
}
