#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

public static class HairMintClothesSync {
    const string HostName = "Mamehinata_PC_kisekae (Windows)";
    const string ToggleName = "Cabelo/Branco/Verde Ciano";
    const string ClipPath = "Assets/AVATAR PRINCIPAL/Animations/HairMint_Clothes.anim";
    const string OutFolder = "Assets/AVATAR PRINCIPAL/HairMintSync";
    const string DoneMarker = "Assets/Editor/HairMintClothesSync.done";
    const float TargetHue = 142f;

    static readonly string[] OutfitNames = {
        "black_white",
        "aurora_black",
        "ShadowLynxHoodie_mf_color1",
        "Kurokuma_final",
        "Kurokuma_Mamehinata",
        "Dancewear"
    };

    static readonly string[] SkipNameBits = {
        "Hair_", "whiteGreen", "kusyu", "Noraneko", "HairMint"
    };

    static readonly string[] TexProps = {
        "_MainTex", "_EmissionMap", "_EmissionMap1", "_BaseColorMap", "_1st_ShadeMap"
    };

    [InitializeOnLoadMethod]
    static void AutoRun() {
        EditorApplication.delayCall += () => {
            return; // already applied; use menu to rebuild
            if (File.Exists(DoneMarker)) return;
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) {
                EditorApplication.delayCall += AutoRun;
                return;
            }
            try {
                Setup();
                File.WriteAllText(DoneMarker, DateTime.Now.ToString("o"));
            } catch (Exception e) {
                Debug.LogError("[HairMint Clothes] " + e);
            }
        };
    }

    [MenuItem("Tools/Sync clothes green to mint hair")]
    public static void Setup() {
        Debug.Log("[HairMint Clothes] desativado. Use Tools/Apply hair green tone.");
        return;
        var host = FindNamed(HostName) ?? FindNamed("a");
        if (host == null) throw new Exception("Nao achei o avatar host");
        var animRoot = host.transform.root;

        EnsureFolder(OutFolder);
        EnsureFolder(OutFolder + "/Tex");
        EnsureFolder(OutFolder + "/Mats");

        var mintBySrc = new Dictionary<Material, Material>();
        var clip = GetOrCreateClip();
        foreach (var b in AnimationUtility.GetObjectReferenceCurveBindings(clip))
            AnimationUtility.SetObjectReferenceCurve(clip, b, null);

        var bound = 0;
        foreach (var outfitName in OutfitNames) {
            var outfit = FindChildRecursive(animRoot, outfitName);
            if (outfit == null) {
                Debug.LogWarning("[HairMint Clothes] pulou " + outfitName + " (nao achei na cena)");
                continue;
            }
            foreach (var rend in outfit.GetComponentsInChildren<Renderer>(true)) {
                var mats = rend.sharedMaterials;
                if (mats == null) continue;
                for (var slot = 0; slot < mats.Length; slot++) {
                    var src = mats[slot];
                    if (src == null || ShouldSkip(src)) continue;
                    if (!mintBySrc.TryGetValue(src, out var mint)) {
                        mint = MakeMintMaterial(src);
                        mintBySrc[src] = mint;
                    }
                    if (mint == null) continue;
                    Bind(clip, animRoot, rend, slot, mint);
                    bound++;
                }
            }
        }

        if (bound == 0) throw new Exception("Nenhum material verde encontrado nas roupas");
        EditorUtility.SetDirty(clip);
        AssetDatabase.SaveAssets();
        AttachClipToHairToggle(host, clip);
        EditorUtility.SetDirty(host);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(host.scene);
        Debug.Log($"[HairMint Clothes] OK — {mintBySrc.Count} materiais, {bound} slots no toggle {ToggleName}");
    }

    static bool ShouldSkip(Material mat) {
        var path = AssetDatabase.GetAssetPath(mat) ?? "";
        var n = mat.name ?? "";
        if (path.Contains("/HairMintSync/")) return true;
        foreach (var bit in SkipNameBits)
            if (n.IndexOf(bit, StringComparison.OrdinalIgnoreCase) >= 0 ||
                path.IndexOf(bit, StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
        return false;
    }

    static Material MakeMintMaterial(Material src) {
        var srcPath = AssetDatabase.GetAssetPath(src);
        if (string.IsNullOrEmpty(srcPath) || !srcPath.StartsWith("Assets/")) return null;

        var dstMatPath = $"{OutFolder}/Mats/{Safe(src.name)}_mint.mat";
        if (AssetDatabase.LoadAssetAtPath<Material>(dstMatPath) != null)
            AssetDatabase.DeleteAsset(dstMatPath);
        if (!AssetDatabase.CopyAsset(srcPath, dstMatPath))
            throw new Exception("Falha ao copiar " + srcPath);
        var mint = AssetDatabase.LoadAssetAtPath<Material>(dstMatPath);
        if (mint == null) throw new Exception("Nao carregou " + dstMatPath);

        foreach (var prop in TexProps) {
            if (!mint.HasProperty(prop)) continue;
            var tex = mint.GetTexture(prop) as Texture2D;
            if (tex == null) continue;
            var shifted = ShiftTextureAsset(tex, src.name + "_" + prop);
            if (shifted != null) mint.SetTexture(prop, shifted);
        }

        ShiftColorProp(mint, "_EmissionColor");
        ShiftColorProp(mint, "_EmissionColor1");
        EditorUtility.SetDirty(mint);
        return mint;
    }

    static void ShiftColorProp(Material mat, string prop) {
        if (!mat.HasProperty(prop)) return;
        var c = mat.GetColor(prop);
        float h, s, v;
        Color.RGBToHSV(new Color(c.r, c.g, c.b, 1f), out h, out s, out v);
        var hue = h * 360f;
        if (s < 0.12f || hue < 70f || hue > 160f) return;
        var nh = Mathf.Lerp(hue, TargetHue, 0.85f) / 360f;
        var rgb = Color.HSVToRGB(nh, s, v);
        mat.SetColor(prop, new Color(rgb.r, rgb.g, rgb.b, c.a));
    }

    static Texture2D ShiftTextureAsset(Texture2D src, string label) {
        var readable = CopyReadable(src);
        if (readable == null) return null;
        var pixels = readable.GetPixels32();
        var changed = 0;
        for (var i = 0; i < pixels.Length; i++) {
            var p = pixels[i];
            if (p.a < 8) continue;
            float h, s, v;
            Color.RGBToHSV(new Color32(p.r, p.g, p.b, 255), out h, out s, out v);
            var hue = h * 360f;
            if (s < 0.14f || v < 0.12f || hue < 72f || hue > 138f) continue;
            var amt = Mathf.InverseLerp(72f, 100f, hue);
            amt = Mathf.Clamp01(Mathf.Max(amt, Mathf.InverseLerp(138f, 110f, hue)));
            var nh = Mathf.Lerp(hue, TargetHue, Mathf.Lerp(0.55f, 1f, amt));
            var rgb = Color.HSVToRGB(nh / 360f, s, v);
            pixels[i] = new Color32(
                (byte)Mathf.RoundToInt(rgb.r * 255f),
                (byte)Mathf.RoundToInt(rgb.g * 255f),
                (byte)Mathf.RoundToInt(rgb.b * 255f),
                p.a);
            changed++;
        }
        UnityEngine.Object.DestroyImmediate(readable);
        if (changed < 64) return src;

        var pngPath = $"{OutFolder}/Tex/{Safe(label)}.png";
        var tex2 = new Texture2D(src.width, src.height, TextureFormat.RGBA32, false);
        tex2.SetPixels32(pixels);
        tex2.Apply();
        File.WriteAllBytes(pngPath, tex2.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex2);
        AssetDatabase.ImportAsset(pngPath, ImportAssetOptions.ForceUpdate);
        var importer = AssetImporter.GetAtPath(pngPath) as TextureImporter;
        if (importer != null) {
            importer.sRGBTexture = true;
            importer.mipmapEnabled = true;
            importer.maxTextureSize = 2048;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(pngPath);
    }

    static Texture2D CopyReadable(Texture2D src) {
        var rt = RenderTexture.GetTemporary(src.width, src.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        var prev = RenderTexture.active;
        Graphics.Blit(src, rt);
        RenderTexture.active = rt;
        var tmp = new Texture2D(src.width, src.height, TextureFormat.RGBA32, false);
        tmp.ReadPixels(new Rect(0, 0, src.width, src.height), 0, 0);
        tmp.Apply();
        RenderTexture.active = prev;
        RenderTexture.ReleaseTemporary(rt);
        return tmp;
    }

    static AnimationClip GetOrCreateClip() {
        var dir = Path.GetDirectoryName(ClipPath);
        if (!AssetDatabase.IsValidFolder(dir))
            Directory.CreateDirectory(dir.Replace('\\', '/'));
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(ClipPath);
        if (clip == null) {
            clip = new AnimationClip { name = "HairMint_Clothes", frameRate = 60 };
            AssetDatabase.CreateAsset(clip, ClipPath);
        }
        return clip;
    }

    static void Bind(AnimationClip clip, Transform animRoot, Renderer rend, int slot, Material mat) {
        var path = AnimationUtility.CalculateTransformPath(rend.transform, animRoot);
        AnimationUtility.SetObjectReferenceCurve(clip, new EditorCurveBinding {
            path = path,
            type = rend is SkinnedMeshRenderer ? typeof(SkinnedMeshRenderer) : typeof(MeshRenderer),
            propertyName = $"m_Materials.Array.data[{slot}]"
        }, new[] {
            new ObjectReferenceKeyframe { time = 0f, value = mat }
        });
    }

    static void AttachClipToHairToggle(GameObject host, AnimationClip clip) {
        var vrcfuryType = FindType("VF.Model.VRCFury");
        var toggleType = FindType("VF.Model.Feature.Toggle");
        var animActionType = FindType("VF.Model.StateAction.AnimationClipAction");
        var actionType = FindType("VF.Model.StateAction.Action");
        if (vrcfuryType == null || toggleType == null || animActionType == null)
            throw new Exception("VRCFury types missing");

        foreach (var comp in host.GetComponents<Component>()) {
            if (comp == null || comp.GetType() != vrcfuryType) continue;
            var content = vrcfuryType.GetField("content")?.GetValue(comp);
            if (content == null || content.GetType() != toggleType) continue;
            var name = toggleType.GetField("name")?.GetValue(content) as string;
            if (name != ToggleName) continue;

            var state = toggleType.GetField("state")?.GetValue(content);
            var actionsField = state.GetType().GetField("actions");
            var actions = (IList)actionsField.GetValue(state);
            if (actions == null) {
                actions = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(actionType));
                actionsField.SetValue(state, actions);
            }

            for (var i = actions.Count - 1; i >= 0; i--) {
                if (actions[i] != null && actions[i].GetType() == animActionType)
                    actions.RemoveAt(i);
            }

            var animAction = Activator.CreateInstance(animActionType);
            var clipField = animActionType.GetField("clip");
            var guidClip = Activator.CreateInstance(clipField.FieldType);
            var clipPath = AssetDatabase.GetAssetPath(clip);
            var guid = AssetDatabase.AssetPathToGUID(clipPath);
            SetField(guidClip, "objRef", clip);
            SetField(guidClip, "id", $"{guid}|{clipPath}");
            SetField(guidClip, "guid", guid);
            SetField(guidClip, "fileID", 7400000L);
            SetField(guidClip, "version", 1);
            clipField.SetValue(animAction, guidClip);
            actions.Add(animAction);
            EditorUtility.SetDirty(comp);
            return;
        }
        throw new Exception("Nao achei o toggle " + ToggleName);
    }

    static string Safe(string s) {
        foreach (var c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '_');
        return s.Replace(' ', '_');
    }

    static void EnsureFolder(string path) {
        if (AssetDatabase.IsValidFolder(path)) return;
        var parent = Path.GetDirectoryName(path).Replace('\\', '/');
        var name = Path.GetFileName(path);
        if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, name);
    }

    static GameObject FindNamed(string name) {
        return Resources.FindObjectsOfTypeAll<GameObject>()
            .FirstOrDefault(go => go.name == name && go.scene.IsValid() && go.scene.isLoaded && go.hideFlags == HideFlags.None);
    }

    static Transform FindChildRecursive(Transform root, string name) {
        if (root == null) return null;
        if (root.name == name) return root;
        foreach (Transform c in root) {
            var f = FindChildRecursive(c, name);
            if (f != null) return f;
        }
        return null;
    }

    static void SetField(object target, string name, object value) {
        var type = target.GetType();
        while (type != null) {
            var field = type.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (field != null) { field.SetValue(target, value); return; }
            type = type.BaseType;
        }
    }

    static Type FindType(string fullName) {
        foreach (var asm in AppDomain.CurrentDomain.GetAssemblies()) {
            var t = asm.GetType(fullName);
            if (t != null) return t;
        }
        return null;
    }
}
#endif
