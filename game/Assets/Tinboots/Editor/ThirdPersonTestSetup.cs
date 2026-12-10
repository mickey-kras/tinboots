using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Third-person test: the Helmet Scout in a small walkable quarry built from Meshy props in the
/// side-view stage's style, with the painted mountains wrapped round as distant panorama rings.
/// Separate scene; the side-view stage is untouched.
/// </summary>
public static class ThirdPersonTestSetup
{
    [MenuItem("Tinboots/Build Third Person Test")]
    static void Menu() => Debug.Log(Run());

    const string Dir = "Assets/Tinboots/ThirdPersonTest";
    const string Props = Dir + "/Props";
    const string StageArt = "Assets/Tinboots/AnimationStage";
    const string StageProps = StageArt + "/Props";

    static readonly string[] Kit = { "Floor", "Cliff", "Tunnel", "Tower", "Trestle", "Cart", "Crates", "Shrub", "Terrace" };
    static readonly string[] StageKit = { "SlateBoulder", "RockCluster", "RustyPipe", "WoodPost" };

    public static string Run()
    {
        AssetDatabase.Refresh();
        var mats = new Dictionary<string, (string path, Material mat)>();
        foreach (var n in Kit) if (File.Exists($"{Props}/{n}.fbx")) mats[n] = ($"{Props}/{n}.fbx", PropMaterial(Props, n, n == "Floor" || n == "Terrace" || n == "Cliff"));
        foreach (var n in StageKit) if (File.Exists($"{StageProps}/{n}.fbx")) mats[n] = ($"{StageProps}/{n}.fbx", AssetDatabase.LoadAssetAtPath<Material>($"{StageProps}/{n}.mat"));

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var rng = new System.Random(11);
        var world = new GameObject("Quarry").transform;
        string missing = string.Join(",", Kit.Where(k => !mats.ContainsKey(k)));

        // --- floor: 9 x 9 slabs of 4 m, tops at y = 0 ---
        var floor = Group("Floor", world);
        if (mats.ContainsKey("Floor"))
            for (int i = -4; i <= 4; i++)
                for (int j = -4; j <= 4; j++)
                {
                    var g = Spawn("Floor", floor, mats, size: 4.25f, yaw: rng.Next(4) * 90f);
                    SetBase(g, new Vector3(i * 4f, 0f, j * 4f), top: true);
                    SurfaceTo(g, 0f - (float)rng.NextDouble() * 0.03f);
                }
        var safety = new GameObject("Floor Collider").AddComponent<BoxCollider>();
        safety.transform.SetParent(world); safety.center = new Vector3(0f, -0.58f, 0f);   // just under the slab surfaces, catches gaps safety.size = new Vector3(60f, 1f, 60f);

        // --- boundary cliffs: north row (tunnel in the middle), west and east rows; south stays open to the view ---
        var cliffs = Group("Cliffs", world);
        foreach (float x in new[] { -16f, -8f, 8f, 16f }) SetBase(Spawn("Cliff", cliffs, mats, size: 8.4f, yaw: 180f + (float)rng.NextDouble() * 6f - 3f), new Vector3(x, -0.2f, 19f));
        foreach (float z in new[] { -12f, -4f, 4f, 12f })
        {
            SetBase(Spawn("Cliff", cliffs, mats, size: 8.4f, yaw: 90f + (float)rng.NextDouble() * 6f - 3f), new Vector3(-19.5f, -0.2f, z));
            SetBase(Spawn("Cliff", cliffs, mats, size: 8.4f, yaw: -90f + (float)rng.NextDouble() * 6f - 3f), new Vector3(19.5f, -0.2f, z));
        }
        SetBase(Spawn("Tunnel", cliffs, mats, size: 6f, yaw: 180f), new Vector3(0f, -0.1f, 18.2f));
        // the tunnel model is open at the back: a dark plug inside the opening, solid to walk into
        var plug = GameObject.CreatePrimitive(PrimitiveType.Cube); plug.name = "Tunnel Dark"; plug.transform.SetParent(cliffs);
        plug.transform.position = new Vector3(0f, 1.4f, 19.4f); plug.transform.localScale = new Vector3(3.2f, 3.2f, 0.6f);
        plug.GetComponent<MeshRenderer>().sharedMaterial = Flat("TunnelDark", new Color(0.05f, 0.035f, 0.03f));

        // ground out to the panorama, so no sky shows below the horizon past the walls
        var outer = GameObject.CreatePrimitive(PrimitiveType.Plane); outer.name = "Outer Ground"; outer.transform.SetParent(world);
        outer.transform.position = new Vector3(0f, -0.9f, 0f); outer.transform.localScale = new Vector3(40f, 1f, 40f);
        outer.GetComponent<MeshRenderer>().sharedMaterial = Flat("OuterGround", new Color(0.74f, 0.47f, 0.24f));
        Object.DestroyImmediate(outer.GetComponent<MeshCollider>());

        // --- landmarks ---
        var mine = Group("Mine", world);
        SetBase(Spawn("Tower", mine, mats, height: 6.5f, yaw: 200f), new Vector3(-7.5f, -0.05f, 12f));
        SetBase(Spawn("Cart", mine, mats, size: 2.2f, yaw: 90f), new Vector3(3.6f, -0.02f, 12.5f));
        SetBase(Spawn("Trestle", mine, mats, size: 5.2f, yaw: 90f), new Vector3(-13f, -0.05f, 2f));     // braced scaffold by the west wall (it is solid, not a gate)
        SetBase(Spawn("Crates", mine, mats, size: 1.8f, yaw: 30f), new Vector3(-10f, -0.02f, 4f));
        SetBase(Spawn("Crates", mine, mats, size: 1.6f, yaw: 145f), new Vector3(6f, -0.02f, -7f));
        SetBase(Spawn("Crates", mine, mats, size: 1.5f, yaw: 260f), new Vector3(-4.5f, -0.02f, 14f));

        // --- terraces: two flat tops to jump up (0.9 m, then 1.8 m) ---
        var terr = Group("Terraces", world);
        var t1 = Spawn("Floor", terr, mats, size: 5f, yaw: 90f); FitHeight(t1, 0.9f); SetBase(t1, new Vector3(10f, 0f, 2f));
        var t2 = Spawn("Floor", terr, mats, size: 5f, yaw: 0f); FitHeight(t2, 1.8f); SetBase(t2, new Vector3(13.5f, 0f, 9f));

        // --- dressing: shrubs, boulders, rock clusters, pipes, fence posts along the path ---
        var dress = Group("Dressing", world);
        var shrubSpots = new[] { (-14f, 15f), (-12f, 9f), (-15f, -3f), (-13f, -11f), (-6f, -14f), (8f, 15f), (14f, 15f), (15f, -6f), (12f, -13f), (-3f, 9f), (5f, 7f), (-8f, -4f), (16f, 3f), (-16f, 6f) };
        foreach (var (x, z) in shrubSpots) SetBase(Spawn("Shrub", dress, mats, size: 1.2f + (float)rng.NextDouble() * 0.9f, yaw: rng.Next(360)), new Vector3(x, -0.1f, z));
        var rocks = new[] { ("SlateBoulder", -11f, -7f, 1.8f), ("SlateBoulder", 8f, -11f, 1.4f), ("RockCluster", -5f, 6f, 1.6f), ("RockCluster", 11f, 12f, 2.0f), ("SlateBoulder", -16f, 12f, 2.2f), ("RockCluster", 2f, -12f, 1.4f) };
        foreach (var (n, x, z, s) in rocks) SetBase(Spawn(n, dress, mats, size: s, yaw: rng.Next(360)), new Vector3(x, -0.1f, z));
        SetBase(Spawn("RustyPipe", dress, mats, size: 3f, yaw: 0f), new Vector3(-12f, -0.1f, 17.3f));
        SetBase(Spawn("RustyPipe", dress, mats, size: 3f, yaw: 90f), new Vector3(17.6f, -0.1f, -1f));
        for (int k = 0; k < 4; k++)
        {
            SetBase(Spawn("WoodPost", dress, mats, height: 0.9f, yaw: rng.Next(360)), new Vector3(-3.4f, -0.05f, -13f + k * 4.5f));
            SetBase(Spawn("WoodPost", dress, mats, height: 0.9f, yaw: rng.Next(360)), new Vector3(3.4f, -0.05f, -13f + k * 4.5f));
        }

        // --- painted mountains as panorama rings ---
        var sky = Group("Panorama", world);
        Ring(sky, $"{StageArt}/01-Far-Background.png", radius: 170f, repeats: 3, bottom: -30f, cutout: false);
        Ring(sky, $"{StageArt}/02-Near-Background.png", radius: 75f, repeats: 4, bottom: -8f, cutout: true);

        // --- light, fog, post ---
        var sun = new GameObject("Sun").AddComponent<Light>();
        sun.type = LightType.Directional; sun.intensity = 1.25f; sun.color = new Color(1f, 0.9f, 0.76f);
        sun.shadows = LightShadows.Soft; sun.shadowStrength = 0.7f;
        sun.transform.rotation = Quaternion.Euler(40f, -35f, 0f);
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.6f, 0.68f, 0.85f);
        RenderSettings.ambientEquatorColor = new Color(0.62f, 0.52f, 0.42f);
        RenderSettings.ambientGroundColor = new Color(0.35f, 0.27f, 0.2f);
        RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = new Color(0.72f, 0.78f, 0.88f); RenderSettings.fogStartDistance = 25f; RenderSettings.fogEndDistance = 260f;
        var volume = new GameObject("Post Processing").AddComponent<Volume>();
        volume.isGlobal = true; volume.sharedProfile = Profile();

        // --- player + camera ---
        var model = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Tinboots/Characters/HelmetScout/HelmetScout.fbx");
        var scout = (GameObject)PrefabUtility.InstantiatePrefab(model);
        scout.name = "HelmetScout";
        scout.transform.SetPositionAndRotation(new Vector3(0f, 0.05f, -10f), Quaternion.identity);
        var smat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Tinboots/Characters/HelmetScout/HelmetScout.mat");
        foreach (var r in scout.GetComponentsInChildren<SkinnedMeshRenderer>()) r.sharedMaterial = smat;
        var anim = scout.GetComponent<Animator>() ?? scout.AddComponent<Animator>();
        anim.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/Tinboots/Characters/HelmetScout/HelmetScout.controller");
        anim.applyRootMotion = false;
        var cc = scout.AddComponent<CharacterController>();
        cc.height = 1.8f; cc.radius = 0.28f; cc.center = new Vector3(0f, 0.92f, 0f); cc.skinWidth = 0.02f; cc.stepOffset = 0.3f; cc.slopeLimit = 50f;

        var camGo = new GameObject("Main Camera"); camGo.tag = "MainCamera";
        var cam = camGo.AddComponent<Camera>();
        cam.fieldOfView = 55f; cam.nearClipPlane = 0.1f; cam.farClipPlane = 450f;
        cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.42f, 0.62f, 0.9f);
        var camData = camGo.AddComponent<UniversalAdditionalCameraData>();
        camData.renderPostProcessing = true;
        camData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        camData.antialiasingQuality = AntialiasingQuality.High;
        camGo.transform.position = scout.transform.position + new Vector3(0f, 2.2f, -5f);

        var tp = AddComponent(scout, "Tinboots.Gameplay.Player.ThirdPersonController");
        var so = new SerializedObject(tp); so.FindProperty("cameraRig").objectReferenceValue = camGo.transform; so.ApplyModifiedPropertiesWithoutUndo();
        AddComponent(scout, "Tinboots.Gameplay.Player.SpringChain");
        var chase = AddComponent(camGo, "Tinboots.Gameplay.Player.ChaseCamera");
        so = new SerializedObject(chase); so.FindProperty("target").objectReferenceValue = scout.transform; so.ApplyModifiedPropertiesWithoutUndo();

        // a second character standing by, if rigged: shows the same animation set on another body
        if (File.Exists("Assets/Tinboots/Characters/Gunner/Gunner.fbx")) PlaceGunner(new Vector3(2.5f, 0.05f, -7.5f));

        Directory.CreateDirectory("Assets/Tinboots/Scenes");
        EditorSceneManager.SaveScene(scene, "Assets/Tinboots/Scenes/ThirdPersonTest.unity");
        return $"third person test built{(missing.Length > 0 ? ", missing props: " + missing : "")}";
    }

    static void ImportGunner()
    {
        const string d = "Assets/Tinboots/Characters/Gunner";
        var mi = (ModelImporter)AssetImporter.GetAtPath($"{d}/Gunner.fbx");
        mi.animationType = ModelImporterAnimationType.Human;          // same humanoid retargeting as the Scout
        mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        mi.materialImportMode = ModelImporterMaterialImportMode.None;
        mi.importAnimation = false;
        mi.SaveAndReimport();
        var ti = (TextureImporter)AssetImporter.GetAtPath($"{d}/Gunner_BaseColor.png");
        ti.maxTextureSize = 2048; ti.SaveAndReimport();
        var m = AssetDatabase.LoadAssetAtPath<Material>($"{d}/Gunner.mat");
        if (m == null) { m = new Material(Shader.Find("Tinboots/PaintedLit")); AssetDatabase.CreateAsset(m, $"{d}/Gunner.mat"); }
        m.shader = Shader.Find("Tinboots/PaintedLit");
        m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{d}/Gunner_BaseColor.png"));
        m.SetFloat("_OutlineWidth", 0.0009f); m.SetFloat("_Softness", 0.35f);
        EditorUtility.SetDirty(m); AssetDatabase.SaveAssets();
    }

    static void PlaceGunner(Vector3 at)
    {
        ImportGunner();
        var g = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Tinboots/Characters/Gunner/Gunner.fbx"));
        g.name = "Gunner";
        g.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, 200f, 0f));
        var m = AssetDatabase.LoadAssetAtPath<Material>("Assets/Tinboots/Characters/Gunner/Gunner.mat");
        if (m != null) foreach (var r in g.GetComponentsInChildren<SkinnedMeshRenderer>()) r.sharedMaterial = m;
        var a = g.GetComponent<Animator>() ?? g.AddComponent<Animator>();
        a.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/Tinboots/Characters/HelmetScout/HelmetScout.controller");
        a.applyRootMotion = false;
    }

    // ---------- helpers ----------

    static Transform Group(string name, Transform parent) { var t = new GameObject(name).transform; t.SetParent(parent, false); return t; }

    static Material PropMaterial(string dir, string name, bool noOutline)
    {
        var mi = (ModelImporter)AssetImporter.GetAtPath($"{dir}/{name}.fbx");
        mi.materialImportMode = ModelImporterMaterialImportMode.None;
        mi.importAnimation = false; mi.animationType = ModelImporterAnimationType.None;
        mi.SaveAndReimport();
        var ti = (TextureImporter)AssetImporter.GetAtPath($"{dir}/{name}_BaseColor.png");
        if (ti != null) { ti.maxTextureSize = 2048; ti.SaveAndReimport(); }
        var path = $"{dir}/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(Shader.Find("Tinboots/PaintedLit")); AssetDatabase.CreateAsset(m, path); }
        m.shader = Shader.Find("Tinboots/PaintedLit");
        m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{dir}/{name}_BaseColor.png"));
        m.SetFloat("_OutlineWidth", noOutline ? 0f : 0.0007f);
        m.SetFloat("_Softness", 0.35f);
        m.SetShaderPassEnabled("SRPDefaultUnlit", !noOutline);
        EditorUtility.SetDirty(m);
        return m;
    }

    // instantiate, yaw on top of the import axis fix, scale to a horizontal size or a height; static mesh collider
    static GameObject Spawn(string name, Transform parent, Dictionary<string, (string path, Material mat)> mats, float size = 0f, float height = 0f, float yaw = 0f)
    {
        if (!mats.TryGetValue(name, out var e)) { var ph = new GameObject(name + " (missing)"); ph.transform.SetParent(parent); return ph; }
        var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(e.path), parent);
        foreach (var r in go.GetComponentsInChildren<MeshRenderer>()) r.sharedMaterial = e.mat;
        go.transform.rotation = Quaternion.Euler(0f, yaw, 0f) * go.transform.rotation;
        var b = Bounds(go);
        float s = size > 0f ? size / Mathf.Max(b.size.x, b.size.z) : height > 0f ? height / b.size.y : 1f;
        go.transform.localScale *= s;
        foreach (var mf in go.GetComponentsInChildren<MeshFilter>()) mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
        go.isStatic = true;
        return go;
    }

    // move a slab so its walkable surface (sampled by raycasts on its own collider, median) sits at y
    static void SurfaceTo(GameObject go, float y)
    {
        Physics.SyncTransforms();
        var cols = go.GetComponentsInChildren<MeshCollider>();
        var b = Bounds(go); var ys = new List<float>();
        for (int i = -1; i <= 1; i++) for (int j = -1; j <= 1; j++)
        {
            var ray = new Ray(new Vector3(b.center.x + i * b.extents.x * 0.5f, b.max.y + 1f, b.center.z + j * b.extents.z * 0.5f), Vector3.down);
            foreach (var c in cols) if (c.Raycast(ray, out var hit, 50f)) { ys.Add(hit.point.y); break; }
        }
        if (ys.Count == 0) return;
        ys.Sort();
        go.transform.position += Vector3.up * (y - ys[ys.Count / 2]);
    }

    static void FitHeight(GameObject go, float h) { var b = Bounds(go); var s = go.transform.localScale; s.y *= h / b.size.y; go.transform.localScale = s; }

    // put the object's footprint centre at p: its bottom on p.y, or (top) its top surface at p.y
    static void SetBase(GameObject go, Vector3 p, bool top = false, float jitter = 0f)
    {
        if (go.GetComponentInChildren<Renderer>() == null) { go.transform.position = p; return; }
        var b = Bounds(go);
        float y = top ? p.y - b.max.y - jitter : p.y - b.min.y;
        go.transform.position += new Vector3(p.x - b.center.x, y, p.z - b.center.z);
    }

    static Bounds Bounds(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>();
        var b = rs[0].bounds; foreach (var r in rs.Skip(1)) b.Encapsulate(r.bounds);
        return b;
    }

    static void Ring(Transform parent, string texPath, float radius, int repeats, float bottom, bool cutout)
    {
        var ti = (TextureImporter)AssetImporter.GetAtPath(texPath);
        if (ti != null && ti.wrapModeU != TextureWrapMode.Repeat) { ti.wrapModeU = TextureWrapMode.Repeat; ti.SaveAndReimport(); }   // wraps round the ring
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
        float aspect = tex != null ? (float)tex.width / tex.height : 3.55f;
        float height = 2f * Mathf.PI * radius / repeats / aspect;
        const int seg = 96;
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
        for (int i = 0; i <= seg; i++)
        {
            float a = i / (float)seg * Mathf.PI * 2f;
            var d = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * radius;
            v.Add(d + Vector3.up * bottom); v.Add(d + Vector3.up * (bottom + height));
            float u = i / (float)seg * repeats;
            uv.Add(new Vector2(u, 0f)); uv.Add(new Vector2(u, 1f));
            if (i < seg) { int k = i * 2; tri.AddRange(new[] { k, k + 1, k + 2, k + 1, k + 3, k + 2 }); }
        }
        var mesh = new Mesh { name = Path.GetFileNameWithoutExtension(texPath) + " Ring" };
        mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(tri, 0); mesh.RecalculateBounds();
        var meshPath = $"{Dir}/{mesh.name}.asset";
        AssetDatabase.DeleteAsset(meshPath); AssetDatabase.CreateAsset(mesh, meshPath);

        var matPath = $"{Dir}/{mesh.name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Unlit")); AssetDatabase.CreateAsset(m, matPath); }
        m.SetTexture("_BaseMap", tex);
        m.SetFloat("_Cull", 0f);
        if (cutout) { m.SetFloat("_AlphaClip", 1f); m.SetFloat("_Cutoff", 0.5f); m.EnableKeyword("_ALPHATEST_ON"); m.renderQueue = (int)RenderQueue.AlphaTest; }
        EditorUtility.SetDirty(m);

        var go = new GameObject(mesh.name); go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = m; mr.shadowCastingMode = ShadowCastingMode.Off; mr.receiveShadows = false;
    }

    static Material Flat(string name, Color c)
    {
        var path = $"{Dir}/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(Shader.Find("Tinboots/PaintedLit")); AssetDatabase.CreateAsset(m, path); }
        m.SetColor("_BaseColor", c); m.SetFloat("_OutlineWidth", 0f); m.SetShaderPassEnabled("SRPDefaultUnlit", false);
        EditorUtility.SetDirty(m);
        return m;
    }

    static VolumeProfile Profile()
    {
        var path = $"{Dir}/ThirdPersonPost.asset";
        AssetDatabase.DeleteAsset(path);
        var p = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(p, path);
        var c = p.Add<ColorAdjustments>(true); c.saturation.Override(6f); c.postExposure.Override(0.05f);
        var bloom = p.Add<Bloom>(true); bloom.intensity.Override(0.25f); bloom.threshold.Override(1.1f);
        foreach (var comp in p.components) AssetDatabase.AddObjectToAsset(comp, p);
        EditorUtility.SetDirty(p); AssetDatabase.SaveAssets();
        return p;
    }

    static Component AddComponent(GameObject go, string type) => go.AddComponent(System.Type.GetType(type + ", Assembly-CSharp"));
}
