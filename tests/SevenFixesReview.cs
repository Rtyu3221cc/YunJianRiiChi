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
    [InitializeOnLoad] public static class SevenFixesReview {
        const string Session = "SevenFixesDec04";
        static SevenFixesReview() {
            EditorApplication.update += () => {
                if (!EditorApplication.isPlaying || EditorApplication.isCompiling || !SessionState.GetBool(Session, false)) return;
                SessionState.SetBool(Session, false);
                UnityEngine.Object.FindAnyObjectByType<RiichiClient>().gameObject.AddComponent<SevenFixesDec04Capture>();
            };
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Bootstrap() {
            if (!SessionState.GetBool(Session, false)) return;
            PlayerRecord.PreviewOnly = true;
            CharacterRoster.PreviewOnly = true;
            CharacterPackService.RespectPreviewAvailability = true;
            string output = Environment.GetEnvironmentVariable("YUNJIAN_SEVEN_FIXES_PREVIEW");
            CharacterPackService.RootOverride = Path.Combine(output, "empty-characters");
            WardrobePackService.RootOverride = Path.Combine(output, "empty-wardrobes");
        }

        public static void Run() {
            string output = Environment.GetEnvironmentVariable("YUNJIAN_SEVEN_FIXES_PREVIEW");
            if (string.IsNullOrEmpty(output)) throw new InvalidOperationException("Set YUNJIAN_SEVEN_FIXES_PREVIEW.");
            Directory.CreateDirectory(output);
            PlayerSettings.companyName = "YunJianReview";
            PlayerSettings.productName = "SevenFixesDec04";
            EditorSceneManager.OpenScene("Assets/Scenes/Table.unity");
            SessionState.SetBool(Session, true);
            EditorApplication.isPlaying = true;
        }
    }

    public sealed class SevenFixesDec04Capture : MonoBehaviour {
        [Serializable] sealed class Report {
            public int width, height;
            public List<string> checks = new List<string>();
            public List<string> screenshots = new List<string>();
        }

        readonly Report report = new Report();
        readonly Queue<RoomReply> autoReplies = new Queue<RoomReply>();
        readonly List<RequestBody> autoRequests = new List<RequestBody>();
        string output;
        RiichiClient client;
        TableRenderer table;
        ResourceRoomCoordinator resources;

        void Check(bool condition, string label) {
            if (!condition) throw new InvalidOperationException(label);
            report.checks.Add(label);
        }

        static IEnumerator Wait(int frames = 8) {
            for (int frame = 0; frame < frames; frame++) yield return null;
        }

        IEnumerator Shot(string name) {
            yield return Wait();
            yield return new WaitForEndOfFrame();
            var image = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(output, name + ".png"), image.EncodeToPNG());
            Destroy(image);
            report.screenshots.Add(name + ".png");
        }

        IEnumerator Start() {
            output = Environment.GetEnvironmentVariable("YUNJIAN_SEVEN_FIXES_PREVIEW");
            client = GetComponent<RiichiClient>();
            table = GetComponent<TableRenderer>();
            resources = GetComponent<ResourceRoomCoordinator>();
            resources.ReviewDisplayOnly = true;
            client.SessionPreviewOnly = true;
            client.BeginLobbyValidation("seven-fixes-preview");
            AudioListener.volume = 0;
            var stack = new Stack<IEnumerator>();
            stack.Push(Run());
            while (stack.Count > 0) {
                object next;
                try {
                    var task = stack.Peek();
                    if (!task.MoveNext()) { stack.Pop(); continue; }
                    next = task.Current;
                    if (next is IEnumerator nested) { stack.Push(nested); continue; }
                } catch (Exception error) {
                    File.WriteAllText(Path.Combine(output, "failed.txt"), error.ToString());
                    File.WriteAllText(Path.Combine(output, "report.json"), JsonUtility.ToJson(report, true));
                    Debug.LogException(error);
                    EditorApplication.Exit(1);
                    yield break;
                }
                yield return next;
            }
            File.WriteAllText(Path.Combine(output, "report.json"), JsonUtility.ToJson(report, true));
            EditorApplication.Exit(0);
        }

        static RoomView Table(int count, int you) {
            var view = DressPreviewStates.Base("rotating-table", new WardrobeLoadout(), "yiji", 400101, "旅人C");
            view.n = count;
            view.you = you;
            view.host = you == 0;
            view.turn = 2;
            view.players = view.players.Take(count).ToArray();
            view.hand = new[] { "m1", "m9", "m9", "p2", "p3", "p4", "s2", "s3", "s4", "z5", "z5", "z7", "z7" };
            var names = new[] { "旅人C", "测试干员", "AI · 1", "AI · 2" };
            var rivers = new[] {
                new[] { "z1", "m9", "p1", "s8", "z6", "m1" },
                new[] { "z3", "p9", "s1", "p7", "z5", "p2", "s9" },
                new[] { "z4", "m1", "s2", "p8", "z7", "s3" },
                new[] { "z2", "s7", "p1", "m8", "z6", "s3", "p7" }
            };
            for (int seat = 0; seat < count; seat++) {
                var player = view.players[seat];
                player.name = names[seat];
                player.bot = seat >= 2 && seat != you;
                player.wardrobe = new WardrobeLoadout { headFrame = "headframe_default" };
                player.score = (count == 3 ? 35000 : 25000) + seat * 1000;
                player.river = rivers[seat].Select(face => new RiverTile { tile = face }).ToArray();
                player.riichi = seat == 0 ? 1 : 0;
                if (seat == 0) player.river[3].riichi = true;
                if (seat == 1) { player.character = "erjietang"; player.skin = 400201; }
                if (seat == 2) { player.melds = new[] { "p555-" }; player.count = 10; }
                player.nuki = count == 3 ? (seat == 1 ? 2 : 1) : 0;
            }
            if (you == 2) view.hand = view.hand.Take(10).ToArray();
            return view;
        }

        IEnumerator View(int count, int you, int[] slots) {
            var view = Table(count, you);
            client.DesignPreviewSessionTable(view);
            string test = count + "p-you" + you;
            yield return Shot(test);
            var viewport = TableViewport.Fit(Screen.width, Screen.height, Screen.safeArea, true);
            Vector2[] avatarCenters = {
                new Vector2(viewport.Width * .26f + 31, viewport.Height * .83f - 73),
                new Vector2(viewport.Width - 101, viewport.Height * .52f + 31),
                new Vector2(viewport.Width * .676f + 31, 57),
                new Vector2(95, viewport.Height * .265f + 31)
            };
            int[] yaw = { 0, -90, 180, 90 };
            Transform hub = GameObject.Find("Score hub").transform;
            Check(hub.Cast<Transform>().Count(t => t.name.StartsWith("Hub seat ", StringComparison.Ordinal)) == count,
                test + " score hub has only the occupied sides");
            Check(client.ReviewHudRows.Count == count && table.ValidationHandCount == view.hand.Length, test + " avatars and local hand");
            // Compare yaws relative to the viewer's own seat: tiles and hub carry their own
            // base rotation, so absolute world yaw is not 0 for the bottom side.
            var selfRiver = table.FindDiscard(you, view.players[you].river[0].tile, 1);
            var selfHub = hub.Find("Hub seat " + view.players[you].wind);
            var selfNorth = count == 3 ? table.NorthTarget(you, 1) : null;
            Check(selfRiver != null && selfHub != null && (count == 4 || selfNorth != null), test + " own river, hub side and North found");
            for (int seat = 0; seat < count; seat++) {
                int slot = slots[seat];
                var player = view.players[seat];
                var river = table.FindDiscard(seat, player.river[0].tile, 1);
                var side = hub.Find("Hub seat " + player.wind);
                report.checks.Add("info: " + test + " yaw seat " + seat + ": river " + (river != null ? river.eulerAngles.y.ToString("0.0") : "-") +
                    " hub " + (side != null ? side.eulerAngles.y.ToString("0.0") : "-"));
                Check(river != null && Mathf.Abs(Mathf.DeltaAngle(river.eulerAngles.y - selfRiver.eulerAngles.y, yaw[slot])) < 3f, test + " river " + seat); // discards carry a small placement jitter
                Check(Vector2.Distance(client.ReviewHudRows.Single(row => row.seat == seat).frame.center, avatarCenters[slot]) < .05f,
                    test + " avatar " + seat);
                Check(side != null && Mathf.Abs(Mathf.DeltaAngle(side.eulerAngles.y - selfHub.eulerAngles.y, yaw[slot])) < .05f,
                    test + " score hub " + seat);
                if (count == 3) {
                    var north = table.NorthTarget(seat, 1);
                    Check(north != null && Mathf.Abs(Mathf.DeltaAngle(north.eulerAngles.y - selfNorth.eulerAngles.y, yaw[slot])) < .05f, test + " extracted North " + seat);
                }
            }
            Check(table.StickTarget(0) != null && table.MeldTarget(2) != null, test + " riichi stick and meld");
        }

        IEnumerator HoldAutoPlay(RequestBody request, Action<RoomReply> done) {
            autoRequests.Add(request);
            while (autoReplies.Count == 0) yield return null;
            done(autoReplies.Dequeue());
        }

        RoomReply AutoReply(bool enabled, int version) {
            var view = Table(3, 1);
            view.version = version;
            view.players[view.you].auto = enabled;
            return new RoomReply { ok = true, state = view };
        }

        IEnumerator AutoPlay() {
            var view = Table(3, 1);
            client.DesignPreviewSessionTable(view);
            client.ValidationAutoPlayTransport = HoldAutoPlay;
            int stale = client.ValidationStatePollRevision;
            client.ValidationHandBusy(true, true);
            client.ValidationToggleAutoPlay();
            Check(client.AutoPlaying, "A guest's toggle updates immediately during a state poll");
            yield return Wait();
            Check(autoRequests.Count == 1 && autoRequests[0].op == "autoPlay" && autoRequests[0].enabled && client.Busy,
                "The autoPlay request reaches its transport while the state poll is still held");
            autoReplies.Enqueue(AutoReply(true, 1));
            yield return Wait();
            Check(client.State.players[1].auto && client.AutoPlaying, "A successful toggle applies the authoritative state");
            Check(!client.ValidationStatePollCurrent(stale), "The poll started before autoPlay cannot apply its old reply");
            client.ValidationHandBusy(false);

            client.ValidationHandBusy(true);
            client.ValidationToggleAutoPlay();
            Check(!client.AutoPlaying, "Queued take-back updates the toggle immediately");
            yield return Wait();
            Check(autoRequests.Count == 1, "No autoPlay request overlaps an outstanding gameplay command");
            client.ValidationHandBusy(false);
            yield return Wait();
            Check(autoRequests.Count == 2 && !autoRequests[1].enabled, "Queued take-back dispatches when the command ends");
            autoReplies.Enqueue(AutoReply(false, 2));
            yield return Wait();
            Check(!client.Busy && !client.AutoPlaying, "Take-back is confirmed and the client releases its command lock");

            client.ValidationHandBusy(true, true);
            client.ValidationToggleAutoPlay();
            yield return Wait();
            Check(autoRequests.Count == 3 && client.AutoPlaying, "A subsequent guest toggle is still delivered");
            autoReplies.Enqueue(new RoomReply { error = "Review rejection" });
            yield return Wait();
            Check(!client.AutoPlaying && !client.State.players[1].auto, "Rejected request restores the last confirmed state");
            client.ValidationHandBusy(false);
            client.ValidationAutoPlayTransport = null;
            client.Lobby.CloseModal();
        }

        static Rect ToDesign(Rect screen) {
            float scale = Mathf.Min(Screen.width / 1920f, Screen.height / 1080f);
            var offset = new Vector2((Screen.width - 1920 * scale) / 2, (Screen.height - 1080 * scale) / 2);
            return new Rect((screen.position - offset) / scale, screen.size / scale);
        }

        void ButtonRect(string id, float x, float y) {
            var actual = ToDesign(resources.Targets[id]);
            Check(Vector2.Distance(actual.position, new Vector2(x, y)) < .05f &&
                Vector2.Distance(actual.size, new Vector2(320, 72)) < .05f, id + " position and dimensions");
        }

        IEnumerator Preparation() {
            var character = CharacterRoster.Find("shecan");
            var pack = CharacterPackService.Find(character.key);
            var setup = Table(3, 0);
            setup.phase = "lobby";
            setup.resourceSetup = new ResourceSetupView {
                revision = 70,
                choices = new[] { new CharacterChoice(character.key, character.defaultSkin) },
                players = Array.Empty<ResourcePeerState>()
            };
            Check(pack.available && CharacterPackService.ContainsSkin(character.key, character.defaultSkin),
                "Yumeko is an available pack and its default skin is advertised");
            client.DesignPreviewSessionTable(setup);
            yield return Shot("resources-host-no-lan");
            Check(resources.ReviewPrimaryButton == "room-resource-lan", "LAN stays highlighted when no peer advertises it");
            ButtonRect("room-resource-lan", 440, 650);
            ButtonRect("room-resource-github", 800, 650);
            ButtonRect("room-resource-fallback", 1160, 650);
            ButtonRect("room-resource-cancel", 800, 752);

            setup.host = false;
            setup.you = 1;
            setup.resourcePeers = new[] { new ResourcePeer {
                seat = 0, address = "192.168.1.2", port = 8766, ticket = "preview", hashes = new[] { pack.sha256 }
            } };
            client.DesignPreviewSessionTable(setup);
            yield return Shot("resources-guest-lan");
            Check(resources.ReviewPrimaryButton == "room-resource-lan", "LAN is highlighted when advertised");
            ButtonRect("room-resource-lan", 440, 693);
            ButtonRect("room-resource-github", 800, 693);
            ButtonRect("room-resource-fallback", 1160, 693);
            Check(!resources.Targets.ContainsKey("room-resource-cancel"), "Guest preparation has no second row");

            setup.resourceSetup.choices = Array.Empty<CharacterChoice>();
            string outfit = WardrobeCatalog.Data.items.First(item => item.name.Contains("마")).name;
            resources.ReviewProgress(4, 9, outfit, false);
            yield return Shot("resources-guest-preload");
            Check(resources.PreparationPercent == 44, "Preload name is displayed on the guest progress panel");
        }

        IEnumerator Run() {
            var game = EditorWindow.GetWindow(Type.GetType("UnityEditor.GameView,UnityEditor"));
            string[] size = (Environment.GetEnvironmentVariable("YUNJIAN_SEVEN_FIXES_SIZE") ?? "1600x900").Split('x');
            var wanted = new Vector2(int.Parse(size[0]), int.Parse(size[1]));
            game.GetType().GetMethod("SetCustomResolution", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(game, new object[] { wanted, "Seven fixes" });
            yield return Wait(70);
            report.width = Screen.width;
            report.height = Screen.height;
            Check(Screen.width == wanted.x && Screen.height == wanted.y, "Game View has the requested size");

            yield return View(3, 0, new[] { 0, 1, 2 });
            yield return View(3, 1, new[] { 3, 0, 1 });
            yield return View(3, 2, new[] { 2, 3, 0 });
            yield return View(4, 1, new[] { 3, 0, 1, 2 });
            yield return AutoPlay();

            var font = Resources.Load<Font>("Majsoul/Font/resource-names");
            var labels = CharacterPackService.All.Select(pack => pack.name)
                .Concat(WardrobeCatalog.Data.items.Select(item => item.name))
                .Concat(WardrobePackService.All.Select(pack => pack.name));
            Check(font != null && labels.SelectMany(name => name).Distinct().All(font.HasCharacter),
                "The actual Unity font contains all catalog/pack name characters");
            yield return Preparation();
        }
    }
}

