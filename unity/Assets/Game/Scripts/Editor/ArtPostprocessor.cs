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
        bool unit = name.StartsWith("troop_") || name.StartsWith("zombie_") || name.StartsWith("boss_") || name.StartsWith("crate_") || name.StartsWith("prop_");
        bool stage = name.StartsWith("lane_") || name.StartsWith("arena_");
        bool opaque = stage || name.StartsWith("hero_") || name == "keyart" || name == "map_bg";
        bool big = name == "keyart" || name == "map_bg";

        ti.textureType = TextureImporterType.Sprite;
        ti.spriteImportMode = SpriteImportMode.Single;
        ti.alphaSource = opaque ? TextureImporterAlphaSource.None : TextureImporterAlphaSource.FromInput;
        ti.alphaIsTransparency = !opaque;
        ti.mipmapEnabled = unit || name.StartsWith("icon_");           // units are drawn much smaller than source: mips avoid shimmer
        ti.filterMode = ti.mipmapEnabled ? FilterMode.Trilinear : FilterMode.Bilinear;
        ti.anisoLevel = 1;
        ti.spritePixelsPerUnit = 100;
        ti.maxTextureSize = (big || stage || name.StartsWith("boss_")) ? 2048 : 1024;
        ti.textureCompression = TextureImporterCompression.CompressedHQ;

        var s = new TextureImporterSettings();
        ti.ReadTextureSettings(s);
        s.spriteMeshType = (unit || name.StartsWith("icon_")) ? SpriteMeshType.Tight : SpriteMeshType.FullRect;
        s.spriteAlignment = (int)(unit ? SpriteAlignment.BottomCenter : SpriteAlignment.Center);
        ti.SetTextureSettings(s);

        var android = ti.GetPlatformTextureSettings("Android");
        android.overridden = true;
        android.maxTextureSize = ti.maxTextureSize;
        android.format = big ? TextureImporterFormat.ASTC_4x4 : stage ? TextureImporterFormat.ASTC_6x6 : TextureImporterFormat.ASTC_5x5;
        android.compressionQuality = 100;
        ti.SetPlatformTextureSettings(android);
    }
}
