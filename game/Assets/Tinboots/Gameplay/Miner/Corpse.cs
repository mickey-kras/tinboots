using System.Collections.Generic;
using Tinboots.Gameplay.Blood;
using UnityEngine;

namespace Tinboots.Gameplay.Miner
{
    /// <summary>
    /// An eliminated miner's body: the posed rig turned into jointed rigid bodies that flop,
    /// slide and settle. A miner who dies on the grapnel stays hanging from the anchor and swings
    /// when shot. Shots and blasts knock the body about and can sever limbs. Each machine
    /// simulates its own corpses from the same moment of death. They're decoration, so small
    /// differences between machines don't matter.
    /// </summary>
    public sealed class Corpse : MonoBehaviour
    {
        const int MaxCorpses = 10;
        const float Lifetime = 45f;
        const int HitsToCutDown = 8;

        static readonly List<Corpse> all = new List<Corpse>();

        // Bone and the bone it hangs from, with how far its joint may bend either way in degrees.
        static readonly (string Bone, string Parent, float Limit, float Mass)[] Bones =
        {
            ("pelvis", null, 0f, 3f),
            ("torso", "pelvis", 25f, 4f),
            ("head", "torso", 35f, 1.5f),
            ("upper_arm_near", "torso", 120f, 0.8f),
            ("forearm_near", "upper_arm_near", 100f, 0.5f),
            ("upper_arm_far", "torso", 120f, 0.8f),
            ("forearm_far", "upper_arm_far", 100f, 0.5f),
            ("thigh_near", "pelvis", 60f, 1.2f),
            ("shin_near", "thigh_near", 80f, 0.8f),
            ("thigh_far", "pelvis", 60f, 1.2f),
            ("shin_far", "thigh_far", 80f, 0.8f),
        };

        sealed class Part
        {
            public string Name;
            public Rigidbody2D Body;
            public HingeJoint2D Joint;
        }

        readonly Dictionary<Rigidbody2D, Part> parts = new Dictionary<Rigidbody2D, Part>();
        Part torso;
        DistanceJoint2D rope;
        LineRenderer ropeLine;
        Vector2 ropeAnchor;
        float diesAt;
        int hits;

        /// <summary>Turns a copy of the miner's current pose into a body.</summary>
        public static Corpse Spawn(MinerRig source, Vector2 velocity, Vector2 shotDirection, bool headshot, byte weapon,
            bool hanging, Vector2 anchor, Material lineMaterial)
        {
            if (source == null)
                return null;
            GameLayers.ConfigureCollisions();
            while (all.Count >= MaxCorpses)
            {
                if (all[0] != null)
                    Destroy(all[0].gameObject);
                all.RemoveAt(0);
            }

            var copy = Instantiate(source.gameObject, source.transform.position, source.transform.rotation);
            copy.name = "Corpse";
            var animator = copy.GetComponent<MinerRigAnimator>();
            if (animator != null)
                DestroyImmediate(animator);
            var rig = copy.GetComponent<MinerRig>();
            rig.SetExpression("pain", rig.SideProfileInPlay ? "side" : "three_quarter");

            var corpse = copy.AddComponent<Corpse>();
            corpse.Build(rig, velocity + shotDirection.normalized * 3f, headshot, weapon, hanging, anchor, lineMaterial);
            all.Add(corpse);
            return corpse;
        }

        void Build(MinerRig rig, Vector2 velocity, bool headshot, byte weapon, bool hanging, Vector2 anchor, Material lineMaterial)
        {
            diesAt = Time.time + Lifetime;
            var byName = new Dictionary<string, Part>();
            foreach (var (name, parentName, limit, mass) in Bones)
            {
                Transform bone = rig.BoneTransform(name);
                if (bone == null)
                    continue;
                var part = new Part { Name = name, Body = AddBody(bone, mass) };
                AddCollider(bone, name);
                if (parentName != null && byName.TryGetValue(parentName, out var parent))
                    part.Joint = AddJoint(bone, parent.Body, limit);
                byName[name] = part;
                parts[part.Body] = part;
                part.Body.linearVelocity = velocity;
                part.Body.angularVelocity = Random.Range(-120f, 120f);
            }
            byName.TryGetValue("torso", out torso);

            if (headshot && byName.TryGetValue("head", out var head))
                Sever(head, Vector2.up);
            if (weapon == 3)
            {
                // A blast takes limbs off.
                foreach (var name in new[] { "upper_arm_near", "upper_arm_far", "thigh_near", "thigh_far" })
                    if (Random.value < 0.5f && byName.TryGetValue(name, out var limb))
                        Sever(limb, Vector2.up);
            }

            if (hanging && torso != null)
                Hang(anchor, lineMaterial);
        }

        static Rigidbody2D AddBody(Transform bone, float mass)
        {
            bone.gameObject.layer = GameLayers.Corpse;
            var body = bone.gameObject.AddComponent<Rigidbody2D>();
            body.mass = mass;
            body.linearDamping = 0.15f;
            body.angularDamping = 0.6f;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            body.interpolation = RigidbodyInterpolation2D.Interpolate;
            return body;
        }

        /// <summary>A box around the bone's own drawing.</summary>
        static void AddCollider(Transform bone, string name)
        {
            Vector2 offset = Vector2.zero;
            Vector2 size = new Vector2(0.2f, 0.2f);
            foreach (Transform child in bone)
            {
                var sprite = child.GetComponent<SpriteRenderer>();
                if (child.name != name || sprite == null || sprite.sprite == null)
                    continue;
                Bounds b = sprite.sprite.bounds;
                offset = (Vector2)child.localPosition + (Vector2)b.center;
                size = new Vector2(Mathf.Max(0.12f, b.size.x * 0.7f), Mathf.Max(0.12f, b.size.y * 0.7f));
                break;
            }
            var box = bone.gameObject.AddComponent<BoxCollider2D>();
            box.offset = offset;
            box.size = size;
        }

        static HingeJoint2D AddJoint(Transform bone, Rigidbody2D parent, float limit)
        {
            var joint = bone.gameObject.AddComponent<HingeJoint2D>();
            joint.connectedBody = parent;
            joint.autoConfigureConnectedAnchor = true;
            joint.anchor = Vector2.zero;
            joint.enableCollision = false;
            joint.useLimits = true;
            joint.limits = new JointAngleLimits2D { min = -limit, max = limit };
            return joint;
        }

        void Hang(Vector2 anchor, Material lineMaterial)
        {
            ropeAnchor = anchor;
            rope = torso.Body.gameObject.AddComponent<DistanceJoint2D>();
            rope.autoConfigureConnectedAnchor = false;
            rope.autoConfigureDistance = false;
            rope.anchor = new Vector2(0f, 0.15f);
            rope.connectedAnchor = anchor;
            rope.distance = Mathf.Max(0.3f, Vector2.Distance(torso.Body.transform.TransformPoint(rope.anchor), anchor));
            rope.maxDistanceOnly = false;
            rope.enableCollision = false;

            ropeLine = new GameObject("Rope").AddComponent<LineRenderer>();
            ropeLine.transform.SetParent(transform, false);
            ropeLine.useWorldSpace = true;
            ropeLine.sharedMaterial = lineMaterial;
            ropeLine.positionCount = 2;
            ropeLine.widthMultiplier = 0.05f;
            ropeLine.startColor = ropeLine.endColor = new Color(0.4f, 0.3f, 0.2f);
            ropeLine.sortingOrder = 19;
        }

        void Update()
        {
            if (Time.time > diesAt || transform.position.y < -200f)
            {
                Destroy(gameObject);
                return;
            }
            if (rope != null && ropeLine != null)
            {
                ropeLine.SetPosition(0, ropeAnchor);
                ropeLine.SetPosition(1, torso.Body.transform.TransformPoint(rope.anchor));
            }
        }

        void OnDestroy() => all.Remove(this);

        void Sever(Part part, Vector2 direction)
        {
            if (part.Joint == null)
                return;
            Destroy(part.Joint);
            part.Joint = null;
            part.Body.AddForce(direction.normalized * 2f + Random.insideUnitCircle, ForceMode2D.Impulse);
            if (BloodSystem.Instance != null)
                BloodSystem.Instance.Spray(part.Body.position, direction, 22, 4f, 120f);
        }

        void CutDown()
        {
            if (rope == null)
                return;
            Destroy(rope);
            rope = null;
            if (ropeLine != null)
                Destroy(ropeLine.gameObject);
        }

        void TakeHit(Part part, Vector2 point, Vector2 direction, float force)
        {
            part.Body.AddForceAtPosition(direction.normalized * force, point, ForceMode2D.Impulse);
            if (BloodSystem.Instance != null)
                BloodSystem.Instance.Spray(point, direction, 6, 3.5f, 60f);
            hits++;
            if (part.Name != "pelvis" && part.Name != "torso" && Random.value < 0.3f)
                Sever(part, direction);
            if (hits >= HitsToCutDown)
                CutDown();
        }

        /// <summary>A round passing through a body: pushes it about and can sever limbs.</summary>
        public static bool Shoot(Collider2D collider, Vector2 point, Vector2 direction)
        {
            var corpse = collider.GetComponentInParent<Corpse>();
            if (corpse == null || collider.attachedRigidbody == null || !corpse.parts.TryGetValue(collider.attachedRigidbody, out var part))
                return false;
            corpse.TakeHit(part, point, direction, 4.5f);
            return true;
        }

        /// <summary>A blast throws every nearby body away from it and can tear limbs off.</summary>
        public static void Blast(Vector2 centre, float radius)
        {
            foreach (var corpse in all.ToArray())
            {
                if (corpse == null)
                    continue;
                foreach (var part in new List<Part>(corpse.parts.Values))
                {
                    Vector2 away = part.Body.position - centre;
                    float distance = away.magnitude;
                    if (distance > radius || part.Body == null)
                        continue;
                    float falloff = 1f - distance / radius;
                    part.Body.AddForce(away.normalized * (14f * falloff) * part.Body.mass, ForceMode2D.Impulse);
                    if (falloff > 0.45f && part.Name != "pelvis" && part.Name != "torso" && Random.value < 0.6f)
                        corpse.Sever(part, away);
                }
                if (Vector2.Distance(corpse.transform.position, centre) < radius * 0.7f)
                    corpse.CutDown();
            }
        }
    }
}
