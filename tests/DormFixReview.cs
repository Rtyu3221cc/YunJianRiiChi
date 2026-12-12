using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Editor preview for the 2026-12-04 dorm fixes: download prompt buttons, dorm "using" lantern
// and glow, skin-name font in the role panel, and the player-info portrait seam.
// Usage: set YUNJIAN_DORMFIX_PREVIEW to an output folder and YUNJIAN_DORMFIX_SIZE to "WxH",
// then run -executeMethod YunJian.Riichi.Editor.DormFixReview.Run.
namespace YunJian.Riichi.Editor {
    [InitializeOnLoad] public static class DormFixReview {
        const string Key = "DormFixReview";
        static DormFixReview() {
            EditorApplication.update += () => {
                if (!EditorApplication.isPlaying || EditorApplication.isCompiling || !SessionState.GetBool(Key, false)) return;
                SessionState.SetBool(Key, false);
                UnityEngine.Object.FindAnyObjectByType<RiichiClient>().gameObject.AddComponent<DormFixCapture>();
            };
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Bootstrap() {
            if (!SessionState.GetBool(Key, false)) return;
            PlayerRecord.PreviewOnly = true;
            CharacterRoster.PreviewOnly = true;
            CharacterPackService.RespectPreviewAvailability = true;
            string output = Environment.GetEnvironmentVariable("YUNJIAN_DORMFIX_PREVIEW");
            CharacterPackService.RootOverride = Path.Combine(output, "unused-characters");
            WardrobePackService.RootOverride = Path.Combine(output, "unused-wardrobes");
        }

        public static void Run() {
            PlayerSettings.companyName = "YunJianReview";
            PlayerSettings.productName = "DormFixReview";
            EditorSceneManager.OpenScene("Assets/Scenes/Table.unity");
            SessionState.SetBool(Key, true);
            EditorApplication.isPlaying = true;
        }
    }

    public sealed class DormFixCapture : MonoBehaviour {
        const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        [Serializable] sealed class Report {
            public int width, height, checks;
            public List<string> passed = new List<string>();
        }
        readonly Report report = new Report();
        LobbyController lobby;
        string output;

        // YUNJIAN_DORMFIX_SOFT=1 records failures instead of stopping (used for the "before" baseline).
        static readonly bool Soft = Environment.GetEnvironmentVariable("YUNJIAN_DORMFIX_SOFT") == "1";
        void Check(bool condition, string label) {
            if (!condition && Soft) { report.passed.Add("FAILED: " + label); return; }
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
        IEnumerator Shot(string name) {
            yield return Wait(8);
            yield return new WaitForEndOfFrame();
            var tex = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(output, name + ".png"), tex.EncodeToPNG());
            Destroy(tex);
        }

        IEnumerator Start() {
            output = Environment.GetEnvironmentVariable("YUNJIAN_DORMFIX_PREVIEW");
            Directory.CreateDirectory(output);
            var client = GetComponent<RiichiClient>();
            client.SessionPreviewOnly = true;
            client.BeginLobbyValidation("dorm-fix-preview");
            lobby = client.Lobby;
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
            var game = EditorWindow.GetWindow(Type.GetType("UnityEditor.GameView,UnityEditor"));
            string[] size = (Environment.GetEnvironmentVariable("YUNJIAN_DORMFIX_SIZE") ?? "1600x900").Split('x');
            game.GetType().GetMethod("SetCustomResolution", Private).Invoke(game, new object[] { new Vector2(int.Parse(size[0]), int.Parse(size[1])), "Dorm fix" });
            yield return Wait(70);
            report.width = Screen.width;
            report.height = Screen.height;

            // 1. Enter the dorm with the second built-in character in battle.
            var battle = CharacterRoster.Find("erjietang");
            CharacterRoster.Use(battle.key, battle.defaultSkin);
            CharacterRoster.Dorm = CharacterRoster.Find("yiji");
            Check(CharacterRoster.Active.character == "erjietang", "Battle character set to erjietang");
            lobby.OpenDorm();
            yield return new WaitForSeconds(1.2f);
            Check(CharacterRoster.Dorm.key == "erjietang", "Dorm opens on the battle character");
            yield return Shot("01-dorm-enter");

            // 2. Browse another character: glow follows, lantern stays on the battle card.
            yield return Press("dorm-character-yiji");
            yield return new WaitForSeconds(.6f);
            Check(CharacterRoster.Dorm.key == "yiji" && CharacterRoster.Active.character == "erjietang", "Browsing does not change the battle character");
            yield return Shot("02-dorm-browse-other");

            // 3. A not-downloaded card opens the prompt with only cancel and download.
            var missing = CharacterRoster.Ordered(false).First(r => !CharacterRoster.Available(r.key));
            yield return Press("dorm-character-" + missing.key);
            yield return new WaitForSeconds(.4f);
            var ui = CharacterResourceUi.Current;
            Check(ui.ModalOpen, "Download prompt opens for " + missing.key);
            Check(ui.Targets.ContainsKey("resource-prompt-download") && ui.Targets.ContainsKey("resource-prompt-cancel"), "Prompt shows cancel and download");
            Check(ui.Targets.Keys.Count(key => key.StartsWith("resource-prompt-", StringComparison.Ordinal)) == 2, "Prompt has exactly two buttons");
            if (ui.Targets.TryGetValue("resource-prompt-download", out var download) && ui.Targets.TryGetValue("resource-prompt-cancel", out var cancel))
                Check(Mathf.Abs((cancel.center.x + download.center.x) / 2 - Screen.width / 2f) < 4, "Two prompt buttons are centred");
            yield return Shot("03-download-prompt");
            ui.ReviewPress = "resource-prompt-cancel";
            yield return new WaitForSeconds(.4f);
            Check(!ui.ModalOpen, "Cancel closes the prompt");

            // 4. Role selection panel: skin name under the character name.
            lobby.OpenRoleSelection();
            yield return new WaitForSeconds(1.2f);
            yield return Shot("04-role-selection");
            // Every skin label in the brush font must fit the 357-unit line without wrapping.
            var nameStyle = (GUIStyle)typeof(LobbyController).GetMethod("CharacterNameText", Private).Invoke(lobby, new object[] { 28, TextAnchor.MiddleCenter });
            var widths = new List<string>();
            float widest = 0; string widestText = "";
            foreach (var role in CharacterRoster.All) foreach (var s in role.skins) {
                string label = s.id == role.defaultSkin ? s.description.Split('\n')[0] : s.name;
                nameStyle.fontSize = 28; nameStyle.wordWrap = false;
                float w = nameStyle.CalcSize(new GUIContent(label)).x;
                // Same fit rule as DrawActiveRoster: shrink a label that would not fit one line.
                if (w > 357) { nameStyle.fontSize = Mathf.FloorToInt(28 * 357 / w); w = nameStyle.CalcSize(new GUIContent(label)).x; }
                if (w > widest) { widest = w; widestText = label; }
                if (w > 357) widths.Add(label + "=" + w.ToString("0.0"));
            }
            File.WriteAllText(Path.Combine(output, "skin-label-widths.txt"), "widest " + widestText + " " + widest.ToString("0.0") + "\n" + string.Join("\n", widths));
            Check(widths.Count == 0, "All skin labels fit 357 units in the brush font (" + widths.Count + " too wide)");

            // 5. Player info portrait.
            typeof(LobbyController).GetMethod("CloseRoleSelection", Private).Invoke(lobby, null);
            yield return new WaitForSeconds(.8f);
            lobby.OpenPlayerInfo();
            yield return new WaitForSeconds(1.5f);
            yield return Shot("05-player-info");

            // 6. Same page with the other built-in character (brighter art reaches the corners).
            lobby.CloseModal();
            yield return new WaitForSeconds(.6f);
            var yiji = CharacterRoster.Find("yiji");
            CharacterRoster.Use(yiji.key, yiji.defaultSkin);
            lobby.OpenPlayerInfo();
            yield return new WaitForSeconds(1.5f);
            yield return Shot("06-player-info-yiji");

            // 7. Wardrobe lists put each category's default item first (2026-12-04 round 2).
            lobby.CloseModal();
            yield return new WaitForSeconds(.6f);
            foreach (var category in new[] { "callout", "winEffect" }) {
                lobby.PreviewWardrobe(category);
                yield return new WaitForSeconds(1.2f);
                yield return Shot("07-wardrobe-" + category);
            }
        }
    }
}
