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
/// Body_Base outfit blendshapes per outfit family; Off resets all managed shapes to 0.
/// </summary>
[InitializeOnLoad]
static class ChestBlendValueFix {
    static readonly (string shape, float onValue)[] MendeStyleShapes = {
        ("Chest_01_OFF", 35f),
        ("Chest_02_OFF", 70f),
        ("Shoulder_OFF_left", 100f),
        ("Shoulder_OFF_right", 100f),
        ("Upper_arm_OFF_left", 100f),
        ("Upper_arm_OFF_right", 100f),
    };

    /// <summary>Shelter — same chest as Mendacasual; lighter upper-arm hide.</summary>
    static readonly (string shape, float onValue)[] ShelterStyleShapes = {
        ("Chest_01_OFF", 35f),
        ("Chest_02_OFF", 70f),
        ("Shoulder_OFF_left", 100f),
        ("Shoulder_OFF_right", 100f),
        ("Upper_arm_OFF_left", 15f),
        ("Upper_arm_OFF_right", 15f),
        ("Elbow_OFF_left", 0f),
        ("Elbow_OFF_right", 0f),
        ("Lower_arm_OFF_left", 0f),
        ("Lower_arm_OFF_right", 0f),
        ("Wrist_OFF_left", 0f),
        ("Wrist_OFF_right", 0f),
        ("Hand_OFF_left", 0f),
        ("Hand_OFF_right", 0f),
        ("Neck_OFF", 0f),
    };

    static HashSet<string> AllManagedShapeNames => _allNames ??= BuildAllNames();
    static HashSet<string> _allNames;

    static HashSet<string> BuildAllNames() {
        var set = new HashSet<string>();
        foreach (var (shape, _) in MendeStyleShapes) set.Add(shape);
        foreach (var (shape, _) in ShelterStyleShapes) set.Add(shape);
        return set;
    }

    const string Dir = "Assets/AVATAR PRINCIPAL/Animations";
    const string ZeroClipPath = Dir + "/Chest_01_OFF_0.anim";
    const string MendeOnClipPath = Dir + "/Chest_01_OFF_30.anim";
    const string ShelterOnClipPath = Dir + "/Body_Base_Shelter_On.anim";
    const string ControllerPath = Dir + "/Chest_01_OFF.controller";
    const string HolderName = "ChestBlendReset";
    const string ShelterParam = "ChestShelter";
    const string MendeParam = "ChestMende";
    const string NatalRenaParam = "NatalRena";
    const string NatalNatalinaParam = "NatalNatalina";
    const string NatalWearParam = "NatalWear";
    const string ExclusiveV1 = "V1";
    const string DefaultOutfit = "Roupas/ShadowLynx/On";
    const string NatalOnMenu = "Roupas/Natal/On";

    static readonly string[] GlobalParams = {
        ShelterParam, MendeParam, NatalWearParam, NatalRenaParam, NatalNatalinaParam,
    };

    static readonly HashSet<string> BlendClipGuids = new HashSet<string> {
        "683259a63e204f64fac31ee498ec9513",
        "af11c64805ba35b40b77a19c7e0c7287",
        "afdd799188cedf242bd790435ac0b58b",
    };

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
            var zero = EnsureClip(ZeroClipPath, "Chest_01_OFF_0", null);
            var mendeOn = EnsureClip(MendeOnClipPath, "Chest_01_OFF_30", MendeStyleShapes);
            var shelterOn = EnsureClip(ShelterOnClipPath, "Body_Base_Shelter_On", ShelterStyleShapes);
            var controller = EnsureController(zero, shelterOn, mendeOn);
            var scene = EditorSceneManager.GetActiveScene();
            if (!scene.IsValid() || !scene.isLoaded) return;
            foreach (var root in scene.GetRootGameObjects()) {
                if (!IsMamehinataAvatarRoot(root)) continue;
                PatchOutfitToggles(root, zero, shelterOn, mendeOn);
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
                foreach (var shape in AllManagedShapeNames) {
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

    static AnimationClip EnsureClip(string path, string clipName, (string shape, float onValue)[] profile) {
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        if (clip == null) {
            clip = new AnimationClip { name = clipName };
            AssetDatabase.CreateAsset(clip, path);
        }
        foreach (var binding in AnimationUtility.GetCurveBindings(clip)) {
            if (binding.path != "Body_Base" || !binding.propertyName.StartsWith("blendShape.")) continue;
            var shape = binding.propertyName.Substring("blendShape.".Length);
            if (profile == null) {
                if (AllManagedShapeNames.Contains(shape))
                    AnimationUtility.SetEditorCurve(clip, binding, null);
                continue;
            }
            if (!profile.Any(p => p.shape == shape))
                AnimationUtility.SetEditorCurve(clip, binding, null);
        }
        var shapesToWrite = profile == null
            ? AllManagedShapeNames.Select(s => (s, 0f)).ToArray()
            : profile;
        foreach (var (shape, onValue) in shapesToWrite) {
            var binding = EditorCurveBinding.FloatCurve("Body_Base", typeof(SkinnedMeshRenderer), "blendShape." + shape);
            AnimationUtility.SetEditorCurve(clip, binding, AnimationCurve.Constant(0f, 1f / 60f, onValue));
        }
        EditorUtility.SetDirty(clip);
        return clip;
    }

    static AnimatorController EnsureController(AnimationClip zero, AnimationClip shelterOn, AnimationClip mendeOn) {
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (controller == null) controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);

        controller.parameters = GlobalParams.Select(p => new AnimatorControllerParameter {
            name = p,
            type = AnimatorControllerParameterType.Bool,
        }).ToArray();

        var layers = controller.layers;
        layers[0].defaultWeight = 1f;
        controller.layers = layers;

        var machine = controller.layers[0].stateMachine;
        for (var i = machine.states.Length - 1; i >= 0; i--) machine.RemoveState(machine.states[i].state);
        for (var i = machine.anyStateTransitions.Length - 1; i >= 0; i--) machine.RemoveAnyStateTransition(machine.anyStateTransitions[i]);

        var off = machine.AddState("Off");
        off.motion = zero;
        off.writeDefaultValues = false;
        var shelter = machine.AddState("Shelter");
        shelter.motion = shelterOn;
        shelter.writeDefaultValues = false;
        var mende = machine.AddState("Mende");
        mende.motion = mendeOn;
        mende.writeDefaultValues = false;
        machine.defaultState = off;

        AddAny(machine, shelter, ShelterParam, true);
        AddAnyMende(machine, mende, MendeParam);
        AddAnyNatal(machine, mende, NatalRenaParam);
        AddAnyNatal(machine, mende, NatalNatalinaParam);

        AddOffWhenNatalIdle(machine, off, true);
        AddOffWhenNatalIdle(machine, off, false);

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

    static void AddAnyMende(AnimatorStateMachine machine, AnimatorState mende, string param) {
        var transition = machine.AddAnyStateTransition(mende);
        transition.hasExitTime = false;
        transition.duration = 0f;
        transition.canTransitionToSelf = false;
        transition.AddCondition(AnimatorConditionMode.If, 0f, param);
        transition.AddCondition(AnimatorConditionMode.IfNot, 0f, ShelterParam);
    }

    static void AddAnyNatal(AnimatorStateMachine machine, AnimatorState mende, string natalParam) {
        var transition = machine.AddAnyStateTransition(mende);
        transition.hasExitTime = false;
        transition.duration = 0f;
        transition.canTransitionToSelf = false;
        transition.AddCondition(AnimatorConditionMode.If, 0f, NatalWearParam);
        transition.AddCondition(AnimatorConditionMode.If, 0f, natalParam);
        transition.AddCondition(AnimatorConditionMode.IfNot, 0f, ShelterParam);
        transition.AddCondition(AnimatorConditionMode.IfNot, 0f, MendeParam);
    }

    static void AddOffWhenNatalIdle(AnimatorStateMachine machine, AnimatorState off, bool natalWearOff) {
        var back = machine.AddAnyStateTransition(off);
        back.hasExitTime = false;
        back.duration = 0f;
        back.canTransitionToSelf = false;
        back.AddCondition(AnimatorConditionMode.IfNot, 0f, ShelterParam);
        back.AddCondition(AnimatorConditionMode.IfNot, 0f, MendeParam);
        if (natalWearOff) {
            back.AddCondition(AnimatorConditionMode.IfNot, 0f, NatalWearParam);
        } else {
            back.AddCondition(AnimatorConditionMode.IfNot, 0f, NatalRenaParam);
            back.AddCondition(AnimatorConditionMode.IfNot, 0f, NatalNatalinaParam);
        }
    }

    static bool IsMamehinataAvatarRoot(GameObject root) {
        if (!root.name.Contains("Mamehinata")) return false;
        if (root.GetComponent("VRCAvatarDescriptor") != null) return true;
        if (root.GetComponent<Animator>() != null) return true;
        return root.GetComponentsInChildren<Component>(true).Any(c => c != null && c.GetType().Name == "VRCAvatarDescriptor");
    }

    static void PatchOutfitToggles(GameObject avatar, AnimationClip zeroClip, AnimationClip shelterOn, AnimationClip mendeOn) {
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
            var menuName = menu.stringValue;

            OutfitBlendProfile? profile = null;
            if (menuName == "Roupas/Shelter/On") profile = OutfitBlendProfile.Shelter;
            else if (menuName == "Roupas/SuperMands") profile = OutfitBlendProfile.Mende;
            else if (menuName == "Roupas/Natal/Rena" || menuName == "Roupas/Natal/Natalina")
                profile = OutfitBlendProfile.Mende;

            StripManagedBlendShapeActions(content);
            EnforceOutfitDefaults(content, menuName, isV1);

            if (profile != null) {
                var outfitProfile = profile.Value;
                EnsureGlobalDrive(content, outfitProfile);
                var toggleObj = content.managedReferenceValue;
                var onClip = outfitProfile == OutfitBlendProfile.Shelter ? shelterOn : mendeOn;
                ConfigureOutfitTransitions(toggleObj, zeroClip, onClip);
                content.managedReferenceValue = toggleObj;
            } else if (menuName == NatalOnMenu) {
                var toggleObj = content.managedReferenceValue;
                ClearV1OutfitSwitchDelay(toggleObj);
                ConfigureNatalOnTransitions(toggleObj, zeroClip);
                content.managedReferenceValue = toggleObj;
            } else if (isV1) {
                var toggleObj = content.managedReferenceValue;
                ClearV1OutfitSwitchDelay(toggleObj);
                ConfigureNormalOutfitTransitions(toggleObj, zeroClip);
                content.managedReferenceValue = toggleObj;
            } else {
                var toggleObj = content.managedReferenceValue;
                StripChestBlendTransitions(toggleObj);
                content.managedReferenceValue = toggleObj;
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(component);
        }
    }

    static void EnforceOutfitDefaults(SerializedProperty toggleContent, string menuName, bool isV1) {
        var defaultOn = toggleContent.FindPropertyRelative("defaultOn");
        var exclusiveOff = toggleContent.FindPropertyRelative("exclusiveOffState");
        if (menuName == DefaultOutfit) {
            if (defaultOn != null) defaultOn.boolValue = true;
            if (exclusiveOff != null) exclusiveOff.boolValue = true;
            return;
        }
        if (isV1 && exclusiveOff != null) exclusiveOff.boolValue = false;
        if (menuName == "Roupas/Shelter/On" || menuName == "Roupas/SuperMands" || menuName == NatalOnMenu
            || menuName == "Roupas/Natal/Rena" || menuName == "Roupas/Natal/Natalina") {
            if (defaultOn != null) defaultOn.boolValue = false;
        }
    }

    enum OutfitBlendProfile { Shelter, Mende }

    static void EnsureGlobalDrive(SerializedProperty toggleContent, OutfitBlendProfile profile) {
        string param = null;
        var menu = toggleContent.FindPropertyRelative("name")?.stringValue;
        if (profile == OutfitBlendProfile.Shelter) param = ShelterParam;
        else if (menu == "Roupas/SuperMands") param = MendeParam;
        else if (menu == "Roupas/Natal/Rena") param = NatalRenaParam;
        else if (menu == "Roupas/Natal/Natalina") param = NatalNatalinaParam;

        if (param == null) return;
        var drive = toggleContent.FindPropertyRelative("enableDriveGlobalParam");
        var driveName = toggleContent.FindPropertyRelative("driveGlobalParam");
        if (drive != null && !drive.boolValue) drive.boolValue = true;
        if (driveName != null && driveName.stringValue != param) driveName.stringValue = param;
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
            if (shape == null || !AllManagedShapeNames.Contains(shape.stringValue)) continue;
            actions.DeleteArrayElementAtIndex(i);
            if (i < actions.arraySize && actions.GetArrayElementAtIndex(i).managedReferenceValue == null)
                actions.DeleteArrayElementAtIndex(i);
        }
    }

    static void ConfigureOutfitTransitions(object toggle, AnimationClip zeroClip, AnimationClip onClip) {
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

    static void ConfigureNatalOnTransitions(object toggle, AnimationClip zeroClip) {
        SetField(toggle, "hasTransition", true);
        SetField(toggle, "simpleOutTransition", true);
        SetField(toggle, "expandIntoTransition", true);
        SetField(toggle, "transitionTimeOut", 0f);
        SetField(toggle, "transitionTimeIn", 0f);
        var animType = FindType("VF.Model.StateAction.AnimationClipAction");
        if (animType == null) return;
        StripChestBlendTransitions(toggle);
        SetTransitionClip(toggle, "transitionStateOut", animType, zeroClip, insertAtFront: true);
    }

    static void ConfigureNormalOutfitTransitions(object toggle, AnimationClip zeroClip) {
        SetField(toggle, "hasTransition", true);
        SetField(toggle, "simpleOutTransition", true);
        SetField(toggle, "expandIntoTransition", true);
        SetField(toggle, "transitionTimeOut", 0f);
        SetField(toggle, "transitionTimeIn", 0f);
        var animType = FindType("VF.Model.StateAction.AnimationClipAction");
        if (animType == null) return;
        SetTransitionClip(toggle, "transitionStateIn", animType, zeroClip, insertAtFront: true);
        SetTransitionClip(toggle, "transitionStateOut", animType, zeroClip, insertAtFront: true);
    }

    static void StripChestBlendTransitions(object toggle) {
        StripChestBlendFromState(toggle, "transitionStateIn");
        StripChestBlendFromState(toggle, "transitionStateOut");
        StripChestBlendFromState(toggle, "localTransitionStateIn");
        StripChestBlendFromState(toggle, "localTransitionStateOut");
    }

    static void StripChestBlendFromState(object toggle, string stateField) {
        var toggleType = toggle.GetType();
        var state = toggleType.GetField(stateField, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(toggle);
        if (state == null) return;
        var actionsField = state.GetType().GetField("actions", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        var actions = actionsField?.GetValue(state) as IList;
        if (actions == null) return;
        var animType = FindType("VF.Model.StateAction.AnimationClipAction");
        for (var i = actions.Count - 1; i >= 0; i--) {
            if (actions[i] == null || animType == null || actions[i].GetType() != animType) continue;
            if (IsChestBlendClipAction(actions[i])) actions.RemoveAt(i);
        }
    }

    static bool IsChestBlendClipAction(object action) {
        var clipField = action.GetType().GetField("clip", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        var guidObj = clipField?.GetValue(action);
        if (guidObj == null) return false;
        var guid = guidObj.GetType().GetField("guid", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(guidObj) as string;
        if (!string.IsNullOrEmpty(guid) && BlendClipGuids.Contains(guid)) return true;
        var id = guidObj.GetType().GetField("id", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(guidObj) as string;
        return id != null && (id.Contains("Chest_01_OFF") || id.Contains("Body_Base_Shelter_On"));
    }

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
            if (actions[i] != null && actions[i].GetType() == animType && IsChestBlendClipAction(actions[i]))
                actions.RemoveAt(i);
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
        if (existing != null) {
            if (HasNullManagedReference(existing)) {
                Undo.DestroyObjectImmediate(existing);
            } else {
                RefreshFullController(existing, fullType, guidType, entryType, controller);
                EditorSceneManager.MarkSceneDirty(avatar.scene);
                return;
            }
        }

        var vf = Undo.AddComponent(holder, vrcfuryType);
        var model = Activator.CreateInstance(fullType);
        AttachControllerToModel(model, fullType, entryType, guidType, controller);

        var so = new SerializedObject(vf);
        so.FindProperty("content").managedReferenceValue = model;
        so.ApplyModifiedPropertiesWithoutUndo();
        if (HasNullManagedReference(vf)) {
            Debug.LogError("[ChestBlend] FullController invalido, removido de " + avatar.name);
            Undo.DestroyObjectImmediate(holder);
            return;
        }
        EditorUtility.SetDirty(vf);
        EditorSceneManager.MarkSceneDirty(avatar.scene);
    }

    static void RefreshFullController(Component vf, Type fullType, Type guidType, Type entryType, AnimatorController controller) {
        var so = new SerializedObject(vf);
        var content = so.FindProperty("content");
        if (content?.managedReferenceValue == null || content.managedReferenceValue.GetType() != fullType) {
            var model = Activator.CreateInstance(fullType);
            AttachControllerToModel(model, fullType, entryType, guidType, controller);
            content.managedReferenceValue = model;
        } else {
            AttachControllerToModel(content.managedReferenceValue, fullType, entryType, guidType, controller);
        }
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(vf);
    }

    static void AttachControllerToModel(object model, Type fullType, Type entryType, Type guidType, AnimatorController controller) {
        var controllersField = fullType.GetField("controllers");
        var controllers = controllersField?.GetValue(model) as IList;
        if (controllers == null) return;
        controllers.Clear();

        var guid = Activator.CreateInstance(guidType);
        guidType.GetField("objRef", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.SetValue(guid, controller);
        var entry = Activator.CreateInstance(entryType);
        entryType.GetField("controller")?.SetValue(entry, guid);
        var typeField = entryType.GetField("type");
        if (typeField != null && typeField.FieldType.IsEnum)
            typeField.SetValue(entry, Enum.Parse(typeField.FieldType, "FX"));
        controllers.Add(entry);

        var globals = fullType.GetField("globalParams")?.GetValue(model) as IList;
        if (globals != null) {
            globals.Clear();
            foreach (var p in GlobalParams) globals.Add(p);
        }
        fullType.GetField("rootBindingsApplyToAvatar")?.SetValue(model, true);
        fullType.GetField("overwriteLocomotion")?.SetValue(model, false);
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