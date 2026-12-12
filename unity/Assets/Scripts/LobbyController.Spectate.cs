using System;
using System.Globalization;
using System.Linq;
using System.Net.Sockets;
using System.Threading;
using UnityEngine;

namespace YunJian.Riichi
{
    public sealed partial class LobbyController
    {
        const string SpectateWaitModal = "spectate-wait";
        const float SpectateRowPitch = 231;
        static readonly int[] SpectateDelays = { 0, 120, 300, -1 };
        static readonly string[] SpectateLabels = { "无延迟", "2分钟延迟", "5分钟延迟", "禁止观战" };
        static readonly float[] SpectateCellLeft = { 12, 422, 814, 1216 };
        static readonly float[] SpectateCellWidth = { 399, 398, 410, 410 };
        static readonly Vector2[] SpectateStars = {
            new Vector2(-36.5f, 75.5f), new Vector2(-71.5f, 54.5f), new Vector2(-102.5f, 7.5f)
        };
        static readonly float[] SpectateStarScale = { .5f, .7f, 1 };
        readonly NativeScroll spectateScroll = new NativeScroll();
        RoomListing[] spectateRooms = Array.Empty<RoomListing>();
        CancellationTokenSource spectateScan;
        RoomListing pendingSpectate;
        bool preparingOnly, spectateRequest;
        int spectateChoice, spectateAttempt;
        float spectateDeadline, spectateSwitchAt = -10;
        float spectatorReturnedAt = -10;
        float SpectateReturnAlpha => Page == ScreenPage.Spectate && !client.IsSpectating
            ? 1 - Mathf.SmoothStep(0, 1, (Now - spectatorReturnedAt) / .20f) : 0;
        Texture2D spectateRow, spectateSwitchTrack, spectateSwitchKnob;

        void OpenSpectatePage()
        {
            spectateScroll.Offset = 0;
            Go(ScreenPage.Spectate);
            StartSpectateScan();
            Cue("btn_appear");
        }

        internal void ReturnToSpectate(string explanation)
        {
            wasVisible = true;
            OpenSpectatePage();
            spectatorReturnedAt = Now;
            if (!string.IsNullOrEmpty(explanation)) ShowMediumNotice("观战提示", explanation);
        }

        internal void DrawSpectateDeparture(float alpha)
        {
            var color = GUI.color;
            bool enabled = GUI.enabled;
            GUI.enabled = false;
            GUI.color = new Color(color.r, color.g, color.b, color.a * alpha);
            Draw();
            GUI.color = color;
            GUI.enabled = enabled;
        }

        async void StartSpectateScan()
        {
#if UNITY_EDITOR
            if (ReviewSpectateListings != null) { spectateRooms = ReviewSpectateListings; return; }
#endif
            spectateRooms = Array.Empty<RoomListing>();
            var scan = new CancellationTokenSource();
            spectateScan = scan;
            try { await discovery.ScanList(rooms => spectateRooms = rooms, scan.Token); }
            catch (OperationCanceledException) { }
            catch (SocketException) {
                if (spectateScan == scan) ShowMediumNotice("观战提示", "局域网列表暂时无法扫描");
            }
            finally {
                if (spectateScan == scan) spectateScan = null;
                scan.Dispose();
            }
        }

        void CancelSpectateEntry()
        {
            spectateAttempt++;
            spectateRequest = false;
            pendingSpectate = null;
        }

        void StopSpectatePage()
        {
            var scan = spectateScan;
            spectateScan = null;
            scan?.Cancel();
            CancelSpectateEntry();
        }

        void SelectSpectateRoom(RoomListing room)
        {
            if (room.Preparing) {
                client.LobbyJoin(room.endpoint, room.pin, "", room.roomId, true, explanation => {
                    if (Page != ScreenPage.Spectate) return;
                    discovery.RefreshList();
                    ShowMediumNotice("加入房间", explanation);
                });
                return;
            }
            pendingSpectate = room;
            RequestSpectate();
        }

        void RequestSpectate()
        {
            var room = pendingSpectate;
            spectateRequest = true;
            int attempt = ++spectateAttempt;
            client.LobbySpectate(room, reply => {
                if (attempt != spectateAttempt || Page != ScreenPage.Spectate || goingHome) {
                    client.ReleaseSpectator(room.endpoint, reply.spectatorToken);
                    return;
                }
                spectateRequest = false;
                if (reply.code == "SPECTATE_WAIT" && reply.retryAfterMs > 0) {
                    spectateDeadline = Now + Mathf.Max(.05f, reply.retryAfterMs / 1000f);
                    if (Modal != SpectateWaitModal) OpenModal(SpectateWaitModal);
                    return;
                }
                if (reply.ok && reply.state?.spectator == true && !string.IsNullOrEmpty(reply.spectatorToken)) {
                    StopSpectatePage();
                    Modal = "";
                    modalClosing = false;
                    client.EnterSpectatorTable(room.endpoint, reply);
                    return;
                }
                CancelSpectateEntry();
                discovery.RefreshList();
                ShowMediumNotice("观战提示", reply.error ?? "无法进入观战");
            });
        }

        void TickSpectatePage()
        {
            if (Page == ScreenPage.Spectate && Modal == SpectateWaitModal && !modalClosing &&
                pendingSpectate != null && !spectateRequest && Now >= spectateDeadline)
                RequestSpectate();
        }

        void DrawSpectateHeader()
        {
            // UI_Ob/top and its return/text nodes in the 1080-high canvas.
            FriendImage(new Rect(bleedLeft, -4, bleedWidth, 163), "bg_1");
            Image(new Rect(120.26f, 47.79f, 401, 81), "Sprites/Main/img_return1_bg");
            Image(new Rect(12.4f, 21.4f, 135, 134), "Sprites/Main/img_return1", ScaleMode.ScaleToFit);
            Label(new Rect(222.96f, 53.09f, 133, 70.84f), "觀戰", FriendBrush(59, TextAnchor.MiddleLeft), ProfileRgb(0xe4ba86));
            if (Hit(new Rect(3.64f, 22.05f, 182, 142), "back")) Back();
        }

        void DrawSpectatePage()
        {
            DrawSpectateHeader();
            // UI_Ob/content and scrollview/Mask/content. Centre the panel as requested.
            var panel = new Rect(width / 2 - 891.5f, 156, 1783, 866);
            NativePanel.Slice(FriendTexture("bg_container"), panel, FriendFrameBorder);
            DrawSpectateFilter(panel);
            var list = preparingOnly ? spectateRooms.Where(room => room.Preparing).ToArray() : spectateRooms;
            if (list.Length == 0) {
                Label(new Rect(panel.x, 475, panel.width, 150),
                    preparingOnly ? "暂无准备中的房间" : "暂无可观战或加入的房间", FriendBody(40), ProfileRgb(0xd4ac66));
                return;
            }
            var view = new Rect(panel.x + 44.5f, 297, 1673, 680);
            float content = list.Length * SpectateRowPitch;
            spectateScroll.Input(view, content);
            float offset = Mathf.Clamp(spectateScroll.Offset, 0, Mathf.Max(0, content - view.height));
            GUI.BeginGroup(view);
            var before = targetOffset;
            targetOffset += view.position;
            int first = Mathf.FloorToInt(offset / SpectateRowPitch);
            int end = Mathf.Min(list.Length, Mathf.CeilToInt((offset + view.height) / SpectateRowPitch));
            for (int i = first; i < end; i++)
                DrawSpectateRow(list[i], i * SpectateRowPitch - offset, view.height);
            targetOffset = before;
            GUI.EndGroup();
            if (content > view.height) NativePanel.Scrollbar(view.xMax + 17, view.y, view.height, offset, content);
        }

        void DrawSpectateFilter(Rect panel)
        {
            // The replacement toggle occupies the old check_friend slot.
            var slot = new Rect(panel.center.x + 398.5f, panel.y + 49, 408, 75);
            var track = new Rect(slot.x + 12, slot.y + 12, 85, 44);
            spectateSwitchTrack ??= Resources.Load<Texture2D>("Majsoul/Characters/UI/btn_rand_bg");
            spectateSwitchKnob ??= Resources.Load<Texture2D>("Majsoul/Characters/UI/btn_rand_slider");
            if (spectateSwitchTrack != null) GUI.DrawTexture(track, spectateSwitchTrack, ScaleMode.ScaleToFit);
            float t = Mathf.SmoothStep(0, 1, Mathf.Clamp01((Now - spectateSwitchAt) / .15f));
            float position = preparingOnly ? t : 1 - t;
            if (position > 0)
                Fill(new Rect(track.x + 2, track.center.y - 14, track.width - 4, 28),
                    new Color(.72f, .46f, .19f, .97f * position * GUI.color.a), 13);
            if (spectateSwitchKnob != null)
                GUI.DrawTexture(new Rect(track.x + 4 + 38 * position, track.y + 4, 38, 36), spectateSwitchKnob, ScaleMode.ScaleToFit);
            Label(new Rect(slot.x + 108, slot.y + 7, 300, 56), "只查看准备的房间",
                FriendBody(34, TextAnchor.MiddleLeft), ProfileRgb(0xd4ac66));
            if (Hit(slot, "spectate-preparing-only")) {
                preparingOnly = !preparingOnly;
                spectateSwitchAt = Now;
                spectateScroll.Offset = 0;
            }
        }

        void DrawSpectateRow(RoomListing room, float y, float clipHeight)
        {
            var bounds = new Rect(7, y + 15, 1636, 209);
            spectateRow ??= Resources.Load<Texture2D>("Majsoul/Spectate/OB_bg");
            if (spectateRow != null) {
                if (room.n == 4) GUI.DrawTexture(bounds, spectateRow);
                else {
                    // The source row contains four baked cell borders. Keep three and the original outer right edge.
                    const float rightEdge = 8;
                    var cells = new Rect(bounds.x, bounds.y, bounds.width - rightEdge, bounds.height);
                    GUI.DrawTextureWithTexCoords(cells, spectateRow, new Rect(0, 0, .75f, 1));
                    GUI.DrawTextureWithTexCoords(new Rect(cells.xMax, bounds.y, rightEdge, bounds.height),
                        spectateRow, new Rect(1 - 5f / 1024, 0, 5f / 1024, 1));
                }
            }
            string mode = room.category == "ranked" ? "段位場" : room.category == "competition" ? "比賽場" : "友人場";
            string length = room.rounds == 1 ? "東" : room.rounds == 4 ? "整莊" : "南";
            Label(new Rect(43, y + 25, 575, 40), mode + "·" + (room.n == 3 ? "三人" : "四人") + length,
                FriendBody(36, TextAnchor.MiddleLeft), ProfileRgb(0xd4ac66));
            long timestamp = room.Preparing ? room.createdAt : room.startedAt;
            string time = timestamp > 0 && timestamp < 253402214400000L
                ? DateTimeOffset.FromUnixTimeMilliseconds(timestamp).ToLocalTime().ToString("HH:mm", CultureInfo.InvariantCulture) : "";
            if (room.Preparing)
                Label(new Rect(1214, y + 24, 284, 40), "準備中 " + room.players.Length + "/" + room.n,
                    FriendBody(36, TextAnchor.MiddleRight), ProfileRgb(0xd4ac66));
            Label(new Rect(1523, y + 24, 99, 40), time, FriendBody(36, TextAnchor.MiddleLeft), ProfileRgb(0x555f77));
            foreach (var seat in room.players) DrawSpectateSeat(seat, room.n, y + 58);
            // The clipped portion of a row must never accept a click outside the mask.
            float top = Mathf.Max(0, bounds.y), bottom = Mathf.Min(clipHeight, bounds.yMax);
            if (bottom > top && Hit(new Rect(bounds.x, top, bounds.width, bottom - top),
                "spectate-room-" + room.roomId, !spectateRequest)) SelectSpectateRoom(room);
        }

        void DrawSpectateSeat(RoomListingSeat seat, int n, float y)
        {
            float center = SpectateCellLeft[seat.seat] + SpectateCellWidth[seat.seat] / 2;
            if (n == 3) center = 7 + (center - 7) * (1628f / 1227);
            float rankX = center - 98.3f, rankY = y + 78.3f;
            const float rankScale = .55f;
            int level = Mathf.Clamp(n == 3 ? seat.rank3 : seat.rank4, 0, 64);
            FriendImage(new Rect(rankX - 127.5f * rankScale, rankY - 126.5f * rankScale, 245 * rankScale, 228 * rankScale), "rank_bg");
            RankBadge(new Rect(rankX - 76.1f * rankScale, rankY - 90.6f * rankScale, 160 * rankScale, 160 * rankScale), level, n);
            if (!RankRules.Soul(level)) {
                for (int i = 0; i < SpectateStars.Length; i++) {
                    var at = SpectateStars[i] * rankScale;
                    float scale = rankScale * SpectateStarScale[i];
                    var size = new Vector2(67 * scale, 64 * scale);
                    var r = new Rect(new Vector2(rankX, rankY) + at - size / 2, size);
                    Image(r, "Sprites/Necessary/" + (i < RankRules.Stars(level) ? "star" : "starbg"));
                }
            }
            float titleLeft = center - (seat.seat == 0 ? 54.1f : 64.7f);
            PlayerTitles.DrawTitle(new Rect(titleLeft, y + 35, 234, 45), seat.titleId, FriendBody(25));
            var name = FriendBody(25, TextAnchor.MiddleLeft);
            name.clipping = TextClipping.Clip;
            Label(new Rect(center - 44.1f, y + 105.2f, 200, 39), seat.name, name);
        }

        void DrawSpectateWait()
        {
            // UI_WaitOb/root is centred with a 20-unit downward offset.
            float x = width / 2;
            const float y = 560;
            var panel = new Rect(x - 275, y - 175, 550, 350);
            var hitBounds = new Rect(panel.x - 24, panel.y - 4, panel.width + 42, panel.height + 37);
            if (!modalClosing && NativePanel.DismissOutside(hitBounds, CloseModal)) return;
            var color = GUI.color;
            float age = Now - (modalClosing ? closeStarted : modalStarted);
            GUI.color = new Color(color.r, color.g, color.b, color.a *
                (modalClosing ? 1 - Mathf.Clamp01(age / .15f) : Mathf.Clamp01(age / .12f)));
            Slice(panel, "Sprites/Necessary/bg", 30);
            Image(new Rect(panel.x, panel.yMax - 84.76f, 193.35f, 83.76f), "Sprites/Necessary/decorate_left");
            Image(new Rect(panel.xMax - 309.98f, panel.yMax - 82.41f, 309.98f, 81.41f), "Sprites/Necessary/decorate_right");
            NativePanel.Slice(Art("Sprites/Necessary/frame"), new Rect(panel.x - 23.58f, panel.y - 19.29f, 591.23f, 386.74f),
                new[] { 90f, 90f, 90f, 90f });
            var ink = ProfileRgb(0xd6d1d1);
            Label(new Rect(x - 218, y - 106, 455, 48), "距離觀戰開始還剩：", FriendBody(40, TextAnchor.MiddleLeft), ink);
            int seconds = Mathf.Max(0, Mathf.CeilToInt(spectateDeadline - Now));
            Label(new Rect(x - 149, y - 30, 162, 67), seconds.ToString(CultureInfo.InvariantCulture),
                FriendBody(60, TextAnchor.MiddleRight), ink);
            Label(new Rect(x + 26, y - 12, 189, 41), "秒", FriendBody(41, TextAnchor.MiddleLeft), ink);
            var confirm = new Rect(x - 96, y + 66.25f, 192, 72.7f);
            NativePanel.Slice(Art("Sprites/Necessary/button_light"), confirm, new[] { 50f, 0f, 50f, 0f });
            Label(new Rect(confirm.x + 17, confirm.y - 2.5f, 161, 72.7f), "確認", FriendBrush(40), ProfileRgb(0x6d2e3a));
            Image(new Rect(x + 215.5f, y - 159.6f, 42, 42), "Sprites/Necessary/btn_close");
            if (Hit(confirm, "spectate-wait-confirm") ||
                Hit(new Rect(x + 198, y - 177.1f, 77, 77), "spectate-wait-close")) CloseModal();
            GUI.color = color;
        }

#if UNITY_EDITOR
        RoomListing[] ReviewSpectateListings;
        public void ReviewLoadSpectateListings(RoomListing[] listings) {
            ReviewSpectateListings = listings;
            spectateRooms = listings;
        }
        public void ReviewSpectateWait(float seconds) {
            spectateDeadline = Now + seconds;
            OpenModal(SpectateWaitModal);
        }
        public int ReviewSpectateChoice => SpectateDelays[spectateChoice];
#endif
    }
}
