using System.Collections.Generic;
using UnityEngine;

namespace Tinboots.InkTest
{
    /// <summary>
    /// Stand-in human for the style test: capsule body parts at realistic proportions, posed by
    /// per-joint swings in the side-view plane and held kinematic until shot, then a ragdoll.
    /// Faces +x in its own space. Built by <see cref="Build"/> (editor builder) and reset in place.
    /// </summary>
    public sealed class Mannequin : MonoBehaviour
    {
        public enum Part { Pelvis, Chest, Head, UpperArmL, ForearmL, UpperArmR, ForearmR, ThighL, ShinL, ThighR, ShinR }

        // part, parent, joint offset from parent joint, length, radius, points up (else down), mass
        static readonly (Part part, Part parent, Vector3 joint, float length, float radius, bool up, float mass)[] Spec =
        {
            (Part.Pelvis, Part.Pelvis, Vector3.zero, 0.32f, 0.15f, true, 12f),
            (Part.Chest, Part.Pelvis, new(0f, 0.12f, 0f), 0.48f, 0.17f, true, 15f),
            (Part.Head, Part.Chest, new(0f, 0.5f, 0f), 0.25f, 0.105f, true, 5f),
            (Part.UpperArmL, Part.Chest, new(0f, 0.42f, 0.21f), 0.3f, 0.055f, false, 2.5f),
            (Part.ForearmL, Part.UpperArmL, new(0f, -0.3f, 0f), 0.3f, 0.045f, false, 1.5f),
            (Part.UpperArmR, Part.Chest, new(0f, 0.42f, -0.21f), 0.3f, 0.055f, false, 2.5f),
            (Part.ForearmR, Part.UpperArmR, new(0f, -0.3f, 0f), 0.3f, 0.045f, false, 1.5f),
            (Part.ThighL, Part.Pelvis, new(0f, -0.06f, 0.1f), 0.46f, 0.08f, false, 8f),
            (Part.ShinL, Part.ThighL, new(0f, -0.46f, 0f), 0.46f, 0.062f, false, 4f),
            (Part.ThighR, Part.Pelvis, new(0f, -0.06f, -0.1f), 0.46f, 0.08f, false, 8f),
            (Part.ShinR, Part.ThighR, new(0f, -0.46f, 0f), 0.46f, 0.062f, false, 4f),
        };

        [SerializeField] Transform[] bones;
        [SerializeField] Transform muzzle;

        Vector3[] restPos;
        Quaternion[] restRot;
        Quaternion restRoot;
        Rigidbody[] bodies;

        public bool Dead { get; private set; }
        public Transform Muzzle => muzzle;
        public Transform Chest => bones[(int)Part.Chest];

        void Awake()
        {
            bodies = GetComponentsInChildren<Rigidbody>();
            restPos = new Vector3[bones.Length];
            restRot = new Quaternion[bones.Length];
            for (int i = 0; i < bones.Length; i++) { restPos[i] = bones[i].localPosition; restRot[i] = bones[i].localRotation; }
            restRoot = transform.rotation;
        }

        public void Hit(Rigidbody part, Vector3 point, Vector3 impulse)
        {
            if (bodies.Length == 0) return;
            Dead = true;
            foreach (var rb in bodies) { rb.isKinematic = false; rb.WakeUp(); }
            if (part != null) part.AddForceAtPosition(impulse, point, ForceMode.Impulse);
        }

        public void ResetPose()
        {
            foreach (var rb in bodies)
            {
                if (!rb.isKinematic) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
                rb.isKinematic = true;
            }
            transform.rotation = restRoot;
            for (int i = 0; i < bones.Length; i++) { bones[i].localPosition = restPos[i]; bones[i].localRotation = restRot[i]; }
            Dead = false;
        }

        /// <summary>Turn to face the target and swing the gun arm onto it.</summary>
        public void Aim(Vector3 target)
        {
            float dx = target.x - transform.position.x;
            transform.rotation = Quaternion.Euler(0f, dx >= 0f ? 0f : 180f, 0f);
            var shoulder = bones[(int)Part.UpperArmR].position;
            var local = transform.InverseTransformDirection(target - shoulder);
            float elevation = Mathf.Atan2(local.y, Mathf.Max(0.01f, local.x)) * Mathf.Rad2Deg;
            float chest = bones[(int)Part.Chest].localEulerAngles.z;
            bones[(int)Part.UpperArmR].localRotation = Quaternion.Euler(0f, 0f, 90f + elevation - chest);
            bones[(int)Part.ForearmR].localRotation = Quaternion.identity;
        }

        /// <summary>Builds a posed mannequin. Pose = swing angles in degrees (positive swings toward +x).</summary>
        public static Mannequin Build(Transform parent, string name, Vector3 feet, bool faceRight, float pelvisHeight,
            Dictionary<Part, float> pose, Material material, bool physics, float scale = 1f)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = feet;
            root.transform.rotation = Quaternion.Euler(0f, faceRight ? 0f : 180f, 0f);
            root.transform.localScale = Vector3.one * scale;

            var bones = new Transform[Spec.Length];
            foreach (var s in Spec)
            {
                var bone = new GameObject(s.part.ToString()).transform;
                bone.SetParent(s.part == Part.Pelvis ? root.transform : bones[(int)s.parent], false);
                bone.localPosition = s.part == Part.Pelvis ? new Vector3(0f, pelvisHeight, 0f) : s.joint;
                bone.localRotation = Quaternion.Euler(0f, 0f, pose != null && pose.TryGetValue(s.part, out var a) ? a : 0f);
                bones[(int)s.part] = bone;

                var seg = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                seg.name = s.part + "Shape";
                seg.transform.SetParent(bone, false);
                float len = Mathf.Max(s.length, s.radius * 2f);
                seg.transform.localScale = new Vector3(s.radius * 2f, len * 0.5f, s.radius * 2f);
                float centre = s.part == Part.Pelvis ? 0.02f : (s.up ? 1f : -1f) * len * 0.5f;
                seg.transform.localPosition = new Vector3(0f, centre, 0f);
                seg.GetComponent<Renderer>().sharedMaterial = material;
                if (!physics) Object.DestroyImmediate(seg.GetComponent<Collider>());

                if (physics)
                {
                    var rb = bone.gameObject.AddComponent<Rigidbody>();
                    rb.mass = s.mass;
                    rb.isKinematic = true;
                    rb.interpolation = RigidbodyInterpolation.Interpolate;
                    rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                    if (s.part != Part.Pelvis)
                    {
                        var j = bone.gameObject.AddComponent<CharacterJoint>();
                        j.connectedBody = bones[(int)s.parent].GetComponent<Rigidbody>();
                        j.axis = Vector3.forward;
                        j.swingAxis = Vector3.right;
                        j.lowTwistLimit = new SoftJointLimit { limit = -60f };
                        j.highTwistLimit = new SoftJointLimit { limit = 60f };
                        j.swing1Limit = new SoftJointLimit { limit = 35f };
                        j.swing2Limit = new SoftJointLimit { limit = 25f };
                        j.enableProjection = true;
                    }
                }
            }

            // feet
            foreach (var shin in new[] { Part.ShinL, Part.ShinR })
            {
                var foot = GameObject.CreatePrimitive(PrimitiveType.Cube);
                foot.name = "Foot";
                foot.transform.SetParent(bones[(int)shin], false);
                foot.transform.localPosition = new Vector3(0.06f, -0.45f, 0f);
                foot.transform.localScale = new Vector3(0.26f, 0.08f, 0.1f);
                foot.GetComponent<Renderer>().sharedMaterial = material;
                Object.DestroyImmediate(foot.GetComponent<Collider>());
            }

            var m = root.AddComponent<Mannequin>();
            m.bones = bones;
            return m;
        }

        /// <summary>Adds a prop (gun, hat, briefcase) as a cube attached to a part, without a collider.</summary>
        public Transform Attach(Part part, string name, Vector3 localPos, Vector3 size, Material material, bool isMuzzle = false)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(bones[(int)part], false);
            go.transform.localPosition = localPos;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = material;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            if (isMuzzle)
            {
                var tip = new GameObject("Muzzle").transform;
                tip.SetParent(go.transform, false);
                tip.localPosition = new Vector3(0f, -0.55f, 0f);
                muzzle = tip;
            }
            return go.transform;
        }
    }
}
