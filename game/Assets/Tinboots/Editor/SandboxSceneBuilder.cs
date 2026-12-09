using System.Collections.Generic;
using Tinboots.Gameplay;
using Tinboots.Gameplay.Backdrop;
using Tinboots.Gameplay.Blood;
using Tinboots.Gameplay.Grapnel;
using Tinboots.Gameplay.Match;
using Tinboots.Gameplay.Pickups;
using Tinboots.Gameplay.Miner;
using Tinboots.Gameplay.Sandbox;
using Tinboots.Gameplay.Structures;
using Tinboots.Gameplay.Water;
using Tinboots.Gameplay.Weapons;
using Tinboots.UI;
using Tinboots.UI.Menu;
using Tinboots.Gameplay.Terrain;
using Tinboots.Networking;
using Unity.Netcode;
using Unity.Netcode.Components;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;

namespace Tinboots.Editor
{
    /// <summary>
    /// Builds the game's scenes and shared prefabs from code, so they can be rebuilt at any
    /// time: the main menu with the lobby, and the sandbox arena.
    /// </summary>
    public static class SandboxSceneBuilder
    {
        public const string ScenePath = "Assets/Tinboots/Scenes/Sandbox.unity";
        public const string MenuScenePath = "Assets/Tinboots/Scenes/MainMenu.unity";
        const string NetworkManagerPrefabPath = "Assets/Tinboots/Networking/NetworkManager.prefab";
        const string SessionPrefabPath = "Assets/Tinboots/Networking/MatchSession.prefab";
        const string PanelSettingsPath = "Assets/Tinboots/UI/Styles/PanelSettings.asset";
        const string ThemePath = "Assets/Tinboots/UI/Styles/TinbootsTheme.tss";
        const string MenuUxmlPath = "Assets/Tinboots/UI/Menu/Menu.uxml";
        const string HudUxmlPath = "Assets/Tinboots/UI/Hud/Hud.uxml";
        const string IconsPath = "Assets/Tinboots/UI/Art/Icons";
        const string TerrainMaterialPath = "Assets/Tinboots/Gameplay/Terrain/TerrainCells.mat";
        const string FxMaterialPath = "Assets/Tinboots/Gameplay/Terrain/TerrainFx.mat";
        const string WaterMaterialPath = "Assets/Tinboots/Gameplay/Water/Water.mat";
        const string BackdropMaterialPath = "Assets/Tinboots/Gameplay/Backdrop/Backdrop.mat";
        const string MinerPrefabPath = "Assets/Tinboots/Gameplay/Miner/Miner.prefab";
        const string MinerPhysicsPath = "Assets/Tinboots/Gameplay/Miner/MinerBody.physicsMaterial2D";
        const string DynamitePrefabPath = "Assets/Tinboots/Gameplay/Weapons/Dynamite.prefab";
        const string DynamitePhysicsPath = "Assets/Tinboots/Gameplay/Weapons/Dynamite.physicsMaterial2D";
        const string CratePrefabPath = "Assets/Tinboots/Gameplay/Pickups/SupplyCrate.prefab";
        const string AmmoPrefabPath = "Assets/Tinboots/Gameplay/Pickups/AmmoItem.prefab";
        const string NetworkPrefabsPath = "Assets/DefaultNetworkPrefabs.asset";

        [MenuItem("Tinboots/Build Scenes")]
        public static void Build()
        {
            CharacterRigImporter.ImportAll();
            StructureImporter.ImportAll();
            var terrainMaterial = LoadOrCreateMaterial(TerrainMaterialPath, "Tinboots/TerrainCells");
            var fxMaterial = LoadOrCreateMaterial(FxMaterialPath, "Universal Render Pipeline/2D/Sprite-Unlit-Default");
            EnsureLayer(6, GameLayers.TerrainName);
            EnsureLayer(7, GameLayers.MinerName);
            EnsureLayer(8, GameLayers.CorpseName);
            EnsureLayer(9, GameLayers.PropName);
            EnsureLayer(10, GameLayers.DebrisName);
            var treePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(StructureImporter.TreePath);
            var shackPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(StructureImporter.ShackPath);
            var ammoPrefab = BuildAmmoItemPrefab();
            var cratePrefab = BuildSupplyCratePrefab(ammoPrefab);
            RegisterNetworkPrefab(ammoPrefab);
            RegisterNetworkPrefab(cratePrefab);
            RegisterNetworkPrefab(treePrefab);
            RegisterNetworkPrefab(shackPrefab);
            var dynamitePrefab = BuildDynamitePrefab();
            var minerPrefab = BuildMinerPrefab(fxMaterial, dynamitePrefab);
            var prefabList = RegisterNetworkPrefab(minerPrefab);
            RegisterNetworkPrefab(dynamitePrefab);
            var sessionPrefab = BuildSessionPrefab();
            RegisterNetworkPrefab(sessionPrefab);
            var managerPrefab = BuildNetworkManagerPrefab(prefabList);
            var panelSettings = LoadOrCreatePanelSettings();
            var roster = AssetDatabase.LoadAssetAtPath<CharacterRoster>(CharacterRigImporter.RosterPath);
            BuildMenuScene(managerPrefab, sessionPrefab, panelSettings, roster);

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

            var networkObject = new GameObject("Network");
            SetReference(networkObject.AddComponent<NetworkBootstrap>(), "managerPrefab", managerPrefab.GetComponent<NetworkManager>());
            networkObject.AddComponent<NetworkBootstrapUI>();

            var directorObject = new GameObject("Match Director");
            directorObject.AddComponent<NetworkObject>();
            SetReference(directorObject.AddComponent<MatchDirector>(), "minerPrefab", minerPrefab);

            var terrainObject = new GameObject("Terrain");
            terrainObject.AddComponent<NetworkObject>();
            var view = terrainObject.AddComponent<TerrainView>();
            SetReference(view, "cellMaterial", terrainMaterial);
            var terrain = terrainObject.AddComponent<TerrainNetwork>();
            terrainObject.AddComponent<WaterNetwork>();
            var waterView = terrainObject.AddComponent<WaterView>();
            SetReference(waterView, "material", LoadOrCreateMaterial(WaterMaterialPath, "Tinboots/Water"));
            var fx = terrainObject.AddComponent<TerrainHitFx>();
            SetReference(fx, "fxMaterial", fxMaterial);

            var bloodObject = new GameObject("Blood");
            var blood = bloodObject.AddComponent<BloodSystem>();
            SetReference(blood, "dropMaterial", fxMaterial);
            SetReference(blood, "terrain", terrain);

            var ballisticsObject = new GameObject("Ballistics");
            ballisticsObject.AddComponent<NetworkObject>();
            var ballistics = ballisticsObject.AddComponent<Ballistics>();
            SetReference(ballistics, "tracerMaterial", fxMaterial);

            var pickupsObject = new GameObject("Weapon Pickups");
            pickupsObject.AddComponent<NetworkObject>();
            var pickups = pickupsObject.AddComponent<WeaponPickups>();
            SetReference(pickups, "spriteMaterial", fxMaterial);
            SetReference(pickups, "terrain", terrain);
            var pickupIcons = new SerializedObject(pickups).FindProperty("icons");
            var pickupSerialized = pickupIcons.serializedObject;
            string[] pickupIconNames = { "carbine", "pistol", "pickaxe", "dynamite", "concrete", "carbine", "carbine" };
            pickupIcons.arraySize = pickupIconNames.Length;
            for (int i = 0; i < pickupIconNames.Length; i++)
                pickupIcons.GetArrayElementAtIndex(i).objectReferenceValue = AssetDatabase.LoadAssetAtPath<Texture2D>($"{IconsPath}/weapon_icon_{pickupIconNames[i]}.png");
            pickupSerialized.ApplyModifiedPropertiesWithoutUndo();

            var structuresObject = new GameObject("Structures");
            structuresObject.AddComponent<NetworkObject>();
            var spawner = structuresObject.AddComponent<StructureSpawner>();
            SetReference(spawner, "treePrefab", treePrefab);
            SetReference(spawner, "shackPrefab", shackPrefab);
            SetReference(spawner, "terrain", terrain);

            var dropsObject = new GameObject("Ammo Drops");
            dropsObject.AddComponent<NetworkObject>();
            var drops = dropsObject.AddComponent<AmmoDrops>();
            SetReference(drops, "cratePrefab", cratePrefab);
            SetReference(drops, "terrain", terrain);

            var hudObject = new GameObject("HUD");
            var hudDocument = hudObject.AddComponent<UIDocument>();
            SetReference(hudDocument, "m_PanelSettings", panelSettings);
            hudDocument.visualTreeAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(HudUxmlPath);
            var hud = hudObject.AddComponent<Hud>();
            var icons = new SerializedObject(hud);
            var iconList = icons.FindProperty("weaponIcons");
            string[] iconNames = { "carbine", "pistol", "pickaxe", "dynamite", "concrete", "carbine", "carbine", "grapnel" };
            iconList.arraySize = iconNames.Length;
            for (int i = 0; i < iconNames.Length; i++)
                iconList.GetArrayElementAtIndex(i).objectReferenceValue = AssetDatabase.LoadAssetAtPath<Texture2D>($"{IconsPath}/weapon_icon_{iconNames[i]}.png");
            icons.ApplyModifiedPropertiesWithoutUndo();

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
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(MenuScenePath, true),
                new EditorBuildSettingsScene(ScenePath, true),
            };

            // Netcode derives an in-scene object's id from its saved scene, so it only gets one
            // once the scene exists on disk. Reopen and save again to store that id.
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var networked in root.GetComponentsInChildren<NetworkObject>(true))
                    EditorUtility.SetDirty(networked);
                // Reopening the scene drops the document's panel settings, so set them again here.
                foreach (var document in root.GetComponentsInChildren<UIDocument>(true))
                    SetReference(document, "m_PanelSettings", AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelSettingsPath));
            }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log($"Built {ScenePath}");
        }

        /// <summary>The front end: menu background, lamp, and the lobby, on one UI document.</summary>
        static void BuildMenuScene(GameObject managerPrefab, GameObject sessionPrefab, PanelSettings panelSettings, CharacterRoster roster)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var cameraObject = new GameObject("Main Camera") { tag = "MainCamera" };
            var camera = cameraObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            camera.orthographic = true;
            cameraObject.AddComponent<UniversalAdditionalCameraData>();

            var networkObject = new GameObject("Network");
            SetReference(networkObject.AddComponent<NetworkBootstrap>(), "managerPrefab", managerPrefab.GetComponent<NetworkManager>());

            var menuObject = new GameObject("Menu");
            var document = menuObject.AddComponent<UIDocument>();
            SetReference(document, "m_PanelSettings", panelSettings);
            document.visualTreeAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(MenuUxmlPath);
            var menu = menuObject.AddComponent<MenuController>();
            SetReference(menu, "sessionPrefab", sessionPrefab);
            SetReference(menu, "roster", roster);
            EditorSceneManager.SaveScene(scene, MenuScenePath);
        }

        /// <summary>One NetworkManager, created at runtime by <see cref="NetworkBootstrap"/>.</summary>
        static GameObject BuildNetworkManagerPrefab(NetworkPrefabsList prefabList)
        {
            var root = new GameObject("NetworkManager");
            var manager = root.AddComponent<NetworkManager>();
            var transport = root.AddComponent<UnityTransport>();
            // Room for a terrain snapshot (about 80 KB) arriving alongside a burst of gunfire.
            transport.MaxPacketQueueSize = 512;
            transport.MaxSendQueueSize = 512 * 1024;
            manager.NetworkConfig ??= new NetworkConfig();
            manager.NetworkConfig.NetworkTransport = transport;
            manager.NetworkConfig.EnableSceneManagement = true;
            manager.NetworkConfig.PlayerPrefab = null; // The match director spawns miners in the arena.
            manager.NetworkConfig.Prefabs.NetworkPrefabsLists = new List<NetworkPrefabsList> { prefabList };
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, NetworkManagerPrefabPath);
            Object.DestroyImmediate(root);
            return prefab;
        }

        static GameObject BuildSessionPrefab()
        {
            var root = new GameObject("MatchSession");
            root.AddComponent<NetworkObject>();
            root.AddComponent<MatchSession>();
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, SessionPrefabPath);
            Object.DestroyImmediate(root);
            return prefab;
        }

        /// <summary>UI panels lay out on a 1920 × 1080 canvas and scale to the screen.</summary>
        static PanelSettings LoadOrCreatePanelSettings()
        {
            if (!System.IO.File.Exists(ThemePath))
            {
                System.IO.File.WriteAllText(ThemePath, "@import url(\"project://database/Assets/Tinboots/UI/Styles/Tinboots.uss\");\n");
                AssetDatabase.ImportAsset(ThemePath);
            }
            var settings = AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelSettingsPath);
            if (settings == null)
            {
                settings = ScriptableObject.CreateInstance<PanelSettings>();
                AssetDatabase.CreateAsset(settings, PanelSettingsPath);
            }
            settings.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(ThemePath);
            settings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            settings.referenceResolution = new Vector2Int(1920, 1080);
            settings.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            settings.match = 0.5f;
            EditorUtility.SetDirty(settings);
            return settings;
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

        /// <summary>A box of loose ammunition: a small rigid body the server drops.</summary>
        static GameObject BuildAmmoItemPrefab()
        {
            var root = new GameObject("AmmoItem");
            root.AddComponent<NetworkObject>();
            var body = root.AddComponent<Rigidbody2D>();
            body.interpolation = RigidbodyInterpolation2D.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            body.sharedMaterial = AssetDatabase.LoadAssetAtPath<PhysicsMaterial2D>(DynamitePhysicsPath);
            var box = root.AddComponent<BoxCollider2D>();
            box.size = new Vector2(0.34f, 0.24f);
            var transform = root.AddComponent<NetworkTransform>();
            transform.AuthorityMode = NetworkTransform.AuthorityModes.Server;
            transform.SyncPositionZ = false;
            transform.SyncRotAngleX = false;
            transform.SyncRotAngleY = false;
            transform.SyncScaleX = false;
            transform.SyncScaleY = false;
            transform.SyncScaleZ = false;
            root.AddComponent<NetworkRigidbody2D>();
            root.AddComponent<AmmoItem>();
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, AmmoPrefabPath);
            Object.DestroyImmediate(root);
            return prefab;
        }

        /// <summary>A crate under a parachute: two structure pieces that drift down together.</summary>
        static GameObject BuildSupplyCratePrefab(GameObject ammoPrefab)
        {
            var root = new GameObject("SupplyCrate");
            root.AddComponent<NetworkObject>();
            var transform = root.AddComponent<NetworkTransform>();
            transform.AuthorityMode = NetworkTransform.AuthorityModes.Server;
            transform.SyncPositionZ = false;
            transform.SyncRotAngleX = false;
            transform.SyncRotAngleY = false;
            transform.SyncRotAngleZ = false;
            transform.SyncScaleX = false;
            transform.SyncScaleY = false;
            transform.SyncScaleZ = false;
            transform.Interpolate = true;
            var structure = root.AddComponent<Structure>();

            var canopy = new GameObject("canopy");
            canopy.transform.SetParent(root.transform, false);
            canopy.transform.localPosition = new Vector3(0f, 1.75f, 0f);
            var canopyBox = canopy.AddComponent<BoxCollider2D>();
            canopyBox.size = new Vector2(1.7f, 0.6f);
            canopyBox.offset = new Vector2(0f, 0.15f);
            var canopyPiece = canopy.AddComponent<StructurePiece>();
            canopyPiece.Id = "canopy";
            canopyPiece.Hp = 45;
            canopyPiece.Mass = 6f;
            canopyPiece.Resistance = 10;
            canopyPiece.SupportedBy = new[] { "crate" };

            var crate = new GameObject("crate");
            crate.transform.SetParent(root.transform, false);
            crate.transform.localPosition = new Vector3(0f, 0.35f, 0f);
            var crateBox = crate.AddComponent<BoxCollider2D>();
            crateBox.size = new Vector2(0.9f, 0.7f);
            var cratePiece = crate.AddComponent<StructurePiece>();
            cratePiece.Id = "crate";
            cratePiece.Hp = 150;
            cratePiece.Mass = 40f;
            cratePiece.Resistance = 70;
            cratePiece.SupportedBy = new[] { "canopy" };

            var serialized = new SerializedObject(structure);
            var list = serialized.FindProperty("pieces");
            list.arraySize = 2;
            list.GetArrayElementAtIndex(0).objectReferenceValue = canopyPiece;
            list.GetArrayElementAtIndex(1).objectReferenceValue = cratePiece;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            var supply = root.AddComponent<SupplyCrate>();
            SetReference(supply, "ammoPrefab", ammoPrefab);
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, CratePrefabPath);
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
