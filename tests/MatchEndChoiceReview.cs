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
    // Claude, 2026-12-15: user feedback on the match-end 确认. The choice between leaving and the next
    // match now sits on the last page. Output: YUNJIAN_MATCH_END_OUT/{report.json,*.png}.
    [InitializeOnLoad]
    public static class MatchEndChoiceReview
    {
        const string Key = "MatchEndChoiceReview.Pending";
        static MatchEndChoiceReview()
        {
            EditorApplication.update += () =>
            {
                if (!EditorApplication.isPlaying || EditorApplication.isCompiling || !SessionState.GetBool(Key, false)) return;
                var client = UnityEngine.Object.FindAnyObjectByType<RiichiClient>();
                if (client == null) return;
                SessionState.SetBool(Key, false);
                client.gameObject.AddComponent<MatchEndChoiceCapture>();
            };
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Bootstrap()
        {
            if (!SessionState.GetBool(Key, false)) return;
            PlayerRecord.PreviewOnly = true;
            CharacterRoster.PreviewOnly = true;
        }

        public static void Run()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Table.unity");
            SessionState.SetBool(Key, true);
            EditorApplication.isPlaying = true;
        }
    }

    public sealed class MatchEndChoiceCapture : MonoBehaviour
    {
        const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        [Serializable] sealed class Report { public int checks; public List<string> passed = new List<string>(); public string error; }
        readonly Report report = new Report();
        RiichiClient client;
        ResultPresentation display;
        string output;

        void Check(bool ok, string reason) { if (!ok) throw new Exception(reason); report.checks++; report.passed.Add(reason); }
        static IEnumerator Frames(int n = 8) { for (int i = 0; i < n; i++) yield return null; }
        IEnumerator Shot(string name)
        {
            yield return Frames();
            yield return new WaitForEndOfFrame();
            var t = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(output, name + ".png"), t.EncodeToPNG());
            Destroy(t);
        }

        static RoomView Final(string key, int n)
        {
            var v = DressPreviewStates.Base(key, new WardrobeLoadout(), "yiji", 400101, "云间牌友");
            v.players = v.players.Take(n).ToArray();
            for (int i = 0; i < n; i++) { v.players[i].bot = i != 0; v.players[i].ready = false; v.players[i].auto = false; }
            v.n = n; v.you = 0; v.host = true; v.phase = "result"; v.lobby.category = "friend"; v.players[0].score = 41200;
            v.result = new ResultView {
                title = "终局", delta = new int[n], details = new WinDetail[0], matchOver = true,
                rules = new ResultRules { n = n, rounds = 2, start = 25000, category = "friend" },
                standings = Enumerable.Range(0, n).Select(i => new StandingView {
                    seat = i, place = i + 1, score = i == 0 ? 41200 : 25000, bot = i != 0, stats = new SeatStats()
                }).ToArray()
            };
            return v;
        }

        IEnumerator Start()
        {
            output = Environment.GetEnvironmentVariable("YUNJIAN_MATCH_END_OUT") ?? throw new InvalidOperationException("Set YUNJIAN_MATCH_END_OUT.");
            Directory.CreateDirectory(output);
            client = GetComponent<RiichiClient>();
            client.SessionPreviewOnly = true;
            client.BeginLobbyValidation("match-end-choice");
            GetComponent<ResourceRoomCoordinator>().enabled = false;
            AudioListener.volume = 0;
            display = (ResultPresentation)typeof(RiichiClient).GetField("resultDisplay", Private).GetValue(client);
            var run = Run();
            while (true)
            {
                object next;
                try { if (!run.MoveNext()) break; next = run.Current; }
                catch (Exception e) { report.error = e.ToString(); Debug.LogException(e); break; }
                yield return next;
            }
            File.WriteAllText(Path.Combine(output, "report.json"), JsonUtility.ToJson(report, true));
            EditorApplication.Exit(report.error == null ? 0 : 1);
        }

        IEnumerator Run()
        {
            var game = EditorWindow.GetWindow(Type.GetType("UnityEditor.GameView,UnityEditor"));
            game.GetType().GetMethod("SetCustomResolution", Private).Invoke(game, new object[] { new Vector2(1600, 720), "Match end" });
            yield return Frames(20);

            // A friend match that awards a rank change: final standings, then the rank page.
            PlayerRecord.Replace(new PlayerRecordData { rank4 = new RankState(3, 300), rank3 = new RankState(3, 300) });
            var ranked = Final("match-end-ranked", 4);
            Check(PlayerRecord.Record(ranked) != null, "Fixture awards a rank change");
            client.ShowValidationFixture(ranked);
            yield return Frames();
            display.ObserveReadOnlySnapshot(ranked);
            display.FrozenAge = 3;
            Check(display.ShowingFinal && !display.ShowingRank, "Final standings first");
            Check(display.Tick(ranked, false) == ResultPresentation.Action.None && !display.ShowingRank, "Final standings wait during their countdown");
            yield return Shot("01-final-confirm");
            display.FrozenAge = 9.05f;
            Check(display.Tick(ranked, false) == ResultPresentation.Action.None && display.ShowingRank,
                "The final countdown opens the rank page and sends nothing");

            float end = display.RankAnimationEnd(ranked);
            display.FrozenAge = end + 1;
            Check(display.Tick(ranked, false) == ResultPresentation.Action.None, "Rank page waits while 下一局 counts down");
            Check(display.Tick(ranked, true) == ResultPresentation.Action.None, "AI takeover waits for the first three seconds");
            yield return Shot("02-rank-choice");
            display.FrozenAge = end + 3.05f;
            Check(display.Tick(ranked, true) == ResultPresentation.Action.Ready, "AI takeover confirms after three seconds");
            display.FrozenAge = end + 9.05f;
            Check(display.Tick(ranked, false) == ResultPresentation.Action.Ready, "The rank page's 9 s countdown chooses 下一局");

            // Confirmed while another real player still chooses.
            ranked.players[0].ready = true;
            ranked.players[1].bot = false;
            ranked.players[1].name = "牌友";
            display.FrozenAge = end + 2;
            Check(display.Tick(ranked, false) == ResultPresentation.Action.None, "A confirmed seat sends nothing more by itself");
            yield return Shot("03-rank-waiting");

            // Confirmed and nobody else is waited on (an AI takeover terminal): 下一局 stays live.
            ranked.players[1].bot = true;
            yield return Shot("04-rank-ready-alone");

            // A match without a rank change keeps the choice on the final standings.
            var plain = Final("match-end-plain", 4);
            client.ShowValidationFixture(plain);
            yield return Frames();
            display.ObserveReadOnlySnapshot(plain);
            display.FrozenAge = 3;
            Check(display.ShowingFinal && !display.ShowingRank, "No rank change: final standings only");
            yield return Shot("05-final-no-rank-choice");
            display.FrozenAge = 9.05f;
            Check(display.Tick(plain, false) == ResultPresentation.Action.Ready && !display.ShowingRank,
                "No rank change: the final countdown chooses 下一局 directly");
        }
    }
}
