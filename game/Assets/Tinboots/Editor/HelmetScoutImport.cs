using System.Collections.Generic;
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

    // fbx take, clip name, loop, first frame, last frame (-1 = whole take), playback speed.
    // One take can be split into several clips (the jumps: airborne part + landing).
    static readonly (string fbx, string clip, bool loop, int first, int last, float speed)[] Clips =
    {
        ("Idle", "Idle", true, -1, -1, 1f), ("Walk", "Walk", true, -1, -1, 1f), ("Run", "Run", true, -1, -1, 1f),
        ("Turn", "Turn", false, 6, 40, 2.8f),            // stepping part of a 180° pivot; the controller does the rotating
        ("Brake", "Brake", false, 16, 34, 1.2f),         // running skid to a stop, facing forward (the pivot follows)
        ("JumpStand", "JumpStandAir", false, 25, 41, 1f),   // feet leave ~25, touch ~41; speed set from air time
        ("JumpStand", "JumpStandLand", false, 41, 54, 1.2f),// knees absorb the landing, then stand
        ("JumpRun", "JumpRunAir", false, 5, 29, 1f),         // stride leap: take-off ~5, front foot down ~30
        ("JumpRunLand", "JumpRunLand", false, 27, 59, 1.4f),// own take: touchdown ~27, deep absorb ~35, head back up and running by ~59
    };

    // animator states: name, clip, mirrored, speed parameter (empty = fixed speed).
    // Turn clips only fit one swing direction, so the other direction plays them mirrored.
    static readonly (string state, string clip, bool mirror, string speedParam)[] States =
    {
        ("Idle", "Idle", false, ""), ("Walk", "Walk", false, ""), ("Run", "Run", false, ""),
        ("TurnFromRight", "Turn", false, ""), ("TurnFromLeft", "Turn", true, ""),
        ("Brake", "Brake", false, ""),
        ("JumpStandAir", "JumpStandAir", false, "JumpSpeed"), ("JumpStandLand", "JumpStandLand", false, ""),
        ("JumpRunAir", "JumpRunAir", false, "JumpSpeed"), ("JumpRunLand", "JumpRunLand", false, ""),
    };

    [MenuItem("Tinboots/Import Helmet Scout")]
    public static void Run() => Import(Dir, "HelmetScout");

    /// <summary>
    /// Import a character and its clip FBXs (dir/name.fbx, dir/name@Take.fbx) with the shared clip table,
    /// and build dir/name.controller with the shared states. Any Meshy unity_humanoid character whose
    /// motions were applied on its own rig goes through here.
    /// </summary>
    public static void Import(string Dir, string character)
    {
        var mi = (ModelImporter)AssetImporter.GetAtPath($"{Dir}/{character}.fbx");
        mi.animationType = ModelImporterAnimationType.Human;
        mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        mi.materialImportMode = ModelImporterMaterialImportMode.None;
        mi.importAnimation = false;
        mi.SaveAndReimport();
        var avatar = AssetDatabase.LoadAllAssetsAtPath($"{Dir}/{character}.fbx").OfType<Avatar>().First();

        foreach (var fbx in Clips.Select(c => c.fbx).Distinct())
        {
            var path = $"{Dir}/{character}@{fbx}.fbx";
            var ci = (ModelImporter)AssetImporter.GetAtPath(path);
            ci.animationType = ModelImporterAnimationType.Human;
            ci.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
            ci.sourceAvatar = avatar;
            ci.materialImportMode = ModelImporterMaterialImportMode.None;
            ci.SaveAndReimport();
            var take = ci.defaultClipAnimations[0];
            var clips = new List<ModelImporterClipAnimation>();
            foreach (var (_, clip, loop, first, last, _) in Clips.Where(c => c.fbx == fbx))
            {
                var c = new ModelImporterClipAnimation
                {
                    takeName = take.takeName, name = clip, loopTime = loop,
                    firstFrame = first >= 0 ? first : take.firstFrame, lastFrame = last >= 0 ? last : take.lastFrame,
                };
                // Clips never move or turn the character; the controller does. Leaving root rotation and
                // XZ travel un-baked turns them into root motion, which PlayerController ignores, so the
                // body stays centred on the character and faces where it faces. Height stays in the pose
                // for locomotion (stride bob); jumps drop it because the physics already lifts the body.
                bool jump = clip.StartsWith("Jump");
                c.lockRootRotation = clip == "Idle";
                // Idle stands in place: keeping its small sway in the pose stops the feet sliding.
                c.lockRootPositionXZ = clip == "Idle";
                c.lockRootHeightY = !jump || clip.EndsWith("Land");
                c.keepOriginalPositionY = true;
                clips.Add(c);
            }
            ci.clipAnimations = clips.ToArray();
            ci.SaveAndReimport();
        }

        BuildController($"{Dir}/{character}.controller", Dir, character);
        Debug.Log($"{character} imported");
    }

    /// <summary>
    /// Build (or update in place) an animator controller with the shared states, taking the motions
    /// from clipDir/clipCharacter@Take.fbx. Humanoid clips retarget, so another character can borrow a
    /// clip set that was imported for a different rig.
    /// </summary>
    public static void BuildController(string cpath, string Dir, string character)
    {
        // update in place: scenes reference this asset, so it must keep its GUID
        var ac = AssetDatabase.LoadAssetAtPath<AnimatorController>(cpath) ?? AnimatorController.CreateAnimatorControllerAtPath(cpath);
        var sm = ac.layers[0].stateMachine;
        foreach (var old in sm.states.ToArray()) sm.RemoveState(old.state);
        if (!ac.parameters.Any(x => x.name == "JumpSpeed")) ac.AddParameter("JumpSpeed", AnimatorControllerParameterType.Float);
        foreach (var (name, clip, mirror, speedParam) in States)
        {
            var fbx = Clips.First(c => c.clip == clip).fbx;
            var motion = AssetDatabase.LoadAllAssetsAtPath($"{Dir}/{character}@{fbx}.fbx")
                .OfType<AnimationClip>().First(c => c.name == clip);
            var st = sm.AddState(name); st.motion = motion; st.mirror = mirror;
            st.speed = Clips.First(c => c.clip == clip).speed;
            if (speedParam != "") { st.speedParameter = speedParam; st.speedParameterActive = true; }
            if (name == "Idle") { sm.defaultState = st; st.iKOnFeet = true; }   // feet pinned while standing
        }
        AssetDatabase.SaveAssets();
    }
}
