using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;
using YunJian.Riichi;

var options = new JsonSerializerOptions { IncludeFields = true };
foreach (string path in args)
{
    using var file = File.OpenRead(path);
    using var gzip = path.EndsWith(".gz") ? new GZipStream(file, CompressionMode.Decompress) : null;
    using var input = new StreamReader((Stream)gzip ?? file);
    var timeline = new PaipuReplayer(input.ReadToEnd());
    string record = Path.GetFileName(path);
    var summaries = Enumerable.Range(0, timeline.HandCount).Select(hand => new {
        summary = timeline.Summary(hand), wallCode = timeline.WallCode(hand), salt = timeline.WallSalt(hand)
    }).ToArray();
    Console.WriteLine(JsonSerializer.Serialize(new { record, summaries }, options));
    var checkpoints = new System.Collections.Generic.List<(int frame, string json, string wall)>();
    for (int frame = 0; frame < timeline.FrameCount; frame++)
    {
        var views = Enumerable.Range(0, timeline.Seats).Select(seat => timeline.ViewAt(frame, seat)).ToArray();
        int hand = timeline.HandIndex(frame), eventIndex = timeline.EventIndex(frame);
        var wall = timeline.WallAt(frame, 0);
        var positions = wall.SelectMany(section => section).ToArray();
        Require(positions.Length == (timeline.Seats == 3 ? 108 : 136) &&
            positions.Select(t => t.index).Distinct().Count() == positions.Length, "wall is one permutation");
        Require(wall[1].Count(t => t.tint == PaipuReplayer.WallTint.Live) == views[0].remaining, "live count");
        Require(wall[2].Where(t => t.tint == PaipuReplayer.WallTint.Dora).Select(t => t.tile)
            .SequenceEqual(views[0].indicators), "visible indicator indices");
        for (int seat = 0; seat < views.Length; seat++)
        {
            var view = views[seat];
            var seatWall = timeline.WallAt(frame, seat)[0];
            Require(seatWall.Where(t => t.tint == PaipuReplayer.WallTint.OwnDeal).Select(t => t.tile)
                .SequenceEqual(view.openingHand), "deal tint follows absolute seat and opening draw");
            int turn = timeline.TurnNumber(frame, seat);
            Require(timeline.TurnFrame(hand, seat, turn) <= frame &&
                (turn == timeline.TurnCount(hand, seat) || timeline.TurnFrame(hand, seat, turn + 1) > frame), "turn bounds");
        }
        var json = JsonSerializer.Serialize(views, options);
        if (eventIndex == 0 || eventIndex % 19 == 0 || frame + 1 == timeline.FrameCount)
            checkpoints.Add((frame, json, JsonSerializer.Serialize(wall, options)));
        Console.WriteLine(JsonSerializer.Serialize(new { record, frame, eventIndex, kind = timeline.EventKind(frame), views }, options));

        void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidDataException($"{record} frame {frame}: {message}");
        }
    }
    for (int i = checkpoints.Count - 1; i >= 0; i--)
    {
        var point = checkpoints[i];
        var views = new RoomView[timeline.Seats];
        for (int seat = views.Length - 1; seat >= 0; seat--) views[seat] = timeline.ViewAt(point.frame, seat);
        if (JsonSerializer.Serialize(views, options) != point.json ||
            JsonSerializer.Serialize(timeline.WallAt(point.frame, 0), options) != point.wall)
            throw new InvalidDataException($"{record} frame {point.frame}: reverse seek or perspective changed state");
    }
}
