using System;
using System.Collections;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace YunJian.Riichi.Editor
{
    // Claude: records the full paipu flow (lobby → list → replay → list → lobby) as 30 fps frames
    // for the preview video. Output: YUNJIAN_PAIPU_SHOWCASE/frames/NNNN.jpg.
    public static class PaipuShowcase
    {
        const string Pending = "PaipuShowcase.Pending";
        static PaipuShowcase()
        {
            EditorApplication.update += () =>
            {
                if (!EditorApplication.isPlaying || EditorApplication.isCompiling || !SessionState.GetBool(Pending, false)) return;
                var client = UnityEngine.Object.FindAnyObjectByType<RiichiClient>();
                if (client == null) return;
                SessionState.SetBool(Pending, false);
                client.gameObject.AddComponent<PaipuShowcaseCapture>();
            };
        }

        internal static string Output => Path.GetFullPath(Environment.GetEnvironmentVariable("YUNJIAN_PAIPU_SHOWCASE")
            ?? throw new InvalidOperationException("Set YUNJIAN_PAIPU_SHOWCASE."));

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Bootstrap()
        {
            if (!SessionState.GetBool(Pending, false)) return;
            PlayerRecord.PreviewOnly = true;
            CharacterRoster.PreviewOnly = true;
            PaipuStore.UseForValidation(new PaipuStore(Path.Combine(Output, "bootstrap-store"), _ => long.MaxValue));
        }

        public static void Run()
        {
            Directory.CreateDirectory(Output);
            EditorSceneManager.OpenScene("Assets/Scenes/Table.unity");
            SessionState.SetBool(Pending, true);
            EditorApplication.isPlaying = true;
        }
    }

    public sealed class PaipuShowcaseCapture : MonoBehaviour
    {
        const float Fps = 30;
        RiichiClient client;
        LobbyController lobby;
        TableEffects effects;
        TableRenderer table;
        string frames;
        int frame;
        float clock;
        string error;

        void At(float t)
        {
            clock = t;
            lobby.DesignPreviewClock = t;
            effects.ValidationTime = t;
            table.ReviewRevealTime = t;
        }

        IEnumerator Record(float seconds, Action<float> each = null)
        {
            int count = Mathf.RoundToInt(seconds * Fps);
            float start = clock;
            for (int i = 0; i < count; i++)
            {
                At(start + i / Fps);
                each?.Invoke(i / Fps);
                yield return null;
                yield return new WaitForEndOfFrame();
                var shot = ScreenCapture.CaptureScreenshotAsTexture();
                try { File.WriteAllBytes(Path.Combine(frames, (frame++).ToString("D4", CultureInfo.InvariantCulture) + ".jpg"), shot.EncodeToJPG(92)); }
                finally { Destroy(shot); }
            }
            At(start + count / Fps);
        }

        static IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }

        IEnumerator Until(Func<bool> test, string what)
        {
            float deadline = Time.realtimeSinceStartup + 40;
            while (!test() && Time.realtimeSinceStartup < deadline) yield return null;
            if (!test()) throw new TimeoutException(what);
        }

        static string Field(string json, string name, string literal) =>
            new Regex("(\"" + name + "\"\\s*:\\s*)(\"[^\"]*\"|-?\\d+)").Replace(json, m => m.Groups[1].Value + literal, 1);

        string Seed(PaipuStore store, string json, int id, string category, DateTimeOffset end, int ownSeat, int? pt)
        {
            string room = id.ToString("x16", CultureInfo.InvariantCulture);
            json = Field(json, "roomId", "\"" + room + "\"");
            json = Field(json, "category", "\"" + category + "\"");
            json = Field(json, "startedAt", (end.ToUnixTimeMilliseconds() - 1500000).ToString(CultureInfo.InvariantCulture));
            json = Field(json, "endedAt", end.ToUnixTimeMilliseconds().ToString(CultureInfo.InvariantCulture));
            int seq = int.Parse(Regex.Match(json, "\"matchSeq\"\\s*:\\s*(\\d+)").Groups[1].Value, CultureInfo.InvariantCulture);
            if (!store.TrySave(room, seq, json, ownSeat, pt, out string e)) throw new IOException(e);
            return PaipuStore.MatchKey(room, seq);
        }

        IEnumerator Start()
        {
            client = GetComponent<RiichiClient>();
            effects = GetComponent<TableEffects>();
            table = GetComponent<TableRenderer>();
            client.SessionPreviewOnly = true;
            client.BeginLobbyValidation("paipu-showcase");
            // Judge installed packs from disk as the app does, so absent characters use the default art.
            CharacterPackService.RespectPreviewAvailability = true;
            lobby = client.Lobby;
            GetComponent<ResourceRoomCoordinator>().enabled = false;
            frames = Path.Combine(PaipuShowcase.Output, "frames");
            Directory.CreateDirectory(frames);
            var run = Run();
            while (true)
            {
                object next;
                try
                {
                    if (!run.MoveNext()) break;
                    next = run.Current;
                }
                catch (Exception e) { error = e.ToString(); Debug.LogException(e); break; }
                yield return next;
            }
            File.WriteAllText(Path.Combine(PaipuShowcase.Output, "showcase.json"),
                "{\"frames\":" + frame + ",\"fps\":" + Fps + ",\"error\":" + (error == null ? "null" : "\"" + error.Replace("\\", "/").Replace("\"", "'").Replace("\r", "").Replace("\n", " | ") + "\"") + "}");
            EditorApplication.Exit(error == null ? 0 : 1);
        }

        IEnumerator Run()
        {
            var game = EditorWindow.GetWindow(Type.GetType("UnityEditor.GameView,UnityEditor"));
            game.GetType().GetMethod("SetCustomResolution", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(game, new object[] { new Vector2(1600, 720), "Paipu showcase" });
            var root = new DirectoryInfo(Application.dataPath);
            while (!Directory.Exists(Path.Combine(root.FullName, "tests", "fixtures", "paipu"))) root = root.Parent;
            string Load(string name)
            {
                using var gzip = new GZipStream(File.OpenRead(Path.Combine(root.FullName, "tests", "fixtures", "paipu", name + ".json.gz")), CompressionMode.Decompress);
                using var reader = new StreamReader(gzip);
                return reader.ReadToEnd();
            }
            var store = new PaipuStore(Path.Combine(PaipuShowcase.Output, "store-" + Guid.NewGuid().ToString("N")), _ => long.MaxValue);
            PaipuStore.UseForValidation(store);
            var today = new DateTimeOffset(DateTime.Today.AddHours(21).AddMinutes(4));
            string main = Seed(store, Load("yonma-east-02"), 1, "ranked", today, 0, -36);
            Seed(store, Load("sanma-east"), 2, "friend", today.AddMinutes(-47), 0, null);
            Seed(store, Load("yonma-pao"), 3, "ranked", today.AddHours(-2), 1, 75);
            Seed(store, Load("yonma-south"), 4, "friend", today.AddDays(-1), 0, null);
            Seed(store, Load("unknown-cosmetics"), 5, "competition", today.AddDays(-2), 0, null);
            Seed(store, Load("yonma-east-01"), 6, "ranked", today.AddDays(-3), 0, 20);

            yield return Until(() => !lobby.StartupCovered && lobby.ValidationTarget("bottom3").width > 0, "lobby ready");
            yield return Frames(30);
            effects.ValidationFreeze = true;
            At(Time.unscaledTime + 3);
            yield return Frames(4);
            yield return Record(1.0f);
            lobby.ValidationPress("bottom3");
            yield return Record(2.8f);
            lobby.ValidationPress("paipu-expand-" + main);
            yield return Record(1.4f);
            var scroll = (NativeScroll)typeof(LobbyController).GetField("paipuScroll", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(lobby);
            yield return Record(1.2f, t => scroll.Offset = Mathf.SmoothStep(0, 520, t / 1.2f));
            yield return Record(.6f);
            yield return Record(.8f, t => scroll.Offset = Mathf.SmoothStep(520, 0, t / .8f));
            yield return Record(.5f);

            lobby.ValidationPress("paipu-view-" + main);
            yield return Until(() => client.IsReplaying, "replay opened");
            yield return Record(4.2f);
            yield return Until(() => client.ReviewReplayReady && !client.ReviewReplayIntroActive, "replay ready");
            yield return Record(.8f);
            client.ReviewTablePress("replay-play");
            yield return Record(15f);
            client.ReviewTablePress("replay-play");
            yield return Record(.5f);
            client.ReviewTablePress("replay-wall");
            yield return Record(1.4f);
            yield return Record(1.2f, t => client.ReviewReplayScrollTo(Mathf.SmoothStep(0, 640, t / 1.2f)));
            yield return Record(1.0f);
            client.ReviewTablePress("replay-wall");
            yield return Record(.6f);
            client.ReviewTablePress("replay-turn");
            yield return Record(1.2f);
            client.ReviewTablePress("replay-turn-3");
            yield return Record(1.4f);
            client.ReviewTablePress("replay-hand");
            yield return Record(1.4f);
            yield return Record(1.2f, t => client.ReviewReplayScrollTo(Mathf.SmoothStep(0, 420, t / 1.2f)));
            yield return Record(.6f);
            client.ReviewTablePress("replay-hand-expand");
            yield return Record(1.4f);
            client.ReviewTablePress("replay-hand-expand");
            yield return Record(.6f);
            yield return Record(.8f, t => client.ReviewReplayScrollTo(Mathf.SmoothStep(420, 0, t / .8f)));
            client.ReviewTablePress("replay-hand-1");
            yield return Record(1.4f);
            client.ReviewTablePress("replay-exit");
            yield return Record(1.0f);
            yield return Until(() => !client.IsReplaying, "back to list");
            yield return Record(1.2f);
            lobby.ValidationPress("back");
            yield return Record(1.8f);
        }
    }
}
