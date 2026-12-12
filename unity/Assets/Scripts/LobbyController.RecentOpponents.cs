using System;
using System.Collections.Generic;
using UnityEngine;

namespace YunJian.Riichi {
    public sealed partial class LobbyController {
        const string RecentDeleteModal = "recent-delete";
        const string RemarkTitle = "設置備註";
        const string RemarkPrivacy = "如有直播或公開遊戲畫面需要，請注意保護隱私資訊";
        const float FriendRowPitch = 186;
        const float FriendViewX = 1103.15f, FriendDeleteX = 1260.3f, FriendButtonWidth = 156;
        const float FriendRankX = 648.02f, FriendRankPitch = 141.9f, FriendRankWidth = 129.36f;
        static readonly float[] FriendFrameBorder = { 58, 59, 52, 52 };
        static readonly float[] FriendDividerBorder = { 102, 0, 22, 0 };
        readonly Dictionary<string, Texture2D> friendArt = new Dictionary<string, Texture2D>();
        readonly NativeScroll friendScroll = new NativeScroll();
        RecentOpponent deletingOpponent;
        string remarkText = "", remarkError = "";
        GUIStyle recentRemarkInput;
        Font friendDetailFont;
#if UNITY_EDITOR
        public Action<string, Font> ReviewRecentText;
#endif

        GUIStyle FriendBrush(int size, TextAnchor align = TextAnchor.MiddleCenter) {
            var style = ProfileSourceLabel(size);
            style.alignment = align;
            return style;
        }

        GUIStyle FriendBody(int size, TextAnchor align = TextAnchor.MiddleCenter) =>
            new GUIStyle(text) { font = body, fontSize = size, alignment = align, wordWrap = false };

        GUIStyle FriendDetail(int size, TextAnchor align = TextAnchor.MiddleCenter) {
            friendDetailFont ??= Resources.Load<Font>("Majsoul/RecentOpponents/fzzzhongk");
            return new GUIStyle(text) { font = friendDetailFont, fontSize = size, alignment = align, wordWrap = false };
        }

        Texture2D FriendTexture(string name) {
            if (!friendArt.TryGetValue(name, out var texture))
                friendArt[name] = texture = Resources.Load<Texture2D>("Majsoul/RecentOpponents/" + name);
            return texture;
        }

        void FriendImage(Rect rect, string name) {
            var texture = FriendTexture(name);
            if (texture != null) GUI.DrawTexture(rect, texture);
        }

        void DrawFriendRowFrame(Rect rect) {
            if (Event.current.type != EventType.Repaint) return;
            var texture = FriendTexture("frame_long");
            if (texture == null) return;

            // frame_long (1024x128) bakes the right separator at x 651-659: a stem whose bright
            // pixels are [653,657) plus a dark fringe, flaring into end caps on the top and bottom
            // borders: x 638-672 in rows 0-9, x 644-666 in rows 119-128. Outside the stem only the
            // flare is copied, so the wave art around it stays the one at the new position.
            const float stemStart = 651, stemEnd = 659, brightCenter = 655;
            const float capStart = 638, capEnd = 672, capTop = 9, bottomStart = 644, bottomEnd = 666, capBottom = 119;
            // Columns [523,557) match the neighbours of [638,672) best (smallest edge difference),
            // so they erase the old separator with the least visible break in the wave pattern.
            const float patchStart = 523;
            float unit = rect.width / texture.width, rowUnit = rect.height / texture.height;
            // The bright stem sits halfway between the visible edge of the three-player rank_bg
            // (opaque to column 225 of 245) and the visible edge of 查看 (btn_small_1 starts at 2 of 156).
            float rankRight = FriendRankX + FriendRankPitch + FriendRankWidth * 225 / 245;
            float viewLeft = FriendViewX + 2 * FriendButtonWidth / 156;
            float shift = (rankRight + viewLeft) / 2 - (rect.x + brightCenter * unit);
            var matrix = GUI.matrix;
            float X(float x) => NativePanel.Pixel(x + targetOffset.x, matrix.m00, matrix.m03) - targetOffset.x;
            float Y(float y) => NativePanel.Pixel(y + targetOffset.y, matrix.m11, matrix.m13) - targetOffset.y;

            // Draws source columns [sourceLeft,sourceRight) x rows [row0,row1) at destination x [left,right).
            void Patch(float left, float right, float sourceLeft, float sourceRight, float row0 = 0, float row1 = 128) {
                var target = Rect.MinMaxRect(X(left), Y(rect.y + row0 * rowUnit), X(right), Y(rect.y + row1 * rowUnit));
                GUI.DrawTextureWithTexCoords(target, texture, new Rect(sourceLeft / texture.width, 1 - row1 / texture.height,
                    (sourceRight - sourceLeft) / texture.width, (row1 - row0) / texture.height));
            }
            float At(float column) => rect.x + column * unit;

            Patch(rect.xMin, rect.xMax, 0, texture.width);
            Patch(At(capStart), At(capEnd), patchStart, patchStart + capEnd - capStart);
            // New separator: the stem keeps its fringe so the seams fall on dark pixels; the caps
            // only cover the border rows.
            Patch(At(stemStart) + shift, At(stemEnd) + shift, stemStart, stemEnd);
            Patch(At(capStart) + shift, At(capEnd) + shift, capStart, capEnd, 0, capTop);
            Patch(At(bottomStart) + shift, At(bottomEnd) + shift, bottomStart, bottomEnd, capBottom, 128);
        }

        void OpenRecentOpponents() {
            friendScroll.Offset = 0;
            Go(ScreenPage.Friends);
            Cue("btn_appear");
        }

        // Timings measured frame by frame in 友人界面参考.mp4 (66.7 fps); nothing scales.
        // Entering: the lobby plays its native "out" tweens with the signs collapsing by 0.16 s;
        // at 0.18 s the lobby UI is gone, the page fades in over 0.16 s and the garden behind it
        // crossfades into the room more slowly (0.28 s). Leaving: the page fades out in 0.12 s,
        // the room holds until goingHome ends (0.17 s), then fades into the garden over 0.4 s
        // while the lobby makes its full entry.
        const float FriendAppearDelay = .18f, FriendFadeIn = .16f, FriendRoomFadeIn = .28f;
        const float FriendSignExit = .16f, FriendFadeOut = .12f, FriendRoomFadeOut = .4f;

        bool FriendFromGarden => outgoing == ScreenPage.Home || outgoing == ScreenPage.Modes;

        float FriendEaseIn(float duration) {
            if (!FriendFromGarden) return 1;
            float rest = 1 - Mathf.Clamp01((Now - transitionStarted - FriendAppearDelay) / duration);
            return 1 - rest * rest * rest * rest;
        }

        float FriendLayerAlpha => FriendEaseIn(FriendFadeIn);

        void DrawFriendBackdrop() {
            float alpha = FriendEaseIn(FriendRoomFadeIn);
            if (alpha < 1) DrawLobbyBackdrop();
            var color = GUI.color;
            GUI.color = new Color(color.r, color.g, color.b, color.a * alpha);
            Image(new Rect(0, 0, Screen.width, Screen.height), "indoor", ScaleMode.ScaleAndCrop);
            GUI.color = color;
        }

        void DrawFriendRoomFade() {
            if (Page != ScreenPage.Home || !IsIndoorList(outgoing)) return;
            float rest = 1 - Mathf.Clamp01((Now - transitionStarted) / FriendRoomFadeOut), alpha = rest * rest * rest * rest;
            if (alpha <= 0) return;
            var color = GUI.color;
            GUI.color = new Color(color.r, color.g, color.b, color.a * alpha);
            Image(new Rect(0, 0, Screen.width, Screen.height), "indoor", ScaleMode.ScaleAndCrop);
            GUI.color = color;
        }

        static bool IsIndoorList(ScreenPage page) => page == ScreenPage.Friends || page == ScreenPage.Spectate;

        void DrawIndoorListPage(Action draw) {
            var color = GUI.color;
            bool interactive = GUI.enabled;
            if (FriendFromGarden && Now - transitionStarted < FriendAppearDelay) {
                GUI.enabled = false;
                gardenLeaving = true;
                DrawGarden();
                gardenLeaving = false;
                GUI.enabled = interactive;
            }
            float alpha = FriendLayerAlpha;
            if (goingHome) alpha *= 1 - Mathf.SmoothStep(0, 1, (Now - homeOutStarted) / FriendFadeOut);
            if (alpha <= 0) return;
            GUI.color = new Color(color.r, color.g, color.b, color.a * alpha);
            GUI.enabled = interactive && alpha >= 1 && !goingHome;
            draw();
            GUI.color = color;
            GUI.enabled = interactive;
        }

        void DrawRecentOpponents() {
            FriendImage(new Rect(bleedLeft, -4, bleedWidth, 163), "bg_1");
            ReturnHeader("好友", FriendBrush(63, TextAnchor.MiddleLeft));

            // UI_Friend/content/bg and page_friend mask, shifted together to centre the frame.
            var panel = new Rect(width / 2 - 765.5f, 153, 1531, 867);
            // The original page dims the room behind the frame (about rgb 28,26,32 over the indoor art).
            // Fill's explicit colour ignores GUI.color, so carry the page fade into it.
            Fill(new Rect(panel.x + 14, panel.y + 14, panel.width - 28, panel.height - 28), new Color(0, 0, 0, .72f * GUI.color.a));
            NativePanel.Slice(FriendTexture("bg_container"), panel, FriendFrameBorder);
            var players = RecentOpponents.Players;
            Label(new Rect(panel.xMax - 380, 187, 337, 56.4f), "最近对战 " + players.Count + "/" + RecentOpponents.Limit,
                FriendBrush(39, TextAnchor.MiddleRight), ProfileRgb(0xe6ba78));
            if (players.Count == 0) {
                Label(new Rect(panel.x + 61, 484, 1418, 171), "暂无最近对战玩家", FriendBody(40), ProfileRgb(0xe6ba78));
                return;
            }

            var view = new Rect(panel.x + 40.25f, 250, 1448, 730.75f);
            float content = players.Count * FriendRowPitch;
            friendScroll.Input(view, content);
            GUI.BeginGroup(view);
            var offset = targetOffset;
            targetOffset += view.position;
            int first = Mathf.FloorToInt(friendScroll.Offset / FriendRowPitch);
            int end = Mathf.Min(players.Count, Mathf.CeilToInt((friendScroll.Offset + view.height) / FriendRowPitch));
            for (int i = first; i < end; i++)
                DrawFriendRow(players[i], i * FriendRowPitch - friendScroll.Offset, view.height);
            targetOffset = offset;
            GUI.EndGroup();
            NativePanel.Scrollbar(view.xMax + 12, view.y, view.height, friendScroll.Offset, content);
        }

        void DrawFriendRow(RecentOpponent opponent, float y, float clipHeight) {
            var card = opponent.card;
            DrawFriendRowFrame(new Rect(7, y + 4, 1426, 175));
            Label(new Rect(15.5f, y + 33.58f, 204.03f, 110.05f), FriendTime(opponent.lastPlayed, DateTimeOffset.UtcNow.ToUnixTimeSeconds()), FriendBody(28), ProfileRgb(0x8c8c8c));
            var skin = CharacterRoster.Skin(card.character, card.skin);
            var portrait = CharacterRoster.DisplayTexture("Skins/" + skin.id + "/smallhead",true) ??
                CharacterRoster.Texture("Skins/400101/smallhead");
            // UI_Friend/templete/head: node 154 x .65, child headframe 220 x .65.
            // Keep the frame texture's full canvas so its opening lines up with the portrait.
            if (portrait != null) GUI.DrawTexture(new Rect(244.4f, y + 39.75f, 100.1f, 100.1f), portrait, ScaleMode.ScaleAndCrop);
            var frame = WardrobeCatalog.Find(card.headFrame);
            var frameArt = (frame?.category == "headFrame" ? WardrobeCatalog.Texture(frame.texture) : null) ??
                WardrobeCatalog.Texture(WardrobeCatalog.Find("headframe_default")?.texture);
            if (frameArt != null) GUI.DrawTexture(new Rect(223.52f, y + 18.46f, 143, 143), frameArt, ScaleMode.ScaleToFit);

            PlayerTitles.DrawTitle(new Rect(375.2f, y + 45.6f, 262.8f, 50.4f), card.titleId, FriendBody(25));
            var nameStyle = FriendBody(25);
            nameStyle.clipping = TextClipping.Clip;
            var name = new Rect(378.5f, y + 108.2f, 239.2f, 39);
            float textWidth = nameStyle.CalcSize(new GUIContent(opponent.DisplayName)).x;
            if (textWidth > name.width) nameStyle.fontSize = Mathf.FloorToInt(nameStyle.fontSize * name.width / textWidth);
            Label(name, opponent.DisplayName, nameStyle, Color.white);
            DrawFriendRank(y, 0, card.Rank(4).level, 4);
            DrawFriendRank(y, FriendRankPitch, card.Rank(3).level, 3);
            string id = card.playerId;
            // 观战 (originally at 1103.15) is hidden, so 查看 takes its slot beside 刪除.
            if (FriendRowButton(new Rect(FriendViewX, y + 58.4f, FriendButtonWidth, 70), clipHeight, "查看", "recent-view-" + id))
                OpenPlayerInfo(opponent);
            if (FriendRowButton(new Rect(FriendDeleteX, y + 57.7f, FriendButtonWidth, 70), clipHeight, "刪除", "recent-delete-" + id)) {
                deletingOpponent = opponent;
                OpenModal(RecentDeleteModal);
            }
        }

        void DrawFriendRank(float y, float x, int level, int players) {
            FriendImage(new Rect(FriendRankX + x, y + 22.91f, FriendRankWidth, 120.38f), "rank_bg");
            RankBadge(new Rect(675.16f + x, y + 41.86f, 84.48f, 84.48f), level, players);
            if (RankRules.Soul(level)) return;
            int stars = RankRules.Stars(level);
            Image(new Rect(687.22f + x, y + 121.12f, 17.69f, 16.9f), stars >= 1 ? "Sprites/Necessary/star" : "Sprites/Necessary/starbg");
            Image(new Rect(665.2f + x, y + 106.65f, 24.76f, 23.65f), stars >= 2 ? "Sprites/Necessary/star" : "Sprites/Necessary/starbg");
            Image(new Rect(643.53f + x, y + 76.76f, 35.38f, 33.79f), stars >= 3 ? "Sprites/Necessary/star" : "Sprites/Necessary/starbg");
        }

        bool FriendRowButton(Rect bounds, float clipHeight, string caption, string id) {
            var visual = ControlRect(bounds, id, advancedStyle.buttonClickScale);
            FriendImage(visual, "btn_small_1");
            ControlLabel(visual, bounds, caption, FriendBrush(42), ProfileRgb(0xe6ba78));
            var visible = Rect.MinMaxRect(bounds.xMin, Mathf.Max(0, bounds.yMin), bounds.xMax, Mathf.Min(clipHeight, bounds.yMax));
            if (visible.height <= 0 || !Hit(visible, id)) return false;
            Pulse(id);
            return true;
        }

        static string FriendTime(long time, long now) {
            long minutes = Math.Max(0, now - time) / 60;
            long hours = minutes / 60;
            if (hours >= 720) return hours / 720 + "个月前\n对战";
            if (hours >= 168) return hours / 168 + "星期前\n对战";
            if (hours >= 24) return hours / 24 + "天前\n对战";
            if (hours > 0) return hours + "小时前\n对战";
            return minutes > 0 ? minutes + "分钟前\n对战" : "刚刚\n对战";
        }

        void DrawRecentDelete() {
            var bounds = ProfileRect(510, 306, 900, 468);
            if (!modalClosing && NativePanel.DismissOutside(bounds, CloseModal)) return;
            NativePanel.ScreenShade(new Color(0, 0, 0, .34f));
            // Same insets as UI_ChangeRemark: the frame's gold line is 21-24 px in on the left
            // but 17-20 px on the right, so a symmetric inset leaves a see-through strip.
            var fill = new Rect(bounds.x + 21.7f, bounds.y + 18, bounds.width - 21.7f - 17, bounds.height - 36);
            DrawProfileFrame(bounds, fill);
            Label(new Rect(bounds.x, bounds.y + 45, bounds.width, 65), "刪除對戰記錄", FriendBrush(44), CharacterGold);
            Label(new Rect(bounds.x + 70, bounds.y + 146, bounds.width - 140, 102),
                "從最近對戰列表刪除「" + deletingOpponent?.DisplayName + "」？", FriendDetail(32), InfoText);
            if (PopupConfirm(new Rect(bounds.center.x - 327, bounds.yMax - 134, 310, 91), "確認", "recent-delete-confirm", style: FriendBrush(42))) {
                RecentOpponents.Delete(deletingOpponent);
                CloseModal();
            }
            if (PopupConfirm(new Rect(bounds.center.x + 17, bounds.yMax - 134, 310, 91), "取消", "recent-delete-cancel", primary: false, style: FriendBrush(42)))
                CloseModal();
        }

        void OpenRemark() {
            remarkText = infoOpponent.remark ?? "";
            remarkError = "";
            OpenInfoDialog("remark");
        }

        void DrawRemark(Rect frame) {
            var background = ProfileRect(409.52f, 199.4f, 1100.96f, 681.2f);
            Slice(background, "Sprites/Necessary/bg");
            Image(ProfileRect(409.52f, 770.6f, 247, 107), "Sprites/Necessary/decorate_left");
            Image(ProfileRect(1114.48f, 773.6f, 396, 104), "Sprites/Necessary/decorate_right");
            Slice(frame, "Sprites/Necessary/frame", 90, false);
            FriendImage(ProfileRect(933, 288.5f, 54, 22), "divider_center");
            NativePanel.Slice(FriendTexture("divider"), ProfileRect(604.49f, 297.43f, 320.43f, 4.15f), FriendDividerBorder);
            NativePanel.Slice(FriendTexture("divider"), ProfileRect(1004.49f, 297.12f, 320.43f, 4.15f), FriendDividerBorder, true);
            Image(ProfileRect(1420, 224.4f, 42, 42), "Sprites/Necessary/btn_close", ScaleMode.ScaleToFit);
            if (Hit(ProfileRect(1402.5f, 206.9f, 77, 77), "infoDialogClose")) { PlayerInfoBack(); return; }

            Label(ProfileRect(700, 206.9f, 520, 80), RemarkTitle, FriendBrush(48), ProfileRgb(0xe6af73));
            Label(ProfileRect(700, 347.3f, 520, 50), infoOpponent.card.name, FriendBody(30), ProfileRgb(0xc3e2ff));
            Label(ProfileRect(547.53f, 428.9f, 755.65f, 50), "當前備註為：" + infoOpponent.remark, FriendDetail(30, TextAnchor.MiddleLeft), ProfileRgb(0x9ba1b2));
            Slice(ProfileRect(550.84f, 477.7f, 822.05f, 64.95f), "Sprites/Common/inputbox");
            // Use a fresh style, including empty high-DPI backgrounds in every state.
            var field = ProfileRect(573.22f, 478.17f, 596.17f, 64);
            if (recentRemarkInput == null) {
                recentRemarkInput = FriendBody(36, TextAnchor.MiddleLeft);
                recentRemarkInput.clipping = TextClipping.Clip;
                foreach (var state in new[] { recentRemarkInput.normal, recentRemarkInput.hover, recentRemarkInput.active,
                    recentRemarkInput.focused, recentRemarkInput.onNormal, recentRemarkInput.onHover,
                    recentRemarkInput.onActive, recentRemarkInput.onFocused })
                    state.textColor = Color.white;
            }
            GUI.SetNextControlName("recent-remark");
            string typed = GUI.TextField(field, remarkText, 256, recentRemarkInput);
#if UNITY_EDITOR
            if (Event.current.type == EventType.Repaint) ReviewRecentText?.Invoke(typed, recentRemarkInput.font);
#endif
            if (typed != remarkText) { remarkText = typed; remarkError = ""; }
            if (remarkText.Length == 0 && GUI.GetNameOfFocusedControl() != "recent-remark")
                Label(field, "無備註（最多7個字）", FriendBody(36, TextAnchor.MiddleLeft), ProfileRgb(0x80838c));
            if (remarkText.Length > 0) {
                var clear = ProfileRect(1314.09f, 484.17f, 52, 52);
                FriendImage(clear, "btn_clear_remark");
                if (Hit(clear, "infoRemarkClear")) { remarkText = ""; remarkError = ""; GUI.FocusControl(null); }
            }
            if (remarkError.Length > 0)
                Label(ProfileRect(550.84f, 540, 752.34f, 50), remarkError, FriendDetail(30, TextAnchor.MiddleLeft), ProfileRgb(0xfb684b));
            Label(ProfileRect(540, 667.9f, 840, 80), RemarkPrivacy, FriendDetail(30), ProfileRgb(0xe8af71));
            if (PopupConfirm(ProfileRect(630.68f, 748.9f, 311.05f, 91.8f), "確認", "infoRemarkSave", style: FriendBrush(42))) {
                if (RecentOpponents.SetRemark(infoOpponent, remarkText, out var updated)) {
                    infoOpponent = updated;
                    GUI.FocusControl(null);
                    infoDialog = "";
                } else remarkError = "備註最多 7 個字";
            }
            if (PopupConfirm(ProfileRect(978.78f, 748.9f, 311.05f, 91.8f), "取消", "infoRemarkCancel", primary: false, style: FriendBrush(42)))
                PlayerInfoBack();
        }
    }
}
