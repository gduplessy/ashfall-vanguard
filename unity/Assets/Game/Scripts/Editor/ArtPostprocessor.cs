using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>Import settings for generated art in Resources/Art: sprites, bottom pivots for units, ASTC on Android.</summary>
public class ArtPostprocessor : AssetPostprocessor
{
    void OnPreprocessTexture()
    {
        if (!assetPath.Replace('\\', '/').Contains("Assets/Game/Resources/Art/")) return;
        var ti = (TextureImporter)assetImporter;
        string name = Path.GetFileNameWithoutExtension(assetPath);
        bool unit = name.StartsWith("troop_") || name.StartsWith("zombie_") || name.StartsWith("boss_") || name.StartsWith("crate_");
        bool big = name.StartsWith("bg_") || name == "keyart" || name == "map_bg";

        ti.textureType = TextureImporterType.Sprite;
        ti.spriteImportMode = SpriteImportMode.Single;
        ti.alphaIsTransparency = true;
        ti.mipmapEnabled = unit || name.StartsWith("icon_");           // units are drawn much smaller than source: mips avoid shimmer
        ti.filterMode = FilterMode.Trilinear;
        ti.anisoLevel = unit ? 2 : 1;
        ti.spritePixelsPerUnit = 100;
        ti.maxTextureSize = big ? 4096 : 2048;
        ti.textureCompression = TextureImporterCompression.CompressedHQ;

        var s = new TextureImporterSettings();
        ti.ReadTextureSettings(s);
        s.spriteMeshType = SpriteMeshType.FullRect;
        s.spriteAlignment = (int)(unit ? SpriteAlignment.BottomCenter : SpriteAlignment.Center);
        ti.SetTextureSettings(s);

        var android = ti.GetPlatformTextureSettings("Android");
        android.overridden = true;
        android.maxTextureSize = ti.maxTextureSize;
        android.format = big ? TextureImporterFormat.ASTC_4x4 : TextureImporterFormat.ASTC_5x5;
        android.compressionQuality = 100;
        ti.SetPlatformTextureSettings(android);
    }
}
