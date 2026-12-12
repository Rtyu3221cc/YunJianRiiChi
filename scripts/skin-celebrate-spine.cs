using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using Spine;

static class SkinCelebrateSpine {
    sealed class Pages : TextureLoader {
        public void Load(AtlasPage page,string path){}
        public void Unload(object texture){}
    }

    static void Main(string[] args){
        var rows=File.ReadLines(args[0]).Select(path=>{
            using var reader=File.OpenText(Path.Combine(path,"atlas.txt"));
            var atlas=new Atlas(reader,"",new Pages());
            using var skeleton=File.OpenRead(Path.Combine(path,"skeleton.bytes"));
            var data=new SkeletonBinary(new AtlasAttachmentLoader(atlas)).ReadSkeletonData(skeleton);
            return data.Animations.Where(a=>a.Name=="celebrate"||a.Name=="celebrate_idle")
                .ToDictionary(a=>a.Name,a=>new {
                    durationMs=(int)Math.Round(a.Duration*1000),
                    eventMs=a.Timelines.OfType<EventTimeline>().SelectMany(t=>t.Events)
                        .Select(e=>(int)Math.Round(e.Time*1000)).ToArray()
                });
        });
        Console.WriteLine(JsonSerializer.Serialize(rows));
    }
}
