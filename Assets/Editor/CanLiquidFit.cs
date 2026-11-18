#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class CanLiquidFit {
    const string DoneMarker = "Assets/Editor/CanLiquidFit.done";
    static int tries;

    [InitializeOnLoadMethod]
    static void AutoRun() {
        EditorApplication.delayCall += TryFit;
    }

    [MenuItem("Tools/Fit Can Liquid")]
    public static void Fit() {
        tries = 0;
        if (File.Exists(DoneMarker)) File.Delete(DoneMarker);
        TryFit();
    }

    static void TryFit() {
        if (File.Exists(DoneMarker)) return;
        if (EditorApplication.isCompiling || EditorApplication.isUpdating) {
            EditorApplication.delayCall += TryFit;
            return;
        }
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;

        tries++;
        try {
            Place();
            File.WriteAllText(DoneMarker, System.DateTime.Now.ToString("o"));
        } catch (System.Exception e) {
            var log = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "CanLiquidFit.log");
            File.WriteAllText(log, e.ToString());
            if (tries < 10) EditorApplication.delayCall += TryFit;
            else Debug.LogError("[CanLiquid] " + e);
        }
    }

    static void Place() {
        var smr = Resources.FindObjectsOfTypeAll<SkinnedMeshRenderer>()
            .FirstOrDefault(s => s != null
                && s.gameObject.scene.IsValid()
                && s.gameObject.scene.isLoaded
                && s.gameObject.hideFlags == HideFlags.None
                && s.gameObject.name == "can"
                && s.transform.parent != null
                && s.transform.parent.name == "NERU_can"
                && s.sharedMesh != null
                && s.bones != null);

        if (smr == null) throw new System.Exception("nao achei o mesh da lata");

        int boneIndex = -1;
        for (int i = 0; i < smr.bones.Length; i++) {
            if (smr.bones[i] != null && smr.bones[i].name == "Bone.002") {
                boneIndex = i;
                break;
            }
        }
        if (boneIndex < 0) throw new System.Exception("Bone.002 nao esta no mesh");

        var bone = smr.bones[boneIndex];
        var mesh = smr.sharedMesh;
        var bind = mesh.bindposes[boneIndex];
        var weights = mesh.boneWeights;
        var verts = mesh.vertices;
        if (weights == null || weights.Length != verts.Length)
            throw new System.Exception("mesh sem pesos");

        var pts = new List<Vector3>();
        for (int i = 0; i < verts.Length; i++) {
            var w = weights[i];
            float weight = 0f;
            if (w.boneIndex0 == boneIndex) weight = Mathf.Max(weight, w.weight0);
            if (w.boneIndex1 == boneIndex) weight = Mathf.Max(weight, w.weight1);
            if (w.boneIndex2 == boneIndex) weight = Mathf.Max(weight, w.weight2);
            if (w.boneIndex3 == boneIndex) weight = Mathf.Max(weight, w.weight3);
            if (weight > 0.5f) pts.Add(bind.MultiplyPoint3x4(verts[i]));
        }
        if (pts.Count < 20) throw new System.Exception("poucos verts: " + pts.Count);

        Vector3 axis = bind.MultiplyVector(Vector3.up);
        if (axis.sqrMagnitude < 1e-8f) axis = Vector3.up;
        axis.Normalize();

        Vector3 centroid = Vector3.zero;
        foreach (var p in pts) centroid += p;
        centroid /= pts.Count;

        var body = new List<Vector3>();
        foreach (var p in pts) {
            Vector3 rel = p - centroid;
            Vector3 along = axis * Vector3.Dot(rel, axis);
            if ((rel - along).magnitude > 0.012f) body.Add(p);
        }
        if (body.Count < 10) body = pts;

        float minT = float.PositiveInfinity;
        float maxT = float.NegativeInfinity;
        foreach (var p in body) {
            float t = Vector3.Dot(p, axis);
            if (t < minT) minT = t;
            if (t > maxT) maxT = t;
        }

        float bottom = minT;
        float surface = Mathf.Lerp(minT, maxT, 0.5f);
        float centerT = (bottom + surface) * 0.5f;
        float centroidT = Vector3.Dot(centroid, axis);
        // axis aponta para a boca. Sobe um pouco para nao atravessar o fundo.
        Vector3 center = centroid + axis * (centerT - centroidT + 0.012f);
        float height = Mathf.Max(0.025f, surface - bottom);

        var radii = new List<float>();
        foreach (var p in body) {
            float t = Vector3.Dot(p, axis);
            if (t < bottom - 0.001f || t > surface + 0.001f) continue;
            Vector3 rel = p - center;
            radii.Add((rel - axis * Vector3.Dot(rel, axis)).magnitude);
        }
        float radius = 0.016f;
        if (radii.Count > 8) {
            radii.Sort();
            radius = Mathf.Clamp(radii[(radii.Count * 3) / 4] * 0.7f, 0.012f, 0.02f);
        }

        var liquid = Resources.FindObjectsOfTypeAll<Transform>()
            .FirstOrDefault(t => t != null
                && t.name == "Liquid"
                && t.gameObject.scene.IsValid()
                && t.gameObject.scene.isLoaded
                && t.gameObject.hideFlags == HideFlags.None);
        if (liquid == null) throw new System.Exception("Liquid nao esta na cena");

        Undo.SetTransformParent(liquid, bone, "Fit can liquid");
        Undo.RecordObject(liquid, "Fit can liquid");
        liquid.localPosition = center;
        liquid.localRotation = Quaternion.FromToRotation(Vector3.up, axis);
        liquid.localScale = new Vector3(radius / 0.5f, height / 2f, radius / 0.5f);
        liquid.gameObject.SetActive(true);

        EditorUtility.SetDirty(liquid);
        EditorSceneManager.MarkSceneDirty(liquid.gameObject.scene);
        EditorSceneManager.SaveScene(liquid.gameObject.scene);

        var log = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "CanLiquidFit.log");
        File.WriteAllText(log,
            "parent " + liquid.parent.name + "\n" +
            "center " + center + "\n" +
            "axis " + axis + "\n" +
            "height " + height + " radius " + radius + "\n" +
            "bottom " + bottom + " top " + maxT + "\n" +
            "pts " + pts.Count + " body " + body.Count + "\n");
        Debug.Log("[CanLiquid] dentro da lata. altura " + height.ToString("0.000") + " raio " + radius.ToString("0.000"));
    }
}
#endif
