#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEngine;

public static class HairCianoEmission {
    const string Done = "Assets/Editor/HairCianoEmission.done";
    const string GradOut = "Assets/AVATAR PRINCIPAL/HairGreenTone/Tex/gradation_hair_mint.png";
    const string KuroOut = "Assets/AVATAR PRINCIPAL/HairGreenTone/Tex/Kurokuma_Color_custom_ciano.png";
    const float TargetHue = 141f / 360f;
    const float HueAdd = 0.351f;
    static readonly Color Mint = new Color(0.60f, 1f, 0.74f, 1f);

    [InitializeOnLoadMethod]
    static void AutoRun() {
        EditorApplication.delayCall += () => {
            if (File.Exists(Done)) return;
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) {
                EditorApplication.delayCall += AutoRun;
                return;
            }
            try {
                Setup();
                File.WriteAllText(Done, DateTime.Now.ToString("o"));
            } catch (Exception e) {
                Debug.LogError("[HairCianoEmission] " + e);
            }
        };
    }

    [MenuItem("Tools/Apply ciano emission")]
    public static void Setup() {
        var gradSrc = AssetDatabase.GUIDToAssetPath("ad814bf5192b40369be294e285e7c2a3");
        var kuroSrc = AssetDatabase.GUIDToAssetPath("f86715cf00bca7e342598cd0de59dbec");
        WriteMintGradation(gradSrc, GradOut);
        var shifted = WriteKurokumaMain(kuroSrc, KuroOut);
        CopyImporter(gradSrc, GradOut);
        CopyImporter(kuroSrc, KuroOut);

        var grad = AssetDatabase.LoadAssetAtPath<Texture2D>(GradOut);
        var main = AssetDatabase.LoadAssetAtPath<Texture2D>(KuroOut);
        var aurora = AssetDatabase.LoadAssetAtPath<Material>("Assets/AVATAR PRINCIPAL/HairGreenTone/Mats/black_aurora_ciano.mat");
        var kuro = AssetDatabase.LoadAssetAtPath<Material>("Assets/AVATAR PRINCIPAL/HairGreenTone/Mats/customkurokuma_ciano.mat");
        if (aurora == null || kuro == null || grad == null || main == null)
            throw new Exception("Material ou textura ciano ausente");

        aurora.SetColor("_EmissionColor", Mint);
        aurora.SetTexture("_EmissionGradTex", grad);
        kuro.SetColor("_EmissionColor", Mint);
        kuro.SetTexture("_EmissionGradTex", grad);
        kuro.SetTexture("_MainTex", main);
        kuro.SetTexture("_BaseMap", main);
        kuro.SetTexture("_BaseColorMap", main);
        EditorUtility.SetDirty(aurora);
        EditorUtility.SetDirty(kuro);
        AssetDatabase.SaveAssets();
        Debug.Log($"[HairCianoEmission] OK — emission 99FFBD, gradacao mint, kurokuma main {shifted} px");
    }

    static void WriteMintGradation(string src, string dst) {
        var pixels = LoadFile(src);
        for (var i = 0; i < pixels.Length; i++) {
            var p = pixels[i];
            float h, s, v;
            Color.RGBToHSV(new Color32(p.r, p.g, p.b, 255), out h, out s, out v);
            if (s < 0.12f || v < 0.05f || h < 70f / 360f || h > 170f / 360f) continue;
            var rgb = Color.HSVToRGB(TargetHue, Mathf.Lerp(s, 0.40f, 0.85f), v);
            pixels[i] = new Color32(
                (byte)Mathf.RoundToInt(rgb.r * 255f),
                (byte)Mathf.RoundToInt(rgb.g * 255f),
                (byte)Mathf.RoundToInt(rgb.b * 255f),
                p.a);
        }
        SavePng(dst, pixels, Side(src));
    }

    static int WriteKurokumaMain(string src, string dst) {
        var pixels = LoadFile(src);
        var n = 0;
        for (var i = 0; i < pixels.Length; i++) {
            var p = pixels[i];
            if (p.a < 8) continue;
            float h, s, v;
            Color.RGBToHSV(new Color32(p.r, p.g, p.b, 255), out h, out s, out v);
            var visH = Mathf.Repeat(h + HueAdd, 1f);
            var visS = Mathf.Clamp01(s * 1.75f);
            var visV = Mathf.Clamp01(v * 0.62f);
            if (visS < 0.22f || visV < 0.08f || visH < 90f / 360f || visH > 135f / 360f) continue;
            var rgb = Color.HSVToRGB(Mathf.Repeat(h + (TargetHue - visH), 1f), s, v);
            pixels[i] = new Color32(
                (byte)Mathf.RoundToInt(rgb.r * 255f),
                (byte)Mathf.RoundToInt(rgb.g * 255f),
                (byte)Mathf.RoundToInt(rgb.b * 255f),
                p.a);
            n++;
        }
        SavePng(dst, pixels, Side(src));
        return n;
    }

    static Color32[] LoadFile(string path) {
        var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        if (!tex.LoadImage(File.ReadAllBytes(path)))
            throw new Exception("Nao leu " + path);
        var pixels = tex.GetPixels32();
        UnityEngine.Object.DestroyImmediate(tex);
        return pixels;
    }

    static int Side(string path) {
        var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        tex.LoadImage(File.ReadAllBytes(path));
        var w = tex.width;
        UnityEngine.Object.DestroyImmediate(tex);
        return w;
    }

    static void SavePng(string path, Color32[] pixels, int width) {
        var height = pixels.Length / width;
        var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
        tex.SetPixels32(pixels);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
    }

    static void CopyImporter(string srcPath, string dstPath) {
        var src = AssetImporter.GetAtPath(srcPath) as TextureImporter;
        var dst = AssetImporter.GetAtPath(dstPath) as TextureImporter;
        if (src == null || dst == null) return;
        var settings = new TextureImporterSettings();
        src.ReadTextureSettings(settings);
        dst.SetTextureSettings(settings);
        dst.maxTextureSize = src.maxTextureSize;
        dst.textureCompression = src.textureCompression;
        dst.crunchedCompression = src.crunchedCompression;
        dst.compressionQuality = src.compressionQuality;
        dst.sRGBTexture = src.sRGBTexture;
        dst.alphaIsTransparency = src.alphaIsTransparency;
        dst.mipmapEnabled = src.mipmapEnabled;
        dst.SaveAndReimport();
    }
}
#endif
