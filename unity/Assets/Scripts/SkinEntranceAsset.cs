using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace YunJian.Riichi {
    [Serializable] public sealed class SkinEntranceAudio {
        public string path,eventName;
        public AudioClip clip;
    }

    [Serializable] public sealed class SkinEntranceOrder {
        [Serializable] public sealed class Layer {
            public string part;
            public int layer,queue;
        }
        [Serializable] public sealed class Segment {
            public int afterPart,afterLayer;
            public RendererSlots[] renderers;
        }
        [Serializable] public sealed class RendererSlots {
            public int index;
            // Empty means this renderer belongs entirely to this segment.
            public int[] slots;
        }
        public Layer[] layers;
        public Segment[] segments;
    }

    public sealed class SkinEntranceAsset : ScriptableObject {
        public GameObject effectRoot;
        public SkinEntranceOrder order;
        public float skeletonScale=1;
        public float referencePixelsPerUnit=100;
        public Vector2 skeletonOrigin;
        public Texture2D mask;
        public Vector2 maskCenter,maskSize;
        public float emissionCompression;
        public float cameraNear, cameraFar, cameraZ;
        public SkinEntranceAudio[] audio;
        public static string ResourcePath(int skin)=>"Majsoul/SkinEntrance/"+skin+"/Entrance";
        public float RawToCanvas=>skeletonScale*referencePixelsPerUnit;
    }

    sealed class SkinEntranceSound : IDisposable {
        readonly HashSet<(string path,float time)> played=new HashSet<(string,float)>();
        AudioSource output;
#if UNITY_EDITOR
        public AudioSource ReviewOutput=>output;
#endif
        public bool Play(GameObject owner,SkinEntranceAsset asset,string animation,float time){
            float gain=AppPreferences.Gain(2);
            var clip=asset?.audio?.FirstOrDefault(entry=>entry.eventName==animation);
            if(owner==null||gain<=0||clip?.clip==null||!played.Add((clip.path,time)))return false;
            if(output==null){
                output=owner.AddComponent<AudioSource>();
                output.playOnAwake=false;
                output.spatialBlend=0;
            }
            output.PlayOneShot(clip.clip,gain);
            return true;
        }
        public void Stop(){if(output!=null)output.Stop();played.Clear();}
        public void Dispose(){Stop();if(output!=null)UnityEngine.Object.Destroy(output);output=null;}
    }
}
