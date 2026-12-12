using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace YunJian.Riichi
{
    // Replay chrome drawn with the original UI_Replay art (bundle 4200 via CImage.asset_path),
    // 3950 fan banners, 3951 inputbox/what and 4256 match_scroll_btn. Layout values are measured
    // on 《回放工具栏交互细节.mp4》 (2374×1080) and written in 1080-high units (k).
    public partial class RiichiClient
    {
        const string ReplayArt = "Majsoul/Replay/";
        // Glyphs per font, checked with Font.HasCharacter by the review.
        const string ReplayBrushText = "牌山東南西北局本場巡自摸榮和放銃包牌流局滿貫荒九種四風連打槓散了三家和得點支付";
        const string ReplayDigitText = "0123456789";
        const string ReplayBodyText = "工具列聽牌提示牌山代碼鹽字符串：此譜未記錄寶裡—+-0123456789abcdefmpsz每張以數加花色表示赤五寫作依本局的完整排列由房主端在開始時產生。，";
        static readonly string[] ReplayWinds = { "東", "南", "西", "北" };
        // UI_Replay label ink and the colours sampled from the reference frames.
        static readonly Color ReplayInk = new Color(.07f, .008f, .03f);
        static readonly Color ReplayTitleGold = new Color32(251, 188, 112, 255);
        static readonly Color ReplayTsumo = new Color32(222, 58, 146, 255);
        static readonly Color ReplayRon = new Color32(226, 56, 74, 255);
        static readonly Color ReplayDealIn = new Color32(166, 110, 224, 255);
        static readonly Color ReplayDraw = new Color32(140, 148, 172, 255);
        static readonly Color ReplayName = new Color32(158, 166, 186, 255);
        static readonly Color ReplayScore = new Color32(122, 140, 200, 255);
        static readonly Color ReplayTurnBlue = new Color32(112, 140, 212, 255);
        static readonly Color ReplayLight = new Color32(225, 236, 246, 255);
        static readonly Color ReplayCodeText = new Color32(214, 217, 229, 255);
        static readonly Color ReplayCaption = new Color(.91f, .74f, .39f);
        // Sprite borders (left, bottom, right, top) from the 4200/3951/4256 sprite metadata.
        static readonly float[] ReplayBoxBorder = { 13, 22, 13, 22 }, ReplayPlateBorder = { 5, 8, 5, 8 },
            ReplayListBorder = { 66, 18, 66, 18 }, ReplayItemBorder = { 18, 18, 18, 18 }, ReplayCardBorder = { 42, 26, 42, 71 },
            ReplayInputBorder = { 5, 8, 8, 0 }, ReplayThumbBorder = { 2, 7, 2, 6 }, ReplayTipBorder = { 10, 0, 10, 0 };
        const float ReplayFadeIn = .12f, ReplayFadeOut = .08f;
        // Measured on the reference: the bar's slice corners render at half of the root scale,
        // list/panel slices at the canvas scale, turn items at 0.8.
        const float ReplayBarSlice = .5f, ReplayItemSlice = .65f;
        const float ReplayCardTitle = 70, ReplayCardRow = 80, ReplayWinTiles = 138;

        Font replayBrush, replayDigits, replayBody, replayCode;
        GUIStyle replayLabel;
        ReplayOverlay replayOverlay, replayLeaving;
        int replayChromeDisabledFrames;

        sealed class ReplayOverlay
        {
            public readonly ReplaySession session;
            public readonly ReplayPopup kind;
            public readonly int hand, seat;
            public readonly float opened;
            public float closed, exitAlpha;
            public bool expanded;
            public readonly PaipuReplayer.WallTile[][] wall;
            public readonly ReplayScroller scroll = new ReplayScroller();

            public ReplayOverlay(ReplaySession session, ReplayPopup kind, float now)
            {
                this.session = session;
                this.kind = kind;
                hand = session.timeline.HandIndex(session.frame);
                seat = session.seat;
                opened = now;
                if (kind == ReplayPopup.Wall) wall = session.timeline.WallAt(session.frame, seat);
            }

            public float EntryAlpha(float now) => Mathf.SmoothStep(0, 1, (now - opened) / ReplayFadeIn);
        }

        sealed class ReplayScroller
        {
            public float offset;
            float velocity, lastPaint, lastDrag, start, previous, thumbStart;
            bool pressed, dragging, thumbDrag;

            public float Input(Rect view, float content, float now, float k, Rect track = default, float thumb = 0)
            {
                float max = Mathf.Max(0, content - view.height);
                offset = Mathf.Clamp(offset, 0, max);
                if (!GUI.enabled) return max;
                var e = Event.current;
                if (e.type == EventType.Repaint)
                {
                    float dt = Mathf.Clamp(now - lastPaint, 0, .05f);
                    lastPaint = now;
                    if (!pressed && !thumbDrag)
                    {
                        offset = Mathf.Clamp(offset + velocity * dt, 0, max);
                        velocity = offset <= 0 || offset >= max ? 0 : velocity * Mathf.Exp(-9f * dt);
                    }
                }
                if (e.type == EventType.ScrollWheel && (view.Contains(e.mousePosition) || track.Contains(e.mousePosition)))
                {
                    Move(e.delta.y * 48*k, max);
                    e.Use();
                }
                if (e.type == EventType.MouseDown && e.button == 0)
                {
                    if (max > 0 && track.Contains(e.mousePosition))
                    {
                        thumbStart = Mathf.Clamp(e.mousePosition.y - track.y - (track.height - thumb) * offset / max, 0, thumb);
                        if (thumbStart <= 0 || thumbStart >= thumb) thumbStart = thumb * .5f;
                        thumbDrag = true;
                        velocity = 0;
                        offset = Mathf.Clamp01((e.mousePosition.y - track.y - thumbStart) / (track.height - thumb)) * max;
                        e.Use();
                    }
                    else if (view.Contains(e.mousePosition))
                    {
                        start = previous = e.mousePosition.y;
                        pressed = true;
                        dragging = false;
                        velocity = 0;
                        lastDrag = now;
                    }
                }
                if (e.type == EventType.MouseDrag && thumbDrag)
                {
                    offset = Mathf.Clamp01((e.mousePosition.y - track.y - thumbStart) / (track.height - thumb)) * max;
                    e.Use();
                }
                if (e.type == EventType.MouseDrag && pressed && (dragging || Mathf.Abs(start - e.mousePosition.y) > 8*k))
                {
                    float move = previous - e.mousePosition.y;
                    offset = Mathf.Clamp(offset + move, 0, max);
                    velocity = Mathf.Clamp(move / Mathf.Max(.008f, now - lastDrag), -3200*k, 3200*k);
                    previous = e.mousePosition.y;
                    dragging = true;
                    lastDrag = now;
                    GUIUtility.hotControl = 0;
                    e.Use();
                }
                if (e.rawType == EventType.MouseUp && e.button == 0)
                {
                    if (dragging || thumbDrag) e.Use();
                    if (now - lastDrag > .07f) velocity = 0;
                    pressed = dragging = thumbDrag = false;
                }
                return max;
            }

            public void Move(float amount, float max)
            {
                offset = Mathf.Clamp(offset + amount, 0, max);
                velocity = 0;
            }
        }

        void ReplayStyles()
        {
            if (replayLabel != null) return;
            // 2891 fengyucumaokai and 2893 haolong_0 are the UI_Replay label fonts; body is HYWenHei.
            replayBrush = Resources.Load<Font>("Majsoul/Lobby/Fonts/room-footer") ?? font;
            replayDigits = Resources.Load<Font>("Majsoul/Profile/Fonts/haolong_0") ?? font;
            replayBody = Resources.Load<Font>("Majsoul/Settings/body") ?? font;
            replayLabel = new GUIStyle(GUI.skin.label) {
                alignment = TextAnchor.MiddleCenter, richText = false, clipping = TextClipping.Overflow,
                padding = new RectOffset(0, 0, 0, 0), wordWrap = false
            };
        }

        static Texture2D ReplaySprite(string name) => Resources.Load<Texture2D>(ReplayArt + name);

        // Nine-slice with the texture border (source pixels, left/bottom/right/top) and the on-screen
        // border scale kept apart. NativePanel.Slice uses one border for both, so any scale other
        // than 1 cut the corner art short and smeared the bevel across the stretched edges.
        static void ReplaySlice(string sprite, Rect r, float[] border, float scale)
        {
            var t = ReplaySprite(sprite);
            if (t == null || Event.current.type != EventType.Repaint) return;
            float l = Mathf.Min(border[0] * scale, r.width / 2), b = Mathf.Min(border[1] * scale, r.height / 2),
                rr = Mathf.Min(border[2] * scale, r.width / 2), top = Mathf.Min(border[3] * scale, r.height / 2);
            float[] x = { r.x, r.x + l, r.xMax - rr, r.xMax }, y = { r.y, r.y + top, r.yMax - b, r.yMax };
            float[] u = { 0, border[0] / t.width, 1 - border[2] / t.width, 1 }, v = { 0, border[3] / t.height, 1 - border[1] / t.height, 1 };
            // Snap shared edges to physical pixels so a fractional scale cannot open seams between slices.
            var m = GUI.matrix;
            for (int i = 0; i < 4; i++)
            {
                if (m.m00 != 0) x[i] = (Mathf.Round(x[i] * m.m00 + m.m03) - m.m03) / m.m00;
                if (m.m11 != 0) y[i] = (Mathf.Round(y[i] * m.m11 + m.m13) - m.m13) / m.m11;
            }
            for (int j = 0; j < 3; j++)
                for (int i = 0; i < 3; i++)
                    if (u[i + 1] > u[i] && v[j + 1] > v[j] && x[i + 1] > x[i] && y[j + 1] > y[j])
                        GUI.DrawTextureWithTexCoords(Rect.MinMaxRect(x[i], y[j], x[i + 1], y[j + 1]), t,
                            new Rect(u[i], 1 - v[j + 1], u[i + 1] - u[i], v[j + 1] - v[j]));
        }

        static void ReplayImage(string sprite, Rect rect, bool mirror = false, bool flip = false)
        {
            var texture = ReplaySprite(sprite);
            if (texture == null || Event.current.type != EventType.Repaint) return;
            GUI.DrawTextureWithTexCoords(rect, texture, new Rect(mirror ? 1 : 0, flip ? 1 : 0, mirror ? -1 : 1, flip ? -1 : 1));
        }

        // Draws a sprite at its native aspect, `scale` units per source pixel, centred on `center`.
        static Rect ReplayIcon(string sprite, Vector2 center, float scale, bool mirror = false, bool flip = false)
        {
            var texture = ReplaySprite(sprite);
            if (texture == null) return default;
            var rect = new Rect(center.x - texture.width * scale / 2, center.y - texture.height * scale / 2, texture.width * scale, texture.height * scale);
            ReplayImage(sprite, rect, mirror, flip);
            return rect;
        }

        GUIStyle ReplayStyle(Font face, float size, TextAnchor alignment, Color color)
        {
            replayLabel.font = face;
            replayLabel.fontSize = Mathf.Max(1, Mathf.RoundToInt(size));
            replayLabel.alignment = alignment;
            replayLabel.normal.textColor = color;
            return replayLabel;
        }

        void ReplayLabel(Rect rect, string value, Font face, float size, Color color, TextAnchor alignment = TextAnchor.MiddleCenter)
        {
            if (string.IsNullOrEmpty(value)) return;
            bool enabled = GUI.enabled;
            GUI.enabled = true;
            GUI.Label(rect, value, ReplayStyle(face, size, alignment, color));
            GUI.enabled = enabled;
        }

        float ReplayWidth(string value, Font face, float size) =>
            string.IsNullOrEmpty(value) ? 0 : ReplayStyle(face, size, TextAnchor.MiddleCenter, Color.white).CalcSize(new GUIContent(value)).x;

        readonly struct ReplayGlyph
        {
            public readonly string text;
            public readonly Font face;
            public readonly float size, after;
            public ReplayGlyph(string text, Font face, float size, float after = 0) { this.text = text; this.face = face; this.size = size; this.after = after; }
        }

        // Lays out separately styled glyph runs (brush characters, haolong digits) centred on `center`.
        void ReplayRun(Vector2 center, Color color, params ReplayGlyph[] parts)
        {
            float total = 0;
            var widths = new float[parts.Length];
            for (int i = 0; i < parts.Length; i++)
            {
                widths[i] = ReplayWidth(parts[i].text, parts[i].face, parts[i].size);
                total += widths[i] + (i < parts.Length - 1 ? parts[i].after : 0);
            }
            float x = center.x - total / 2;
            for (int i = 0; i < parts.Length; i++)
            {
                float height = parts[i].size * 1.4f;
                ReplayLabel(new Rect(x, center.y - height / 2, widths[i], height), parts[i].text, parts[i].face, parts[i].size, color);
                x += widths[i] + parts[i].after;
            }
        }

        void DrawReplay()
        {
            // Entry: black until the portraits are warm, then the shared table-entry intro
            // (cards + 勝負) covers the rest of the loading and the first table render.
            if (introduction.Active)
            {
                introduction.Draw();
                return;
            }
            if (replay.phase == ReplayPhase.Exiting)
            {
                // Leave like a spectated table: the frozen table fades to black.
                float fade = Mathf.SmoothStep(0, 1, (TableUiClock - replay.started) / ReplayExitDuration);
                NativePanel.ScreenShade(new Color(0, 0, 0, replay.view == null ? 1 : fade));
                return;
            }
            if (replay.phase != ReplayPhase.Table || replay.view == null)
            {
                NativePanel.ScreenShade(Color.black);
                return;
            }
            ReplayStyles();
            Styles();
            var matrix = GUI.matrix;
            bool enabled = GUI.enabled;
            uiButtons.Clear();
            CurrentWaitPanel = CurrentWaitButton = CurrentFuritenPanel = default;
            viewport = TableViewport.Fit(Screen.width, Screen.height, Screen.safeArea, true);
            GUI.matrix = viewport.Matrix;
            // A queued frame (pendingReplayView) is applied on the next Update; it must not disable
            // the chrome, or every autoplay step greys the toolbar and HUD title for one frame.
            bool available = enabled && page != "settings" && !lobby.OverlayActive;
            if (!available && Event.current.type == EventType.Repaint) replayChromeDisabledFrames++;
            GUI.enabled = available && replay.popup == ReplayPopup.None;
            var view = replay.view;
            bool playing = view.phase != "result";
            DrawReadOnlyHud(view, true);
            if (playing) DrawReadOnlyWaits(view, replay.waits, "replay-waits", () => replay.waits = !replay.waits);
            DrawReplayChrome(available);
            GUI.enabled = enabled;
            if (page == "settings")
            {
                GUI.matrix = TableViewport.Fit(Screen.width, Screen.height, Screen.safeArea, false).Matrix;
                DrawSettings();
            }
            GUI.matrix = matrix;
        }

        void DrawReplayChrome(bool available)
        {
            var session = replay;
            float w = viewport.Width, h = viewport.Height, k = h / 1080f;
            bool blocking = session.popup != ReplayPopup.None;
            GUI.enabled = available && !blocking;
            // UI_DesktopInfo/container_righttop: btn_collect, btn_set, btn_leave share the spectator pitch.
            var favorite = new Rect(w - 339.2f * k, 28.8f * k, 86.4f * k, 86.4f * k);
            var settings = new Rect(w - 233.2f * k, 28.8f * k, 86.4f * k, 86.4f * k);
            var leave = new Rect(w - 127.2f * k, 28.8f * k, 86.4f * k, 86.4f * k);
            if (TableProfileIcon(favorite, ReplaySprite(session.favorite ? "replay_collect" : "replay_collect_dark"), "replay-favorite"))
                ToggleReplayFavorite();
            if (TableProfileIcon(settings, Skin("btn_settings"), "replay-settings"))
            {
                session.playing = false;
                LobbyOpenSettings();
            }
            if (TableProfileIcon(leave, Skin("btn_leave"), "replay-exit"))
            {
                ExitReplay();
                return;
            }
            void ToggleTools()
            {
                session.tools = !session.tools;
                CloseReplayPopup();
                CloseTableProfileMenu();
            }
            // Bottom-left 工具列 switch, drawn like the right-hand 聽牌提示 switch. The reference's
            // left wrench tab belongs to the live spectator tools and is left out of replays.
            const float s = .85f;
            float tx = 122 * k, ty = h - 86 * k;
            var toolSwitch = new Rect(tx - 57.5f * s * k, ty - 57.5f * s * k, 115 * s * k, 115 * s * k);
            if (TableProfileIcon(toolSwitch, Skin(session.tools ? "ob_ting_on_btn" : "ob_ting_off_btn"), "replay-tools")) ToggleTools();
            var caption = new Rect(tx - 58 * s * k, ty + 22 * s * k, 116 * s * k, 26 * s * k);
            GUI.DrawTexture(caption, Skin("button_text_bottom_s"), ScaleMode.StretchToFill);
            ReplayLabel(caption, "工具列", Resources.Load<Font>("Majsoul/Font/game"), 21 * s * k, ReplayCaption);
            if (!session.tools) return;

            // UI_Replay/root: 1211×124 at 0.9 (1090×112 at 1080), centre 152 right of the screen centre.
            float length = Mathf.Min(1090 * k, w * .76f);
            float middle = Mathf.Clamp(w / 2 + 152 * k, length / 2 + 32 * k, w - length / 2 - 90 * k);
            var bar = new Rect(middle - length / 2, 765 * k, length, length * 124 / 1211);
            float u = bar.width / 1211f;
            Rect Node(float x, float width, float height, float y = 4) =>
                new Rect(bar.center.x + (x - width / 2) * u, bar.center.y - (y + height / 2) * u, width * u, height * u);
            var wallButton = Node(-501.8f, 111, 59);
            var handButton = Node(-245.6f, 115.6f, 59);
            var turnButton = Node(110.8f, 150, 59);
            if (blocking)
            {
                GUI.enabled = available;
                var panel = ReplayPopupBounds(session.popup, turnButton, k);
                NativePanel.DismissOutside(point => panel.Contains(point) || wallButton.Contains(point) ||
                    handButton.Contains(point) || turnButton.Contains(point), CloseReplayPopup);
                blocking = session.popup != ReplayPopup.None;
            }

            ReplaySlice("replaybox", bar, ReplayBoxBorder, u * ReplayBarSlice);
            foreach (float x in new[] { -424.8f, -74.7f, 292.4f }) ReplayImage("vline", Node(x, 4, 76));
            int hand = session.timeline.HandIndex(session.frame), turn = session.timeline.TurnNumber(session.frame, session.seat);
            int turnCount = session.timeline.TurnCount(hand, session.seat);
            int hands = session.timeline.HandCount;
            bool canNav = available && !blocking;
            bool more = session.frame + 1 < session.timeline.FrameCount;

            ReplayPlate(wallButton, "replay-wall", ReplayPopup.Wall, available, u);
            ReplayRun(wallButton.center, ReplayInk, new ReplayGlyph("牌山", replayBrush, 42 * u));
            if (ReplayIconButton(Node(-363.4f, 80, 80), "fastforward", false, "replay-hand-prev", canNav && hands > 1, u))
                SeekReplay(session.timeline.OpeningFrame((hand + hands - 1) % hands));
            ReplayPlate(handButton, "replay-hand", ReplayPopup.Hand, available, u);
            ReplayRoundLabel(handButton.center, session.timeline.Summary(hand), u, ReplayInk, false);
            if (ReplayIconButton(Node(-132.4f, 80, 80), "fastforward", true, "replay-hand-next", canNav && hands > 1, u))
                SeekReplay(session.timeline.OpeningFrame((hand + 1) % hands));

            if (ReplayIconButton(Node(-14f, 80, 80), "forward", false, "replay-turn-prev", canNav && session.frame > 0, u))
            {
                if (session.frame > session.timeline.OpeningFrame(hand))
                    SeekReplay(session.timeline.TurnFrame(hand, session.seat, Mathf.Max(0, turn - 1)));
                else if (hand > 0)
                    SeekReplay(session.timeline.TurnFrame(hand - 1, session.seat, session.timeline.TurnCount(hand - 1, session.seat)));
                else SeekReplay(session.timeline.FirstFrame(hand));
            }
            ReplayPlate(turnButton, "replay-turn", ReplayPopup.Turn, available, u);
            ReplayTurnLabel(turnButton.center + new Vector2(-6 * u, 0), turn, u, 50, 42, ReplayInk);
            if (ReplayIconButton(Node(230.7f, 80, 80), "forward", true, "replay-turn-next", canNav && more, u))
            {
                if (turn < turnCount) SeekReplay(session.timeline.TurnFrame(hand, session.seat, turn + 1));
                else if (session.frame < session.timeline.LastFrame(hand)) SeekReplay(session.timeline.LastFrame(hand));
                else SeekReplay(session.timeline.OpeningFrame(hand + 1));
            }

            var stepBack = Node(358.6f, 80, 80);
            if (ReplayIconButton(stepBack, "next", false, "replay-step-back", canNav && session.frame > 0, u))
                SeekReplay(session.frame - 1);
            if (ReplayIconButton(Node(448.8f, 80, 80), session.playing ? "pause" : "play", false, "replay-play", canNav && more, u))
            {
                session.playing = !session.playing;
                session.next = TableUiClock;
            }
            if (ReplayIconButton(Node(538.8f, 80, 80), "next", true, "replay-step-next", canNav && more, u))
            {
                session.playing = false;
                ReplayNext();
            }
#if UNITY_EDITOR
            ReviewReplayBarSample = GUI.matrix.MultiplyPoint3x4(stepBack.center);
#endif

            if (replayLeaving != null && (replayLeaving.session != session || TableUiClock - replayLeaving.closed >= ReplayFadeOut))
                replayLeaving = null;
            if (replayLeaving != null) DrawReplayPopup(replayLeaving, turnButton, k, false);
            if (replayOverlay?.session == session) DrawReplayPopup(replayOverlay, turnButton, k, available);
        }

        void ReplayPlate(Rect rect, string id, ReplayPopup kind, bool available, float u)
        {
            ReplaySlice("text_bg", rect, ReplayPlateBorder, u);
            GUI.enabled = available;
            if (TableControl(rect, id)) OpenReplayPopup(kind);
        }

        // Icons keep their full brightness while a panel blocks navigation, as in the reference.
        bool ReplayIconButton(Rect hit, string sprite, bool mirror, string id, bool enabled, float u)
        {
            ReplayIcon(sprite, hit.center, u, mirror);
            GUI.enabled = enabled;
            return TableControl(hit, id);
        }

        // 東 1 局 (round/container: chang 40, ju 48×0.9, w 40), optionally followed by N 本場.
        void ReplayRoundLabel(Vector2 center, PaipuReplayer.HandSummary hand, float u, Color color, bool honba)
        {
            int seats = replay.timeline.Seats;
            string wind = ReplayWinds[(hand.round / seats) % 4], number = (1 + hand.round % seats).ToString();
            if (!honba)
            {
                ReplayRun(center + new Vector2(2.2f * u, 0), color, new ReplayGlyph(wind, replayBrush, 40 * u, 2 * u),
                    new ReplayGlyph(number, replayDigits, 43.2f * u, 3 * u), new ReplayGlyph("局", replayBrush, 40 * u));
                return;
            }
            ReplayRun(center, color, new ReplayGlyph(wind, replayBrush, 40 * u, 6 * u),
                new ReplayGlyph(number, replayDigits, 43.2f * u, 6 * u), new ReplayGlyph("局", replayBrush, 40 * u, 46 * u),
                new ReplayGlyph(hand.honba.ToString(), replayDigits, 43.2f * u, 6 * u), new ReplayGlyph("本場", replayBrush, 40 * u));
        }

        // N 巡 (turn/container: xun digits, turn 巡).
        void ReplayTurnLabel(Vector2 center, int turn, float u, float digits, float glyph, Color color) =>
            ReplayRun(center, color, new ReplayGlyph(turn.ToString(), replayDigits, digits * u, 6 * u), new ReplayGlyph("巡", replayBrush, glyph * u));

        // Panel rectangles measured on the reference (2374×1080; screen centre x 1187).
        Rect ReplayPopupBounds(ReplayPopup popup, Rect turn, float k)
        {
            float cx = viewport.Width / 2;
            return popup switch
            {
                ReplayPopup.Wall => new Rect(cx - 432 * k, 112 * k, 875 * k, 630 * k),
                ReplayPopup.Hand => new Rect(cx - 372 * k, 54 * k, 795 * k, 700 * k),
                _ => new Rect(turn.center.x - 142 * k, 144 * k, 276 * k, 610 * k)
            };
        }

        void OpenReplayPopup(ReplayPopup popup)
        {
            bool toggledOff = replay.popup == popup;
            CloseReplayPopup();
            if (toggledOff) return;
            replay.playing = false;
            CloseTableProfileMenu();
            replay.popup = popup;
            replayOverlay = new ReplayOverlay(replay, popup, TableUiClock);
        }

        void CloseReplayPopup()
        {
            replay.popup = ReplayPopup.None;
            if (replay.phase == ReplayPhase.Exiting)
            {
                replayOverlay = replayLeaving = null;
                return;
            }
            if (replayOverlay?.session != replay) return;
            replayLeaving = replayOverlay;
            replayOverlay = null;
            replayLeaving.closed = TableUiClock;
            replayLeaving.exitAlpha = replayLeaving.EntryAlpha(TableUiClock);
        }

        void DrawReplayPopup(ReplayOverlay state, Rect turn, float k, bool available)
        {
            bool leaving = state == replayLeaving;
            float alpha = leaving ? state.exitAlpha * (1 - Mathf.Clamp01((TableUiClock - state.closed) / ReplayFadeOut)) :
                state.EntryAlpha(TableUiClock);
            if (leaving && alpha <= 0) return;
            var color = GUI.color;
            GUI.color = new Color(color.r, color.g, color.b, color.a * alpha);
            GUI.enabled = available;
            var panel = ReplayPopupBounds(state.kind, turn, k);
            switch (state.kind)
            {
                case ReplayPopup.Wall: DrawReplayWall(state, panel, k); break;
                case ReplayPopup.Hand: DrawReplayHands(state, panel, k); break;
                case ReplayPopup.Turn: DrawReplayTurns(state, panel, k); break;
            }
            GUI.color = color;
        }

        static Rect ReplayVisibleRow(Rect row, float height) =>
            Rect.MinMaxRect(row.xMin, Mathf.Max(row.yMin, 0), row.xMax, Mathf.Min(row.yMax, height));

        // info_xun/up, down: tip_arrow (64×22) over an optional tip_arrow_bg band.
        void ReplayScrollArrows(ReplayOverlay state, Rect upBand, Rect downBand, float scale, float k, float max, bool band)
        {
            float offset = state.scroll.offset;
            string id = state.kind == ReplayPopup.Hand ? "replay-hand-" : "replay-turn-";
            if (offset > .5f * k) Arrow(upBand, true);
            if (offset < max - .5f * k) Arrow(downBand, false);
            void Arrow(Rect area, bool up)
            {
                if (band) ReplaySlice("tip_arrow_bg", area, ReplayTipBorder, k);
                ReplayIcon("tip_arrow", area.center, scale, flip: up);
                if (TableControl(area, id + (up ? "up" : "down"))) state.scroll.Move((up ? -240 : 240) * k, max);
            }
        }

        // info_xun: xun_list_bg panel, xun_item_bg rows 227×70 on an 80 pitch, seven visible.
        void DrawReplayTurns(ReplayOverlay state, Rect panel, float k)
        {
            ReplaySlice("xun_list_bg", panel, ReplayListBorder, k);
            var clip = new Rect(panel.x + 25 * k, panel.y + 30 * k, 227 * k, 550 * k);
            int count = replay.timeline.TurnCount(state.hand, state.seat) + 1;
            float pitch = 80 * k;
            float max = state.scroll.Input(clip, count * pitch - 10 * k, TableUiClock, k);
            GUI.BeginGroup(clip);
            for (int i = (int)(state.scroll.offset / pitch); i < count; i++)
            {
                var row = new Rect(0, i * pitch - state.scroll.offset, clip.width, 70 * k);
                if (row.y >= clip.height) break;
                var visible = ReplayVisibleRow(row, clip.height);
                if (visible.height <= 0) continue;
                ReplaySlice("xun_item_bg", row, ReplayItemBorder, k * ReplayItemSlice);
                ReplayTurnLabel(row.center + new Vector2(-10 * k, 0), i, k, 38.4f, 34, ReplayTurnBlue);
                if (TableControl(visible, "replay-turn-" + i))
                {
                    SeekReplay(replay.timeline.TurnFrame(state.hand, state.seat, i));
                    break;
                }
            }
            GUI.EndGroup();
            ReplayScrollArrows(state, new Rect(panel.center.x - 30 * k, panel.y + 4 * k, 60 * k, 21 * k),
                new Rect(panel.center.x - 30 * k, panel.yMax - 27 * k, 60 * k, 21 * k), .62f * k, k, max, false);
        }

        // Reference 1.156 s: cards x815–1559, title band 70, rows 80, list y54–724, tip band to 754,
        // one ExpandOrFold ear on the right edge.
        void DrawReplayHands(ReplayOverlay state, Rect panel, float k)
        {
            var timeline = replay.timeline;
            var clip = new Rect(panel.x, panel.y, 744 * k, 670 * k);
            float CardHeight(PaipuReplayer.HandSummary item) =>
                k * (ReplayCardTitle + ReplayCardRow * ReplayCardRows(item).Count +
                (state.expanded ? ReplayWinTiles * item.rows.Count(row => row.IsWin) : 0));
            float content = 0;
            for (int hand = 0; hand < timeline.HandCount; hand++) content += CardHeight(timeline.Summary(hand));
            float max = state.scroll.Input(clip, content, TableUiClock, k);
            GUI.BeginGroup(clip);
            float y = -state.scroll.offset;
            for (int hand = 0; hand < timeline.HandCount && y < clip.height; hand++)
            {
                var item = timeline.Summary(hand);
                var card = new Rect(0, y, clip.width, CardHeight(item));
                y += card.height;
                var visible = ReplayVisibleRow(card, clip.height);
                if (visible.height <= 0) continue;
                ReplaySlice("chang_bg", card, ReplayCardBorder, k);
                ReplayRoundLabel(new Vector2(card.center.x - 5 * k, card.y + 33.5f * k), item, k, ReplayTitleGold, true);
                float top = card.y + ReplayCardTitle * k;
                var rows = ReplayCardRows(item);
                for (int i = 0; i < rows.Count; i++)
                {
                    if (i > 0) ReplayImage("line1", new Rect(card.x + 25 * k, top - 9 * k, card.width - 50 * k, 2 * k));
                    var bounds = new Rect(card.x, top, card.width, ReplayCardRow * k);
                    if (rows[i] == null) ReplayLabel(new Rect(card.x + 26 * k, top, 400 * k, 64 * k), ReplayOutcome(item.outcome),
                        replayBrush, 32 * k, ReplayDraw, TextAnchor.MiddleLeft);
                    else DrawReplaySettlement(bounds, rows[i], k);
                    top += ReplayCardRow * k;
                    if (state.expanded && rows[i] != null && rows[i].IsWin)
                    {
                        DrawReplayWinningTiles(new Rect(card.x + 26 * k, top - 6 * k, card.width - 52 * k, (ReplayWinTiles - 10) * k), item, rows[i], k);
                        top += ReplayWinTiles * k;
                    }
                }
                if (TableControl(visible, "replay-hand-" + hand))
                {
                    SeekReplay(timeline.OpeningFrame(hand));
                    break;
                }
            }
            GUI.EndGroup();
            // ExpandOrFold: expand_button_bg tab with the expand_button chevron, (1558,325)–(1609,455).
            var ear = new Rect(clip.xMax - 1 * k, clip.center.y - 65 * k, 51 * k, 130 * k);
            ReplayImage("expand_button_bg", ear);
            ReplayIcon("expand_button", ear.center + new Vector2(-1 * k, 0), .9f * k, mirror: !state.expanded);
            if (TableControl(ear, "replay-hand-expand")) state.expanded = !state.expanded;
            ReplayScrollArrows(state, new Rect(clip.x, clip.y, clip.width, 30 * k), new Rect(clip.x, clip.yMax, clip.width, 30 * k),
                .8f * k, k, max, true);
        }

        // The reference lists the win and its discharger only; a tsumo shows no payers and an
        // exhaustive draw shows only its outcome line.
        static List<PaipuReplayer.SettlementRow> ReplayCardRows(PaipuReplayer.HandSummary item)
        {
            var rows = item.rows.Where(row => row.IsWin || row.kind == "deal-in" || row.kind == "pao" || row.kind == "nagashi").ToList();
            if (rows.Count == 0 || item.outcome != null && rows.All(row => row.kind != "nagashi")) rows.Insert(0, null);
            return rows;
        }

        static string ReplayOutcome(string outcome) => outcome switch
        {
            null => "進行中",
            "九种九牌" => "九種九牌",
            "四风连打" => "四風連打",
            "四杠散了" => "四槓散了",
            "三家和（同时三家荣和）" => "三家和",
            _ => outcome
        };

        // 3950/tile1–11: 滿貫 跳滿 倍滿 三倍滿 役滿 兩倍…六倍役滿 累計役滿.
        static string ReplayLimitSprite(PaipuReplayer.SettlementRow row)
        {
            if (row.kind == "nagashi") return "fan/tile1";
            int index = row.limit switch
            {
                "满贯" => 1, "跳满" => 2, "倍满" => 3, "三倍满" => 4, "役满" => 5,
                "2倍役满" => 6, "3倍役满" => 7, "4倍役满" => 8, "5倍役满" => 9, "6倍役满" => 10, "累计役满" => 11, _ => 0
            };
            return index == 0 ? null : "fan/tile" + index;
        }

        void DrawReplaySettlement(Rect bounds, PaipuReplayer.SettlementRow row, float k)
        {
            string kind = row.kind switch {
                "tsumo" => "自摸", "ron" => "榮和", "deal-in" => "放銃", "pao" => "包牌", "nagashi" => "流局滿貫", _ => ""
            };
            var color = row.kind switch { "tsumo" => ReplayTsumo, "ron" => ReplayRon, "nagashi" => ReplayTsumo, _ => ReplayDealIn };
            float textY = bounds.y, textH = 64 * k;
            ReplayLabel(new Rect(bounds.x + 26 * k, textY, 200 * k, textH), kind, replayBrush, 32 * k, color, TextAnchor.MiddleLeft);
            ReplayLabel(new Rect(bounds.x + 175 * k, textY, 240 * k, textH), row.name, replayBody, 30 * k, ReplayName);
            ReplayLabel(new Rect(bounds.x + 377 * k, textY, 180 * k, textH), row.delta.ToString("+0;-0;0"), replayBody, 30 * k,
                ReplayScore, TextAnchor.MiddleRight);
            string limit = ReplayLimitSprite(row);
            if (limit != null) ReplayIcon(limit, new Vector2(bounds.x + 615 * k, textY + textH / 2), .5f * k);
        }

        // Expanded win: concealed tiles, winning tile, melds, then dora and ura indicators.
        void DrawReplayWinningTiles(Rect bounds, PaipuReplayer.HandSummary item, PaipuReplayer.SettlementRow row, float k)
        {
            int count = row.tiles.Count + row.melds.Sum(meld => meld.Count(char.IsDigit)) + 1;
            float tileWidth = Mathf.Min(40 * k, (bounds.width - 8 * (row.melds.Count + 1) * k) / Mathf.Max(1, count));
            float tileHeight = tileWidth * ReplayTileAspect();
            float x = bounds.x, y = bounds.y;
            void Tile(string tile)
            {
                DrawReplayTile(new Rect(x, y, tileWidth - 2 * k, tileHeight), tile, Color.white);
                x += tileWidth;
            }
            foreach (string tile in row.tiles) Tile(tile);
            x += 8 * k;
            Tile(row.tile);
            foreach (string meld in row.melds)
            {
                x += 8 * k;
                foreach (char digit in meld.Skip(1).Where(char.IsDigit)) Tile(string.Concat(meld[0], digit));
            }
            y = bounds.y + tileHeight + 8 * k;
            void Indicators(float left, string label, IReadOnlyList<string> tiles)
            {
                ReplayLabel(new Rect(left, y, 70 * k, tileHeight), label, replayBody, 24 * k, ReplayName, TextAnchor.MiddleLeft);
                x = left + 72 * k;
                foreach (string tile in tiles) Tile(tile);
                if (tiles.Count == 0) ReplayLabel(new Rect(x, y, 34 * k, tileHeight), "—", replayBody, 24 * k, ReplayName);
            }
            Indicators(bounds.x, "寶牌", item.dora);
            Indicators(bounds.center.x, "裡寶", row.ura);
        }

        // Reference wall tiles are 66×102 (rows on a 112 pitch).
        static float ReplayTileAspect() => 102f / 66;

        // Reference 8.556–10.814 s: xun_list_bg panel (755,112)–(1630,742), 835×587 viewport from (775,136),
        // 12 columns on a 68 pitch, match_scroll_btn thumb, then 牌山代碼 / 鹽字符串 in 3951 inputbox fields.
        void DrawReplayWall(ReplayOverlay state, Rect panel, float k)
        {
            ReplaySlice("xun_list_bg", panel, ReplayListBorder, k);
            var tiles = state.wall;
            var clip = new Rect(panel.x + 20 * k, panel.y + 24 * k, 835 * k, 587 * k);
            float cell = 68 * k, tileWidth = 66 * k, tileHeight = tileWidth * ReplayTileAspect(), pitch = 112 * k, gap = 24 * k;
            float GroupHeight(PaipuReplayer.WallTile[] group) => Mathf.Ceil(group.Length / 12f) * pitch;
            string code = replay.timeline.WallCode(state.hand) ?? "";
            string salt = replay.timeline.WallSalt(state.hand);
            // The code and salt use the narrow SimHei face (about 66 half-width characters per line).
            var codeFace = replayCode ??= Resources.Load<Font>("Majsoul/Font/game") ?? replayBody;
            float boxWidth = 786 * k, lineHeight = 24.2f * k, textSize = 21 * k;
            var codeLines = ReplayWrap(code, codeFace, textSize, boxWidth - 22 * k);
            float codeBox = codeLines.Count * lineHeight + 16 * k;
            float tilesHeight = tiles.Sum(GroupHeight) + gap * (tiles.Length - 1);
            float content = tilesHeight + 62 * k + 29 * k + codeBox + 98 * k + 31 * k + 35 * k + 15 * k;
            var track = new Rect(panel.x + 845 * k, clip.y, 9 * k, clip.height);
            float thumb = Mathf.Max(40 * k, track.height * Mathf.Min(1, clip.height / Mathf.Max(1, content)));
            float max = state.scroll.Input(clip, content, TableUiClock, k, track, thumb);
            if (max > 0)
                ReplaySlice("match_scroll_btn", new Rect(track.x, track.y + (track.height - thumb) * state.scroll.offset / max, track.width, thumb),
                    ReplayThumbBorder, k);
            GUI.BeginGroup(clip);
            float y = -state.scroll.offset;
            for (int group = 0; group < tiles.Length; group++)
            {
                for (int i = 0; i < tiles[group].Length; i++)
                {
                    float top = y + (i / 12) * pitch;
                    if (top + pitch < 0 || top >= clip.height) continue;
                    var tile = tiles[group][i];
                    DrawReplayTile(new Rect((i % 12) * cell, top, tileWidth, tileHeight), tile.tile, WallColor(tile.tint));
                }
                y += GroupHeight(tiles[group]) + gap;
            }
            y += 62 * k - gap;
            ReplayLabel(new Rect(23 * k, y - 20 * k, 200 * k, 40 * k), "牌山代碼：", replayBody, 28 * k, ReplayLight, TextAnchor.MiddleLeft);
            var help = new Rect(186 * k, y - 16.5f * k, 33 * k, 33 * k);
            ReplayImage("what", help);
            var helpHit = ReplayVisibleRow(help, clip.height);
            if (helpHit.height > 0 && TableControl(helpHit, "replay-wall-help"))
                lobby.ShowMediumNotice("牌山代碼", "每張牌以數字加花色表示，赤五寫作 0，依本局記錄的完整牌山排列。鹽字符串由房主端在每局開始時產生。");
            y += 29 * k;
            var codeRect = new Rect(20 * k, y, boxWidth, codeBox);
            ReplaySlice("inputbox", codeRect, ReplayInputBorder, k);
            for (int line = 0; line < codeLines.Count; line++)
                ReplayLabel(new Rect(codeRect.x + 11 * k, y + 8 * k + line * lineHeight, codeRect.width - 22 * k, lineHeight),
                    codeLines[line], codeFace, textSize, ReplayCodeText, TextAnchor.MiddleLeft);
            y += codeBox + 98 * k;
            ReplayLabel(new Rect(23 * k, y - 20 * k, 200 * k, 40 * k), "鹽字符串：", replayBody, 28 * k, ReplayLight, TextAnchor.MiddleLeft);
            y += 31 * k;
            var saltRect = new Rect(20 * k, y, boxWidth, 35 * k);
            ReplaySlice("inputbox", saltRect, ReplayInputBorder, k);
            bool missing = string.IsNullOrEmpty(salt);
            ReplayLabel(new Rect(saltRect.x + 11 * k, y, saltRect.width - 22 * k, saltRect.height), missing ? "此牌譜未記錄" : salt,
                codeFace, textSize, missing ? ReplayName : ReplayCodeText, TextAnchor.MiddleLeft);
            GUI.EndGroup();
        }

        List<string> ReplayWrap(string text, Font face, float size, float width)
        {
            var lines = new List<string>();
            int start = 0;
            while (start < text.Length)
            {
                int end = start + 1;
                while (end < text.Length && ReplayWidth(text.Substring(start, end + 1 - start), face, size) <= width) end++;
                lines.Add(text.Substring(start, end - start));
                start = end;
            }
            if (lines.Count == 0) lines.Add("");
            return lines;
        }

        // The reference panels show flat tile faces; HandTexture's 124×200 render carries the orange
        // back strip in its top 3.5% and a transparent margin in its bottom 7%, so only the face is sampled.
        static readonly Rect ReplayTileFace = new Rect(0, .07f, 1, .895f);

        void DrawReplayTile(Rect rect, string tile, Color tint)
        {
            if (Event.current.type != EventType.Repaint || string.IsNullOrEmpty(tile)) return;
            var previous = GUI.color;
            GUI.color *= tint;
            var texture = table.HandTexture(tile);
            if (texture != null) GUI.DrawTextureWithTexCoords(rect, texture, ReplayTileFace);
            GUI.color = previous;
        }

        // Reference 8.556/10.814 s: own deal yellow, other deals and drawn tiles grey, live tiles white,
        // dora positions blue and ura positions orange.
        static Color WallColor(PaipuReplayer.WallTint tint) => tint switch {
            PaipuReplayer.WallTint.OwnDeal => new Color(1, .90f, .58f),
            PaipuReplayer.WallTint.OtherDeal => new Color(.70f, .70f, .70f),
            PaipuReplayer.WallTint.Spent => new Color(.70f, .70f, .70f),
            PaipuReplayer.WallTint.Dora => new Color32(77, 169, 218, 255),
            PaipuReplayer.WallTint.Ura => new Color32(232, 139, 106, 255),
            _ => Color.white
        };

#if UNITY_EDITOR
        public bool ReviewReplayFonts()
        {
            ReplayStyles();
            return ReplayBrushText.All(replayBrush.HasCharacter) && ReplayDigitText.All(replayDigits.HasCharacter) &&
                ReplayBodyText.All(replayBody.HasCharacter) && "聽牌提示工具列".All(Resources.Load<Font>("Majsoul/Font/game").HasCharacter);
        }
        public void ReviewReplayScrollTo(float offset)
        {
            if (replayOverlay != null) replayOverlay.scroll.Move(offset - replayOverlay.scroll.offset, offset);
        }
        public float ReviewReplayScrollOffset => replayOverlay?.scroll.offset ?? 0;
        public bool ReviewReplayHandsExpanded => replayOverlay?.expanded == true;
        public bool ReviewReplayPopupFading => replayLeaving != null;
        public Vector2 ReviewReplayBarSample { get; private set; }
        public int ReviewReplayChromeDisabledFrames { get => replayChromeDisabledFrames; set => replayChromeDisabledFrames = value; }
#endif
    }
}
