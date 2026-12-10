using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>Builds the hybrid quarry stage: painted far planes, 3D Meshy floor and props, the Helmet Scout.</summary>
public static class QuarryStageSetup
{
    [MenuItem("Tinboots/Build Quarry Stage")]
    static void Menu() => Debug.Log(Run());

    const string Art = "Assets/Tinboots/AnimationStage";
    const string Props = Art + "/Props";
    const float Ppu = 180f;
    const float Fov = 30f;
    const float CenterY = 1.3333334f;

    public static string Run()
    {
        AssetDatabase.Refresh();
        var mats = ImportProps();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        float d = (1080f / Ppu / 2f) / Mathf.Tan(Fov * 0.5f * Mathf.Deg2Rad);

        var rig = new GameObject("Camera Rig").transform;
        rig.position = new Vector3(0f, CenterY, -d);
        var camGo = new GameObject("Main Camera"); camGo.tag = "MainCamera";
        camGo.transform.SetParent(rig, false);
        var cam = camGo.AddComponent<Camera>();
        cam.fieldOfView = Fov; cam.nearClipPlane = 0.1f; cam.farClipPlane = 500f;
        cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.35f, 0.55f, 0.85f);
        camGo.AddComponent<UniversalAdditionalCameraData>();

        // painted scenery stays 2D; the painted gameplay/foreground planes are kept, disabled, as reference
        var layers = new (string file, float z, int order, bool on)[] {
            ("01-Far-Background", 90f, -20, true), ("02-Near-Background", 20f, -10, true),
            ("03-Gameplay", 0f, 0, false), ("04-Near-Foreground", -2.5f, 10, false), ("05-Front-Foreground", -5.5f, 20, false) };
        var planes = new GameObject("Painted Planes").transform;
        foreach (var (file, z, order, on) in layers)
        {
            var go = new GameObject(file); go.transform.SetParent(planes, false);
            float s = (d + z) / d;
            go.transform.position = new Vector3(0f, CenterY, z);
            go.transform.localScale = Vector3.one * s;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{Art}/{file}.png"); sr.sortingOrder = order;
            go.SetActive(on);
        }

        // 3D gameplay floor: tiled ground blocks, top at y = 0, with support posts on the front face
        var world = new GameObject("3D World").transform;
        var floorRoot = new GameObject("Floor").transform; floorRoot.SetParent(world, false);
        const float blockW = 2.6f, spacing = 2.45f;
        float blockDepth = 0f, blockFront = 0f;
        for (int i = -6; i <= 6; i++)
        {
            var b = Place("GroundBlock", floorRoot, mats, widthTarget: blockW, yaw: (i & 1) == 0 ? 0f : 180f);
            var bounds = Bounds(b);
            b.transform.position += new Vector3(i * spacing - bounds.center.x, -bounds.max.y, -bounds.center.z);
            blockDepth = bounds.size.z; blockFront = -blockDepth / 2f;
        }
        for (int i = -6; i <= 6; i += 2)
        {
            var p = Place("WoodPost", floorRoot, mats, heightTarget: 1.75f);
            var bounds = Bounds(p);
            p.transform.position += new Vector3(i * spacing + spacing / 2f - bounds.center.x, -bounds.max.y + 0.02f, blockFront - bounds.extents.z * 0.3f - bounds.center.z);
        }
        var col = new GameObject("Floor Collider").AddComponent<BoxCollider>();
        col.transform.SetParent(floorRoot, false);
        col.size = new Vector3(spacing * 13f, 2f, blockDepth); col.center = new Vector3(0f, -1f, 0f);

        // set dressing in depth
        var dress = new GameObject("Set Dressing").transform; dress.SetParent(world, false);
        PlaceAt("SlateBoulder", dress, mats, new Vector3(-4.2f, 0f, 0.7f), 0.9f, 20f);
        PlaceAt("SlateBoulder", dress, mats, new Vector3(5.3f, 0f, 0.9f), 1.2f, -35f);
        PlaceAt("RockCluster", dress, mats, new Vector3(1.8f, 0f, 0.8f), 1.1f, 160f);
        PlaceAt("RustyPipe", dress, mats, new Vector3(-3.6f, -1.45f, blockFront - 0.45f), 2.4f, 0f);
        PlaceAt("RustyPipe", dress, mats, new Vector3(4.8f, -1.45f, blockFront - 0.45f), 2.4f, 180f);
        PlaceAt("RockCluster", dress, mats, new Vector3(-1.6f, -0.62f, -4.4f), 1.7f, 10f);
        PlaceAt("RockCluster", dress, mats, new Vector3(3.4f, -0.7f, -4.6f), 1.5f, 200f);

        // light
        var sun = new GameObject("Sun").AddComponent<Light>();
        sun.type = LightType.Directional; sun.intensity = 1.4f; sun.color = new Color(1f, 0.9f, 0.76f);
        sun.shadows = LightShadows.Soft; sun.transform.rotation = Quaternion.Euler(40f, -35f, 0f);   // from the upper right, toward the scene
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.6f, 0.68f, 0.85f);
        RenderSettings.ambientEquatorColor = new Color(0.62f, 0.52f, 0.42f);
        RenderSettings.ambientGroundColor = new Color(0.35f, 0.27f, 0.2f);

        // character
        var model = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Tinboots/Characters/HelmetScout/HelmetScout.fbx");
        var scout = (GameObject)PrefabUtility.InstantiatePrefab(model);
        scout.name = "HelmetScout";
        scout.transform.position = new Vector3(0f, 0f, -0.3f);
        scout.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
        var smat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Tinboots/Characters/HelmetScout/HelmetScout.mat");
        foreach (var r in scout.GetComponentsInChildren<SkinnedMeshRenderer>()) r.sharedMaterial = smat;
        var anim = scout.GetComponent<Animator>() ?? scout.AddComponent<Animator>();
        anim.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/Tinboots/Characters/HelmetScout/HelmetScout.controller");
        anim.applyRootMotion = false;

        var driverType = System.Type.GetType("Tinboots.AnimationStage.StageWalkTest, Assembly-CSharp");
        var driver = new GameObject("Walk Test").AddComponent(driverType);
        var so = new SerializedObject(driver);
        so.FindProperty("character").objectReferenceValue = scout.transform;
        so.FindProperty("cameraRig").objectReferenceValue = rig;
        so.FindProperty("range").floatValue = 8f;
        so.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.SaveScene(scene, "Assets/Tinboots/Scenes/QuarryStage.unity");
        return $"camera distance {d:0.00}, block depth {blockDepth:0.00}";
    }

    static Dictionary<string, Material> ImportProps()
    {
        var mats = new Dictionary<string, Material>();
        foreach (var name in new[] { "GroundBlock", "WoodPost", "SlateBoulder", "RockCluster", "RustyPipe" })
        {
            var mi = (ModelImporter)AssetImporter.GetAtPath($"{Props}/{name}.fbx");
            mi.materialImportMode = ModelImporterMaterialImportMode.None;
            mi.importAnimation = false; mi.animationType = ModelImporterAnimationType.None;
            mi.SaveAndReimport();
            var ti = (TextureImporter)AssetImporter.GetAtPath($"{Props}/{name}_BaseColor.png");
            ti.maxTextureSize = 2048; ti.SaveAndReimport();
            var path = $"{Props}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{Props}/{name}_BaseColor.png"));
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", 0.05f); m.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(m);
            mats[name] = m;
        }
        AssetDatabase.SaveAssets();
        return mats;
    }

    static GameObject Place(string name, Transform parent, Dictionary<string, Material> mats, float widthTarget = 0f, float heightTarget = 0f, float yaw = 0f)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{Props}/{name}.fbx"), parent);
        foreach (var r in go.GetComponentsInChildren<MeshRenderer>()) r.sharedMaterial = mats[name];
        go.transform.rotation = Quaternion.Euler(0f, yaw, 0f) * go.transform.rotation;   // keep the import axis fix
        var b = Bounds(go);
        float s = widthTarget > 0f ? widthTarget / b.size.x : heightTarget / b.size.y;
        go.transform.localScale *= s;
        return go;
    }

    static void PlaceAt(string name, Transform parent, Dictionary<string, Material> mats, Vector3 baseCenter, float width, float yaw)
    {
        var go = Place(name, parent, mats, widthTarget: width, yaw: yaw);
        var b = Bounds(go);
        go.transform.position += baseCenter - new Vector3(b.center.x, b.min.y, b.center.z);
    }

    static Bounds Bounds(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>();
        var b = rs[0].bounds; foreach (var r in rs.Skip(1)) b.Encapsulate(r.bounds);
        return b;
    }
}
