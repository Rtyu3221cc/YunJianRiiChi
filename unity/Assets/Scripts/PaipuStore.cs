using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using UnityEngine;

namespace YunJian.Riichi
{
    [Serializable] public sealed class PaipuRank { public int level, stars; }
    [Serializable] public sealed class PaipuRules
    {
        public int n, rounds, start, initialDealer, aiLevel;
        public string category;
        public bool red;
    }
    [Serializable] public sealed class PaipuSeatSummary
    {
        public int seat, place, score, riichi, wins, tsumo, dealIns;
        public string name, highest;
        public PaipuRank rank3, rank4;
        public bool bot;
    }
    [Serializable] public sealed class PaipuSummary
    {
        public string key, roomId;
        public int matchSeq, ownSeat, pt;
        public bool favorite, hasPt;
        public long endedAt;
        public PaipuRules rules;
        public PaipuSeatSummary[] seats;
    }

    public sealed class PaipuStore
    {
        public const int MatchLimit = 100, FavoriteLimit = 55;
        const int MaxJsonBytes = 16 * 1024 * 1024;
        const string LocalMarker = ",\n\"local\":";
        const string Suffix = ".json.gz";
        static readonly UTF8Encoding Utf8 = new UTF8Encoding(false, true);
        static readonly uint[] CrcTable = BuildCrcTable();
        static PaipuStore shared;
        readonly object gate = new object();
        readonly string root;
        readonly Func<string, long> freeBytes;
        Dictionary<string, PaipuSummary> entries;

        [Serializable] sealed class Index { public int v = 1; public PaipuSummary[] matches; }
        [Serializable] sealed class Local { public int ownSeat, pt; public bool favorite, hasPt; }
        [Serializable] sealed class Header
        {
            public int v, matchSeq;
            public long endedAt, startedAt;
            public string roomId;
            public PaipuRules rules;
            public Identity[] seats, replacements;
            public Standing[] standings;
            public Hand[] hands;
            public Local local;
        }
        [Serializable] sealed class Identity { public string name; public PaipuRank rank3, rank4; public bool bot; }
        [Serializable] sealed class Standing { public int seat, place, score, identity, riichi, wins, tsumo, dealIns; public string highest; }
        [Serializable] sealed class Hand { public int layout, handSeq; public Terminal result; }
        [Serializable] sealed class Terminal { public bool matchOver; }

        public static PaipuStore Default => shared ??= new PaipuStore(Application.isEditor
            ? Path.Combine(Application.temporaryCachePath, "paipu-editor-" + Guid.NewGuid().ToString("N"))
            : Path.Combine(Application.persistentDataPath, "paipu"));

#if UNITY_EDITOR
        // Editor reviews inject an isolated fixture store shared by the list page and replay.
        public static void UseForValidation(PaipuStore store) => shared = store;
#endif

        public PaipuStore(string directory, Func<string, long> availableBytes = null)
        {
            root = Path.GetFullPath(directory);
            freeBytes = availableBytes ?? ResourceStorage.FreeBytes;
        }

        public static string MatchKey(string roomId, int matchSeq)
        {
            if (roomId?.Length != 16 || roomId.Any(c => !"0123456789abcdef".Contains(c)) || matchSeq <= 0)
                throw new InvalidDataException("牌谱场次标识无效");
            return roomId + "-" + matchSeq.ToString(CultureInfo.InvariantCulture);
        }

        public IReadOnlyList<PaipuSummary> List()
        {
            lock (gate)
            {
                Load();
                // Canonical files win after a crash at any point in the index update.
                try { CommitIndex(); }
                catch (Exception e) when (StorageError(e)) { }
                return Ordered().ToArray();
            }
        }

        public bool TryRead(string roomId, int matchSeq, out string json, out string error)
        {
            lock (gate)
            {
                json = null;
                try
                {
                    string key = MatchKey(roomId, matchSeq);
                    string saved = ReadGzip(ReadablePath(key));
                    ReadSummary(saved, key);
                    json = saved;
                    error = null;
                    return true;
                }
                catch (Exception e) when (StorageError(e)) { error = e.Message; return false; }
            }
        }

        public bool TrySave(string roomId, int matchSeq, string json, int ownSeat, int? pt, out string error)
        {
            lock (gate)
            {
                try
                {
                    string key = MatchKey(roomId, matchSeq);
                    Load();
                    if (entries.ContainsKey(key))
                    {
                        // Revalidate the canonical file in case it was damaged since the scan.
                        try { ReadSummary(ReadGzip(ReadablePath(key)), key); }
                        catch (Exception e) when (StorageError(e)) { entries.Remove(key); }
                    }
                    if (!entries.ContainsKey(key))
                    {
                        var local = new Local { ownSeat = ownSeat, hasPt = pt.HasValue, pt = pt.GetValueOrDefault() };
                        WriteMatch(key, json, local);
                    }
                    CommitIndex();
                    error = null;
                    return true;
                }
                catch (Exception e) when (StorageError(e)) { error = e.Message; return false; }
            }
        }

        public bool TrySetFavorite(string roomId, int matchSeq, bool favorite, out string error)
        {
            lock (gate)
            {
                try
                {
                    Load();
                    string key = MatchKey(roomId, matchSeq);
                    if (!entries.TryGetValue(key, out var summary)) throw new InvalidDataException("找不到该场牌谱");
                    if (summary.favorite != favorite)
                    {
                        if (favorite && entries.Values.Count(x => x.favorite) >= FavoriteLimit)
                        {
                            error = "已收藏 55 场，请先取消一场收藏";
                            return false;
                        }
                        string json = ReadGzip(ReadablePath(key));
                        int localStart = json.LastIndexOf(LocalMarker, StringComparison.Ordinal);
                        if (localStart < 0) throw new InvalidDataException("牌谱缺少本机资料");
                        ReadSummary(json, key);
                        var local = new Local { ownSeat = summary.ownSeat, hasPt = summary.hasPt, pt = summary.pt, favorite = favorite };
                        WriteMatch(key, json.Substring(0, localStart) + "}", local);
                    }
                    CommitIndex();
                    error = null;
                    return true;
                }
                catch (Exception e) when (StorageError(e)) { error = e.Message; return false; }
            }
        }

        void Load()
        {
            if (entries != null) return;
            Directory.CreateDirectory(root);
            var recovered = new Dictionary<string, PaipuSummary>(StringComparer.Ordinal);
            var paths = Directory.EnumerateFiles(root, "*" + Suffix)
                .Concat(Directory.EnumerateFiles(root, "*" + Suffix + ".bak").Select(path => path.Substring(0, path.Length - 4)))
                .Distinct(StringComparer.Ordinal);
            foreach (string path in paths)
            {
                string file = Path.GetFileName(path);
                string key = file.Substring(0, file.Length - Suffix.Length);
                try { recovered.Add(key, ReadSummary(ReadGzip(ReadablePath(key)), key)); }
                catch (InvalidDataException) { }
                catch (ArgumentException) { }
            }
            entries = recovered;
        }

        IEnumerable<PaipuSummary> Ordered() => entries.Values.OrderByDescending(x => x.endedAt).ThenByDescending(x => x.key, StringComparer.Ordinal);
        string PathFor(string key) => Path.Combine(root, key + Suffix);
        string ReadablePath(string key)
        {
            string path = PathFor(key);
            return File.Exists(path) || !File.Exists(path + ".bak") ? path : path + ".bak";
        }

        void WriteMatch(string key, string json, Local local)
        {
            json = json?.Trim();
            if (string.IsNullOrEmpty(json) || json[0] != '{' || json[json.Length - 1] != '}' || json.Contains(LocalMarker))
                throw new InvalidDataException("牌谱 JSON 无效");
            string saved = json.Substring(0, json.Length - 1) + LocalMarker + JsonUtility.ToJson(local) + "}";
            var summary = ReadSummary(saved, key);
            byte[] plain = Utf8.GetBytes(saved);
            if (plain.Length > MaxJsonBytes) throw new InvalidDataException("牌谱超出本机读取上限");
            using (var packed = new MemoryStream())
            {
                using (var gzip = new GZipStream(packed, System.IO.Compression.CompressionLevel.Optimal, true))
                    gzip.Write(plain, 0, plain.Length);
                AtomicWrite(PathFor(key), packed.ToArray());
            }
            entries[key] = summary;
        }

        void CommitIndex()
        {
            WriteIndex();
            var excess = Ordered().Reverse().Where(x => !x.favorite).Take(Math.Max(0, entries.Count - MatchLimit)).ToArray();
            foreach (var item in excess)
            {
                File.Delete(PathFor(item.key) + ".bak");
                File.Delete(PathFor(item.key));
                entries.Remove(item.key);
            }
            if (excess.Length > 0) WriteIndex();
        }

        void WriteIndex()
        {
            string path = Path.Combine(root, "index.json");
            string json = JsonUtility.ToJson(new Index { matches = Ordered().ToArray() });
            // Compare bytes so malformed UTF-8 in a damaged index is recoverable as well.
            byte[] bytes = Utf8.GetBytes(json);
            if (File.Exists(path) && new FileInfo(path).Length == bytes.Length && File.ReadAllBytes(path).SequenceEqual(bytes)) return;
            AtomicWrite(path, bytes);
        }

        void AtomicWrite(string path, byte[] bytes)
        {
            if (freeBytes(root) < bytes.Length) throw new IOException("存储空间不足，无法保存牌谱");
            string temp = path + ".tmp-" + Guid.NewGuid().ToString("N");
            string backup = path + ".bak";
            try
            {
                using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    stream.Write(bytes, 0, bytes.Length);
                    stream.Flush(true);
                }
                // Same-directory renames work on the Unity storage profiles. The
                // backup also covers a process exit between the two renames.
                if (File.Exists(path))
                {
                    File.Delete(backup);
                    File.Move(path, backup);
                }
                try { File.Move(temp, path); }
                catch
                {
                    if (!File.Exists(path) && File.Exists(backup)) File.Move(backup, path);
                    throw;
                }
                File.Delete(backup);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }

        static PaipuSummary ReadSummary(string json, string key)
        {
            var h = JsonUtility.FromJson<Header>(json);
            var r = h?.rules;
            var local = h?.local;
            if (h?.v != 1 || !json.Contains(LocalMarker) || MatchKey(h.roomId, h.matchSeq) != key || h.startedAt <= 0 || h.endedAt < h.startedAt ||
                r == null || (r.n != 3 && r.n != 4) || (r.rounds != 1 && r.rounds != 2 && r.rounds != 4) ||
                (r.category != "ranked" && r.category != "friend" && r.category != "competition") ||
                h.seats?.Length != r.n || h.standings?.Length != r.n || local == null ||
                local.ownSeat < 0 || local.ownSeat >= r.n || h.hands == null || h.hands.Length == 0 ||
                h.hands.Any(hand => hand == null || hand.layout != 1 || hand.handSeq <= 0 || hand.result == null) ||
                !h.hands[h.hands.Length - 1].result.matchOver)
                throw new InvalidDataException("牌谱摘要不完整或版本无效");
            var identities = h.seats.Concat(h.replacements ?? Array.Empty<Identity>()).ToArray();
            var seats = new PaipuSeatSummary[r.n];
            var places = new HashSet<int>();
            foreach (var standing in h.standings)
            {
                if (standing == null || standing.seat < 0 || standing.seat >= r.n || seats[standing.seat] != null ||
                    standing.place < 1 || standing.place > r.n || !places.Add(standing.place) ||
                    standing.identity < 0 || standing.identity >= identities.Length)
                    throw new InvalidDataException("牌谱名次无效");
                var identity = identities[standing.identity];
                if (identity == null || identity.name == null || identity.rank3 == null || identity.rank4 == null)
                    throw new InvalidDataException("牌谱座位资料不完整");
                seats[standing.seat] = new PaipuSeatSummary {
                    seat = standing.seat, place = standing.place, score = standing.score, highest = standing.highest,
                    name = identity.name, rank3 = identity.rank3, rank4 = identity.rank4, bot = identity.bot,
                    riichi = standing.riichi, wins = standing.wins, tsumo = standing.tsumo, dealIns = standing.dealIns
                };
            }
            if (seats[local.ownSeat].bot) throw new InvalidDataException("牌谱本人座位无效");
            return new PaipuSummary { key = key, roomId = h.roomId, matchSeq = h.matchSeq, endedAt = h.endedAt,
                ownSeat = local.ownSeat, hasPt = local.hasPt, pt = local.pt, favorite = local.favorite, rules = r, seats = seats };
        }

        static string ReadGzip(string path)
        {
            long size = new FileInfo(path).Length;
            if (size < 18 || size > MaxJsonBytes + 65536) throw new InvalidDataException("牌谱 gzip 长度无效");
            byte[] packed = File.ReadAllBytes(path);
            using (var gzip = new GZipStream(new MemoryStream(packed), CompressionMode.Decompress))
            using (var plain = new MemoryStream())
            {
                var buffer = new byte[8192];
                int read;
                uint crc = uint.MaxValue;
                while ((read = gzip.Read(buffer, 0, buffer.Length)) != 0)
                {
                    if (plain.Length + read > MaxJsonBytes) throw new InvalidDataException("牌谱超出本机读取上限");
                    for (int i = 0; i < read; i++) crc = CrcTable[(crc ^ buffer[i]) & 255] ^ (crc >> 8);
                    plain.Write(buffer, 0, read);
                }
                // Some Unity profiles return EOF on a truncated gzip without throwing.
                if (Trailer(packed, packed.Length - 4) != plain.Length || Trailer(packed, packed.Length - 8) != ~crc)
                    throw new InvalidDataException("牌谱 gzip 校验失败");
                return Utf8.GetString(plain.GetBuffer(), 0, (int)plain.Length);
            }
        }

        static uint Trailer(byte[] bytes, int i) => (uint)(bytes[i] | (bytes[i + 1] << 8) | (bytes[i + 2] << 16) | (bytes[i + 3] << 24));
        static uint[] BuildCrcTable()
        {
            var table = new uint[256];
            for (uint i = 0; i < table.Length; i++)
            {
                uint crc = i;
                for (int bit = 0; bit < 8; bit++) crc = (crc >> 1) ^ ((crc & 1) == 0 ? 0u : 0xedb88320u);
                table[i] = crc;
            }
            return table;
        }
        static bool StorageError(Exception e) => e is IOException || e is InvalidDataException || e is ArgumentException || e is UnauthorizedAccessException || e is NotSupportedException;
    }
}
