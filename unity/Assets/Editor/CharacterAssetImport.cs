using UnityEditor;
using UnityEngine;
namespace YunJian.Riichi.Editor {
    // Preserve source dimensions and transparent padding, including narrow UI sprites.
    public sealed class CharacterAssetImport:AssetPostprocessor {
        public override int GetPostprocessOrder()=>1200;
        void OnPreprocessTexture(){if(!assetPath.StartsWith("Assets/Resources/Majsoul/Characters/")&&!assetPath.StartsWith("Assets/CharacterPacks/Source/")&&!assetPath.StartsWith("Assets/Resources/Majsoul/CharacterDirectory/"))return;var i=(TextureImporter)assetImporter;bool entrance=assetPath.Contains("/Entrance/");i.textureType=TextureImporterType.Default;i.npotScale=TextureImporterNPOTScale.None;i.alphaIsTransparency=!assetPath.Contains("/Spine/")&&!entrance;i.maxTextureSize=8192;i.textureCompression=TextureImporterCompression.Uncompressed;if(!entrance){i.wrapMode=TextureWrapMode.Clamp;i.mipmapEnabled=false;}}
        public static void Configure(){AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);}
    }
}
