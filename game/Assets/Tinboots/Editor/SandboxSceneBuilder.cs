using Tinboots.Gameplay.Sandbox;
using Tinboots.Gameplay.Terrain;
using Tinboots.Networking;
using Unity.Netcode;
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

        [MenuItem("Tinboots/Build Sandbox Scene")]
        public static void Build()
        {
            var terrainMaterial = LoadOrCreateMaterial(TerrainMaterialPath, "Tinboots/TerrainCells");
            var fxMaterial = LoadOrCreateMaterial(FxMaterialPath, "Universal Render Pipeline/2D/Sprite-Unlit-Default");

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var cameraObject = new GameObject("Main Camera") { tag = "MainCamera" };
            var camera = cameraObject.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 14f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.42f, 0.36f, 0.30f); // Placeholder cave backdrop.
            cameraObject.transform.position = new Vector3(0f, 6f, -10f);
            cameraObject.AddComponent<UniversalAdditionalCameraData>();

            var networkObject = new GameObject("NetworkManager");
            var manager = networkObject.AddComponent<NetworkManager>();
            var transport = networkObject.AddComponent<UnityTransport>();
            // Room for a terrain snapshot (about 80 KB) arriving alongside a burst of gunfire.
            transport.MaxPacketQueueSize = 512;
            transport.MaxSendQueueSize = 512 * 1024;
            manager.NetworkConfig ??= new NetworkConfig();
            manager.NetworkConfig.NetworkTransport = transport;
            manager.NetworkConfig.EnableSceneManagement = true;
            networkObject.AddComponent<NetworkBootstrapUI>();

            var terrainObject = new GameObject("Terrain");
            terrainObject.AddComponent<NetworkObject>();
            var view = terrainObject.AddComponent<TerrainView>();
            SetReference(view, "cellMaterial", terrainMaterial);
            var terrain = terrainObject.AddComponent<TerrainNetwork>();
            var fx = terrainObject.AddComponent<TerrainHitFx>();
            SetReference(fx, "fxMaterial", fxMaterial);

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
