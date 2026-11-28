#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class MendeSupermanApply {
    const string HostName = "Mamehinata_PC_kisekae (Windows)";
    const string MatPath = "Assets/Shirafuk/Mendacasual/material/color4_superman.mat";
    const string OldPath = "Assets/Shirafuk/Mendacasual/material/color4.mat";
    const string DoneMarker = "Assets/Editor/MendeSupermanApply.done";

    [InitializeOnLoadMethod]
    static void AutoRun() {
        EditorApplication.delayCall += () => {
            if (System.IO.File.Exists(DoneMarker)) return;
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) {
                EditorApplication.delayCall += () => AutoRun();
                return;
            }
            try {
                Apply();
                System.IO.File.WriteAllText(DoneMarker, DateTime.Now.ToString("o"));
            } catch (Exception e) {
                Debug.LogError("[MendeSuperman] " + e);
            }
        };
    }

    [MenuItem("Tools/Apply Mendacasual Superman")]
    public static void Apply() {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
        var old = AssetDatabase.LoadAssetAtPath<Material>(OldPath);
        if (mat == null) throw new Exception("color4_superman.mat nao importou");
        var host = Resources.FindObjectsOfTypeAll<GameObject>()
            .FirstOrDefault(go => go.name == HostName && go.scene.IsValid() && go.scene.isLoaded && go.hideFlags == HideFlags.None);
        if (host == null) throw new Exception("avatar Windows nao esta na cena");

        int n = 0;
        foreach (var r in host.GetComponentsInChildren<Renderer>(true)) {
            var mats = r.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < mats.Length; i++) {
                if (mats[i] == old) {
                    mats[i] = mat;
                    changed = true;
                }
            }
            if (!changed) continue;
            r.sharedMaterials = mats;
            EditorUtility.SetDirty(r);
            n++;
        }
        if (n > 0) {
            EditorSceneManager.MarkSceneDirty(host.scene);
            EditorSceneManager.SaveScene(host.scene);
        }
        Debug.Log("[MendeSuperman] OK — " + n + " renderers com color4_superman");
    }
}
#endif
