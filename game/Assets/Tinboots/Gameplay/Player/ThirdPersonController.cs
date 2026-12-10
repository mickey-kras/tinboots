using UnityEngine;
using UnityEngine.InputSystem;

namespace Tinboots.Gameplay.Player
{
    /// <summary>
    /// Free 3D movement for the third-person test: camera-relative, runs by default (Shift walks),
    /// Space jumps. Uses the same animator states and timings as the side-view PlayerController:
    /// the body turns toward the move direction, a hard reversal at running speed skids first,
    /// jumps keep their take-off speed in the air, and landings play their absorb.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class ThirdPersonController : MonoBehaviour
    {
        [SerializeField] Animator animator;
        [SerializeField] Transform cameraRig;
        [Header("Ground")]
        [SerializeField] float runSpeed = 4.4f;
        [SerializeField] float walkSpeed = 1.6f;
        [SerializeField] float acceleration = 16f;
        [SerializeField] float releaseDeceleration = 9f;
        [SerializeField] float skidDeceleration = 6.5f;
        [SerializeField] float skidAbove = 2.6f;
        [SerializeField] float skidAngle = 135f;            // reversing more than this at speed skids
        [SerializeField] float turnSpeed = 720f;            // degrees per second toward the move direction
        [Header("Air")]
        [SerializeField] float jumpHeight = 1.15f;
        [SerializeField] float gravity = -24f;
        [SerializeField] float runJumpAbove = 2.6f;
        [SerializeField] float standJumpClipAir = 0.533f;
        [SerializeField] float runJumpClipAir = 0.8f;
        [SerializeField] float runLandTime = 0.68f;
        [SerializeField] float standLandTime = 0.38f;
        [SerializeField] float crossFade = 0.12f;
        [SerializeField] float landExitFade = 0.3f;

        static readonly int JumpSpeedId = Animator.StringToHash("JumpSpeed");
        CharacterController body;
        Vector3 velocity;          // horizontal
        float velocityY, landTimer;
        bool airborne, skidding, standLanding;
        string state;

        void Awake()
        {
            body = GetComponent<CharacterController>();
            if (animator == null) animator = GetComponentInChildren<Animator>();
            if (cameraRig == null && Camera.main != null) cameraRig = Camera.main.transform;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            ReadInput(out Vector2 stick, out bool walk, out bool jump);
            Vector3 wish = Vector3.zero;
            if (stick.sqrMagnitude > 0.04f && cameraRig != null)
            {
                var fwd = Vector3.ProjectOnPlane(cameraRig.forward, Vector3.up).normalized;
                var right = Vector3.Cross(Vector3.up, fwd);
                wish = Vector3.ClampMagnitude(fwd * stick.y + right * stick.x, 1f);
            }
            float speedCap = walk ? walkSpeed : runSpeed;
            bool grounded = body.isGrounded;

            // --- landing / jumping ---
            if (grounded && velocityY < 0f) velocityY = -2f;
            if (airborne && grounded && velocityY <= 0f)
            {
                airborne = false;
                bool runLanding = velocity.magnitude > runJumpAbove;
                standLanding = !runLanding;
                Play(runLanding ? "JumpRunLand" : "JumpStandLand", 0.05f, true);
                landTimer = runLanding ? runLandTime : standLandTime;
            }
            bool wasLanding = landTimer > 0f;
            if (landTimer > 0f) landTimer -= dt;
            if (jump && grounded && !skidding && !airborne && landTimer <= 0.1f)
            {
                velocityY = Mathf.Sqrt(2f * -gravity * jumpHeight);
                float airTime = 2f * velocityY / -gravity;
                bool running = velocity.magnitude > runJumpAbove;
                animator.SetFloat(JumpSpeedId, (running ? runJumpClipAir : standJumpClipAir) / airTime);
                Play(running ? "JumpRunAir" : "JumpStandAir", 0.06f, true);
                airborne = true;
            }
            velocityY += gravity * dt;

            // --- skid on a hard reversal at speed ---
            float speed = velocity.magnitude;
            if (!airborne && !skidding && wish != Vector3.zero && speed > skidAbove &&
                Vector3.Angle(velocity, wish) > skidAngle)
            {
                skidding = true;
                Play("Brake", 0.08f, true);
            }
            if (skidding && (speed < 1.2f || wish == Vector3.zero || Vector3.Angle(velocity, wish) < 90f))
            {
                skidding = false;
                state = null;
            }

            // --- horizontal speed (no steering in the air) ---
            if (!airborne)
            {
                bool absorbing = standLanding && landTimer > 0f;
                Vector3 target = skidding || absorbing ? Vector3.zero : wish * speedCap;
                float rate = skidding ? skidDeceleration : wish == Vector3.zero ? releaseDeceleration : acceleration;
                velocity = Vector3.MoveTowards(velocity, target, rate * dt);
            }

            // --- facing: toward where we are going (a skid keeps facing its slide) ---
            Vector3 face = skidding ? velocity : airborne ? Vector3.zero : wish;
            if (face.sqrMagnitude > 0.01f)
            {
                var goal = Quaternion.LookRotation(face.normalized, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, goal, turnSpeed * dt);
            }

            body.Move(new Vector3(velocity.x, velocityY, velocity.z) * dt);

            if (airborne || skidding || landTimer > 0f) return;
            float s = velocity.magnitude;
            Play(s < 0.15f ? "Idle" : s > (walkSpeed + runSpeed) * 0.5f ? "Run" : "Walk", wasLanding ? landExitFade : -1f);
        }

        void OnAnimatorMove() { }

        void Play(string next, float fade = -1f, bool restart = false)
        {
            if ((next == state && !restart) || animator == null) return;
            animator.CrossFadeInFixedTime(next, fade < 0f ? crossFade : fade, 0, 0f);
            state = next;
        }

        static void ReadInput(out Vector2 stick, out bool walk, out bool jump)
        {
            stick = Vector2.zero; walk = false; jump = false;
            var k = Keyboard.current;
            if (k != null)
            {
                if (k.aKey.isPressed || k.leftArrowKey.isPressed) stick.x -= 1f;
                if (k.dKey.isPressed || k.rightArrowKey.isPressed) stick.x += 1f;
                if (k.wKey.isPressed || k.upArrowKey.isPressed) stick.y += 1f;
                if (k.sKey.isPressed || k.downArrowKey.isPressed) stick.y -= 1f;
                walk |= k.leftShiftKey.isPressed || k.rightShiftKey.isPressed;
                jump |= k.spaceKey.wasPressedThisFrame;
            }
            var g = Gamepad.current;
            if (g != null)
            {
                var s = g.leftStick.ReadValue();
                if (s.sqrMagnitude > stick.sqrMagnitude) stick = s;
                walk |= g.leftTrigger.isPressed || (s.magnitude > 0.2f && s.magnitude < 0.6f);
                jump |= g.buttonSouth.wasPressedThisFrame;
            }
        }
    }
}
