using System;
using System.Collections.Generic;
using System.IO;
using Tinboots.Gameplay.Structures;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;

namespace Tinboots.Editor
{
    /// <summary>
    /// Builds a prefab for each breakable structure exported by tools/art/export_structure.py.
    /// Pieces are grouped from the exported layers below, each with its own hit points, mass,
    /// collider and what holds it up. Run after re-exporting art: Tinboots > Import Structures.
    /// </summary>
    public static class StructureImporter
    {
        const string Root = "Assets/Tinboots/Gameplay/Structures";
        const float PixelsPerUnit = 150f;

        public const string TreePath = Root + "/Tree.prefab";
        public const string ShackPath = Root + "/Shack.prefab";

        enum Shape
        {
            None,
            Box,
            Outline,
        }

        sealed class PieceSpec
        {
            public string Id;
            public string[] Layers;
            public int Hp = 100;
            public float Mass = 50f;
            public int Resistance = 80;
            public bool Solid;
            public bool Indestructible;
            public bool NeedsGround;
            public string[] SupportedBy = Array.Empty<string>();
            public Shape Shape = Shape.Box;

            /// <summary>Layers the collider is built from; all of them when empty.</summary>
            public string[] ColliderLayers = Array.Empty<string>();
        }

        [Serializable]
        sealed class LayoutFile
        {
            public string name;
            public float groundY;
            public float centerX;
            public LayerInfo[] layers;
        }

        [Serializable]
        sealed class LayerInfo
        {
            public string name;
            public int[] bbox;
            public int order;
            public bool debris;
        }

        static readonly PieceSpec[] Tree =
        {
            new PieceSpec { Id = "stump", Layers = new[] { "stump" }, Hp = 1, Mass = 80, Resistance = 300, Indestructible = true, NeedsGround = true },
            new PieceSpec { Id = "trunk_base", Layers = new[] { "trunk_base" }, Hp = 120, Mass = 90, Resistance = 110, SupportedBy = new[] { "stump" } },
            new PieceSpec
            {
                Id = "upper",
                Layers = new[] { "branch_1", "branch_2", "branch_3", "branch_4", "trunk_middle", "trunk_top", "crown" },
                ColliderLayers = new[] { "trunk_middle", "trunk_top" },
                Hp = 200, Mass = 220, Resistance = 100, SupportedBy = new[] { "trunk_base" },
            },
        };

        static readonly PieceSpec[] Shack =
        {
            new PieceSpec { Id = "floor", Layers = new[] { "beam_1" }, Hp = 1, Mass = 300, Resistance = 200, Indestructible = true, NeedsGround = true },
            new PieceSpec { Id = "back", Layers = new[] { "wall_back" }, Hp = 1, Mass = 200, Resistance = 60, Indestructible = true, Shape = Shape.None, SupportedBy = new[] { "floor" } },
            new PieceSpec
            {
                Id = "wall_left", Layers = new[] { "wall_left", "beam_2", "beam_4" }, ColliderLayers = new[] { "wall_left" },
                Hp = 260, Mass = 240, Resistance = 70, SupportedBy = new[] { "floor" },
            },
            new PieceSpec
            {
                Id = "wall_right", Layers = new[] { "wall_right", "beam_3", "door", "window" }, ColliderLayers = new[] { "wall_right" },
                Hp = 260, Mass = 260, Resistance = 70, SupportedBy = new[] { "floor" },
            },
            new PieceSpec { Id = "roof_left", Layers = new[] { "roof_left" }, Hp = 160, Mass = 180, Resistance = 60, Solid = true, Shape = Shape.Outline, SupportedBy = new[] { "wall_left" } },
            new PieceSpec { Id = "roof_right", Layers = new[] { "roof_right" }, Hp = 160, Mass = 180, Resistance = 60, Solid = true, Shape = Shape.Outline, SupportedBy = new[] { "wall_right" } },
        };

        [MenuItem("Tinboots/Import Structures")]
        public static void ImportAll()
        {
            Import("tree", "Tree", Tree);
            Import("shack", "Shack", Shack);
            AssetDatabase.SaveAssets();
        }

        static void Import(string folder, string prefabName, PieceSpec[] specs)
        {
            string artFolder = $"{Root}/Art/{folder}";
            string layoutPath = $"{artFolder}/layout.json";
            if (!File.Exists(layoutPath))
            {
                Debug.LogWarning($"No exported art for {prefabName}: run tools/art/export_structure.py first.");
                return;
            }
            var layout = JsonUtility.FromJson<LayoutFile>(File.ReadAllText(layoutPath));
            var byName = new Dictionary<string, LayerInfo>();
            foreach (var layer in layout.layers)
            {
                byName[layer.name] = layer;
                SetSpriteImport($"{artFolder}/{layer.name}.png");
            }

            var root = new GameObject(prefabName);
            root.AddComponent<NetworkObject>();
            var structure = root.AddComponent<Structure>();
            var pieces = new List<StructurePiece>();

            foreach (var spec in specs)
            {
                var piece = new GameObject(spec.Id);
                piece.transform.SetParent(root.transform, false);
                Rect all = Union(spec.Layers, byName, layout);
                piece.transform.localPosition = all.center;

                foreach (string name in spec.Layers)
                {
                    LayerInfo info = byName[name];
                    var child = new GameObject(name);
                    child.transform.SetParent(piece.transform, false);
                    child.transform.localPosition = LayerRect(info, layout).center - all.center;
                    var renderer = child.AddComponent<SpriteRenderer>();
                    renderer.sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{artFolder}/{name}.png");
                    renderer.sortingOrder = 8 + info.order;
                    if (spec.Shape == Shape.Outline)
                        AddOutline(child, renderer.sprite);
                }

                if (spec.Shape == Shape.Box)
                {
                    Rect box = Union(spec.ColliderLayers.Length > 0 ? spec.ColliderLayers : spec.Layers, byName, layout);
                    var collider = piece.AddComponent<BoxCollider2D>();
                    collider.offset = box.center - all.center;
                    collider.size = new Vector2(box.width * 0.8f, box.height);
                }

                var component = piece.AddComponent<StructurePiece>();
                component.Id = spec.Id;
                component.Hp = spec.Hp;
                component.Mass = spec.Mass;
                component.Resistance = spec.Resistance;
                component.SolidToMiners = spec.Solid;
                component.Indestructible = spec.Indestructible;
                component.NeedsGround = spec.NeedsGround;
                component.SupportedBy = spec.SupportedBy;
                pieces.Add(component);
            }

            var serialized = new SerializedObject(structure);
            var list = serialized.FindProperty("pieces");
            list.arraySize = pieces.Count;
            for (int i = 0; i < pieces.Count; i++)
                list.GetArrayElementAtIndex(i).objectReferenceValue = pieces[i];
            serialized.ApplyModifiedPropertiesWithoutUndo();

            string path = $"{Root}/{prefabName}.prefab";
            PrefabUtility.SaveAsPrefabAsset(root, path);
            UnityEngine.Object.DestroyImmediate(root);
            Debug.Log($"Built {path}");
        }

        /// <summary>A layer's rectangle in metres, measured from the ground point, y up.</summary>
        static Rect LayerRect(LayerInfo info, LayoutFile layout)
        {
            float left = (info.bbox[0] - layout.centerX) / PixelsPerUnit;
            float right = (info.bbox[2] - layout.centerX) / PixelsPerUnit;
            float top = (layout.groundY - info.bbox[1]) / PixelsPerUnit;
            float bottom = (layout.groundY - info.bbox[3]) / PixelsPerUnit;
            return new Rect(left, bottom, right - left, top - bottom);
        }

        static Rect Union(string[] names, Dictionary<string, LayerInfo> byName, LayoutFile layout)
        {
            Rect union = default;
            bool first = true;
            foreach (string name in names)
            {
                Rect r = LayerRect(byName[name], layout);
                if (first)
                    union = r;
                else
                    union = Rect.MinMaxRect(Mathf.Min(union.xMin, r.xMin), Mathf.Min(union.yMin, r.yMin), Mathf.Max(union.xMax, r.xMax), Mathf.Max(union.yMax, r.yMax));
                first = false;
            }
            return union;
        }

        static void AddOutline(GameObject target, Sprite sprite)
        {
            var polygon = target.AddComponent<PolygonCollider2D>();
            int count = sprite.GetPhysicsShapeCount();
            if (count == 0)
            {
                UnityEngine.Object.DestroyImmediate(polygon);
                target.AddComponent<BoxCollider2D>().size = sprite.bounds.size;
                return;
            }
            polygon.pathCount = count;
            var points = new List<Vector2>();
            for (int i = 0; i < count; i++)
            {
                sprite.GetPhysicsShape(i, points);
                polygon.SetPath(i, points);
            }
        }

        static void SetSpriteImport(string path)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null)
            {
                AssetDatabase.ImportAsset(path);
                importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null)
                    return;
            }
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            bool changed = importer.textureType != TextureImporterType.Sprite
                || !Mathf.Approximately(importer.spritePixelsPerUnit, PixelsPerUnit)
                || settings.spriteAlignment != (int)SpriteAlignment.Center;
            if (!changed)
                return;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = PixelsPerUnit;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Bilinear;
            importer.alphaIsTransparency = true;
            importer.ReadTextureSettings(settings);
            settings.spriteAlignment = (int)SpriteAlignment.Center;
            settings.spriteGenerateFallbackPhysicsShape = true;
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();
        }
    }
}
