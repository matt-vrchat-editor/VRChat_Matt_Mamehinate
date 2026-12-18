#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

// Legacy helper — Natal menu is already applied in Assets/a.unity. Kept for re-sync if outfits move.
public static class NatalChristmasMenuSetup {
    const string PathOn = "Roupas/Natal/On";
    const string PathRena = "Roupas/Natal/Rena";
    const string PathNatalina = "Roupas/Natal/Natalina";
    const string TagOutfit = "NatalOutfit";
    const string TagV1 = "V1";

    const string SantaRootName = "Mame Santa Clothes";
    const string RudolfRootName = "Mame Rudolf pajamas";
    const string WhiteHairPrefabName = "NoranekoHalfUp_Mamehinata";

    static readonly string[] WhiteHairHideMeshes = {
        "Hair_HalfUp_TiedSection",
        "Hair_HalfUp_Side",
        "Hair_HalfUp_Back",
    };

    static readonly string[] EarNames = {
        "Dog_Ear",
        "KemoEar.L",
        "KemoEar.R",
    };

    const string ScenePath = "Assets/a.unity";
    const string SantaPrefabPath = "Assets/3bon/Mame Christmas/Santa Clothes/Mame Santa Clothes.prefab";
    const string RudolfPrefabPath = "Assets/3bon/Mame Christmas/Rudolf pajamas/Mame Rudolf pajamas.prefab";

    static readonly string[] HostNames = {
        "Mamehinata_PC_kisekae (Windows)",
        "Mamehinata_kisekae (Quest)",
    };

    public static bool SetupInOpenScene() {
        EnsureSceneOpen();
        var any = false;
        foreach (var hostName in HostNames) {
            var host = FindAvatar(hostName);
            if (host == null) continue;
            EnsureChristmasOutfits(host);
            if (SetupHost(host)) any = true;
        }
        return any;
    }

    static void EnsureSceneOpen() {
        var active = UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene();
        if (!active.IsValid() || active.path != ScenePath)
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene(ScenePath, UnityEditor.SceneManagement.OpenSceneMode.Single);
    }

    static void EnsureChristmasOutfits(GameObject host) {
        if (FindChildRecursive(host.transform.root, SantaRootName) != null) return;

        var halfUp = FindChildRecursive(host.transform.root, WhiteHairPrefabName);
        var clothesParent = halfUp != null ? halfUp.parent : host.transform;
        if (clothesParent == null) clothesParent = host.transform;

        var santaPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SantaPrefabPath);
        var rudolfPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(RudolfPrefabPath);
        if (santaPrefab == null || rudolfPrefab == null)
            throw new Exception("Prefabs de natal nao encontrados em Assets/3bon/Mame Christmas/");

        var santa = (GameObject)PrefabUtility.InstantiatePrefab(santaPrefab, clothesParent);
        var rudolf = (GameObject)PrefabUtility.InstantiatePrefab(rudolfPrefab, clothesParent);
        santa.SetActive(false);
        rudolf.SetActive(false);
        Undo.RegisterCreatedObjectUndo(santa, "Natal Santa");
        Undo.RegisterCreatedObjectUndo(rudolf, "Natal Rudolf");
    }

    static bool SetupHost(GameObject host) {
        var animRoot = host.transform.root;
        var santa = FindChildRecursive(animRoot, SantaRootName)?.gameObject;
        var rudolf = FindChildRecursive(animRoot, RudolfRootName)?.gameObject;
        if (santa == null || rudolf == null) {
            Debug.LogWarning($"[Natal] {host.name}: roupas de natal nao encontradas — pulando.");
            return false;
        }

        if (santa.activeSelf) { santa.SetActive(false); EditorUtility.SetDirty(santa); }
        if (rudolf.activeSelf) { rudolf.SetActive(false); EditorUtility.SetDirty(rudolf); }

        var hideTargets = CollectHideTargets(animRoot);

        RemoveToggle(host, PathOn);
        RemoveToggle(host, PathRena);
        RemoveToggle(host, PathNatalina);

        // On: so V1 + orelhas/cabelo (sem tocar nas roupas — evita conflito de resting state no VRCFury).
        var onActions = new List<(GameObject obj, int mode)>();
        foreach (var go in hideTargets)
            onActions.Add((go, 1));
        CreateToggle(host, PathOn, exclusiveTag: TagV1, enableExclusiveTag: true, onActions);

        var renaActions = new List<(GameObject obj, int mode)>();
        foreach (var go in hideTargets)
            renaActions.Add((go, 1));
        renaActions.Add((rudolf, 0));
        CreateToggle(host, PathRena, exclusiveTag: TagOutfit, enableExclusiveTag: true, renaActions);

        var natalinaActions = new List<(GameObject obj, int mode)>();
        foreach (var go in hideTargets)
            natalinaActions.Add((go, 1));
        natalinaActions.Add((santa, 0));
        CreateToggle(host, PathNatalina, exclusiveTag: TagOutfit, enableExclusiveTag: true, natalinaActions);

        EditorUtility.SetDirty(host);
        return true;
    }

    static List<GameObject> CollectHideTargets(Transform animRoot) {
        var list = new List<GameObject>();
        var seen = new HashSet<int>();

        void AddIfNew(GameObject go) {
            if (go == null) return;
            if (!seen.Add(go.GetInstanceID())) return;
            list.Add(go);
        }

        foreach (var t in animRoot.GetComponentsInChildren<Transform>(true)) {
            foreach (var ear in EarNames) {
                if (t.name == ear) AddIfNew(t.gameObject);
            }
        }

        var whiteHair = FindChildRecursive(animRoot, WhiteHairPrefabName);
        if (whiteHair != null) {
            foreach (var meshName in WhiteHairHideMeshes) {
                var part = FindChildRecursive(whiteHair, meshName);
                if (part != null) AddIfNew(part.gameObject);
                else Debug.LogWarning("[Natal] Nao achei no cabelo branco: " + meshName);
            }
        } else {
            Debug.LogWarning("[Natal] Nao achei " + WhiteHairPrefabName + " na hierarchy.");
        }

        foreach (var t in animRoot.GetComponentsInChildren<Transform>(true)) {
            if (t.name == "Hair_Back") AddIfNew(t.gameObject);
        }

        return list;
    }

    static void CreateToggle(GameObject host, string menuPath, string exclusiveTag, bool enableExclusiveTag,
        List<(GameObject obj, int mode)> objectActions) {
        var vrcfuryType = FindType("VF.Model.VRCFury");
        var toggleType = FindType("VF.Model.Feature.Toggle");
        var stateType = FindType("VF.Model.State");
        var objectToggleType = FindType("VF.Model.StateAction.ObjectToggleAction");
        var actionType = FindType("VF.Model.StateAction.Action");
        if (vrcfuryType == null || toggleType == null || stateType == null || objectToggleType == null)
            throw new Exception("VRCFury types missing");

        var vf = Undo.AddComponent(host, vrcfuryType);
        var toggle = Activator.CreateInstance(toggleType);
        SetField(toggle, "name", menuPath);
        SetField(toggle, "saved", true);
        SetField(toggle, "defaultOn", false);
        SetField(toggle, "enableExclusiveTag", enableExclusiveTag);
        SetField(toggle, "exclusiveTag", exclusiveTag);
        SetField(toggle, "exclusiveOffState", false);
        SetField(toggle, "version", 3);

        var state = Activator.CreateInstance(stateType);
        var actionsField = stateType.GetField("actions");
        var actions = (IList)actionsField.GetValue(state);
        if (actions == null) {
            actions = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(actionType));
            actionsField.SetValue(state, actions);
        }

        foreach (var (obj, mode) in objectActions) {
            if (obj == null) continue;
            var oa = Activator.CreateInstance(objectToggleType);
            SetField(oa, "obj", obj);
            SetField(oa, "mode", mode);
            SetField(oa, "version", 1);
            actions.Add(oa);
        }

        SetField(toggle, "state", state);
        vrcfuryType.GetField("content").SetValue(vf, toggle);
        EditorUtility.SetDirty(vf);
    }

    static void RemoveToggle(GameObject host, string menuPath) {
        var vrcfuryType = FindType("VF.Model.VRCFury");
        var toggleType = FindType("VF.Model.Feature.Toggle");
        if (vrcfuryType == null || toggleType == null) return;

        foreach (var comp in host.GetComponents<Component>().ToArray()) {
            if (comp == null || comp.GetType() != vrcfuryType) continue;
            var content = vrcfuryType.GetField("content")?.GetValue(comp);
            if (content == null || content.GetType() != toggleType) continue;
            var name = toggleType.GetField("name")?.GetValue(content) as string;
            if (name != menuPath) continue;
            Undo.DestroyObjectImmediate(comp);
        }
    }

    static GameObject FindAvatar(string name) {
        EnsureSceneOpen();
        return Resources.FindObjectsOfTypeAll<GameObject>()
            .FirstOrDefault(go => go.name == name
                                  && go.scene.path == ScenePath
                                  && !EditorUtility.IsPersistent(go)
                                  && (go.hideFlags & HideFlags.HideInHierarchy) == 0);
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
#endif