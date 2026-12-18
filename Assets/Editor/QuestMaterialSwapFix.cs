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

/// <summary>
/// Remaps VRCFury / FX material-swap animations on the Quest avatar to VRCQuestTools-converted materials.
/// </summary>
public static class QuestMaterialSwapFix {
    const string QuestAvatarName = "Mamehinata_kisekae (Quest)";
    const string QuestOutDir = "Assets/VRCQuestToolsOutput/Mamehinata_PC_kisekae_Quest";
    const string LegacyOutDir = "Assets/VRCQuestToolsOutput/Mamehinata_PC_kisekae";
    const string QuestAnimDir = "Assets/AVATAR PRINCIPAL/Animations/Quest";
    const string HairControllerPath = "Assets/AVATAR PRINCIPAL/Animations/HairGreenTone.controller";
    const string QuestHairControllerPath = QuestAnimDir + "/HairGreenTone_Quest.controller";

    static readonly string[] SourceClips = {
        "Assets/AVATAR PRINCIPAL/Animations/Shelter_Color2.anim",
        "Assets/AVATAR PRINCIPAL/Animations/Shelter_Color3.anim",
        "Assets/AVATAR PRINCIPAL/Animations/Shelter_Color4.anim",
        "Assets/AVATAR PRINCIPAL/Animations/Shelter_Color5.anim",
        "Assets/AVATAR PRINCIPAL/Animations/ShadowLynx_Color2.anim",
        "Assets/AVATAR PRINCIPAL/Animations/ShadowLynx_Color2_Mint.anim",
        "Assets/AVATAR PRINCIPAL/Animations/HairGreenTone_Clothes.anim",
        "Assets/AVATAR PRINCIPAL/Animations/HairMint_Clothes.anim",
        "Assets/AVATAR PRINCIPAL/HairGreenTone/Lynx_Color1.anim",
        "Assets/AVATAR PRINCIPAL/HairGreenTone/Lynx_Color2.anim",
        "Assets/AVATAR PRINCIPAL/HairGreenTone/Lynx_Color1Ciano.anim",
        "Assets/AVATAR PRINCIPAL/HairGreenTone/Lynx_Color2Ciano.anim",
        "Assets/AVATAR PRINCIPAL/HairGreenTone/Heart_Ciano.anim",
        "Assets/AVATAR PRINCIPAL/HairGreenTone/Heart_Grama.anim",
    };

    /// <summary>PC material GUID → Quest material asset (hair toggles / beach shorts).</summary>
    static readonly (string pcGuid, string questMatAssetPath)[] ForcedQuestByPcGuid = {
        ("537129bc17f041008e78d4d1cfebdde3", QuestOutDir + "/Materials/whiteGreenHairVersion2_from_537129bc17f041008e78d4d1cfebdde3.mat"),
        ("9ee558e997afe2f468f229449f30827c", LegacyOutDir + "/Materials/Hair_HalfUp_White01_from_9ee558e997afe2f468f229449f30827c.mat"),
        ("0d33884eb7fac864a8f89bb74c1e8f40", QuestOutDir + "/Materials/white_heart_vasco_hairgreen_from_3ee71cbf30b44d78a59f390e9acf64a2.mat"),
        ("3ee71cbf30b44d78a59f390e9acf64a2", QuestOutDir + "/Materials/white_heart_vasco_hairgreen_from_3ee71cbf30b44d78a59f390e9acf64a2.mat"),
    };

    static readonly string[] ExtraConvertMaterialPaths = {
        "Assets/AVATAR PRINCIPAL/HairGreenTone/Mats/white_heart_vasco_hairgreen_ciano.mat",
        "Assets/MOCHIYAMA_Clothes/NoranekoHalfUp/Material/whiteGreenHairVersion2.mat",
        "Assets/MOCHIYAMA_Clothes/NoranekoHalfUp/Material/Hair_HalfUp_White01.mat",
        "Assets/N/ShadowLynxHoodie/Material/Inner_color2.mat",
        "Assets/N/ShadowLynxHoodie/Material/Parka_color2.mat",
        "Assets/N/ShadowLynxHoodie/Material/Rucksack_color2.mat",
        "Assets/N/ShadowLynxHoodie/Material/Shoes_color2.mat",
        "Assets/SHELTER X BECKENZI/Layered Tee/Materials/TeeMat.mat",
        "Assets/SHELTER X BECKENZI/Stompers/Materials/BottsBlack.mat",
        "Assets/SHELTER X BECKENZI/Layered Tee/Materials/BlusaDoFlopy.mat",
        "Assets/SHELTER X BECKENZI/Layered Tee/Materials/vasco black.mat",
        "Assets/SHELTER X BECKENZI/Layered Tee/Materials/TeeBatman.mat",
        "Assets/SHELTER X BECKENZI/Layered Tee/Materials/whiteVascoShelter.mat",
        "Assets/Shirafuk/Mendacasual/material/color2.mat",
        "Assets/AVATAR PRINCIPAL/HairGreenTone/Mats/Parka_color1_ciano.mat",
        "Assets/AVATAR PRINCIPAL/HairGreenTone/Mats/Parka_color2_ciano.mat",
        "Assets/AVATAR PRINCIPAL/HairGreenTone/Mats/Shoes_color1_ciano.mat",
        "Assets/AVATAR PRINCIPAL/HairGreenTone/Mats/Shoes_color2_ciano.mat",
        "Assets/AVATAR PRINCIPAL/HairMintSync/Mats/Parka_color1_mint.mat",
        "Assets/AVATAR PRINCIPAL/HairMintSync/Mats/Parka_color2_mint.mat",
        "Assets/AVATAR PRINCIPAL/HairMintSync/Mats/Shoes_color1_mint.mat",
        "Assets/AVATAR PRINCIPAL/HairMintSync/Mats/Shoes_color2_mint.mat",
    };

    [MenuItem("Tools/Quest/Fix Pink Material Swaps (Color1-2 + Shelter)")]
    public static void FixFromMenu() {
        try {
            Fix();
            EditorUtility.DisplayDialog("Quest material swaps",
                "Clips Quest atualizados e VRCFury do avatar Quest apontando para materiais Android.\n" +
                "Confira o Console se algum material nao converteu.",
                "OK");
        } catch (Exception e) {
            Debug.LogException(e);
            EditorUtility.DisplayDialog("Quest material swaps", "Erro: " + e.Message, "OK");
        }
    }

    public static void Fix() {
        var questHost = FindNamed(QuestAvatarName);
        if (questHost == null)
            throw new Exception("Nao achei '" + QuestAvatarName + "' na cena carregada.");

        EnsureFolder(QuestOutDir + "/Materials");
        EnsureFolder(QuestOutDir + "/Textures");
        EnsureFolder(QuestAnimDir);

        var pcToQuest = BuildPcGuidToQuestMaterialMap();
        ApplyForcedQuestMaterialPaths(pcToQuest);
        var converted = ConvertMissingPcMaterials(questHost, pcToQuest);
        foreach (var pair in converted)
            RegisterInGuidMap(pair.Key, pair.Value, pcToQuest);

        var clipMap = new Dictionary<AnimationClip, AnimationClip>();
        foreach (var srcPath in SourceClips) {
            var src = AssetDatabase.LoadAssetAtPath<AnimationClip>(srcPath);
            if (src == null) {
                Debug.LogWarning("[QuestMaterialSwapFix] clip ausente: " + srcPath);
                continue;
            }
            var dstPath = QuestAnimDir + "/" + Path.GetFileNameWithoutExtension(srcPath) + "_Quest.anim";
            var dst = GetOrCreateQuestClip(dstPath, src);
            RemapClipMaterials(dst, pcToQuest);
            clipMap[src] = dst;
        }

        var questHair = BuildQuestHairController(clipMap);
        RetargetQuestVrcFury(questHost, clipMap, questHair, pcToQuest);

        EditorUtility.SetDirty(questHost);
        AssetDatabase.SaveAssets();
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(questHost.scene);
        Debug.Log("[QuestMaterialSwapFix] OK — " + clipMap.Count + " clips, mapa com " + pcToQuest.Count + " materiais Quest.");
    }

    static Dictionary<string, Material> BuildPcGuidToQuestMaterialMap() {
        var map = new Dictionary<string, Material>();
        ScanConvertedMaterials(QuestOutDir, map);
        ScanConvertedMaterials(LegacyOutDir, map);
        return map;
    }

    static void ApplyForcedQuestMaterialPaths(Dictionary<string, Material> map) {
        foreach (var (pcGuid, assetPath) in ForcedQuestByPcGuid) {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (mat != null)
                map[pcGuid] = mat;
        }
    }

    static void ScanConvertedMaterials(string dir, Dictionary<string, Material> map) {
        if (!AssetDatabase.IsValidFolder(dir)) return;
        var matDir = dir + "/Materials";
        if (!AssetDatabase.IsValidFolder(matDir)) return;
        foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { matDir })) {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            var file = Path.GetFileNameWithoutExtension(path);
            var idx = file.LastIndexOf("_from_", StringComparison.Ordinal);
            if (idx < 0) continue;
            var pcGuid = file.Substring(idx + "_from_".Length);
            if (pcGuid.Length != 32) continue;
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) continue;
            map[pcGuid] = mat;
        }
    }

    static bool TryGetAssetGuid(UnityEngine.Object asset, out string guid) {
        guid = null;
        if (asset == null) return false;
        var path = AssetDatabase.GetAssetPath(asset);
        if (string.IsNullOrEmpty(path)) return false;
        guid = AssetDatabase.AssetPathToGUID(path);
        return !string.IsNullOrEmpty(guid);
    }

    static void RegisterInGuidMap(Material pc, Material quest, Dictionary<string, Material> map) {
        if (pc == null || quest == null) return;
        if (!TryGetAssetGuid(pc, out var pcGuid))
            return;
        if (!string.IsNullOrEmpty(pcGuid))
            map[pcGuid] = quest;
    }

    static Dictionary<Material, Material> ConvertMissingPcMaterials(GameObject questRoot, Dictionary<string, Material> guidMap) {
        var result = new Dictionary<Material, Material>();
        var need = new HashSet<Material>();
        foreach (var path in ExtraConvertMaterialPaths) {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) continue;
            if (!TryGetAssetGuid(mat, out var g)) continue;
            if (guidMap.ContainsKey(g)) continue;
            need.Add(mat);
        }

        foreach (var src in SourceClips) {
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(src);
            if (clip == null) continue;
            foreach (var mat in GetClipMaterials(clip)) {
                if (mat == null) continue;
                if (!TryGetAssetGuid(mat, out var g)) continue;
                if (guidMap.ContainsKey(g)) continue;
                need.Add(mat);
            }
        }

        if (need.Count == 0) return result;

        var converter = GetAvatarConverter();
        if (converter == null)
            throw new Exception("VRCQuestTools AvatarConverter nao encontrado.");

        var settingsIface = FindType("KRT.VRCQuestTools.Models.IMaterialConvertSettings");
        var settingsType = FindType("KRT.VRCQuestTools.Models.ToonStandardConvertSettings");
        if (settingsIface == null || settingsType == null)
            throw new Exception("Tipos do VRCQuestTools nao encontrados.");

        var dictType = typeof(Dictionary<,>).MakeGenericType(typeof(Material), settingsIface);
        var settingsMap = Activator.CreateInstance(dictType);
        var add = dictType.GetMethod("Add");
        var defaults = settingsType.GetProperty("Default", BindingFlags.Public | BindingFlags.Static)?.GetValue(null);
        if (defaults == null)
            throw new Exception("ToonStandardConvertSettings.Default nao encontrado.");
        foreach (var m in need)
            add.Invoke(settingsMap, new object[] { m, defaults });

        var method = converter.GetType().GetMethod("ConvertMaterialsForMobile",
            BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        if (method == null)
            throw new Exception("ConvertMaterialsForMobile nao encontrado.");

        var converted = method.Invoke(converter, new object[] {
            settingsMap, true, QuestOutDir, null, false, questRoot
        }) as Dictionary<Material, Material>;

        if (converted == null) return result;
        foreach (var pair in converted)
            result[pair.Key] = pair.Value;
        AssetDatabase.Refresh();
        return result;
    }

    static object GetAvatarConverter() {
        var t = FindType("KRT.VRCQuestTools.VRCQuestTools");
        if (t == null) return null;
        var field = t.GetField("AvatarConverter", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
        return field?.GetValue(null);
    }

    static Material[] GetClipMaterials(AnimationClip clip) {
        var list = new List<Material>();
        foreach (var b in AnimationUtility.GetObjectReferenceCurveBindings(clip)) {
            if (!typeof(Renderer).IsAssignableFrom(b.type)) continue;
            foreach (var k in AnimationUtility.GetObjectReferenceCurve(clip, b)) {
                if (k.value is Material m)
                    list.Add(m);
            }
        }
        return list.Distinct().ToArray();
    }

    static AnimationClip GetOrCreateQuestClip(string dstPath, AnimationClip src) {
        var existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(dstPath);
        if (existing == null) {
            var clone = UnityEngine.Object.Instantiate(src);
            clone.name = Path.GetFileNameWithoutExtension(dstPath);
            AssetDatabase.CreateAsset(clone, dstPath);
            existing = clone;
        } else {
            foreach (var b in AnimationUtility.GetObjectReferenceCurveBindings(existing))
                AnimationUtility.SetObjectReferenceCurve(existing, b, null);
            EditorUtility.CopySerialized(UnityEngine.Object.Instantiate(src), existing);
            existing.name = Path.GetFileNameWithoutExtension(dstPath);
        }
        EditorUtility.SetDirty(existing);
        return existing;
    }

    static void RemapClipMaterials(AnimationClip clip, Dictionary<string, Material> pcGuidToQuest) {
        var missing = new HashSet<string>();
        foreach (var b in AnimationUtility.GetObjectReferenceCurveBindings(clip)) {
            if (!typeof(Renderer).IsAssignableFrom(b.type)) continue;
            var keys = AnimationUtility.GetObjectReferenceCurve(clip, b);
            if (keys == null || keys.Length == 0) continue;
            var changed = false;
            for (var i = 0; i < keys.Length; i++) {
                if (keys[i].value is not Material pcMat) continue;
                if (!TryGetAssetGuid(pcMat, out var pcGuid)) continue;
                if (!pcGuidToQuest.TryGetValue(pcGuid, out var questMat) || questMat == null) {
                    missing.Add(pcMat.name + " (" + pcGuid + ")");
                    continue;
                }
                keys[i].value = questMat;
                changed = true;
            }
            if (changed)
                AnimationUtility.SetObjectReferenceCurve(clip, b, keys);
        }
        if (missing.Count > 0)
            Debug.LogWarning("[QuestMaterialSwapFix] " + clip.name + " ainda com PC lilToon: " + string.Join(", ", missing));
        EditorUtility.SetDirty(clip);
    }

    static AnimatorController BuildQuestHairController(Dictionary<AnimationClip, AnimationClip> clipMap) {
        var src = AssetDatabase.LoadAssetAtPath<AnimatorController>(HairControllerPath);
        if (src == null)
            throw new Exception("Nao achei " + HairControllerPath);

        var dst = AssetDatabase.LoadAssetAtPath<AnimatorController>(QuestHairControllerPath);
        if (dst == null) {
            dst = UnityEngine.Object.Instantiate(src);
            dst.name = "HairGreenTone_Quest";
            AssetDatabase.CreateAsset(dst, QuestHairControllerPath);
        } else {
            EditorUtility.CopySerialized(UnityEngine.Object.Instantiate(src), dst);
            dst.name = "HairGreenTone_Quest";
        }

        foreach (var layer in dst.layers) {
            ReplaceMotionsInStateMachine(layer.stateMachine, clipMap);
        }

        EditorUtility.SetDirty(dst);
        AssetDatabase.SaveAssets();
        return dst;
    }

    static void ReplaceMotionsInStateMachine(AnimatorStateMachine sm, Dictionary<AnimationClip, AnimationClip> clipMap) {
        foreach (var child in sm.states) {
            if (child.state?.motion is AnimationClip pc && clipMap.TryGetValue(pc, out var quest))
                child.state.motion = quest;
        }
        foreach (var child in sm.stateMachines)
            ReplaceMotionsInStateMachine(child.stateMachine, clipMap);
    }

    static void RetargetQuestVrcFury(GameObject questHost, Dictionary<AnimationClip, AnimationClip> clipMap, AnimatorController questHair,
        Dictionary<string, Material> pcGuidToQuest) {
        var vrcfuryType = FindType("VF.Model.VRCFury");
        if (vrcfuryType == null)
            throw new Exception("VRCFury nao encontrado.");

        var hairPcGuid = AssetDatabase.AssetPathToGUID(HairControllerPath);
        var hairQuestGuid = AssetDatabase.AssetPathToGUID(QuestHairControllerPath);

        foreach (var comp in questHost.GetComponents<Component>()) {
            if (comp == null || comp.GetType() != vrcfuryType) continue;
            if (TryRetargetFullController(comp, vrcfuryType, hairPcGuid, questHair, hairQuestGuid))
                EditorUtility.SetDirty(comp);
            if (TryRetargetToggleClips(comp, vrcfuryType, clipMap, pcGuidToQuest))
                EditorUtility.SetDirty(comp);
        }
    }

    static bool TryRetargetFullController(Component vf, Type vrcfuryType, string hairPcGuid, AnimatorController questHair, string hairQuestGuid) {
        var content = vrcfuryType.GetField("content")?.GetValue(vf);
        if (content == null || content.GetType().Name != "FullController") return false;

        var controllersField = content.GetType().GetField("controllers");
        var controllers = controllersField?.GetValue(content) as IList;
        if (controllers == null) return false;

        var changed = false;
        foreach (var entry in controllers) {
            if (entry == null) continue;
            var controllerField = entry.GetType().GetField("controller");
            var guidClip = controllerField?.GetValue(entry);
            if (guidClip == null) continue;
            var guid = GetField<string>(guidClip, "guid");
            if (guid != hairPcGuid) continue;

            SetGuidClip(guidClip, questHair, hairQuestGuid, QuestHairControllerPath);
            changed = true;
        }
        return changed;
    }

    static bool TryRetargetToggleClips(Component vf, Type vrcfuryType, Dictionary<AnimationClip, AnimationClip> clipMap,
        Dictionary<string, Material> pcGuidToQuest) {
        var content = vrcfuryType.GetField("content")?.GetValue(vf);
        if (content == null || content.GetType().Name != "Toggle") return false;

        var state = content.GetType().GetField("state")?.GetValue(content);
        if (state == null) return false;

        var changed = false;
        changed |= RetargetActions(state, "actions", clipMap, pcGuidToQuest);

        foreach (var suffix in new[] { "localState", "transitionStateIn", "transitionStateOut", "localTransitionStateIn", "localTransitionStateOut" }) {
            var sub = content.GetType().GetField(suffix)?.GetValue(content);
            if (sub != null)
                changed |= RetargetActions(sub, "actions", clipMap, pcGuidToQuest);
        }
        return changed;
    }

    static bool RetargetActions(object state, string actionsFieldName, Dictionary<AnimationClip, AnimationClip> clipMap,
        Dictionary<string, Material> pcGuidToQuest) {
        var actions = state.GetType().GetField(actionsFieldName)?.GetValue(state) as IList;
        if (actions == null) return false;
        var changed = false;
        foreach (var action in actions) {
            if (action == null) continue;
            if (action.GetType().Name == "AnimationClipAction") {
                var clipField = action.GetType().GetField("clip");
                var guidClip = clipField?.GetValue(action);
                if (guidClip == null) continue;
                var objRef = GetField<AnimationClip>(guidClip, "objRef");
                if (objRef == null) continue;
                if (!clipMap.TryGetValue(objRef, out var questClip) || questClip == null) continue;
                var questGuid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(questClip));
                SetGuidClip(guidClip, questClip, questGuid, AssetDatabase.GetAssetPath(questClip));
                clipField.SetValue(action, guidClip);
                changed = true;
                continue;
            }
            if (action.GetType().Name == "MaterialAction" && pcGuidToQuest != null) {
                changed |= RemapMaterialAction(action, pcGuidToQuest);
            }
        }
        return changed;
    }

    static bool RemapMaterialAction(object action, Dictionary<string, Material> pcGuidToQuest) {
        var matField = action.GetType().GetField("mat");
        var guidClip = matField?.GetValue(action);
        if (guidClip == null) return false;
        var pcMat = GetField<Material>(guidClip, "objRef");
        if (pcMat == null) return false;
        if (!TryGetAssetGuid(pcMat, out var pcGuid)) return false;
        if (!pcGuidToQuest.TryGetValue(pcGuid, out var questMat) || questMat == null) return false;
        var questGuid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(questMat));
        var path = AssetDatabase.GetAssetPath(questMat);
        SetGuidClip(guidClip, questMat, questGuid, path);
        matField.SetValue(action, guidClip);
        return true;
    }

    static void SetGuidClip(object guidClip, UnityEngine.Object objRef, string guid, string path) {
        SetField(guidClip, "objRef", objRef);
        SetField(guidClip, "guid", guid);
        SetField(guidClip, "fileID", objRef is AnimationClip ? 7400000L : 9100000L);
        SetField(guidClip, "id", guid + "|" + path.Replace('\\', '/'));
        SetField(guidClip, "version", 1);
    }

    static T GetField<T>(object target, string name) {
        var type = target.GetType();
        while (type != null) {
            var field = type.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (field != null)
                return (T)field.GetValue(target);
            type = type.BaseType;
        }
        return default;
    }

    static void SetField(object target, string name, object value) {
        var type = target.GetType();
        while (type != null) {
            var field = type.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (field != null) {
                field.SetValue(target, value);
                return;
            }
            type = type.BaseType;
        }
    }

    static GameObject FindNamed(string name) {
        return Resources.FindObjectsOfTypeAll<GameObject>()
            .FirstOrDefault(go => go.name == name && go.scene.IsValid() && go.scene.isLoaded && go.hideFlags == HideFlags.None);
    }

    static void EnsureFolder(string path) {
        if (AssetDatabase.IsValidFolder(path)) return;
        var parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
        var leaf = Path.GetFileName(path);
        if (string.IsNullOrEmpty(parent) || string.IsNullOrEmpty(leaf))
            return;
        if (!AssetDatabase.IsValidFolder(parent))
            EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, leaf);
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