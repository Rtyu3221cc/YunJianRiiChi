using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace YunJian.Riichi
{
    // A single forward cursor is cached. Seeking backwards rebuilds just the target hand.
    // Each view owns its arrays, so rendering may retain it while the cursor advances.
    public sealed class PaipuReplayer
    {
        public enum WallTint { OwnDeal, OtherDeal, Live, Spent, Dead, Dora, Ura }
        public readonly struct WallTile
        {
            public readonly int index;
            public readonly string tile;
            public readonly WallTint tint;
            internal WallTile(int index, string tile, WallTint tint)
            { this.index = index; this.tile = tile; this.tint = tint; }
        }

        public sealed class HandSummary
        {
            public readonly int round, honba;
            public readonly string outcome;
            public readonly IReadOnlyList<SettlementRow> rows;
            public readonly IReadOnlyList<string> dora;

            internal HandSummary(int round, int honba, string outcome, SettlementRow[] rows, string[] dora)
            {
                this.round = round;
                this.honba = honba;
                this.outcome = outcome;
                this.rows = Array.AsReadOnly(rows);
                this.dora = Array.AsReadOnly(dora);
            }
        }

        public sealed class SettlementRow
        {
            public readonly string kind, name, limit, tile;
            public readonly int seat, delta;
            public readonly IReadOnlyList<string> tiles, melds, ura;
            public bool IsWin => kind == "ron" || kind == "tsumo";

            internal SettlementRow(string kind, int seat, string name, int delta, JsonElement win = default)
            {
                this.kind = kind;
                this.seat = seat;
                this.name = name;
                this.delta = delta;
                limit = Null(win) ? null : Str(win, "limit");
                tile = Null(win) ? null : Str(win, "tile");
                tiles = Array.AsReadOnly(Null(win) ? Array.Empty<string>() : Strings(win, "tiles"));
                melds = Array.AsReadOnly(Null(win) ? Array.Empty<string>() : Strings(win, "melds"));
                ura = Array.AsReadOnly(Null(win) ? Array.Empty<string>() : Strings(win, "ura"));
            }
        }

        const int Reserve = 14, DealSize = 13, AudioLimit = 24, LogLimit = 12;
        static readonly string[] Winds = { "東", "南", "西", "北" };
        readonly int n, rounds, aiLevel, start, initialDealer;
        readonly long startedAt;
        readonly string category;
        readonly bool red;
        readonly PlayerView[] identities;
        readonly Hand[] hands;
        readonly StandingView[] standings;
        readonly int[] handAt;
        Cursor cursor;

        public string RoomId { get; }
        public int MatchSeq { get; }
        public int Seats => n;
        public int FrameCount => handAt.Length;
        public int HandCount => hands.Length;
        public IEnumerable<PlayerView> Appearances => identities;

        sealed class Hand
        {
            public int first, seq, round, dealer, honba, sticks, audioStart;
            public long dealtAt;
            public string[] wall;
            public string salt, wallCode;
            public HandSummary summary;
            public int[] scores;
            public PlayerView[] occupants;
            public Step[] steps;
            public int[][] turns;
            public JsonElement result;
        }

        sealed class Step
        {
            public string kind;
            public JsonElement[] args;
            public JsonElement changes;
            public int version;
            public long[] times;
        }

        sealed class Seat
        {
            public PlayerView identity;
            public readonly List<string> tiles = new List<string>(), opening = new List<string>(), melds = new List<string>();
            public readonly List<RiverTile> river = new List<RiverTile>();
            public int score, wind, riichi, riichiOrder, nuki;
            public string drawn;
            public bool ready, furiten;
            public WaitDetail[] details = Array.Empty<WaitDetail>();
            public string[] waits = Array.Empty<string>();
        }

        sealed class Cursor
        {
            public Hand hand;
            public int next, seq, turn, remaining, sticks;
            public Seat[] seats;
            public string phase = "play";
            public readonly List<int> indicators = new List<int> { 4 }, movedIntoReserve = new List<int>();
            public readonly List<PublicSound> audio = new List<PublicSound>();
            public readonly List<string> log = new List<string>();
            public PendingView pending;
            public LastDiscard last;
            public ResultView result;
            public bool[] spent;
        }

        public PaipuReplayer(string json)
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            Require(Int(root, "v") == 1, "Unknown paipu version.");
            RoomId = Str(root, "roomId");
            MatchSeq = Int(root, "matchSeq");
            startedAt = root.GetProperty("startedAt").GetInt64();
            var rules = root.GetProperty("rules");
            n = Int(rules, "n"); rounds = Int(rules, "rounds"); aiLevel = Int(rules, "aiLevel");
            start = Int(rules, "start"); initialDealer = Int(rules, "initialDealer");
            category = Str(rules, "category"); red = Bool(rules, "red");
            Require(n == 3 || n == 4, "Invalid seat count.");
            var occupants = Items(root, "seats").Select(ReadIdentity).ToArray();
            Require(occupants.Length == n, "Invalid starting seats.");
            identities = occupants.Concat(Items(root, "replacements").Select(ReadIdentity)).ToArray();
            standings = Items(root, "standings").Select(s => new StandingView {
                seat = Int(s, "seat"), place = Int(s, "place"), score = Int(s, "score"),
                bot = identities[Int(s, "identity")].bot,
                stats = new SeatStats {
                    riichi = Int(s, "riichi"), wins = Int(s, "wins"), tsumo = Int(s, "tsumo"),
                    dealIns = Int(s, "dealIns"), highest = Str(s, "highest")
                }
            }).ToArray();

            var frameHands = new List<int>();
            var timeline = new List<Hand>();
            foreach (var h in Items(root, "hands"))
            {
                Require(Int(h, "layout") == 1, "Unknown wall layout.");
                string wall = Str(h, "wall");
                Require(wall?.Length == (n == 3 ? 216 : 272), "Invalid wall length.");
                var hand = new Hand {
                    first = frameHands.Count, seq = Int(h, "handSeq"), round = Int(h, "round"), dealer = Int(h, "dealer"),
                    honba = Int(h, "honba"), sticks = Int(h, "sticks"), audioStart = Int(h, "audioStart"),
                    dealtAt = h.GetProperty("dealtAt").GetInt64(), scores = Ints(h, "scores"),
                    wall = Enumerable.Range(0, wall.Length / 2).Select(i => wall.Substring(2 * i, 2)).ToArray(),
                    salt = Str(h, "salt"),
                    occupants = (PlayerView[])occupants.Clone(), turns = new int[n][],
                    result = h.TryGetProperty("result", out var result) ? result.Clone() : default,
                    steps = Items(h, "events").Select(ReadStep).ToArray()
                };
                Require(hand.steps.Length > 0 && hand.steps[0].kind == "i" && hand.scores.Length == n &&
                    (hand.steps.Length == 1 || hand.steps[1].kind == "m"), "Invalid opening frame.");
                var turns = Enumerable.Range(0, n).Select(_ => new List<int> { hand.first }).ToArray();
                var turnStarted = new bool[n];
                var dora = new List<string> { hand.wall[4] };
                for (int i = 0; i < hand.steps.Length; i++)
                {
                    frameHands.Add(timeline.Count);
                    var step = hand.steps[i];
                    if (step.kind == "s") ChangeIdentity(occupants, step.args);
                    if (step.kind == "c" && !Null(step.args[6])) dora.Add(hand.wall[step.args[6].GetInt32()]);
                    if (step.kind == "f") hand.summary = Summarize(hand, occupants, dora);
                    // PendingXun opens an anchor on a deal or an open call. It
                    // coalesces a call and its replacement draw until a discard,
                    // self-kan or North declaration resets the turn latch.
                    if (step.kind == "d" || step.kind == "k" || step.kind == "n")
                        System.Array.Clear(turnStarted, 0, n);
                    int seat = AnchorSeat(step);
                    if (seat < 0 || turnStarted[seat]) continue;
                    turns[seat].Add(hand.first + i);
                    turnStarted[seat] = true;
                }
                for (int s = 0; s < n; s++) hand.turns[s] = turns[s].ToArray();
                hand.summary ??= Summarize(hand, occupants, dora);
                hand.wallCode = string.Concat(hand.wall.Select(tile => new string(new[] { tile[1], tile[0] })));
                timeline.Add(hand);
            }
            Require(timeline.Count > 0, "Paipu has no hands.");
            hands = timeline.ToArray();
            handAt = frameHands.ToArray();
        }

        static HandSummary Summarize(Hand hand, PlayerView[] occupants, List<string> dora)
        {
            var result = hand.result;
            if (Null(result)) return new HandSummary(hand.round, hand.honba, null, Array.Empty<SettlementRow>(), dora.ToArray());
            var rows = new List<SettlementRow>();
            var delta = Ints(result, "delta");
            var seen = new HashSet<int>();
            void Add(string kind, int seat, JsonElement win = default)
            {
                if (seen.Add(seat)) rows.Add(new SettlementRow(kind, seat, occupants[seat].name, delta[seat], win));
            }
            var wins = Items(result, "details").ToArray();
            foreach (var win in wins) Add(Str(win, "winSource") == "tsumo" ? "tsumo" : "ron", Int(win, "seat"), win);
            foreach (var win in wins)
            {
                var payment = Ints(win.GetProperty("score"), "delta");
                if (Str(win, "winSource") != "tsumo")
                {
                    int from = Int(win, "from");
                    Add("deal-in", from);
                    for (int seat = 0; seat < payment.Length; seat++)
                        if (seat != from && payment[seat] < 0) Add("pao", seat);
                }
                else if (payment.Count(value => value < 0) == 1)
                    Add("pao", Array.FindIndex(payment, value => value < 0));
            }
            var nagashi = Ints(result, "nagashi");
            foreach (int seat in nagashi) Add("nagashi", seat);
            for (int seat = 0; seat < delta.Length; seat++)
                if (delta[seat] != 0) Add(delta[seat] > 0 ? "gain" : "payment", seat);
            string outcome = Bool(result, "draw") && nagashi.Length == 0 ? Str(result, "title") : null;
            return new HandSummary(hand.round, hand.honba, outcome, rows.ToArray(), dora.ToArray());
        }

        static Step ReadStep(JsonElement tuple)
        {
            var fields = tuple.EnumerateArray().ToArray();
            Require(fields.Length == 5, "Invalid action tuple.");
            return new Step {
                kind = fields[0].GetString(), args = fields[1].Clone().EnumerateArray().ToArray(),
                changes = fields[2].Clone(), times = fields[3].EnumerateArray().Select(t => t.GetInt64()).ToArray(),
                version = fields[4].GetInt32()
            };
        }

        static int AnchorSeat(Step step)
        {
            if (step.kind == "m") return step.args[0].GetInt32();
            if (step.kind != "c") return -1;
            string call = step.args[0].GetString();
            return call == "chi" || call == "pon" || call == "minkan" ? step.args[1].GetInt32() : -1;
        }

        public int HandIndex(int frame) => handAt[frame];
        public HandSummary Summary(int hand) => hands[hand].summary;
        public string WallCode(int hand) => hands[hand].wallCode;
        public string WallSalt(int hand) => hands[hand].salt;
        public int FirstFrame(int hand) => hands[hand].first;
        public int LastFrame(int hand) => hands[hand].first + hands[hand].steps.Length - 1;
        public int EventIndex(int frame) => frame - hands[handAt[frame]].first;
        public string EventKind(int frame) => hands[handAt[frame]].steps[EventIndex(frame)].kind;
        public int OpeningFrame(int hand) => hands[hand].first + (hands[hand].steps.Length > 1 ? 1 : 0);
        public int TurnCount(int hand, int seat) => Math.Max(1, hands[hand].turns[seat].Length - 1);
        public int TurnFrame(int hand, int seat, int turn)
        {
            var anchors = hands[hand].turns[seat];
            return anchors.Length == 1 ? anchors[0] : anchors[turn];
        }
        public int TurnNumber(int frame, int seat)
        {
            var anchors = hands[handAt[frame]].turns[seat];
            if (anchors.Length == 1) return 1;
            int i = System.Array.BinarySearch(anchors, frame);
            return i >= 0 ? i : ~i - 1;
        }
        public string HandLabel(int hand)
        {
            var h = hands[hand];
            string label = Winds[(h.round / n) % Winds.Length] + (1 + h.round % n) + "局";
            return h.honba == 0 ? label : label + " " + h.honba + "本場";
        }

        public RoomView ViewAt(int frame, int seat)
        {
            var c = MoveTo(frame);
            var h = c.hand;
            var p = c.seats[seat];
            bool yakuman = p.details.Any(w => w.yakumanRon > 0 || w.yakumanTsumo > 0);
            return new RoomView {
                replay = true, spectator = true, roomId = RoomId, audioRoom = RoomId, matchSeq = MatchSeq,
                matchStartedAt = startedAt, handSeq = h.seq, dealtAt = h.dealtAt, n = n, rounds = rounds,
                aiLevel = aiLevel, round = h.round, dealer = h.dealer, honba = h.honba, sticks = c.sticks, turn = c.turn,
                version = h.steps[EventIndex(frame)].version, you = seat, host = seat == 0,
                lobby = new LobbyRoomView { category = category, red = red }, phase = c.phase, remaining = c.remaining,
                indicators = c.indicators.Select(i => h.wall[i]).ToArray(), last = c.last, pending = c.pending,
                result = c.result, audioSeq = c.seq, audioEvents = c.audio.ToArray(), log = c.log.ToArray(),
                players = c.seats.Select(ReadSeat).ToArray(), hand = Sorted(p.tiles).ToArray(), drawn = p.drawn,
                openingHand = p.opening.ToArray(), furiten = p.furiten, waits = p.waits, waitDetails = p.details,
                yakumanIndicator = !yakuman ? 0 : !p.furiten && p.details.All(w => w.yakumanRon > 0 && w.yakumanTsumo > 0) ? 2 : 1
            };
        }

        public WallTile[][] WallAt(int frame, int seat)
        {
            var c = MoveTo(frame);
            int liveStart = Reserve + n * DealSize;
            var initial = new List<int>(n * DealSize + 1);
            for (int pass = 0; pass < DealSize; pass += 4)
                for (int position = 0; position < n; position++)
                {
                    int absoluteSeat = (c.hand.dealer + position) % n;
                    initial.AddRange(Enumerable.Range(Reserve + absoluteSeat * DealSize + pass, Math.Min(4, DealSize - pass)));
                }
            // The opening draw is dealt to the dealer and displayed with that deal.
            int opening = c.hand.steps.Length > 1 ? c.hand.steps[1].args[2].GetInt32() : -1;
            if (opening >= 0 && EventIndex(frame) > 0) initial.Insert(12 * n + 1, opening);
            bool OpeningShown(int i) => opening == i && EventIndex(frame) > 0;
            WallTile Tile(int i, WallTint tint) => new WallTile(i, c.hand.wall[i], tint);
            bool[] ura = new bool[5];
            int uraCount = Math.Min(ura.Length, c.result?.details?.Select(d => d.ura?.Length ?? 0).DefaultIfEmpty(0).Max() ?? 0);
            for (int i = 0; i < uraCount; i++) ura[i] = true;
            return new[] {
                initial.Select(i => Tile(i, (OpeningShown(i) ? c.hand.dealer : (i - Reserve) / DealSize) == seat
                    ? WallTint.OwnDeal : WallTint.OtherDeal)).ToArray(),
                Enumerable.Range(liveStart, c.hand.wall.Length - liveStart).Reverse()
                    .Where(i => !OpeningShown(i) && !c.movedIntoReserve.Contains(i))
                    .Select(i => Tile(i, c.spent[i] ? WallTint.Spent : WallTint.Live)).ToArray(),
                Enumerable.Range(0, 4).Concat(Enumerable.Range(0, 5).SelectMany(i => new[] { 9 + i, 4 + i }))
                    .Concat(c.movedIntoReserve).Select(i => Tile(i,
                    c.indicators.Contains(i) ? WallTint.Dora : i >= 9 && i < Reserve && ura[i - 9] ? WallTint.Ura
                    : c.spent[i] ? WallTint.Spent : WallTint.Dead)).ToArray()
            };
        }

        Cursor MoveTo(int frame)
        {
            var h = hands[handAt[frame]];
            int target = frame - h.first;
            if (cursor == null || cursor.hand != h || cursor.next > target + 1)
            {
                cursor = new Cursor {
                    hand = h, seq = h.audioStart, turn = h.dealer, remaining = h.wall.Length - Reserve - DealSize * n,
                    sticks = h.sticks, spent = new bool[h.wall.Length], seats = new Seat[n]
                };
                for (int i = 0; i < n; i++)
                {
                    var seat = new Seat { identity = h.occupants[i], score = h.scores[i], wind = (i - h.dealer + n) % n };
                    seat.opening.AddRange(h.wall.Skip(Reserve + i * DealSize).Take(DealSize));
                    seat.tiles.AddRange(seat.opening);
                    cursor.seats[i] = seat;
                }
            }
            try
            {
                while (cursor.next <= target) { Apply(cursor, cursor.next); cursor.next++; }
                return cursor;
            }
            catch
            {
                cursor = null;
                throw;
            }
        }

        void Apply(Cursor c, int offset)
        {
            var step = c.hand.steps[offset];
            var args = step.args;
            int I(int i) => args[i].GetInt32();
            string S(int i) => args[i].GetString();
            int soundIndex = 0;
            void Sound(string kind, int seat, string tile = null, bool riichi = false, int riverIndex = 0,
                int from = 0, string meld = null, string meldKind = null, int meldIndex = 0, int nuki = 0, string winSource = null)
            {
                var sound = new PublicSound { id = ++c.seq, at = step.times[soundIndex++], kind = kind, seat = seat, tile = tile,
                    riichi = riichi, riverIndex = riverIndex, from = from, meld = meld, meldKind = meldKind,
                    meldIndex = meldIndex, nuki = nuki, winSource = winSource };
                Append(c.audio, sound, AudioLimit);
            }
            void Log(string line) => Append(c.log, line, LogLimit);
            string Name(Seat p) => p.identity.name;
            switch (step.kind)
            {
                case "i": break;
                case "m":
                {
                    var p = c.seats[I(0)];
                    int position = I(2);
                    p.drawn = c.hand.wall[position];
                    p.tiles.Add(p.drawn);
                    c.spent[position] = true;
                    if (!Null(args[3])) c.movedIntoReserve.Add(I(3));
                    c.remaining--; c.turn = I(0); c.phase = "play"; c.pending = null;
                    if (offset == 1) { p.opening.Add(p.drawn); Log("开局"); }
                    break;
                }
                case "d":
                {
                    int seat = I(0), riichi = I(3);
                    var p = c.seats[seat];
                    string tile = S(1);
                    Remove(p, tile);
                    p.drawn = null;
                    if (riichi != 0) p.riichi = riichi;
                    p.river.Add(new RiverTile { tile = tile, riichi = riichi != 0, tsumogiri = args[2].GetBoolean() });
                    c.last = new LastDiscard { from = seat, tile = tile };
                    c.phase = "reaction";
                    c.pending = new PendingView { from = seat, tile = tile, kind = "discard", riichi = riichi != 0, waiting = Ints(args[5]) };
                    Sound("discard", seat, tile, riichi != 0, riverIndex: I(4) + 1);
                    Log(Name(p) + (riichi != 0 ? " 立直" : "") + " 打 " + tile);
                    break;
                }
                case "k":
                    c.phase = "reaction";
                    c.pending = new PendingView { from = I(1), tile = S(2), kind = S(0), waiting = Ints(args[4]) };
                    break;
                case "p":
                {
                    var p = c.pending;
                    c.pending = new PendingView { from = p.from, tile = p.tile, kind = p.kind, riichi = p.riichi,
                        waiting = p.waiting.Where(i => i != I(0)).ToArray() };
                    break;
                }
                case "r":
                {
                    int seat = I(0);
                    var p = c.seats[seat];
                    p.score -= 1000; c.sticks++;
                    Sound(p.riichi == 2 ? "double-riichi" : "riichi", seat);
                    Sound("riichi-stick", seat);
                    p.riichiOrder = c.seq;
                    break;
                }
                case "c":
                {
                    string kind = S(0), meld = S(2);
                    int seat = I(1), index = I(3), from = I(4);
                    var p = c.seats[seat];
                    if (kind == "kakan") Remove(p, meld[0].ToString() + meld[meld.Length - 1]);
                    else for (int i = 1; i < meld.Length; i++)
                        if (char.IsDigit(meld[i]) && (i + 1 == meld.Length || "+=-".IndexOf(meld[i + 1]) < 0))
                            Remove(p, meld[0].ToString() + meld[i]);
                    p.drawn = null;
                    if (index == p.melds.Count) p.melds.Add(meld); else p.melds[index] = meld;
                    string called = null;
                    if (!Null(args[5]))
                    {
                        var river = c.seats[from].river;
                        var tile = river[I(5)];
                        called = tile.tile;
                        river[I(5)] = new RiverTile { tile = called, called = true, riichi = tile.riichi, tsumogiri = tile.tsumogiri };
                    }
                    bool kan = !Null(args[6]);
                    if (kan) c.indicators.Add(I(6));
                    c.pending = null; c.phase = "play"; c.turn = seat;
                    Sound(kan ? "kan" : kind, seat, called ?? meld.Substring(0, 2), from: from, meld: meld, meldKind: kind, meldIndex: index);
                    Log(Name(p) + " " + (kind == "pon" ? "碰" : kind == "chi" ? "吃" : kind == "minkan" ? "明杠" : "开杠"));
                    break;
                }
                case "n":
                {
                    int seat = I(0);
                    var p = c.seats[seat];
                    Remove(p, "z4"); p.drawn = null; c.phase = "play"; c.pending = null;
                    Sound("nuki", seat, "z4", nuki: ++p.nuki); Log(Name(p) + " 拔北");
                    break;
                }
                case "s":
                {
                    var p = c.seats[I(0)];
                    p.identity = NextIdentity(p.identity, args[1]);
                    break;
                }
                case "f":
                {
                    c.sticks = I(0); c.phase = "result"; c.pending = null;
                    var result = ReadResult(c);
                    Log(result.title);
                    for (int i = 0; i < n; i++)
                    {
                        var p = c.seats[i];
                        p.score += result.delta[i]; p.ready = p.identity.bot;
                    }
                    foreach (var win in result.details)
                        Sound(win.ron ? "ron" : "tsumo", win.seat, win.tile, from: win.from, winSource: win.winSource);
                    c.result = result;
                    break;
                }
                default: throw new InvalidDataException("Unknown paipu action " + step.kind);
            }
            Require(soundIndex == step.times.Length, "Unexpected sound timestamp count.");
            foreach (var change in step.changes.EnumerateArray())
            {
                var p = c.seats[change[0].GetInt32()];
                p.furiten = IsTrue(change[1]);
                p.details = change[2].EnumerateArray().Select(w => {
                    int flags = w[2].GetInt32();
                    return new WaitDetail { tile = w[0].GetString(), remaining = w[1].GetInt32(), ron = (flags & 1) != 0,
                        tsumo = (flags & 2) != 0, ronHan = w[3].GetInt32(), tsumoHan = w[4].GetInt32(),
                        yakumanRon = w[5].GetInt32(), yakumanTsumo = w[6].GetInt32() };
                }).ToArray();
                var waiting = change[3];
                p.waits = waiting.ValueKind == JsonValueKind.Array ? Strings(waiting)
                    : IsTrue(waiting) ? p.details.Select(w => w.tile).ToArray() : System.Array.Empty<string>();
            }
        }

        ResultView ReadResult(Cursor c)
        {
            var r = c.hand.result;
            var result = new ResultView {
                title = Str(r, "title"), matchOver = Bool(r, "matchOver"), repeat = Bool(r, "repeat"),
                draw = Bool(r, "draw"), abort = Bool(r, "abort"), delta = Ints(r, "delta"),
                abortHand = r.TryGetProperty("abortHand", out var abort) && !Null(abort) ? ReadDraw(abort) : null,
                details = Items(r, "details").Select(d => {
                    int seat = Int(d, "seat");
                    var p = c.seats[seat];
                    var score = d.GetProperty("score");
                    string source = Str(d, "winSource");
                    return new WinDetail {
                        seat = seat, from = Int(d, "from"), winSource = source, ron = source != "tsumo", name = p.identity.name,
                        hand = HandString(p), tiles = Strings(d, "tiles"), tile = Str(d, "tile"), melds = Strings(d, "melds"),
                        nuki = Int(d, "nuki"), ura = Strings(d, "ura"), limit = Str(d, "limit"),
                        yaku = Items(d, "yaku").Select(y => new YakuDetail {
                            name = Str(y, "name"), han = Int(y, "han"), yakuman = Int(y, "yakuman")
                        }).ToArray(),
                        score = new ScoreDetail {
                            fu = Int(score, "fu"), fanshu = Int(score, "fanshu"), damanguan = Int(score, "damanguan"),
                            defen = Int(score, "defen"), delta = Ints(score, "delta")
                        }
                    };
                }).ToArray()
            };
            if (r.TryGetProperty("drawDetails", out var draw) && !Null(draw))
            {
                result.drawDetails = draw.EnumerateArray().Select(ReadDraw).ToArray();
                result.tenpai = result.drawDetails.Select(d => d.tenpai).ToArray();
                result.revealed = result.drawDetails.Select(d => d.tenpai ? HandString(c.seats[d.seat]) : null).ToArray();
                result.nagashi = Ints(r, "nagashi");
            }
            if (result.matchOver && standings.Length > 0)
            {
                result.standings = standings;
                result.rules = new ResultRules { n = n, rounds = rounds, start = start, initialDealer = initialDealer, category = category };
            }
            return result;
        }

        static DrawDetail ReadDraw(JsonElement d) => new DrawDetail {
            seat = Int(d, "seat"), tenpai = Bool(d, "tenpai"), tiles = Strings(d, "tiles"), waits = Strings(d, "waits")
        };

        void ChangeIdentity(PlayerView[] seats, JsonElement[] args)
        { int seat = args[0].GetInt32(); seats[seat] = NextIdentity(seats[seat], args[1]); }

        PlayerView NextIdentity(PlayerView current, JsonElement change)
        {
            if (change.ValueKind == JsonValueKind.Number) return identities[change.GetInt32()];
            var next = CopyIdentity(current);
            if (change.TryGetProperty("auto", out var auto)) next.auto = IsTrue(auto);
            if (change.TryGetProperty("autoReason", out var reason)) next.autoReason = reason.GetString();
            if (change.TryGetProperty("takeoverMask", out var mask)) next.takeoverMask = IsTrue(mask);
            return next;
        }

        PlayerView ReadIdentity(JsonElement p)
        {
            bool bot = Bool(p, "bot");
            return new PlayerView {
                name = Str(p, "name"), avatar = Str(p, "avatar"), character = Str(p, "character"), skin = Int(p, "skin"),
                bot = bot, aiLevel = bot ? aiLevel : 0, auto = Bool(p, "auto"), autoReason = Str(p, "autoReason"),
                takeoverMask = Bool(p, "takeoverMask"),
                profile = Bool(p, "hasProfile") ? new PlayerRankProfile {
                    set = true, rank3 = Int(p.GetProperty("rank3"), "level"), rank4 = Int(p.GetProperty("rank4"), "level"),
                    title = Str(p, "title"), titleId = Str(p, "titleId")
                } : null,
                wardrobe = p.TryGetProperty("wardrobe", out var w) && !Null(w) ? new WardrobeLoadout {
                    stick = Str(w, "stick"), winEffect = Str(w, "winEffect"), riichiEffect = Str(w, "riichiEffect"),
                    callout = Str(w, "callout"), hand = Str(w, "hand"), music = Str(w, "music"),
                    headFrame = Str(w, "headFrame"), cloth = Str(w, "cloth"), tileBack = Str(w, "tileBack"),
                    tileFace = Str(w, "tileFace"), lobbyBackground = Str(w, "lobbyBackground")
                } : null
            };
        }

        static PlayerView CopyIdentity(PlayerView p) => new PlayerView {
            name = p.name, avatar = p.avatar, character = p.character, skin = p.skin, bot = p.bot,
            aiLevel = p.aiLevel, auto = p.auto, autoReason = p.autoReason, takeoverMask = p.takeoverMask,
            profile = p.profile, wardrobe = p.wardrobe
        };

        static PlayerView ReadSeat(Seat s)
        {
            var p = CopyIdentity(s.identity);
            p.score = s.score; p.wind = s.wind; p.riichi = s.riichi; p.riichiOrder = s.riichiOrder; p.nuki = s.nuki;
            p.river = s.river.ToArray(); p.melds = s.melds.ToArray(); p.count = s.tiles.Count; p.ready = s.ready;
            return p;
        }

        static void Remove(Seat seat, string tile) => Require(seat.tiles.Remove(tile), "Missing concealed tile " + tile);
        static IOrderedEnumerable<string> Sorted(IEnumerable<string> tiles) =>
            tiles.OrderBy(t => t[0]).ThenBy(t => t[1] == '0' ? '5' : t[1]).ThenBy(t => t[1]);
        static string HandString(Seat p)
        {
            var concealed = new List<string>(p.tiles);
            if (p.drawn != null) concealed.Remove(p.drawn);
            return string.Concat(Sorted(concealed).GroupBy(t => t[0]).Select(g => g.Key + new string(g.Select(t => t[1]).ToArray())))
                + p.drawn + (p.riichi != 0 ? "*" : "") + string.Concat(p.melds.Select(m => "," + m));
        }
        static void Append<T>(List<T> items, T value, int limit)
        { items.Add(value); if (items.Count > limit) items.RemoveAt(0); }
        static void Require(bool valid, string message)
        { if (!valid) throw new InvalidDataException(message); }
        static bool Null(JsonElement e) => e.ValueKind == JsonValueKind.Null || e.ValueKind == JsonValueKind.Undefined;
        static bool IsTrue(JsonElement e) => e.ValueKind == JsonValueKind.True || e.ValueKind == JsonValueKind.Number && e.GetInt32() != 0;
        static IEnumerable<JsonElement> Items(JsonElement e, string key) =>
            e.TryGetProperty(key, out var v) && !Null(v) ? v.EnumerateArray() : Enumerable.Empty<JsonElement>();
        static bool Bool(JsonElement e, string key) => e.TryGetProperty(key, out var v) && IsTrue(v);
        static string Str(JsonElement e, string key) => e.TryGetProperty(key, out var v) ? v.GetString() : null;
        static int Int(JsonElement e, string key) => e.TryGetProperty(key, out var v) && !Null(v) ? v.GetInt32() : 0;
        static int[] Ints(JsonElement e, string key) => Items(e, key).Select(v => v.GetInt32()).ToArray();
        static int[] Ints(JsonElement e) => e.EnumerateArray().Select(v => v.GetInt32()).ToArray();
        static string[] Strings(JsonElement e, string key) => Items(e, key).Select(v => v.GetString()).ToArray();
        static string[] Strings(JsonElement e) => e.EnumerateArray().Select(v => v.GetString()).ToArray();
    }
}
