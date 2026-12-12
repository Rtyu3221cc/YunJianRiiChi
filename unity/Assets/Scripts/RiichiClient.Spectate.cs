using System;
using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace YunJian.Riichi
{
    public partial class RiichiClient
    {
        RoomView spectatorState;
        string spectatorEndpoint, spectatorToken;
        long spectatorSeq;
        int spectatorSeat, spectatorRevision;
        float nextSpectatorPoll;
        const string SpectatorWaitPreference = "riichi.spectate.waits";
        const float SpectatorEnterDuration = .25f, SpectatorExitDuration = .15f;
        bool spectatorPolling, spectatorWaits, spectatorExiting, spectatorAwaitingSeat;
        float spectatorEntered, spectatorExitStarted;
        string spectatorExitNotice;
        GUIStyle spectatorWaitLabel;
        public bool IsSpectating => spectatorState != null;

#if UNITY_EDITOR
        bool reviewSpectatorFixture;
        public void ShowValidationSpectatorFixture(RoomView fixture){
            reviewSpectatorFixture=true;
            nextSpectatorPoll=float.PositiveInfinity;
            ApplySpectatorFrame(fixture,spectatorSeq+1);
        }
#endif

        internal void LobbySpectate(RoomListing room, Action<RoomReply> done)
        {
            StartCoroutine(SpectatorRequestAt(room.endpoint, new SpectatorRequest {
                op = "spectate", roomId = room.roomId, pin = room.pin, matchSeq = room.matchSeq,
                wantWaits = ReadSpectatorWaitPreference()
            }, done));
        }

        IEnumerator SpectatorRequestAt(string address, SpectatorRequest request, Action<RoomReply> done)
        {
            if (IsReplaying) yield break;
            if (!ValidEndpoint(address)) {
                done(new RoomReply { error = "无效的局域网地址" });
                yield break;
            }
            using (var web = new UnityWebRequest(address + "/api", "POST")) {
                web.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(JsonUtility.ToJson(request)));
                web.downloadHandler = new DownloadHandlerBuffer();
                web.SetRequestHeader("Content-Type", "application/json");
                web.timeout = 5;
                web.redirectLimit = 0;
                ReviewCountReplayNetwork();
                yield return web.SendWebRequest();
                if (IsReplaying) yield break;
                if (web.result != UnityWebRequest.Result.Success) {
                    done(new RoomReply { error = "无法连接房主", networkError = true });
                    yield break;
                }
                RoomReply reply;
                try { reply = RoomReply.Parse(web.downloadHandler.text); }
                catch (ArgumentException) { reply = null; }
                done(reply ?? new RoomReply { error = "房主响应无法解析" });
            }
        }

        internal void ReleaseSpectator(string address, string credential)
        {
            if (string.IsNullOrEmpty(credential)) return;
            StartCoroutine(SpectatorRequestAt(address,
                new SpectatorRequest { op = "spectatorLeave", spectatorToken = credential }, _ => {}));
        }

        internal void EnterSpectatorTable(string address, RoomReply reply)
        {
            if (IsReplaying) return;
            spectatorEndpoint = address;
            spectatorToken = reply.spectatorToken;
            spectatorSeat = reply.state.you;
            spectatorWaits = ReadSpectatorWaitPreference();
            spectatorEntered = TableUiClock;
            spectatorExiting = false;
            nextSpectatorPoll = Time.unscaledTime + 1;
            spectatorPolling = spectatorAwaitingSeat = false;
            page = "home";
            ApplySpectatorFrame(reply);
        }

        bool ReadSpectatorWaitPreference()
        {
#if UNITY_EDITOR
            if (validationSession) return reviewSpectatorWaits;
#endif
            return PlayerPrefs.GetInt(SpectatorWaitPreference, 0) != 0;
        }

        void ToggleSpectatorWaits()
        {
            spectatorWaits = !spectatorWaits;
#if UNITY_EDITOR
            if (validationSession) reviewSpectatorWaits = spectatorWaits;
            else
#endif
            {
                PlayerPrefs.SetInt(SpectatorWaitPreference, spectatorWaits ? 1 : 0);
                PlayerPrefs.Save();
            }
            RefreshSpectatorView();
        }

        void ChangeSpectatorSeat(int seat)
        {
            if (!IsSpectating || spectatorExiting || spectatorSeat == seat) return;
            CloseTableProfileMenu();
            spectatorSeat = seat;
            ApplySpectatorFrame(spectatorState.WithPublicPerspective(seat), spectatorSeq);
            spectatorAwaitingSeat = true;
            RefreshSpectatorView();
        }

        void RefreshSpectatorView()
        {
            // New input supersedes any old in-flight request. Its callback must
            // neither repaint the table nor unlock the newer request.
            spectatorRevision++;
            spectatorPolling = false;
            PollSpectator();
        }

        void ApplySpectatorFrame(RoomReply reply) => ApplySpectatorFrame(reply.state, reply.seq);

        void ApplySpectatorFrame(RoomView view, long seq)
        {
            var prior = spectatorState;
            bool seatChanged = prior == null || prior.you != view.you;
            bool handChanged = prior == null || prior.matchSeq != view.matchSeq || prior.handSeq != view.handSeq;
            bool changed = seatChanged || spectatorAwaitingSeat || seq != spectatorSeq;
            spectatorAwaitingSeat = false;
            spectatorState = view;
            spectatorSeq = seq;
            if (seatChanged || handChanged) ResetReadOnlyPresentation();
            if (view.phase == "result" && prior?.phase != "result") CloseTableProfileMenu();
            if (prior == null && view.players != null) {
                foreach (var player in view.players) {
                    if (player == null || !string.IsNullOrEmpty(player.avatar)) continue;
                    var skin = CharacterRoster.Skin(player.character, player.skin);
                    CharacterRoster.DisplayTexture("Skins/" + skin.id + "/smallhead", true);
                }
            }
            PresentReadOnlyTable(view, changed);
        }

        void ResetReadOnlyPresentation()
        {
            effects.Reset();
            voice.Reset();
            settlementAudio.Reset();
            gameAudio.ClearHandEffects();
            resultDisplay.Reset();
            GetComponent<CharacterVoicePlayback>()?.ResetRoom();
            table.Clear();
        }

        void PresentReadOnlyTable(RoomView view, bool changed, bool snapshot = false)
        {
            GetComponent<CharacterVoicePlayback>()?.Observe(view, snapshot);
            SettlementAudio.BindCharacters(view);
            voice.Observe(view);
            gameAudio.SetScene(view);
            if (changed) table.Render(view, snapshot);
            effects.Accept(view);
        }

        bool TickReadOnlyResult(RoomView view, bool silent = false)
        {
            if (view.phase == "result" && view.result != null && !effects.ShowWinPresentation) {
                if (!silent) {
                    resultDisplay.Observe(view);
                    settlementAudio.Tick(view, resultDisplay, true, gameAudio);
                    resultDisplay.TickReadOnly(view);
                }
                return true;
            }
            if (view.phase != "result") {
                settlementAudio.Reset();
                resultDisplay.Reset();
            }
            return false;
        }

        void ExitSpectatorTable(string notice = null)
        {
            if (spectatorExiting) return;
            spectatorExiting = true;
            spectatorExitStarted = TableUiClock;
            spectatorExitNotice = notice;
            ReleaseSpectator(spectatorEndpoint, spectatorToken);
            spectatorRevision++;
            CloseTableProfileMenu();
            lobby.ClearTableOverlay();
            page = "home";
        }

        void FinishSpectatorExit()
        {
            effects.Reset();
            voice.Reset();
            settlementAudio.Reset();
            gameAudio.Reset();
            resultDisplay.Reset();
            GetComponent<CharacterVoicePlayback>()?.ResetRoom();
            table.Clear();
            spectatorState = null;
            spectatorEndpoint = spectatorToken = null;
            spectatorPolling = spectatorExiting = spectatorAwaitingSeat = false;
            lobby.ReturnToSpectate(spectatorExitNotice);
        }

        void TickSpectator()
        {
            if (spectatorExiting) {
                if (TableUiClock - spectatorExitStarted >= SpectatorExitDuration) FinishSpectatorExit();
                return;
            }
            if (Input.GetMouseButtonDown(0)) tap.Play(Input.mousePosition);
            if (Input.GetKeyDown(KeyCode.Escape) && !CloseTableProfileMenu() && !LobbyCloseSettings()) {
                if (lobby.OverlayActive) lobby.BackFromTableOverlay();
                else ExitSpectatorTable();
                return;
            }
            ApplyAudioSettings();
            GetComponent<CharacterVoicePlayback>()?.Tick(false, lobby.OverlayActive || page == "settings");
            UpdateTableProfile();
            var view = spectatorState;
            if (TickReadOnlyResult(view) && view.result.matchOver && resultDisplay.ShowingFinal && resultDisplay.ElapsedAge >= 1.2f
#if UNITY_EDITOR
                && !reviewSpectatorFixture
#endif
                ) {
                ExitSpectatorTable("观战对局已结束");
                return;
            }
            if (pendingProfileSeat < 0 && !spectatorPolling && Time.unscaledTime >= nextSpectatorPoll)
                PollSpectator();
        }

        void PollSpectator()
        {
            spectatorPolling = true;
            string credential = spectatorToken;
            int revision = spectatorRevision;
            StartCoroutine(SpectatorRequestAt(spectatorEndpoint, new SpectatorRequest {
                op = "spectatorState", spectatorToken = credential, sinceSeq = spectatorAwaitingSeat ? 0 : spectatorSeq,
                seat = spectatorSeat, wantWaits = spectatorWaits
            }, reply => {
                if (spectatorToken != credential || revision != spectatorRevision) return;
                spectatorPolling = false;
                nextSpectatorPoll = Time.unscaledTime + 1;
                if (reply.code == "SPECTATE_WAIT") {
                    nextSpectatorPoll = Time.unscaledTime + Mathf.Max(1, reply.retryAfterMs / 1000f);
                } else if (!reply.ok) {
                    ExitSpectatorTable(reply.error ?? "观战连接已断开");
                } else if (reply.unchanged) {
                    // Keep the presentation cursor live through idle turns.
                    effects.Accept(spectatorState);
                } else if (!reply.unchanged && reply.state?.spectator == true && reply.state.you == spectatorSeat)
                    ApplySpectatorFrame(reply);
            }));
        }

        void DrawSpectatorTable()
        {
            Styles();
            var matrix = GUI.matrix;
            bool enabled = GUI.enabled;
            uiButtons.Clear();
            CurrentWaitPanel = CurrentWaitButton = CurrentFuritenPanel = default;
            viewport = TableViewport.Fit(Screen.width, Screen.height, Screen.safeArea, true);
            GUI.matrix = viewport.Matrix;
            GUI.enabled &= !spectatorExiting && TableUiClock - spectatorEntered >= SpectatorEnterDuration &&
                page != "settings" && !lobby.OverlayActive;
            var view = spectatorState;
            bool playing = view.phase == "play" || view.phase == "reaction";
            DrawReadOnlyHud(view, playing);
            DrawSpectatorChrome(view, playing);
            GUI.enabled = enabled;
            if (page == "settings") {
                GUI.matrix = TableViewport.Fit(Screen.width, Screen.height, Screen.safeArea, false).Matrix;
                DrawSettings();
            }
            GUI.matrix = matrix;
        }

        void DrawReadOnlyHud(RoomView view, bool clickable)
        {
            bool settlement = view.phase == "result" && view.result != null && !effects.ShowWinPresentation;
            DismissTableProfileOutside(view);
            DrawTableHud(view, clickable && !settlement);
            effects.DrawCall(viewport.Width, viewport.Height);
            if (settlement) {
                NativePanel.ScreenShade(new Color(0, 0, 0, resultDisplay.ShowingFinal ? .72f : .58f));
                GUI.matrix = TableViewport.Fit(Screen.width, Screen.height, Screen.safeArea, false).Matrix;
                resultDisplay.Draw(view, table, effects, font, null, readOnly: true);
                GUI.matrix = viewport.Matrix;
                if (view.replay && clickable) {
                    for (int i = 0; i < view.players.Length; i++)
                        DrawTableProfileTarget(view, i, TablePortraitAnchor(view, TableRenderer.PhysicalSeat(i, view.you)));
                    DrawTableProfileMenu(view);
                }
            }
        }

        void DrawSpectatorChrome(RoomView view, bool playing)
        {
            float w = viewport.Width, h = viewport.Height, k = h / 1080;
            var settings = new Rect(w - 233.2f * k, 28.8f * k, 86.4f * k, 86.4f * k);
            var leave = new Rect(w - 127.2f * k, 28.8f * k, 86.4f * k, 86.4f * k);
            if (TableProfileIcon(settings, Skin("btn_settings"), "spectator-settings")) LobbyOpenSettings();
            if (TableProfileIcon(leave, Skin("btn_leave"), "spectator-exit")) ExitSpectatorTable();
            if (!playing) return;

            DrawReadOnlyWaits(view, spectatorWaits && view.you == spectatorSeat, "spectator-waits", ToggleSpectatorWaits);
        }

        void DrawReadOnlyWaits(RoomView view, bool showing, string control, Action toggleWaits)
        {
            float w = viewport.Width, h = viewport.Height, k = h / 1080;
            // UI_DesktopInfo/switch_tingpai: bottom-right anchor (-26,250),
            // 115 square icon and caption centred 36 units below it.
            float cx = w - 62.5f * k, cy = h - 286 * k;
            // User feedback: 15% smaller than the 115-unit original, same centre.
            const float s = .85f;
            var toggle = new Rect(cx - 57.5f * s * k, cy - 57.5f * s * k, 115 * s * k, 115 * s * k);
            CurrentWaitButton = toggle;
            if (TableProfileIcon(toggle, Skin(showing ? "ob_ting_on_btn" : "ob_ting_off_btn"), control))
                toggleWaits();
            var captionBounds = new Rect(cx - 58 * s * k, cy + 22 * s * k, 116 * s * k, 26 * s * k);
            GUI.DrawTexture(captionBounds, Skin("button_text_bottom_s"), ScaleMode.StretchToFill);
            spectatorWaitLabel ??= new GUIStyle(centered) {
                font = Resources.Load<Font>("Majsoul/Font/game"), normal = { textColor = new Color(.91f, .74f, .39f) }
            };
            spectatorWaitLabel.fontSize = Mathf.RoundToInt(21 * s * k);
            GUI.Label(captionBounds, "聽牌提示", spectatorWaitLabel);
            var waits = showing ? view.waitDetails : null;
            if ((waits?.Length ?? 0) == 0) return;
            var bounds = table.HandScreenBounds(true);
            if (bounds.width <= 0) return;
            var top = viewport.FromScreen(new Vector2(bounds.xMin, bounds.yMax), Screen.height);
            var right = viewport.FromScreen(new Vector2(bounds.xMax, bounds.yMax), Screen.height);
            CurrentWaitPanel = TableIndicators.WaitRect(waits.Length, new Vector2((top.x + right.x) / 2, 0), top.y - 10, w * .70f);
            TableIndicators.Waits(table, waits, CurrentWaitPanel);
        }

        void DrawSpectateFade()
        {
            if (!IsSpectating) return;
            if (spectatorExiting) {
                float alpha = Mathf.SmoothStep(0, 1, (TableUiClock - spectatorExitStarted) / SpectatorExitDuration);
                NativePanel.ScreenShade(new Color(0, 0, 0, alpha));
                return;
            }
            float progress = Mathf.SmoothStep(0, 1, (TableUiClock - spectatorEntered) / SpectatorEnterDuration);
            if (progress < 1) lobby.DrawSpectateDeparture(1 - progress);
        }

#if UNITY_EDITOR
        bool reviewSpectatorWaits;
        public bool ReviewSpectatorWaits => spectatorWaits;
        public long ReviewSpectatorSeq => spectatorSeq;
        public bool ReviewSpectatorExiting => spectatorExiting;
#endif
    }
}
