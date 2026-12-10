using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Builds the hybrid quarry stage: the two far painted planes stay 2D, everything from the gameplay
/// floor toward the camera is 3D (Meshy models with the painterly shader), the Helmet Scout is
/// player-controlled, and depth of field blurs what sits close to the camera like the painting does.
/// </summary>
public static class QuarryStageSetup
{
    [MenuItem("Tinboots/Build Quarry Stage")]
    static void Menu() => Debug.Log(Run());

    const string Art = "Assets/Tinboots/AnimationStage";
    const string Props = Art + "/Props";
    const float Ppu = 180f;
    const float Fov = 30f;
    const float CenterY = 1.3333334f;
    const float TerraceTop = -1.0f;    // lower ledge in front of the cliff, for the near props

    static readonly string[] PropNames = { "GroundBlock", "GroundBlockB", "GroundBlockC", "WoodPost", "SlateBoulder", "RockCluster", "RustyPipe" };

    public static string Run()
    {
        AssetDatabase.Refresh();
        var mats = ImportProps();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        float d = (1080f / Ppu / 2f) / Mathf.Tan(Fov * 0.5f * Mathf.Deg2Rad);
        var rng = new System.Random(7);

        // camera
        var rig = new GameObject("Camera Rig").transform;
        rig.position = new Vector3(0f, CenterY, -d);
        var camGo = new GameObject("Main Camera"); camGo.tag = "MainCamera";
        camGo.transform.SetParent(rig, false);
        var cam = camGo.AddComponent<Camera>();
        cam.fieldOfView = Fov; cam.nearClipPlane = 0.1f; cam.farClipPlane = 500f;
        cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.35f, 0.55f, 0.85f);
        var camData = camGo.AddComponent<UniversalAdditionalCameraData>();
        camData.renderPostProcessing = true;
        camData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        camData.antialiasingQuality = AntialiasingQuality.High;
        cam.allowMSAA = true;

        // painted scenery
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

        var world = new GameObject("3D World").transform;

        // gameplay floor: overlapping ground blocks of three kinds, top at y = 0; overlap hides the seams
        var floorRoot = new GameObject("Floor").transform; floorRoot.SetParent(world, false);
        const float blockW = 2.7f, spacing = 2.15f;
        string[] kinds = { "GroundBlock", "GroundBlockB", "GroundBlockC" };
        float blockDepth = 0f;
        for (int i = -8; i <= 8; i++)
        {
            string kind = kinds[(i + 99) % 3 == 1 ? 1 : (i + 99) % 3 == 2 ? 2 : 0];
            float yaw = rng.Next(2) == 0 ? 0f : 180f;
            var b = Place(kind, floorRoot, mats, widthTarget: blockW * (0.97f + (float)rng.NextDouble() * 0.08f), yaw: yaw);
            var bounds = Bounds(b);
            float zJitter = ((float)rng.NextDouble() - 0.5f) * 0.12f;
            b.transform.position += new Vector3(i * spacing - bounds.center.x, -bounds.max.y - (float)rng.NextDouble() * 0.03f, zJitter - bounds.center.z);
            blockDepth = Mathf.Max(blockDepth, bounds.size.z);
        }
        float blockFront = -blockDepth / 2f;
        for (int i = -8; i <= 8; i += 3)
        {
            var p = Place("WoodPost", floorRoot, mats, heightTarget: 1.8f);
            var bounds = Bounds(p);
            p.transform.position += new Vector3(i * spacing + spacing / 2f - bounds.center.x, -bounds.max.y + 0.03f, blockFront - bounds.center.z + bounds.extents.z * 0.4f);
        }
        var col = new GameObject("Floor Collider").AddComponent<BoxCollider>();
        col.transform.SetParent(floorRoot, false);
        col.size = new Vector3(spacing * 17f, 2f, blockDepth); col.center = new Vector3(0f, -1f, 0f);

        // lower terrace in front of the cliff: the near props stand on it
        var terrace = new GameObject("Terrace").transform; terrace.SetParent(world, false);
        foreach (float rowZ in new[] { blockFront - 1.2f, blockFront - 3.4f })
            for (int i = -6; i <= 6; i++)
            {
                var b = Place(kinds[(i + 99) % 3], terrace, mats, widthTarget: blockW, yaw: rng.Next(2) * 180f);
                var bounds = Bounds(b);
                b.transform.position += new Vector3(i * spacing + 0.9f - bounds.center.x, TerraceTop - bounds.max.y, rowZ - bounds.center.z);
            }

        // set dressing; each sits a little into what it stands on
        var dress = new GameObject("Set Dressing").transform; dress.SetParent(world, false);
        PlaceAt("SlateBoulder", dress, mats, new Vector3(-4.2f, 0f, 0.7f), 0.9f, 20f);
        PlaceAt("SlateBoulder", dress, mats, new Vector3(5.3f, 0f, 0.9f), 1.2f, -35f);
        PlaceAt("RockCluster", dress, mats, new Vector3(1.8f, 0f, 0.8f), 1.1f, 160f);
        PlaceAt("SlateBoulder", dress, mats, new Vector3(-9.5f, 0f, 0.6f), 1.0f, 70f);
        PlaceAt("RustyPipe", dress, mats, new Vector3(-3.6f, TerraceTop, blockFront - 0.55f), 2.4f, 0f);
        PlaceAt("RustyPipe", dress, mats, new Vector3(4.8f, TerraceTop, blockFront - 0.55f), 2.4f, 180f);
        PlaceAt("RockCluster", dress, mats, new Vector3(-1.6f, TerraceTop, -4.4f), 1.7f, 10f);
        PlaceAt("RockCluster", dress, mats, new Vector3(3.4f, TerraceTop, -4.6f), 1.5f, 200f);
        PlaceAt("SlateBoulder", dress, mats, new Vector3(-6.5f, TerraceTop, -4.2f), 1.3f, 120f);

        // light
        var sun = new GameObject("Sun").AddComponent<Light>();
        sun.type = LightType.Directional; sun.intensity = 1.25f; sun.color = new Color(1f, 0.9f, 0.76f);
        sun.shadows = LightShadows.Soft; sun.shadowStrength = 0.7f;
        sun.transform.rotation = Quaternion.Euler(40f, -35f, 0f);
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.6f, 0.68f, 0.85f);
        RenderSettings.ambientEquatorColor = new Color(0.62f, 0.52f, 0.42f);
        RenderSettings.ambientGroundColor = new Color(0.35f, 0.27f, 0.2f);
        RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = new Color(0.72f, 0.78f, 0.88f); RenderSettings.fogStartDistance = 14f; RenderSettings.fogEndDistance = 60f;

        // depth of field: in focus at the play line, near props soft like painted plane 05
        var volume = new GameObject("Post Processing").AddComponent<Volume>();
        volume.isGlobal = true;
        volume.sharedProfile = BuildProfile(d);

        // player
        var model = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Tinboots/Characters/HelmetScout/HelmetScout.fbx");
        var scout = (GameObject)PrefabUtility.InstantiatePrefab(model);
        scout.name = "HelmetScout";
        scout.transform.position = new Vector3(0f, 0.02f, -0.3f);
        scout.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
        var smat = ScoutMaterial();
        foreach (var r in scout.GetComponentsInChildren<SkinnedMeshRenderer>()) r.sharedMaterial = smat;
        var anim = scout.GetComponent<Animator>() ?? scout.AddComponent<Animator>();
        anim.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/Tinboots/Characters/HelmetScout/HelmetScout.controller");
        anim.applyRootMotion = false;
        var cc = scout.AddComponent<CharacterController>();
        cc.height = 1.8f; cc.radius = 0.28f; cc.center = new Vector3(0f, 0.92f, 0f); cc.skinWidth = 0.02f; cc.stepOffset = 0.25f;
        AddComponent(scout, "Tinboots.Gameplay.Player.PlayerController");
        AddComponent(scout, "Tinboots.Gameplay.Player.SpringChain");          // scarf tail secondary motion
        var follow = AddComponent(rig.gameObject, "Tinboots.Gameplay.Player.SideCamera");
        var so = new SerializedObject(follow);
        so.FindProperty("target").objectReferenceValue = scout.transform;
        so.FindProperty("minX").floatValue = -8f; so.FindProperty("maxX").floatValue = 8f;
        so.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.SaveScene(scene, "Assets/Tinboots/Scenes/QuarryStage.unity");
        return $"camera distance {d:0.00}, block depth {blockDepth:0.00}";
    }

    static Component AddComponent(GameObject go, string type) =>
        go.AddComponent(System.Type.GetType(type + ", Assembly-CSharp"));

    static VolumeProfile BuildProfile(float focus)
    {
        const string path = Art + "/QuarryPost.asset";
        AssetDatabase.DeleteAsset(path);
        var profile = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(profile, path);
        var dof = profile.Add<DepthOfField>(true);
        dof.mode.Override(DepthOfFieldMode.Bokeh);
        dof.focusDistance.Override(focus);
        dof.focalLength.Override(85f);
        dof.aperture.Override(4.5f);
        dof.bladeCount.Override(6);
        var tone = profile.Add<ColorAdjustments>(true);
        tone.saturation.Override(6f);
        tone.postExposure.Override(0.05f);
        foreach (var c in profile.components) AssetDatabase.AddObjectToAsset(c, profile);
        EditorUtility.SetDirty(profile);
        AssetDatabase.SaveAssets();
        return profile;
    }

    static Shader Painted => Shader.Find("Tinboots/PaintedLit");

    static Material ScoutMaterial()
    {
        const string path = "Assets/Tinboots/Characters/HelmetScout/HelmetScout.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        var tex = m.GetTexture("_BaseMap");
        m.shader = Painted;
        m.SetTexture("_BaseMap", tex);
        m.SetFloat("_OutlineWidth", 0.0009f);
        m.SetFloat("_Softness", 0.35f);
        EditorUtility.SetDirty(m);
        return m;
    }

    static Dictionary<string, Material> ImportProps()
    {
        var mats = new Dictionary<string, Material>();
        foreach (var name in PropNames)
        {
            if (!File.Exists($"{Props}/{name}.fbx")) continue;
            var mi = (ModelImporter)AssetImporter.GetAtPath($"{Props}/{name}.fbx");
            mi.materialImportMode = ModelImporterMaterialImportMode.None;
            mi.importAnimation = false; mi.animationType = ModelImporterAnimationType.None;
            mi.SaveAndReimport();
            var ti = (TextureImporter)AssetImporter.GetAtPath($"{Props}/{name}_BaseColor.png");
            ti.maxTextureSize = 2048; ti.SaveAndReimport();
            var path = $"{Props}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Painted); AssetDatabase.CreateAsset(m, path); }
            m.shader = Painted;
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{Props}/{name}_BaseColor.png"));
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_OutlineWidth", name.StartsWith("Ground") ? 0f : 0.0007f);
            m.SetFloat("_Softness", 0.35f);
            m.SetShaderPassEnabled("SRPDefaultUnlit", !name.StartsWith("Ground"));   // no outline on tiled ground: overlaps would show it
            EditorUtility.SetDirty(m);
            mats[name] = m;
        }
        if (!mats.ContainsKey("GroundBlockC")) mats["GroundBlockC"] = mats["GroundBlock"];
        AssetDatabase.SaveAssets();
        return mats;
    }

    static GameObject Place(string name, Transform parent, Dictionary<string, Material> mats, float widthTarget = 0f, float heightTarget = 0f, float yaw = 0f)
    {
        if (!File.Exists($"{Props}/{name}.fbx")) name = "GroundBlock";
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
        float sink = b.size.y * 0.06f;
        go.transform.position += baseCenter - new Vector3(b.center.x, b.min.y + sink, b.center.z);
    }

    static Bounds Bounds(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>();
        var b = rs[0].bounds; foreach (var r in rs.Skip(1)) b.Encapsulate(r.bounds);
        return b;
    }
}
