using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// Import settings for the Helmet Scout (Meshy rig, Unity humanoid skeleton) and its animator.
/// Every clip FBX keeps the character's hierarchy, so all of them share the character's avatar.
/// </summary>
public static class HelmetScoutImport
{
    const string Dir = "Assets/Tinboots/Characters/HelmetScout";

    // clip, loop, first frame, last frame (-1 = whole take), playback speed in the animator
    static readonly (string clip, bool loop, int first, int last, float speed)[] Clips =
    {
        ("Idle", true, -1, -1, 1f), ("Walk", true, -1, -1, 1f), ("Run", true, -1, -1, 1f),
        ("Jump", false, 8, 50, 1.25f),
        ("Turn", false, -1, -1, 1.6f),   // 180° pivot in place (Meshy text-to-motion); its root rotation turns the character
    };

    // animator states: name, clip, mirrored. One pivot clip serves both directions.
    static readonly (string state, string clip, bool mirror)[] States =
    {
        ("Idle", "Idle", false), ("Walk", "Walk", false), ("Run", "Run", false), ("Jump", "Jump", false),
        ("TurnFromRight", "Turn", false), ("TurnFromLeft", "Turn", true),
    };

    [MenuItem("Tinboots/Import Helmet Scout")]
    public static void Run()
    {
        var mi = (ModelImporter)AssetImporter.GetAtPath($"{Dir}/HelmetScout.fbx");
        mi.animationType = ModelImporterAnimationType.Human;
        mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        mi.materialImportMode = ModelImporterMaterialImportMode.None;
        mi.importAnimation = false;
        mi.SaveAndReimport();
        var avatar = AssetDatabase.LoadAllAssetsAtPath($"{Dir}/HelmetScout.fbx").OfType<Avatar>().First();

        foreach (var (clip, loop, first, last, _) in Clips)
        {
            var path = $"{Dir}/HelmetScout@{clip}.fbx";
            var ci = (ModelImporter)AssetImporter.GetAtPath(path);
            ci.animationType = ModelImporterAnimationType.Human;
            ci.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
            ci.sourceAvatar = avatar;
            ci.materialImportMode = ModelImporterMaterialImportMode.None;
            ci.SaveAndReimport();
            var takes = ci.defaultClipAnimations;
            foreach (var c in takes)
            {
                c.name = clip;
                c.loopTime = loop;
                if (first >= 0) { c.firstFrame = first; c.lastFrame = last; }
                c.lockRootRotation = clip != "Turn";   // the turn keeps its rotation as root motion
                c.lockRootHeightY = c.lockRootPositionXZ = true;
                c.keepOriginalOrientation = c.keepOriginalPositionY = true;
                c.keepOriginalPositionXZ = false;   // centre the body on the character, so turning pivots in place
            }
            ci.clipAnimations = takes;
            ci.SaveAndReimport();
        }

        var cpath = $"{Dir}/HelmetScout.controller";
        // update in place: scenes reference this asset, so it must keep its GUID
        var ac = AssetDatabase.LoadAssetAtPath<AnimatorController>(cpath) ?? AnimatorController.CreateAnimatorControllerAtPath(cpath);
        var sm = ac.layers[0].stateMachine;
        foreach (var old in sm.states.ToArray()) sm.RemoveState(old.state);
        foreach (var (name, clip, mirror) in States)
        {
            var motion = AssetDatabase.LoadAllAssetsAtPath($"{Dir}/HelmetScout@{clip}.fbx")
                .OfType<AnimationClip>().First(c => !c.name.StartsWith("__preview__"));
            var st = sm.AddState(name); st.motion = motion; st.mirror = mirror;
            st.speed = Clips.First(c => c.clip == clip).speed;
            if (name == "Idle") sm.defaultState = st;
        }
        AssetDatabase.SaveAssets();
        Debug.Log("Helmet Scout imported");
    }
}
