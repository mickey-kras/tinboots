using System.Collections.Generic;
using Tinboots.Gameplay;
using Tinboots.Gameplay.Backdrop;
using Tinboots.Gameplay.Grapnel;
using Tinboots.Gameplay.Miner;
using Tinboots.Gameplay.Sandbox;
using Tinboots.Gameplay.Weapons;
using Tinboots.UI;
using Tinboots.Gameplay.Terrain;
using Tinboots.Networking;
using Unity.Netcode;
using Unity.Netcode.Components;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Tinboots.Editor
{
    /// <summary>Builds the terrain sandbox scene from code, so it can be rebuilt at any time.</summary>
    public static class SandboxSceneBuilder
    {
        public const string ScenePath = "Assets/Tinboots/Scenes/Sandbox.unity";
        const string TerrainMaterialPath = "Assets/Tinboots/Gameplay/Terrain/TerrainCells.mat";
        const string FxMaterialPath = "Assets/Tinboots/Gameplay/Terrain/TerrainFx.mat";
        const string BackdropMaterialPath = "Assets/Tinboots/Gameplay/Backdrop/Backdrop.mat";
        const string MinerPrefabPath = "Assets/Tinboots/Gameplay/Miner/Miner.prefab";
        const string MinerPhysicsPath = "Assets/Tinboots/Gameplay/Miner/MinerBody.physicsMaterial2D";
        const string DynamitePrefabPath = "Assets/Tinboots/Gameplay/Weapons/Dynamite.prefab";
        const string DynamitePhysicsPath = "Assets/Tinboots/Gameplay/Weapons/Dynamite.physicsMaterial2D";
        const string NetworkPrefabsPath = "Assets/DefaultNetworkPrefabs.asset";

        [MenuItem("Tinboots/Build Sandbox Scene")]
        public static void Build()
        {
            CharacterRigImporter.ImportAll();
            var terrainMaterial = LoadOrCreateMaterial(TerrainMaterialPath, "Tinboots/TerrainCells");
            var fxMaterial = LoadOrCreateMaterial(FxMaterialPath, "Universal Render Pipeline/2D/Sprite-Unlit-Default");
            EnsureLayer(6, GameLayers.TerrainName);
            EnsureLayer(7, GameLayers.MinerName);
            var dynamitePrefab = BuildDynamitePrefab();
            var minerPrefab = BuildMinerPrefab(fxMaterial, dynamitePrefab);
            var prefabList = RegisterNetworkPrefab(minerPrefab);
            RegisterNetworkPrefab(dynamitePrefab);

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var cameraObject = new GameObject("Main Camera") { tag = "MainCamera" };
            var camera = cameraObject.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 6.5f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.42f, 0.36f, 0.30f); // Placeholder cave backdrop.
            cameraObject.transform.position = new Vector3(0f, 6f, -10f);
            cameraObject.AddComponent<UniversalAdditionalCameraData>();
            cameraObject.AddComponent<MinerCamera>();

            var networkObject = new GameObject("NetworkManager");
            var manager = networkObject.AddComponent<NetworkManager>();
            var transport = networkObject.AddComponent<UnityTransport>();
            // Room for a terrain snapshot (about 80 KB) arriving alongside a burst of gunfire.
            transport.MaxPacketQueueSize = 512;
            transport.MaxSendQueueSize = 512 * 1024;
            manager.NetworkConfig ??= new NetworkConfig();
            manager.NetworkConfig.NetworkTransport = transport;
            manager.NetworkConfig.EnableSceneManagement = true;
            manager.NetworkConfig.PlayerPrefab = minerPrefab;
            manager.NetworkConfig.Prefabs.NetworkPrefabsLists = new List<NetworkPrefabsList> { prefabList };
            networkObject.AddComponent<NetworkBootstrapUI>();

            var terrainObject = new GameObject("Terrain");
            terrainObject.AddComponent<NetworkObject>();
            var view = terrainObject.AddComponent<TerrainView>();
            SetReference(view, "cellMaterial", terrainMaterial);
            var terrain = terrainObject.AddComponent<TerrainNetwork>();
            var fx = terrainObject.AddComponent<TerrainHitFx>();
            SetReference(fx, "fxMaterial", fxMaterial);

            var ballisticsObject = new GameObject("Ballistics");
            ballisticsObject.AddComponent<NetworkObject>();
            var ballistics = ballisticsObject.AddComponent<Ballistics>();
            SetReference(ballistics, "tracerMaterial", fxMaterial);

            new GameObject("HUD").AddComponent<Hud>();

            var backdropObject = new GameObject("Backdrop");
            backdropObject.AddComponent<MeshFilter>();
            backdropObject.AddComponent<MeshRenderer>().sharedMaterial = LoadOrCreateMaterial(BackdropMaterialPath, "Tinboots/Backdrop");
            var backdrop = backdropObject.AddComponent<Backdrop>();
            SetReference(backdrop, "viewCamera", camera);
            SetReference(backdrop, "terrain", terrain);

            var toolsObject = new GameObject("Sandbox Tools");
            var tools = toolsObject.AddComponent<SandboxTools>();
            SetReference(tools, "terrain", terrain);
            SetReference(tools, "viewCamera", camera);

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };

            // Netcode derives an in-scene object's id from its saved scene, so it only gets one
            // once the scene exists on disk. Reopen and save again to store that id.
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            foreach (var root in scene.GetRootGameObjects())
                foreach (var networked in root.GetComponentsInChildren<NetworkObject>(true))
                    EditorUtility.SetDirty(networked);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log($"Built {ScenePath}");
        }

        /// <summary>
        /// The grey placeholder miner: a capsule body moved by its owner, synced to everyone,
        /// with the swinging rope.
        /// </summary>
        static GameObject BuildMinerPrefab(Material lineMaterial, GameObject dynamitePrefab)
        {
            var physics = AssetDatabase.LoadAssetAtPath<PhysicsMaterial2D>(MinerPhysicsPath);
            if (physics == null)
            {
                // No friction, so miners slide along walls instead of sticking to them.
                physics = new PhysicsMaterial2D("MinerBody") { friction = 0f, bounciness = 0f };
                AssetDatabase.CreateAsset(physics, MinerPhysicsPath);
            }

            var root = new GameObject("Miner") { layer = LayerMask.NameToLayer(GameLayers.MinerName) };
            root.AddComponent<NetworkObject>();

            var body = root.AddComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Dynamic;
            body.constraints = RigidbodyConstraints2D.FreezeRotation;
            body.interpolation = RigidbodyInterpolation2D.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            body.sharedMaterial = physics;

            var capsule = root.AddComponent<CapsuleCollider2D>();
            capsule.direction = CapsuleDirection2D.Vertical;
            capsule.size = new Vector2(0.6f, 1.75f);

            var transform = root.AddComponent<NetworkTransform>();
            transform.AuthorityMode = NetworkTransform.AuthorityModes.Owner;
            transform.SyncPositionZ = false;
            transform.SyncRotAngleX = false;
            transform.SyncRotAngleY = false;
            transform.SyncRotAngleZ = false;
            transform.SyncScaleX = false;
            transform.SyncScaleY = false;
            transform.SyncScaleZ = false;
            transform.Interpolate = true;
            root.AddComponent<NetworkRigidbody2D>();

            root.AddComponent<DistanceJoint2D>();
            root.AddComponent<MinerMotor>();
            root.AddComponent<MinerHealth>();
            var weapons = root.AddComponent<MinerWeapons>();
            SetReference(weapons, "dynamitePrefab", dynamitePrefab);
            var rope = root.AddComponent<GrapnelRope>();
            SetReference(rope, "ropeMaterial", lineMaterial);
            var view = root.AddComponent<MinerView>();
            SetReference(view, "lineMaterial", lineMaterial);
            SetReference(view, "roster", AssetDatabase.LoadAssetAtPath<CharacterRoster>(CharacterRigImporter.RosterPath));

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, MinerPrefabPath);
            Object.DestroyImmediate(root);
            return prefab;
        }

        /// <summary>A bouncing stick the server simulates and everyone sees.</summary>
        static GameObject BuildDynamitePrefab()
        {
            var physics = AssetDatabase.LoadAssetAtPath<PhysicsMaterial2D>(DynamitePhysicsPath);
            if (physics == null)
            {
                physics = new PhysicsMaterial2D("Dynamite") { friction = 0.6f, bounciness = 0.35f };
                AssetDatabase.CreateAsset(physics, DynamitePhysicsPath);
            }

            var root = new GameObject("Dynamite");
            root.AddComponent<NetworkObject>();
            var body = root.AddComponent<Rigidbody2D>();
            body.interpolation = RigidbodyInterpolation2D.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            body.sharedMaterial = physics;
            var capsule = root.AddComponent<CapsuleCollider2D>();
            capsule.direction = CapsuleDirection2D.Horizontal;
            capsule.size = new Vector2(0.3f, 0.085f);

            var transform = root.AddComponent<NetworkTransform>();
            transform.AuthorityMode = NetworkTransform.AuthorityModes.Server;
            transform.SyncPositionZ = false;
            transform.SyncRotAngleX = false;
            transform.SyncRotAngleY = false;
            transform.SyncScaleX = false;
            transform.SyncScaleY = false;
            transform.SyncScaleZ = false;
            root.AddComponent<NetworkRigidbody2D>();
            root.AddComponent<Dynamite>();

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, DynamitePrefabPath);
            Object.DestroyImmediate(root);
            return prefab;
        }

        static NetworkPrefabsList RegisterNetworkPrefab(GameObject prefab)
        {
            var list = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>(NetworkPrefabsPath);
            if (list == null)
            {
                list = ScriptableObject.CreateInstance<NetworkPrefabsList>();
                AssetDatabase.CreateAsset(list, NetworkPrefabsPath);
            }
            if (!list.Contains(prefab))
                list.Add(new NetworkPrefab { Prefab = prefab });
            EditorUtility.SetDirty(list);
            return list;
        }

        static void EnsureLayer(int index, string name)
        {
            var tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var layers = tagManager.FindProperty("layers");
            var layer = layers.GetArrayElementAtIndex(index);
            if (layer.stringValue == name)
                return;
            if (!string.IsNullOrEmpty(layer.stringValue))
                throw new System.InvalidOperationException($"Layer {index} is already '{layer.stringValue}', expected '{name}'.");
            layer.stringValue = name;
            tagManager.ApplyModifiedPropertiesWithoutUndo();
        }

        static Material LoadOrCreateMaterial(string path, string shaderName)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null)
                return material;
            var shader = Shader.Find(shaderName);
            if (shader == null)
                throw new System.InvalidOperationException($"Shader not found: {shaderName}");
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        static void SetReference(Object target, string field, Object value)
        {
            var serialized = new SerializedObject(target);
            serialized.FindProperty(field).objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
