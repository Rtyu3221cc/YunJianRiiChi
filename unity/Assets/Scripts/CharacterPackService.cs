using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;
namespace YunJian.Riichi {
    [Serializable] public sealed class CharacterPackRecord {public string key,name,file,sha256,url,compression;public int id,version;public long bytes;public bool builtin,recommended,available;public int[] skins;public CharacterEntranceRecord entrance;}
    [Serializable] public sealed class CharacterPackCatalog {public int schema,protocol;public string platform;public CharacterPackRecord[] packs;}
    // Content identity is independent of the transport URL. Receipts are written last.
    public sealed partial class CharacterPackService:MonoBehaviour {
        public static CharacterPackService Instance {get;private set;}
        public static string RootOverride;
        public static bool RespectPreviewAvailability;
        public static int Revision {get;private set;}
        public static event Action Changed;
        static CharacterPackCatalog catalog;
        static readonly Dictionary<string,AssetBundle> bundles=new Dictionary<string,AssetBundle>();
        static readonly Dictionary<string,AssetBundleCreateRequest> bundleLoads=new Dictionary<string,AssetBundleCreateRequest>();
        static readonly HashSet<string> ready=new HashSet<string>();
        static readonly Dictionary<string,int> pins=new Dictionary<string,int>();
        static readonly Dictionary<string,string> owners=new Dictionary<string,string>();
        sealed class InstallMemo {public bool value;public float until;}
        static readonly Dictionary<string,InstallMemo> installedMemo=new Dictionary<string,InstallMemo>();
        static string memoRoot;
        static readonly Dictionary<string,int> visualVersions=new Dictionary<string,int>();static int visualSerial,visualDefault;
        internal static int VisualGeneration=>visualSerial;
        public static int VisualVersion(string owner)=>owner!=null&&visualVersions.TryGetValue(owner,out int version)?version:visualDefault;
#if UNITY_EDITOR
        public static int ReviewDiskChecks,ReviewSyncBundleLoads,ReviewAsyncBundleLoads,ReviewFullHashChecks,ReviewVerificationCacheHits;
        public static readonly List<string> ReviewDisplayOrder=new List<string>();
#endif
        readonly Queue<CharacterPackRecord> queue=new Queue<CharacterPackRecord>();
        readonly HashSet<string> queued=new HashSet<string>();
        public string DownloadKey,Stage="",Error="";public float Progress;public bool Busy=>DownloadKey!=null;
        public readonly Dictionary<string,string> Results=new Dictionary<string,string>();
        bool cancel,processing;
        readonly PackTransfer foreground=new PackTransfer();
        public Func<string,string> OverrideUrl;
        public static string Platform=>Application.platform==RuntimePlatform.Android?"android":"windows";
        public static string Root=>RootOverride??Path.Combine(Application.persistentDataPath,"character-packs-v1");
        public static CharacterPackRecord[] All {get{Ensure();return catalog.packs;}}
        public static CharacterPackRecord Find(string key)=>All.FirstOrDefault(p=>p.key==key);
        public static void Ensure(){if(catalog!=null)return;var asset=Resources.Load<TextAsset>("Majsoul/CharacterDirectory/packs-"+Platform);if(asset==null)throw new InvalidOperationException("角色资源目录尚未生成");catalog=JsonUtility.FromJson<CharacterPackCatalog>(CatalogText(asset.text));if(catalog.schema!=1||catalog.protocol!=1||catalog.platform!=Platform)throw new InvalidDataException("角色资源目录不兼容");}
        public static string HashFile(string path){using(var stream=File.OpenRead(path))using(var hash=SHA256.Create())return BitConverter.ToString(hash.ComputeHash(stream)).Replace("-","").ToLowerInvariant();}
        public static string FilePath(CharacterPackRecord pack){if(!System.Text.RegularExpressions.Regex.IsMatch(pack.key,"^[a-z0-9_-]+$"))throw new InvalidDataException("资源标识无效");return Path.Combine(Root,pack.key,pack.sha256+".bundle");}
        public static void RefreshInstalledCache(){installedMemo.Clear();memoRoot=Root;}
        public static bool Installed(string key){
            var p=Find(key);if(p==null)return false;if(p.builtin)return true;if(CharacterRoster.PreviewOnly&&!RespectPreviewAvailability)return p.available;if(!p.available||string.IsNullOrEmpty(p.sha256))return false;
            if(memoRoot!=Root)RefreshInstalledCache();
            bool memoize=Application.isPlaying&&Instance!=null;
            if(memoize&&installedMemo.TryGetValue(key,out var memo)&&memo.until>Time.realtimeSinceStartup)return memo.value;
#if UNITY_EDITOR
            ReviewDiskChecks++;
#endif
            string f=FilePath(p);bool value=File.Exists(f)&&new FileInfo(f).Length==p.bytes&&File.Exists(f+".ok")&&File.ReadAllText(f+".ok")==p.sha256;
            if(memoize)installedMemo[key]=new InstallMemo{value=value,until=Time.realtimeSinceStartup+1};return value;
        }
        public static bool Protected(string key)=>key=="yiji"||key=="erjietang";
        // Verified in this session; verification does not retain every pack in RAM.
        public static bool Ready(string key)=>Installed(key)&&(Protected(key)||ready.Contains(key));
        static void RejectPack(CharacterPackRecord p,AssetBundle bundle){
            if(bundle!=null)bundle.Unload(true);
            ReleaseCached(p.key);ready.Remove(p.key);
            string receipt=FilePath(p)+".ok";if(File.Exists(receipt))File.Delete(receipt);
            if(Instance!=null)Instance.Results[p.key]="加载失败，可重新下载";Notify();
        }
        // Checking the address does not decode a large portrait on every startup.
        static bool HasPortrait(CharacterPackRecord p,AssetBundle b)=>b!=null&&p.skins.Length>0&&b.Contains("skins/"+p.skins[0]+"/bighead");
        static bool LoadBundle(CharacterPackRecord p,out AssetBundle bundle){
            if(bundles.TryGetValue(p.key,out bundle)&&bundle!=null&&ready.Contains(p.key)){TouchBundle(p.key);return true;}
            if(!bundles.TryGetValue(p.key,out bundle)||bundle==null){
#if UNITY_EDITOR
                ReviewSyncBundleLoads++;
#endif
                // A table-entry consumer can arrive while the lobby is already
                // opening this same file. Reuse the request; Unity rejects a
                // second load of an identical bundle as an incompatible pack.
                if(bundleLoads.TryGetValue(p.key,out var loading))return FinishBundleLoad(p,loading,out bundle);
                bundle=AssetBundle.LoadFromFile(FilePath(p));
            }
            if(!HasPortrait(p,bundle)){RejectPack(p,bundle);bundle=null;return false;}
            RememberBundle(p.key,bundle);return true;
        }
        public static bool ContainsSkin(string key,int skin)=>Find(key)?.skins?.Contains(skin)==true;
        public static bool Supports(string key,int skin)=>Installed(key)&&ContainsSkin(key,skin);
        public static string Owner(string relative){if(owners.TryGetValue(relative,out var owner))return owner;var parts=relative.Split('/');if(parts.Length<2)return null;if(parts[0]=="Voice"||parts[0]=="Emoji")owner=parts[1];else if((parts[0]=="Skins"||parts[0]=="Spine")&&int.TryParse(parts[1],out int skin))owner=All.FirstOrDefault(p=>p.skins.Contains(skin))?.key;owners[relative]=owner;return owner;}
        public static T Asset<T>(string relative)where T:UnityEngine.Object {
            string owner=Owner(relative);if(owner==null||Protected(owner))return Resources.Load<T>("Majsoul/Characters/"+relative);
#if UNITY_EDITOR
            if(CharacterRoster.PreviewOnly&&!RespectPreviewAvailability)return UnityEditor.AssetDatabase.LoadAssetAtPath<T>("Assets/CharacterPacks/Source/"+owner+"/"+relative+Extension<T>(relative));
#endif
            if(!Installed(owner))return null;
            Touch(relative);
            var cached=Cached<T>(relative);
            if(cached!=null)return cached;
            if(missingAssets.Contains(relative))return null;
            if(!LoadBundle(Find(owner),out var bundle))return null;
            // Resolve an already-issued async request before using the bundle's
            // synchronous API (voice and table transitions can intersect UI preloads).
            var pending=Instance?.FindAssetRequest(relative);
            var asset=pending!=null?pending.asset as T:bundle.LoadAsset<T>(relative.ToLowerInvariant());
            if(asset!=null||pending==null||pending.isDone)RememberAsset(relative,owner,asset);
            return asset;
        }
        static string Extension<T>(string relative){if(typeof(T)==typeof(Texture2D))return ".png";if(typeof(T)==typeof(AudioClip))return ".mp3";if(relative.EndsWith("/skeleton"))return ".bytes";if(relative.EndsWith("/atlas")||relative.EndsWith("/info"))return ".txt";return ".json";}
        public static Texture2D Thumbnail(string key){var p=Find(key);return p==null?null:Resources.Load<Texture2D>("Majsoul/CharacterDirectory/Avatars/"+p.id);}
        public static bool Pinned(string key){lock(pins)return pins.TryGetValue(key,out int n)&&n>0;}
        public static void Pin(string key){lock(pins)pins[key]=pins.TryGetValue(key,out int n)?n+1:1;}
        public static void Unpin(string key){lock(pins)if(pins.TryGetValue(key,out int n))pins[key]=Math.Max(0,n-1);}
        static void Notify(){RefreshInstalledCache();Revision++;CharacterRoster.ReconcileInstalled();Changed?.Invoke();}
        public static bool Delete(string key,out string reason){
            reason="";var p=Find(key);if(p==null||p.builtin||Protected(key)){reason="基础角色不可删除";return false;}if(Pinned(key)){reason="资源正在对局或传输中使用，请稍后删除";return false;}if(Instance!=null&&(Instance.DownloadKey==key||Instance.queued.Contains(key))){reason="请先取消该角色的下载";return false;}
            if(Instance?.repairKey==key){reason="进场附件正在补齐，请稍后删除";return false;}
            Instance?.entranceVerified.Remove(key);Instance?.entranceFailures.Remove(key);ready.Remove(key);ReleaseCached(key);var folder=Path.GetDirectoryName(FilePath(p));if(Directory.Exists(folder)){if(!Path.GetFullPath(folder).StartsWith(Path.GetFullPath(Root)+Path.DirectorySeparatorChar,StringComparison.Ordinal))throw new InvalidDataException("资源路径越界");Directory.Delete(folder,true);}Instance?.Results.Remove(key);Notify();return true;
        }
        public static void DeleteAll(){foreach(var p in All.Where(p=>!p.builtin))Delete(p.key,out _);}
        void Awake(){if(Instance!=null&&Instance!=this){Destroy(this);return;}Instance=this;Ensure();Directory.CreateDirectory(Root);gameObject.AddComponent<CharacterResourceOverlay>();StartCoroutine(ValidateInstalled());StartCoroutine(ScanEntrances());}
        IEnumerator ValidateInstalled(){foreach(var p in All.Where(p=>!p.builtin&&p.available&&Installed(p.key)).ToArray()){string path=FilePath(p);if(CharacterPackFingerprint.Current(p,path)){
#if UNITY_EDITOR
ReviewVerificationCacheHits++;
#endif
ready.Add(p.key);yield return null;continue;}
#if UNITY_EDITOR
ReviewFullHashChecks++;
#endif
var task=Task.Run(()=>HashFile(path));while(!task.IsCompleted)yield return null;if(!Installed(p.key))continue;if(task.IsFaulted||task.Result!=p.sha256){ready.Remove(p.key);ReleaseCached(p.key);try{File.Delete(path+".ok");}catch(IOException){}Notify();}else {CharacterPackFingerprint.Remember(p,path);ready.Add(p.key);}yield return null;}}
        public void Download(string key,string source=null){var p=Find(key);if(p==null||p.builtin||!p.available||Installed(key)&&!EntranceRetry(key)||repairKey==key||!queued.Add(key))return;if(source!=null)sourceUrls[key]=source;queue.Enqueue(p);if(!processing)StartCoroutine(ProcessQueue());}
        readonly Dictionary<string,string> sourceUrls=new Dictionary<string,string>();
        public void DownloadGroup(bool recommended){foreach(var p in All.Where(p=>p.available&&!p.builtin&&(!recommended||p.recommended)))Download(p.key);}
        public void Cancel(){queue.Clear();queued.Clear();sourceUrls.Clear();cancel=true;foreground.Abort();}
        public bool Queued(string key)=>queued.Contains(key);
        IEnumerator ProcessQueue(){
            processing=true;
            while(queue.Count>0){
                var p=queue.Dequeue();cancel=false;Error="";DownloadKey=p.key;Progress=0;Stage="准备下载";
                foreground.Reset();
                foreground.report=(stage,progress)=>{Stage=stage;Progress=progress;};
                yield return Guard(DownloadOne(p),foreground);
                Error=foreground.error;
                Results[p.key]=cancel?"已取消，可继续":string.IsNullOrEmpty(Error)?"已安装":Installed(p.key)?"已安装，进场附件可稍后重试":"失败，可重试";
                queued.Remove(p.key);DownloadKey=null;
            }
            if(!cancel&&string.IsNullOrEmpty(Error)&&Stage=="已安装")Stage="下载完成";
            processing=false;
        }
        IEnumerator DownloadOne(CharacterPackRecord p){
            var attachment=EntranceRecord(p);
            bool bodyInstalled=Installed(p.key);
            long bodyBytes=bodyInstalled?0:p.bytes;
            long total=bodyBytes+(attachment?.bytes??0);
            string source=sourceUrls.TryGetValue(p.key,out var url)?url:OverrideUrl?.Invoke(p.key)??p.url;
            sourceUrls.Remove(p.key);
            if(!bodyInstalled){
                yield return DownloadPayload(foreground,source,FilePath(p),p.bytes,p.sha256,b=>HasPortrait(p,b),0,total,
                    beforeCommit:()=>{ready.Remove(p.key);ReleaseCached(p.key);});
                if(!foreground.succeeded)yield break;
                CharacterPackFingerprint.Remember(p,FilePath(p));
                ready.Add(p.key);Notify();
            }
            if(attachment!=null&&!EntranceVerified(p.key)){
                if(foreground.cancelled)yield break;
                foregroundEntranceKey=p.key;
                try{yield return TransferEntrance(p,attachment,foreground,bodyBytes,total);}
                finally{foregroundEntranceKey=null;}
                if(!foreground.succeeded)yield break;
            }
            Stage="已安装";Progress=1;
        }
        public static bool StartupSeen=>File.Exists(Path.Combine(Root,"startup-seen"));
        public static void MarkStartupSeen(){Directory.CreateDirectory(Root);File.WriteAllText(Path.Combine(Root,"startup-seen"),"1");}
        void OnDestroy(){foreground.Dispose();repair.Dispose();if(Instance==this){StopDisplayLoads();Instance=null;}}
        public static void ResetForReview(){
            if(Instance!=null){Instance.entranceVerified.Clear();Instance.entranceFailures.Clear();Instance.StopDisplayLoads();}
            foreach(string key in bundles.Keys.Concat(bundleLoads.Keys).Distinct().ToArray())ReleaseCached(key);
            visualVersions.Clear();visualDefault=++visualSerial;ResetDisplayCache();
            ready.Clear();pins.Clear();owners.Clear();catalog=null;RefreshInstalledCache();Revision++;
        }
#if UNITY_EDITOR
        public static int ReviewLoadedBundles=>bundles.Count;
        [Serializable] sealed class EditorBuildPlan {public string output;}
        public static string EditorBundlePath(CharacterPackRecord pack){
            string filename=string.IsNullOrEmpty(pack.file)?pack.key+"-v"+pack.version+"-windows.bundle":pack.file;
            string root=Path.GetFullPath(Path.Combine(Application.dataPath,"../.."));
            var asset=Resources.Load<TextAsset>("Majsoul/CharacterDirectory/build-plan");var plan=asset==null?null:JsonUtility.FromJson<EditorBuildPlan>(asset.text);
            foreach(string folder in new[]{plan?.output,"build/character-resources-all","build/character-resources-v1","build/character-pack-experiment","build/character-packs-cache"}){
                if(string.IsNullOrEmpty(folder))continue;string file=Path.GetFullPath(Path.Combine(root,folder,"windows",filename));
                if(file.StartsWith(root+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)&&File.Exists(file))return file;
            }
            throw new FileNotFoundException("缺少验证资源包，请先构建或下载编辑器缓存",filename);
        }
#endif
    }
}
