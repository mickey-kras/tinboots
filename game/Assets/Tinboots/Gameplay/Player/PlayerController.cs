using UnityEngine;
using UnityEngine.InputSystem;

namespace Tinboots.Gameplay.Player
{
    /// <summary>
    /// Side-view controller for a 3D character on a flat play line (z fixed).
    /// A/D or arrows walk, Shift runs, Space jumps; gamepad left stick and south button too.
    /// Reversing direction plays a 180° pivot clip: the clip's own root rotation turns the
    /// character (nothing else rotates it), and the clip is mirrored for the other direction so
    /// both turns swing through the camera-facing side.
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
        [SerializeField] float maxTurnTime = 1.2f;

        CharacterController body;
        float playLineZ;
        float velocityX, velocityY;
        int facing = 1;               // +1 = screen right, -1 = screen left
        bool turning;
        float turnClock;
        string state;

        void Awake()
        {
            body = GetComponent<CharacterController>();
            if (animator == null) animator = GetComponentInChildren<Animator>();
            playLineZ = transform.position.z;
            facing = Vector3.Dot(transform.forward, Vector3.right) >= 0f ? 1 : -1;
            SnapFacing();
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

            int wanted = move > 0.2f ? 1 : move < -0.2f ? -1 : facing;
            if (wanted != facing && !turning && grounded)
            {
                turning = true; turnClock = 0f;
                Play(facing > 0 ? "TurnFromRight" : "TurnFromLeft", 0.08f);
                facing = wanted;
                velocityX = 0f;
            }

            if (turning)
            {
                turnClock += dt;
                var info = animator.GetCurrentAnimatorStateInfo(0);
                bool inTurn = info.IsName("TurnFromRight") || info.IsName("TurnFromLeft");
                if ((inTurn && info.normalizedTime >= 0.97f) || turnClock > maxTurnTime)
                {
                    turning = false;
                    SnapFacing();
                }
            }

            float target = turning ? 0f : move * (run ? runSpeed : walkSpeed);
            velocityX = Mathf.MoveTowards(velocityX, target, acceleration * dt);
            body.Move(new Vector3(velocityX, velocityY, 0f) * dt);
            var p = transform.position; p.z = playLineZ; transform.position = p;

            if (turning || !body.isGrounded) return;
            float speed = Mathf.Abs(velocityX);
            Play(speed < 0.15f ? "Idle" : speed > (walkSpeed + runSpeed) * 0.5f ? "Run" : "Walk");
        }

        // Only the turn's rotation is taken from the animation; position always comes from Update.
        void OnAnimatorMove()
        {
            if (!turning) return;
            var d = animator.deltaRotation.eulerAngles.y;
            transform.rotation = Quaternion.Euler(0f, transform.eulerAngles.y + d, 0f);
        }

        void SnapFacing() => transform.rotation = Quaternion.Euler(0f, facing > 0 ? 90f : 270f, 0f);

        void Play(string next, float fade = -1f)
        {
            if (next == state || animator == null) return;
            animator.CrossFadeInFixedTime(next, fade < 0f ? crossFade : fade);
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
