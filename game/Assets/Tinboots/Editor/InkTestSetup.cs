using System.Collections.Generic;
using System.IO;
using Tinboots.Gameplay.World;
using Tinboots.InkTest;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Part = Tinboots.InkTest.Mannequin.Part;

/// <summary>
/// Builds the noir ink style test (Tinboots > Build Ink Test): a greybox of the "Ministry of Power"
/// concept seen from the side, ragdoll stand-ins, and the director that stages the shootout.
/// Everything is primitives with the InkWash material, so the test is about the look in motion.
/// </summary>
public static class InkTestSetup
{
    const string Dir = "Assets/Tinboots/InkTest";
    const string ScenePath = "Assets/Tinboots/Scenes/InkTest.unity";
    const string PlaygroundPath = "Assets/Tinboots/Scenes/InkPlayground.unity";

    static Material stone, snow, iron, brass, window, banner, far, ink, statue;
    static Transform root;

    [MenuItem("Tinboots/Build Ink Test")]
    public static string Run() => Build(false);

    /// <summary>Same arena, but you play: side-view movement, mouse-aimed revolver, panic knife.</summary>
    [MenuItem("Tinboots/Build Ink Playground")]
    public static string RunPlayground() => Build(true);

    static string Build(bool playable)
    {
        Directory.CreateDirectory(Dir + "/Materials");
        stone = Mat("Stone", 0.78f, new Color(0.55f, 0.72f, 0.72f), blocks: 1f);
        snow = Mat("Snow", 0.97f, new Color(0.9f, 0.94f, 0.96f));
        iron = Mat("Iron", 0.36f, new Color(0.32f, 0.5f, 0.52f));
        brass = Mat("Brass", 0.62f, new Color(0.95f, 0.72f, 0.32f));
        window = Mat("Window", 0.58f, new Color(1f, 0.78f, 0.38f));
        banner = Mat("Banner", 0.45f, new Color(0.24f, 0.52f, 0.52f));
        far = Mat("Far", 0.9f, new Color(0.6f, 0.7f, 0.75f));
        statue = Mat("Statue", 0.8f, new Color(0.6f, 0.72f, 0.72f));
        ink = Mat("Ink", 0.2f, Color.white, inkFill: 1f, useMap: 0f);

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        root = new GameObject("Ministry").transform;

        var canvas = new GameObject("Ink Canvas").AddComponent<InkCanvas>();
        var paper = new Color(0.93f, 0.89f, 0.82f);

        var sun = new GameObject("Sun").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.transform.rotation = Quaternion.Euler(42f, 32f, 0f);
        sun.shadows = LightShadows.Hard;
        sun.shadowStrength = 1f;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = Color.gray;

        var cam = new GameObject("Main Camera") { tag = "MainCamera" }.AddComponent<Camera>();
        cam.transform.SetPositionAndRotation(new Vector3(2.5f, 4.4f, -31f), Quaternion.Euler(1.2f, 0f, 0f));
        cam.fieldOfView = 30f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = paper;
        cam.farClipPlane = 300f;

        BuildArena();
        var (shooter, targets) = BuildPeople(playable);
        var (bloodPs, flashPs) = BuildParticles();

        var tracer = new GameObject("Tracer").AddComponent<LineRenderer>();
        tracer.positionCount = 2;
        tracer.widthMultiplier = 0.035f;
        tracer.sharedMaterial = ParticleMat("Tracer", new Color(0.08f, 0.07f, 0.07f, 0.9f), stroke: true);
        tracer.enabled = false;

        if (playable)
        {
            var player = BuildPlayer(cam);
            cam.transform.SetPositionAndRotation(new Vector3(player.transform.position.x, 3.4f, -17f), Quaternion.Euler(3f, 0f, 0f));
            cam.fieldOfView = 32f;
            var follow = cam.gameObject.AddComponent<Tinboots.Gameplay.Player.SideCamera>();
            var fso = new SerializedObject(follow);
            fso.FindProperty("target").objectReferenceValue = player.transform;
            fso.FindProperty("minX").floatValue = -12f; fso.FindProperty("maxX").floatValue = 16f;
            fso.FindProperty("lookAhead").floatValue = 2f;
            fso.ApplyModifiedPropertiesWithoutUndo();
        }

        var director = new GameObject("Director").AddComponent<InkTestDirector>();
        var so = new SerializedObject(director);
        so.FindProperty("autoplay").boolValue = !playable;
        so.FindProperty("shooter").objectReferenceValue = shooter;
        var t = so.FindProperty("targets");
        t.arraySize = targets.Count;
        for (int i = 0; i < targets.Count; i++) t.GetArrayElementAtIndex(i).objectReferenceValue = targets[i];
        so.FindProperty("blood").objectReferenceValue = bloodPs;
        so.FindProperty("flash").objectReferenceValue = flashPs;
        so.FindProperty("tracer").objectReferenceValue = tracer;
        so.FindProperty("cam").objectReferenceValue = cam;
        so.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.SaveScene(scene, playable ? PlaygroundPath : ScenePath);
        AssetDatabase.SaveAssets();
        return playable ? "ink playground built" : "ink test built";
    }

    // ---------------------------------------------------------------- arena

    static void BuildArena()
    {
        Box("Ground", new Vector3(0f, -4f, 46f), new Vector3(240f, 8f, 100f), snow);   // runs back to the mountains

        // terrace: retaining wall the lower lane runs in front of, balcony on top
        Box("Terrace", new Vector3(4.5f, 1.2f, 5.25f), new Vector3(21f, 2.4f, 6.5f), stone);
        Box("Terrace Snow", new Vector3(4.5f, 2.46f, 2.3f), new Vector3(21.1f, 0.12f, 0.7f), snow);
        for (float x = -3f; x <= 13f; x += 7.5f)
        {
            Box("Lamp Bracket", new Vector3(x, 1.75f, 1.9f), new Vector3(0.08f, 0.35f, 0.2f), iron);
            var lamp = Box("Lamp", new Vector3(x, 1.5f, 1.8f), new Vector3(0.22f, 0.32f, 0.22f), window);
            Object.DestroyImmediate(lamp.GetComponent<Collider>());
        }
        for (float x = -5.9f; x <= 15f; x += 0.9f)
            Object.DestroyImmediate(Cyl("Rail Post", new Vector3(x, 2.9f, 2.25f), 0.035f, 1.0f, Vector3.up, iron).GetComponent<Collider>());
        Box("Rail Top", new Vector3(4.5f, 3.38f, 2.25f), new Vector3(21f, 0.06f, 0.06f), iron);
        Object.DestroyImmediate(Box("Rail Mid", new Vector3(4.5f, 2.92f, 2.25f), new Vector3(21f, 0.04f, 0.04f), iron).GetComponent<Collider>());

        // grand stairs on the left, flanked by geared wheels (the kind of thing you don't want to fall into)
        for (int i = 0; i < 12; i++)
        {
            float x = -11.5f + i * 0.46f + 0.23f, top = (i + 1) * 0.2f;
            Box("Step", new Vector3(x, top * 0.5f, 4.2f), new Vector3(0.46f, top, 3.6f), stone);
            Box("Step Snow", new Vector3(x - 0.05f, top + 0.02f, 4.2f), new Vector3(0.36f, 0.05f, 3.6f), snow);
        }
        foreach (float z in new[] { 2.1f, 6.3f }) Gear(new Vector3(-8.6f, 1.5f, z), 1.35f, 0.35f, 12f * (z < 3f ? 1f : -1f));

        // iron stairs on the right
        for (int i = 0; i < 12; i++)
            Box("Iron Step", new Vector3(18.6f - i * 0.3f - 0.15f, (i + 1) * 0.2f, 2.9f), new Vector3(0.3f, 0.06f, 1.4f), iron);
        var stringer = Box("Stringer", new Vector3(16.8f, 1.3f, 2.2f), new Vector3(4.4f, 0.12f, 0.06f), iron);
        stringer.transform.rotation = Quaternion.Euler(0f, 0f, -33.7f);

        // the Ministry: podium, columns, entablature, pediment and emblem
        Box("Facade Wall", new Vector3(-2f, 5.4f, 10.4f), new Vector3(14f, 6f, 2f), stone);
        for (int i = 0; i < 6; i++)
        {
            float x = -7f + i * 2f;
            Cyl("Column", new Vector3(x, 5.2f, 8.9f), 0.38f, 5.6f, Vector3.up, stone);
            Box("Plinth", new Vector3(x, 2.6f, 8.9f), new Vector3(1f, 0.4f, 1f), stone);
            if (i < 5) Box("Window", new Vector3(x + 1f, 5.2f, 9.38f), new Vector3(1.1f, 3.6f, 0.08f), window);
        }
        Box("Entablature", new Vector3(-2f, 8.65f, 8.9f), new Vector3(12.4f, 1.3f, 1.3f), stone);
        Box("Entablature Snow", new Vector3(-2f, 9.33f, 8.9f), new Vector3(12.6f, 0.08f, 1.35f), snow);
        var ped = new GameObject("Pediment").transform;
        ped.SetParent(root, false);
        ped.position = new Vector3(-2f, 9.3f, 8.9f);
        ped.localScale = new Vector3(1f, 0.22f, 1f);
        var tri = Box("Pediment Block", Vector3.zero, new Vector3(8.6f, 8.6f, 1.15f), stone, ped);
        tri.transform.localPosition = Vector3.zero;
        tri.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
        Cyl("Emblem", new Vector3(-2f, 10.1f, 8.3f), 0.55f, 0.1f, Vector3.forward, brass);
        Label("MINISTRY OF POWER", new Vector3(-2f, 8.65f, 8.2f), 0.13f);
        foreach (float x in new[] { -8.4f, 4.4f })
            Box("Banner", new Vector3(x, 5.6f, 8.3f), new Vector3(0.95f, 3.2f, 0.05f), banner);

        // upper block of offices behind
        Box("Offices", new Vector3(3f, 13f, 17f), new Vector3(40f, 10f, 6f), stone);
        for (float y = 9.4f; y < 17.5f; y += 1.9f)
        for (float x = -14f; x < 20.5f; x += 1.7f)
        {
            if (y < 11f && x > -9f && x < 5f) continue;                  // hidden behind the pediment
            Box("Office Window", new Vector3(x, y, 13.96f), new Vector3(0.8f, 1.2f, 0.08f), window);
        }

        // turbine hall on the right: two big spinning wheels
        Box("Hall Wall", new Vector3(13f, 6f, 10.6f), new Vector3(14f, 7.2f, 1f), stone);
        foreach (float x in new[] { 9.6f, 15.8f })
        {
            Gear(new Vector3(x, 5.8f, 9.4f), 2.6f, 0.5f, 25f, spokes: true);
            Box("Turbine Housing", new Vector3(x, 3.2f, 9.4f), new Vector3(2.4f, 1.6f, 1.4f), iron);
        }
        Cyl("Pipe", new Vector3(12.7f, 9.1f, 9.6f), 0.3f, 13f, Vector3.right, brass);
        Cyl("Pipe Riser", new Vector3(6.8f, 6.2f, 9.6f), 0.25f, 6f, Vector3.up, brass);

        // monumental workers on a rock to the left
        Box("Statue Rock", new Vector3(-15.5f, 3.5f, 13f), new Vector3(7f, 7f, 5f), stone);
        var heroic = new Dictionary<Part, float>
        {
            { Part.UpperArmR, 165f }, { Part.ForearmR, 10f }, { Part.UpperArmL, 35f }, { Part.ForearmL, 70f },
            { Part.ThighL, 10f }, { Part.ThighR, -8f }, { Part.Head, 12f },
        };
        Mannequin.Build(root, "Statue Worker", new Vector3(-16.6f, 7f, 13f), true, 0.98f, heroic, statue, false, 3f);
        Mannequin.Build(root, "Statue Woman", new Vector3(-14.2f, 7f, 13.4f), true, 0.98f, heroic, statue, false, 2.8f);
        Gear(new Vector3(-15.3f, 9.2f, 11.9f), 1.3f, 0.3f, 0f);

        // distant smokestacks and mountains, left as sketch by the depth fade
        foreach (var (x, hgt) in new[] { (-30f, 22f), (-24f, 18f), (28f, 24f), (34f, 19f) })
            Cyl("Smokestack", new Vector3(x, hgt * 0.5f, 32f), 1.1f, hgt, Vector3.up, far);
        foreach (var (x, s) in new[] { (-55f, 40f), (-22f, 52f), (12f, 44f), (48f, 58f), (85f, 40f) })
        {
            var m = Box("Mountain", new Vector3(x, -2f, 75f), new Vector3(s, s, 8f), far);
            m.transform.rotation = Quaternion.Euler(0f, 0f, 45f);
            Object.DestroyImmediate(m.GetComponent<Collider>());
        }
    }

    // ---------------------------------------------------------------- people

    static (Mannequin, List<Mannequin>) BuildPeople(bool playable)
    {
        var people = new GameObject("People").transform;

        Mannequin shooter = null;
        if (!playable)
        {
            shooter = Mannequin.Build(people, "Officer", new Vector3(4.4f, 0f, 0f), false, 0.93f, new Dictionary<Part, float>
            {
                { Part.Chest, -8f }, { Part.Head, 4f }, { Part.UpperArmR, 90f }, { Part.UpperArmL, 72f }, { Part.ForearmL, 25f },
                { Part.ThighL, 28f }, { Part.ShinL, -30f }, { Part.ThighR, -22f }, { Part.ShinR, -6f },
            }, ink, true);
            shooter.Attach(Part.ForearmR, "Revolver", new Vector3(0f, -0.36f, 0f), new Vector3(0.05f, 0.24f, 0.045f), ink, isMuzzle: true);
            shooter.Attach(Part.Head, "Cap", new Vector3(0.02f, 0.25f, 0f), new Vector3(0.27f, 0.07f, 0.24f), ink);
        }

        var worker = Mannequin.Build(people, "Worker (hands up)", new Vector3(playable ? -3.5f : 0.2f, 0f, 0f), true, 0.98f, new Dictionary<Part, float>
        {
            { Part.UpperArmR, 165f }, { Part.ForearmR, -20f }, { Part.UpperArmL, 160f }, { Part.ForearmL, -25f },
            { Part.ThighL, 6f }, { Part.ThighR, -6f }, { Part.Head, -6f },
        }, ink, true);
        worker.Attach(Part.Head, "Flat Cap", new Vector3(0.04f, 0.24f, 0f), new Vector3(0.3f, 0.06f, 0.24f), ink);

        var puncher = Mannequin.Build(people, "Brawler", new Vector3(7.1f, 2.42f, 3.3f), false, 0.94f, new Dictionary<Part, float>
        {
            { Part.Chest, -12f }, { Part.UpperArmR, 85f }, { Part.UpperArmL, 40f }, { Part.ForearmL, 75f },
            { Part.ThighL, 25f }, { Part.ShinL, -20f }, { Part.ThighR, -20f }, { Part.ShinR, -5f },
        }, ink, true);

        var reeling = Mannequin.Build(people, "Brawler (reeling)", new Vector3(6.2f, 2.42f, 3.3f), true, 0.96f, new Dictionary<Part, float>
        {
            { Part.Chest, 18f }, { Part.Head, 22f }, { Part.UpperArmR, 125f }, { Part.ForearmR, 40f },
            { Part.UpperArmL, -35f }, { Part.ForearmL, 20f }, { Part.ThighL, 12f }, { Part.ThighR, -16f },
        }, ink, true);

        var clerk = Mannequin.Build(people, "Clerk", new Vector3(-6.6f, 2.42f, 3.6f), true, 0.97f, new Dictionary<Part, float>
        {
            { Part.UpperArmR, 8f }, { Part.UpperArmL, -10f }, { Part.ForearmL, 15f },
            { Part.ThighL, 16f }, { Part.ShinL, -12f }, { Part.ThighR, -12f }, { Part.ShinR, -6f },
        }, ink, true);
        clerk.Attach(Part.ForearmR, "Briefcase", new Vector3(0f, -0.42f, 0f), new Vector3(0.4f, 0.3f, 0.09f), ink);
        clerk.Attach(Part.Head, "Bowler", new Vector3(0f, 0.26f, 0f), new Vector3(0.22f, 0.1f, 0.22f), ink);

        var list = new List<Mannequin> { worker, reeling, puncher, clerk };
        if (playable)
            foreach (var (x, right) in new[] { (9f, false), (12.5f, false), (-9.5f, true) })
            {
                var idle = Mannequin.Build(people, "Loiterer", new Vector3(x, 0f, 0f), right, 0.98f, new Dictionary<Part, float>
                {
                    { Part.UpperArmR, -12f }, { Part.ForearmR, 60f }, { Part.UpperArmL, -10f }, { Part.ForearmL, 70f },
                    { Part.ThighL, 4f }, { Part.ThighR, -4f }, { Part.Head, -8f },
                }, ink, true);
                idle.Attach(Part.Head, "Hat", new Vector3(0f, 0.25f, 0f), new Vector3(0.34f, 0.05f, 0.3f), ink);
                list.Add(idle);
            }
        return (shooter, list);
    }

    // ---------------------------------------------------------------- player: the Gunman (or the miner rig if he is missing)

    static GameObject BuildPlayer(Camera cam)
    {
        var player = PlayerCharacter.HasGunman
            ? PlayerCharacter.SpawnGunman(new Vector3(2f, 0.02f, 0f), Quaternion.Euler(0f, 90f, 0f))
            : PlayerCharacter.Spawn(new Vector3(2f, 0.02f, 0f), Quaternion.Euler(0f, 90f, 0f));
        foreach (var r in player.GetComponentsInChildren<Renderer>()) r.sharedMaterial = ink;
        var anim = player.GetComponent<Animator>();
        var ac = anim.runtimeAnimatorController as UnityEditor.Animations.AnimatorController;
        if (ac != null)
        {
            var layers = ac.layers;
            layers[0].iKPass = true;                                     // aim IK
            ac.layers = layers;
            EditorUtility.SetDirty(ac);
        }
        var cc = player.AddComponent<CharacterController>();
        cc.height = 1.8f; cc.radius = 0.28f; cc.center = new Vector3(0f, 0.92f, 0f); cc.skinWidth = 0.02f; cc.stepOffset = 0.3f;
        player.AddComponent<Tinboots.Gameplay.Player.PlayerController>();
        var gun = player.AddComponent<PlayerGun>();
        var so = new SerializedObject(gun);
        so.FindProperty("cam").objectReferenceValue = cam;
        so.FindProperty("ink").objectReferenceValue = ink;
        so.ApplyModifiedPropertiesWithoutUndo();
        return player;
    }

    // ---------------------------------------------------------------- particles

    static (ParticleSystem blood, ParticleSystem flash) BuildParticles()
    {
        var blood = Ps("Blood", ParticleMat("Blood", Color.white), 4000, 1.4f);
        var col = blood.collision;
        col.enabled = true;
        col.type = ParticleSystemCollisionType.World;
        col.mode = ParticleSystemCollisionMode.Collision3D;
        col.quality = ParticleSystemCollisionQuality.High;
        col.dampen = 1f;
        col.bounce = 0f;
        col.lifetimeLoss = 1f;
        col.radiusScale = 0.4f;
        col.sendCollisionMessages = true;
        blood.gameObject.AddComponent<BloodSplatter>();

        var flash = Ps("Flash", ParticleMat("Flash", Color.white), 500, 0.6f);

        var snowPs = Ps("Snow", ParticleMat("Snowflake", new Color(1f, 1f, 1f, 0.9f)), 3000, 0f);
        var main = snowPs.main;
        main.startLifetime = 14f;
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.08f);
        main.prewarm = true;
        var em = snowPs.emission;
        em.rateOverTime = 160f;
        var shape = snowPs.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(60f, 1f, 14f);
        snowPs.transform.position = new Vector3(2f, 17f, 4f);
        var vel = snowPs.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.World;
        vel.x = new ParticleSystem.MinMaxCurve(0.4f, 0.9f);
        vel.y = new ParticleSystem.MinMaxCurve(-1.9f, -1.2f);
        vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
        var noise = snowPs.noise;
        noise.enabled = true;
        noise.strength = 0.4f;
        noise.frequency = 0.3f;
        return (blood, flash);
    }

    static ParticleSystem Ps(string name, Material mat, int max, float gravity)
    {
        var go = new GameObject(name);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = true;
        main.playOnAwake = true;
        main.duration = 5f;
        main.maxParticles = max;
        main.gravityModifier = gravity;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startSpeed = 0f;
        var em = ps.emission;
        em.rateOverTime = 0f;
        var shape = ps.shape;
        shape.enabled = false;
        go.GetComponent<ParticleSystemRenderer>().sharedMaterial = mat;
        return ps;
    }

    // ---------------------------------------------------------------- helpers

    static Material Mat(string name, float tone, Color wash, float inkFill = 0f, float useMap = 1f, float blocks = 0f)
    {
        string path = $"{Dir}/Materials/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(Shader.Find("Tinboots/InkWash"));
            AssetDatabase.CreateAsset(m, path);
        }
        m.shader = Shader.Find("Tinboots/InkWash");
        m.SetFloat("_Tone", tone);
        m.SetColor("_WashColor", wash);
        m.SetFloat("_InkFill", inkFill);
        m.SetFloat("_UseMap", useMap);
        m.SetFloat("_Blocks", blocks);
        EditorUtility.SetDirty(m);
        return m;
    }

    static Material ParticleMat(string name, Color color, bool stroke = false)
    {
        string path = $"{Dir}/Materials/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(Shader.Find("Tinboots/InkParticle"));
            AssetDatabase.CreateAsset(m, path);
        }
        m.SetColor("_Color", color);
        m.SetFloat("_Shape", stroke ? 1f : 0f);
        EditorUtility.SetDirty(m);
        return m;
    }

    static GameObject Box(string name, Vector3 centre, Vector3 size, Material mat, Transform parent = null)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent != null ? parent : root, false);
        go.transform.position = centre;
        go.transform.localScale = size;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        return go;
    }

    static GameObject Cyl(string name, Vector3 centre, float radius, float length, Vector3 axis, Material mat, Transform parent = null)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = name;
        go.transform.SetParent(parent != null ? parent : root, false);
        go.transform.position = centre;
        go.transform.rotation = Quaternion.FromToRotation(Vector3.up, axis);
        go.transform.localScale = new Vector3(radius * 2f, length * 0.5f, radius * 2f);
        go.GetComponent<Renderer>().sharedMaterial = mat;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        var box = go.AddComponent<BoxCollider>();                        // flat disc collider for wheels
        box.size = new Vector3(1f, 2f, 1f);
        return go;
    }

    static void Gear(Vector3 centre, float radius, float thick, float spin, bool spokes = false)
    {
        var pivot = new GameObject("Gear").transform;
        pivot.SetParent(root, false);
        pivot.position = centre;
        var mat = spokes ? brass : brass;
        Cyl("Rim", centre, radius, thick, Vector3.forward, mat, pivot);
        Cyl("Hub", centre + Vector3.back * 0.05f, radius * 0.25f, thick * 1.4f, Vector3.forward, iron, pivot);
        int teeth = Mathf.RoundToInt(radius * 9f);
        for (int i = 0; i < teeth; i++)
        {
            float a = i * Mathf.PI * 2f / teeth;
            var tooth = Box("Tooth", centre + new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * (radius + 0.08f),
                new Vector3(0.22f, 0.2f, thick), iron, pivot);
            tooth.transform.rotation = Quaternion.Euler(0f, 0f, a * Mathf.Rad2Deg);
        }
        if (spokes)
            for (int i = 0; i < 4; i++)
            {
                var s = Box("Spoke", centre + Vector3.back * 0.3f, new Vector3(radius * 1.9f, 0.16f, 0.12f), iron, pivot);
                s.transform.rotation = Quaternion.Euler(0f, 0f, i * 45f);
            }
        if (spin != 0f)
        {
            var sway = pivot.gameObject.AddComponent<Sway>();
            var so = new SerializedObject(sway);
            so.FindProperty("axis").vector3Value = Vector3.forward;
            so.FindProperty("spin").floatValue = spin;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    static void Label(string text, Vector3 at, float size)
    {
        var go = new GameObject("Inscription");
        go.transform.SetParent(root, false);
        go.transform.position = at;
        var tm = go.AddComponent<TextMesh>();
        tm.text = text;
        tm.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        tm.fontSize = 64;
        tm.characterSize = size;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.color = new Color(0.12f, 0.1f, 0.1f);
        go.GetComponent<MeshRenderer>().sharedMaterial = tm.font.material;
    }
}
