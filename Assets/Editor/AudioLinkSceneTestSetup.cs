#if UNITY_EDITOR
using UnityEditor; // refresh trigger 2
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
public static class AudioLinkSceneTestSetup {
    const string PrefabPath = "Packages/com.llealloo.audiolink/Runtime/AudioLinkAvatar.prefab";
    const string ClipPath = "Assets/Editor/AudioLinkTestBeat.wav";
    const string ObjectName = "AudioLinkAvatar";

    static AudioLinkSceneTestSetup() {
        EditorApplication.delayCall += TrySetup;
    }

    [MenuItem("Tools/Setup AudioLink Test Beat")]
    public static void TrySetup() {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating) {
            EditorApplication.delayCall += TrySetup;
            return;
        }

        if (GameObject.Find(ObjectName) != null) return;

        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(ClipPath);
        if (prefab == null || clip == null) {
            Debug.LogWarning("[AudioLink Test] Prefab ou clip ainda nao importou. Tentando de novo...");
            EditorApplication.delayCall += TrySetup;
            return;
        }

        var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        inst.name = ObjectName;
        inst.transform.position = Vector3.zero;

        var ytdlp = inst.transform.Find("AudioLinkYtdlpPlayer");
        if (ytdlp != null) ytdlp.gameObject.SetActive(false);

        var src = inst.GetComponentInChildren<AudioSource>(true);
        if (src != null) {
            src.clip = clip;
            src.playOnAwake = true;
            src.loop = true;
            src.volume = 0.35f;
            src.mute = false;
            src.spatialBlend = 0f;
        }

        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Debug.Log("[AudioLink Test] AudioLinkAvatar na cena com beat 120 BPM. Aperta Play pra testar.");
    }
}
#endif
