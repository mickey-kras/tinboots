using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// The playable character for every scene builder. The Little Miner (Meshy, humanoid rig) is the
/// main character; he has the Helmet Scout's motions generated on his own rig (same clip table) and is
/// scaled to the Scout's height so controllers, colliders and cameras stay tuned. Falls back to
/// the Scout when the miner is not imported.
/// </summary>
public static class PlayerCharacter
{
    const string MinerDir = "Assets/Tinboots/Characters/LittleMiner";
    const string ScoutDir = "Assets/Tinboots/Characters/HelmetScout";

    const string GunmanDir = "Assets/Tinboots/Characters/Gunman";

    public static bool HasMiner => File.Exists($"{MinerDir}/LittleMiner.fbx");
    public static bool HasGunman => File.Exists($"{GunmanDir}/Gunman.fbx");

    /// <summary>
    /// The noir Gunman (Meshy, unity_humanoid rig). He has no clips of his own yet: his controller
    /// borrows the Little Miner's humanoid clips, retargeted through the avatar.
    /// </summary>
    [MenuItem("Tinboots/Import Gunman")]
    public static void ImportGunman()
    {
        if (HasMiner) ImportMiner();                                     // makes sure the borrowed clips are imported
        var mi = (ModelImporter)AssetImporter.GetAtPath($"{GunmanDir}/Gunman.fbx");
        mi.animationType = ModelImporterAnimationType.Human;
        mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        mi.materialImportMode = ModelImporterMaterialImportMode.None;
        mi.importAnimation = false;
        mi.SaveAndReimport();
        HelmetScoutImport.BuildController($"{GunmanDir}/Gunman.controller", HasMiner ? MinerDir : ScoutDir, HasMiner ? "LittleMiner" : "HelmetScout");
        AssetDatabase.SaveAssets();
    }

    /// <summary>Instantiate the Gunman at real height (~1.85 m) with his animator; no controller components.</summary>
    public static GameObject SpawnGunman(Vector3 at, Quaternion rot, float height = 1.85f)
    {
        ImportGunman();
        var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{GunmanDir}/Gunman.fbx"));
        go.name = "Gunman";
        go.transform.SetPositionAndRotation(at, rot);
        go.transform.localScale *= height / Height(go);
        var anim = go.GetComponent<Animator>() ?? go.AddComponent<Animator>();
        anim.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>($"{GunmanDir}/Gunman.controller");
        anim.applyRootMotion = false;
        return go;
    }

    [MenuItem("Tinboots/Import Little Miner")]
    public static void ImportMiner()
    {
        // his own clips: the Scout's motions applied on the miner's rig, so no cross-rig retargeting
        HelmetScoutImport.Import(MinerDir, "LittleMiner");
        var ti = (TextureImporter)AssetImporter.GetAtPath($"{MinerDir}/LittleMiner_BaseColor.png");
        if (ti != null) { ti.maxTextureSize = 2048; ti.SaveAndReimport(); }
        var m = AssetDatabase.LoadAssetAtPath<Material>($"{MinerDir}/LittleMiner.mat");
        if (m == null) { m = new Material(Shader.Find("Tinboots/PaintedLit")); AssetDatabase.CreateAsset(m, $"{MinerDir}/LittleMiner.mat"); }
        m.shader = Shader.Find("Tinboots/PaintedLit");
        m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{MinerDir}/LittleMiner_BaseColor.png"));
        m.SetFloat("_OutlineWidth", 0.0009f); m.SetFloat("_Softness", 0.35f);
        EditorUtility.SetDirty(m); AssetDatabase.SaveAssets();
    }

    /// <summary>Instantiate the player model with material and animator; no controller components.</summary>
    public static GameObject Spawn(Vector3 at, Quaternion rot)
    {
        bool miner = HasMiner;
        if (miner) ImportMiner();
        string dir = miner ? MinerDir : ScoutDir, name = miner ? "LittleMiner" : "HelmetScout";
        var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{dir}/{name}.fbx"));
        go.name = name;
        go.transform.SetPositionAndRotation(at, rot);
        var mat = AssetDatabase.LoadAssetAtPath<Material>($"{dir}/{name}.mat");
        foreach (var r in go.GetComponentsInChildren<SkinnedMeshRenderer>()) r.sharedMaterial = mat;
        if (miner) go.transform.localScale *= ScoutHeight() / Height(go);
        var anim = go.GetComponent<Animator>() ?? go.AddComponent<Animator>();
        anim.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>($"{dir}/{name}.controller");
        anim.applyRootMotion = false;
        return go;
    }

    static float Height(GameObject go) => go.GetComponentsInChildren<SkinnedMeshRenderer>().Max(r => r.bounds.size.y);

    static float ScoutHeight()
    {
        var s = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{ScoutDir}/HelmetScout.fbx"));
        float h = Height(s);
        Object.DestroyImmediate(s);
        return h;
    }
}
