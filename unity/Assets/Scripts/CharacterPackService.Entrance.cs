using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

namespace YunJian.Riichi {
    [Serializable] public sealed class CharacterEntranceRecord {
        public string file, sha256, url;
        public int version;
        public long bytes;
        public int[] skins;
    }

    public sealed partial class CharacterPackService {
        sealed class PackTransfer : IDisposable {
            public bool succeeded, cancelled;
            public string error,stage;
            public UnityWebRequest request;
            public Action<string,float> report;
            public void Reset(){succeeded=false;cancelled=false;error=null;stage=null;report=null;}
            public void Abort(){cancelled=true;request?.Abort();}
            public void Dispose(){Abort();request?.Dispose();request=null;}
            public void Report(string value,float progress){stage=value;report?.Invoke(value,progress);}
            public void Fail(string message,string value,float progress){error=message;Report(value,progress);}
        }

        readonly PackTransfer repair=new PackTransfer();
        readonly HashSet<string> entranceVerified=new HashSet<string>();
        readonly HashSet<string> entranceChecking=new HashSet<string>();
        readonly HashSet<string> entranceReplacing=new HashSet<string>();
        readonly Dictionary<string,string> entranceFailures=new Dictionary<string,string>();
        string repairKey,foregroundEntranceKey,scanPriorityKey;
        bool EntranceTransferring(string key)=>repairKey==key||foregroundEntranceKey==key;
        public bool EntranceRetry(string key)=>EntranceRecord(Find(key))!=null&&!EntranceVerified(key)&&
            !EntranceTransferring(key)&&!entranceChecking.Contains(key)&&!Queued(key);
        public string EntranceStatus(string key){
            if(EntranceRecord(Find(key))==null||EntranceVerified(key))return null;
            if(EntranceTransferring(key))return "进场附件下载中";
            if(entranceChecking.Contains(key))return "进场附件校验中";
            if(Queued(key))return "进场附件待下载";
            return entranceFailures.TryGetValue(key,out var error)?"进场附件失败："+error:"进场附件待下载";
        }
        public Func<string,string> OverrideEntranceUrl;
        const string EntranceLogFile="skin-entrance-failures.jsonl";
        [Serializable] sealed class EntranceFailure {
            public string key,stage,error,time;
            public int version;
        }

#if UNITY_EDITOR
        public static string ReviewCatalogJson;
        public static string ReviewEntranceLogDirectory;
        public static Func<string,long> ReviewEntranceFreeBytes {set=>ResourceStorage.ReviewFreeBytes=value;}
        public static Func<IEnumerator> ReviewEntranceBeforeDownload;
        public bool ReviewEntranceScanDone {get;private set;}
        public int ReviewEntranceRepairAttempts {get;private set;}
#endif
        static string CatalogText(string builtIn){
#if UNITY_EDITOR
            return ReviewCatalogJson??builtIn;
#else
            return builtIn;
#endif
        }
        public static CharacterEntranceRecord EntranceRecord(CharacterPackRecord pack){
            var e=pack?.entrance;
            if(e==null||e.version<1||e.bytes<=0||e.sha256==null||!Regex.IsMatch(e.sha256,@"\A[0-9a-f]{64}\z")||
               string.IsNullOrEmpty(e.url)||e.file!=pack.key+"-entrance-v"+e.version+"-"+Platform+".bundle"||
               e.skins==null||e.skins.Length==0||e.skins.Distinct().Count()!=e.skins.Length||
               !e.skins.All(s=>pack.skins.Contains(s)))return null;
            return e;
        }
        public static string EntrancePath(CharacterPackRecord pack){
            var e=EntranceRecord(pack)??throw new InvalidDataException("Invalid entrance attachment: "+pack.key);
            return Path.Combine(Path.GetDirectoryName(FilePath(pack)),"entrance-"+e.sha256+".bundle");
        }
        public static string EntranceAddress(int skin)=>"entrance/"+skin;
        public bool EntrancePending(string key)=>entranceChecking.Contains(key)||entranceReplacing.Contains(key)||
            EntranceTransferring(key)||scanPriorityKey==key;
        public bool EntranceVerified(string key)=>entranceVerified.Contains(key);
        static bool HasReceipt(string path,long bytes,string hash){
            try{return File.Exists(path)&&new FileInfo(path).Length==bytes&&File.Exists(path+".ok")&&File.ReadAllText(path+".ok")==hash;}
            catch(IOException){return false;}
            catch(UnauthorizedAccessException){return false;}
        }
        IEnumerator ScanEntrances(){
            var active=CharacterRoster.Active.character;
            var candidates=All.Where(p=>EntranceRecord(p)!=null&&Installed(p.key))
                .OrderByDescending(p=>p.key==active).ToArray();
            if(candidates.Any(p=>p.key==active))scanPriorityKey=active;
            foreach(var pack in candidates){
                var e=EntranceRecord(pack);
                if(HasReceipt(EntrancePath(pack),e.bytes,e.sha256))entranceChecking.Add(pack.key);
            }
            // Give the normal display preload and editor transport hook a frame.
            yield return null;
            var missing=new List<CharacterPackRecord>();
            foreach(var pack in candidates){
                if(!Installed(pack.key)||entranceVerified.Contains(pack.key)){
                    entranceChecking.Remove(pack.key);
                    if(scanPriorityKey==pack.key)scanPriorityKey=null;
                    continue;
                }
                var e=EntranceRecord(pack);
                if(entranceChecking.Contains(pack.key)){
                    string path=EntrancePath(pack);
                    Pin(pack.key);
                    try{
                        var verify=Task.Run(()=>HashFile(path));
                        while(!verify.IsCompleted)yield return null;
                        if(verify.Status==TaskStatus.RanToCompletion&&verify.Result==e.sha256&&HasReceipt(path,e.bytes,e.sha256))
                            entranceVerified.Add(pack.key);
                        else {
                            RecordEntranceFailure(pack,e,"启动校验","进场附件摘要校验失败");
                            InvalidateEntranceFile(path);
                        }
                    }finally{Unpin(pack.key);entranceChecking.Remove(pack.key);}
                }
                if(!entranceVerified.Contains(pack.key))missing.Add(pack);
                else if(scanPriorityKey==pack.key)scanPriorityKey=null;
            }
            foreach(var pack in missing){
                while(processing)yield return null;
                if(scanPriorityKey==pack.key)scanPriorityKey=null;
                if(!Installed(pack.key)||entranceVerified.Contains(pack.key))continue;
                repairKey=pack.key;
                repair.Reset();
#if UNITY_EDITOR
                ReviewEntranceRepairAttempts++;
#endif
                var e=EntranceRecord(pack);
                yield return TransferEntrance(pack,e,repair,0,e.bytes);
                repairKey=null;
            }
#if UNITY_EDITOR
            ReviewEntranceScanDone=true;
#endif
        }
        void RecordEntranceFailure(CharacterPackRecord pack,CharacterEntranceRecord record,string stage,string error){
            entranceFailures[pack.key]=error;
            Debug.LogWarning("Entrance attachment "+pack.key+" v"+record.version+" "+stage+": "+error);
            try{
                string directory=Application.persistentDataPath;
#if UNITY_EDITOR
                directory=ReviewEntranceLogDirectory??directory;
#endif
                Directory.CreateDirectory(directory);
                string path=Path.Combine(directory,EntranceLogFile);
                var entry=new EntranceFailure{key=pack.key,version=record.version,stage=stage,error=error,
                    time=DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(9)).ToString("O")};
                string line=JsonUtility.ToJson(entry)+"\n";
                if(File.Exists(path)&&new FileInfo(path).Length>=16*1024)File.WriteAllText(path,line,new UTF8Encoding(false));
                else File.AppendAllText(path,line,new UTF8Encoding(false));
            }catch(Exception ex){Debug.LogWarning("Could not write entrance diagnostics: "+ex.GetType().Name);}
        }
        internal void EntranceLoadFailed(CharacterPackRecord pack){
            entranceVerified.Remove(pack.key);
            RecordEntranceFailure(pack,EntranceRecord(pack),"打开已安装附件","进场附件无法读取，请重试");
        }
        IEnumerator TransferEntrance(CharacterPackRecord pack,CharacterEntranceRecord record,PackTransfer transfer,long offset,long total){
            yield return Guard(DownloadEntrance(pack,record,transfer,offset,total),transfer);
            if(transfer.succeeded){entranceVerified.Add(pack.key);entranceFailures.Remove(pack.key);}
            else if(!transfer.cancelled)RecordEntranceFailure(pack,record,transfer.stage??"准备下载",transfer.error??"进场附件下载未完成");
        }
        static void InvalidateEntranceFile(string path){
            try{
                if(File.Exists(path+".ok"))File.Delete(path+".ok");
                if(File.Exists(path))File.Delete(path);
            }
            catch(IOException error){Debug.LogWarning(error.Message);}
            catch(UnauthorizedAccessException error){Debug.LogWarning(error.Message);}
        }
        IEnumerator DownloadEntrance(CharacterPackRecord pack,CharacterEntranceRecord e,PackTransfer transfer,long offset,long total){
#if UNITY_EDITOR
            if(ReviewEntranceBeforeDownload!=null)yield return ReviewEntranceBeforeDownload();
#endif
            string path=EntrancePath(pack);
            string url=OverrideEntranceUrl?.Invoke(pack.key)??e.url;
            if(!HasReceipt(path,e.bytes,e.sha256))InvalidateEntranceFile(path);
            try{
                yield return DownloadPayload(transfer,url,path,e.bytes,e.sha256,
                    bundle=>e.skins.All(s=>bundle.LoadAsset<SkinEntranceAsset>(EntranceAddress(s))!=null),
                    offset,total,"进场附件",beforeValidation:()=>{
                        entranceVerified.Remove(pack.key);
                        entranceReplacing.Add(pack.key);
                        return SkinEntranceLoad.ReleaseForValidation(pack.key);
                    });
            }finally{
                entranceReplacing.Remove(pack.key);
                if(!transfer.succeeded&&!HasReceipt(path,e.bytes,e.sha256))InvalidateEntranceFile(path);
            }
        }
        static IEnumerator Guard(IEnumerator work,PackTransfer transfer){
            var stack=new Stack<IEnumerator>();
            stack.Push(work);
            while(stack.Count>0){
                object value;
                try{
                    var top=stack.Peek();
                    if(!top.MoveNext()){(stack.Pop() as IDisposable)?.Dispose();continue;}
                    value=top.Current;
                    if(value is IEnumerator nested){stack.Push(nested);continue;}
                }catch(Exception error){
                    transfer.succeeded=false;
                    // Exception messages can contain a local path or the source URL.
                    transfer.Fail("资源操作失败（"+error.GetType().Name+"）",transfer.stage??"准备下载",0);
                    transfer.request?.Dispose();
                    transfer.request=null;
                    while(stack.Count>0)(stack.Pop() as IDisposable)?.Dispose();
                    break;
                }
                yield return value;
            }
        }
        static IEnumerator DownloadPayload(PackTransfer transfer,string url,string final,long bytes,string digest,
            Func<AssetBundle,bool> validate,long offset,long total,string label="资源",Action beforeCommit=null,
            Func<IEnumerator> beforeValidation=null){
            transfer.succeeded=false;
            string part=final+".part",receipt=final+".ok";
            string directory=Path.GetDirectoryName(final);
            Directory.CreateDirectory(directory);
            if(string.IsNullOrEmpty(url)){transfer.Fail("下载地址不可用","下载失败",0);yield break;}
            for(int attempt=0;attempt<2&&!transfer.cancelled;attempt++){
                long start=File.Exists(part)?new FileInfo(part).Length:0;
                if(start>bytes){File.Delete(part);start=0;}
                float Progress(long value)=>Mathf.Clamp01((offset+value)/(float)total);
                if(ResourceStorage.FreeBytes(directory)<bytes-start+1048576){transfer.Fail("存储空间不足，请清理资源","空间不足",Progress(start));yield break;}
                if(start<bytes){
                    string downloading=label=="资源"?"下载中":"下载"+label;
                    transfer.Report(downloading,Progress(start));
                    using(var request=UnityWebRequest.Get(url)){
                        transfer.request=request;
                        try{
                            request.downloadHandler=new DownloadHandlerFile(part,start>0){removeFileOnAbort=false};
                            request.timeout=300;
                            request.redirectLimit=10;
                            if(start>0)request.SetRequestHeader("Range","bytes="+start+"-");
                            var op=request.SendWebRequest();
                            while(!op.isDone){transfer.Report(downloading,Progress(start+(long)request.downloadedBytes));yield return null;}
                            if(transfer.cancelled)break;
                            if(start>0&&(request.responseCode==200||request.responseCode==416||request.responseCode==0&&request.result==UnityWebRequest.Result.Success)){File.Delete(part);continue;}
                            if(request.result!=UnityWebRequest.Result.Success){
                                string reason=request.responseCode>=400?"HTTP "+request.responseCode:
                                    request.result==UnityWebRequest.Result.DataProcessingError?"无法写入文件":"无法读取下载源";
                                transfer.Fail(reason,"下载"+label,Progress(start));yield break;
                            }
                        }finally{transfer.request=null;}
                    }
                }
                if(!File.Exists(part)||new FileInfo(part).Length!=bytes){transfer.Fail(label+"文件大小不符，请重试","下载未完成",Progress(start));yield break;}
                transfer.Report("校验"+label,Progress(bytes));
                var task=Task.Run(()=>HashFile(part));
                while(!task.IsCompleted)yield return null;
                if(transfer.cancelled)break;
                if(task.Status!=TaskStatus.RanToCompletion||task.Result!=digest){
                    File.Delete(part);
                    transfer.Fail(label+"摘要校验失败","校验失败",Progress(0));
                    yield break;
                }
                transfer.Report("加载"+label,Progress(bytes));
                if(beforeValidation!=null)yield return beforeValidation();
                if(transfer.cancelled)break;
                var load=AssetBundle.LoadFromFileAsync(part);
                yield return load;
                var bundle=load.assetBundle;
                bool compatible=false;
                if(bundle!=null){try{compatible=validate(bundle);}finally{bundle.Unload(true);}}
                if(transfer.cancelled)break;
                if(!compatible){File.Delete(part);transfer.Fail(label+"与当前客户端不兼容","加载失败",Progress(0));yield break;}
                beforeCommit?.Invoke();
                if(File.Exists(receipt))File.Delete(receipt);
                if(File.Exists(final))File.Replace(part,final,null);else File.Move(part,final);
                File.WriteAllText(receipt+".tmp",digest);
                File.Move(receipt+".tmp",receipt);
                transfer.succeeded=true;
                yield break;
            }
            if(transfer.cancelled)transfer.Report("已取消，可继续下载",0);
            else transfer.Fail("下载源不支持续传，请重试","下载失败，可重试",0);
        }
    }
}
