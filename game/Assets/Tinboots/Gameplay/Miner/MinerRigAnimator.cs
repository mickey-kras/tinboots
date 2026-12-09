using Tinboots.Gameplay.Weapons;
using UnityEngine;

namespace Tinboots.Gameplay.Miner
{
    /// <summary>
    /// Poses a <see cref="MinerRig"/> from what the miner is doing, every frame, on every
    /// machine: a run cycle driven by real speed (backwards when backpedalling), jump, fall and
    /// crouch poses, both hands on the held weapon through two-bone arm IK, the pickaxe swing,
    /// and facial expressions. No animation clips; the drawings are posed by code.
    /// </summary>
    public sealed class MinerRigAnimator : MonoBehaviour
    {
        public struct State
        {
            public Vector2 Position;
            public Vector2 Velocity;
            public Vector2 Aim;
            public bool Grounded;
            public bool Crouched;
            public WeaponSpec Weapon;
            public float SwingAge;
            public float Charge;
            public bool HasRope;
            public Vector2 RopeTarget;
            public float LastShotAge;
            public float LastHurtAge;
        }

        const float StrideLength = 1.5f;
        const float SwingSeconds = 0.22f;

        MinerRig rig;
        CharacterRoster roster;
        Transform pelvis, torso, head;
        Arm near, far;
        Leg nearLeg, farLeg;
        Vector3 pelvisRest;
        SpriteRenderer heldItem;
        float phase;
        float breath;
        float lastFacing = 1f;
        float turnUntil;
        string view = "three_quarter";

        const float TurnSeconds = 0.12f;

        sealed class Arm
        {
            public Transform Upper, Fore, Hand;
            public Vector2 UpperRest, ForeRest;
            public float L1, L2;
        }

        sealed class Leg
        {
            public Transform Thigh, Shin, Boot;
        }

        public void Init(MinerRig rigInstance, CharacterRoster equipment)
        {
            rig = rigInstance;
            roster = equipment;
            pelvis = rig.BoneTransform("pelvis");
            torso = rig.BoneTransform("torso");
            head = rig.BoneTransform("head");
            pelvisRest = pelvis.localPosition;
            near = MakeArm("near");
            far = MakeArm("far");
            nearLeg = new Leg { Thigh = rig.BoneTransform("thigh_near"), Shin = rig.BoneTransform("shin_near"), Boot = rig.BoneTransform("boot_near") };
            farLeg = new Leg { Thigh = rig.BoneTransform("thigh_far"), Shin = rig.BoneTransform("shin_far"), Boot = rig.BoneTransform("boot_far") };

            heldItem = new GameObject("Held").AddComponent<SpriteRenderer>();
            heldItem.transform.SetParent(rig.transform, false);
            heldItem.sortingOrder = rig.WeaponOrder;
        }

        Arm MakeArm(string side)
        {
            var arm = new Arm
            {
                Upper = rig.BoneTransform("upper_arm_" + side),
                Fore = rig.BoneTransform("forearm_" + side),
                Hand = rig.BoneTransform("hand_" + side),
            };
            arm.UpperRest = arm.Fore.localPosition;
            arm.ForeRest = arm.Hand.localPosition;
            arm.L1 = arm.UpperRest.magnitude;
            arm.L2 = arm.ForeRest.magnitude + 0.05f; // Reach to the middle of the hand.
            return arm;
        }

        public void Pose(in State s, float dt)
        {
            if (rig == null)
                return;
            float facing = s.Aim.x >= s.Position.x ? 1f : -1f;
            rig.transform.localScale = new Vector3(facing, 1f, 1f);
            // Turning swings through the front view, so the body reads as rotating.
            if (facing != lastFacing)
                turnUntil = Time.time + TurnSeconds;
            lastFacing = facing;
            view = Time.time < turnUntil ? "front" : (rig.SideProfileInPlay ? "side" : "three_quarter");
            rig.SetView(view);
            float forwardSpeed = s.Velocity.x * facing;
            float speed01 = Mathf.Clamp01(Mathf.Abs(s.Velocity.x) / 9f);

            ResetBones();
            PoseLegs(s, forwardSpeed, speed01, dt);
            breath += dt;
            // A fighter's forward lean, deeper when running toward the aim.
            float lean = -11f - (s.Grounded ? speed01 * 6f * Mathf.Sign(forwardSpeed) : 0f);
            torso.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(breath * 2.2f) * 1.2f + lean);

            Vector2 aimLocal = rig.transform.InverseTransformPoint(s.Aim);
            Vector2 shoulder = rig.transform.InverseTransformPoint(near.Upper.position);
            Vector2 aimDir = (aimLocal - shoulder).normalized;
            if (aimDir.sqrMagnitude < 0.5f)
                aimDir = Vector2.right;
            float aimAngle = Mathf.Clamp(Mathf.Atan2(aimDir.y, aimDir.x) * Mathf.Rad2Deg, -85f, 88f);
            head.localRotation = Quaternion.Euler(0f, 0f, Mathf.Clamp(aimAngle * 0.25f, -12f, 18f));

            PoseHands(s, aimAngle, facing);
            PoseFace(s);
        }

        void ResetBones()
        {
            pelvis.localPosition = pelvisRest;
            foreach (var t in new[] { pelvis, torso, head, nearLeg.Thigh, nearLeg.Shin, nearLeg.Boot, farLeg.Thigh, farLeg.Shin, farLeg.Boot })
                t.localRotation = Quaternion.identity;
        }

        void PoseLegs(in State s, float forwardSpeed, float speed01, float dt)
        {
            if (s.Crouched)
            {
                pelvis.localPosition = pelvisRest + Vector3.down * 0.3f;
                SetLeg(nearLeg, 62f, -105f, 40f);
                SetLeg(farLeg, 48f, -95f, 45f);
                return;
            }
            if (!s.Grounded && !s.HasRope)
            {
                if (s.Velocity.y > 0f)
                {
                    SetLeg(nearLeg, 40f, -70f, 25f);
                    SetLeg(farLeg, -12f, -35f, 10f);
                }
                else
                {
                    SetLeg(nearLeg, 18f, -25f, 5f);
                    SetLeg(farLeg, -22f, -45f, 15f);
                }
                return;
            }
            if (s.HasRope)
            {
                float sway = Mathf.Sin(Time.time * 3f) * 8f;
                SetLeg(nearLeg, 10f + sway, -20f, 0f);
                SetLeg(farLeg, -8f + sway, -30f, 0f);
                return;
            }

            // Run cycle: phase advances with ground speed, so feet keep pace and a backpedal
            // plays the cycle in reverse.
            phase += forwardSpeed * dt * (2f * Mathf.PI / StrideLength);
            float swing = 38f * speed01;
            float n = Mathf.Sin(phase);
            float f = Mathf.Sin(phase + Mathf.PI);
            // Standing still is a fighting lunge: front leg forward, back leg braced behind.
            float stance = 1f - speed01;
            SetLeg(nearLeg,
                n * swing + 42f * stance,
                -Mathf.Max(0f, Mathf.Cos(phase)) * 75f * speed01 - 14f * stance,
                -n * swing * 0.3f - 18f * stance);
            SetLeg(farLeg,
                f * swing - 38f * stance,
                -Mathf.Max(0f, Mathf.Cos(phase + Mathf.PI)) * 75f * speed01 - 30f * stance,
                -f * swing * 0.3f + 40f * stance);
            pelvis.localPosition = pelvisRest
                + Vector3.up * (Mathf.Abs(Mathf.Sin(phase)) * 0.06f * speed01)
                + Vector3.down * (0.16f * stance);
            pelvis.localRotation = Quaternion.Euler(0f, 0f, -4f * stance - 3f * speed01);
        }

        static void SetLeg(Leg leg, float thigh, float shin, float boot)
        {
            leg.Thigh.localRotation = Quaternion.Euler(0f, 0f, thigh);
            leg.Shin.localRotation = Quaternion.Euler(0f, 0f, shin);
            leg.Boot.localRotation = Quaternion.Euler(0f, 0f, boot);
        }

        void PoseHands(in State s, float aimAngle, float facing)
        {
            Vector2 shoulder = rig.transform.InverseTransformPoint(near.Upper.position);
            Quaternion aimRotation = Quaternion.Euler(0f, 0f, aimAngle);
            Vector2 aimDir = aimRotation * Vector3.right;
            WeaponSpec weapon = s.Weapon;
            heldItem.enabled = false;
            rig.SetVariant("hand_near", "grip");
            rig.SetVariant("hand_far", "grip");

            if (weapon == null || roster == null)
            {
                RelaxArms();
                return;
            }

            switch (weapon.Kind)
            {
                case WeaponKind.Gun:
                {
                    bool pistol = weapon == WeaponSpec.Pistol;
                    float scale = pistol ? 0.6f : 1f;
                    // Grip and foregrip as fractions of the carbine drawing.
                    // Held out at shoulder height with both arms extended, as in the concept.
                    Vector2 grip = shoulder + aimDir * (pistol ? 0.55f : 0.47f) + (Vector2)(aimRotation * new Vector3(0f, -0.04f));
                    float recoil = Mathf.Clamp01(1f - s.LastShotAge / 0.08f) * 0.05f;
                    grip -= aimDir * recoil;
                    Hold(roster.Carbine, grip, aimAngle, new Vector2(0.27f, 0.3f), scale);
                    Vector2 foregrip = grip + (Vector2)(aimRotation * new Vector3(0.24f * scale, 0.03f));
                    Reach(near, grip, -1f);
                    Reach(far, pistol ? grip + aimDir * 0.05f : foregrip, -1f);
                    break;
                }
                case WeaponKind.Melee:
                {
                    float t = s.SwingAge / SwingSeconds;
                    float swing = t >= 0f && t <= 1f ? Mathf.Lerp(80f, -45f, t) : 30f;
                    float angle = aimAngle + swing;
                    Vector2 dir = Quaternion.Euler(0f, 0f, angle) * Vector3.right;
                    Vector2 grip = shoulder + dir * 0.5f;
                    // The handle runs from the grip up to the head at about 58° in the drawing.
                    Hold(roster.Pickaxe, grip, angle - 58f, new Vector2(0.2f, 0.1f), 0.85f);
                    Reach(near, grip, -1f);
                    Reach(far, grip + dir * 0.12f, -1f);
                    break;
                }
                case WeaponKind.Throwable:
                {
                    rig.SetVariant("hand_near", "fist");
                    // Wind the throwing arm back further the harder the throw.
                    float windUp = s.Charge >= 0f ? s.Charge : 0f;
                    Vector2 back = Quaternion.Euler(0f, 0f, aimAngle + 150f * windUp + 30f) * Vector3.right;
                    Reach(near, shoulder + back * 0.6f, 1f);
                    Reach(far, shoulder + aimDir * 0.55f, -1f);
                    break;
                }
                case WeaponKind.Placeable:
                {
                    Vector2 chest = shoulder + new Vector2(0.32f, -0.3f);
                    Hold(roster.Concrete, chest, 0f, new Vector2(0.5f, 0.5f), 0.45f);
                    Reach(near, chest + new Vector2(-0.12f, -0.05f), -1f);
                    Reach(far, chest + new Vector2(0.12f, -0.05f), -1f);
                    break;
                }
            }

            if (s.HasRope)
            {
                Vector2 ropeLocal = rig.transform.InverseTransformPoint(s.RopeTarget);
                Vector2 farShoulder = rig.transform.InverseTransformPoint(far.Upper.position);
                Reach(far, farShoulder + (ropeLocal - farShoulder).normalized * 0.9f, 1f);
            }
        }

        void RelaxArms()
        {
            near.Upper.localRotation = far.Upper.localRotation = Quaternion.identity;
            near.Fore.localRotation = far.Fore.localRotation = Quaternion.identity;
        }

        /// <summary>Shows a held drawing so that its grip point lands on <paramref name="grip"/>.</summary>
        void Hold(Sprite sprite, Vector2 grip, float angle, Vector2 gripFraction, float scale)
        {
            if (sprite == null)
                return;
            heldItem.enabled = true;
            heldItem.sprite = sprite;
            Vector2 size = sprite.bounds.size * scale;
            Vector2 pivotFraction = new Vector2(sprite.pivot.x / sprite.rect.width, sprite.pivot.y / sprite.rect.height);
            Vector2 offset = Vector2.Scale(gripFraction - pivotFraction, size);
            var rotation = Quaternion.Euler(0f, 0f, angle);
            heldItem.transform.localRotation = rotation;
            heldItem.transform.localScale = Vector3.one * scale;
            heldItem.transform.localPosition = grip - (Vector2)(rotation * offset);
        }

        /// <summary>Two-bone IK in rig space: bends the arm so the hand reaches the target.</summary>
        void Reach(Arm arm, Vector2 target, float bend)
        {
            Transform parent = arm.Upper.parent;
            arm.Upper.localRotation = Quaternion.identity;
            arm.Fore.localRotation = Quaternion.identity;
            Vector2 s = rig.transform.InverseTransformPoint(arm.Upper.position);
            Vector2 toTarget = target - s;
            float d = Mathf.Clamp(toTarget.magnitude, 0.05f, arm.L1 + arm.L2 - 0.001f);
            float cosShoulder = Mathf.Clamp((arm.L1 * arm.L1 + d * d - arm.L2 * arm.L2) / (2f * arm.L1 * d), -1f, 1f);
            float cosElbow = Mathf.Clamp((arm.L1 * arm.L1 + arm.L2 * arm.L2 - d * d) / (2f * arm.L1 * arm.L2), -1f, 1f);
            float baseAngle = Mathf.Atan2(toTarget.y, toTarget.x) * Mathf.Rad2Deg;
            float upperAngle = baseAngle - bend * Mathf.Acos(cosShoulder) * Mathf.Rad2Deg;
            float foreAngle = upperAngle + bend * (180f - Mathf.Acos(cosElbow) * Mathf.Rad2Deg);

            // Convert absolute angles in rig space to local rotations, given the rest poses.
            float parentAngle = RigAngle(parent);
            float upperRest = Mathf.Atan2(arm.UpperRest.y, arm.UpperRest.x) * Mathf.Rad2Deg;
            float foreRest = Mathf.Atan2(arm.ForeRest.y, arm.ForeRest.x) * Mathf.Rad2Deg;
            float upperLocal = Mathf.DeltaAngle(0f, upperAngle - upperRest - parentAngle);
            arm.Upper.localRotation = Quaternion.Euler(0f, 0f, upperLocal);
            float foreLocal = Mathf.DeltaAngle(0f, foreAngle - foreRest - (parentAngle + upperLocal));
            arm.Fore.localRotation = Quaternion.Euler(0f, 0f, foreLocal);
        }

        float RigAngle(Transform t)
        {
            float angle = 0f;
            for (var x = t; x != null && x != rig.transform; x = x.parent)
                angle += x.localEulerAngles.z;
            return angle;
        }

        void PoseFace(in State s)
        {
            // A gun in hand means the scowl from the concept art.
            string expression = s.Weapon != null && s.Weapon.Kind == WeaponKind.Gun ? "focused" : "neutral";
            if (s.LastHurtAge < 0.4f)
                expression = "pain";
            else if (!s.Grounded && !s.HasRope && s.Velocity.y < -14f)
                expression = "startled";
            else if (s.LastShotAge < 0.6f || s.SwingAge < 0.4f || s.Charge >= 0f)
                expression = "focused";
            rig.SetExpression(expression, view);
        }
    }
}
