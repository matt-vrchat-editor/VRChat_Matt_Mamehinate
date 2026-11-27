#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

public static class HairMintCleanupMenu {
    const string DoneMarker = "Assets/Editor/HairMintCleanupMenu.done";

    [InitializeOnLoadMethod]
    static void AutoRun() {
        EditorApplication.delayCall += () => {
            if (File.Exists(DoneMarker)) return;
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) {
                EditorApplication.delayCall += AutoRun;
                return;
            }
            try {
                RemoveExtraMenu();
                File.WriteAllText(DoneMarker, DateTime.Now.ToString("o"));
            } catch (Exception e) {
                Debug.LogError("[HairMint Cleanup] " + e);
            }
        };
    }

    [MenuItem("Tools/Remove HairMint extra menu")]
    public static void RemoveExtraMenu() {
        Type vrcfuryType = null;
        Type toggleType = null;
        foreach (var asm in AppDomain.CurrentDomain.GetAssemblies()) {
            if (vrcfuryType == null) vrcfuryType = asm.GetType("VF.Model.VRCFury");
            if (toggleType == null) toggleType = asm.GetType("VF.Model.Feature.Toggle");
        }
        if (vrcfuryType == null || toggleType == null) return;

        var n = 0;
        foreach (var go in Resources.FindObjectsOfTypeAll<GameObject>()) {
            if (!go.scene.IsValid() || !go.scene.isLoaded) continue;
            foreach (var comp in go.GetComponents<Component>().ToArray()) {
                if (comp == null || comp.GetType() != vrcfuryType) continue;
                var content = vrcfuryType.GetField("content")?.GetValue(comp);
                if (content == null || content.GetType() != toggleType) continue;
                var name = toggleType.GetField("name")?.GetValue(content) as string;
                if (string.IsNullOrEmpty(name)) continue;
                if (name.IndexOf("HairMint", StringComparison.OrdinalIgnoreCase) < 0 &&
                    name.IndexOf("_HairMint", StringComparison.OrdinalIgnoreCase) < 0)
                    continue;
                Undo.DestroyObjectImmediate(comp);
                n++;
            }
        }
        Debug.Log("[HairMint Cleanup] removeu " + n + " toggle(s) extra do menu");
    }
}
#endif
