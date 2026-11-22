using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Applies sprite settings (pixels-per-unit, pivot, 9-slice border) to the rendered art pack
/// from ArtSource/manifest.json, so re-rendered art imports correctly with no manual steps.
/// </summary>
public class ArtImporter : AssetPostprocessor
{
    const string Root = "Assets/Resources/Art/";

    [System.Serializable] class Entry { public string name; public float ppu = 100; public float[] pivot; public float[] border; }
    [System.Serializable] class Manifest { public Entry[] items; }

    static Dictionary<string, Entry> cache;

    static Dictionary<string, Entry> Load()
    {
        if (cache != null) return cache;
        cache = new Dictionary<string, Entry>();
        string path = Path.Combine(Directory.GetCurrentDirectory(), "ArtSource/manifest.json");
        if (!File.Exists(path)) return cache;
        var m = JsonUtility.FromJson<Manifest>(File.ReadAllText(path));
        foreach (var e in m.items) cache[e.name] = e;
        return cache;
    }

    void OnPreprocessAudio()
    {
        if (!assetPath.StartsWith("Assets/Resources/Audio/")) return;
        var ai = (AudioImporter)assetImporter;
        var st = ai.defaultSampleSettings;
        bool music = assetPath.Contains("/music_");
        st.loadType = music ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
        st.compressionFormat = AudioCompressionFormat.Vorbis;
        st.quality = music ? 0.6f : 0.7f;
        ai.defaultSampleSettings = st;
        ai.forceToMono = !music;
    }

    void OnPreprocessTexture()
    {
        if (!assetPath.StartsWith(Root)) return;
        cache = null;
        string key = assetPath.Substring(Root.Length).Replace(".png", "");
        var ti = (TextureImporter)assetImporter;
        ti.textureType = TextureImporterType.Sprite;
        ti.spriteImportMode = SpriteImportMode.Single;
        ti.mipmapEnabled = false;
        ti.alphaIsTransparency = true;
        ti.filterMode = FilterMode.Bilinear;
        ti.wrapMode = TextureWrapMode.Clamp;
        ti.textureCompression = TextureImporterCompression.Uncompressed;
        ti.maxTextureSize = 2048;
        if (!Load().TryGetValue(key, out var e)) return;
        ti.spritePixelsPerUnit = e.ppu;
        var s = new TextureImporterSettings();
        ti.ReadTextureSettings(s);
        s.spriteMeshType = SpriteMeshType.FullRect;
        s.spriteAlignment = (int)SpriteAlignment.Custom;
        if (e.pivot != null && e.pivot.Length == 2) s.spritePivot = new Vector2(e.pivot[0], e.pivot[1]);
        if (e.border != null && e.border.Length == 4) s.spriteBorder = new Vector4(e.border[0], e.border[1], e.border[2], e.border[3]);
        ti.SetTextureSettings(s);
    }
}
