#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

public static class HairMintFix {
    const string HostName = "Mamehinata_PC_kisekae (Windows)";
    const string CianoName = "Cabelo/Branco/Verde Ciano";
    const string OutFolder = "Assets/AVATAR PRINCIPAL/HairMintSync";
    const string ClipPath = "Assets/AVATAR PRINCIPAL/Animations/HairMint_Clothes.anim";
    const string Color2MintClipPath = "Assets/AVATAR PRINCIPAL/Animations/ShadowLynx_Color2_Mint.anim";
    const string DoneMarker = "Assets/Editor/HairMintFix.done";
    const float TargetHue = 142f;
    static readonly Color MintEmission = new Color(0.32f, 0.92f, 0.62f, 1f);

    static readonly string[] SkipMeshes = {
        "socks_long", "socks_short", "socks_belt", "backpack", "backpack_straps",
        "watch", "wristband", "phone", "band_aid", "headdress", "head_angel"
    };

    [InitializeOnLoadMethod]
    static void AutoRun() {
        EditorApplication.delayCall += () => {
            if (File.Exists(DoneMarker)) return;
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) {
                EditorApplication.delayCall += AutoRun;
                return;
            }
            try {
                Setup();
                File.WriteAllText(DoneMarker, DateTime.Now.ToString("o"));
            } catch (Exception e) {
                Debug.LogError("[HairMint Fix] " + e);
            }
        };
    }

    [MenuItem("Tools/Fix hair mint clothes")]
    public static void Setup() {
        Debug.Log("[HairMint Fix] desativado. Use Tools/Apply hair green tone.");
        return;
        var host = FindNamed(HostName);
        if (host == null) throw new Exception("Nao achei o avatar");
        var animRoot = host.transform;

        EnsureFolder(OutFolder);
        EnsureFolder(OutFolder + "/Tex");
        EnsureFolder(OutFolder + "/Mats");

        var mintGrad = ShiftTextureAsset(
            AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Kawaii Panda Jersey/material/Jersey/tex/gradation_green_vasco.png"),
            "gradation_mint");

        var auroraMint = EmissionOnlyMint(
            "Assets/Kawaii Panda Jersey/material/socks_sneaker/sneaker/black_aurora.mat",
            "black_aurora_mint",
            mintGrad);

        var kuroMint = EmissionOnlyMint(
            "Assets/!★HeHZS/└Kurokuma/Material/customkurokuma.mat",
            "customkurokuma_mint",
            mintGrad);

        var parka1Mint = HueMint(
            "Assets/N/ShadowLynxHoodie/Material/Parka_color1.mat",
            "Parka_color1_mint");
        var shoes1Mint = HueMint(
            "Assets/N/ShadowLynxHoodie/Material/Shoes_color1.mat",
            "Shoes_color1_mint");
        var parka2Mint = HueMint(
            "Assets/N/ShadowLynxHoodie/Material/Parka_color2.mat",
            "Parka_color2_mint");
        var shoes2Mint = HueMint(
            "Assets/N/ShadowLynxHoodie/Material/Shoes_color2.mat",
            "Shoes_color2_mint");

        var vascoMint = AssetDatabase.LoadAssetAtPath<Material>(OutFolder + "/Mats/white_heart_vasco_hairgreen_mint.mat")
                        ?? HueMint("Assets/Kawaii Panda Jersey/material/_hairgreen/white_heart_vasco_hairgreen.mat", "white_heart_vasco_hairgreen_mint");
        var black1Mint = AssetDatabase.LoadAssetAtPath<Material>(OutFolder + "/Mats/black1_hairgreen_mint.mat")
                         ?? HueMint("Assets/Kawaii Panda Jersey/material/_hairgreen/black1_hairgreen.mat", "black1_hairgreen_mint");
        if (mintGrad != null) {
            SetTex(vascoMint, "_EmissionGradTex", mintGrad);
            SetTex(black1Mint, "_EmissionGradTex", mintGrad);
        }

        var clip = GetOrCreateClip(ClipPath, "HairMint_Clothes");
        ClearPPtr(clip);

        foreach (var go in FindAllNamed("black_white")) {
            BindMesh(clip, animRoot, go, "pants", 0, vascoMint);
            BindMesh(clip, animRoot, go, "tops", 0, vascoMint);
            BindMesh(clip, animRoot, go, "zipper", 0, black1Mint);
        }
        foreach (var go in FindAllNamed("aurora_black"))
            BindMesh(clip, animRoot, go, "sneaker", 0, auroraMint);
        foreach (var go in FindAllNamed("ShadowLynxHoodie_mf_color1")) {
            BindMesh(clip, animRoot, go, "Parka", 0, parka1Mint);
            BindMesh(clip, animRoot, go, "Shoes", 0, shoes1Mint);
        }
        foreach (var rootName in new[] { "Kurokuma_final", "Kurokuma_Mamehinata" }) {
            foreach (var go in FindAllNamed(rootName)) {
                foreach (var rend in go.GetComponentsInChildren<Renderer>(true)) {
                    if (SkipMeshes.Any(s => rend.name.IndexOf(s, StringComparison.OrdinalIgnoreCase) >= 0))
                        continue;
                    for (var i = 0; i < rend.sharedMaterials.Length; i++)
                        Bind(clip, animRoot, rend, i, kuroMint);
                }
            }
        }

        EditorUtility.SetDirty(clip);
        AttachClipToNamedToggle(host, CianoName, clip, replaceAnim: true);

        var color2MintClip = GetOrCreateClip(Color2MintClipPath, "ShadowLynx_Color2_Mint");
        ClearPPtr(color2MintClip);
        foreach (var go in FindAllNamed("ShadowLynxHoodie_mf_color1")) {
            BindMesh(color2MintClip, animRoot, go, "Parka", 0, parka2Mint);
            BindMesh(color2MintClip, animRoot, go, "Shoes", 0, shoes2Mint);
        }
        EditorUtility.SetDirty(color2MintClip);
        AttachClipToNamedToggle(host, CianoName, color2MintClip, replaceAnim: false);

        AssetDatabase.SaveAssets();
        EditorUtility.SetDirty(host);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(host.scene);
        Debug.Log("[HairMint Fix] OK — socks/backpack intactos, aurora/kurokuma AL mint, Color2 mint no cabelo ciano");
    }

    static Material EmissionOnlyMint(string srcPath, string name, Texture2D mintGrad) {
        var dst = $"{OutFolder}/Mats/{name}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(dst);
        if (mat == null) {
            if (!AssetDatabase.CopyAsset(srcPath, dst)) throw new Exception("copy " + srcPath);
            mat = AssetDatabase.LoadAssetAtPath<Material>(dst);
        }
        var src = AssetDatabase.LoadAssetAtPath<Material>(srcPath);
        if (src != null && src.HasProperty("_MainTex") && mat.HasProperty("_MainTex"))
            mat.SetTexture("_MainTex", src.GetTexture("_MainTex"));
        if (src != null && src.HasProperty("_BaseColorMap") && mat.HasProperty("_BaseColorMap"))
            mat.SetTexture("_BaseColorMap", src.GetTexture("_BaseColorMap"));
        if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", MintEmission);
        if (mat.HasProperty("_EmissionColor1")) mat.SetColor("_EmissionColor1", MintEmission);
        SetTex(mat, "_EmissionGradTex", mintGrad);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static Material HueMint(string srcPath, string name) {
        var dst = $"{OutFolder}/Mats/{name}.mat";
        if (AssetDatabase.LoadAssetAtPath<Material>(dst) != null)
            AssetDatabase.DeleteAsset(dst);
        if (!AssetDatabase.CopyAsset(srcPath, dst)) throw new Exception("copy " + srcPath);
        var mint = AssetDatabase.LoadAssetAtPath<Material>(dst);
        foreach (var prop in new[] { "_MainTex", "_BaseColorMap", "_1st_ShadeMap" }) {
            if (!mint.HasProperty(prop)) continue;
            var tex = mint.GetTexture(prop) as Texture2D;
            if (tex == null) continue;
            var shifted = ShiftTextureAsset(tex, name + "_" + prop);
            if (shifted != null) mint.SetTexture(prop, shifted);
        }
        if (mint.HasProperty("_EmissionColor")) {
            var c = mint.GetColor("_EmissionColor");
            if (c.g > 0.2f && c.g >= c.r && c.g >= c.b)
                mint.SetColor("_EmissionColor", MintEmission);
        }
        EditorUtility.SetDirty(mint);
        return mint;
    }

    static void SetTex(Material mat, string prop, Texture tex) {
        if (mat != null && tex != null && mat.HasProperty(prop)) mat.SetTexture(prop, tex);
    }

    static Texture2D ShiftTextureAsset(Texture2D src, string label) {
        if (src == null) return null;
        var readable = CopyReadable(src);
        var pixels = readable.GetPixels32();
        var changed = 0;
        for (var i = 0; i < pixels.Length; i++) {
            var p = pixels[i];
            if (p.a < 8) continue;
            float h, s, v;
            Color.RGBToHSV(new Color32(p.r, p.g, p.b, 255), out h, out s, out v);
            var hue = h * 360f;
            if (s < 0.12f || v < 0.08f || hue < 70f || hue > 150f) continue;
            var nh = Mathf.Lerp(hue, TargetHue, 0.9f);
            var rgb = Color.HSVToRGB(nh / 360f, s, v);
            pixels[i] = new Color32(
                (byte)Mathf.RoundToInt(rgb.r * 255f),
                (byte)Mathf.RoundToInt(rgb.g * 255f),
                (byte)Mathf.RoundToInt(rgb.b * 255f),
                p.a);
            changed++;
        }
        UnityEngine.Object.DestroyImmediate(readable);
        if (changed < 8) return src;
        var pngPath = $"{OutFolder}/Tex/{Safe(label)}.png";
        var tex2 = new Texture2D(src.width, src.height, TextureFormat.RGBA32, false);
        tex2.SetPixels32(pixels);
        tex2.Apply();
        File.WriteAllBytes(pngPath, tex2.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex2);
        AssetDatabase.ImportAsset(pngPath, ImportAssetOptions.ForceUpdate);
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

    static AnimationClip GetOrCreateClip(string path, string name) {
        var dir = Path.GetDirectoryName(path);
        if (!AssetDatabase.IsValidFolder(dir))
            Directory.CreateDirectory(dir.Replace('\\', '/'));
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        if (clip == null) {
            clip = new AnimationClip { name = name, frameRate = 60 };
            AssetDatabase.CreateAsset(clip, path);
        }
        return clip;
    }

    static void ClearPPtr(AnimationClip clip) {
        foreach (var b in AnimationUtility.GetObjectReferenceCurveBindings(clip))
            AnimationUtility.SetObjectReferenceCurve(clip, b, null);
        foreach (var b in AnimationUtility.GetCurveBindings(clip))
            AnimationUtility.SetEditorCurve(clip, b, null);
    }

    static void BindMesh(AnimationClip clip, Transform animRoot, GameObject outfit, string meshName, int slot, Material mat) {
        if (outfit == null || mat == null) return;
        var mesh = FindChildRecursive(outfit.transform, meshName);
        if (mesh == null) return;
        var rend = mesh.GetComponent<Renderer>();
        if (rend == null) return;
        Bind(clip, animRoot, rend, slot, mat);
    }

    static void Bind(AnimationClip clip, Transform animRoot, Renderer rend, int slot, Material mat) {
        var path = AnimationUtility.CalculateTransformPath(rend.transform, animRoot);
        AnimationUtility.SetObjectReferenceCurve(clip, new EditorCurveBinding {
            path = path,
            type = rend is SkinnedMeshRenderer ? typeof(SkinnedMeshRenderer) : typeof(MeshRenderer),
            propertyName = $"m_Materials.Array.data[{slot}]"
        }, new[] { new ObjectReferenceKeyframe { time = 0f, value = mat } });
    }

    static object MakeGuidClip(Type animActionType, AnimationClip clip) {
        var clipField = animActionType.GetField("clip");
        var guidClip = Activator.CreateInstance(clipField.FieldType);
        var clipPath = AssetDatabase.GetAssetPath(clip);
        var guid = AssetDatabase.AssetPathToGUID(clipPath);
        SetField(guidClip, "objRef", clip);
        SetField(guidClip, "id", $"{guid}|{clipPath}");
        SetField(guidClip, "guid", guid);
        SetField(guidClip, "fileID", 7400000L);
        SetField(guidClip, "version", 1);
        var animAction = Activator.CreateInstance(animActionType);
        clipField.SetValue(animAction, guidClip);
        return animAction;
    }

    static void AttachClipToNamedToggle(GameObject host, string toggleName, AnimationClip clip, bool replaceAnim) {
        var vrcfuryType = FindType("VF.Model.VRCFury");
        var toggleType = FindType("VF.Model.Feature.Toggle");
        var animActionType = FindType("VF.Model.StateAction.AnimationClipAction");
        var actionType = FindType("VF.Model.StateAction.Action");
        foreach (var comp in host.GetComponents<Component>()) {
            if (comp == null || comp.GetType() != vrcfuryType) continue;
            var content = vrcfuryType.GetField("content")?.GetValue(comp);
            if (content == null || content.GetType() != toggleType) continue;
            var name = toggleType.GetField("name")?.GetValue(content) as string;
            if (name != toggleName) continue;
            var state = toggleType.GetField("state")?.GetValue(content);
            var actionsField = state.GetType().GetField("actions");
            var actions = (IList)actionsField.GetValue(state);
            if (actions == null) {
                actions = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(actionType));
                actionsField.SetValue(state, actions);
            }
            if (replaceAnim) {
                for (var i = actions.Count - 1; i >= 0; i--)
                    if (actions[i] != null && actions[i].GetType() == animActionType)
                        actions.RemoveAt(i);
            }
            actions.Add(MakeGuidClip(animActionType, clip));
            EditorUtility.SetDirty(comp);
            return;
        }
        throw new Exception("Nao achei toggle " + toggleName);
    }

    static void AttachHiddenCianoListener(GameObject host, AnimationClip clip) {
        var vrcfuryType = FindType("VF.Model.VRCFury");
        var toggleType = FindType("VF.Model.Feature.Toggle");
        var stateType = FindType("VF.Model.State");
        var animActionType = FindType("VF.Model.StateAction.AnimationClipAction");
        var actionType = FindType("VF.Model.StateAction.Action");
        const string hidden = "_HairMint/ShadowLynxColor2";

        foreach (var comp in host.GetComponents<Component>().ToArray()) {
            if (comp == null || comp.GetType() != vrcfuryType) continue;
            var content = vrcfuryType.GetField("content")?.GetValue(comp);
            if (content == null || content.GetType() != toggleType) continue;
            var name = toggleType.GetField("name")?.GetValue(content) as string;
            if (name == hidden) Undo.DestroyObjectImmediate(comp);
        }

        var vf = Undo.AddComponent(host, vrcfuryType);
        var toggle = Activator.CreateInstance(toggleType);
        SetField(toggle, "name", hidden);
        SetField(toggle, "saved", false);
        SetField(toggle, "defaultOn", false);
        SetField(toggle, "enableExclusiveTag", false);
        SetField(toggle, "exclusiveOffState", false);
        SetField(toggle, "useGlobalParam", true);
        SetField(toggle, "globalParam", CianoName);
        SetField(toggle, "version", 3);

        var state = Activator.CreateInstance(stateType);
        var actionsField = stateType.GetField("actions");
        var actions = (IList)actionsField.GetValue(state);
        if (actions == null) {
            actions = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(actionType));
            actionsField.SetValue(state, actions);
        }
        actions.Add(MakeGuidClip(animActionType, clip));
        SetField(toggle, "state", state);
        vrcfuryType.GetField("content").SetValue(vf, toggle);
        EditorUtility.SetDirty(vf);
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

    static IEnumerable<GameObject> FindAllNamed(string name) {
        return Resources.FindObjectsOfTypeAll<GameObject>()
            .Where(go => go.name == name && go.scene.IsValid() && go.scene.isLoaded && go.hideFlags == HideFlags.None);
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
