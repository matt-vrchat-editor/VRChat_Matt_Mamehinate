#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

public static class BoopLynxCiano {
    const string HostName = "Mamehinata_PC_kisekae (Windows)";
    const string GrassClipPath = "Assets/AVATAR PRINCIPAL/HairGreenTone/Heart_Grama.anim";
    const string CianoClipPath = "Assets/AVATAR PRINCIPAL/HairGreenTone/Heart_Ciano.anim";
    const string Done = "Assets/Editor/BoopLynxCiano.done";
    const float TargetHue = 141f / 360f;
    static readonly Color MintEmission = new Color(0.60f, 1f, 0.74f, 1f);

    struct Slot {
        public string OriginalTex;
        public string CianoTex;
        public string Material;
    }

    struct Chan {
        public string Path;
        public string Prop;
        public float Grass;
        public float Ciano;
    }

    static readonly Slot[] Slots = {
        new Slot {
            OriginalTex = "Assets/N/ShadowLynxHoodie/Texture/ParkaTex_Base_color_custom1.png",
            CianoTex = "Assets/AVATAR PRINCIPAL/HairGreenTone/Tex/ParkaTex_Base_color_custom1_ciano.png",
            Material = "Assets/AVATAR PRINCIPAL/HairGreenTone/Mats/Parka_color1_ciano.mat"
        },
        new Slot {
            OriginalTex = "Assets/N/ShadowLynxHoodie/Texture/ParkaTex_Base_color_custom2.png",
            CianoTex = "Assets/AVATAR PRINCIPAL/HairGreenTone/Tex/ParkaTex_Base_color_custom2_ciano.png",
            Material = "Assets/AVATAR PRINCIPAL/HairGreenTone/Mats/Parka_color2_ciano.mat"
        },
        new Slot {
            OriginalTex = "Assets/N/ShadowLynxHoodie/Texture/ShoesTex_Base_color_custom1.png",
            CianoTex = "Assets/AVATAR PRINCIPAL/HairGreenTone/Tex/ShoesTex_Base_color_custom1_ciano.png",
            Material = "Assets/AVATAR PRINCIPAL/HairGreenTone/Mats/Shoes_color1_ciano.mat"
        },
        new Slot {
            OriginalTex = "Assets/N/ShadowLynxHoodie/Texture/ShoesTex_Base_color_custom2.png",
            CianoTex = "Assets/AVATAR PRINCIPAL/HairGreenTone/Tex/ShoesTex_Base_color_custom2_ciano.png",
            Material = "Assets/AVATAR PRINCIPAL/HairGreenTone/Mats/Shoes_color2_ciano.mat"
        }
    };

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
                Debug.LogError("[BoopLynx] " + e);
            }
        };
    }

    [MenuItem("Tools/Boop and ShadowLynx ciano")]
    public static void Setup() {
        var shifted = 0;
        foreach (var slot in Slots) shifted += Rebuild(slot);
        WireBoop();
        AssetDatabase.SaveAssets();
        Debug.Log($"[BoopLynx] OK — ShadowLynx {shifted} pixels menta, Boop segue o cabelo");
    }

    static int Rebuild(Slot slot) {
        var src = Path.GetFullPath(slot.OriginalTex);
        var dst = Path.GetFullPath(slot.CianoTex);
        if (!File.Exists(src)) throw new Exception("Textura original ausente: " + slot.OriginalTex);
        var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false, false);
        if (!tex.LoadImage(File.ReadAllBytes(src))) throw new Exception("Falha ao ler " + slot.OriginalTex);
        var pixels = tex.GetPixels32();
        var count = 0;
        for (var i = 0; i < pixels.Length; i++) {
            var c = pixels[i];
            if (c.a < 8) continue;
            float h, s, v;
            var color = new Color(c.r / 255f, c.g / 255f, c.b / 255f, 1f);
            Color.RGBToHSV(color, out h, out s, out v);
            if (v < 0.08f || s < 0.18f) continue;
            if (h < 70f / 360f || h > 165f / 360f) continue;
            var sat = Mathf.Lerp(s, 0.40f, 0.85f);
            var mint = Color.HSVToRGB(TargetHue, sat, v);
            pixels[i] = new Color32(
                (byte)Mathf.RoundToInt(mint.r * 255f),
                (byte)Mathf.RoundToInt(mint.g * 255f),
                (byte)Mathf.RoundToInt(mint.b * 255f),
                c.a);
            count++;
        }
        if (count < 1000) throw new Exception("Poucos pixels verdes em " + slot.OriginalTex);
        tex.SetPixels32(pixels);
        tex.Apply(false, false);
        File.WriteAllBytes(dst, tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(slot.CianoTex, ImportAssetOptions.ForceUpdate);

        var mat = AssetDatabase.LoadAssetAtPath<Material>(slot.Material);
        var painted = AssetDatabase.LoadAssetAtPath<Texture2D>(slot.CianoTex);
        if (mat == null || painted == null) throw new Exception("Material ciano ausente: " + slot.Material);
        mat.SetTexture("_MainTex", painted);
        mat.SetTexture("_BaseMap", painted);
        mat.SetTexture("_BaseColorMap", painted);
        mat.SetColor("_EmissionColor", MintEmission);
        EditorUtility.SetDirty(mat);
        Debug.Log($"[BoopLynx] {Path.GetFileName(slot.Material)} tex={count} emission=99FFBD");
        return count;
    }

    static void WireBoop() {
        var host = FindNamed(HostName);
        if (host == null) throw new Exception("Nao achei o avatar");
        var roots = FindChildren(host.transform, "BoopSystem");
        var chans = new List<Chan>();
        foreach (var root in roots) {
            var rootPath = AnimationUtility.CalculateTransformPath(root, host.transform);
            if (rootPath.IndexOf("Quest", StringComparison.OrdinalIgnoreCase) >= 0) continue;
            if (rootPath.IndexOf("Android", StringComparison.OrdinalIgnoreCase) >= 0) continue;
            foreach (var ps in root.GetComponentsInChildren<ParticleSystem>(true)) {
                var path = AnimationUtility.CalculateTransformPath(ps.transform, host.transform);
                Collect(ps, path, chans);
            }
        }
        if (chans.Count == 0) throw new Exception("Nenhuma cor verde no Boop");

        var grass = AssetDatabase.LoadAssetAtPath<AnimationClip>(GrassClipPath);
        var ciano = AssetDatabase.LoadAssetAtPath<AnimationClip>(CianoClipPath);
        if (grass == null || ciano == null) throw new Exception("Clips do cabelo ausentes");
        foreach (var c in chans) {
            Set(grass, c.Path, c.Prop, c.Grass);
            Set(ciano, c.Path, c.Prop, c.Ciano);
        }
        EditorUtility.SetDirty(grass);
        EditorUtility.SetDirty(ciano);
        Debug.Log($"[BoopLynx] Boop {chans.Count / 3} cores em {chans[0].Path}");
    }

    static void Collect(ParticleSystem ps, string path, List<Chan> into) {
        var so = new SerializedObject(ps);
        var it = so.GetIterator();
        var seen = new HashSet<string>();
        while (it.Next(true)) {
            if (it.propertyType != SerializedPropertyType.Float) continue;
            var prop = it.propertyPath;
            if (!prop.EndsWith(".r", StringComparison.Ordinal)) continue;
            var colorSlot = prop.Contains("startColor") || prop.Contains("ColorModule.gradient")
                || prop.Contains("colorOverLifetime") || prop.Contains("colorOverTrail")
                || prop.Contains("ColorBySpeedModule");
            if (!colorSlot || (!prop.Contains("key") && !prop.Contains("Color.r"))) continue;
            if (!seen.Add(prop)) continue;
            var basePath = prop.Substring(0, prop.Length - 1);
            var g = so.FindProperty(basePath + "g");
            var b = so.FindProperty(basePath + "b");
            var a = so.FindProperty(basePath + "a");
            if (g == null || b == null) continue;
            var color = new Color(it.floatValue, g.floatValue, b.floatValue, a != null ? a.floatValue : 1f);
            var max = Mathf.Max(color.r, Mathf.Max(color.g, color.b));
            var min = Mathf.Min(color.r, Mathf.Min(color.g, color.b));
            if (max < 0.05f || (max - min) / max < 0.12f) continue;
            float h, s, v;
            Color.RGBToHSV(color, out h, out s, out v);
            if (h < 70f / 360f || h > 165f / 360f) continue;
            var mint = Color.HSVToRGB(TargetHue, s, v);
            mint.a = color.a;
            into.Add(new Chan { Path = path, Prop = prop, Grass = color.r, Ciano = mint.r });
            into.Add(new Chan { Path = path, Prop = basePath + "g", Grass = color.g, Ciano = mint.g });
            into.Add(new Chan { Path = path, Prop = basePath + "b", Grass = color.b, Ciano = mint.b });
        }
    }

    static void Set(AnimationClip clip, string path, string prop, float value) {
        AnimationUtility.SetEditorCurve(clip, new EditorCurveBinding {
            path = path,
            type = typeof(ParticleSystem),
            propertyName = prop
        }, new AnimationCurve(new Keyframe(0f, value)));
    }

    static GameObject FindNamed(string name) {
        return Resources.FindObjectsOfTypeAll<GameObject>()
            .FirstOrDefault(go => go.name == name && go.scene.IsValid() && go.scene.isLoaded && go.hideFlags == HideFlags.None);
    }

    static List<Transform> FindChildren(Transform root, string name) {
        var list = new List<Transform>();
        Walk(root, name, list);
        return list;
    }

    static void Walk(Transform t, string name, List<Transform> list) {
        if (t.name == name) list.Add(t);
        foreach (Transform c in t) Walk(c, name, list);
    }
}
#endif
