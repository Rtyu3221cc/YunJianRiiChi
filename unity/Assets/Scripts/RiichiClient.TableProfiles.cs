using System;
using UnityEngine;

namespace YunJian.Riichi
{
    public partial class RiichiClient
    {
        // Offsets from UI_DesktopInfo/container_player_[0-3]/btn_head.
        // These are the icon centres after applying each child's pivot and scale.
        static readonly Vector2[] InfoOffsets = {
            new Vector2(60.5f, -129.35f), new Vector2(-96.15f, 134.35f),
            new Vector2(-60.54f, 158.35f), new Vector2(54.33f, 138.86f)
        };
        static readonly Vector2[] ChangeOffsets = {
            Vector2.zero, new Vector2(11.35f, 133), new Vector2(38.97f, 157.05f), new Vector2(179.35f, 138.85f)
        };
        Texture2D playerInfoIcon, changeSeatIcon;
        int tableProfileSeat = -1, pendingProfileSeat = -1, profileRequestId;
        bool profileRequestInFlight;
        bool ProfilesBlockTable => tableProfileSeat >= 0 || pendingProfileSeat >= 0 || NativePanel.DismissedPointer;
        public RoomView TableView => replay?.view ?? spectatorState ?? State;
        float TableUiClock => lobby.TableOverlayClock;

        Vector2 TablePortraitAnchor(RoomView view, int physical)
        {
            float w = viewport.Width, h = viewport.Height;
            if (!view.spectator) return TableEmotes.PortraitAnchor(physical, w, h);
            float k = h / 1080;
            // The prefab anchors use centre, sides at 90% height and top at 60% height.
            // Side anchors include the insets measured in the wide reference.
            Vector2 center;
            switch (physical) {
                case 0: center = new Vector2(w / 2 - 514.7f * k, h / 2 + 240 * k); break;
                case 1: center = new Vector2(w - 223.2f * k, h * .1f + 233.81f * k); break;
                case 2: center = new Vector2(w / 2 + 474.4f * k, h * .4f - 334.82f * k); break;
                default: center = new Vector2(170.01f * k, h * .1f + 233.93f * k); break;
            }
            return center - new Vector2(31, 31);
        }

        static bool CanViewCard(RoomView view, int seat) => !view.replay && !view.players[seat].bot && (view.spectator || seat != view.you);
        static bool CanSwitchSeat(RoomView view, int seat) => view.spectator && seat != view.you;
        Rect ProfilePortrait(RoomView view, int seat) =>
            new Rect(TablePortraitAnchor(view, TableRenderer.PhysicalSeat(seat, view.you)) - new Vector2(3, 3), new Vector2(68, 68));

        // HUD name plate under the avatar: UI_DesktopInfo container_name at the HUD's .55 canvas factor.
        static void TableNamePlate(RoomView view, int seat, Vector2 anchor, out Rect frame, out Rect name, out Rect title)
        {
            const float k = .55f;
            var equipped = WardrobeRuntime.Item(view, seat, "headFrame");
            bool custom = equipped != null && equipped.id != "headframe_default";
            frame = custom ? WardrobeCatalog.AvatarFrameRect(new Rect(anchor.x, anchor.y, 62, 62), equipped)
                : new Rect(anchor.x - 3, anchor.y - 3, 68, 68);
            float cx = anchor.x + 31, nameTop = Mathf.Max(anchor.y + 66, frame.yMax + 2 * k);
            name = new Rect(cx - 162 * k / 2, nameTop, 162 * k, 27 * k);
            title = new Rect(cx - 187 * k / 2, name.yMax, 187 * k, 36 * k);
        }

        Rect PortraitAction(RoomView view, int seat, bool change)
        {
            int physical = TableRenderer.PhysicalSeat(seat, view.you);
            float k = viewport.Height / 1080;
            var size = new Vector2(84.7f, 84.7f) * k;
            var avatar = ProfilePortrait(view, seat).center;
            // User rule (spectate review): a lone action sits centred directly under the avatar.
            // AI seats and replays offer only the camera; a normal game offers only info.
            bool lone = change ? !CanViewCard(view, seat) : !CanSwitchSeat(view, seat);
            Vector2 offset;
            if (physical == 0)
            {
                // The bottom seat has the hand below it: the original row above the avatar.
                offset = (change ? ChangeOffsets : InfoOffsets)[0];
                if (lone) offset.x = 0;
                return new Rect(avatar + offset * k - size / 2, size);
            }
            // Top and side seats share the top seat's original row (container_player_2), which
            // clears our name plate. The side seats' own offsets put icons over the name/title.
            offset = (change ? ChangeOffsets : InfoOffsets)[2];
            if (lone) offset.x = 0;
            TableNamePlate(view, seat, TablePortraitAnchor(view, physical), out _, out _, out var title);
            float y = Mathf.Max(avatar.y + offset.y * k, title.yMax + 4 * k + size.y / 2);
            return new Rect(new Vector2(avatar.x + offset.x * k, y) - size / 2, size);
        }

        bool CloseTableProfileMenu()
        {
            bool existed = tableProfileSeat >= 0 || pendingProfileSeat >= 0;
            tableProfileSeat = pendingProfileSeat = -1;
            profileRequestInFlight = false;
            profileRequestId++;
            if (lobby.TableProfileWaiting) lobby.CloseModal();
            return existed;
        }

        void UpdateTableProfile()
        {
            var view = TableView;
            if (view?.spectator != true && (!active || introduction.Active)) {
                if (tableProfileSeat >= 0 || pendingProfileSeat >= 0) CloseTableProfileMenu();
                return;
            }
            if (view == null || (!view.replay && view.phase != "play" && view.phase != "reaction") || page == "settings") {
                if (tableProfileSeat >= 0 || pendingProfileSeat >= 0) CloseTableProfileMenu();
                return;
            }
            if (view.replay || pendingProfileSeat < 0) return;
            if (!lobby.TableProfileWaiting) { CloseTableProfileMenu(); return; }
            if (profileRequestInFlight) return;
            int seat = pendingProfileSeat;
            if (seat >= view.players.Length || !CanViewCard(view, seat)) { CloseTableProfileMenu(); return; }
            profileRequestInFlight = true;
            int requestId = profileRequestId, playerGeneration = generation;
            string credential = spectatorToken, room = view.audioRoom;
            StartCoroutine(SpectatorRequestAt(view.spectator ? spectatorEndpoint : endpoint, new SpectatorRequest {
                op = "playerCard", seat = seat, spectatorToken = view.spectator ? credential : null,
                token = view.spectator ? null : token, seq = view.spectator ? spectatorSeq : 0
            }, reply => {
                if (requestId != profileRequestId) return;
                pendingProfileSeat = -1;
                profileRequestInFlight = false;
                if (!lobby.TableProfileWaiting) return;
                var current = TableView;
                if (generation != playerGeneration || credential != spectatorToken || current == null || current.audioRoom != room ||
                    current.matchSeq != view.matchSeq || current.you != view.you ||
                    seat >= current.players.Length || !CanViewCard(current, seat) ||
                    (current.phase != "play" && current.phase != "reaction") ||
                    page == "settings") { lobby.CloseModal(); return; }
                var card = reply.ok ? reply.publicCard : null;
                // Older hosts have no playerCard operation. The same public identity is already in the HUD.
                if (!view.spectator && !reply.ok && string.IsNullOrEmpty(reply.code) && !reply.networkError)
                    card = FallbackTableCard(current.players[seat]);
                if (card == null || string.IsNullOrEmpty(card.name)) {
                    lobby.ShowMediumNotice("玩家資料", reply.error ?? "暫時無法取得玩家資料");
                    return;
                }
                lobby.FinishTablePlayerInfo(card);
            }));
        }

        static PublicOpponentCard FallbackTableCard(PlayerView player) => new PublicOpponentCard {
            schema = 1, name = player.name, character = player.character, skin = player.skin,
            titleId = player.profile?.titleId ?? PlayerTitles.Default, headFrame = player.wardrobe?.headFrame,
            rank3 = new RankState { level = RankRules.Level(player, 3) },
            rank4 = new RankState { level = RankRules.Level(player, 4) }
        };

        void DismissTableProfileOutside(RoomView view)
        {
            if (tableProfileSeat < 0 && pendingProfileSeat < 0) return;
            int seat = tableProfileSeat >= 0 ? tableProfileSeat : pendingProfileSeat;
            if (seat >= view.players.Length) { CloseTableProfileMenu(); return; }
            NativePanel.DismissOutside(point => ProfilePortrait(view, seat).Contains(point) ||
                (tableProfileSeat >= 0 && (CanViewCard(view, seat) && PortraitAction(view, seat, false).Contains(point) ||
                 CanSwitchSeat(view, seat) && PortraitAction(view, seat, true).Contains(point))),
                () => CloseTableProfileMenu());
        }

        void DrawTableProfileTarget(RoomView view, int seat, Vector2 anchor)
        {
            if (!CanViewCard(view, seat) && !CanSwitchSeat(view, seat)) return;
            if (tableProfileSeat >= 0 && tableProfileSeat != seat || pendingProfileSeat >= 0) return;
            if (!TableControl(new Rect(anchor.x - 3, anchor.y - 3, 68, 68), "table-head-" + seat)) return;
            if (tableProfileSeat == seat) CloseTableProfileMenu();
            else {
                CancelHandDrag(false);
                tableProfileSeat = seat;
            }
        }

        void DrawTableProfileMenu(RoomView view)
        {
            int seat = tableProfileSeat;
            if (seat < 0 || seat >= view.players.Length) return;
            playerInfoIcon ??= Resources.Load<Texture2D>("Majsoul/Spectate/checkinfo");
            changeSeatIcon ??= Resources.Load<Texture2D>("Majsoul/Spectate/OB_icon");
            if (CanViewCard(view, seat) && TableProfileIcon(PortraitAction(view, seat, false), playerInfoIcon, "table-info-" + seat)) {
                tableProfileSeat = -1;
                pendingProfileSeat = seat;
                profileRequestId++;
                lobby.OpenTablePlayerInfo(view.n);
                return;
            }
            if (CanSwitchSeat(view, seat) && TableProfileIcon(PortraitAction(view, seat, true), changeSeatIcon, "table-view-" + seat))
            {
                if (view.replay) ChangeReplaySeat(seat);
                else ChangeSpectatorSeat(seat);
            }
        }

        bool TableProfileIcon(Rect bounds, Texture2D icon, string id)
        {
            if (icon != null) GUI.DrawTexture(bounds, icon, ScaleMode.ScaleToFit);
            return TableControl(bounds, id);
        }

        bool TableControl(Rect bounds, string id)
        {
            var a = GUI.matrix.MultiplyPoint3x4(bounds.min);
            var b = GUI.matrix.MultiplyPoint3x4(bounds.max);
            var hit = Rect.MinMaxRect(a.x, a.y, b.x, b.y);
            uiButtons.Add(hit);
#if UNITY_EDITOR
            if (GUI.enabled) reviewTableControls[id] = hit;
            if (GUI.enabled && reviewTablePress == id && !NativePanel.DismissedPointer) {
                reviewTablePress = null;
                return true;
            }
#endif
            return NativePanel.Hit(bounds);
        }

#if UNITY_EDITOR
        readonly System.Collections.Generic.Dictionary<string, Rect> reviewTableControls =
            new System.Collections.Generic.Dictionary<string, Rect>();
        string reviewTablePress;
        public Rect ReviewTableTarget(string id) => reviewTableControls.TryGetValue(id, out var rect) ? rect : default;
        // Screen-space avatar and title plate for a seat in the current table view.
        public bool ReviewSeatPlate(int seat, out Rect avatar, out Rect title)
        {
            avatar = title = default;
            var view = TableView;
            if (view == null || seat < 0 || seat >= view.players.Length) return false;
            var anchor = TablePortraitAnchor(view, TableRenderer.PhysicalSeat(seat, view.you));
            TableNamePlate(view, seat, anchor, out _, out _, out var plate);
            Rect Screen(Rect r) { var a = viewport.Matrix.MultiplyPoint3x4(r.min); var b = viewport.Matrix.MultiplyPoint3x4(r.max); return Rect.MinMaxRect(a.x, a.y, b.x, b.y); }
            avatar = Screen(ProfilePortrait(view, seat));
            title = Screen(plate);
            return true;
        }
        public void ReviewTablePress(string id) => reviewTablePress = id;
        public int ReviewProfileSeat => tableProfileSeat;
#endif
    }
}
