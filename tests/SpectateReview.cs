using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace YunJian.Riichi.Editor
{
    [InitializeOnLoad]
    public static class SpectateReview
    {
        internal const string Key = "YunJianSpectateReview";
        internal static string Output => Environment.GetEnvironmentVariable("YUNJIAN_SPECTATE_PREVIEW");
        internal static bool ExitOnFinish => Environment.GetCommandLineArgs().Contains("-spectateReviewExit");

        static SpectateReview()
        {
            EditorApplication.update += () => {
                if (!EditorApplication.isPlaying || EditorApplication.isCompiling || !SessionState.GetBool(Key, false))
                    return;
                var client = UnityEngine.Object.FindAnyObjectByType<RiichiClient>();
                if (client == null) return;
                SessionState.SetBool(Key, false);
                client.gameObject.AddComponent<SpectateReviewCapture>();
            };
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Isolate()
        {
            if (!SessionState.GetBool(Key, false)) return;
            PlayerRecord.PreviewOnly = true;
            CharacterRoster.PreviewOnly = true;
            CharacterPackService.RootOverride = Path.Combine(Output, "unused-characters");
            WardrobePackService.RootOverride = Path.Combine(Output, "unused-wardrobes");
        }

        public static void Run()
        {
            if (string.IsNullOrEmpty(Output)) throw new InvalidOperationException("Set YUNJIAN_SPECTATE_PREVIEW.");
            EditorSceneManager.OpenScene("Assets/Scenes/Table.unity");
            SessionState.SetBool(Key, true);
            EditorApplication.isPlaying = true;
        }
    }

    public sealed class SpectateReviewCapture : MonoBehaviour
    {
        const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        const string PlayingFour = "0000000000000011", PreparingFour = "0000000000000012", PlayingThree = "0000000000000013";
        [Serializable]
        sealed class Report
        {
            public int width, height, screenshots;
            public string error;
            public List<string> passed = new List<string>();
        }
        readonly Report report = new Report();
        LobbyController lobby;
        RiichiClient client;
        float clock;

        static RoomListing Row(string id, int count, int occupied, bool preparing, string category, int delay)
        {
            var names = new[] { "穿長筒靴的喵星人", "星海旅人", "打盹的貓", "旅人" };
            var ranks = new[] { 9, 16, 6, 4 };
            const long time = 1796285040000L;
            return new RoomListing {
                roomId = id, pin = "123456", category = category, phase = preparing ? "lobby" : "playing",
                n = count, rounds = 2, matchSeq = preparing ? 0 : 1, spectate = delay,
                createdAt = time, startedAt = preparing ? 0 : time + 120000,
                players = Enumerable.Range(0, occupied).Select(i => new RoomListingSeat {
                    seat = i, name = names[i], titleId = i == 1 ? "queshi" : "traveler",
                    bot = i == 2, character = "yiji", skin = 400101, rank3 = ranks[i], rank4 = ranks[i] + 1
                }).ToArray()
            };
        }

        void Check(bool value, string message)
        {
            if (!value) throw new InvalidOperationException(message);
            report.passed.Add(message);
        }

        static IEnumerator Wait(int frames = 6)
        {
            for (int i = 0; i < frames; i++) yield return null;
        }

        void Advance(float seconds)
        {
            clock += seconds;
            lobby.DesignPreviewClock = clock;
        }

        bool Visible(string id) => lobby.ValidationTarget(id).width > 0;
        bool RowVisible(string id) => Visible("spectate-room-" + id);
        float ListAlpha => (float)typeof(LobbyController).GetProperty("FriendLayerAlpha", Private).GetValue(lobby);
        NativeScroll RowScroll => (NativeScroll)typeof(LobbyController).GetField("spectateScroll", Private).GetValue(lobby);

        IEnumerator Press(string id)
        {
            Check(Visible(id), "Control drawn: " + id);
            lobby.ValidationPress(id);
            yield return Wait();
        }

        IEnumerator Capture(string name)
        {
            yield return new WaitForEndOfFrame();
            var image = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(SpectateReview.Output, name + ".png"), image.EncodeToPNG());
            Destroy(image);
            report.screenshots++;
        }

        IEnumerator Transition(string prefix, string control, params int[] stills)
        {
            yield return Press(control);
            float start = clock;
            foreach (int ms in stills) {
                clock = start + ms / 1000f;
                lobby.DesignPreviewClock = clock;
                yield return Wait(2);
                yield return Capture(prefix + "-" + ms.ToString("D3") + "ms");
                if (prefix == "enter" && ms == 100) Check(ListAlpha == 0 && !RowVisible(PlayingFour), "Garden exits before the rows appear");
                if (prefix == "enter" && ms == 220) Check(ListAlpha > 0 && ListAlpha < 1, "List and indoor backdrop fade in");
                if (prefix == "enter" && ms == 480) Check(ListAlpha == 1 && RowVisible(PlayingFour), "List is fully visible");
                if (prefix == "exit" && ms == 100) Check(lobby.Page == LobbyController.ScreenPage.Spectate, "Room holds while the list fades out");
                if (prefix == "exit" && ms == 600) Check(lobby.Page == LobbyController.ScreenPage.Home, "Garden returns");
            }
        }

        IEnumerator Start()
        {
            Directory.CreateDirectory(SpectateReview.Output);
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
            File.WriteAllText(Path.Combine(SpectateReview.Output, "report.json"), JsonUtility.ToJson(report, true));
            if (SpectateReview.ExitOnFinish) EditorApplication.Exit(report.error == null ? 0 : 2);
            else EditorApplication.isPlaying = false;
        }

        IEnumerator Review()
        {
            client = GetComponent<RiichiClient>();
            client.SessionPreviewOnly = true;
            client.BeginLobbyValidation("spectator-preview");
            client.ValidationCaptureRequests = true;
            lobby = client.Lobby;
            GetComponent<ResourceRoomCoordinator>().enabled = false;
            GetComponent<CharacterPackService>().StopAllCoroutines();
            GetComponent<WardrobePackService>().StopAllCoroutines();
            AudioListener.volume = 0;

            bool wide = Environment.GetCommandLineArgs().Contains("-spectateWide");
            var game = EditorWindow.GetWindow(Type.GetType("UnityEditor.GameView,UnityEditor"));
            game.GetType().GetMethod("SetCustomResolution", Private).Invoke(game, new object[] {
                new Vector2(1600, wide ? 720 : 900), "Spectate Review"
            });
            game.Focus();
            yield return Wait(70);
            report.width = Screen.width;
            report.height = Screen.height;
            Check(Mathf.Abs(report.width / (float)report.height - (wide ? 20f / 9 : 16f / 9)) < .01f, "Expected Game View aspect");
            PlayerRecord.Replace(new PlayerRecordData { playerId = "100000000" });

            var mixed = new[] {
                Row(PlayingFour, 4, 4, false, "ranked", 120),
                Row(PreparingFour, 4, 2, true, "friend", -1),
                Row(PlayingThree, 3, 3, false, "competition", 0)
            };
            clock = 100;
            lobby.DesignPreviewClock = clock;
            lobby.ReviewLoadSpectateListings(mixed);
            lobby.DesignPreviewGardenEntry();
            Advance(2);
            yield return Wait();
            yield return Transition("enter", "bottom2", 100, 180, 220, 300, 480);
            Check(lobby.Page == LobbyController.ScreenPage.Spectate, "Bottom bar opens spectate");

            lobby.ReviewLoadSpectateListings(Array.Empty<RoomListing>());
            yield return Wait();
            Check(!RowVisible(PlayingFour) && Visible("spectate-preparing-only"), "Empty list retains only the filter control");
            yield return Capture("01-empty");
            lobby.ReviewLoadSpectateListings(mixed);
            yield return Wait();
            Check(RowVisible(PlayingFour) && RowVisible(PreparingFour) && RowVisible(PlayingThree), "Four-player and three-player rows are visible");
            yield return Capture("02-mixed");
            yield return Press("spectate-preparing-only");
            Advance(.2f);
            yield return Wait();
            Check(!RowVisible(PlayingFour) && RowVisible(PreparingFour) && !RowVisible(PlayingThree), "Switch keeps only preparing rooms");
            yield return Capture("03-filter");
            yield return Press("spectate-preparing-only");
            Advance(.2f);

            lobby.ReviewLoadSpectateListings(mixed.Concat(Enumerable.Range(0, 8)
                .Select(i => Row((100 + i).ToString("x16"), 3, 2, true, "friend", 300))).ToArray());
            yield return Wait();
            string final = 107.ToString("x16");
            Check(!RowVisible(final), "Distant rows have no hit targets");
            RowScroll.Offset = float.MaxValue;
            yield return Wait();
            Check(!RowVisible(PlayingFour) && RowVisible(final), "Scrolling exposes only the bottom visible rows");
            RowScroll.Offset = 0;
            lobby.ReviewLoadSpectateListings(mixed);
            lobby.ReviewSpectateWait(114);
            Advance(.2f);
            yield return Wait();
            Check(lobby.Modal == "spectate-wait" && Visible("spectate-wait-close"), "Native countdown modal has a close target");
            yield return Capture("04-countdown");
            yield return Press("spectate-wait-confirm");
            Advance(.2f);
            yield return Wait();
            Check(lobby.Modal == "" && RowVisible(PlayingFour), "Confirm goes back to the list");
            lobby.ReviewSpectateWait(30);
            Advance(.2f);
            yield return Wait();
            yield return Press("spectate-wait-close");
            Advance(.2f);
            yield return Wait();
            Check(lobby.Modal == "", "Close goes back to the list");

            yield return Transition("exit", "back", 50, 100, 155, 190, 285, 420, 600);
            lobby.OpenCreate();
            Advance(.6f);
            lobby.DesignPreviewScrollBottom();
            yield return Wait();
            Check(lobby.ReviewSpectateChoice == 0, "New room initially has no delay");
            yield return Capture("05-advanced-default");
            var delays = new[] { 0, 120, 300, -1 };
            for (int i = 0; i < delays.Length; i++) {
                yield return Press("advanced-spectate-" + i);
                Check(lobby.ReviewSpectateChoice == delays[i], "Selected watch delay: " + delays[i]);
            }
            Advance(.3f);
            yield return Capture("06-advanced-disabled");
            yield return Press("create");
            Check(client.ValidationRequests.Last().spectate == -1, "Create sends the selected setting");
            lobby.ValidationAdvanced(false);
            RowScroll.Offset = 0;
            yield return Wait();
            yield return Press("create");
            Check(client.ValidationRequests.Last().spectate == 0, "Collapsed advanced settings send the default");
        }
    }
}
