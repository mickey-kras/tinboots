using UnityEngine;
using UnityEngine.InputSystem;

namespace Tinboots.Gameplay.Player
{
    /// <summary>
    /// Side-view controller for a 3D character on a flat play line (z fixed).
    /// A/D or arrows walk, Shift runs, Space jumps; gamepad left stick and south button too.
    /// Reversing direction swings the character round through the camera-facing side at
    /// turnSpeed while a pivot clip (mirrored per side) moves the feet. The clip never rotates the
    /// character, so the turn is fast and can be reversed mid-way: press back and he swings back.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class PlayerController : MonoBehaviour
    {
        [SerializeField] Animator animator;
        [SerializeField] float walkSpeed = 1.6f;
        [SerializeField] float runSpeed = 4.2f;
        [SerializeField] float acceleration = 14f;
        [SerializeField] float jumpHeight = 1.1f;
        [SerializeField] float gravity = -22f;
        [SerializeField] float crossFade = 0.12f;
        [SerializeField] float turnSpeed = 450f;          // degrees per second
        [SerializeField] float resumeWithin = 25f;        // start moving when this close to facing

        CharacterController body;
        float playLineZ;
        float velocityX, velocityY;
        int facing = 1;               // +1 = screen right, -1 = screen left
        bool turning;
        float yaw, targetYaw;
        string state;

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
            ReadInput(out float move, out bool run, out bool jump);

            bool grounded = body.isGrounded;
            if (grounded && velocityY < 0f) velocityY = -2f;
            if (jump && grounded && !turning)
            {
                velocityY = Mathf.Sqrt(2f * -gravity * jumpHeight);
                Play("Jump");
            }
            velocityY += gravity * dt;

            // 90 = right, 270 = left; moving between them by the shortest numeric path passes 180,
            // so both turns swing through the camera-facing side, and a reversal just retargets.
            int wanted = move > 0.2f ? 1 : move < -0.2f ? -1 : facing;
            if (wanted != facing && grounded)
            {
                facing = wanted;
                targetYaw = FacingYaw;
                turning = true;
                Play(targetYaw > yaw ? "TurnFromRight" : "TurnFromLeft", 0.06f, restart: true);
            }
            if (turning)
            {
                yaw = Mathf.MoveTowards(yaw, targetYaw, turnSpeed * dt);
                transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                if (Mathf.Approximately(yaw, targetYaw)) turning = false;
            }
            bool settling = turning && Mathf.Abs(targetYaw - yaw) > resumeWithin;

            float target = settling ? 0f : move * (run ? runSpeed : walkSpeed);
            velocityX = Mathf.MoveTowards(velocityX, target, acceleration * dt);
            body.Move(new Vector3(velocityX, velocityY, 0f) * dt);
            var p = transform.position; p.z = playLineZ; transform.position = p;

            if (settling || !body.isGrounded) return;
            float speed = Mathf.Abs(velocityX);
            Play(speed < 0.15f ? "Idle" : speed > (walkSpeed + runSpeed) * 0.5f ? "Run" : "Walk");
        }

        // Root motion is ignored: the turn clip only animates the body; rotation and position come from Update.
        void OnAnimatorMove() { }

        float FacingYaw => facing > 0 ? 90f : 270f;

        void Play(string next, float fade = -1f, bool restart = false)
        {
            if ((next == state && !restart) || animator == null) return;
            animator.CrossFadeInFixedTime(next, fade < 0f ? crossFade : fade, 0, 0f);
            state = next;
        }

        static void ReadInput(out float move, out bool run, out bool jump)
        {
            move = 0f; run = false; jump = false;
            var k = Keyboard.current;
            if (k != null)
            {
                if (k.aKey.isPressed || k.leftArrowKey.isPressed) move -= 1f;
                if (k.dKey.isPressed || k.rightArrowKey.isPressed) move += 1f;
                run |= k.leftShiftKey.isPressed || k.rightShiftKey.isPressed;
                jump |= k.spaceKey.wasPressedThisFrame;
            }
            var g = Gamepad.current;
            if (g != null)
            {
                float x = g.leftStick.ReadValue().x;
                if (Mathf.Abs(x) > Mathf.Abs(move)) move = x;
                run |= Mathf.Abs(x) > 0.8f || g.rightTrigger.isPressed;
                jump |= g.buttonSouth.wasPressedThisFrame;
            }
        }
    }
}
