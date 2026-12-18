#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using nadena.dev.ndmf;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using VRC.SDKBase.Editor.BuildPipeline;

[assembly: ExportsPlugin(typeof(MobileRoupasFallbackPlugin))]

/// <summary>
/// PC-only wardrobe toggles (VRCFury V1) get Android-only fallback actions on the Quest avatar.
/// </summary>
public static class MobileRoupasFallback {
    public const string ScenePath = "Assets/a.unity";
    public const string PcAvatarName = "Mamehinata_PC_kisekae (Windows)";
    public const string QuestAvatarName = "Mamehinata_kisekae (Quest)";
    public const string DefaultOutfitPath = "Roupas/ShadowLynx/On";
    public const string ExclusiveTag = "V1";

    static Type VfType => FindType("VF.Model.VRCFury");
    static Type ToggleType => FindType("VF.Model.Feature.Toggle");
    static Type StateType => FindType("VF.Model.State");
    static Type ActionType => FindType("VF.Model.StateAction.Action");

    static bool rebuilding;

    [InitializeOnLoadMethod]
    static void RebuildOnLoad() {
        EditorApplication.delayCall += () => Rebuild(false);
    }

    public static void Rebuild(bool log) {
        if (rebuilding) return;
        rebuilding = true;
        try {
            var removed = 0;
            for (var i = 0; i < SceneManager.sceneCount; i++) {
                var scene = SceneManager.GetSceneAt(i);
                if (!scene.isLoaded) continue;
                foreach (var root in scene.GetRootGameObjects())
                    removed += PurgeFallbackHierarchy(root);
            }
            if (log || removed > 0)
                Debug.Log("[MobileRoupasFallback] Removidos " + removed + " objeto(s) quebrado(s). Pode salvar a cena.");
        }
        catch (Exception e) {
            Debug.LogException(e);
        }
        finally {
            rebuilding = false;
        }
    }

    public static void ApplyBuild(GameObject avatar) {
    }

    static int PurgeFallbackHierarchy(GameObject root) {
        var removed = 0;
        var markers = root.GetComponentsInChildren<MobileOutfitFallbackMarker>(true);
        foreach (var marker in markers) {
            if (marker == null) continue;
            Undo.DestroyObjectImmediate(marker.gameObject);
            removed++;
        }
        foreach (var t in root.GetComponentsInChildren<Transform>(true)) {
            if (t == null) continue;
            if (!t.name.StartsWith("MobileOutfitFallback_", StringComparison.Ordinal)) continue;
            Undo.DestroyObjectImmediate(t.gameObject);
            removed++;
        }
        return removed;
    }

    sealed class ToggleInfo {
        public string MenuPath;
        public bool Saved;
        public bool ExclusiveOffState;
        public bool EnableDriveGlobalParam;
        public string DriveGlobalParam;
        public readonly List<ObjectRef> ObjectRefs = new List<ObjectRef>();
    }

    sealed class ObjectRef {
        public string RelativePath;
        public string Name;
    }

    static IEnumerable<ToggleInfo> CollectV1Toggles(GameObject host) {
        if (VfType == null || ToggleType == null) yield break;
        foreach (var comp in host.GetComponents<Component>()) {
            if (comp == null || comp is MobileOutfitFallbackMarker || comp.GetType() != VfType) continue;
            var content = VfType.GetField("content")?.GetValue(comp);
            if (content == null || content.GetType() != ToggleType) continue;
            if (!GetBool(content, "enableExclusiveTag")) continue;
            if (GetString(content, "exclusiveTag") != ExclusiveTag) continue;

            var info = new ToggleInfo {
                MenuPath = GetString(content, "name"),
                Saved = GetBool(content, "saved"),
                ExclusiveOffState = GetBool(content, "exclusiveOffState"),
                EnableDriveGlobalParam = GetBool(content, "enableDriveGlobalParam"),
                DriveGlobalParam = GetString(content, "driveGlobalParam"),
            };
            foreach (var r in CollectObjectRefs(host, content)) info.ObjectRefs.Add(r);
            yield return info;
        }
    }

    static object FindToggleModel(GameObject host, string menuPath) {
        if (VfType == null || ToggleType == null) return null;
        foreach (var comp in host.GetComponents<Component>()) {
            if (comp == null || comp.GetType() != VfType) continue;
            var content = VfType.GetField("content")?.GetValue(comp);
            if (content == null || content.GetType() != ToggleType) continue;
            if (GetString(content, "name") == menuPath) return content;
        }
        return null;
    }

    static IEnumerable<ObjectRef> CollectObjectRefs(GameObject avatarRoot, object toggle) {
        var state = StateType?.GetField("state")?.GetValue(toggle);
        foreach (var action in EnumerateActions(state)) {
            foreach (var r in RefsFromAction(avatarRoot, action)) yield return r;
        }
    }

    static IEnumerable<object> EnumerateActions(object state) {
        if (state == null) yield break;
        var actions = state.GetType().GetField("actions")?.GetValue(state) as IList;
        if (actions == null) yield break;
        foreach (var a in actions) if (a != null) yield return a;
    }

    static IEnumerable<ObjectRef> RefsFromAction(GameObject avatarRoot, object action) {
        if (action == null) yield break;
        if (action.GetType().Name != "ObjectToggleAction") yield break;
        var obj = action.GetType().GetField("obj")?.GetValue(action) as GameObject;
        if (obj != null) yield return ToRef(avatarRoot, obj);
    }

    static ObjectRef ToRef(GameObject avatarRoot, GameObject obj) {
        return new ObjectRef {
            RelativePath = AnimationUtility.CalculateTransformPath(obj.transform, avatarRoot.transform),
            Name = obj.name
        };
    }

    static bool IsSupportedOnQuest(ToggleInfo pcToggle, GameObject quest) {
        if (HasFallbackMarker(quest, pcToggle.MenuPath)) return false;
        if (FindToggleModel(quest, pcToggle.MenuPath) == null) return false;
        foreach (var r in pcToggle.ObjectRefs) {
            if (FindOnAvatar(quest, r) == null) return false;
        }
        return true;
    }

    static GameObject FindOnAvatar(GameObject avatar, ObjectRef r) {
        var t = avatar.transform.Find(r.RelativePath);
        if (t != null) return t.gameObject;
        return avatar.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == r.Name)?.gameObject;
    }

    static bool HasFallbackMarker(GameObject go, string menuPath) =>
        go.GetComponentsInChildren<MobileOutfitFallbackMarker>(true).Any(m => m.MenuPath == menuPath);

    static void EnsureFallbackToggle(GameObject quest, ToggleInfo pcToggle, object defaultToggleModel) {
        var holder = new GameObject("MobileOutfitFallback_" + pcToggle.MenuPath.Replace('/', '_'));
        holder.hideFlags = HideFlags.HideInHierarchy;
        Undo.RegisterCreatedObjectUndo(holder, "Mobile outfit fallback");
        holder.transform.SetParent(quest.transform, false);

        var marker = Undo.AddComponent<MobileOutfitFallbackMarker>(holder);
        marker.MenuPath = pcToggle.MenuPath;

        if (VfType == null || ToggleType == null) return;
        var vf = Undo.AddComponent(holder, VfType);
        var model = Activator.CreateInstance(ToggleType);
        SetField(model, "name", pcToggle.MenuPath);
        SetField(model, "saved", pcToggle.Saved);
        SetField(model, "defaultOn", false);
        SetField(model, "enableExclusiveTag", true);
        SetField(model, "exclusiveTag", ExclusiveTag);
        SetField(model, "exclusiveOffState", pcToggle.ExclusiveOffState);
        SetField(model, "enableDriveGlobalParam", pcToggle.EnableDriveGlobalParam);
        SetField(model, "driveGlobalParam", pcToggle.DriveGlobalParam ?? "");

        var destState = StateType?.GetField("state")?.GetValue(model);
        var destActions = destState?.GetType().GetField("actions")?.GetValue(destState) as IList;
        var srcState = StateType?.GetField("state")?.GetValue(defaultToggleModel);
        if (destActions != null && srcState != null) {
            destActions.Clear();
            foreach (var src in EnumerateActions(srcState)) {
                var dup = DuplicateActionForAndroid(src);
                if (dup != null) destActions.Add(dup);
            }
        }

        var so = new SerializedObject(vf);
        var content = so.FindProperty("content");
        if (content == null) {
            Undo.DestroyObjectImmediate(holder);
            Debug.LogError("[MobileRoupasFallback] VRCFury sem propriedade content.");
            return;
        }
        content.managedReferenceValue = model;
        so.ApplyModifiedPropertiesWithoutUndo();

        if (HasNullManagedReference(vf)) {
            Debug.LogError("[MobileRoupasFallback] Toggle invalido, removido: " + pcToggle.MenuPath);
            Undo.DestroyObjectImmediate(holder);
            return;
        }

        EditorUtility.SetDirty(vf);
        EditorUtility.SetDirty(holder);
    }

    static bool HasNullManagedReference(Component component) {
        var so = new SerializedObject(component);
        var prop = so.GetIterator();
        var enter = true;
        while (prop.Next(enter)) {
            enter = true;
            if (prop.propertyType == SerializedPropertyType.ManagedReference && prop.managedReferenceValue == null)
                return true;
        }
        return false;
    }

    static object DuplicateActionForAndroid(object src) {
        if (src == null || ActionType == null) return null;
        var srcType = src.GetType();
        var dup = Activator.CreateInstance(srcType);
        foreach (var field in srcType.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)) {
            if (field.IsStatic) continue;
            field.SetValue(dup, field.GetValue(src));
        }
        SetField(dup, "desktopActive", false);
        SetField(dup, "androidActive", true);
        return dup;
    }

    static GameObject FindAvatar(string name, ref bool openedScene) {
        var found = FindAvatarInLoadedScenes(name);
        if (found != null) return found;
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
        openedScene = scene.IsValid();
        return FindAvatarInLoadedScenes(name);
    }

    static GameObject FindAvatarInLoadedScenes(string name) {
        for (var i = 0; i < SceneManager.sceneCount; i++) {
            var scene = SceneManager.GetSceneAt(i);
            if (!scene.isLoaded || scene.path != ScenePath) continue;
            foreach (var root in scene.GetRootGameObjects()) {
                var match = FindByNameRecursive(root.transform, name);
                if (match != null) return match;
            }
        }
        return null;
    }

    static GameObject FindByNameRecursive(Transform t, string name) {
        if (t.name == name) return t.gameObject;
        foreach (Transform c in t) {
            var m = FindByNameRecursive(c, name);
            if (m != null) return m;
        }
        return null;
    }

    static bool GetBool(object o, string field) {
        var f = o.GetType().GetField(field, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        return f != null && f.GetValue(o) is bool b && b;
    }

    static string GetString(object o, string field) {
        var f = o.GetType().GetField(field, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        return f?.GetValue(o) as string ?? "";
    }

    static void SetField(object target, string fieldName, object value) {
        var type = target.GetType();
        while (type != null) {
            var field = type.GetField(fieldName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (field != null) {
                field.SetValue(target, value);
                return;
            }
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

public class MobileRoupasFallbackPostprocessor : AssetPostprocessor {
    static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom) {
        if (imported.Any(p => p == MobileRoupasFallback.ScenePath || p.EndsWith("MobileRoupasFallback.cs", StringComparison.Ordinal)))
            EditorApplication.delayCall += () => MobileRoupasFallback.Rebuild(false);
    }
}

public class MobileRoupasFallbackBuildCallback : IVRCSDKPreprocessAvatarCallback {
    public int callbackOrder => 10000;
    public bool OnPreprocessAvatar(GameObject avatarGameObject) {
        MobileRoupasFallback.ApplyBuild(avatarGameObject);
        return true;
    }
}

public class MobileRoupasFallbackPlugin : Plugin<MobileRoupasFallbackPlugin> {
    public override string QualifiedName => "local.mobile-roupas-fallback";
    public override string DisplayName => "Mobile Roupas Fallback";

    protected override void Configure() {
        InPhase(BuildPhase.PlatformFinish)
            .AfterPlugin("com.github.kurotu.vrc-quest-tools")
            .Run("Mobile roupas fallback", context => MobileRoupasFallback.ApplyBuild(context.AvatarRootObject));
    }
}
#endif