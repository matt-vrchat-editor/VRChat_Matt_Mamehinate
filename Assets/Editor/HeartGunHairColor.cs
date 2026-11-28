#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

public static class HeartGunHairColor {
    const string HostName = "Mamehinata_PC_kisekae (Windows)";
    const string ControllerPath = "Assets/AVATAR PRINCIPAL/Animations/HairGreenTone.controller";
    const string GrassClipPath = "Assets/AVATAR PRINCIPAL/HairGreenTone/Heart_Grama.anim";
    const string CianoClipPath = "Assets/AVATAR PRINCIPAL/HairGreenTone/Heart_Ciano.anim";
    const string Done = "Assets/Editor/HeartGunHairColor.done";
    const string HairParam = "HairCiano";
    const float TargetHue = 141f / 360f;

    struct Chan {
        public string Path;
        public string Prop;
        public float Grass;
        public float Ciano;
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
                Debug.LogError("[HeartGunHair] " + e);
            }
        };
    }

    [MenuItem("Tools/Heart gun follows hair")]
    public static void Setup() {
        var host = FindNamed(HostName);
        if (host == null) throw new Exception("Nao achei o avatar");
        var guns = FindChildren(host.transform, "Heart_Gun_Gimmick").ToList();
        if (guns.Count == 0) guns = FindChildren(host.transform, "Heart Gunn").ToList();
        if (guns.Count == 0) throw new Exception("Nao achei o Heart Gun");

        var chans = new List<Chan>();
        foreach (var gun in guns) {
            foreach (var ps in gun.GetComponentsInChildren<ParticleSystem>(true)) {
                var path = AnimationUtility.CalculateTransformPath(ps.transform, host.transform);
                if (path.IndexOf("Quest", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                if (path.IndexOf("Android", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                Collect(ps, path, chans);
            }
        }
        if (chans.Count == 0) throw new Exception("Nenhuma cor verde nas particulas");

        var grass = GetClip(GrassClipPath, "Heart_Grama");
        var ciano = GetClip(CianoClipPath, "Heart_Ciano");
        Clear(grass);
        Clear(ciano);
        foreach (var c in chans) {
            Set(grass, c.Path, c.Prop, c.Grass);
            Set(ciano, c.Path, c.Prop, c.Ciano);
        }
        EditorUtility.SetDirty(grass);
        EditorUtility.SetDirty(ciano);
        AddLayer();
        AssetDatabase.SaveAssets();
        Debug.Log($"[HeartGunHair] OK — {chans.Count} canais de cor seguem o cabelo");
    }

    static void Collect(ParticleSystem ps, string path, List<Chan> into) {
        var so = new SerializedObject(ps);
        var it = so.GetIterator();
        var seen = new HashSet<string>();
        while (it.Next(true)) {
            if (it.propertyType != SerializedPropertyType.Float) continue;
            var prop = it.propertyPath;
            if (!prop.EndsWith(".r", StringComparison.Ordinal)) continue;
            if (!IsColorProp(prop)) continue;
            if (!seen.Add(prop)) continue;
            var basePath = prop.Substring(0, prop.Length - 1);
            var g = so.FindProperty(basePath + "g");
            var b = so.FindProperty(basePath + "b");
            var a = so.FindProperty(basePath + "a");
            if (g == null || b == null) continue;
            var color = new Color(it.floatValue, g.floatValue, b.floatValue, a != null ? a.floatValue : 1f);
            if (!IsGreen(color)) continue;
            float h, s, v;
            Color.RGBToHSV(color, out h, out s, out v);
            var mint = Color.HSVToRGB(TargetHue, s, v);
            mint.a = color.a;
            into.Add(new Chan { Path = path, Prop = prop, Grass = color.r, Ciano = mint.r });
            into.Add(new Chan { Path = path, Prop = basePath + "g", Grass = color.g, Ciano = mint.g });
            into.Add(new Chan { Path = path, Prop = basePath + "b", Grass = color.b, Ciano = mint.b });
        }
    }

    static bool IsColorProp(string prop) {
        var colorSlot = prop.Contains("startColor") || prop.Contains("ColorModule.gradient")
            || prop.Contains("colorOverLifetime") || prop.Contains("colorOverTrail")
            || prop.Contains("ColorBySpeedModule");
        return colorSlot && (prop.Contains("key") || prop.Contains("Color.r"));
    }

    static bool IsGreen(Color c) {
        var max = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
        var min = Mathf.Min(c.r, Mathf.Min(c.g, c.b));
        if (max < 0.05f) return false;
        if ((max - min) / max < 0.12f) return false;
        float h, s, v;
        Color.RGBToHSV(c, out h, out s, out v);
        return h >= 70f / 360f && h <= 165f / 360f;
    }

    static void AddLayer() {
        var ac = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (ac == null) throw new Exception("Controller do cabelo ausente");
        for (var i = ac.layers.Length - 1; i >= 0; i--) {
            if (ac.layers[i].name == "HeartParticles") ac.RemoveLayer(i);
        }
        ac.AddLayer("HeartParticles");
        var layers = ac.layers;
        var layer = layers[layers.Length - 1];
        layer.defaultWeight = 1f;
        layer.blendingMode = AnimatorLayerBlendingMode.Override;
        var sm = layer.stateMachine;
        var grass = sm.AddState("Grama", new Vector3(0, 0, 0));
        var ciano = sm.AddState("Ciano", new Vector3(250, 0, 0));
        grass.motion = AssetDatabase.LoadAssetAtPath<AnimationClip>(GrassClipPath);
        ciano.motion = AssetDatabase.LoadAssetAtPath<AnimationClip>(CianoClipPath);
        grass.writeDefaultValues = false;
        ciano.writeDefaultValues = false;
        sm.defaultState = grass;
        Any(sm, grass, false);
        Any(sm, ciano, true);
        layers[layers.Length - 1] = layer;
        ac.layers = layers;
        EditorUtility.SetDirty(ac);
    }

    static void Any(AnimatorStateMachine sm, AnimatorState dest, bool hair) {
        var t = sm.AddAnyStateTransition(dest);
        t.hasExitTime = false;
        t.duration = 0f;
        t.canTransitionToSelf = false;
        t.AddCondition(hair ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot, 0f, HairParam);
    }

    static void Set(AnimationClip clip, string path, string prop, float value) {
        var curve = new AnimationCurve(new Keyframe(0f, value));
        AnimationUtility.SetEditorCurve(clip, new EditorCurveBinding {
            path = path,
            type = typeof(ParticleSystem),
            propertyName = prop
        }, curve);
    }

    static AnimationClip GetClip(string path, string name) {
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        if (clip == null) {
            clip = new AnimationClip { name = name, frameRate = 60 };
            AssetDatabase.CreateAsset(clip, path);
        }
        return clip;
    }

    static void Clear(AnimationClip clip) {
        foreach (var b in AnimationUtility.GetCurveBindings(clip))
            AnimationUtility.SetEditorCurve(clip, b, null);
        foreach (var b in AnimationUtility.GetObjectReferenceCurveBindings(clip))
            AnimationUtility.SetObjectReferenceCurve(clip, b, null);
    }

    static GameObject FindNamed(string name) {
        return Resources.FindObjectsOfTypeAll<GameObject>()
            .FirstOrDefault(go => go.name == name && go.scene.IsValid() && go.scene.isLoaded && go.hideFlags == HideFlags.None);
    }

    static IEnumerable<Transform> FindChildren(Transform root, string name) {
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
