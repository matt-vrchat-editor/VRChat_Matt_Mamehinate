#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Registers Shelter/Mende blend parameters on the PC avatar so Android builds pass MA-0015.
/// </summary>
[InitializeOnLoad]
static class CrossPlatformMaParametersFix {
    const string HolderName = "CrossPlatformMAParams";
    const string WindowsAvatarName = "Mamehinata_PC_kisekae (Windows)";

    static readonly (string name, float defaultValue, bool saved)[] SyncedBools = {
        ("ChestShelter", 0f, false),
        ("ChestMende", 0f, false),
        ("NatalWear", 0f, false),
        ("NatalRena", 0f, false),
        ("NatalNatalina", 0f, false),
    };

    static bool applying;

    static CrossPlatformMaParametersFix() {
        EditorApplication.delayCall += Apply;
    }

    public static void Apply() {
        if (applying) return;
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        applying = true;
        try {
            var scene = EditorSceneManager.GetActiveScene();
            if (!scene.IsValid() || !scene.isLoaded) return;
            foreach (var root in scene.GetRootGameObjects()) {
                if (root.name != WindowsAvatarName) continue;
                EnsureOnAvatar(root);
                EditorSceneManager.MarkSceneDirty(scene);
                break;
            }
        } catch (Exception e) {
            Debug.LogException(e);
        } finally {
            applying = false;
        }
    }

    static void EnsureOnAvatar(GameObject avatar) {
        var maParamsType = FindType("nadena.dev.modular_avatar.core.ModularAvatarParameters");
        var paramType = FindType("nadena.dev.modular_avatar.core.ParameterConfig");
        if (maParamsType == null || paramType == null) return;

        var holder = avatar.transform.Cast<Transform>().FirstOrDefault(t => t.name == HolderName)?.gameObject;
        if (holder == null) {
            holder = new GameObject(HolderName);
            holder.tag = "EditorOnly";
            holder.transform.SetParent(avatar.transform, false);
        }
        holder.hideFlags = HideFlags.HideInHierarchy;
        if (!holder.activeSelf) holder.SetActive(true);

        var comp = holder.GetComponent(maParamsType);
        if (comp == null) comp = holder.AddComponent(maParamsType);

        var parametersField = maParamsType.GetField("parameters", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        var list = new List<object>();
        foreach (var (name, defaultValue, saved) in SyncedBools) {
            var entry = Activator.CreateInstance(paramType);
            SetField(entry, "nameOrPrefix", name);
            SetField(entry, "remapTo", "");
            SetField(entry, "internalParameter", false);
            SetField(entry, "isPrefix", false);
            SetSyncType(entry, paramType, "syncType");
            SetField(entry, "localOnly", false);
            SetField(entry, "defaultValue", defaultValue);
            SetField(entry, "saved", saved);
            SetField(entry, "hasExplicitDefaultValue", true);
            SetField(entry, "m_overrideAnimatorDefaults", false);
            list.Add(entry);
        }

        var array = Array.CreateInstance(paramType, list.Count);
        for (var i = 0; i < list.Count; i++) array.SetValue(list[i], i);
        parametersField.SetValue(comp, array);
        EditorUtility.SetDirty(comp);
    }

    static void SetSyncType(object entry, Type paramType, string fieldName) {
        var f = paramType.GetField(fieldName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        if (f == null) return;
        if (f.FieldType.IsEnum) {
            object value = Enum.ToObject(f.FieldType, 3);
            foreach (var name in Enum.GetNames(f.FieldType)) {
                if (name.Equals("Bool", StringComparison.OrdinalIgnoreCase)) {
                    value = Enum.Parse(f.FieldType, name);
                    break;
                }
            }
            f.SetValue(entry, value);
        } else {
            f.SetValue(entry, 3);
        }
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