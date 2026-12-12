using UnityEngine;
using UnityEngine.InputSystem;
using Tinboots.Gameplay.Player;

namespace Tinboots.InkTest
{
    /// <summary>
    /// The player's revolver for the ink playground. The mouse aims on the play line: the arm, torso
    /// and head follow through humanoid IK, and the character turns to face the aim when standing
    /// (or when firing, then backpedals for a moment). Left click fires six rounds; R reloads.
    ///
    /// Clicking with an empty gun does not reload: he panics. The empty revolver is thrown at
    /// whoever is in front, and he sprints at them screaming, stabbing wildly with a knife,
    /// desperate rather than heroic. R afterwards gets the gun back.
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public sealed class PlayerGun : MonoBehaviour
    {
        [SerializeField] Camera cam;
        [SerializeField] Material ink;
        [SerializeField] int magazine = 6;
        [SerializeField] float fireInterval = 0.17f;
        [SerializeField] float reloadTime = 1.3f;
        [SerializeField] float panicTime = 1.15f;
        [SerializeField] float panicSpeed = 6.8f;

        Animator animator;
        PlayerController controller;
        Transform shoulder, chest, head, gun, knife;
        float armLength, nextShot, reloadDone = -1f, panicUntil, nextStab, recoil, aimWeight;
        int rounds;
        bool armed = true;
        Vector3 aim, dir = Vector3.right;
        GUIStyle hud, bubble;

        void Awake()
        {
            animator = GetComponent<Animator>();
            controller = GetComponent<PlayerController>();
            rounds = magazine;
        }

        void Start()
        {
            shoulder = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            chest = animator.GetBoneTransform(HumanBodyBones.UpperChest) ?? animator.GetBoneTransform(HumanBodyBones.Chest);
            head = animator.GetBoneTransform(HumanBodyBones.Head);
            var elbow = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            var hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            armLength = (Vector3.Distance(shoulder.position, elbow.position) + Vector3.Distance(elbow.position, hand.position)) * 0.92f;
            gun = Prop("Revolver", new Vector3(0.045f, 0.07f, 0.3f));
            knife = Prop("Knife", new Vector3(0.02f, 0.04f, 0.26f));
            knife.gameObject.SetActive(false);
        }

        Transform Prop(string name, Vector3 size)
        {
            var p = GameObject.CreatePrimitive(PrimitiveType.Cube);
            p.name = name;
            Destroy(p.GetComponent<Collider>());
            p.transform.localScale = size;
            p.GetComponent<Renderer>().sharedMaterial = ink;
            return p.transform;
        }

        bool Panicking => Time.time < panicUntil;

        void Update()
        {
            var mouse = Mouse.current;
            var kb = Keyboard.current;
            if (mouse != null && cam != null)
            {
                var ray = cam.ScreenPointToRay(mouse.position.ReadValue());
                var plane = new Plane(Vector3.back, new Vector3(0f, 0f, transform.position.z));
                if (plane.Raycast(ray, out float d)) aim = ray.GetPoint(d);
            }
            var from = chest.position;
            dir = (aim - from).sqrMagnitude > 0.01f ? (aim - from).normalized : dir;
            int side = aim.x >= transform.position.x ? 1 : -1;

            if (!Panicking && Mathf.Abs(controller.VelocityX) < 0.4f) controller.Face(side);

            if (reloadDone > 0f && Time.time >= reloadDone) { reloadDone = -1f; rounds = magazine; armed = true; }
            if (kb != null && kb.rKey.wasPressedThisFrame && reloadDone < 0f && !Panicking && rounds < magazine)
                reloadDone = Time.time + reloadTime;

            bool click = mouse != null && mouse.leftButton.wasPressedThisFrame;
            bool hold = mouse != null && mouse.leftButton.isPressed;
            if (!Panicking && reloadDone < 0f && Time.time >= nextShot && (click || (hold && armed && rounds > 0)))
            {
                if (armed && rounds > 0) Fire(side);
                else if (click) Panic(side);
            }
            if (Panicking) Stab();
            recoil = Mathf.MoveTowards(recoil, 0f, Time.deltaTime * 6f);
            float wantAim = Panicking || reloadDone > 0f || controller.Airborne && !armed ? 0.35f : 1f;
            aimWeight = Mathf.MoveTowards(aimWeight, wantAim, Time.deltaTime * 6f);
        }

        void Fire(int side)
        {
            nextShot = Time.time + fireInterval;
            rounds--;
            controller.Face(side);
            controller.HoldFacing(0.8f);
            var muzzle = gun.position + gun.forward * 0.17f;
            InkTestDirector.Instance?.Shoot(muzzle, (aim - muzzle).normalized, transform);
            recoil = 1f;
        }

        void Panic(int side)
        {
            armed = false;
            panicUntil = Time.time + panicTime;
            controller.ForceRun(side, panicTime, panicSpeed);
            // the empty gun gets thrown first
            var thrown = Instantiate(gun.gameObject, gun.position, gun.rotation);
            thrown.name = "Thrown Revolver";
            var box = thrown.AddComponent<BoxCollider>();
            box.size = Vector3.one;
            var rb = thrown.AddComponent<Rigidbody>();
            rb.mass = 1.2f;
            rb.linearVelocity = dir * 14f + Vector3.up * 2f;
            rb.angularVelocity = new Vector3(0f, 0f, -side * 25f);
            Destroy(thrown, 6f);
            nextStab = Time.time + 0.25f;
        }

        void Stab()
        {
            if (Time.time < nextStab) return;
            nextStab = Time.time + 0.12f;
            var at = chest.position + new Vector3(controller.Facing, 0f, 0f) * 0.75f;
            foreach (var c in Physics.OverlapSphere(at, 0.55f, ~0, QueryTriggerInteraction.Ignore))
            {
                var m = c.GetComponentInParent<Mannequin>();
                if (m == null || m.Dead) continue;
                var stabDir = new Vector3(controller.Facing, Random.Range(-0.3f, 0.5f), 0f).normalized;
                InkTestDirector.Instance?.Wound(m, c.attachedRigidbody, c.transform, c.ClosestPoint(at), stabDir, 30f, 140);
                return;
            }
        }

        void LateUpdate()
        {
            var hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            gun.gameObject.SetActive(armed && !Panicking);
            knife.gameObject.SetActive(Panicking);
            var grip = Quaternion.LookRotation(dir, Vector3.up);
            gun.SetPositionAndRotation(hand.position + dir * 0.08f, grip);
            float wild = Mathf.Sin(Time.time * 38f) * 70f;
            knife.SetPositionAndRotation(hand.position, Quaternion.LookRotation(Quaternion.AngleAxis(wild, Vector3.forward) * dir));
        }

        void OnAnimatorIK(int layer)
        {
            if (shoulder == null) return;
            var target = shoulder.position + dir * armLength;
            target += Vector3.up * recoil * 0.12f - dir * recoil * 0.06f;      // kick back and up
            if (Panicking)                                                     // frantic overhand stabbing
            {
                float t = Time.time * 22f;
                target = chest.position + new Vector3(controller.Facing * (0.35f + 0.3f * Mathf.Sin(t)), 0.35f * Mathf.Cos(t), -0.15f);
            }
            animator.SetIKPositionWeight(AvatarIKGoal.RightHand, Panicking ? 1f : aimWeight);
            animator.SetIKPosition(AvatarIKGoal.RightHand, target);
            animator.SetLookAtWeight(aimWeight, 0.35f, 0.9f, 0f, 0.6f);
            animator.SetLookAtPosition(Panicking ? chest.position + new Vector3(controller.Facing * 3f, 0.4f, 0f) : aim);
        }

        void OnGUI()
        {
            hud ??= new GUIStyle(GUI.skin.label) { fontSize = 26, fontStyle = FontStyle.Bold, normal = { textColor = new Color(0.08f, 0.07f, 0.07f) } };
            bubble ??= new GUIStyle(GUI.skin.label)
            {
                fontSize = 30, fontStyle = FontStyle.BoldAndItalic, alignment = TextAnchor.MiddleCenter,
                normal = { textColor = new Color(0.75f, 0.02f, 0.03f) },
            };
            string ammo = reloadDone > 0f ? "reloading…" : armed ? new string('●', rounds) + new string('○', magazine - rounds) : "no gun";
            GUI.Label(new Rect(24f, Screen.height - 64f, 500f, 40f), ammo, hud);
            var small = new GUIStyle(hud) { fontSize = 13, fontStyle = FontStyle.Normal };
            string tip = armed && rounds > 0 ? "A/D run · space jump · mouse aim · click shoot · R reload"
                : "EMPTY: click to PANIC · R to reload";
            GUI.Label(new Rect(24f, Screen.height - 30f, 600f, 24f), tip, small);
            if (Panicking && head != null)
            {
                var p = cam.WorldToScreenPoint(head.position + Vector3.up * 0.55f);
                float jitter = Mathf.Sin(Time.time * 60f) * 3f;
                GUI.Label(new Rect(p.x - 150f + jitter, Screen.height - p.y - 25f, 300f, 50f), "AAAAAAAAAH!!", bubble);
            }
        }
    }
}
