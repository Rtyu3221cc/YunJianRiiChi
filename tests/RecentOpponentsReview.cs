using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace YunJian.Riichi.Editor {
    [InitializeOnLoad] public static class RecentOpponentsReview {
        const string Key = "RecentOpponentsReview";
        static RecentOpponentsReview() {
            EditorApplication.update += () => {
                if (!EditorApplication.isPlaying || EditorApplication.isCompiling || !SessionState.GetBool(Key, false)) return;
                SessionState.SetBool(Key, false);
                UnityEngine.Object.FindAnyObjectByType<RiichiClient>().gameObject.AddComponent<RecentOpponentsCapture>();
            };
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Bootstrap() {
            if (!SessionState.GetBool(Key, false)) return;
            PlayerRecord.PreviewOnly = true;
            CharacterRoster.PreviewOnly = true;
            string output = Environment.GetEnvironmentVariable("YUNJIAN_RECENT_PREVIEW");
            CharacterPackService.RootOverride = Path.Combine(output, "unused-characters");
            WardrobePackService.RootOverride = Path.Combine(output, "unused-wardrobes");
        }

        public static void Run() {
            PlayerSettings.companyName = "YunJianReview";
            PlayerSettings.productName = "RecentOpponentsReview";
            EditorSceneManager.OpenScene("Assets/Scenes/Table.unity");
            SessionState.SetBool(Key, true);
            EditorApplication.isPlaying = true;
        }

        [MenuItem("YunJian/Recent Opponents/Preview 16-9")]
        static void RunStandard() => RunFromMenu(false);

        [MenuItem("YunJian/Recent Opponents/Preview 20-9")]
        static void RunWide() => RunFromMenu(true);

        static void RunFromMenu(bool wide) {
            string path = Application.dataPath;
            var repository = new DirectoryInfo(path);
            while (repository != null && !File.Exists(Path.Combine(repository.FullName, "AGENTS.md"))) repository = repository.Parent;
            if (repository == null) throw new InvalidOperationException("Open the review from the shared repository.");
            Environment.SetEnvironmentVariable("YUNJIAN_RECENT_PREVIEW",
                Path.Combine(repository.FullName, "build", "recent-opponents", wide ? "20x9" : "16x9"));
            SessionState.SetBool(Key + "Wide", wide);
            Run();
        }
    }

    public sealed class RecentOpponentsCapture : MonoBehaviour {
        const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        const string PrefKey = "riichi.recentOpponents.v1";
        const string FixtureRoom = "recent-preview";
        [Serializable] sealed class Report {
            public int width, height, checks, frames;
            public List<string> passed = new List<string>();
        }
        readonly Report report = new Report();
        readonly HashSet<(Font font, string value)> recentText = new HashSet<(Font, string)>();
        EditorWindow game;
        LobbyController lobby;
        string output;

        T Field<T>(string name) => (T)typeof(LobbyController).GetField(name, Private).GetValue(lobby);
        void Set(string name, object value) => typeof(LobbyController).GetField(name, Private).SetValue(lobby, value);
        void Check(bool condition, string label) {
            if (!condition) throw new InvalidOperationException(label);
            report.checks++;
            report.passed.Add(label);
        }
        static IEnumerator Wait(int count = 5) { for (int i = 0; i < count; i++) yield return null; }
        IEnumerator Press(string id) {
            Check(lobby.ValidationTarget(id).width > 0, "Visible control: " + id);
            lobby.ValidationPress(id);
            yield return Wait();
        }
        IEnumerator Capture(string name, int hold = 10) {
            yield return Wait(8);
            for (int i = 0; i < hold; i++) {
                yield return new WaitForEndOfFrame();
                SaveFrame(i == 0 ? name : null);
            }
        }
        float FriendAlpha => (float)typeof(LobbyController).GetProperty("FriendLayerAlpha", Private).GetValue(lobby);

        // Freeze the lobby clock and step it 1/60 s per rendered frame, so the transition frames
        // line up with the 60 fps reference regardless of how fast the editor renders.
        IEnumerator Transition(string prefix, string control, int frames, Action<int> probe, params int[] stills) {
            Check(lobby.ValidationTarget(control).width > 0, "Visible control: " + control);
            float clock = Time.unscaledTime;
            lobby.DesignPreviewClock = clock;
            yield return new WaitForEndOfFrame();
            lobby.ValidationPress(control);
            yield return null;
            string folder = Path.Combine(output, "transition-" + prefix);
            Directory.CreateDirectory(folder);
            for (int frame = 0; frame <= frames; frame++) {
                lobby.DesignPreviewClock = clock + frame / 60f;
                yield return new WaitForEndOfFrame();
                probe(frame);
                var tex = ScreenCapture.CaptureScreenshotAsTexture();
                File.WriteAllBytes(Path.Combine(folder, frame.ToString("D3") + ".jpg"), tex.EncodeToJPG(91));
                if (Array.IndexOf(stills, frame) >= 0)
                    File.WriteAllBytes(Path.Combine(output, prefix + "-" + Mathf.RoundToInt(frame * 1000 / 60f).ToString("D3") + "ms.png"), tex.EncodeToPNG());
                Destroy(tex);
            }
            lobby.DesignPreviewClock = -1;
            yield return Wait();
        }

        void SaveFrame(string name = null) {
            var tex = ScreenCapture.CaptureScreenshotAsTexture();
            if (name != null) File.WriteAllBytes(Path.Combine(output, name + ".png"), tex.EncodeToPNG());
            File.WriteAllBytes(Path.Combine(output, "frames", (report.frames++).ToString("D4") + ".jpg"), tex.EncodeToJPG(91));
            Destroy(tex);
        }

        IEnumerator Start() {
            output = Environment.GetEnvironmentVariable("YUNJIAN_RECENT_PREVIEW");
            Directory.CreateDirectory(Path.Combine(output, "frames"));
            var client = GetComponent<RiichiClient>();
            client.SessionPreviewOnly = true;
            client.BeginLobbyValidation("recent-opponents-preview");
            lobby = client.Lobby;
            lobby.ReviewRecentText = (value, font) => {
                if (!string.IsNullOrEmpty(value)) recentText.Add((font, value));
            };
            GetComponent<ResourceRoomCoordinator>().enabled = false;
            GetComponent<CharacterPackService>().StopAllCoroutines();
            GetComponent<WardrobePackService>().StopAllCoroutines();
            AudioListener.volume = 0;

            var tasks = new Stack<IEnumerator>();
            tasks.Push(Run());
            while (tasks.Count > 0) {
                object next;
                try {
                    var task = tasks.Peek();
                    if (!task.MoveNext()) { tasks.Pop(); continue; }
                    next = task.Current;
                    if (next is IEnumerator nested) { tasks.Push(nested); continue; }
                } catch (Exception e) {
                    File.WriteAllText(Path.Combine(output, "failed.txt"), e.ToString());
                    File.WriteAllText(Path.Combine(output, "partial.json"), JsonUtility.ToJson(report, true));
                    Debug.LogException(e);
                    EditorApplication.Exit(1);
                    yield break;
                }
                yield return next;
            }
            File.WriteAllText(Path.Combine(output, "report.json"), JsonUtility.ToJson(report, true));
            EditorApplication.Exit(0);
        }

        IEnumerator Run() {
            game = EditorWindow.GetWindow(Type.GetType("UnityEditor.GameView,UnityEditor"));
            bool wide = SessionState.GetBool("RecentOpponentsReviewWide", false) || Environment.GetCommandLineArgs().Contains("-recentWide");
            game.GetType().GetMethod("SetCustomResolution", Private).Invoke(game, new object[] { new Vector2(1600, wide ? 720 : 900), "Recent opponents" });
            yield return Wait(70);
            report.width = Screen.width;
            report.height = Screen.height;
            Check(Mathf.Abs(report.width / (float)report.height - (wide ? 20f / 9 : 16f / 9)) < .01f, "Expected Game View aspect ratio");
            string initialPrefs = PlayerPrefs.GetString(PrefKey, "");
            CheckTimeCaptions();
            PlayerRecord.Replace(new PlayerRecordData { playerId = "100000000" });
            Check(!new RequestBody { op = "state" }.ToWireJson().Contains("\"publicCard\""), "State poll wire JSON has no card");
            Check(new RequestBody { op = "profile", publicCard = PublicOpponentCard.FromLocal() }.ToWireJson().Contains("\"playerId\":\"100000000\""),
                "Profile wire JSON publishes the persistent local ID");

            // Seed rows first so the transition shows a filled list, as in the reference.
            // A separate room keeps the fixture room's match cursor untouched for the checks below.
            for (int i = 1; i <= 6; i++) {
                var seed = Final(i, Card(200 + i));
                seed.audioRoom = "recent-transition";
                RecentOpponents.Record(seed);
            }
            string firstRow = RecentOpponents.Players[0].card.playerId;
            yield return Transition("enter", "bottom1", 30, frame => {
                if (frame == 0) Check(lobby.Page == LobbyController.ScreenPage.Friends, "Bottom tab opens the recent-opponents page");
                if (frame == 6) Check(FriendAlpha == 0 && lobby.ValidationTarget("recent-view-" + firstRow).width == 0,
                    "Enter: lobby plays its out tweens before the page appears");
                if (frame == 13) Check(FriendAlpha > 0 && FriendAlpha < 1, "Enter: page is fading in");
                if (frame == 30) Check(FriendAlpha == 1 && lobby.ValidationTarget("recent-view-" + firstRow).width > 0,
                    "Enter: page fully shown and interactive");
            }, 3, 6, 9, 12, 14, 17, 24);
            yield return Transition("exit", "back", 36, frame => {
                if (frame == 5) Check(lobby.Page == LobbyController.ScreenPage.Friends, "Exit: page fades out before the lobby returns");
                if (frame == 36) Check(lobby.Page == LobbyController.ScreenPage.Home, "Exit: lobby is back");
            }, 3, 8, 12, 15, 20, 28);
            foreach (var row in RecentOpponents.Players.ToArray()) RecentOpponents.Delete(row);
            yield return Wait(20);
            yield return Press("bottom1");
            yield return new WaitForSeconds(.5f);
            Check(lobby.Page == LobbyController.ScreenPage.Friends && RecentOpponents.Players.Count == 0, "Bottom tab opens the empty recent-opponents page");
            yield return Capture("01-empty", 12);

            // The last record has the primary preview card. The oldest of 121 is discarded.
            for (int i = 1; i <= 121; i++) RecentOpponents.Record(Final(i, Card(i)));
            string newest = Card(121).playerId, oldest = Card(2).playerId;
            Check(RecentOpponents.Players.Count == 120 && RecentOpponents.Players[0].card.playerId == newest &&
                RecentOpponents.Players[119].card.playerId == oldest, "120 most recent unique opponents in order");
            var repeated = Final(121, Card(121));
            RecentOpponents.Record(repeated);
            Check(RecentOpponents.Players[0].matches == 1, "Duplicate final result does not increment a match");
            long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            RecentOpponents.Players[0].lastPlayed = now - 7 * 86400;
            RecentOpponents.Players[1].lastPlayed = now - 30 * 86400;
            yield return Wait();
            Check(lobby.ValidationTarget("recent-view-" + oldest).width == 0, "Distant rows are outside the initial draw range");
            yield return Capture("02-full", 15);

            var scroll = Field<NativeScroll>("friendScroll");
            // GameView.SendEvent never reaches the game's OnGUI, so set the shared
            // NativeScroll offset directly; its wheel/drag input was verified in R9.
            scroll.Offset = 186 * 3;
            yield return Wait();
            Check(Mathf.Abs(scroll.Offset - 186 * 3) < .5f, "List keeps a mid-list scroll offset");
            scroll.Offset = 1e6f;
            yield return Wait();
            Check(Mathf.Abs(scroll.Offset - (120 * 186 - 730.75f)) < .5f, "NativeScroll reaches and clamps at the end");
            Check(lobby.ValidationTarget("recent-view-" + newest).width == 0 &&
                lobby.ValidationTarget("recent-view-" + oldest).width > 0, "Only the bottom rows are interactive after scrolling");
            yield return Capture("03-bottom", 13);
            float bottom = scroll.Offset;
            yield return Press("recent-view-" + oldest);
            yield return Wait(26);
            lobby.Back();
            yield return Wait(26);
            Check(lobby.Modal == "" && Mathf.Abs(scroll.Offset - bottom) < .1f, "Back restores the original scroll position");
            scroll.Offset = -1e6f;
            yield return Wait();
            Check(scroll.Offset == 0, "NativeScroll returns to the first row");

            yield return Press("recent-view-" + newest);
            yield return Wait(25);
            Check(lobby.Modal == "playerinfo" && Field<RecentOpponent>("infoOpponent").card.playerId == newest, "Viewing a row opens its own snapshot");
            Check(lobby.ValidationTarget("infoTitles").width == 0 && lobby.ValidationTarget("infoRename").width == 0 &&
                lobby.ValidationTarget("infoFeaturedHelp").width == 0, "Friend card only exposes read-only profile controls");
            yield return Capture("04-card-four-ranked", 14);
            yield return Press("infoPlayers3");
            yield return Press("infoTab1");
            Check(Field<int>("infoPlayers") == 3 && Field<int>("infoTab") == 1, "Three-player friend mode is selected");
            yield return Capture("05-card-three-friend", 13);
            yield return Press("infoTab2");
            Check(Field<int>("infoTab") == 2, "Event tab is selected");
            yield return Capture("06-card-three-event", 13);
            yield return Press("infoTrendLess");
            yield return Press("infoTrendLess");
            yield return Press("infoTrendMore");
            yield return Press("infoTab0");
            yield return Press("infoRank");
            Check(Field<string>("infoDialog") == "rank", "Rank guide opens for the opponent");
            lobby.Back();
            yield return Wait();
            Check(lobby.Modal == "playerinfo" && Field<string>("infoDialog") == "", "Rank guide closes before the card");
            Check(lobby.ValidationTarget("infoRemarkHelp").width == 0, "Friend card has no report button");

            yield return Press("infoRemark");
            yield return Wait(20);
            var edit = Field<GUIStyle>("recentRemarkInput");
            Check(new[] { edit.normal, edit.hover, edit.active, edit.focused, edit.onNormal, edit.onHover, edit.onActive, edit.onFocused }
                .All(state => state.background == null && (state.scaledBackgrounds?.Length ?? 0) == 0),
                "Remark TextField has no background in any style state");
            yield return Capture("07-remark-empty", 15);
            Set("remarkText", "一二三四五六七八");
            yield return Press("infoRemarkSave");
            Check(Field<string>("infoDialog") == "remark" && Field<string>("remarkError").Length > 0, "Eight characters are rejected");
            Set("remarkText", "周末牌友");
            Set("remarkError", "");
            yield return Capture("08-remark-entry", 12);
            yield return Press("infoRemarkSave");
            yield return Press("infoRemark");
            Check(Field<string>("remarkText") == "周末牌友", "Reopening the dialog in the same card shows the saved remark");
            yield return Press("infoRemarkCancel");
            lobby.Back();
            yield return Wait(25);
            Check(RecentOpponents.Players[0].DisplayName == "周末牌友", "Saved remark replaces the list name");
            yield return Capture("09-list-remark", 14);

            RecentOpponents.Record(Final(122, Card(121)));
            Check(RecentOpponents.Players[0].remark == "周末牌友" && RecentOpponents.Players[0].matches == 2, "A newer match updates the record and retains the remark");
            yield return Press("recent-view-" + newest);
            yield return Press("infoRemark");
            yield return Press("infoRemarkClear");
            yield return Press("infoRemarkSave");
            lobby.Back();
            yield return Wait(25);
            Check(RecentOpponents.Players[0].DisplayName == Card(121).name, "Clearing a remark restores the nickname");
            yield return Press("recent-delete-" + newest);
            yield return Press("recent-delete-cancel");
            yield return Wait(25);
            Check(RecentOpponents.Players.Count == 120, "Cancel leaves the opponent in the list");
            yield return Press("recent-delete-" + newest);
            yield return Capture("10-delete-confirm", 14);
            yield return Press("recent-delete-confirm");
            yield return Wait(25);
            RecentOpponents.Record(Final(122, Card(121)));
            Check(RecentOpponents.Players.Count == 119 && RecentOpponents.Players.All(p => p.card.playerId != newest), "Deletion survives a repeat of the same final result");
            Check(PlayerPrefs.GetString(PrefKey, "") == initialPrefs, "PreviewOnly never changes the isolated stored preference");
            yield return Capture("11-deleted", 12);
            CheckGlyphs();
            yield return Press("back");
            yield return new WaitForSeconds(.5f);
            Check(lobby.Page == LobbyController.ScreenPage.Home, "Return button goes back to the lobby");
            lobby.OpenPlayerInfo();
            yield return Wait(20);
            Check(lobby.ValidationTarget("infoTitles").width > 0 && lobby.ValidationTarget("infoRename").width > 0 &&
                lobby.ValidationTarget("infoFeaturedHelp").width > 0, "Own profile keeps title, nickname and featured-hand controls");
        }

        void CheckTimeCaptions() {
            var format = typeof(LobbyController).GetMethod("FriendTime", BindingFlags.Static | BindingFlags.NonPublic);
            var font = Resources.Load<Font>("Majsoul/Font/game");
            const long now = 2000000000;
            var cases = new (long seconds, string text)[] {
                (-1, "刚刚"), (59, "刚刚"), (60, "1分钟前"), (3599, "59分钟前"),
                (3600, "1小时前"), (86399, "23小时前"), (86400, "1天前"),
                (7 * 86400 - 1, "6天前"), (7 * 86400, "1星期前"), (14 * 86400, "2星期前"),
                (21 * 86400, "3星期前"), (28 * 86400, "4星期前"), (30 * 86400 - 1, "4星期前"),
                (30 * 86400, "1个月前")
            };
            foreach (var item in cases) {
                string value = (string)format.Invoke(null, new object[] { now - item.seconds, now });
                Check(value == item.text + "\n对战", "Time caption: " + item.seconds + " s → " + item.text);
                CheckCaptionGlyphs(font, value);
            }
        }

        void CheckGlyphs() {
            var brush = Resources.Load<Font>("Majsoul/Characters/Fonts/fengyucumaokai");
            var body = Resources.Load<Font>("Majsoul/Font/game");
            var detail = Resources.Load<Font>("Majsoul/RecentOpponents/fzzzhongk");
            string[] brushCaptions = { "好友", "最近对战 0/120", "最近对战 120/120", "查看", "刪除", "刪除對戰記錄",
                "設置備註", "確認", "取消", "段位場", "友人場", "活動場", "精選和牌", "風格屬性", "高光時刻", "最近走勢" };
            string[] bodyCaptions = { "暂无最近对战玩家", "二阶堂的牌友", "周末牌友", "一二三四五六七八",
                "無備註（最多7個字）", "1星期前\n对战", "1个月前\n对战" };
            string[] detailCaptions = { "暂无记录，请加油", "當前備註為：", "當前備註為：周末牌友", "備註最多 7 個字",
                "如有直播或公開遊戲畫面需要，請注意保護隱私資訊", "從最近對戰列表刪除「二阶堂的牌友」？",
                "攻", "防", "速", "運", "1位", "2位", "3位", "4位", "最近10戰", "最近20戰", "最近50戰", "1280/3200" };
            foreach (var (font, captions) in new[] { (brush, brushCaptions), (body, bodyCaptions), (detail, detailCaptions) })
                foreach (string caption in captions)
                    Check(recentText.Contains((font, caption)), "Caption uses its expected font: " + caption);

            // Catalog entries with art draw their own baked lettering.
            foreach (var title in PlayerTitles.All.Where(title => string.IsNullOrEmpty(title.resource) ||
                Resources.Load<Texture2D>("Majsoul/Profile/" + title.resource) == null))
                recentText.Add((body, title.name));
            foreach (var font in new[] { brush, body, detail }) recentText.Add((font, "0123456789/ "));
            recentText.Add((detail, "."));
            foreach (var (font, value) in recentText) CheckCaptionGlyphs(font, value);
            Check(true, "All glyphs are present in the assigned fonts for " + recentText.Count + " distinct captions");
        }

        static void CheckCaptionGlyphs(Font font, string value) {
            if (string.IsNullOrEmpty(value)) return;
            if (font == null) throw new InvalidOperationException("No assigned font for: " + value);
            foreach (char ch in value)
                if (ch != '\n' && ch != '\r' && !font.HasCharacter(ch))
                    throw new InvalidOperationException($"{font.name} lacks U+{(int)ch:X4} ({ch}) in {value}");
        }

        static RoomView Final(int seq, PublicOpponentCard card) => new RoomView {
            phase = "result", audioRoom = FixtureRoom, matchSeq = seq,
            result = new ResultView { matchOver = true, recentOpponents = new[] { card } }
        };

        static PublicOpponentCard Card(int i) {
            string[] names = { "南风", "云中旅人", "一叶", "无言", "秋庭", "青岚", "时雨" };
            string[] characters = { "yiji", "erjietang", "jianai", "qianzhi" };
            int[] skins = { 400101, 400201, 400301, 400401 };
            int index = i % characters.Length;
            string[] titles = { "traveler", "quejie", "quesheng", "firstYakuman" };
            return new PublicOpponentCard {
                schema = 1, playerId = (100000000 + i).ToString(), name = i == 121 ? "二阶堂的牌友" : names[i % names.Length] + i,
                character = characters[index], skin = skins[index], titleId = titles[index],
                headFrame = i == 121 ? "headframe_catear3" : "headframe_default",
                rank4 = new RankState(i == 121 ? 10 : i % 17, 1280), rank3 = new RankState(i % 13, 430),
                modes = new[] { "ranked", "friend", "competition" }.SelectMany((category, mode) =>
                    new[] { 3, 4 }.Select(n => new PublicOpponentMode {
                        category = category, n = n,
                        totals = new ModeTotals { hands = 240, wins = 60 + 3 * mode, dealIns = 13 + mode, tsumo = 22, riichi = 44, ura = 8, winPoints = 400000, winTurns = 460 },
                        highlights = new HighlightCounts { yakuman = 1 + mode, baiman = 3 },
                        best = mode == 2 ? null : new BestHand { tile = "z7", tiles = new[] { "p2", "p2", "p2", "p3", "p3", "p3", "p4", "p4", "p4", "z6", "z6", "z6", "z7" }, limit = "役满" },
                        places = Enumerable.Range(0, 50).Select(j => 1 + ((j * j + j / 3 + mode + i) % n)).ToArray()
                    })).ToArray()
            };
        }
    }
}
