using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace YunJian.Riichi
{
    public sealed partial class LobbyController
    {
        const string PaipuFilterModal = "paipu-filter", PaipuNoticeModal = "paipu-notice";
        const string PaipuLoadingText = "載入中...", PaipuEmptyText = "暫無牌譜", PaipuNoResultsText = "沒有符合條件的牌譜";
        const string PaipuFavoriteLimitText = "收藏已達上限", PaipuFavoriteErrorText = "無法更新收藏", PaipuReadErrorText = "牌譜已損壞或遺失";
        const float PaipuFoldedHeight = 214, PaipuCardGap = 20, PaipuExpandTime = .20f;
        const float PaipuEnterLoad = .54f;
        static readonly string[] PaipuTabs = { "總覽", "段位", "友人", "活動", "收藏" };
        static readonly string[] PaipuCategories = { "", "ranked", "friend", "competition" };
        static readonly string[] PaipuDates = { "不限", "今天", "最近一週", "最近一月" };
        static readonly string[] PaipuHands = { "不限", "倍滿以上", "三倍滿以上", "役滿以上" };
        static readonly string[] PaipuSizes = { "三人", "四人" };
        static readonly string[] PaipuPlaces = { "1位", "2位", "3位", "4位" };
        static readonly string[] PaipuStats = { "立直", "榮和", "自摸", "放銃" };
        static readonly string[] PaipuLimitNames = {
            "", "滿貫", "跳滿", "倍滿", "三倍滿", "累計役滿", "役滿",
            "兩倍役滿", "三倍役滿", "四倍役滿", "五倍役滿", "六倍役滿"
        };
        static readonly float[] PaipuHighlightBorder = { 6, 6, 6, 6 }, PaipuChipBorder = { 10, 10, 10, 10 };
        static readonly float[] PaipuViewBorder = { 12, 12, 12, 12 };
        static readonly Color PaipuGold = ProfileRgb(0xe6ba78), PaipuPaper = ProfileRgb(0xefebec);
        static readonly Color PaipuMuted = ProfileRgb(0xb6b3be), PaipuRed = ProfileRgb(0xf06460);

        enum PaipuFilterGroup { Date, Place, Hand, Size }
        struct PaipuFilters
        {
            public int date, places, hand, sizes;
            public bool Active => date != 0 || places != 0 || hand != 0 || sizes != 0;

            public bool Selected(PaipuFilterGroup group, int option)
            {
                switch (group)
                {
                    case PaipuFilterGroup.Date: return date == option;
                    case PaipuFilterGroup.Hand: return hand == option;
                    case PaipuFilterGroup.Place: return (places & (1 << option)) != 0;
                    default: return (sizes & (1 << option)) != 0;
                }
            }

            public void Choose(PaipuFilterGroup group, int option)
            {
                switch (group)
                {
                    case PaipuFilterGroup.Date: date = option; break;
                    case PaipuFilterGroup.Hand: hand = option; break;
                    case PaipuFilterGroup.Place: places ^= 1 << option; break;
                    case PaipuFilterGroup.Size:
                        sizes ^= 1 << option;
                        if (sizes == 1) places &= 0b0111;
                        break;
                }
            }
        }

        sealed class PaipuCard
        {
            public PaipuSummary Summary { get; }
            public PaipuSeatSummary[] Seats { get; }
            public DateTime Ended { get; }
            public int OwnPlace { get; }
            public int Highest { get; }
            public bool Expanded { get; private set; }

            float expandFrom, expandStarted = -10;
            public PaipuCard(PaipuSummary summary)
            {
                Summary = summary;
                Seats = summary.seats.OrderBy(seat => seat.place).ToArray();
                Ended = DateTimeOffset.FromUnixTimeMilliseconds(summary.endedAt).LocalDateTime;
                OwnPlace = Seats.First(seat => seat.seat == summary.ownSeat).place;
                Highest = Seats.Max(seat => PaipuLimit(seat.highest));
            }
            public float Expansion(float now) =>
                Mathf.SmoothStep(expandFrom, Expanded ? 1 : 0, (now - expandStarted) / PaipuExpandTime);
            public float Height(float now) => Mathf.Lerp(PaipuFoldedHeight, Summary.rules.n == 3 ? 340 : 410, Expansion(now));
            public void Toggle(float now)
            {
                expandFrom = Expansion(now);
                expandStarted = now;
                Expanded = !Expanded;
            }
            public void RestoreExpansion() { Expanded = true; expandFrom = 1; }
        }

        readonly NativeScroll paipuScroll = new NativeScroll();
        readonly Dictionary<string, Texture2D> paipuArt = new Dictionary<string, Texture2D>();
        readonly Dictionary<(Font, int, TextAnchor), GUIStyle> paipuStyles = new Dictionary<(Font, int, TextAnchor), GUIStyle>();
        PaipuCard[] paipuIndex = Array.Empty<PaipuCard>(), paipuCards = Array.Empty<PaipuCard>();
        int paipuTab, paipuFavoriteCount;
        bool paipuRefreshPending;
        float paipuLoadingUntil;
        PaipuFilters paipuFilters, paipuDraft;
        string paipuNotice;
        Font paipuBrush, paipuDetail, paipuNameFallback;
        Font PaipuBrush => paipuBrush ??= ProfileSourceLabel(38).font;
        Font PaipuDetail => paipuDetail ??= FriendDetail(28).font;
        bool PaipuLoading => paipuRefreshPending || Now < paipuLoadingUntil;

        void OpenPaipu()
        {
            paipuTab = 0;
            paipuFilters = default;
            paipuIndex = paipuCards = Array.Empty<PaipuCard>();
            paipuFavoriteCount = 0;
            paipuScroll.Offset = 0;
            Go(ScreenPage.Paipu);
            StartPaipuLoad(FriendAppearDelay + PaipuEnterLoad);
            Cue("btn_appear");
        }

        // Called after the replay releases the lobby. The page state lives here across the table session.
        public void ReturnToPaipu()
        {
            wasVisible = true;
            Modal = "";
            modalClosing = false;
            Go(ScreenPage.Paipu);
            paipuLoadingUntil = Now;
            paipuRefreshPending = false;
            RefreshPaipu();
        }

        void StartPaipuLoad(float duration)
        {
            paipuRefreshPending = true;
            paipuLoadingUntil = Now + duration;
        }

        void TickPaipu()
        {
            if (Page != ScreenPage.Paipu || !Visible || goingHome || !paipuRefreshPending || Now < paipuLoadingUntil) return;
            paipuRefreshPending = false;
            RefreshPaipu();
        }

        void SelectPaipuTab(int tab)
        {
            if (tab == paipuTab) return;
            paipuTab = tab;
            paipuScroll.Offset = 0;
            // User 2026-12-15: no imitation network wait. The local index reads in milliseconds.
            if (!paipuRefreshPending) RefreshPaipu();
        }

        void RefreshPaipu()
        {
            var expandedKeys = new HashSet<string>(paipuIndex.Where(card => card.Expanded).Select(card => card.Summary.key));
            long latest = DateTimeOffset.MaxValue.ToUnixTimeMilliseconds();
            paipuIndex = PaipuStore.Default.List().Where(summary => summary.endedAt <= latest)
                .Select(summary => new PaipuCard(summary)).ToArray();
            foreach (var card in paipuIndex)
                if (expandedKeys.Contains(card.Summary.key)) card.RestoreExpansion();
            paipuFavoriteCount = paipuIndex.Count(card => card.Summary.favorite);
            FilterPaipu();
        }

        void FilterPaipu()
        {
            DateTime today = DateTime.Today;
            DateTime earliest = paipuFilters.date == 1 ? today : paipuFilters.date == 2 ? today.AddDays(-6) : today.AddMonths(-1);
            DateTime tomorrow = today.AddDays(1);
            int minimum = paipuFilters.hand == 1 ? 3 : paipuFilters.hand == 2 ? 4 : paipuFilters.hand == 3 ? 5 : 0;
            paipuCards = paipuIndex.Where(card =>
            {
                var summary = card.Summary;
                if (paipuTab == 4 && !summary.favorite) return false;
                if (paipuTab > 0 && paipuTab < 4 && summary.rules.category != PaipuCategories[paipuTab]) return false;
                if (paipuFilters.date != 0 && (card.Ended < earliest || card.Ended >= tomorrow)) return false;
                if (paipuFilters.places != 0 && (paipuFilters.places & (1 << (card.OwnPlace - 1))) == 0) return false;
                if (paipuFilters.sizes != 0 && (paipuFilters.sizes & (1 << (summary.rules.n - 3))) == 0) return false;
                return card.Highest >= minimum;
            }).ToArray();
        }

        static int PaipuLimit(string highest)
        {
            switch (highest?.Replace('满', '滿').Replace('贯', '貫').Replace('计', '計'))
            {
                case "滿貫": return 1;
                case "跳滿": return 2;
                case "倍滿": return 3;
                case "三倍滿": return 4;
                case "累計役滿": return 5;
                case "役滿": return 6;
                case "2倍役滿": case "兩倍役滿": return 7;
                case "3倍役滿": case "三倍役滿": return 8;
                case "4倍役滿": case "四倍役滿": return 9;
                case "5倍役滿": case "五倍役滿": return 10;
                case "6倍役滿": case "六倍役滿": return 11;
                default: return 0;
            }
        }

        static string PaipuTitle(PaipuRules rules)
        {
            string category = rules.category == "ranked" ? "段位場" : rules.category == "competition" ? "比賽場" : "友人場";
            string wind = rules.rounds == 1 ? "東" : rules.rounds == 2 ? "南" : "四風";
            return category + "・" + PaipuSizes[rules.n - 3] + wind;
        }

        void TogglePaipuFavorite(PaipuSummary summary)
        {
            bool saved = PaipuStore.Default.TrySetFavorite(summary.roomId, summary.matchSeq, !summary.favorite, out _);
            RefreshPaipu();
            if (!saved) ShowPaipuNotice(!summary.favorite && paipuFavoriteCount >= PaipuStore.FavoriteLimit
                ? PaipuFavoriteLimitText : PaipuFavoriteErrorText);
        }

        void ViewPaipu(PaipuSummary summary)
        {
            if (!PaipuStore.Default.TryRead(summary.roomId, summary.matchSeq, out _, out _))
            {
                ShowPaipuNotice(PaipuReadErrorText);
                return;
            }
            client.EnterPaipuReplay(summary);
        }

        void DrawPaipuRoomFade()
        {
            if (Page != ScreenPage.Home || outgoing != ScreenPage.Paipu) return;
            float rest = 1 - Mathf.Clamp01((Now - transitionStarted) / FriendRoomFadeOut);
            if (rest <= 0) return;
            var color = GUI.color;
            GUI.color = new Color(color.r, color.g, color.b, color.a * rest * rest * rest * rest);
            Image(new Rect(0, 0, Screen.width, Screen.height), "indoor", ScaleMode.ScaleAndCrop);
            GUI.color = color;
        }

        Texture2D PaipuArt(string asset)
        {
            if (!paipuArt.TryGetValue(asset, out var texture))
                paipuArt[asset] = texture = Resources.Load<Texture2D>("Majsoul/Paipu/" + asset);
            return texture;
        }

        void PaipuImage(Rect r, string asset)
        {
            var texture = PaipuArt(asset);
            if (texture != null) GUI.DrawTexture(r, texture, ScaleMode.ScaleToFit);
        }

        GUIStyle PaipuStyle(Font font, int size, TextAnchor alignment)
        {
            var key = (font, size, alignment);
            if (!paipuStyles.TryGetValue(key, out var style))
                paipuStyles[key] = style = new GUIStyle(text)
                {
                    font = font, fontSize = size, alignment = alignment, wordWrap = false, clipping = TextClipping.Clip
                };
            return style;
        }

        void PaipuLabel(Rect rect, string value, int size, Color color, Font font = null, TextAnchor alignment = TextAnchor.MiddleLeft) =>
            Label(rect, value, PaipuStyle(font ?? body, size, alignment), color);

        void DrawPaipu()
        {
            FriendImage(new Rect(bleedLeft, -4, bleedWidth, 163), "bg_1");
            ReturnHeader("牌譜", PaipuStyle(PaipuBrush, 63, TextAnchor.MiddleLeft));

            float left = (width - 1920) / 2;
            var panel = new Rect(left + 319, 153, 1531, 870);
            var clip = new Rect(panel.x + 48, 201, 1400, 773);
            Fill(new Rect(panel.x + 14, panel.y + 14, panel.width - 28, panel.height - 28),
                new Color(.045f, .034f, .057f, .84f * GUI.color.a));
            NativePanel.Slice(FriendTexture("bg_container"), panel, FriendFrameBorder);

            for (int i = 0; i < PaipuTabs.Length; i++)
            {
                // 4035 tabs: 124-point pitch (the hidden 賽事 slot is closed up). Reference f043 at 20:9:
                // unselected tab_unchoose spans x 63–338, the selected tab_choose (petals, arrow) x 43–373.
                const float scale = 1.19f;
                float cy = 280 + i * 124;
                bool selected = paipuTab == i;
                var art = selected ? new Rect(left + 43, cy - 116 * scale / 2, 277 * scale, 116 * scale)
                    : new Rect(left + 63, cy - 101 * scale / 2, 231 * scale, 101 * scale);
                PaipuImage(art, selected ? "tab_choose" : "tab_unchoose");
                var label = new Rect(left + 63, cy - 50, 231 * scale - 12, 100);
                PaipuLabel(label, PaipuTabs[i], 60, selected ? new Color(.80f, .88f, .47f) : new Color(.549f, .714f, .373f),
                    PaipuBrush, TextAnchor.MiddleCenter);
                if (Hit(new Rect(left + 63, cy - 55, 231 * scale, 110), "paipu-tab-" + i)) SelectPaipuTab(i);
            }

            var funnel = new Rect(panel.xMax - 336, 57, 80, 80);
            PaipuImage(funnel, "button_filter");
            if (Hit(funnel, "paipu-filter", !PaipuLoading))
            {
                paipuDraft = paipuFilters;
                OpenModal(PaipuFilterModal);
            }
            PaipuLabel(new Rect(funnel.xMax + 12, 58, 217, 77),
                "收藏：" + paipuFavoriteCount + "/" + PaipuStore.FavoriteLimit, 36, PaipuGold, PaipuDetail, TextAnchor.MiddleRight);

            clip.yMin += DrawPaipuTags(clip);
            if (PaipuLoading) { DrawPaipuLoading(clip); return; }
            if (paipuCards.Length == 0)
            {
                PaipuLabel(clip, paipuFilters.Active ? PaipuNoResultsText : PaipuEmptyText,
                    36, PaipuMuted, body, TextAnchor.MiddleCenter);
                return;
            }
            DrawPaipuList(clip);
        }

        void DrawPaipuLoading(Rect clip)
        {
            Vector2 center = clip.center - new Vector2(0, 20);
            var matrix = GUI.matrix;
            // RotateAroundPivot ignores the canvas scale; rotate about the flower's scaled screen point.
            Vector3 pivot = matrix.MultiplyPoint3x4(new Vector3(center.x, center.y, 0));
            GUI.matrix = Matrix4x4.TRS(pivot, Quaternion.Euler(0, 0, (Now * 240) % 360), Vector3.one) *
                Matrix4x4.TRS(-pivot, Quaternion.identity, Vector3.one) * matrix;
            PaipuImage(new Rect(center.x - 56, center.y - 56, 112, 112), "flower_nei");
            GUI.matrix = matrix;
            PaipuLabel(new Rect(clip.x, center.y + 61, clip.width, 46), PaipuLoadingText, 30,
                PaipuPaper, body, TextAnchor.MiddleCenter);
        }

        void DrawPaipuList(Rect clip)
        {
            float now = Now;
            float total = -PaipuCardGap;
            foreach (var card in paipuCards) total += card.Height(now) + PaipuCardGap;
            float max = Mathf.Max(0, total - clip.height);
            paipuScroll.Input(clip, total);
            paipuScroll.Offset = Mathf.Clamp(paipuScroll.Offset, 0, max);
            DrawPaipuScrollbar(clip, max);

            Action action = null;
            GUI.BeginGroup(clip);
            var previousOffset = targetOffset;
            targetOffset += clip.position;
            float y = -paipuScroll.Offset;
            foreach (var card in paipuCards)
            {
                if (y >= clip.height) break;
                float h = card.Height(now);
                if (y + h > 0)
                    action = DrawPaipuCard(card, new Rect(0, y, clip.width, h), clip.height, now) ?? action;
                y += h + PaipuCardGap;
            }
            targetOffset = previousOffset;
            GUI.EndGroup();
            action?.Invoke();
        }

        void DrawPaipuScrollbar(Rect clip, float max)
        {
            var rail = new Rect(clip.xMax + 38, clip.y + 13, 9, clip.height - 26);
            NativePanel.Box(new Rect(rail.center.x - 2.5f, rail.y, 5, rail.height), ProfileRgb(0xb58756));
            float fraction = max > 0 ? paipuScroll.Offset / max : 0;
            float knobY = Mathf.Lerp(rail.yMin, rail.yMax, fraction);
            // 4035 Handle (1): scrollpoint petal 38×39 at 1.2.
            PaipuImage(new Rect(rail.center.x - 23, knobY - 23, 46, 47), "scrollpoint");

            var e = Event.current;
            int id = GUIUtility.GetControlID("paipu-scrollbar".GetHashCode(), FocusType.Passive);
            var touch = Rect.MinMaxRect(rail.center.x - 24, clip.yMin, rail.center.x + 24, clip.yMax);
            if (GUI.enabled && max > 0 && e.type == EventType.MouseDown && e.button == 0 && touch.Contains(e.mousePosition))
            {
                GUIUtility.hotControl = id;
                paipuScroll.Offset = Mathf.InverseLerp(rail.yMin, rail.yMax, e.mousePosition.y) * max;
                e.Use();
            }
            if (GUIUtility.hotControl != id) return;
            if (e.type == EventType.MouseDrag)
            {
                paipuScroll.Offset = Mathf.InverseLerp(rail.yMin, rail.yMax, e.mousePosition.y) * max;
                e.Use();
            }
            if (e.rawType == EventType.MouseUp) { GUIUtility.hotControl = 0; e.Use(); }
        }

        Action DrawPaipuCard(PaipuCard card, Rect r, float clipHeight, float now)
        {
            var summary = card.Summary;
            float expansion = card.Expansion(now);
            var color = GUI.color;
            if (expansion < 1) DrawPaipuCardArt(r, "bg_folded");
            if (expansion > 0)
            {
                GUI.color = color * new Color(1, 1, 1, expansion);
                DrawPaipuCardArt(r, summary.rules.n == 3 ? "bg_expanded_3" : "bg_expanded_4");
                GUI.color = color;
            }
            // Reference 「寶牌雙刃・四人東」: the middle dot occupies a full character cell.
            string[] title = PaipuTitle(summary.rules).Split('・');
            var titleStyle = PaipuStyle(body, 32, TextAnchor.MiddleLeft);
            float titleWidth = titleStyle.CalcSize(new GUIContent(title[0])).x;
            PaipuLabel(new Rect(36, r.y + 4, 620, 64), title[0], 32, ProfileRgb(0xfbbb70), body);
            PaipuLabel(new Rect(36 + titleWidth, r.y + 4, 32, 64), "·", 32, ProfileRgb(0xfbbb70), body, TextAnchor.MiddleCenter);
            PaipuLabel(new Rect(68 + titleWidth, r.y + 4, 560, 64), title[1], 32, ProfileRgb(0xfbbb70), body);
            PaipuLabel(new Rect(788, r.y + 6, 290, 60), card.Ended.ToString("yyyy/MM/dd HH:mm", CultureInfo.InvariantCulture),
                26, PaipuMuted, PaipuDetail, TextAnchor.MiddleRight);

            if (expansion < .5f)
            {
                GUI.color = color * new Color(1, 1, 1, 1 - 2 * expansion);
                for (int i = 0; i < card.Seats.Length; i++)
                    DrawPaipuCompactSeat(card.Seats[i], summary.ownSeat, 30 + (i % 2) * 665, r.y + 82 + (i / 2) * 57);
            }
            else
            {
                GUI.color = color * new Color(1, 1, 1, 2 * expansion - 1);
                DrawPaipuDetails(card, r);
            }
            GUI.color = color;

            var star = new Rect(1101, r.y + 6, 69, 61);
            var view = new Rect(1184, r.y + 10, 166, 52);
            var arrow = new Rect(r.width - 79, r.yMax - 53, 66, 48);
            PaipuImage(new Rect(star.center.x - 23, star.center.y - 22, 46, 44), summary.favorite ? "collect_star" : "collect_star_gray");
            NativePanel.Slice(PaipuArt("paipu_button_2"), view, PaipuViewBorder);
            PaipuLabel(view, "查看", 32, PaipuPaper, PaipuBrush, TextAnchor.MiddleCenter);
            // list_unfold points down; the expanded card shows the same art flipped (▲).
            var unfold = PaipuArt("list_unfold");
            if (unfold != null && Event.current.type == EventType.Repaint)
                GUI.DrawTextureWithTexCoords(new Rect(arrow.center.x - 15, arrow.center.y - 8, 30, 16), unfold,
                    card.Expanded ? new Rect(0, 1, 1, -1) : new Rect(0, 0, 1, 1));
            if (PaipuClippedHit(star, clipHeight, "paipu-star-" + summary.key)) return () => TogglePaipuFavorite(summary);
            if (PaipuClippedHit(view, clipHeight, "paipu-view-" + summary.key)) return () => ViewPaipu(summary);
            if (PaipuClippedHit(arrow, clipHeight, "paipu-expand-" + summary.key)) return () => card.Toggle(Now);
            return null;
        }

        void DrawPaipuCardArt(Rect r, string asset)
        {
            if (Event.current.type != EventType.Repaint) return;
            var texture = PaipuArt(asset);
            if (texture == null) return;
            const float header = 73;
            float seam = 1 - 51f / texture.height;
            GUI.DrawTextureWithTexCoords(new Rect(r.x, r.y, r.width, header), texture, new Rect(0, seam, 1, 1 - seam));
            GUI.DrawTextureWithTexCoords(new Rect(r.x, r.y + header, r.width, r.height - header), texture, new Rect(0, 0, 1, seam));
        }

        bool PaipuClippedHit(Rect rect, float height, string id)
        {
            rect.yMin = Mathf.Max(rect.yMin, 0);
            rect.yMax = Mathf.Min(rect.yMax, height);
            return rect.height > 0 && Hit(rect, id);
        }

        void DrawPaipuCompactSeat(PaipuSeatSummary seat, int ownSeat, float x, float y)
        {
            DrawPaipuSeatName(seat, ownSeat, x, y, 447);
            DrawPaipuScore(seat, x + 325, y, x + 453, seat.seat == ownSeat);
        }

        void DrawPaipuDetails(PaipuCard card, Rect r)
        {
            float y = r.y + 77;
            PaipuLabel(new Rect(66, y, 276, 42), "玩家", 28, PaipuMuted, PaipuDetail);
            PaipuLabel(new Rect(371, y, 209, 42), "段位/PT變動", 28, PaipuMuted, PaipuDetail);
            PaipuLabel(new Rect(618, y, 160, 42), "點數", 28, PaipuMuted, PaipuDetail);
            for (int i = 0; i < PaipuStats.Length; i++)
                DrawPaipuStat(PaipuStats[i], i, y, 42, PaipuMuted);

            var summary = card.Summary;
            for (int i = 0; i < card.Seats.Length; i++)
            {
                y = r.y + 127 + i * 65;
                if (y + 49 > r.yMax) break;
                var seat = card.Seats[i];
                DrawPaipuSeatName(seat, summary.ownSeat, 30, y, 314);
                DrawPaipuRank(seat, summary, y);
                DrawPaipuScore(seat, 618, y, 744, seat.seat == summary.ownSeat);
                DrawPaipuStat(seat.riichi.ToString(CultureInfo.InvariantCulture), 0, y, 49, PaipuPaper);
                DrawPaipuStat((seat.wins - seat.tsumo).ToString(CultureInfo.InvariantCulture), 1, y, 49, PaipuPaper);
                DrawPaipuStat(seat.tsumo.ToString(CultureInfo.InvariantCulture), 2, y, 49, PaipuPaper);
                DrawPaipuStat(seat.dealIns.ToString(CultureInfo.InvariantCulture), 3, y, 49, PaipuPaper);
            }
        }

        void DrawPaipuSeatName(PaipuSeatSummary seat, int ownSeat, float x, float y, float highlightWidth)
        {
            if (seat.seat == ownSeat)
                // 4035 binds list_at_the_bottom: a left-pointing bar fading to the right.
                NativePanel.Slice(PaipuArt("list_at_the_bottom"), new Rect(x - 14, y + 2, highlightWidth + 20, 46), new float[] { 20, 0, 1, 0 });
            PaipuLabel(new Rect(x + 11, y, 66, 49), PaipuPlaces[seat.place - 1], 28, seat.seat == ownSeat ? ProfileRgb(0x9be2f4) : ProfileRgb(0x74b1d9), PaipuDetail);
            PaipuName(new Rect(x + 86, y, 230, 49), seat.name);
        }

        void PaipuName(Rect rect, string value)
        {
            if (string.IsNullOrEmpty(value)) return;
            var font = body;
            if (!value.All(font.HasCharacter))
            {
                paipuNameFallback ??= Resources.Load<Font>("Majsoul/Font/resource-names");
                if (paipuNameFallback != null) font = paipuNameFallback;
            }
            var style = PaipuStyle(font, 28, TextAnchor.MiddleLeft);
            if (style.CalcSize(new GUIContent(value)).x > rect.width)
            {
                var chars = StringInfo.ParseCombiningCharacters(value);
                string ellipsis = font.HasCharacter('…') ? "…" : font.HasCharacter('.') ? "..." : "";
                int end = chars.Length - 1;
                while (end > 0 && style.CalcSize(new GUIContent(value.Substring(0, chars[end]) + ellipsis)).x > rect.width) end--;
                value = value.Substring(0, chars[end]) + ellipsis;
            }
            PaipuLabel(rect, value, 28, PaipuPaper, font);
        }

        void DrawPaipuScore(PaipuSeatSummary seat, float x, float y, float limitX, bool own)
        {
            PaipuLabel(new Rect(x, y, 122, 49), seat.score.ToString(CultureInfo.InvariantCulture), 29,
                own ? ProfileRgb(0xffda89) : ProfileRgb(0xc59b4e), PaipuDetail);
            int limit = PaipuLimit(seat.highest);
            if (limit > 0) PaipuLabel(new Rect(limitX, y, 152, 49), PaipuLimitNames[limit], 28, PaipuRed, PaipuDetail);
        }

        void DrawPaipuRank(PaipuSeatSummary seat, PaipuSummary summary, float y)
        {
            var rank = summary.rules.n == 3 ? seat.rank3 : seat.rank4;
            RankBadge(new Rect(366, y - 9, 62, 62), rank.level, summary.rules.n);
            if (!RankRules.Soul(rank.level))
            {
                for (int i = 0; i < 3; i++)
                    ProfileImage(new Rect(430 + 24 * i, y + 13, 23, 23), i < rank.stars ? "Rank/star" : "Rank/starbg");
            }
            if (seat.seat == summary.ownSeat && summary.hasPt)
            {
                string pt = summary.pt.ToString("+0;-0;+0", CultureInfo.InvariantCulture);
                PaipuLabel(new Rect(508, y, 104, 49), pt, 28,
                    summary.pt < 0 ? new Color(.667f, .655f, .663f) : new Color(.302f, .871f, 1), PaipuDetail);
            }
        }

        void DrawPaipuStat(string value, int column, float y, float height, Color color)
        {
            // Reference f043: the four columns sit in a compact block (pitch ≈ 80) under 「立直 / 榮和 / 自摸 / 放銃」.
            float x = 985 + 80 * column;
            PaipuLabel(new Rect(x, y, 64, height), value, 28, color, PaipuDetail, TextAnchor.MiddleCenter);
            if (column < PaipuStats.Length - 1)
                PaipuLabel(new Rect(x + 64, y, 16, height), "/", 25, PaipuMuted, PaipuDetail, TextAnchor.MiddleCenter);
        }

        float DrawPaipuTags(Rect clip)
        {
            if (!paipuFilters.Active) return 0;
            float x = clip.x, y = clip.y;
            bool changed = false;
            foreach (PaipuFilterGroup group in PaipuFilterGroups)
            {
                var options = PaipuFilterOptions(group);
                int first = group == PaipuFilterGroup.Date || group == PaipuFilterGroup.Hand ? 1 : 0;
                for (int i = first; i < options.Length; i++)
                {
                    if (!paipuFilters.Selected(group, i)) continue;
                    string caption = options[i];
                    float w = 55 + 27 * caption.Length;
                    if (x + w > clip.xMax) { x = clip.x; y += 50; }
                    var tag = new Rect(x, y, w, 41);
                    NativePanel.Slice(PaipuArt("filter_conditional_bottom"), tag, PaipuChipBorder);
                    PaipuLabel(new Rect(x + 11, y, w - 43, 41), caption, 26, PaipuPaper, PaipuDetail);
                    PaipuImage(new Rect(tag.xMax - 34, y + 8, 25, 25), "filter_condition_close");
                    if (Hit(tag, "paipu-remove-" + group + "-" + i))
                    {
                        paipuFilters.Choose(group, first == 1 ? 0 : i);
                        changed = true;
                    }
                    x += w + 10;
                }
            }
            if (changed)
            {
                paipuScroll.Offset = 0;
                FilterPaipu();
            }
            return y - clip.y + 52;
        }

        static readonly PaipuFilterGroup[] PaipuFilterGroups = {
            PaipuFilterGroup.Date, PaipuFilterGroup.Place, PaipuFilterGroup.Hand, PaipuFilterGroup.Size
        };
        static readonly string[] PaipuFilterLabels = { "日期", "本人名次", "出現大和", "人數" };

        static string[] PaipuFilterOptions(PaipuFilterGroup group)
        {
            switch (group)
            {
                case PaipuFilterGroup.Date: return PaipuDates;
                case PaipuFilterGroup.Place: return PaipuPlaces;
                case PaipuFilterGroup.Hand: return PaipuHands;
                default: return PaipuSizes;
            }
        }

        void DrawPaipuModal(bool filter)
        {
            float w = filter ? 1350 : 860, h = filter ? 710 : 340;
            var bounds = new Rect((width - w) / 2, (1080 - h) / 2, w, h);
            if (!modalClosing && NativePanel.DismissOutside(bounds, CloseModal)) return;
            var matrix = GUI.matrix;
            var color = GUI.color;
            NativePanel.ScreenShade(new Color(0, 0, 0, .44f));
            var r = Popup(w, h);
            if (filter) DrawPaipuFilter(r);
            else
            {
                PaipuLabel(new Rect(r.x + 43, r.y + 75, r.width - 86, 110), paipuNotice, 40,
                    PaipuPaper, PaipuDetail, TextAnchor.MiddleCenter);
                if (PopupConfirm(new Rect(r.center.x - 137, r.yMax - 115, 274, 80), "確認", "paipu-notice-confirm",
                    style: PaipuStyle(PaipuBrush, 42, TextAnchor.MiddleCenter))) CloseModal();
            }
            GUI.matrix = matrix;
            GUI.color = color;
        }

        void DrawPaipuFilter(Rect r)
        {
            PaipuLabel(new Rect(r.x + 84, r.y + 36, r.width - 168, 76), "篩選", 52, PaipuGold, PaipuBrush, TextAnchor.MiddleCenter);
            float y = r.y + 136;
            foreach (PaipuFilterGroup group in PaipuFilterGroups)
            {
                PaipuLabel(new Rect(r.x + 74, y, 208, 68), PaipuFilterLabels[(int)group], 35, PaipuGold, PaipuBrush);
                var options = PaipuFilterOptions(group);
                int count = group == PaipuFilterGroup.Place && paipuDraft.sizes == 1 ? 3 : options.Length;
                for (int i = 0; i < count; i++)
                {
                    var box = new Rect(r.x + 296 + i * 241, y, 224, 68);
                    bool selected = paipuDraft.Selected(group, i);
                    bool check = group == PaipuFilterGroup.Place || group == PaipuFilterGroup.Size;
                    NativeUiChrome.Button(box, selected);
                    // Multi-select rows use the project's shared checkbox (settings, resource lists):
                    // the dark box, with the green tick when chosen. pop_up_check_box and the 20 px
                    // pop_up_calendar square are not this control and rendered as stray squares.
                    if (check)
                    {
                        var mark = new Rect(box.x + 24, box.center.y - 16, 32, 32);
                        NativePanel.Image("checkbox2", mark);
                        if (selected) NativePanel.Image("check_green", mark);
                    }
                    PaipuLabel(check ? new Rect(box.x + 30, box.y, box.width - 44, box.height) : box, options[i], 31,
                        selected ? ProfileRgb(0x6d2e3a) : PaipuGold, PaipuBrush, TextAnchor.MiddleCenter);
                    if (Hit(box, "paipu-option-" + group + "-" + i)) paipuDraft.Choose(group, i);
                }
                y += 101;
            }

            var style = PaipuStyle(PaipuBrush, 42, TextAnchor.MiddleCenter);
            if (PopupConfirm(new Rect(r.center.x - 296, r.yMax - 122, 259, 86), "重置", "paipu-reset", primary: false, style: style))
                paipuDraft = default;
            if (PopupConfirm(new Rect(r.center.x + 37, r.yMax - 122, 259, 86), "確認", "paipu-apply", style: style))
            {
                paipuFilters = paipuDraft;
                paipuScroll.Offset = 0;
                FilterPaipu();
                CloseModal();
            }
        }

        void ShowPaipuNotice(string message)
        {
            paipuNotice = message;
            OpenModal(PaipuNoticeModal);
        }

#if UNITY_EDITOR
        public IEnumerable<(Font font, string text)> PaipuValidationText()
        {
            foreach (var value in PaipuTabs.Concat(PaipuFilterLabels).Concat(PaipuDates).Concat(PaipuHands)
                .Concat(PaipuSizes).Concat(PaipuPlaces).Concat(new[] { "牌譜", "查看", "篩選", "重置", "確認" }))
                yield return (PaipuBrush, value);
            foreach (var value in PaipuDates.Concat(PaipuHands).Concat(PaipuSizes).Concat(PaipuPlaces).Concat(PaipuStats)
                .Concat(PaipuLimitNames).Concat(new[] { "收藏：0123456789/: +-",
                    "玩家", "段位/PT變動", "點數", PaipuFavoriteLimitText, PaipuFavoriteErrorText, PaipuReadErrorText }))
                yield return (PaipuDetail, value);
            foreach (var value in new[] { PaipuLoadingText, PaipuEmptyText, PaipuNoResultsText, "…", "段位場友人場比賽場・四人東三人南四風" })
                yield return (body, value);
        }
#endif
    }
}
