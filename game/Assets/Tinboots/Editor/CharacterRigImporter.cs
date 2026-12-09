using System;
using System.Collections.Generic;
using System.IO;
using Tinboots.Gameplay.Miner;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Tinboots.Editor
{
    /// <summary>
    /// Builds a rigged prefab for every character exported by tools/art/export_character.py.
    /// Sets each part's pivot and scale from rig.json, then assembles bones and parts in the
    /// game's draw order. Also fills the character roster with the shared equipment art.
    /// Run after re-exporting art: Tinboots > Import Character Rigs.
    /// </summary>
    public static class CharacterRigImporter
    {
        const string CharactersRoot = "Assets/Tinboots/Characters";
        const string EquipmentFolder = CharactersRoot + "/Tinboots-Shared-Equipment";
        public const string RosterPath = CharactersRoot + "/CharacterRoster.asset";

        /// <summary>Playable characters, in roster order.</summary>
        static readonly string[] Roster = { "Courier", "Gunner", "Pilot", "Viking", "Grunge", "Kostin-Powers" };

        /// <summary>Lobby names, in roster order.</summary>
        static readonly string[] DisplayNames = { "Courier", "Gunner", "Pilot", "Viking", "Grunge", "Kostin" };

        const string UiArt = "Assets/Tinboots/UI/Art";

        static readonly string[] BoneNames =
        {
            "pelvis", "torso", "head", "helmet",
            "upper_arm_near", "forearm_near", "hand_near",
            "upper_arm_far", "forearm_far", "hand_far",
            "thigh_near", "shin_near", "boot_near",
            "thigh_far", "shin_far", "boot_far",
        };

        static readonly Dictionary<string, string> BoneParents = new Dictionary<string, string>
        {
            { "torso", "pelvis" }, { "head", "torso" }, { "helmet", "head" },
            { "upper_arm_near", "torso" }, { "forearm_near", "upper_arm_near" }, { "hand_near", "forearm_near" },
            { "upper_arm_far", "torso" }, { "forearm_far", "upper_arm_far" }, { "hand_far", "forearm_far" },
            { "thigh_near", "pelvis" }, { "shin_near", "thigh_near" }, { "boot_near", "shin_near" },
            { "thigh_far", "pelvis" }, { "shin_far", "thigh_far" }, { "boot_far", "shin_far" },
        };

        [Serializable]
        sealed class RigFile
        {
            public string name;
            public int[] canvas;
            public float pixelsPerUnit;
            public float[] feet;
            public Part[] parts;
        }

        [Serializable]
        sealed class Part
        {
            public string layer;
            public string file;
            public string slot;
            public string variant;
            public string view;
            public string bone;
            public bool visible;
            public int[] rect;
            public float[] pivot;
            public int order;
        }

        [MenuItem("Tinboots/Import Character Rigs")]
        public static void ImportAll()
        {
            var prefabs = new List<GameObject>();
            var names = new List<string>();
            var portraits = new List<Texture2D>();
            var concepts = new List<Texture2D>();
            for (int i = 0; i < Roster.Length; i++)
            {
                string folder = $"{CharactersRoot}/{Roster[i]}";
                if (!File.Exists(folder + "/rig.json"))
                    continue;
                prefabs.Add(Import(folder));
                names.Add(DisplayNames[i]);
                string key = Roster[i].ToLowerInvariant();
                portraits.Add(AssetDatabase.LoadAssetAtPath<Texture2D>($"{UiArt}/Portraits/portrait_{key}.png"));
                concepts.Add(AssetDatabase.LoadAssetAtPath<Texture2D>($"{UiArt}/Concepts/{key}.png"));
            }
            var equipment = File.Exists(EquipmentFolder + "/rig.json") ? ReadRig(EquipmentFolder) : null;
            if (equipment != null)
                ConfigureSprites(EquipmentFolder, equipment);
            BuildRoster(prefabs, names, portraits, concepts);
            AssetDatabase.SaveAssets();
            Debug.Log($"Imported {prefabs.Count} character rigs.");
        }

        static RigFile ReadRig(string folder) =>
            JsonUtility.FromJson<RigFile>(File.ReadAllText(folder + "/rig.json"));

        /// <summary>Pivot and scale on every part sprite, as rig.json describes them.</summary>
        static void ConfigureSprites(string folder, RigFile rig)
        {
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (var part in rig.parts)
                {
                    string path = $"{folder}/Parts/{part.file}";
                    if (!(AssetImporter.GetAtPath(path) is TextureImporter importer))
                        continue;
                    importer.textureType = TextureImporterType.Sprite;
                    importer.spriteImportMode = SpriteImportMode.Single;
                    importer.mipmapEnabled = false;
                    importer.alphaIsTransparency = true;
                    importer.textureCompression = TextureImporterCompression.Uncompressed;
                    importer.filterMode = FilterMode.Bilinear;
                    var settings = new TextureImporterSettings();
                    importer.ReadTextureSettings(settings);
                    settings.spriteAlignment = (int)SpriteAlignment.Custom;
                    settings.spritePivot = new Vector2(
                        (part.pivot[0] - part.rect[0]) / part.rect[2],
                        1f - (part.pivot[1] - part.rect[1]) / part.rect[3]);
                    settings.spritePixelsPerUnit = rig.pixelsPerUnit;
                    settings.spriteMeshType = SpriteMeshType.Tight;
                    importer.SetTextureSettings(settings);
                    importer.SaveAndReimport();
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }
        }

        static GameObject Import(string folder)
        {
            RigFile rig = ReadRig(folder);
            ConfigureSprites(folder, rig);

            // Canvas pixels to rig space: origin at the miner's centre, 0.875 m above the soles.
            float ppu = rig.pixelsPerUnit;
            float originX = rig.feet[0];
            float originY = rig.feet[1] - 0.875f * ppu;
            Vector2 ToRig(float x, float y) => new Vector2((x - originX) / ppu, (originY - y) / ppu);

            Sprite SpriteFor(Part part) => AssetDatabase.LoadAssetAtPath<Sprite>($"{folder}/Parts/{part.file}");

            // Bones sit at the pivot of their base side-view part.
            var bonePositions = new Dictionary<string, Vector2>();
            foreach (string bone in BoneNames)
            {
                var part = Array.Find(rig.parts, p => p.slot == bone && p.variant == "base" && p.view == "side");
                if (part != null)
                    bonePositions[bone] = ToRig(part.pivot[0], part.pivot[1]);
            }

            var root = new GameObject(rig.name);
            var component = root.AddComponent<MinerRig>();
            component.SideProfileInPlay = rig.name == "Courier" || rig.name == "Gunner";
            var group = root.AddComponent<SortingGroup>();
            group.sortingOrder = 20;

            var transforms = new Dictionary<string, Transform>();
            foreach (string bone in BoneNames)
            {
                if (!bonePositions.ContainsKey(bone))
                    continue;
                var go = new GameObject(bone);
                string parent = BoneParents.TryGetValue(bone, out var p) ? p : null;
                go.transform.SetParent(parent != null && transforms.ContainsKey(parent) ? transforms[parent] : root.transform, false);
                Vector2 parentPosition = parent != null && bonePositions.ContainsKey(parent) ? bonePositions[parent] : Vector2.zero;
                go.transform.localPosition = bonePositions[bone] - parentPosition;
                transforms[bone] = go.transform;
                component.Bones.Add(new MinerRig.Bone { Name = bone, Transform = go.transform });
            }

            // One renderer per slot, showing the part that's visible in the artist's file.
            foreach (var part in rig.parts)
            {
                if (part.bone == null || !transforms.ContainsKey(part.bone))
                    continue;
                Vector2 local = ToRig(part.pivot[0], part.pivot[1]) - bonePositions[part.bone];
                component.Variants.Add(new MinerRig.Variant
                {
                    Slot = part.slot,
                    Name = part.variant,
                    View = part.view,
                    Sprite = SpriteFor(part),
                    LocalPosition = local,
                });

                bool shown = part.view == "side" && (part.variant == "base" || part.variant == "neutral");
                if (!shown || component.Slots.Exists(s => s.Name == part.slot))
                    continue;
                var go = new GameObject(part.slot);
                go.transform.SetParent(transforms[part.bone], false);
                go.transform.localPosition = local;
                var renderer = go.AddComponent<SpriteRenderer>();
                renderer.sprite = SpriteFor(part);
                renderer.enabled = part.visible;
                renderer.sortingOrder = part.order * 2;
                component.Slots.Add(new MinerRig.Slot { Name = part.slot, Renderer = renderer });
            }

            component.WeaponOrder = Array.IndexOf(new[]
            {
                "upper_arm_far", "forearm_far", "hand_far", "thigh_far", "shin_far", "boot_far", "gear_back",
                "pelvis", "torso", "gear_front", "head", "hair", "eyes", "brows", "mouth", "helmet",
                "helmet_lamp", "thigh_near", "shin_near", "boot_near", "weapon",
            }, "weapon") * 2;

            string prefabPath = $"{folder}/{rig.name}.prefab";
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            UnityEngine.Object.DestroyImmediate(root);
            return prefab;
        }

        static void BuildRoster(List<GameObject> prefabs, List<string> names, List<Texture2D> portraits, List<Texture2D> concepts)
        {
            var roster = AssetDatabase.LoadAssetAtPath<CharacterRoster>(RosterPath);
            if (roster == null)
            {
                roster = ScriptableObject.CreateInstance<CharacterRoster>();
                AssetDatabase.CreateAsset(roster, RosterPath);
            }
            roster.Characters = prefabs;
            roster.DisplayNames = names;
            roster.Portraits = portraits;
            roster.Concepts = concepts;
            Sprite Equipment(string file) => AssetDatabase.LoadAssetAtPath<Sprite>($"{EquipmentFolder}/Parts/{file}.png");
            roster.Carbine = Equipment("carbine");
            roster.Pickaxe = Equipment("pickaxe");
            roster.GrapnelLauncher = Equipment("grapnel_launcher");
            roster.Concrete = Equipment("concrete_intact");
            roster.MuzzleFlashes = new[] { Equipment("muzzle_flash_1"), Equipment("muzzle_flash_2"), Equipment("muzzle_flash_3") };
            roster.ShellCasing = Equipment("shell_casing");
            EditorUtility.SetDirty(roster);
        }
    }
}
