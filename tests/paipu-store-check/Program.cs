using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using YunJian.Riichi;

internal static class Program
{
    static int checks;
    const string Room = "0123456789abcdef";

    static void Main(string[] args)
    {
        string root = Path.Combine(args[0], Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        using var input = new GZipStream(File.OpenRead("tests/fixtures/paipu/yonma-east-01.json.gz"), CompressionMode.Decompress);
        using var reader = new StreamReader(input);
        var record = JsonNode.Parse(reader.ReadToEnd());
        long ending = (long)record["endedAt"];

        string Json(int seq, long? at = null)
        {
            record["roomId"] = Room;
            record["matchSeq"] = seq;
            record["endedAt"] = at ?? ending + seq;
            return record.ToJsonString();
        }
        string FileFor(int seq) => Path.Combine(root, PaipuStore.MatchKey(Room, seq) + ".json.gz");
        string index = Path.Combine(root, "index.json");
        var store = new PaipuStore(root, _ => long.MaxValue);
        for (int seq = 1; seq <= 100; seq++) Save(store, seq, Json(seq), seq == 1 ? 0 : null);
        Check(store.List().Count == 100, "capacity includes every new match");
        Check(store.List()[0].matchSeq == 100, "matches are ordered by ending time");
        for (int seq = 1; seq <= 55; seq++) Check(store.TrySetFavorite(Room, seq, true, out _), "favorite " + seq);
        Check(!store.TrySetFavorite(Room, 56, true, out string favoriteError) && favoriteError.Contains("55"), "favorite limit has a message");
        var first = store.List().Single(x => x.matchSeq == 1);
        Check(first.favorite && first.hasPt && first.pt == 0, "explicit zero PT and favorite metadata are retained");
        Check(!store.List().Single(x => x.matchSeq == 2).hasPt, "unknown PT stays distinguishable from zero");
        var file = File.ReadAllBytes(FileFor(1));
        Save(store, 1, Json(1, ending + 33333), 87);
        Check(file.SequenceEqual(File.ReadAllBytes(FileFor(1))), "same key keeps its canonical file and local metadata");

        Save(store, 101, Json(101));
        Check(File.Exists(FileFor(1)) && !File.Exists(FileFor(56)) && File.Exists(FileFor(101)), "oldest nonfavorite is evicted");
        Save(store, 102, Json(102, ending));
        Check(!File.Exists(FileFor(102)) && File.Exists(FileFor(57)), "older late arrival uses its terminal time");
        Check(store.List().Count == 100 && Directory.GetFiles(root, "*.json.gz").Length == 100, "physical and indexed capacity agree");

        var bad = File.ReadAllBytes(FileFor(58));
        File.WriteAllBytes(FileFor(58), bad.Take(bad.Length - 1).ToArray());
        File.WriteAllBytes(index, new byte[] { 255, 254, 7, 1 });
        var resumed = new PaipuStore(root, _ => long.MaxValue);
        Check(!resumed.TryRead(Room, 58, out _, out _), "gzip trailer truncation is rejected");
        Check(File.ReadAllBytes(index).Length == 4, "read-only replay does not repair or write the index");
        var list = resumed.List();
        Check(list.Count == 99 && list.Count(x => x.favorite) == 55, "index rebuilt from verified gzip and preserves favorites");
        Check(JsonNode.Parse(File.ReadAllText(index))["matches"].AsArray().Count == 99, "rebuilt index is durable");
        Save(resumed, 58, Json(58));
        Check(resumed.TryRead(Room, 58, out var restored, out _) && JsonNode.Parse(restored)["local"] != null, "redelivery replaces a truncated canonical file");
        File.Delete(index);
        Check(new PaipuStore(root).List().Any(x => x.matchSeq == 1 && x.favorite && x.hasPt), "missing index reconstructs from canonical metadata");
        File.Move(FileFor(1), FileFor(1) + ".bak");
        var betweenRenames = new PaipuStore(root);
        Check(betweenRenames.TryRead(Room, 1, out _, out _) && betweenRenames.List().Single(x => x.matchSeq == 1).favorite,
            "crash between renames retains readable favorite and PT");
        File.Move(FileFor(1) + ".bak", FileFor(1));

        var full = new PaipuStore(root, _ => 0);
        Check(!full.TrySave(Room, 103, Json(103), 0, null, out string fullError) && fullError.Contains("空间"), "insufficient space reports a retryable error");
        Check(!File.Exists(FileFor(103)) && Directory.GetFiles(root, "*.json.gz").Length == 100, "failed save leaves old records intact");
        Check(!full.TrySetFavorite(Room, 1, false, out _) && new PaipuStore(root).List().Single(x => x.matchSeq == 1).favorite,
            "failed star update preserves the canonical favorite");

        string interrupted = Path.Combine(root, "index-failure");
        var interruptedStore = new PaipuStore(interrupted, _ => long.MaxValue);
        Directory.CreateDirectory(Path.Combine(interrupted, "index.json"));
        Check(!interruptedStore.TrySave(Room, 103, Json(103), 0, null, out _), "index-write failure is reported");
        Check(interruptedStore.TryRead(Room, 103, out _, out _), "index failure follows durable canonical write");
        Directory.Delete(Path.Combine(interrupted, "index.json"));
        Save(interruptedStore, 103, Json(103));
        Check(File.Exists(Path.Combine(interrupted, "index.json")), "idempotent save repairs interrupted index update");

        var concurrent = new PaipuStore(root);
        string payload = Json(104);
        Parallel.For(0, 8, i =>
        {
            if (!concurrent.TrySave(Room, 104, payload, 0, null, out string error)) throw new Exception(error);
        });
        Check(concurrent.List().Count == 100 && concurrent.List().Count(x => x.matchSeq == 104) == 1, "concurrent redelivery serializes by stable key");
        Check(Directory.GetFiles(root, "*.tmp-*").Length == 0, "failures leave no pending temp file");
        Console.WriteLine($"PaipuStore: {checks} checks passed");
    }

    static void Save(PaipuStore store, int seq, string json, int? pt = null) =>
        Check(store.TrySave(Room, seq, json, 0, pt, out string error), "save " + seq + " " + error);
    static void Check(bool ok, string message)
    {
        if (!ok) throw new Exception(message);
        checks++;
    }
}

namespace UnityEngine
{
    static class JsonUtility
    {
        static readonly JsonSerializerOptions Options = new JsonSerializerOptions { IncludeFields = true };
        public static string ToJson<T>(T value) => JsonSerializer.Serialize(value, Options);
        public static T FromJson<T>(string json)
        {
            try { return JsonSerializer.Deserialize<T>(json, Options); }
            catch (JsonException e) { throw new ArgumentException(e.Message, e); }
        }
    }
    static class Application
    {
        public static bool isEditor => true;
        public static string temporaryCachePath => throw new NotSupportedException();
        public static string persistentDataPath => throw new NotSupportedException();
    }
}
namespace YunJian.Riichi
{
    static class ResourceStorage
    {
        public static long FreeBytes(string path) => new DriveInfo(Path.GetPathRoot(path)).AvailableFreeSpace;
    }
}
