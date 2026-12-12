using System;
using System.IO;
using UnityEngine;

namespace YunJian.Riichi {
    static class ResourceStorage {
#if UNITY_EDITOR
        internal static Func<string,long> ReviewFreeBytes;
#endif
        // Callers supply the existing destination directory on the data volume.
        public static long FreeBytes(string path){
            try{
                long bytes;
#if UNITY_EDITOR
                if(ReviewFreeBytes!=null)bytes=ReviewFreeBytes(path);
                else
#endif
#if UNITY_ANDROID && !UNITY_EDITOR
                using(var stat=new AndroidJavaObject("android.os.StatFs",path))
                    bytes=stat.Call<long>("getAvailableBytes");
#else
                bytes=new DriveInfo(Path.GetPathRoot(path)).AvailableFreeSpace;
#endif
                return bytes>0?bytes:long.MaxValue;
            }catch(Exception){return long.MaxValue;}
        }
    }
}
