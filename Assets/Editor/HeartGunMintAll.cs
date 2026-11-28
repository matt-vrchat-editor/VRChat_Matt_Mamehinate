#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

public static class HeartGunMintAll {
    const string HostName = "Mamehinata_PC_kisekae (Windows)";
    const string GrassClipPath = "Assets/AVATAR PRINCIPAL/HairGreenTone/Heart_Grama.anim";
    const string CianoClipPath = "Assets/AVATAR PRINCIPAL/HairGreenTone/Heart_Ciano.anim";
    const string MatDir = "Assets/AVATAR PRINCIPAL/HairGreenTone/Mats";
    const string Done = "Assets/Editor/HeartGunMintAll.done";
    const float TargetHue = 141f / 360f;

    struct Chan {
        public string Path;
        public Type Type;
        public string Prop;
        public float Grass;
        public float Ciano;
    }

    struct MatSwap {
        public string Path;
        public int Slot;
        public Material Grass;
        public Material Ciano;
    }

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
                Debug.LogError("[HeartMint] " + e);
            }
        };
    }

    [MenuItem("Tools/Heart gun mint all")]
    public static void Setup() {
        var host = FindNamed(HostName);
        if (host == null) throw new Exception("Nao achei o avatar");
        var guns = FindChildren(host.transform, "Heart_Gun_Gimmick");
        if (guns.Count == 0) throw new Exception("Nao achei o Heart Gun");

        var chans = new List<Chan>();
        var swaps = new List<MatSwap>();
        var clones = new Dictionary<Material, Material>();
        var seen = new HashSet<string>();
        var total = 0;
        var colored = 0;
        var skipped = new List<string>();

        foreach (var gun in guns) {
            foreach (var ps in gun.GetComponentsInChildren<ParticleSystem>(true)) {
                var path = AnimationUtility.CalculateTransformPath(ps.transform, host.transform);
                if (path.IndexOf("Quest", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                if (path.IndexOf("Android", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                total++;
                var before = chans.Count;
                CollectParticle(ps, path, chans, seen);
                var renderer = ps.GetComponent<ParticleSystemRenderer>();
                if (renderer != null) CollectMaterials(renderer, path, swaps, clones);
                if (chans.Count == before && !swaps.Exists(s => s.Path == path)) {
                    var c = ps.main.startColor.color;
                    skipped.Add($"{path} start=({c.r:F2},{c.g:F2},{c.b:F2})");
                } else colored++;
            }
            foreach (var light in gun.GetComponentsInChildren<Light>(true)) {
                if (!IsGreen(light.color)) continue;
                var path = AnimationUtility.CalculateTransformPath(light.transform, host.transform);
                AddColor(chans, seen, path, typeof(Light), "m_Color.", light.color);
            }
        }
        if (chans.Count == 0 && swaps.Count == 0) throw new Exception("Nenhuma cor verde no Heart Gun");

        var grass = AssetDatabase.LoadAssetAtPath<AnimationClip>(GrassClipPath);
        var ciano = AssetDatabase.LoadAssetAtPath<AnimationClip>(CianoClipPath);
        if (grass == null || ciano == null) throw new Exception("Clips do coracao ausentes");
        StripHeart(grass);
        StripHeart(ciano);
        foreach (var c in chans) {
            SetFloat(grass, c, c.Grass);
            SetFloat(ciano, c, c.Ciano);
        }
        foreach (var s in swaps) {
            SetMat(grass, s.Path, s.Slot, s.Grass);
            SetMat(ciano, s.Path, s.Slot, s.Ciano);
        }
        EditorUtility.SetDirty(grass);
        EditorUtility.SetDirty(ciano);
        AssetDatabase.SaveAssets();
        Debug.Log($"[HeartMint] OK — {colored}/{total} particulas, {chans.Count / 3} cores, {swaps.Count} materiais");
        foreach (var line in skipped) Debug.Log("[HeartMint] sem verde: " + line);
    }

    static void CollectParticle(ParticleSystem ps, string path, List<Chan> into, HashSet<string> seen) {
        var so = new SerializedObject(ps);
        var it = so.GetIterator();
        while (it.Next(true)) {
            if (it.propertyType != SerializedPropertyType.Float) continue;
            var prop = it.propertyPath;
            if (!prop.EndsWith(".r", StringComparison.Ordinal)) continue;
            if (!IsColorProp(prop)) continue;
            var basePath = prop.Substring(0, prop.Length - 1);
            var g = so.FindProperty(basePath + "g");
            var b = so.FindProperty(basePath + "b");
            var a = so.FindProperty(basePath + "a");
            if (g == null || b == null) continue;
            var color = new Color(it.floatValue, g.floatValue, b.floatValue, a != null ? a.floatValue : 1f);
            if (!IsGreen(color)) continue;
            AddColor(into, seen, path, typeof(ParticleSystem), basePath, color);
        }
    }

    static void CollectMaterials(ParticleSystemRenderer renderer, string path, List<MatSwap> swaps, Dictionary<Material, Material> clones) {
        var mats = renderer.sharedMaterials;
        for (var i = 0; i < mats.Length; i++) {
            var src = mats[i];
            if (src == null || !MaterialHasGreen(src)) continue;
            var clone = EnsureClone(src, clones);
            if (clone == null) continue;
            swaps.Add(new MatSwap { Path = path, Slot = i, Grass = src, Ciano = clone });
        }
    }

    static bool MaterialHasGreen(Material mat) {
        foreach (var prop in new[] { "_EmissionColor", "_Color", "_TintColor", "_BaseColor" }) {
            if (!IsColorProperty(mat, prop)) continue;
            if (IsGreen(mat.GetColor(prop))) return true;
        }
        return false;
    }

    static Material EnsureClone(Material src, Dictionary<Material, Material> map) {
        if (map.TryGetValue(src, out var cached)) return cached;
        var srcPath = AssetDatabase.GetAssetPath(src);
        if (string.IsNullOrEmpty(srcPath)) return null;
        if (!Directory.Exists(MatDir)) Directory.CreateDirectory(MatDir);
        var dstPath = MatDir + "/" + src.name + "_ciano.mat";
        if (AssetDatabase.LoadAssetAtPath<Material>(dstPath) == null)
            AssetDatabase.CopyAsset(srcPath, dstPath);
        var clone = AssetDatabase.LoadAssetAtPath<Material>(dstPath);
        if (clone == null) return null;
        foreach (var prop in new[] { "_EmissionColor", "_Color", "_TintColor", "_BaseColor" }) {
            if (!IsColorProperty(src, prop) || !IsColorProperty(clone, prop)) continue;
            var color = src.GetColor(prop);
            if (!IsGreen(color)) continue;
            clone.SetColor(prop, Shift(color));
        }
        EditorUtility.SetDirty(clone);
        map[src] = clone;
        return clone;
    }

    static bool IsColorProperty(Material mat, string prop) {
        if (mat == null || mat.shader == null) return false;
        int index = mat.shader.FindPropertyIndex(prop);
        return index >= 0 && mat.shader.GetPropertyType(index) == ShaderPropertyType.Color;
    }

    static void AddColor(List<Chan> into, HashSet<string> seen, string path, Type type, string basePath, Color color) {
        var key = path + "|" + type.Name + "|" + basePath;
        if (!seen.Add(key)) return;
        var mint = Shift(color);
        into.Add(new Chan { Path = path, Type = type, Prop = basePath + "r", Grass = color.r, Ciano = mint.r });
        into.Add(new Chan { Path = path, Type = type, Prop = basePath + "g", Grass = color.g, Ciano = mint.g });
        into.Add(new Chan { Path = path, Type = type, Prop = basePath + "b", Grass = color.b, Ciano = mint.b });
    }

    static bool IsColorProp(string prop) {
        var slot = prop.Contains("startColor") || prop.Contains("ColorModule")
            || prop.Contains("colorOverLifetime") || prop.Contains("colorOverTrail")
            || prop.Contains("ColorBySpeed") || prop.Contains("TrailModule");
        return slot && (prop.Contains("key") || prop.Contains("Color.r") || prop.Contains("color.r"));
    }

    static bool IsGreen(Color c) {
        var max = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
        var min = Mathf.Min(c.r, Mathf.Min(c.g, c.b));
        if (max < 0.05f) return false;
        if ((max - min) / Mathf.Max(max, 0.0001f) < 0.12f) return false;
        Color.RGBToHSV(c, out var h, out _, out _);
        return h >= 55f / 360f && h <= 170f / 360f;
    }

    static Color Shift(Color c) {
        Color.RGBToHSV(c, out _, out var s, out var v);
        var sat = Mathf.Lerp(s, 0.40f, 0.85f);
        var mint = Color.HSVToRGB(TargetHue, sat, v, true);
        mint.a = c.a;
        return mint;
    }

    static void StripHeart(AnimationClip clip) {
        foreach (var b in AnimationUtility.GetCurveBindings(clip)) {
            if (b.path.StartsWith("Heart_Gun_Gimmick", StringComparison.Ordinal))
                AnimationUtility.SetEditorCurve(clip, b, null);
        }
        foreach (var b in AnimationUtility.GetObjectReferenceCurveBindings(clip)) {
            if (b.path.StartsWith("Heart_Gun_Gimmick", StringComparison.Ordinal))
                AnimationUtility.SetObjectReferenceCurve(clip, b, null);
        }
    }

    static void SetFloat(AnimationClip clip, Chan c, float value) {
        AnimationUtility.SetEditorCurve(clip, new EditorCurveBinding {
            path = c.Path,
            type = c.Type,
            propertyName = c.Prop
        }, new AnimationCurve(new Keyframe(0f, value)));
    }

    static void SetMat(AnimationClip clip, string path, int slot, Material mat) {
        AnimationUtility.SetObjectReferenceCurve(
            clip,
            EditorCurveBinding.PPtrCurve(path, typeof(ParticleSystemRenderer), "m_Materials.Array.data[" + slot + "]"),
            new[] { new ObjectReferenceKeyframe { time = 0f, value = mat } });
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
