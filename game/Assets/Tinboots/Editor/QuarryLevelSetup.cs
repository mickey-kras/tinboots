using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using T = ThirdPersonTestSetup;

/// <summary>
/// Third-person level built from the "Amber Cascades" concept paintings: a terraced quarry bowl
/// (rim camp, three rail terraces, a shore and an amber pool) with a cascade running down one side
/// under three bridges, and a mine entrance that leads into the teal ore-mill cavern.
/// Terrain is generated here; every prop is a Meshy model made from the paintings.
/// </summary>
public static class QuarryLevelSetup
{
    [MenuItem("Tinboots/Build Quarry Level")]
    static void Menu() => Debug.Log(Run());

    const string Dir = "Assets/Tinboots/QuarryLevel";
    const string Props = Dir + "/Props";
    const string Gen = Dir + "/Generated";
    const string TpProps = "Assets/Tinboots/ThirdPersonTest/Props";
    const string StageArt = "Assets/Tinboots/AnimationStage";

    static readonly string[] Kit = { "Arch", "Wheel", "Pipe", "Crane", "RailTrestle", "Tent", "Lamp", "Deck", "Fence", "Crusher", "PlankBridge", "Frame", "Crystal", "Bucket" };   // Entrance came out as a hollow box: the Tunnel model stands in
    static readonly string[] TpKit = { "Tower", "Cart", "Crates", "Shrub", "Tunnel" };
    static readonly string[] StageKit = { "SlateBoulder", "RockCluster" };

    // ---------- the bowl ----------
    // f: stretched distance from the pool centre plus noise; terrace edges are contours of f.
    static readonly Vector2 Centre = new(6f, -12f);
    const float SX = 1.15f, SZ = 0.85f;
    static readonly float[] Edge = { 9f, 12f, 19f, 26f, 33f };              // basin | shore | L1 | L2 | L3 | rim
    static readonly float[] Level = { -0.7f, 0.4f, 4f, 8f, 12f, 16f };
    const float WallHalf = 0.32f;                                          // in f units, ~0.35 m: near-vertical walls
    const float ChannelAngle = 40f, ChannelHalf = 1.6f;
    const float XMin = -52f, XMax = 64f, ZMin = -60f, ZMax = 36f, Cell = 0.35f;
    static readonly Vector3 Mine = new(0f, -60f, 0f);                     // the cavern sits under the quarry

    struct Ramp { public float edge, a0, a1, hi, lo; }
    static readonly List<Ramp> Ramps = new();

    static float Noise(float x, float z) =>
        (Mathf.PerlinNoise(x * 0.045f + 3.1f, z * 0.045f + 7.7f) - 0.5f) * 3.2f +
        (Mathf.PerlinNoise(x * 0.13f + 1.3f, z * 0.13f + 5.2f) - 0.5f) * 1.0f;

    static float F(float x, float z)
    {
        float dx = (x - Centre.x) / SX, dz = (z - Centre.y) / SZ;
        return Mathf.Sqrt(dx * dx + dz * dz) + Noise(x, z);
    }

    static float Angle(float x, float z) => Mathf.Atan2(z - Centre.y, x - Centre.x) * Mathf.Rad2Deg;

    static float BaseHeight(float f)
    {
        float h = Level[0];
        for (int k = 0; k < Edge.Length; k++) h += (Level[k + 1] - Level[k]) * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(Edge[k] - WallHalf, Edge[k] + WallHalf, f));
        return h;
    }

    static float Height(float x, float z)
    {
        float f = F(x, z);
        float h = BaseHeight(f);
        float ang = Angle(x, z);
        foreach (var r in Ramps)
        {
            float span = Mathf.DeltaAngle(r.a0, r.a1);
            float t = Mathf.DeltaAngle(r.a0, ang) / span;
            float across = Mathf.Abs(f - r.edge);
            float w = Mathf.InverseLerp(2.0f, 1.7f, across) * Mathf.InverseLerp(-0.03f, 0f, t) * Mathf.InverseLerp(1.03f, 1f, t);
            if (w > 0f) h = Mathf.Lerp(h, Mathf.Lerp(r.hi, r.lo, Mathf.Clamp01(t)), Mathf.SmoothStep(0f, 1f, w));
        }
        // the cascade's channel, cut 0.9 m into each terrace from the L3 head down to the pool
        var dir = AngleDir(ChannelAngle);
        var rel = new Vector2(x, z) - Centre;
        float along = Vector2.Dot(rel, dir), side = Mathf.Abs(rel.x * dir.y - rel.y * dir.x);
        if (along > 0f && f > Edge[0] && f < Edge[4] - 0.4f)
            h -= 0.9f * Mathf.InverseLerp(ChannelHalf, ChannelHalf - 0.4f, side) * Mathf.InverseLerp(Edge[4] - 0.4f, Edge[4] - 0.9f, f);
        return h;
    }

    static Vector2 AngleDir(float deg) => new(Mathf.Cos(deg * Mathf.Deg2Rad), Mathf.Sin(deg * Mathf.Deg2Rad));

    // the point at this angle from the pool where the (noisy) f equals target
    static Vector3 At(float deg, float target, float lift = 0f)
    {
        var d = AngleDir(deg);
        float r = target / Mathf.Sqrt(d.x * d.x / (SX * SX) + d.y * d.y / (SZ * SZ));
        for (int i = 0; i < 12; i++)
        {
            var p = Centre + d * r;
            r *= target / Mathf.Max(0.5f, F(p.x, p.y));
        }
        var q = Centre + d * r;
        return new Vector3(q.x, Height(q.x, q.y) + lift, q.y);
    }

    static Vector3 Inward(Vector3 p) { var d = new Vector3(Centre.x - p.x, 0f, Centre.y - p.z); return d.normalized; }
    static Vector3 Tangent(float deg) { var d = AngleDir(deg); return new Vector3(-d.y, 0f, d.x); }

    static float RampSpan(float edge, float a0, float length, int sign)
    {
        var p = At(a0, edge); float r = new Vector2(p.x - Centre.x, p.z - Centre.y).magnitude;
        return sign * length / r * Mathf.Rad2Deg;
    }

    public static string Run()
    {
        AssetDatabase.Refresh();
        Directory.CreateDirectory(Gen);
        var mats = new Dictionary<string, (string path, Material mat)>();
        foreach (var n in Kit) if (File.Exists($"{Props}/{n}.fbx")) mats[n] = ($"{Props}/{n}.fbx", T.PropMaterial(Props, n, false));
        foreach (var n in TpKit) if (File.Exists($"{TpProps}/{n}.fbx")) mats[n] = ($"{TpProps}/{n}.fbx", AssetDatabase.LoadAssetAtPath<Material>($"{TpProps}/{n}.mat"));
        foreach (var n in StageKit) if (File.Exists($"{StageArt}/Props/{n}.fbx")) mats[n] = ($"{StageArt}/Props/{n}.fbx", AssetDatabase.LoadAssetAtPath<Material>($"{StageArt}/Props/{n}.mat"));
        var missing = new List<string>(); foreach (var n in Kit) if (!mats.ContainsKey(n)) missing.Add(n);

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var rng = new System.Random(7);
        var world = new GameObject("Quarry").transform;

        // ramps between terraces, each ~15 m long (a 4 m drop at ~15 degrees)
        Ramps.Clear();
        AddRamp(4, 110f, +1);    // rim -> L3, beside the camp, heading west
        AddRamp(3, 200f, +1);    // L3 -> L2, west side
        AddRamp(2, 300f, -1);    // L2 -> L1, south side
        AddRamp(1, 150f, +1);    // L1 -> shore, north-west

        // ---------- terrain ----------
        var top = TiledMaterial("TerrainTop", "Dirt", 0.2f, new Color(1f, 1f, 1f));
        var wall = TiledMaterial("TerrainWall", "Rock", 0.16f, new Color(1f, 1f, 1f));
        BuildTerrain(Group("Terrain", world), top, wall);
        // ground out to the panorama: a frame round the terrain rectangle (not under the bowl)
        var og = TiledMaterial("OuterGround", "Dirt", 0.05f, new Color(0.95f, 0.9f, 0.85f));
        float gy = Level[5] - 0.02f, far = 420f;
        var outerG = Group("Outer Ground", world);
        Quad(outerG, "Outer N", new Vector3((XMin + XMax) * 0.5f, gy, (ZMax + far) * 0.5f), Vector3.right * (XMax - XMin + 2f * far), Vector3.forward * (far - ZMax), og, 1f);
        Quad(outerG, "Outer S", new Vector3((XMin + XMax) * 0.5f, gy, (ZMin - far) * 0.5f), Vector3.right * (XMax - XMin + 2f * far), Vector3.forward * (far + ZMin), og, 1f);
        Quad(outerG, "Outer E", new Vector3((XMax + far) * 0.5f, gy, (ZMin + ZMax) * 0.5f), Vector3.right * (far - XMax), Vector3.forward * (ZMax - ZMin), og, 1f);
        Quad(outerG, "Outer W", new Vector3((XMin - far) * 0.5f, gy, (ZMin + ZMax) * 0.5f), Vector3.right * (far + XMin), Vector3.forward * (ZMax - ZMin), og, 1f);
        foreach (Transform q in outerG) q.gameObject.AddComponent<MeshCollider>();
        Physics.SyncTransforms();

        // ---------- water: pool, channel terraces, falls ----------
        var water = Group("Water", world);
        var pool = WaterMaterial("PoolWater", false);
        var fall = WaterMaterial("FallWater", true);
        Quad(water, "Pool", new Vector3(Centre.x, -0.15f, Centre.y), Vector3.right * 34f, Vector3.forward * 26f, pool, 0.15f);
        BuildCascade(water, pool, fall);

        // ---------- bridges over the cascade ----------
        var built = Group("Structures", world);
        Bridge("Arch", built, mats, 15.5f, Level[2], 6.8f);
        Bridge("RailTrestle", built, mats, 22.5f, Level[3], 7.4f);
        Bridge("PlankBridge", built, mats, 29.5f, Level[4], 6.8f);

        // ---------- rim: camp, tower, crane, head of the cascade ----------
        var rim = Group("Rim", world);
        Place("Tent", rim, mats, At(98f, 39.5f), size: 9f, face: Inward(At(98f, 39.5f)));
        Place("Tower", rim, mats, At(72f, 38.5f), height: 8f, face: Inward(At(72f, 38.5f)));
        Place("Crates", rim, mats, At(88f, 37.5f), size: 1.8f, yaw: 25f);
        Place("Crane", rim, mats, At(166f, 35.4f), size: 6.5f, face: Inward(At(166f, 35.4f)));
        Place("Wheel", rim, mats, At(ChannelAngle + 6f, 36f), height: 5.5f, face: Tangent(ChannelAngle));
        var pipe = Place("Pipe", rim, mats, At(ChannelAngle, 34.6f), size: 3.4f, face: Inward(At(ChannelAngle, 34.6f)));
        for (float a = 50f; a < 106f; a += 5.2f) Fence(rim, mats, a, 34.3f);
        for (float a = 140f; a < 200f; a += 5.2f) Fence(rim, mats, a, 34.3f);

        // ---------- terraces: rails, carts, mine entrances, lamps ----------
        var mine = Group("Mine Works", world);
        var railMat = T.PropMaterial(Props, "Crane", false);
        Rails(mine, 29.5f, 158f, 18f);
        Rails(mine, 22.5f, 104f, -22f);
        Rails(mine, 15.5f, 252f, 176f);
        foreach (var (a, f) in new[] { (126f, 29.5f), (118f, 29.5f), (76f, 22.5f), (204f, 15.5f) })
            Place("Cart", mine, mats, At(a, f), size: 1.9f, face: Tangent(a));
        var portalIn = Entrance(mine, mats, 2, 215f, true);
        Entrance(mine, mats, 3, 160f, false);
        Entrance(mine, mats, 4, 95f, false);
        Entrance(mine, mats, 1, 250f, false);
        foreach (var (a, f) in new[] { (222f, 17.2f), (167f, 24.2f), (ChannelAngle + 9f, 15.5f), (ChannelAngle - 9f, 29.5f), (318f, 11f) })
            Lamp(mine, mats, At(a, f), Inward(At(a, f)));

        // ---------- the pool: wheel, outflow pipe, crate deck ----------
        var shore = Group("Shore", world);
        Place("Wheel", shore, mats, At(300f, 10.6f), height: 5.5f, face: Tangent(300f));
        Place("Pipe", shore, mats, At(287f, 11.2f), size: 3.4f, face: Inward(At(287f, 11.2f)));
        var deck = Place("Deck", shore, mats, At(328f, 15.5f), size: 4.2f, yaw: 15f);
        FitHeightKeep(deck, 1.6f);
        var dtop = T.Bounds(deck).max.y;
        Place("Crates", shore, mats, new Vector3(T.Bounds(deck).center.x, dtop, T.Bounds(deck).center.z), size: 2.2f, yaw: 40f);

        // ---------- dressing: boulders at wall feet, shrubs ----------
        var dress = Group("Dressing", world);
        for (int k = 1; k < Edge.Length; k++)
            for (int i = 0; i < 11; i++)
            {
                float a = rng.Next(360);
                if (Blocked(a, Edge[k])) continue;
                var n = rng.Next(2) == 0 ? "RockCluster" : "SlateBoulder";
                Place(n, dress, mats, At(a, Edge[k] - 1.1f, -0.15f), size: 1.4f + (float)rng.NextDouble() * 1.6f, yaw: rng.Next(360));
            }
        for (int i = 0; i < 60; i++)
        {
            float a = rng.Next(360);
            int band = rng.Next(5);
            float f = band == 4 ? 35.5f + (float)rng.NextDouble() * 18f : (Edge[band] + Edge[band + 1]) * 0.5f + ((float)rng.NextDouble() - 0.5f) * 3f;
            if (band == 0) f = 10.5f;
            if (Blocked(a, f) || Mathf.Abs(Mathf.DeltaAngle(a, ChannelAngle)) < 8f) continue;
            Place("Shrub", dress, mats, At(a, f, -0.1f), size: 1f + (float)rng.NextDouble() * 1.2f, yaw: rng.Next(360));
        }

        // the rim beyond the camp: scattered shrubs and boulders so it is not a bare plain
        for (int i = 0; i < 90; i++)
        {
            float a = rng.Next(360), f = 35.5f + (float)rng.NextDouble() * 40f;
            var p = At(a, f, -0.1f);
            if (p.x < XMin + 1f || p.x > XMax - 1f || p.z < ZMin + 1f || p.z > ZMax - 1f || Blocked(a, f)) continue;
            if (i % 3 == 0) Place(i % 2 == 0 ? "SlateBoulder" : "RockCluster", dress, mats, p, size: 1.2f + (float)rng.NextDouble() * 2.4f, yaw: rng.Next(360));
            else Place("Shrub", dress, mats, p, size: 1f + (float)rng.NextDouble() * 1.4f, yaw: rng.Next(360));
        }

        // ---------- panorama, light, fog, post ----------
        var sky = Group("Panorama", world);
        sky.position = new Vector3(Centre.x, Level[5], Centre.y);
        T.Ring(sky, $"{StageArt}/01-Far-Background.png", radius: 190f, repeats: 3, bottom: -30f, cutout: false);
        T.Ring(sky, $"{StageArt}/02-Near-Background.png", radius: 95f, repeats: 4, bottom: -6f, cutout: true);
        var sun = new GameObject("Sun").AddComponent<Light>();
        sun.type = LightType.Directional; sun.intensity = 1.25f; sun.color = new Color(1f, 0.88f, 0.72f);
        sun.shadows = LightShadows.Soft; sun.shadowStrength = 0.7f;
        sun.transform.rotation = Quaternion.Euler(42f, -30f, 0f);
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.6f, 0.68f, 0.85f);
        RenderSettings.ambientEquatorColor = new Color(0.66f, 0.54f, 0.42f);
        RenderSettings.ambientGroundColor = new Color(0.38f, 0.28f, 0.2f);
        RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = new Color(0.74f, 0.78f, 0.86f); RenderSettings.fogStartDistance = 40f; RenderSettings.fogEndDistance = 300f;
        var volume = new GameObject("Post Processing").AddComponent<Volume>();
        volume.isGlobal = true; volume.sharedProfile = Profile();

        // ---------- the mine cavern ----------
        var (mineArrive, portalOut) = BuildMine(Group("Ore Mill Cavern", world), mats);

        // ---------- player ----------
        var spawn = At(84f, 36.2f, 0.05f);   // between the tower and the tent, facing the bowl
        var scout = Player(spawn, Quaternion.LookRotation(Inward(spawn)));
        var quarryReturn = new GameObject("Quarry Return").transform; quarryReturn.SetParent(world);
        quarryReturn.position = portalIn.position + Inward(portalIn.position) * 2.2f + Vector3.up * 0.05f;
        quarryReturn.rotation = Quaternion.LookRotation(Inward(portalIn.position));
        Link(portalIn, mineArrive);
        Link(portalOut, quarryReturn);
        if (File.Exists("Assets/Tinboots/Characters/Gunner/Gunner.fbx")) T.PlaceGunner(At(90f, 36.5f, 0.05f));

        Directory.CreateDirectory("Assets/Tinboots/Scenes");
        EditorSceneManager.SaveScene(scene, "Assets/Tinboots/Scenes/QuarryLevel.unity");
        AssetDatabase.SaveAssets();
        return "quarry level built" + (missing.Count > 0 ? ", missing props: " + string.Join(",", missing) : "");
    }

    static void AddRamp(int k, float a0, int sign)
    {
        float edge = Edge[k];
        float span = RampSpan(edge, a0, 15f, sign);
        Ramps.Add(new Ramp { edge = edge, a0 = a0, a1 = a0 + span, hi = Level[k + 1], lo = Level[k] });
    }

    static bool Blocked(float a, float f)
    {
        foreach (var r in Ramps)
        {
            float t = Mathf.DeltaAngle(r.a0, a) / Mathf.DeltaAngle(r.a0, r.a1);
            if (t > -0.15f && t < 1.15f && Mathf.Abs(f - r.edge) < 3.5f) return true;
        }
        return Mathf.Abs(Mathf.DeltaAngle(a, ChannelAngle)) < 6f;
    }

    // ---------- terrain mesh: flat dirt tops, rock walls, in chunks ----------
    static void BuildTerrain(Transform parent, Material top, Material wall)
    {
        int nx = Mathf.CeilToInt((XMax - XMin) / Cell), nz = Mathf.CeilToInt((ZMax - ZMin) / Cell);
        var hs = new float[nx + 1, nz + 1];
        for (int i = 0; i <= nx; i++) for (int j = 0; j <= nz; j++) hs[i, j] = Height(XMin + i * Cell, ZMin + j * Cell);
        Vector3 P(int i, int j) => new(XMin + i * Cell, hs[i, j], ZMin + j * Cell);
        Vector3 N(int i, int j)
        {
            int i0 = Mathf.Max(i - 1, 0), i1 = Mathf.Min(i + 1, nx), j0 = Mathf.Max(j - 1, 0), j1 = Mathf.Min(j + 1, nz);
            return new Vector3(-(hs[i1, j] - hs[i0, j]) / ((i1 - i0) * Cell), 1f, -(hs[i, j1] - hs[i, j0]) / ((j1 - j0) * Cell)).normalized;
        }
        const int C = 48;
        int chunk = 0;
        for (int ci = 0; ci < nx; ci += C)
            for (int cj = 0; cj < nz; cj += C)
            {
                var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>();
                var tTop = new List<int>(); var tWall = new List<int>();
                for (int i = ci; i < Mathf.Min(ci + C, nx); i++)
                    for (int j = cj; j < Mathf.Min(cj + C, nz); j++)
                    {
                        // two triangles, split along the shorter diagonal so walls stay crisp
                        bool flip = Mathf.Abs(hs[i, j] - hs[i + 1, j + 1]) > Mathf.Abs(hs[i + 1, j] - hs[i, j + 1]);
                        var tris = flip
                            ? new[] { (i, j), (i, j + 1), (i + 1, j), (i + 1, j), (i, j + 1), (i + 1, j + 1) }
                            : new[] { (i, j), (i, j + 1), (i + 1, j + 1), (i, j), (i + 1, j + 1), (i + 1, j) };
                        for (int t = 0; t < 6; t += 3)
                        {
                            var a = P(tris[t].Item1, tris[t].Item2); var b = P(tris[t + 1].Item1, tris[t + 1].Item2); var c = P(tris[t + 2].Item1, tris[t + 2].Item2);
                            var fn = Vector3.Cross(b - a, c - a).normalized;
                            bool flat = fn.y > 0.8f;
                            var list = flat ? tTop : tWall;
                            for (int q = 0; q < 3; q++)
                            {
                                var (ii, jj) = tris[t + q]; var p = P(ii, jj);
                                list.Add(v.Count); v.Add(p);
                                n.Add(flat ? N(ii, jj) : Vector3.Slerp(N(ii, jj), fn, 0.5f));
                                uv.Add(flat ? new Vector2(p.x, p.z) : Mathf.Abs(fn.x) > Mathf.Abs(fn.z) ? new Vector2(p.z, p.y) : new Vector2(p.x, p.y));
                            }
                        }
                    }
                var mesh = new Mesh { name = $"Terrain {chunk}", indexFormat = IndexFormat.UInt32 };
                mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv);
                mesh.subMeshCount = 2; mesh.SetTriangles(tTop, 0); mesh.SetTriangles(tWall, 1);
                mesh.RecalculateBounds();
                var path = $"{Gen}/Terrain{chunk}.asset";
                AssetDatabase.DeleteAsset(path); AssetDatabase.CreateAsset(mesh, path);
                var go = new GameObject(mesh.name); go.transform.SetParent(parent, false); go.isStatic = true;
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterials = new[] { top, wall };
                go.AddComponent<MeshCollider>().sharedMesh = mesh;
                chunk++;
            }
    }

    // ---------- the cascade: a water surface per terrace in the channel and a fall at each wall ----------
    static void BuildCascade(Transform parent, Material pool, Material fall)
    {
        var d2 = AngleDir(ChannelAngle); var dir = new Vector3(d2.x, 0f, d2.y); var side = new Vector3(-d2.y, 0f, d2.x);
        Vector3 Line(float s) => new Vector3(Centre.x, 0f, Centre.y) + dir * s;
        float FAt(float s) { var p = Line(s); return F(p.x, p.z); }
        // where each terrace edge crosses the channel line
        var cross = new float[Edge.Length];
        for (int k = 0; k < Edge.Length; k++)
        {
            float s = 0f; while (FAt(s) < Edge[k] && s < 80f) s += 0.05f;
            cross[k] = s;
        }
        for (int k = 2; k <= 4; k++)   // L1, L2, L3 channel water, each from its inner wall to its outer wall
        {
            float y = Level[k] - 0.3f;
            float s0 = cross[k - 1] - 0.2f, s1 = (k == 4 ? cross[4] - 0.5f : cross[k]) + 0.2f;
            var c = Line((s0 + s1) * 0.5f); c.y = y;
            Quad(parent, $"Channel L{k - 1}", c, dir * (s1 - s0), side * (ChannelHalf * 2f + 0.3f), pool, 0.25f);
        }
        // falls: rim pipe -> L3, L3 -> L2, L2 -> L1, L1 -> pool
        for (int k = 1; k <= 4; k++)
        {
            float upper = k == 4 ? Level[5] - 0.6f : Level[k + 1] - 0.3f;
            float lower = k == 1 ? -0.15f : Level[k] - 0.3f;
            var p = Line(cross[k] - 0.42f);
            Fall(parent, $"Fall {k}", p, side, ChannelHalf * 2f - 0.2f, upper, lower, dir, fall);
        }
    }

    static void Fall(Transform parent, string name, Vector3 at, Vector3 side, float width, float top, float bottom, Vector3 outward, Material m)
    {
        // a slightly bowed sheet: leaves the lip outward then drops
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
        const int rows = 8;
        for (int r = 0; r <= rows; r++)
        {
            float t = r / (float)rows;
            float y = Mathf.Lerp(top, bottom, t);
            float push = -Mathf.Sin(t * Mathf.PI * 0.5f) * 0.35f;   // toward the lower terrace
            var c = at + outward * push; c.y = y;
            v.Add(c - side * width * 0.5f); v.Add(c + side * width * 0.5f);
            uv.Add(new Vector2(0f, t * (top - bottom) * 0.4f)); uv.Add(new Vector2(width * 0.4f, t * (top - bottom) * 0.4f));
            if (r < rows) { int i = r * 2; tri.AddRange(new[] { i, i + 1, i + 2, i + 1, i + 3, i + 2 }); }
        }
        var mesh = new Mesh { name = name }; mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(tri, 0); mesh.RecalculateBounds(); mesh.RecalculateNormals();
        var path = $"{Gen}/{name.Replace(' ', '_')}.asset";
        AssetDatabase.DeleteAsset(path); AssetDatabase.CreateAsset(mesh, path);
        var go = new GameObject(name); go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = m; mr.shadowCastingMode = ShadowCastingMode.Off;
    }

    static void Quad(Transform parent, string name, Vector3 centre, Vector3 a, Vector3 b, Material m, float uvScale)
    {
        var v = new[] { centre - a * 0.5f - b * 0.5f, centre + a * 0.5f - b * 0.5f, centre - a * 0.5f + b * 0.5f, centre + a * 0.5f + b * 0.5f };
        var uv = new Vector2[4]; for (int i = 0; i < 4; i++) uv[i] = new Vector2(v[i].x, v[i].z) * uvScale;
        var mesh = new Mesh { name = name, vertices = v, uv = uv, triangles = new[] { 0, 2, 1, 1, 2, 3 } };
        mesh.RecalculateNormals(); mesh.RecalculateBounds();
        var path = $"{Gen}/{name.Replace(' ', '_')}.asset";
        AssetDatabase.DeleteAsset(path); AssetDatabase.CreateAsset(mesh, path);
        var go = new GameObject(name); go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = m; mr.shadowCastingMode = ShadowCastingMode.Off;
    }

    // ---------- props ----------
    // spawn, turn so the model's front (+Z) faces `face` (or by yaw), put its base at p
    static GameObject Place(string name, Transform parent, Dictionary<string, (string path, Material mat)> mats, Vector3 p,
        float size = 0f, float height = 0f, float yaw = 0f, Vector3 face = default)
    {
        float y = face != default ? Mathf.Atan2(face.x, face.z) * Mathf.Rad2Deg : yaw;
        var go = T.Spawn(name, parent, mats, size: size, height: height, yaw: y);
        T.SetBase(go, p);
        return go;
    }

    // a bridge across the channel on band f, its long axis along the terrace, deck at y
    static void Bridge(string name, Transform parent, Dictionary<string, (string path, Material mat)> mats, float f, float y, float length)
    {
        var at = At(ChannelAngle, f);
        var go = T.Spawn(name, parent, mats, size: length);
        if (go.GetComponentInChildren<Renderer>() == null) return;
        var b = T.Bounds(go);
        var tan = Tangent(ChannelAngle);
        float yaw = b.size.x >= b.size.z ? Mathf.Atan2(-tan.z, tan.x) * Mathf.Rad2Deg : Mathf.Atan2(tan.x, tan.z) * Mathf.Rad2Deg;
        go.transform.rotation = Quaternion.Euler(0f, yaw, 0f) * go.transform.rotation;
        T.SetBase(go, new Vector3(at.x, y, at.z), top: true);
        T.SurfaceTo(go, y + 0.02f);
    }

    static void Fence(Transform parent, Dictionary<string, (string path, Material mat)> mats, float a, float f)
    {
        var p = At(a, f);
        var go = T.Spawn("Fence", parent, mats, size: 3.1f);
        if (go.GetComponentInChildren<Renderer>() == null) return;
        var b = T.Bounds(go); var tan = Tangent(a);
        float yaw = b.size.x >= b.size.z ? Mathf.Atan2(-tan.z, tan.x) * Mathf.Rad2Deg : Mathf.Atan2(tan.x, tan.z) * Mathf.Rad2Deg;
        go.transform.rotation = Quaternion.Euler(0f, yaw, 0f) * go.transform.rotation;
        T.SetBase(go, p + Vector3.down * 0.05f);
    }

    static void Lamp(Transform parent, Dictionary<string, (string path, Material mat)> mats, Vector3 p, Vector3 face)
    {
        var go = Place("Lamp", parent, mats, p, height: 3.2f, face: face);
        if (go.GetComponentInChildren<Renderer>() == null) return;
        var b = T.Bounds(go);
        Glow(go.transform, new Vector3(b.center.x, b.min.y + b.size.y * 0.66f, b.center.z) + face * 0.0f, 0.32f);
    }

    // mine entrance in the wall above level k (k = 1 shore .. 4 L3), facing the pool; returns the portal trigger if live
    static Transform Entrance(Transform parent, Dictionary<string, (string path, Material mat)> mats, int k, float a, bool live)
    {
        var p = At(a, Edge[k] + 0.55f);
        p.y = Level[k];
        var face = Inward(p);
        var go = Place("Tunnel", parent, mats, p, size: 5f, face: face);
        var b = T.Bounds(go);
        var dark = GameObject.CreatePrimitive(PrimitiveType.Cube); dark.name = "Entrance Dark"; dark.transform.SetParent(go.transform, true);
        dark.transform.position = new Vector3(b.center.x, b.min.y + b.size.y * 0.38f, b.center.z) + face * (b.size.z * 0.12f);
        dark.transform.rotation = Quaternion.LookRotation(face);
        dark.transform.localScale = new Vector3(b.size.x * 0.48f / go.transform.lossyScale.x, b.size.y * 0.72f / go.transform.lossyScale.y, 0.1f / go.transform.lossyScale.z);
        dark.GetComponent<MeshRenderer>().sharedMaterial = Flat("EntranceDark", new Color(0.04f, 0.03f, 0.025f));
        Object.DestroyImmediate(dark.GetComponent<Collider>());
        if (!live) return go.transform;
        var trigger = new GameObject("Mine Portal"); trigger.transform.SetParent(go.transform, true);
        trigger.transform.position = dark.transform.position + face * 1.5f;   // in front of the opening: the tunnel model is solid behind its frame
        trigger.transform.rotation = dark.transform.rotation;
        var box = trigger.AddComponent<BoxCollider>(); box.isTrigger = true; box.size = new Vector3(2.4f, 2.8f, 1.8f);
        T.AddComponent(trigger, "Tinboots.Gameplay.World.Portal");
        return trigger.transform;
    }

    static void Link(Transform portal, Transform exit)
    {
        var c = portal.GetComponent("Tinboots.Gameplay.World.Portal") ?? T.AddComponent(portal.gameObject, "Tinboots.Gameplay.World.Portal");
        var so = new SerializedObject(c); so.FindProperty("exit").objectReferenceValue = exit; so.ApplyModifiedPropertiesWithoutUndo();
    }

    static void FitHeightKeep(GameObject go, float h) { var p = T.Bounds(go); T.FitHeight(go, h); T.SetBase(go, new Vector3(p.center.x, p.min.y, p.center.z)); }

    // ---------- rails: sleepers and two rusty rails following a terrace arc, sitting on whatever is below ----------
    static void Rails(Transform parent, float f, float a0, float a1)
    {
        var pts = new List<Vector3>();
        var p0 = At(a0, f); float r = new Vector2(p0.x - Centre.x, p0.z - Centre.y).magnitude;
        int steps = Mathf.CeilToInt(Mathf.Abs(Mathf.DeltaAngle(a0, a1) * Mathf.Deg2Rad * r) / 0.6f);
        float span = a1 - a0;
        for (int i = 0; i <= steps; i++)
        {
            var p = At(a0 + span * i / steps, f);
            if (Physics.Raycast(p + Vector3.up * 3f, Vector3.down, out var hit, 8f)) p.y = hit.point.y;
            pts.Add(p + Vector3.up * 0.03f);
        }
        var wood = Flat("RailSleeper", new Color(0.45f, 0.28f, 0.16f));
        var iron = Flat("RailIron", new Color(0.42f, 0.26f, 0.18f));
        var sv = new List<CombineInstance>(); var rv = new List<CombineInstance>();
        var cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
        for (int i = 0; i < pts.Count - 1; i++)
        {
            var a = pts[i]; var b = pts[i + 1]; var fwd = (b - a); float len = fwd.magnitude; if (len < 0.01f) continue;
            var rot = Quaternion.LookRotation(fwd / len, Vector3.up); var mid = (a + b) * 0.5f;
            sv.Add(new CombineInstance { mesh = cube, transform = Matrix4x4.TRS(mid + Vector3.up * 0.05f, rot, new Vector3(1.5f, 0.1f, 0.24f)) });
            foreach (float s in new[] { -0.5f, 0.5f })
                rv.Add(new CombineInstance { mesh = cube, transform = Matrix4x4.TRS(mid + rot * new Vector3(s, 0.16f, 0f), rot, new Vector3(0.08f, 0.1f, len + 0.02f)) });
        }
        void Make(string n, List<CombineInstance> parts, Material m)
        {
            var mesh = new Mesh { name = n, indexFormat = IndexFormat.UInt32 }; mesh.CombineMeshes(parts.ToArray(), true, true);
            var path = $"{Gen}/{n.Replace(' ', '_')}.asset"; AssetDatabase.DeleteAsset(path); AssetDatabase.CreateAsset(mesh, path);
            var go = new GameObject(n); go.transform.SetParent(parent, false); go.isStatic = true;
            go.AddComponent<MeshFilter>().sharedMesh = mesh; go.AddComponent<MeshRenderer>().sharedMaterial = m;
        }
        Make($"Sleepers {f}", sv, wood); Make($"Rails {f}", rv, iron);
    }

    // ---------- the ore-mill cavern: drift, two ledges over a teal chasm, plank bridge, crusher ----------
    static (Transform arrive, Transform portalOut) BuildMine(Transform root, Dictionary<string, (string path, Material mat)> mats)
    {
        root.position = Mine;
        var rock = TiledMaterial("CaveRock", "Cave", 0.2f, new Color(1f, 1f, 1f));
        rock.SetColor("_ShadeColor", new Color(0.42f, 0.66f, 0.7f)); rock.SetColor("_LightTint", new Color(0.55f, 0.72f, 0.78f)); rock.SetFloat("_Ambient", 0.6f);   // underground: sunlight must not read
        var M = Mine;
        void B(string n, Vector3 min, Vector3 max) => Box(root, n, M + min, M + max, rock);
        // drift (corridor) from z 0 to 18
        B("Drift Floor", new(-2.2f, -1f, -1f), new(2.2f, 0f, 18f));
        B("Drift Wall W", new(-3f, 0f, -1f), new(-2.2f, 4.2f, 18f));
        B("Drift Wall E", new(2.2f, 0f, -1f), new(3f, 4.2f, 18f));
        B("Drift Roof", new(-3f, 3.8f, -1f), new(3f, 4.6f, 18f));
        B("Drift End", new(-3f, 0f, -1.8f), new(3f, 4.6f, -1f));
        // cavern: x -16..16, z 18..46, chasm z 24..36
        B("Ledge A", new(-16f, -21f, 18f), new(16f, 0f, 24f));
        B("Ledge B", new(-16f, -21f, 36f), new(16f, 0f, 46f));
        B("Chasm Floor", new(-16f, -22f, 24f), new(16f, -21f, 36f));
        B("Wall W", new(-17f, -22f, 17f), new(-16f, 15f, 47f));
        B("Wall E", new(16f, -22f, 17f), new(17f, 15f, 47f));
        B("Wall Back", new(-17f, -22f, 46f), new(17f, 15f, 47f));
        B("Wall Front W", new(-17f, 0f, 17f), new(-2.2f, 15f, 18f));
        B("Wall Front E", new(2.2f, 0f, 17f), new(17f, 15f, 18f));
        B("Wall Front Top", new(-2.2f, 3.8f, 17f), new(2.2f, 15f, 18f));
        B("Roof", new(-17f, 14f, 17f), new(17f, 15f, 47f));

        var water = WaterMaterial("ShaftWater", false, new Color(0.05f, 0.35f, 0.38f, 0.9f), new Color(0.25f, 0.85f, 0.8f, 0.8f));
        var fall = WaterMaterial("ShaftFall", true, new Color(0.15f, 0.55f, 0.6f, 0.8f), new Color(0.6f, 0.95f, 0.92f, 0.85f));
        Quad(root, "Shaft Water", M + new Vector3(0f, -20.2f, 30f), Vector3.right * 32f, Vector3.forward * 12f, water, 0.2f);
        Fall(root, "Shaft Fall W", M + new Vector3(-15.6f, 0f, 29f), Vector3.forward, 4f, 13f, -20.2f, Vector3.right, fall);
        Fall(root, "Shaft Fall E", M + new Vector3(15.6f, 0f, 33f), Vector3.forward, 2.5f, 6f, -20.2f, Vector3.left, fall);

        // timber sets along the drift, each with a lantern glow
        for (int i = 0; i < 6; i++)
        {
            var go = Place("Frame", root, mats, M + new Vector3(0f, -0.35f, 1.5f + i * 3f), height: 4.1f, yaw: 0f);   // its white base plate sinks under the floor
            if (go.GetComponentInChildren<Renderer>() == null) continue;
            var b = T.Bounds(go);
            if (b.size.x < 4.2f) { var s = go.transform.localScale; s.x *= 4.3f / b.size.x; go.transform.localScale = s; T.SetBase(go, M + new Vector3(0f, -0.35f, 1.5f + i * 3f)); b = T.Bounds(go); }
            Glow(go.transform, new Vector3(b.center.x, b.min.y + b.size.y * 0.72f, b.center.z), 0.3f);
        }
        Place("Crates", root, mats, M + new Vector3(-1.5f, 0f, 6f), size: 1.4f, yaw: 20f);
        Place("Crystal", root, mats, M + new Vector3(1.8f, 0.2f, 10f), size: 1.3f, yaw: 200f);

        // plank bridge over the chasm (two sections), a bucket swinging below it
        foreach (float z in new[] { 26.9f, 33.1f })
        {
            var go = T.Spawn("PlankBridge", root, mats, size: 6.4f);
            if (go.GetComponentInChildren<Renderer>() == null) continue;
            var b = T.Bounds(go);
            float yaw = b.size.x >= b.size.z ? 90f : 0f;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f) * go.transform.rotation;
            T.SetBase(go, M + new Vector3(0f, 0f, z), top: true);
            T.SurfaceTo(go, M.y + 0.02f);
        }
        var bucket = Place("Bucket", root, mats, M + new Vector3(1.9f, -3.2f, 30f), height: 2.6f, yaw: 30f);
        if (bucket.GetComponentInChildren<Renderer>() != null)
        {
            var pivot = new GameObject("Bucket Pivot").transform; pivot.SetParent(root, true);
            pivot.position = new Vector3(bucket.transform.position.x, T.Bounds(bucket).max.y, bucket.transform.position.z);
            bucket.transform.SetParent(pivot, true);
            T.AddComponent(pivot.gameObject, "Tinboots.Gameplay.World.Sway");
            foreach (var c in bucket.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
        }

        // crusher on a tall timber scaffold in the chasm
        var scaffold = Place("Deck", root, mats, M + new Vector3(9f, -20.5f, 30f), size: 7f, yaw: 0f);
        if (scaffold.GetComponentInChildren<Renderer>() != null) { T.FitHeight(scaffold, 14.5f); T.SetBase(scaffold, M + new Vector3(9f, -20.5f, 30f)); }
        Place("Crusher", root, mats, M + new Vector3(9f, -6f, 30f), size: 6.8f, yaw: -90f);
        Place("Wheel", root, mats, M + new Vector3(-9f, -20.6f, 30f), height: 6f, yaw: 90f);

        // ledges: crystals, crates, cart, lamps, the way back
        foreach (var (x, z, s) in new[] { (-14f, 20f, 1.8f), (14.5f, 21f, 1.4f), (-14.5f, 44f, 2f), (13.5f, 44.5f, 1.5f), (-8f, 45f, 1.2f) })
            Place("Crystal", root, mats, M + new Vector3(x, 0f, z), size: s, yaw: x * 13f);
        Place("Crates", root, mats, M + new Vector3(-6f, 0f, 39f), size: 2f, yaw: 15f);
        Place("Cart", root, mats, M + new Vector3(6f, 0f, 40f), size: 2f, yaw: 90f);
        Lamp(root, mats, M + new Vector3(-3.4f, 0f, 22.6f), Vector3.forward);
        Lamp(root, mats, M + new Vector3(3.4f, 0f, 37.4f), Vector3.back);
        var back = Place("Tunnel", root, mats, M + new Vector3(0f, 0f, 45f), size: 5f, face: Vector3.back);
        var bb = T.Bounds(back);
        var dark = GameObject.CreatePrimitive(PrimitiveType.Cube); dark.name = "Exit Dark"; dark.transform.SetParent(back.transform, true);
        dark.transform.position = new Vector3(bb.center.x, bb.min.y + bb.size.y * 0.38f, bb.min.z + bb.size.z * 0.4f);
        dark.transform.localScale = Vector3.one; dark.transform.rotation = Quaternion.identity;
        dark.transform.localScale = new Vector3(bb.size.x * 0.48f / back.transform.lossyScale.x, bb.size.y * 0.72f / back.transform.lossyScale.y, 0.1f / back.transform.lossyScale.z);
        dark.GetComponent<MeshRenderer>().sharedMaterial = Flat("EntranceDark", new Color(0.04f, 0.03f, 0.025f));
        Object.DestroyImmediate(dark.GetComponent<Collider>());
        var trigger = new GameObject("Quarry Portal"); trigger.transform.SetParent(root, true);
        trigger.transform.position = dark.transform.position + Vector3.back * 1.5f;
        var box = trigger.AddComponent<BoxCollider>(); box.isTrigger = true; box.size = new Vector3(2.4f, 2.8f, 1.8f);
        T.AddComponent(trigger, "Tinboots.Gameplay.World.Portal");

        var arrive = new GameObject("Mine Arrive").transform; arrive.SetParent(root, false);
        arrive.position = M + new Vector3(0f, 0.05f, 1.2f); arrive.rotation = Quaternion.identity;
        return (arrive, trigger.transform);
    }

    static void Box(Transform parent, string name, Vector3 min, Vector3 max, Material m)
    {
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>(); var n = new List<Vector3>();
        void Face(Vector3 o, Vector3 u, Vector3 w, Vector3 normal)
        {
            int i = v.Count;
            foreach (var c in new[] { o, o + u, o + w, o + u + w })
            {
                v.Add(c - min); n.Add(normal);
                uv.Add(Mathf.Abs(normal.y) > 0.5f ? new Vector2(c.x, c.z) : Mathf.Abs(normal.x) > 0.5f ? new Vector2(c.z, c.y) : new Vector2(c.x, c.y));
            }
            tri.AddRange(new[] { i, i + 1, i + 2, i + 2, i + 1, i + 3 });
        }
        var s = max - min;
        Face(new Vector3(min.x, max.y, min.z), Vector3.forward * s.z, Vector3.right * s.x, Vector3.up);
        Face(min, Vector3.right * s.x, Vector3.forward * s.z, Vector3.down);
        Face(min, Vector3.up * s.y, Vector3.right * s.x, Vector3.back);
        Face(new Vector3(min.x, min.y, max.z), Vector3.right * s.x, Vector3.up * s.y, Vector3.forward);
        Face(min, Vector3.forward * s.z, Vector3.up * s.y, Vector3.left);
        Face(new Vector3(max.x, min.y, min.z), Vector3.up * s.y, Vector3.forward * s.z, Vector3.right);
        var mesh = new Mesh { name = name }; mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv); mesh.SetTriangles(tri, 0); mesh.RecalculateBounds();
        var path = $"{Gen}/Cave_{name.Replace(' ', '_')}.asset"; AssetDatabase.DeleteAsset(path); AssetDatabase.CreateAsset(mesh, path);
        var go = new GameObject(name); go.transform.SetParent(parent, true); go.transform.position = min; go.isStatic = true;
        go.AddComponent<MeshFilter>().sharedMesh = mesh; go.AddComponent<MeshRenderer>().sharedMaterial = m;
        go.AddComponent<BoxCollider>();
    }

    // ---------- glow, materials, player, post ----------
    static void Glow(Transform parent, Vector3 at, float size)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Sphere); g.name = "Lantern Glow";
        Object.DestroyImmediate(g.GetComponent<Collider>());
        g.transform.SetParent(parent, true); g.transform.position = at; g.transform.rotation = Quaternion.identity;
        var ls = parent.lossyScale; g.transform.localScale = new Vector3(size / ls.x, size / ls.y, size / ls.z);
        var mr = g.GetComponent<MeshRenderer>(); mr.shadowCastingMode = ShadowCastingMode.Off;
        var path = $"{Dir}/LanternGlow.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Unlit")); AssetDatabase.CreateAsset(m, path); }
        m.SetColor("_BaseColor", new Color(1f, 0.72f, 0.3f) * 3.2f);
        mr.sharedMaterial = m;
    }

    static Material TiledMaterial(string name, string tex, float tiling, Color tint)
    {
        var tpath = $"{Dir}/Textures/{tex}.png";
        var ti = (TextureImporter)AssetImporter.GetAtPath(tpath);
        if (ti != null && (ti.wrapMode != TextureWrapMode.Repeat || ti.maxTextureSize != 1024)) { ti.wrapMode = TextureWrapMode.Repeat; ti.maxTextureSize = 1024; ti.SaveAndReimport(); }
        var path = $"{Dir}/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(Shader.Find("Tinboots/PaintedLit")); AssetDatabase.CreateAsset(m, path); }
        m.shader = Shader.Find("Tinboots/PaintedLit");
        m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(tpath));
        m.SetTextureScale("_BaseMap", Vector2.one * tiling);
        m.SetColor("_BaseColor", tint);
        m.SetFloat("_OutlineWidth", 0f); m.SetShaderPassEnabled("SRPDefaultUnlit", false);
        m.SetFloat("_Softness", 0.35f);
        EditorUtility.SetDirty(m);
        return m;
    }

    static Material WaterMaterial(string name, bool isFall, Color? deep = null, Color? shallow = null)
    {
        var path = $"{Dir}/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(Shader.Find("Tinboots/PaintedWater")); AssetDatabase.CreateAsset(m, path); }
        m.shader = Shader.Find("Tinboots/PaintedWater");
        m.SetFloat("_Fall", isFall ? 1f : 0f);
        m.SetVector("_Flow", isFall ? new Vector4(0f, 0.5f, 0f, 0f) : new Vector4(0.04f, 0.07f, 0f, 0f));
        m.SetFloat("_Scale", isFall ? 2.2f : 1.4f);
        if (deep.HasValue) m.SetColor("_Deep", deep.Value);
        if (shallow.HasValue) m.SetColor("_Shallow", shallow.Value);
        EditorUtility.SetDirty(m);
        return m;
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

    static Transform Group(string name, Transform parent) => T.Group(name, parent);

    static GameObject Player(Vector3 at, Quaternion rot)
    {
        var scout = PlayerCharacter.Spawn(at, rot);
        var cc = scout.AddComponent<CharacterController>();
        cc.height = 1.8f; cc.radius = 0.28f; cc.center = new Vector3(0f, 0.92f, 0f); cc.skinWidth = 0.02f; cc.stepOffset = 0.3f; cc.slopeLimit = 50f;

        var camGo = new GameObject("Main Camera"); camGo.tag = "MainCamera";
        var cam = camGo.AddComponent<Camera>();
        cam.fieldOfView = 55f; cam.nearClipPlane = 0.1f; cam.farClipPlane = 600f;
        cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.42f, 0.62f, 0.9f);
        var camData = camGo.AddComponent<UniversalAdditionalCameraData>();
        camData.renderPostProcessing = true;
        camData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        camData.antialiasingQuality = AntialiasingQuality.High;
        camGo.transform.position = at + rot * new Vector3(0f, 2.2f, -5f);

        var tp = T.AddComponent(scout, "Tinboots.Gameplay.Player.ThirdPersonController");
        var so = new SerializedObject(tp); so.FindProperty("cameraRig").objectReferenceValue = camGo.transform; so.ApplyModifiedPropertiesWithoutUndo();
        T.AddComponent(scout, "Tinboots.Gameplay.Player.SpringChain");
        T.AddComponent(scout, "Tinboots.Gameplay.World.FallRespawn");
        var chase = T.AddComponent(camGo, "Tinboots.Gameplay.Player.ChaseCamera");
        so = new SerializedObject(chase); so.FindProperty("target").objectReferenceValue = scout.transform; so.ApplyModifiedPropertiesWithoutUndo();
        return scout;
    }

    static VolumeProfile Profile()
    {
        var path = $"{Dir}/QuarryLevelPost.asset";
        var p = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
        if (p != null) return p;
        p = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(p, path);
        var c = p.Add<ColorAdjustments>(true); c.saturation.Override(8f); c.postExposure.Override(0.05f);
        var bloom = p.Add<Bloom>(true); bloom.intensity.Override(0.6f); bloom.threshold.Override(1.05f); bloom.scatter.Override(0.65f);
        foreach (var comp in p.components) AssetDatabase.AddObjectToAsset(comp, p);
        EditorUtility.SetDirty(p); AssetDatabase.SaveAssets();
        return p;
    }
}
