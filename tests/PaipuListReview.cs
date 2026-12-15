using System;
using System.Collections;
using System.Collections.Generic;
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
    [InitializeOnLoad]
    public static class PaipuListReview
    {
        const string Pending = "PaipuListReview.Pending";
        const string OutputVariable = "YUNJIAN_PAIPU_LIST_PREVIEW";
        static PaipuListReview()
        {
            EditorApplication.update += () =>
            {
                if (!EditorApplication.isPlaying || EditorApplication.isCompiling || !SessionState.GetBool(Pending, false)) return;
                var client = UnityEngine.Object.FindAnyObjectByType<RiichiClient>();
                if (client == null) return;
                SessionState.SetBool(Pending, false);
                client.gameObject.AddComponent<PaipuListCapture>();
            };
        }

        internal static string Output => Path.GetFullPath(Environment.GetEnvironmentVariable(OutputVariable)
            ?? throw new InvalidOperationException("Set " + OutputVariable + " before running the review."));
        internal static bool Exit => Environment.GetCommandLineArgs().Contains("-paipuListExit");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Bootstrap()
        {
            if (!SessionState.GetBool(Pending, false)) return;
            PlayerRecord.PreviewOnly = true;
            CharacterRoster.PreviewOnly = true;
            CharacterPackService.RootOverride = Path.Combine(Output, "unused-characters");
            WardrobePackService.RootOverride = Path.Combine(Output, "unused-wardrobes");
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

    public sealed class PaipuListCapture : MonoBehaviour
    {
        const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        [Serializable] sealed class Assertion
        {
            public string name;
            public bool passed;
        }
        [Serializable] sealed class Report
        {
            public int width, height, frames, glyphChecks;
            public List<string> screenshots = new List<string>();
            public List<Assertion> assertions = new List<Assertion>();
            public string failure;
        }
        [Serializable] sealed class Fixture
        {
            public int matchSeq;
            public long startedAt, endedAt;
        }

        readonly Report report = new Report();
        readonly Dictionary<string, (string json, Fixture header)> fixtures = new Dictionary<string, (string, Fixture)>();
        LobbyController lobby;
        string output, storeDir;
        PaipuStore store;
        int nextId;
        NativeScroll Scroll => Field<NativeScroll>("paipuScroll");
        bool Loading => LobbyProperty<bool>("PaipuLoading");
        object[] Cards => Field<Array>("paipuCards").Cast<object>().ToArray();
        PaipuSummary[] VisibleSummaries => Cards.Select(card => Property<PaipuSummary>(card, "Summary")).ToArray();

        T Field<T>(string name) => (T)typeof(LobbyController).GetField(name, Private).GetValue(lobby);
        T LobbyProperty<T>(string name) => (T)typeof(LobbyController).GetProperty(name, Private).GetValue(lobby);
        static T Property<T>(object obj, string name) => (T)obj.GetType().GetProperty(name).GetValue(obj);
        bool Target(string name) => lobby.ValidationTarget(name).width > 0;

        void Check(bool condition, string name)
        {
            report.assertions.Add(new Assertion { name = name, passed = condition });
            if (!condition) throw new InvalidOperationException(name);
        }

        static IEnumerator WaitFrames(int count = 4)
        {
            for (int i = 0; i < count; i++) yield return null;
        }

        IEnumerator Advance(float time)
        {
            lobby.DesignPreviewClock += time;
            yield return WaitFrames();
        }

        IEnumerator Press(string control, float settle = 0)
        {
            Check(Target(control), "Visible control " + control);
            lobby.ValidationPress(control);
            yield return WaitFrames();
            if (settle > 0) yield return Advance(settle);
        }

        IEnumerator Capture(string name)
        {
            yield return new WaitForEndOfFrame();
            SaveFrame(name + ".png");
        }

        void SaveFrame(string path)
        {
            var texture = ScreenCapture.CaptureScreenshotAsTexture();
            try
            {
                Check(texture != null && texture.width == report.width && texture.height == report.height,
                    "Game View capture size " + path);
                byte[] bytes = path.EndsWith(".jpg", StringComparison.Ordinal) ? texture.EncodeToJPG(90) : texture.EncodeToPNG();
                File.WriteAllBytes(Path.Combine(output, path), bytes);
                report.frames++;
                if (path.EndsWith(".png", StringComparison.Ordinal)) report.screenshots.Add(path);
            }
            finally { Destroy(texture); }
        }

        IEnumerator Transition(string name, string control, int frames, Action<int> probe)
        {
            string subdir = "transition-" + name;
            Directory.CreateDirectory(Path.Combine(output, subdir));
            float started = lobby.DesignPreviewClock;
            yield return Press(control);
            for (int i = 0; i <= frames; i++)
            {
                lobby.DesignPreviewClock = started + i / 60f;
                yield return new WaitForEndOfFrame();
                probe(i);
                SaveFrame(Path.Combine(subdir, i.ToString("D3", CultureInfo.InvariantCulture) + ".jpg"));
                if (name == "enter" && i == 23) SaveFrame("01-enter-loading.png");
            }
        }

        static string LocateFixtures()
        {
            for (var root = new DirectoryInfo(Application.dataPath); root != null; root = root.Parent)
            {
                string path = Path.Combine(root.FullName, "tests", "fixtures", "paipu");
                if (Directory.Exists(path)) return path;
            }
            throw new DirectoryNotFoundException("Run the Unity project under the repository containing tests/fixtures/paipu.");
        }

        static string ReplaceField(string json, string field, string literal)
        {
            var pattern = new Regex("(\"" + field + "\"\\s*:\\s*)(\"[^\"]*\"|-?\\d+)");
            if (!pattern.IsMatch(json)) throw new InvalidDataException("Fixture field missing: " + field);
            return pattern.Replace(json, match => match.Groups[1].Value + literal, 1);
        }

        static string Quoted(string value) => "\"" + value + "\"";

        string Seed(string file, string category, DateTimeOffset end, int ownSeat = 0, int? pt = null,
            bool favorite = false, bool kazoe = false)
        {
            var fixture = fixtures[file];
            string room = (++nextId).ToString("x16", CultureInfo.InvariantCulture);
            long ended = end.ToUnixTimeMilliseconds(), started = ended - (fixture.header.endedAt - fixture.header.startedAt);
            string json = ReplaceField(fixture.json, "roomId", Quoted(room));
            json = ReplaceField(json, "category", Quoted(category));
            json = ReplaceField(json, "startedAt", started.ToString(CultureInfo.InvariantCulture));
            json = ReplaceField(json, "endedAt", ended.ToString(CultureInfo.InvariantCulture));
            if (kazoe) json = ReplaceField(json, "highest", Quoted("累计役满"));
            int seq = fixture.header.matchSeq;
            Check(store.TrySave(room, seq, json, ownSeat, pt, out string error), "Seed " + file + " #" + nextId + " " + error);
            if (favorite)
                Check(store.TrySetFavorite(room, seq, true, out error), "Favorite seed #" + nextId + " " + error);
            return PaipuStore.MatchKey(room, seq);
        }

        IEnumerator Start()
        {
            output = PaipuListReview.Output;
            var client = GetComponent<RiichiClient>();
            client.SessionPreviewOnly = true;
            client.BeginLobbyValidation("paipu-list-review");
            lobby = client.Lobby;
            GetComponent<ResourceRoomCoordinator>().enabled = false;
            GetComponent<CharacterPackService>().StopAllCoroutines();
            GetComponent<WardrobePackService>().StopAllCoroutines();
            AudioListener.volume = 0;

            var tasks = new Stack<IEnumerator>();
            tasks.Push(Run());
            while (tasks.Count > 0)
            {
                object next;
                try
                {
                    var task = tasks.Peek();
                    if (!task.MoveNext()) { tasks.Pop(); continue; }
                    next = task.Current;
                    if (next is IEnumerator nested) { tasks.Push(nested); continue; }
                }
                catch (Exception e)
                {
                    report.failure = e.ToString();
                    Debug.LogException(e);
                    break;
                }
                yield return next;
            }
            File.WriteAllText(Path.Combine(output, "report.json"), JsonUtility.ToJson(report, true));
            if (PaipuListReview.Exit) EditorApplication.Exit(string.IsNullOrEmpty(report.failure) ? 0 : 1);
            else EditorApplication.isPlaying = false;
        }

        IEnumerator Run()
        {
            bool wide = Environment.GetCommandLineArgs().Contains("-paipuListWide");
            int height = wide ? 720 : 900;
            var game = EditorWindow.GetWindow(Type.GetType("UnityEditor.GameView,UnityEditor"));
            game.GetType().GetMethod("SetCustomResolution", Private)
                .Invoke(game, new object[] { new Vector2(1600, height), "Paipu list" });
            foreach (string path in Directory.GetFiles(LocateFixtures(), "*.json.gz"))
            {
                using var gzip = new GZipStream(File.OpenRead(path), CompressionMode.Decompress);
                using var reader = new StreamReader(gzip);
                string json = reader.ReadToEnd();
                fixtures.Add(Path.GetFileName(path).Replace(".json.gz", ""), (json, JsonUtility.FromJson<Fixture>(json)));
            }
            Check(fixtures.Count == 6, "Six real phase-one fixtures available");
            storeDir = Path.Combine(output, "store-" + Guid.NewGuid().ToString("N"));
            store = new PaipuStore(storeDir, _ => long.MaxValue);
            PaipuStore.UseForValidation(store);
            var today = new DateTimeOffset(DateTime.Today.AddHours(12));
            string first = Seed("yonma-east-02", "ranked", today, pt: -36, kazoe: true);
            string sanma = Seed("sanma-east", "friend", today.AddMinutes(-4), pt: 12);
            string pao = Seed("yonma-pao", "ranked", today.AddHours(-1), pt: 75);
            Seed("unknown-cosmetics", "competition", today.AddDays(-1));
            Seed("yonma-south", "ranked", today.AddDays(-2), pt: 0);
            Seed("yonma-east-01", "friend", today.AddDays(-3));
            Seed("yonma-pao", "ranked", today.AddDays(-4), ownSeat: 3);
            Seed("yonma-east-02", "ranked", today.AddDays(-5));
            Seed("yonma-south", "ranked", today.AddDays(-6));
            Seed("yonma-south", "ranked", today.AddDays(-7));
            Seed("yonma-south", "friend", today.AddDays(-20));
            Seed("yonma-pao", "competition", today.AddMonths(-2), ownSeat: 1);

            float readyDeadline = Time.realtimeSinceStartup + 30;
            while ((lobby.StartupCovered || !Target("bottom3")) && Time.realtimeSinceStartup < readyDeadline) yield return null;
            Check(!lobby.StartupCovered && Target("bottom3"), "Lobby startup finished");
            yield return WaitFrames();
            report.width = Screen.width;
            report.height = Screen.height;
            Check(report.width == 1600 && report.height == height, "Game View resolution");
            lobby.DesignPreviewClock = Time.unscaledTime + 2;
            yield return WaitFrames();
            yield return Transition("enter", "bottom3", 44, frame =>
            {
                if (frame == 0) Check(lobby.Page == LobbyController.ScreenPage.Paipu, "Bottom button opens paipu");
                if (frame == 6) Check(LobbyProperty<float>("FriendLayerAlpha") == 0 && !Target("paipu-tab-0"), "Garden leaves first");
                if (frame == 13) Check(LobbyProperty<float>("FriendLayerAlpha") is > 0 and < 1, "Indoor page fades in");
                if (frame == 23) Check(Loading && !Target("paipu-view-" + first), "Entry loading before any cards");
                if (frame == 44) Check(!Loading && Target("paipu-view-" + first), "Cards interactive after loading");
            });

            var records = VisibleSummaries;
            Check(records.Length == 12 && records[0].key == first && records[1].key == sanma &&
                records.Select(item => item.endedAt).SequenceEqual(records.Select(item => item.endedAt).OrderByDescending(t => t)),
                "Overview contains all summaries in end-time order");
            Check(Property<int>(Cards[0], "OwnPlace") == 3 && Property<int>(Cards[2], "OwnPlace") == 1 &&
                records[0].hasPt && records[0].pt == -36, "Highlight follows absolute ownSeat across places; local PT retained");
            Check(Property<PaipuSeatSummary[]>(Cards[1], "Seats").Select(seat => seat.place).SequenceEqual(new[] { 1, 2, 3 }),
                "Three-player card has only three sorted seats");
            Check(records[0].seats.Any(seat => seat.highest == "倍满") && records[0].seats.Any(seat => seat.highest == "累计役满"),
                "Overview contains both baiman and kazoe red labels");
            Check(!Target("paipu-tab-5") && !Target("paipu-other") && !Target("paipu-share-" + first) &&
                !Target("paipu-maka-" + first), "No tournament, other records, share, or MAKA controls");
            yield return Capture("02-overview-folded");

            float nextY = lobby.ValidationTarget("paipu-view-" + sanma).y;
            yield return Press("paipu-expand-" + first, .10f);
            float midY = lobby.ValidationTarget("paipu-view-" + sanma).y;
            yield return Advance(.14f);
            float finalY = lobby.ValidationTarget("paipu-view-" + sanma).y;
            Check(nextY < midY && midY < finalY && Property<bool>(Cards[0], "Expanded"), "Expansion moves following cards smoothly");
            yield return Capture("03-first-details");

            Scroll.Offset = 430;
            yield return WaitFrames();
            Check(!Target("paipu-view-" + first) && Target("paipu-view-" + sanma), "Scrolled-out card has no hit target");
            yield return Press("paipu-expand-" + sanma, .24f);
            Check(Property<bool>(Cards[1], "Expanded") && records[1].rules.n == 3 &&
                records[1].seats[0].rank3.level != records[1].seats[0].rank4.level, "Three-player details use frozen three-player rank fixture");
            yield return Capture("04-mid-scroll-three-player");
            Scroll.Offset = 0;
            yield return WaitFrames();

            yield return Press("paipu-star-" + first);
            Check(VisibleSummaries[0].favorite && Field<int>("paipuFavoriteCount") == 1, "Star lights and collection count updates");
            yield return Capture("05-favorite-on");

            string[] tabs = { "ranked", "friend", "competition", "favorites" };
            for (int i = 0; i < tabs.Length; i++)
            {
                yield return Press("paipu-tab-" + (i + 1));
                // User 2026-12-15: the imitation 0.6 s tab load is gone; the first frame shows the tab.
                Check(!Loading, "Tab switch shows cards at once " + tabs[i]);
                var category = tabs[i];
                var shown = VisibleSummaries;
                Check(shown.Length != 0 && shown.All(row => category == "favorites" ? row.favorite : row.rules.category == category),
                    "Tab uses local category/favorite " + category);
                yield return Capture("07-tab-" + category);
            }
            yield return Press("paipu-star-" + first);
            Check(VisibleSummaries.Length == 0 && Field<int>("paipuFavoriteCount") == 0, "Unstar removes the card immediately from favorites");
            yield return Capture("08-favorite-off-empty");
            yield return Press("paipu-tab-0", .65f);
            Check(!VisibleSummaries[0].favorite, "Unstar persisted to overview");
            yield return Capture("09-unstar-overview");

            yield return ReviewFilters(first, pao);
            yield return ReviewFavoriteLimit(today, first);
            yield return ReviewUnreadable(first);
            AuditText();
            yield return Transition("exit", "back", 36, frame =>
            {
                if (frame == 5) Check(lobby.Page == LobbyController.ScreenPage.Paipu, "Page fades out before the garden returns");
                if (frame == 36) Check(lobby.Page == LobbyController.ScreenPage.Home, "Exit returns to lobby");
            });

            PaipuStore.UseForValidation(new PaipuStore(Path.Combine(storeDir, "empty"), _ => long.MaxValue));
            yield return Press("bottom3", .77f);
            Check(!Loading && VisibleSummaries.Length == 0, "An empty store produces no cards");
            yield return Capture("16-empty-store");
        }

        IEnumerator ReviewFilters(string first, string pao)
        {
            yield return Press("paipu-filter", .22f);
            yield return Capture("10-filter-dialog");
            yield return Press("paipu-option-Date-1");
            yield return Press("paipu-option-Place-2");
            yield return Press("paipu-option-Hand-1");
            yield return Press("paipu-option-Size-1");
            // User feedback 2026-12-15: chosen multi-select rows show the shared box and green tick.
            yield return Capture("10b-filter-chosen");
            yield return Press("paipu-apply", .22f);
            Check(VisibleSummaries.Select(row => row.key).SequenceEqual(new[] { first }),
                "Date, own place, baiman threshold and four-player filters intersect");
            Check(Target("paipu-remove-Date-1") && Target("paipu-remove-Place-2") &&
                Target("paipu-remove-Hand-1") && Target("paipu-remove-Size-1"), "Applied filters show removable tags");
            yield return Capture("11-filter-tags");
            yield return Press("paipu-remove-Place-2");
            Check(VisibleSummaries.Select(row => row.key).SequenceEqual(new[] { first, pao }), "Removing a tag updates results");

            yield return Press("paipu-filter", .22f);
            yield return Press("paipu-reset");
            yield return Press("paipu-option-Place-3");
            yield return Press("paipu-option-Size-0");
            Check(!Target("paipu-option-Place-3"), "Three-player choice removes fourth place and its selection");
            yield return Press("paipu-option-Hand-2");
            yield return Press("paipu-apply", .22f);
            Check(VisibleSummaries.Length == 0 && !Target("paipu-remove-Place-3"), "Filter empty state, no hidden fourth-place filter");
            yield return Capture("12-filter-empty");

            yield return Press("paipu-filter", .22f);
            yield return Press("paipu-reset");
            yield return Press("paipu-option-Date-3");
            yield return Press("paipu-apply", .22f);
            Check(VisibleSummaries.Length == 11, "Local month includes dates from the last month");
            yield return Press("paipu-tab-1", .65f);
            yield return Press("paipu-filter", .22f);
            yield return Press("paipu-option-Date-2");
            yield return Press("paipu-apply", .22f);
            var keys = VisibleSummaries.Select(row => row.key).ToArray();
            Check(keys.Length == 6 && keys[0] == first && Target("paipu-remove-Date-2"), "Rolling week includes today and previous six local dates");
            Scroll.Offset = 198;
            yield return WaitFrames();
            float before = Scroll.Offset;
            var client = GetComponent<RiichiClient>();
            var replayState = typeof(RiichiClient).GetProperty("IsReplaying");
            var leaveReplay = typeof(RiichiClient).GetMethod("ExitReplay", Private);
            Check(replayState != null && leaveReplay != null, "Phase-three replay entry and exit are available");
            yield return Press("paipu-view-" + pao);
            Check((bool)replayState.GetValue(client) && !lobby.Visible, "View sends the selected match to replay");
            leaveReplay.Invoke(client, null);
            yield return Advance(2.5f);
            Check(!(bool)replayState.GetValue(client) && lobby.Visible, "Replay exit hands control back to the list");
            Check(Field<int>("paipuTab") == 1 && keys.SequenceEqual(VisibleSummaries.Select(row => row.key)) &&
                Property<bool>(Cards[0], "Expanded") && Mathf.Abs(before - Scroll.Offset) < .1f && Target("paipu-remove-Date-2"),
                "Replay return restores tab, filter tags, expansion and scroll position");
            yield return Capture("13-return-state");
            yield return Press("paipu-remove-Date-2");
            yield return Press("paipu-tab-0", .65f);
        }

        IEnumerator ReviewFavoriteLimit(DateTimeOffset today, string first)
        {
            for (int i = 0; i < PaipuStore.FavoriteLimit; i++)
                Seed("yonma-pao", "ranked", today.AddDays(-10).AddMinutes(-i), favorite: true);
            yield return Press("paipu-tab-4", .65f);
            Check(VisibleSummaries.Length == 55 && Field<int>("paipuFavoriteCount") == 55, "Favorites tab reads all 55 entries");
            yield return Press("paipu-tab-0", .65f);
            yield return Press("paipu-star-" + first, .22f);
            Check(lobby.Modal == "paipu-notice" && Field<string>("paipuNotice") == "收藏已達上限" &&
                Field<int>("paipuFavoriteCount") == 55 && !VisibleSummaries[0].favorite, "56th favorite is rejected with the limit notice");
            yield return Capture("14-favorite-limit");
            yield return Press("paipu-notice-confirm", .22f);
        }

        IEnumerator ReviewUnreadable(string first)
        {
            string path = Path.Combine(storeDir, first + ".json.gz");
            var original = File.ReadAllBytes(path);
            try
            {
                File.WriteAllBytes(path, original.Take(original.Length - 3).ToArray());
                yield return Press("paipu-view-" + first, .22f);
                Check(lobby.Modal == "paipu-notice" && Field<string>("paipuNotice") == "牌譜已損壞或遺失" &&
                    lobby.Page == LobbyController.ScreenPage.Paipu && lobby.Visible, "Corrupt canonical file is rejected before entering replay");
                yield return Capture("15-unreadable-record");
                yield return Press("paipu-notice-confirm", .22f);
                File.Delete(path);
                yield return Press("paipu-view-" + first, .22f);
                Check(lobby.Modal == "paipu-notice" && lobby.Visible, "Missing canonical file is rejected before entering replay");
                yield return Press("paipu-notice-confirm", .22f);
            }
            finally { File.WriteAllBytes(path, original); }
        }

        void AuditText()
        {
            foreach (var group in lobby.PaipuValidationText().GroupBy(item => item.font))
            {
                Check(group.Key != null, "Fixed UI font is available");
                foreach (char glyph in group.SelectMany(item => item.text).Distinct())
                {
                    Check(group.Key.HasCharacter(glyph), group.Key.name + " HasCharacter U+" + ((int)glyph).ToString("X4"));
                    report.glyphChecks++;
                }
            }
        }
    }
}
