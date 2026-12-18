#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Shelter and Mendacasual drive Body_Base outfit blendshapes; off state resets all to 0.
/// </summary>
[InitializeOnLoad]
static class ChestBlendValueFix {
    static readonly (string shape, float onValue)[] ManagedShapes = {
        ("Chest_01_OFF", 35f),
        ("Chest_02_OFF", 70f),
        ("Shoulder_OFF_left", 100f),
        ("Shoulder_OFF_right", 100f),
        ("Upper_arm_OFF_left", 100f),
        ("Upper_arm_OFF_right", 100f),
    };

    static readonly System.Collections.Generic.HashSet<string> ManagedShapeNames =
        new System.Collections.Generic.HashSet<string>(ManagedShapes.Select(s => s.shape));
    const string Dir = "Assets/AVATAR PRINCIPAL/Animations";
    const string ZeroClipPath = Dir + "/Chest_01_OFF_0.anim";
    const string OnClipPath = Dir + "/Chest_01_OFF_30.anim";
    const string ControllerPath = Dir + "/Chest_01_OFF.controller";
    const string HolderName = "ChestBlendReset";
    const string ShelterParam = "ChestShelter";
    const string MendeParam = "ChestMende";
    const string ExclusiveV1 = "V1";

    static bool applying;

    static ChestBlendValueFix() {
        EditorApplication.delayCall += Apply;
        EditorApplication.playModeStateChanged += state => {
            if (state == PlayModeStateChange.ExitingEditMode) ZeroBodyBase();
        };
    }

    static void Apply() {
        if (applying) return;
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        applying = true;
        try {
            RestoreBodyObjects();
            ZeroBodyBase();
            var zero = EnsureClip(ZeroClipPath, "Chest_01_OFF_0", false);
            var on = EnsureClip(OnClipPath, "Chest_01_OFF_30", true);
            var controller = EnsureController(zero, on);
            var scene = EditorSceneManager.GetActiveScene();
            if (!scene.IsValid() || !scene.isLoaded) return;
            foreach (var root in scene.GetRootGameObjects()) {
                if (!IsMamehinataAvatarRoot(root)) continue;
                PatchOutfitToggles(root, zero, on);
                EnsureHolder(root, controller);
            }
            AssetDatabase.SaveAssets();
        } catch (Exception e) {
            Debug.LogException(e);
        } finally {
            applying = false;
        }
    }

    static void RestoreBodyObjects() {
        var scene = EditorSceneManager.GetActiveScene();
        if (!scene.IsValid()) return;
        foreach (var root in scene.GetRootGameObjects()) {
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) {
                if (t.name != "Body" && t.name != "Body_Base") continue;
                if (!t.gameObject.activeSelf) t.gameObject.SetActive(true);
                var renderer = t.GetComponent<Renderer>();
                if (renderer != null && !renderer.enabled) renderer.enabled = true;
            }
        }
    }

    static void ZeroBodyBase() {
        var scene = EditorSceneManager.GetActiveScene();
        if (!scene.IsValid()) return;
        foreach (var root in scene.GetRootGameObjects()) {
            foreach (var smr in root.GetComponentsInChildren<SkinnedMeshRenderer>(true)) {
                if (smr.gameObject.name != "Body_Base" || smr.sharedMesh == null) continue;
                var dirty = false;
                foreach (var (shape, _) in ManagedShapes) {
                    var index = smr.sharedMesh.GetBlendShapeIndex(shape);
                    if (index < 0) continue;
                    if (Mathf.Approximately(smr.GetBlendShapeWeight(index), 0f)) continue;
                    smr.SetBlendShapeWeight(index, 0f);
                    dirty = true;
                }
                if (dirty) EditorUtility.SetDirty(smr);
            }
        }
    }

    static AnimationClip EnsureClip(string path, string clipName, bool onState) {
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        if (clip == null) {
            clip = new AnimationClip { name = clipName };
            AssetDatabase.CreateAsset(clip, path);
        }
        foreach (var binding in AnimationUtility.GetCurveBindings(clip)) {
            if (binding.path != "Body_Base" || !binding.propertyName.StartsWith("blendShape.")) continue;
            var shape = binding.propertyName.Substring("blendShape.".Length);
            if (ManagedShapeNames.Contains(shape)) continue;
            AnimationUtility.SetEditorCurve(clip, binding, null);
        }
        foreach (var (shape, onValue) in ManagedShapes) {
            var value = onState ? onValue : 0f;
            var binding = EditorCurveBinding.FloatCurve("Body_Base", typeof(SkinnedMeshRenderer), "blendShape." + shape);
            AnimationUtility.SetEditorCurve(clip, binding, AnimationCurve.Constant(0f, 1f / 60f, value));
        }
        EditorUtility.SetDirty(clip);
        return clip;
    }

    static AnimatorController EnsureController(AnimationClip zero, AnimationClip onClip) {
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (controller == null) controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);

        controller.parameters = new[] {
            new AnimatorControllerParameter { name = ShelterParam, type = AnimatorControllerParameterType.Bool },
            new AnimatorControllerParameter { name = MendeParam, type = AnimatorControllerParameterType.Bool },
        };

        var machine = controller.layers[0].stateMachine;
        for (var i = machine.states.Length - 1; i >= 0; i--) machine.RemoveState(machine.states[i].state);
        for (var i = machine.anyStateTransitions.Length - 1; i >= 0; i--) machine.RemoveAnyStateTransition(machine.anyStateTransitions[i]);

        var off = machine.AddState("Off");
        off.motion = zero;
        off.writeDefaultValues = true;
        var on = machine.AddState("On");
        on.motion = onClip;
        on.writeDefaultValues = true;
        machine.defaultState = off;

        AddAny(machine, on, ShelterParam, true);
        AddAny(machine, on, MendeParam, true);
        var back = machine.AddAnyStateTransition(off);
        back.hasExitTime = false;
        back.duration = 0f;
        back.canTransitionToSelf = false;
        back.AddCondition(AnimatorConditionMode.IfNot, 0f, ShelterParam);
        back.AddCondition(AnimatorConditionMode.IfNot, 0f, MendeParam);

        EditorUtility.SetDirty(controller);
        return controller;
    }

    static void AddAny(AnimatorStateMachine machine, AnimatorState target, string param, bool on) {
        var transition = machine.AddAnyStateTransition(target);
        transition.hasExitTime = false;
        transition.duration = 0f;
        transition.canTransitionToSelf = false;
        transition.AddCondition(on ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot, 0f, param);
    }

    static bool IsMamehinataAvatarRoot(GameObject root) {
        if (!root.name.Contains("Mamehinata")) return false;
        if (root.GetComponent("VRCAvatarDescriptor") != null) return true;
        if (root.GetComponent<Animator>() != null) return true;
        return root.GetComponentsInChildren<Component>(true).Any(c => c != null && c.GetType().Name == "VRCAvatarDescriptor");
    }

    static void PatchOutfitToggles(GameObject avatar, AnimationClip zeroClip, AnimationClip onClip) {
        foreach (var component in avatar.GetComponentsInChildren<Component>(true)) {
            if (component == null || component.GetType().Name != "VRCFury") continue;
            if (component.gameObject.name == HolderName) continue;
            var so = new SerializedObject(component);
            var content = so.FindProperty("content");
            if (content == null || content.managedReferenceValue == null) continue;
            if (content.managedReferenceValue.GetType().Name != "Toggle") continue;
            var menu = content.FindPropertyRelative("name");
            if (menu == null) continue;

            var exclusiveTag = content.FindPropertyRelative("exclusiveTag");
            var isV1 = exclusiveTag != null && exclusiveTag.stringValue == ExclusiveV1;

            string param = null;
            if (menu.stringValue == "Roupas/Shelter/On") param = ShelterParam;
            else if (menu.stringValue == "Roupas/SuperMands") param = MendeParam;

            if (param != null) {
                var drive = content.FindPropertyRelative("enableDriveGlobalParam");
                var driveName = content.FindPropertyRelative("driveGlobalParam");
                if (drive != null && !drive.boolValue) drive.boolValue = true;
                if (driveName != null && driveName.stringValue != param && !driveName.stringValue.Split(',').Select(s => s.Trim()).Contains(param)) {
                    driveName.stringValue = string.IsNullOrEmpty(driveName.stringValue) ? param : driveName.stringValue + "," + param;
                }

                StripManagedBlendShapeActions(content);
                var toggleObj = content.managedReferenceValue;
                ConfigureShelterMendeTransitions(toggleObj, zeroClip, onClip);
                content.managedReferenceValue = toggleObj;
            } else if (isV1) {
                var toggleObj = content.managedReferenceValue;
                ClearV1OutfitSwitchDelay(toggleObj);
                content.managedReferenceValue = toggleObj;
            } else {
                continue;
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(component);
        }
    }

    static void StripManagedBlendShapeActions(SerializedProperty toggleContent) {
        var state = toggleContent.FindPropertyRelative("state");
        var actions = state?.FindPropertyRelative("actions");
        if (actions == null) return;
        for (var i = actions.arraySize - 1; i >= 0; i--) {
            var action = actions.GetArrayElementAtIndex(i);
            if (action.managedReferenceValue == null) continue;
            if (action.managedReferenceValue.GetType().Name != "BlendShapeAction") continue;
            var shape = action.FindPropertyRelative("blendShape");
            if (shape == null || !ManagedShapeNames.Contains(shape.stringValue)) continue;
            actions.DeleteArrayElementAtIndex(i);
            if (i < actions.arraySize && actions.GetArrayElementAtIndex(i).managedReferenceValue == null)
                actions.DeleteArrayElementAtIndex(i);
        }
    }

    static void ConfigureShelterMendeTransitions(object toggle, AnimationClip zeroClip, AnimationClip onClip) {
        SetField(toggle, "hasTransition", true);
        SetField(toggle, "simpleOutTransition", true);
        SetField(toggle, "expandIntoTransition", true);
        SetField(toggle, "transitionTimeOut", 0f);
        SetField(toggle, "transitionTimeIn", 0f);

        var animType = FindType("VF.Model.StateAction.AnimationClipAction");
        if (animType == null) return;

        SetTransitionClip(toggle, "transitionStateOut", animType, zeroClip, insertAtFront: true);
        SetTransitionClip(toggle, "transitionStateIn", animType, onClip, insertAtFront: true);
    }

    /// <summary>Undo delayed V1 turn-on from earlier script versions — same-frame swap only.</summary>
    static void ClearV1OutfitSwitchDelay(object toggle) {
        SetField(toggle, "transitionTimeIn", 0f);
    }

    static void SetTransitionClip(object toggle, string stateField, Type animType, AnimationClip clip, bool insertAtFront) {
        var toggleType = toggle.GetType();
        var stateType = FindType("VF.Model.State");
        var actionType = FindType("VF.Model.StateAction.Action");
        if (stateType == null || actionType == null) return;

        var state = toggleType.GetField(stateField, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(toggle);
        if (state == null) {
            state = Activator.CreateInstance(stateType);
            toggleType.GetField(stateField, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.SetValue(toggle, state);
        }

        var actionsField = stateType.GetField("actions", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        var actions = actionsField?.GetValue(state) as IList;
        if (actions == null) {
            actions = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(actionType));
            actionsField.SetValue(state, actions);
        }

        for (var i = actions.Count - 1; i >= 0; i--) {
            if (actions[i] != null && actions[i].GetType() == animType) actions.RemoveAt(i);
        }

        var action = MakeClipAction(animType, clip);
        if (insertAtFront) actions.Insert(0, action);
        else actions.Add(action);
    }

    static object MakeClipAction(Type animType, AnimationClip clip) {
        var action = Activator.CreateInstance(animType);
        var clipField = animType.GetField("clip", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        var guid = Activator.CreateInstance(clipField.FieldType);
        var path = AssetDatabase.GetAssetPath(clip);
        var g = AssetDatabase.AssetPathToGUID(path);
        SetField(guid, "objRef", clip);
        SetField(guid, "id", g + "|" + path);
        SetField(guid, "guid", g);
        SetField(guid, "fileID", 7400000L);
        SetField(guid, "version", 1);
        clipField.SetValue(action, guid);
        return action;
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

    static void EnsureHolder(GameObject avatar, AnimatorController controller) {
        var holder = avatar.transform.Cast<Transform>().FirstOrDefault(t => t.name == HolderName)?.gameObject;
        if (holder == null) {
            holder = new GameObject(HolderName);
            Undo.RegisterCreatedObjectUndo(holder, "Chest blend reset");
            holder.transform.SetParent(avatar.transform, false);
        }
        holder.transform.SetAsLastSibling();

        var vrcfuryType = FindType("VF.Model.VRCFury");
        var fullType = FindType("VF.Model.Feature.FullController");
        var entryType = FindType("VF.Model.Feature.FullController+ControllerEntry");
        var guidType = FindType("VF.Model.GuidController");
        if (vrcfuryType == null || fullType == null || entryType == null || guidType == null) return;

        var existing = holder.GetComponent(vrcfuryType);
        if (existing != null && !HasNullManagedReference(existing)) return;
        if (existing != null) Undo.DestroyObjectImmediate(existing);

        var vf = Undo.AddComponent(holder, vrcfuryType);
        var model = Activator.CreateInstance(fullType);
        var guid = Activator.CreateInstance(guidType);
        guidType.GetField("objRef", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.SetValue(guid, controller);
        var entry = Activator.CreateInstance(entryType);
        entryType.GetField("controller")?.SetValue(entry, guid);
        var typeField = entryType.GetField("type");
        if (typeField != null && typeField.FieldType.IsEnum)
            typeField.SetValue(entry, Enum.Parse(typeField.FieldType, "FX"));

        var controllers = fullType.GetField("controllers")?.GetValue(model) as IList;
        controllers?.Add(entry);
        var globals = fullType.GetField("globalParams")?.GetValue(model) as IList;
        globals?.Add(ShelterParam);
        globals?.Add(MendeParam);
        fullType.GetField("rootBindingsApplyToAvatar")?.SetValue(model, true);

        var so = new SerializedObject(vf);
        var content = so.FindProperty("content");
        content.managedReferenceValue = model;
        so.ApplyModifiedPropertiesWithoutUndo();
        if (HasNullManagedReference(vf)) {
            Debug.LogError("[ChestBlend] FullController invalido, removido de " + avatar.name);
            Undo.DestroyObjectImmediate(holder);
            return;
        }
        EditorUtility.SetDirty(vf);
        EditorSceneManager.MarkSceneDirty(avatar.scene);
    }

    static bool HasNullManagedReference(Component component) {
        var so = new SerializedObject(component);
        var prop = so.GetIterator();
        while (prop.Next(true)) {
            if (prop.propertyType == SerializedPropertyType.ManagedReference && prop.managedReferenceValue == null)
                return true;
        }
        return false;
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
