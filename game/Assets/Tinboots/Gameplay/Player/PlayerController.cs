using UnityEngine;
using UnityEngine.InputSystem;

namespace Tinboots.Gameplay.Player
{
    /// <summary>
    /// Side-view controller for a 3D character on a flat play line (z fixed).
    /// Runs by default (Shift walks), Space jumps; gamepad left stick, left trigger to walk, south button to jump.
    ///
    /// Movement has inertia: releasing the stick slides to a stop, and reversing while running
    /// starts a skid — the character keeps sliding the old way, braking, then swings round and
    /// accelerates off. Pressing the old direction again during the skid cancels it. Slow
    /// reversals use the quick pivot instead. Rotation always comes from this script (through the
    /// camera-facing side); turn clips only animate the body.
    ///
    /// Jumps pick a standing or running clip and play it at the speed that fits the real air time.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class PlayerController : MonoBehaviour
    {
        [SerializeField] Animator animator;
        [Header("Ground")]
        [SerializeField] float runSpeed = 4.4f;
        [SerializeField] float walkSpeed = 1.6f;
        [SerializeField] float acceleration = 16f;
        [SerializeField] float releaseDeceleration = 9f;    // stick released: slide to a stop
        [SerializeField] float skidDeceleration = 6.5f;     // reversing at speed: a ~1.4 m, ~0.5 s slide
        [SerializeField] float skidAbove = 2.6f;            // reversals faster than this skid
        [Header("Turning")]
        [SerializeField] float pivotTurnSpeed = 450f;       // degrees per second, standing pivot
        [SerializeField] float skidTurnSpeed = 600f;        // swing at the end of a skid
        [SerializeField] float skidTurnBelow = 1.2f;        // start the swing when the skid has slowed to this
        [SerializeField] float resumeWithin = 25f;
        [Header("Air")]
        [SerializeField] float jumpHeight = 1.15f;
        [SerializeField] float gravity = -24f;
        [SerializeField] float runJumpAbove = 2.6f;
        [SerializeField] float standJumpClipAir = 0.533f;   // length of each airborne clip at speed 1
        [SerializeField] float runJumpClipAir = 0.8f;
        [SerializeField] float runLandTime = 0.68f;         // landing absorb before the run picks up again
        [SerializeField] float standLandTime = 0.38f;
        [SerializeField] float crossFade = 0.12f;
        [SerializeField] float landExitFade = 0.3f;         // ease out of a landing so the head and torso settle, not snap

        static readonly int JumpSpeedId = Animator.StringToHash("JumpSpeed");

        CharacterController body;
        float playLineZ;
        float velocityX, velocityY;
        int facing = 1;                // +1 = screen right, -1 = screen left
        float yaw, targetYaw;
        bool turning, skidding, airborne, skidSwing, standLanding;
        float landTimer;
        string state;

        public float VelocityX => velocityX;
        public int Facing => facing;
        public bool Airborne => airborne;

        float holdFacingUntil, forceUntil, forceSpeed;
        int forceSide;

        /// <summary>Turn to face a side (aiming), if standing or running on the ground.</summary>
        public void Face(int side)
        {
            if (side == 0 || side == facing || airborne || skidding) return;
            StartPivot(side);
        }

        /// <summary>Keep the current facing for a while even when moving the other way (backpedal).</summary>
        public void HoldFacing(float seconds) => holdFacingUntil = Mathf.Max(holdFacingUntil, Time.time + seconds);

        /// <summary>Override input with a sprint toward <paramref name="side"/> (panic rush).</summary>
        public void ForceRun(int side, float seconds, float speed)
        {
            forceSide = side; forceSpeed = speed; forceUntil = Time.time + seconds;
            Face(side);
        }

        void Awake()
        {
            body = GetComponent<CharacterController>();
            if (animator == null) animator = GetComponentInChildren<Animator>();
            playLineZ = transform.position.z;
            facing = Vector3.Dot(transform.forward, Vector3.right) >= 0f ? 1 : -1;
            yaw = targetYaw = FacingYaw;
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            ReadInput(out float move, out bool walk, out bool jump);
            bool forced = Time.time < forceUntil;
            if (forced) { move = forceSide; walk = false; jump = false; }
            bool grounded = body.isGrounded;
            int moveSign = move > 0.2f ? 1 : move < -0.2f ? -1 : 0;
            bool backpedal = !forced && Time.time < holdFacingUntil && moveSign != 0 && moveSign != facing;
            float speedCap = forced ? forceSpeed : walk || backpedal ? walkSpeed : runSpeed;

            // --- landing / jumping ---
            if (grounded && velocityY < 0f) velocityY = -2f;
            if (airborne && grounded && velocityY <= 0f)
            {
                airborne = false;
                bool runLanding = Mathf.Abs(velocityX) > runJumpAbove;
                standLanding = !runLanding;
                Play(runLanding ? "JumpRunLand" : "JumpStandLand", 0.05f, restart: true);
                landTimer = runLanding ? runLandTime : standLandTime;
            }
            bool wasLanding = landTimer > 0f;
            if (landTimer > 0f) landTimer -= dt;
            if (jump && grounded && !skidding && !airborne && landTimer <= 0.1f)
            {
                velocityY = Mathf.Sqrt(2f * -gravity * jumpHeight);
                float airTime = 2f * velocityY / -gravity;
                bool running = Mathf.Abs(velocityX) > runJumpAbove;
                animator.SetFloat(JumpSpeedId, (running ? runJumpClipAir : standJumpClipAir) / airTime);
                Play(running ? "JumpRunAir" : "JumpStandAir", 0.06f, restart: true);
                airborne = true; turning = false; yaw = targetYaw;
            }
            velocityY += gravity * dt;

            // --- direction changes ---
            if (!airborne && moveSign != 0 && moveSign != facing && !skidding && !backpedal)
            {
                if (Mathf.Abs(velocityX) > skidAbove && Mathf.Sign(velocityX) == facing)
                {
                    skidding = true;
                    Play("Brake", 0.08f, restart: true);   // skid facing forward; the swing comes after
                }
                else StartPivot(moveSign);
            }
            if (skidding && moveSign == facing)                     // changed his mind: keep running
            {
                skidding = false;
                state = null;
            }
            if (skidding && Mathf.Abs(velocityX) < skidTurnBelow)
            {
                skidding = false;
                skidSwing = true;
                StartPivot(-facing);
            }

            // --- rotation (only ever done here) ---
            if (turning)
            {
                float rate = skidSwing ? skidTurnSpeed : pivotTurnSpeed;
                yaw = Mathf.MoveTowards(yaw, targetYaw, rate * dt);
                if (Mathf.Approximately(yaw, targetYaw)) { turning = false; skidSwing = false; }
            }
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            bool swinging = turning && Mathf.Abs(targetYaw - yaw) > resumeWithin;

            // --- horizontal speed with inertia ---
            bool absorbing = standLanding && landTimer > 0f && !forced;
            float wanted = skidding || swinging || absorbing ? 0f : moveSign * speedCap;
            float rateX = skidding ? skidDeceleration
                        : moveSign == 0 ? releaseDeceleration
                        : acceleration;
            // no steering in the air: the take-off speed carries the jump; input applies after landing
            if (!airborne) velocityX = Mathf.MoveTowards(velocityX, wanted, rateX * dt);
            body.Move(new Vector3(velocityX, velocityY, 0f) * dt);
            var p = transform.position; p.z = playLineZ; transform.position = p;

            // --- locomotion animation ---
            if (airborne || skidding || swinging || landTimer > 0f) return;
            float speed = Mathf.Abs(velocityX);
            Play(speed < 0.15f ? "Idle" : speed > (walkSpeed + runSpeed) * 0.5f ? "Run" : "Walk", wasLanding ? landExitFade : -1f);
        }

        void StartPivot(int side)
        {
            facing = side;
            targetYaw = FacingYaw;
            turning = true;
            Play(targetYaw > yaw ? "TurnFromRight" : "TurnFromLeft", 0.06f, restart: true);
        }

        // Root motion is ignored: clips only animate the body; rotation and position come from Update.
        void OnAnimatorMove() { }

        float FacingYaw => facing > 0 ? 90f : 270f;

        void Play(string next, float fade = -1f, bool restart = false)
        {
            if ((next == state && !restart) || animator == null) return;
            animator.CrossFadeInFixedTime(next, fade < 0f ? crossFade : fade, 0, 0f);
            state = next;
        }

        static void ReadInput(out float move, out bool walk, out bool jump)
        {
            move = 0f; walk = false; jump = false;
            var k = Keyboard.current;
            if (k != null)
            {
                if (k.aKey.isPressed || k.leftArrowKey.isPressed) move -= 1f;
                if (k.dKey.isPressed || k.rightArrowKey.isPressed) move += 1f;
                walk |= k.leftShiftKey.isPressed || k.rightShiftKey.isPressed;
                jump |= k.spaceKey.wasPressedThisFrame;
            }
            var g = Gamepad.current;
            if (g != null)
            {
                float x = g.leftStick.ReadValue().x;
                if (Mathf.Abs(x) > Mathf.Abs(move)) move = x;
                walk |= g.leftTrigger.isPressed || (Mathf.Abs(x) > 0.2f && Mathf.Abs(x) < 0.6f);
                jump |= g.buttonSouth.wasPressedThisFrame;
            }
        }
    }
}
