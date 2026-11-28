#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

public static class HairGreenToneSetup {
    const string HostName = "Mamehinata_PC_kisekae (Windows)";
    const string CianoToggle = "Cabelo/Branco/Verde Ciano";
    const string Color2Toggle = "Roupas/ShadowLynx/Color2";
    const string HairParam = "HairCiano";
    const string Color2Param = "LynxColor2";
    const string Out = "Assets/AVATAR PRINCIPAL/HairGreenTone";
    const string ClothesClipPath = "Assets/AVATAR PRINCIPAL/Animations/HairGreenTone_Clothes.anim";
    const string ControllerPath = "Assets/AVATAR PRINCIPAL/Animations/HairGreenTone.controller";
    const string Color2ClipPath = "Assets/AVATAR PRINCIPAL/Animations/ShadowLynx_Color2.anim";
    const string DoneMarker = "Assets/Editor/HairGreenToneSetup.done";
    const float TargetHue = 142f;

    static readonly string[] TexProps = {
        "_MainTex", "_BaseMap", "_BaseColorMap", "_1st_ShadeMap", "_2nd_ShadeMap",
        "_EmissionMap", "_Emission2ndMap", "_EmissionGradTex"
    };

    static readonly string[] SkipMeshes = {
        "socks_long", "socks_short", "socks_belt", "backpack", "backpack_straps",
        "phone", "band_aid", "headdress", "head_angel",
        "hat", "wristband"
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
                Debug.LogError("[HairGreenTone] " + e);
            }
        };
    }

    [MenuItem("Tools/Apply hair green tone")]
    public static void Setup() {
        var host = FindNamed(HostName);
        if (host == null) throw new Exception("Nao achei o avatar");

        EnsureFolder(Out + "/Mats");
        EnsureFolder(Out + "/Tex");
        RemoveExtraMenus(host);

        var clones = new Dictionary<Material, Material>();
        Material CianoOf(Material src) {
            if (src == null) return null;
            if (clones.TryGetValue(src, out var got)) return got;
            var made = MakeCianoMaterial(src);
            clones[src] = made;
            return made;
        }

        var clothes = GetOrCreateClip(ClothesClipPath, "HairGreenTone_Clothes");
        ClearClip(clothes);
        var clothesSlots = 0;
        foreach (var outfitName in new[] { "black_white", "aurora_black", "Kurokuma_final", "Dancewear" }) {
            foreach (var outfit in FindChildren(host.transform, outfitName))
                clothesSlots += BindGreenSlots(clothes, host.transform, outfit, CianoOf);
        }

        var lynx = FindChild(host.transform, "ShadowLynxHoodie_mf_color1");
        var parka1 = LoadMat("Assets/N/ShadowLynxHoodie/Material/Parka_color1.mat");
        var shoes1 = LoadMat("Assets/N/ShadowLynxHoodie/Material/Shoes_color1.mat");
        var parka2 = LoadMat("Assets/N/ShadowLynxHoodie/Material/Parka_color2.mat");
        var shoes2 = LoadMat("Assets/N/ShadowLynxHoodie/Material/Shoes_color2.mat");
        if (lynx != null && parka1 != null && shoes1 != null && parka2 != null && shoes2 != null) {
            var c1 = GetOrCreateClip(Out + "/Lynx_Color1.anim", "Lynx_Color1");
            var c1c = GetOrCreateClip(Out + "/Lynx_Color1Ciano.anim", "Lynx_Color1Ciano");
            var c2 = GetOrCreateClip(Out + "/Lynx_Color2.anim", "Lynx_Color2");
            var c2c = GetOrCreateClip(Out + "/Lynx_Color2Ciano.anim", "Lynx_Color2Ciano");
            foreach (var c in new[] { c1, c1c, c2, c2c }) ClearClip(c);
            var parkaSlots = SlotsUsing(lynx, parka1);
            var shoesSlots = SlotsUsing(lynx, shoes1);
            if (parkaSlots.Count == 0) parkaSlots = SlotsNamed(lynx, "Parka");
            if (shoesSlots.Count == 0) shoesSlots = SlotsNamed(lynx, "Shoes");
            if (parkaSlots.Count == 0 || shoesSlots.Count == 0)
                throw new Exception("ShadowLynx sem Parka ou Shoes");
            BindSlots(c1, host.transform, parkaSlots, parka1);
            BindSlots(c1, host.transform, shoesSlots, shoes1);
            BindSlots(c1c, host.transform, parkaSlots, CianoOf(parka1));
            BindSlots(c1c, host.transform, shoesSlots, CianoOf(shoes1));
            BindSlots(c2, host.transform, parkaSlots, parka2);
            BindSlots(c2, host.transform, shoesSlots, shoes2);
            BindSlots(c2c, host.transform, parkaSlots, CianoOf(parka2));
            BindSlots(c2c, host.transform, shoesSlots, CianoOf(shoes2));
            Debug.Log($"[HairGreenTone] ShadowLynx parka={parkaSlots.Count} shoes={shoesSlots.Count}");
            BuildLynxController(c1, c1c, c2, c2c);
            AttachController(host);
            StripColor2ParkaShoes();
            DriveParam(host, CianoToggle, HairParam);
            DriveParam(host, Color2Toggle, Color2Param);
        }

        if (clothesSlots == 0) throw new Exception("Nenhum material verde encontrado");
        EditorUtility.SetDirty(clothes);
        AttachClip(host, CianoToggle, clothes);
        AssetDatabase.SaveAssets();
        EditorUtility.SetDirty(host);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(host.scene);
        UnityEditor.SceneManagement.EditorSceneManager.SaveScene(host.scene);
        Debug.Log($"[HairGreenTone] OK — {clones.Count} materiais, {clothesSlots} slots no cabelo ciano, sem botao extra");
    }

    static int BindGreenSlots(AnimationClip clip, Transform root, Transform outfit, Func<Material, Material> cianoOf) {
        var n = 0;
        foreach (var rend in outfit.GetComponentsInChildren<Renderer>(true)) {
            if (SkipMeshes.Any(s => rend.name.Equals(s, StringComparison.OrdinalIgnoreCase))) continue;
            var path = AnimationUtility.CalculateTransformPath(rend.transform, root);
            if (path.IndexOf("Quest", StringComparison.OrdinalIgnoreCase) >= 0) continue;
            if (path.IndexOf("Android", StringComparison.OrdinalIgnoreCase) >= 0) continue;
            var mats = rend.sharedMaterials;
            for (var i = 0; i < mats.Length; i++) {
                var src = mats[i];
                if (src == null) continue;
                if (AssetDatabase.GetAssetPath(src).IndexOf("/HairGreenTone/", StringComparison.Ordinal) >= 0) continue;
                var ciano = cianoOf(src);
                if (ciano == null) continue;
                Bind(clip, root, rend, i, ciano);
                n++;
            }
        }
        return n;
    }

    static Material MakeCianoMaterial(Material src) {
        var srcPath = AssetDatabase.GetAssetPath(src);
        if (string.IsNullOrEmpty(srcPath)) return null;
        var dst = $"{Out}/Mats/{Safe(src.name)}_ciano.mat";
        var already = AssetDatabase.LoadAssetAtPath<Material>(dst);
        if (already != null) return already;
        var changedTex = false;
        var staged = new List<KeyValuePair<string, Texture2D>>();
        foreach (var prop in TexProps) {
            if (!src.HasProperty(prop)) continue;
            var tex = src.GetTexture(prop) as Texture2D;
            if (tex == null) continue;
            var shifted = ShiftGreen(tex, src.name + "_" + prop);
            if (shifted == null) continue;
            staged.Add(new KeyValuePair<string, Texture2D>(prop, shifted));
            changedTex = true;
        }
        if (!changedTex) return null;

        if (!AssetDatabase.CopyAsset(srcPath, dst))
            throw new Exception("Falha ao copiar " + srcPath);
        var mat = AssetDatabase.LoadAssetAtPath<Material>(dst);
        mat.name = Safe(src.name) + "_ciano";
        foreach (var pair in staged) mat.SetTexture(pair.Key, pair.Value);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static readonly Dictionary<string, Texture2D> ShiftedTex = new Dictionary<string, Texture2D>();

    static Texture2D ShiftGreen(Texture2D src, string label) {
        var srcPath = AssetDatabase.GetAssetPath(src);
        var key = string.IsNullOrEmpty(srcPath) ? label : srcPath;
        if (ShiftedTex.TryGetValue(key, out var cached)) return cached;

        var readable = LoadPixels(src, srcPath);
        if (readable == null) {
            ShiftedTex[key] = null;
            return null;
        }
        var pixels = readable.GetPixels32();
        var changed = 0;
        for (var i = 0; i < pixels.Length; i++) {
            var p = pixels[i];
            if (p.a < 8) continue;
            float h, s, v;
            Color.RGBToHSV(new Color32(p.r, p.g, p.b, 255), out h, out s, out v);
            var hue = h * 360f;
            if (s < 0.14f || v < 0.1f || hue < 70f || hue > 150f) continue;
            var nh = Mathf.Lerp(hue, TargetHue, 0.92f);
            var rgb = Color.HSVToRGB(nh / 360f, s, v);
            pixels[i] = new Color32(
                (byte)Mathf.RoundToInt(rgb.r * 255f),
                (byte)Mathf.RoundToInt(rgb.g * 255f),
                (byte)Mathf.RoundToInt(rgb.b * 255f),
                p.a);
            changed++;
        }
        if (changed < 48) {
            UnityEngine.Object.DestroyImmediate(readable);
            ShiftedTex[key] = null;
            return null;
        }

        readable.SetPixels32(pixels);
        readable.Apply();
        var png = $"{Out}/Tex/{Safe(Path.GetFileNameWithoutExtension(string.IsNullOrEmpty(srcPath) ? label : srcPath))}_ciano.png";
        File.WriteAllBytes(png, readable.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(readable);
        AssetDatabase.ImportAsset(png, ImportAssetOptions.ForceUpdate);
        CopyImporter(srcPath, png);
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(png);
        ShiftedTex[key] = tex;
        return tex;
    }

    static Texture2D LoadPixels(Texture2D src, string srcPath) {
        var ext = string.IsNullOrEmpty(srcPath) ? "" : Path.GetExtension(srcPath).ToLowerInvariant();
        if (ext == ".png" || ext == ".jpg" || ext == ".jpeg") {
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (tex.LoadImage(File.ReadAllBytes(srcPath))) return tex;
            UnityEngine.Object.DestroyImmediate(tex);
        }
        return CopyReadable(src);
    }

    static void CopyImporter(string srcPath, string dstPath) {
        var srcImp = AssetImporter.GetAtPath(srcPath) as TextureImporter;
        var dstImp = AssetImporter.GetAtPath(dstPath) as TextureImporter;
        if (srcImp == null || dstImp == null) return;
        var settings = new TextureImporterSettings();
        srcImp.ReadTextureSettings(settings);
        dstImp.SetTextureSettings(settings);
        dstImp.maxTextureSize = srcImp.maxTextureSize;
        dstImp.textureCompression = srcImp.textureCompression;
        dstImp.crunchedCompression = srcImp.crunchedCompression;
        dstImp.compressionQuality = srcImp.compressionQuality;
        dstImp.sRGBTexture = srcImp.sRGBTexture;
        dstImp.alphaIsTransparency = srcImp.alphaIsTransparency;
        dstImp.mipmapEnabled = srcImp.mipmapEnabled;
        dstImp.SaveAndReimport();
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

    static void BuildLynxController(AnimationClip c1, AnimationClip c1c, AnimationClip c2, AnimationClip c2c) {
        if (AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath) != null)
            AssetDatabase.DeleteAsset(ControllerPath);
        var ac = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        ac.AddParameter(HairParam, AnimatorControllerParameterType.Bool);
        ac.AddParameter(Color2Param, AnimatorControllerParameterType.Bool);
        var sm = ac.layers[0].stateMachine;
        var s00 = sm.AddState("Grama_Color1", new Vector3(0, 0, 0));
        var s10 = sm.AddState("Ciano_Color1", new Vector3(250, 0, 0));
        var s01 = sm.AddState("Grama_Color2", new Vector3(0, 80, 0));
        var s11 = sm.AddState("Ciano_Color2", new Vector3(250, 80, 0));
        s00.motion = c1;
        s10.motion = c1c;
        s01.motion = c2;
        s11.motion = c2c;
        s00.writeDefaultValues = false;
        s10.writeDefaultValues = false;
        s01.writeDefaultValues = false;
        s11.writeDefaultValues = false;
        sm.defaultState = s00;
        Any(sm, s00, false, false);
        Any(sm, s10, true, false);
        Any(sm, s01, false, true);
        Any(sm, s11, true, true);
        EditorUtility.SetDirty(ac);
    }

    static void Any(AnimatorStateMachine sm, AnimatorState dest, bool hair, bool color2) {
        var t = sm.AddAnyStateTransition(dest);
        t.hasExitTime = false;
        t.duration = 0f;
        t.canTransitionToSelf = false;
        t.AddCondition(hair ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot, 0f, HairParam);
        t.AddCondition(color2 ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot, 0f, Color2Param);
    }

    static void AttachController(GameObject host) {
        var vrcfuryType = FindType("VF.Model.VRCFury");
        var fcType = FindType("VF.Model.Feature.FullController");
        var entryType = FindType("VF.Model.Feature.FullController+ControllerEntry");
        var guidType = FindType("VF.Model.GuidController");
        if (vrcfuryType == null || fcType == null || entryType == null || guidType == null)
            throw new Exception("VRCFury FullController ausente");

        foreach (var comp in host.GetComponents<Component>().ToArray()) {
            if (comp == null || comp.GetType() != vrcfuryType) continue;
            var content = vrcfuryType.GetField("content")?.GetValue(comp);
            if (content != null && content.GetType() == fcType)
                Undo.DestroyObjectImmediate(comp);
        }

        var ac = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ControllerPath);
        var guid = Activator.CreateInstance(guidType);
        var path = AssetDatabase.GetAssetPath(ac);
        var g = AssetDatabase.AssetPathToGUID(path);
        SetField(guid, "objRef", ac);
        SetField(guid, "id", g + "|" + path);
        SetField(guid, "guid", g);
        SetField(guid, "fileID", 9100000L);
        SetProp(guid, "Version", 1);

        var entry = Activator.CreateInstance(entryType);
        var typeField = entryType.GetField("type");
        typeField.SetValue(entry, Enum.Parse(typeField.FieldType, "FX"));
        entryType.GetField("controller").SetValue(entry, guid);

        var fc = Activator.CreateInstance(fcType);
        SetProp(fc, "Version", 4);
        var controllers = (IList)fcType.GetField("controllers").GetValue(fc);
        controllers.Add(entry);
        var globals = (IList)fcType.GetField("globalParams").GetValue(fc);
        globals.Add(HairParam);
        globals.Add(Color2Param);

        var vf = Undo.AddComponent(host, vrcfuryType);
        vrcfuryType.GetField("content").SetValue(vf, fc);
        EditorUtility.SetDirty(vf);
    }

    static void StripColor2ParkaShoes() {
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(Color2ClipPath);
        if (clip == null) return;
        foreach (var b in AnimationUtility.GetObjectReferenceCurveBindings(clip)) {
            if (b.path.EndsWith("/Parka") || b.path.EndsWith("/Shoes"))
                AnimationUtility.SetObjectReferenceCurve(clip, b, null);
        }
        EditorUtility.SetDirty(clip);
    }

    static void DriveParam(GameObject host, string toggleName, string param) {
        var content = FindToggle(host, toggleName);
        if (content == null) throw new Exception("Nao achei toggle " + toggleName);
        SetField(content, "enableDriveGlobalParam", true);
        SetField(content, "driveGlobalParam", param);
    }

    static void AttachClip(GameObject host, string toggleName, AnimationClip clip) {
        var content = FindToggle(host, toggleName);
        if (content == null) throw new Exception("Nao achei toggle " + toggleName);
        var state = content.GetType().GetField("state").GetValue(content);
        var actionsField = state.GetType().GetField("actions");
        var actions = (IList)actionsField.GetValue(state);
        var animType = FindType("VF.Model.StateAction.AnimationClipAction");
        for (var i = actions.Count - 1; i >= 0; i--) {
            if (actions[i] != null && actions[i].GetType() == animType)
                actions.RemoveAt(i);
        }
        actions.Add(MakeClipAction(animType, clip));
        EditorUtility.SetDirty(host);
    }

    static object MakeClipAction(Type animType, AnimationClip clip) {
        var action = Activator.CreateInstance(animType);
        var clipField = animType.GetField("clip");
        var guid = Activator.CreateInstance(clipField.FieldType);
        var path = AssetDatabase.GetAssetPath(clip);
        var g = AssetDatabase.AssetPathToGUID(path);
        SetField(guid, "objRef", clip);
        SetField(guid, "id", g + "|" + path);
        SetField(guid, "guid", g);
        SetField(guid, "fileID", 7400000L);
        SetProp(guid, "Version", 1);
        clipField.SetValue(action, guid);
        return action;
    }

    static object FindToggle(GameObject host, string toggleName) {
        var vrcfuryType = FindType("VF.Model.VRCFury");
        var toggleType = FindType("VF.Model.Feature.Toggle");
        foreach (var comp in host.GetComponents<Component>()) {
            if (comp == null || comp.GetType() != vrcfuryType) continue;
            var content = vrcfuryType.GetField("content")?.GetValue(comp);
            if (content == null || content.GetType() != toggleType) continue;
            var name = toggleType.GetField("name")?.GetValue(content) as string;
            if (name == toggleName) {
                EditorUtility.SetDirty(comp);
                return content;
            }
        }
        return null;
    }

    static void RemoveExtraMenus(GameObject host) {
        var vrcfuryType = FindType("VF.Model.VRCFury");
        var toggleType = FindType("VF.Model.Feature.Toggle");
        foreach (var comp in host.GetComponents<Component>().ToArray()) {
            if (comp == null || comp.GetType() != vrcfuryType) continue;
            var content = vrcfuryType.GetField("content")?.GetValue(comp);
            if (content == null || content.GetType() != toggleType) continue;
            var name = toggleType.GetField("name")?.GetValue(content) as string ?? "";
            if (name.IndexOf("HairMint", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("HairGreen", StringComparison.OrdinalIgnoreCase) >= 0)
                Undo.DestroyObjectImmediate(comp);
        }
    }

    struct Slot {
        public Renderer Renderer;
        public int Index;
    }

    static List<Slot> SlotsUsing(Transform outfit, Material mat) {
        var list = new List<Slot>();
        foreach (var rend in outfit.GetComponentsInChildren<Renderer>(true)) {
            var mats = rend.sharedMaterials;
            for (var i = 0; i < mats.Length; i++) {
                if (mats[i] == mat) list.Add(new Slot { Renderer = rend, Index = i });
            }
        }
        return list;
    }

    static List<Slot> SlotsNamed(Transform outfit, string name) {
        var list = new List<Slot>();
        foreach (var rend in outfit.GetComponentsInChildren<Renderer>(true)) {
            if (rend.name == name) list.Add(new Slot { Renderer = rend, Index = 0 });
        }
        return list;
    }

    static void BindSlots(AnimationClip clip, Transform root, List<Slot> slots, Material mat) {
        if (mat == null) throw new Exception("Material ciano vazio");
        foreach (var slot in slots) Bind(clip, root, slot.Renderer, slot.Index, mat);
        EditorUtility.SetDirty(clip);
    }

    static void Bind(AnimationClip clip, Transform root, Renderer rend, int slot, Material mat) {
        AnimationUtility.SetObjectReferenceCurve(clip, new EditorCurveBinding {
            path = AnimationUtility.CalculateTransformPath(rend.transform, root),
            type = rend is SkinnedMeshRenderer ? typeof(SkinnedMeshRenderer) : typeof(MeshRenderer),
            propertyName = "m_Materials.Array.data[" + slot + "]"
        }, new[] { new ObjectReferenceKeyframe { time = 0f, value = mat } });
    }

    static AnimationClip GetOrCreateClip(string path, string name) {
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        if (clip == null) {
            clip = new AnimationClip { name = name, frameRate = 60 };
            AssetDatabase.CreateAsset(clip, path);
        }
        return clip;
    }

    static void ClearClip(AnimationClip clip) {
        foreach (var b in AnimationUtility.GetObjectReferenceCurveBindings(clip))
            AnimationUtility.SetObjectReferenceCurve(clip, b, null);
        foreach (var b in AnimationUtility.GetCurveBindings(clip))
            AnimationUtility.SetEditorCurve(clip, b, null);
    }

    static Material LoadMat(string path) => AssetDatabase.LoadAssetAtPath<Material>(path);

    static string Safe(string s) {
        foreach (var c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '_');
        return s.Replace(' ', '_');
    }

    static void EnsureFolder(string path) {
        if (AssetDatabase.IsValidFolder(path)) return;
        var parent = Path.GetDirectoryName(path).Replace('\\', '/');
        if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }

    static GameObject FindNamed(string name) {
        return Resources.FindObjectsOfTypeAll<GameObject>()
            .FirstOrDefault(go => go.name == name && go.scene.IsValid() && go.scene.isLoaded && go.hideFlags == HideFlags.None);
    }

    static Transform FindChild(Transform root, string name) {
        if (root == null) return null;
        if (root.name == name) return root;
        foreach (Transform c in root) {
            var f = FindChild(c, name);
            if (f != null) return f;
        }
        return null;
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

    static void SetField(object target, string name, object value) {
        var type = target.GetType();
        while (type != null) {
            var field = type.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (field != null) { field.SetValue(target, value); return; }
            type = type.BaseType;
        }
    }

    static void SetProp(object target, string name, object value) {
        var type = target.GetType();
        while (type != null) {
            var prop = type.GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (prop != null && prop.CanWrite) { prop.SetValue(target, value); return; }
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
