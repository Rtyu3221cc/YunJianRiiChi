using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace YunJian.Riichi {
    [Serializable] public sealed class PublicOpponentMode {
        public string category;
        public int n;
        public ModeTotals totals;
        public BestHand best;
        public HighlightCounts highlights;
        public int[] places;
    }

    [Serializable] public sealed class PublicAchievementCounts { public int gold, silver, bronze; }

    [Serializable] public sealed class PublicOpponentCard {
        public int schema, skin, peak3, peak4;
        public string playerId, name, character, titleId, headFrame;
        public RankState rank3, rank4;
        public PublicAchievementCounts achievements;
        public PublicOpponentMode[] modes;

        public RankState Rank(int players) => (players == 3 ? rank3 : rank4) ?? new RankState();
        public PublicOpponentMode Mode(string category, int players) => modes?.FirstOrDefault(m => m != null && m.category == category && m.n == players);

        public static PublicOpponentCard FromLocal() {
            var record = PlayerRecord.Data;
            return new PublicOpponentCard {
                schema = 1, playerId = record.playerId, titleId = record.title, rank3 = record.rank3,
                rank4 = record.rank4, peak3 = record.peak3, peak4 = record.peak4,
                achievements = TitleAchievements.Medals(record),
                modes = record.modes.Take(6).Select(m => new PublicOpponentMode {
                    category = m.category, n = m.n, totals = m.totals, highlights = m.highlights,
                    best = PublicBest(m.best),
                    places = m.games.Skip(Math.Max(0, m.games.Count - 50)).Select(g => g.place).ToArray()
                }).ToArray()
            };
        }

        static BestHand PublicBest(BestHand best) => best?.Exists == true ? new BestHand {
            tile = best.tile, tiles = best.tiles, melds = best.melds, ron = best.ron, limit = best.limit,
            fanshu = best.fanshu, fu = best.fu, damanguan = best.damanguan, defen = best.defen
        } : null;
    }

    [Serializable] public sealed class RecentOpponent {
        public PublicOpponentCard card;
        public string remark;
        public long lastPlayed;
        public int matches;
        public string DisplayName => string.IsNullOrEmpty(remark) ? card.name : remark;
    }

    public static class RecentOpponents {
        public const int Limit = 120;
        const string PrefKey = "riichi.recentOpponents.v1";

        [Serializable] sealed class RoomCursor { public string room; public int match; }
        [Serializable] sealed class RecordData {
            public List<RecentOpponent> players = new List<RecentOpponent>();
            public List<RoomCursor> processed = new List<RoomCursor>();
        }

        static RecordData persisted, preview;
        static RecordData Data => PlayerRecord.PreviewOnly ? (preview ??= new RecordData()) : (persisted ??= Load());
        public static IReadOnlyList<RecentOpponent> Players => Data.players;

        static RecordData Load() {
            RecordData value;
            try { value = JsonUtility.FromJson<RecordData>(PlayerPrefs.GetString(PrefKey, "{}")) ?? new RecordData(); }
            catch (ArgumentException) { value = new RecordData(); }
            value.players = (value.players ?? new List<RecentOpponent>())
                .Where(p => Valid(p?.card)).OrderByDescending(p => p.lastPlayed)
                .GroupBy(p => p.card.playerId).Select(g => g.First()).Take(Limit).ToList();
            value.processed ??= new List<RoomCursor>();
            return value;
        }

        static bool Valid(PublicOpponentCard card) => card?.schema == 1 && card.playerId?.Length == 9 &&
            card.playerId[0] != '0' && card.playerId.All(c => c >= '0' && c <= '9') && !string.IsNullOrEmpty(card.name);

        static void Commit(RecordData value) {
            if (PlayerRecord.PreviewOnly) { preview = value; return; }
            PlayerPrefs.SetString(PrefKey, JsonUtility.ToJson(value));
            PlayerPrefs.Save();
            persisted = value;
        }

        static string MatchKey(RoomView view) => view?.phase == "result" && view.result?.matchOver == true &&
            view.matchSeq > 0 && !string.IsNullOrEmpty(view.audioRoom) ? view.audioRoom + ":" + view.matchSeq : null;

        static bool AlreadyRecorded(RecordData data, RoomView view) =>
            data.processed.Any(x => x != null && x.room == view.audioRoom && x.match >= view.matchSeq);

        public static string Acknowledgement(RoomView view) {
            string key = MatchKey(view);
            return !PlayerRecord.PreviewOnly && key != null && view.result.recentOpponents?.Length > 0 &&
                AlreadyRecorded(Data, view) ? key : null;
        }

        public static void Record(RoomView view) {
            var cards = view?.result?.recentOpponents;
            if (MatchKey(view) == null || cards == null || cards.Length == 0 || AlreadyRecorded(Data, view)) return;
            var data = Data;
            var old = data.players.ToDictionary(p => p.card.playerId);
            var updated = new List<RecentOpponent>(Limit);
            var seen = new HashSet<string> { PlayerRecord.Data.playerId };
            long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            long lastPlayed = view.result.recentOpponentsAt > 0 ? Math.Min(now, view.result.recentOpponentsAt / 1000) : now;
            foreach (var card in cards) {
                if (!Valid(card) || !seen.Add(card.playerId)) continue;
                old.TryGetValue(card.playerId, out var prior);
                bool newer = prior == null || prior.lastPlayed <= lastPlayed;
                updated.Add(new RecentOpponent { card = newer ? card : prior.card, lastPlayed = newer ? lastPlayed : prior.lastPlayed, remark = prior?.remark ?? "",
                    matches = prior == null ? 1 : (int)Math.Min(int.MaxValue, (long)prior.matches + 1) });
                if (updated.Count == Limit) break;
            }
            updated.AddRange(data.players.Where(p => !seen.Contains(p.card.playerId)));
            var processed = data.processed.Where(x => x != null && x.room != view.audioRoom).ToList();
            processed.Add(new RoomCursor { room = view.audioRoom, match = view.matchSeq });
            try { Commit(new RecordData { players = updated.OrderByDescending(p => p.lastPlayed).Take(Limit).ToList(), processed = processed }); }
            catch (PlayerPrefsException e) { Debug.LogWarning("Recent opponents could not be saved: " + e.Message); }
        }

        public static bool SetRemark(RecentOpponent player, string value, out RecentOpponent updated) {
            updated = player;
            value = (value ?? "").Trim();
            if (value.Length > 256 || value.Any(c => char.IsControl(c) || c == '\u2028' || c == '\u2029') || RemarkLength(value) > 7) return false;
            var data = Data;
            int index = data.players.FindIndex(p => p.card.playerId == player.card.playerId);
            if (index < 0) return false;
            var current = data.players[index];
            var players = new List<RecentOpponent>(data.players);
            players[index] = new RecentOpponent { card = current.card, lastPlayed = current.lastPlayed, matches = current.matches, remark = value };
            Commit(new RecordData { players = players, processed = data.processed });
            updated = players[index];
            return true;
        }

        static int RemarkLength(string value) {
            var elements = StringInfo.GetTextElementEnumerator(value);
            int count = 0, flags = 0;
            bool join = false, leftEmoji = false;
            while (elements.MoveNext()) {
                var element = elements.GetTextElement();
                int cp = element.Length > 1 && char.IsSurrogatePair(element, 0) ? char.ConvertToUtf32(element, 0) : element[0];
                if (cp == 0x200D) { join = leftEmoji; continue; }
                bool flag = cp >= 0x1F1E6 && cp <= 0x1F1FF;
                bool modifier = cp >= 0x1F3FB && cp <= 0x1F3FF || cp == 0xFE0F || cp == 0xFE0E;
                bool emoji = cp >= 0x1F000 && cp <= 0x1FAFF || cp >= 0x2600 && cp <= 0x27BF ||
                    cp == 0xA9 || cp == 0xAE || cp == 0x203C || cp == 0x2049 || cp == 0x2122 || cp == 0x2139;
                if (!(join && emoji) && (!modifier || count == 0) && (!flag || flags % 2 == 0)) count++;
                flags = flag ? flags + 1 : 0;
                leftEmoji = modifier ? leftEmoji : emoji;
                join = leftEmoji && element.EndsWith("\u200D", StringComparison.Ordinal);
            }
            return count;
        }

        public static void Delete(RecentOpponent player) {
            var data = Data;
            Commit(new RecordData { players = data.players.Where(p => p.card.playerId != player.card.playerId).ToList(), processed = data.processed });
        }
    }
}
