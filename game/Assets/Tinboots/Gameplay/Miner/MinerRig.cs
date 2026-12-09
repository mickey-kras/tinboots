using System;
using System.Collections.Generic;
using UnityEngine;

namespace Tinboots.Gameplay.Miner
{
    /// <summary>
    /// A character built from separate drawn parts on a bone hierarchy, made by the character
    /// importer from the artist's layered file. Each slot (eyes, mouth, near hand, helmet...)
    /// has one renderer, and its variants (expressions, hand shapes, damage) swap in place.
    /// </summary>
    public sealed class MinerRig : MonoBehaviour
    {
        [Serializable]
        public sealed class Bone
        {
            public string Name;
            public Transform Transform;
        }

        [Serializable]
        public sealed class Slot
        {
            public string Name;
            public SpriteRenderer Renderer;
        }

        [Serializable]
        public sealed class Variant
        {
            public string Slot;
            public string Name;
            public string View;
            public Sprite Sprite;

            /// <summary>Where the sprite's pivot sits relative to its bone.</summary>
            public Vector2 LocalPosition;
        }

        public List<Bone> Bones = new List<Bone>();
        public List<Slot> Slots = new List<Slot>();
        public List<Variant> Variants = new List<Variant>();

        /// <summary>Sorting order for a held weapon: between the near leg and the near arm.</summary>
        public int WeaponOrder;

        readonly Dictionary<string, Transform> boneLookup = new Dictionary<string, Transform>();
        readonly Dictionary<string, SpriteRenderer> slotLookup = new Dictionary<string, SpriteRenderer>();
        readonly Dictionary<string, string> current = new Dictionary<string, string>();

        void Awake()
        {
            foreach (var bone in Bones)
                boneLookup[bone.Name] = bone.Transform;
            foreach (var slot in Slots)
                slotLookup[slot.Name] = slot.Renderer;
        }

        public Transform BoneTransform(string name) => boneLookup.TryGetValue(name, out var t) ? t : null;

        public SpriteRenderer SlotRenderer(string name) => slotLookup.TryGetValue(name, out var r) ? r : null;

        /// <summary>Swaps a slot to one of its drawn variants, such as eyes to "startled".</summary>
        public void SetVariant(string slot, string variant, string view = "side")
        {
            string key = variant + "|" + view;
            if (current.TryGetValue(slot, out var shown) && shown == key)
                return;
            var renderer = SlotRenderer(slot);
            if (renderer == null)
                return;
            foreach (var v in Variants)
            {
                if (v.Slot != slot || v.Name != variant || v.View != view)
                    continue;
                renderer.sprite = v.Sprite;
                renderer.transform.localPosition = v.LocalPosition;
                current[slot] = key;
                return;
            }
        }

        /// <summary>Sets an expression on the eyes, brows and mouth together.</summary>
        public void SetExpression(string expression)
        {
            SetVariant("eyes", expression);
            SetVariant("brows", expression);
            SetVariant("mouth", expression);
        }
    }
}
