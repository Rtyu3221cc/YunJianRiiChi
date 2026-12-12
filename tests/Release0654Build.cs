using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
namespace YunJian.Riichi.Editor {
    // 0.6.54 test build: 0.6.53 checks plus the paipu list and match replay (original UI_Paipu / UI_Replay art at source size).
    public static class Release0654Build {
        [Serializable] sealed class TextureRecord {public string asset;public int width,height;public bool mipmap,readable;}
        [Serializable] sealed class ImportReport {public string version;public int versionCode;public List<TextureRecord> textures=new List<TextureRecord>();}
        public static void Run() {
            try {
                string output=Environment.GetEnvironmentVariable("YUNJIAN_RELEASE_REVIEW");
                if(string.IsNullOrEmpty(output))throw new Exception("YUNJIAN_RELEASE_REVIEW is required");
                Directory.CreateDirectory(output);
                var report=new ImportReport{version=ProjectSetup.ReleaseVersion,versionCode=ProjectSetup.ReleaseCode};
                var paths=new List<string>(Directory.GetFiles("Assets/Resources/Majsoul/Profile/TitleIcons","*.png"));
                foreach(string name in new[]{"using","illustFrame","illustBg","tabInsideNormal","tabInsideSelected","waitingroom_mask"})
                    paths.Add("Assets/Resources/Majsoul/Profile/Native/"+name+".png");
                paths.Add("Assets/Resources/Majsoul/Lobby/Sprites/Create/room_create_computer_text.png");
                foreach(string folder in new[]{"RecentOpponents","Spectate","RoomCustomization","Paipu"})
                    paths.AddRange(Directory.GetFiles("Assets/Resources/Majsoul/"+folder,"*.png"));
                paths.AddRange(Directory.GetFiles("Assets/Resources/Majsoul/Replay","*.png",SearchOption.AllDirectories));
                foreach(string raw in paths) {
                    string path=raw.Replace('\\','/');
                    AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceUpdate|ImportAssetOptions.ForceSynchronousImport);
                    var image=AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                    var importer=(TextureImporter)AssetImporter.GetAtPath(path);
                    byte[] bytes=File.ReadAllBytes(path);int Be32(int i)=>(bytes[i]<<24)|(bytes[i+1]<<16)|(bytes[i+2]<<8)|bytes[i+3];
                    if(image==null||image.width!=Be32(16)||image.height!=Be32(20)||importer.mipmapEnabled||importer.npotScale!=TextureImporterNPOTScale.None)
                        throw new Exception("Original UI import changed aspect or mipmaps: "+path);
                    if(path.EndsWith("waitingroom_mask.png")&&(!image.isReadable||image.GetPixels32()[0].a!=0))
                        throw new Exception("Native portrait mask must be readable with transparent corners");
                    report.textures.Add(new TextureRecord{asset=path,width=image.width,height=image.height,mipmap=importer.mipmapEnabled,readable=image.isReadable});
                }
                int replay=report.textures.FindAll(t=>t.asset.Contains("/Majsoul/Replay/")).Count,paipu=report.textures.FindAll(t=>t.asset.Contains("/Majsoul/Paipu/")).Count;
                if(replay!=32||paipu!=19)throw new Exception("Unexpected paipu/replay art count "+paipu+"/"+replay);
                foreach(string font in new[]{"Majsoul/Lobby/Fonts/room-footer","Majsoul/Profile/Fonts/haolong_0","Majsoul/Font/game"})
                    if(Resources.Load<Font>(font)==null)throw new Exception("Missing replay font "+font);
                var binding=Array.Find(CharacterHands.All,h=>h.key=="hand_youbeier");if(binding==null||binding.variants.Length!=4||Array.IndexOf(binding.characters,20000131)<0)throw new Exception("Missing Ubel special hand");
                foreach(var path in binding.variants)if(Resources.Load<GameObject>(path)==null)throw new Exception("Missing original hand prefab "+path);
                if(Resources.Load<Shader>("Majsoul/SkinEntranceComposite")==null)throw new Exception("Missing skin entrance composite shader");
                if(Resources.Load<Font>("Majsoul/Font/resource-names")==null)throw new Exception("Missing resource name font");
                if(Resources.Load(SkinEntranceAsset.ResourcePath(400107))==null)throw new Exception("Missing built-in 400107 entrance asset");
                if(Resources.Load<TextAsset>("Majsoul/SkinEntrance/celebrate-settings")==null)throw new Exception("Missing celebrate settings");
                if(Resources.Load<Texture2D>("Majsoul/Characters/UI/sushe_enlarge_button")==null)throw new Exception("Missing skin preview magnifier icon");
                if(Resources.Load<TextAsset>("Majsoul/Characters/Spine/40011003/2/atlas")!=null)throw new Exception("Built-in Saber part 2 must be removed; Saber v2 is a published pack");
                AssetDatabase.SaveAssets();
                File.WriteAllText(Path.Combine(output,"profile-imports.json"),JsonUtility.ToJson(report,true));
                Debug.Log("RELEASE IMPORTS VERIFIED "+report.textures.Count);
                ProjectSetup.BuildAndroid();
                EditorApplication.Exit(0);
            } catch(Exception e) {Debug.LogException(e);EditorApplication.Exit(1);}
        }
    }
}
