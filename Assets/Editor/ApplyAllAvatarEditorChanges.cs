#if UNITY_EDITOR
using UnityEditor;

public static class ApplyAllAvatarEditorChanges {
    public static void BatchApply() {
        MobileRoupasFallback.Rebuild(true);
        EditorApplication.Exit(0);
    }
}
#endif