using UnityEngine;
using UnityEngine.InputSystem;

namespace Tinboots.Gameplay.Player
{
    /// <summary>
    /// Over-the-shoulder orbit camera for the third-person test. Mouse or right stick orbits;
    /// when the player moves without touching the camera, it eases round behind them.
    /// Pulls in when level geometry gets between it and the player.
    /// </summary>
    public sealed class ChaseCamera : MonoBehaviour
    {
        [SerializeField] Transform target;
        [SerializeField] float distance = 5f;
        [SerializeField] float height = 1.5f;              // look-at point above the feet
        [SerializeField] float shoulder = 0.45f;            // offset right of the player
        [SerializeField] float pitch = 14f;
        [SerializeField] Vector2 pitchLimits = new(-10f, 55f);
        [SerializeField] float mouseSensitivity = 0.12f;
        [SerializeField] float stickSpeed = 160f;
        [SerializeField] float autoFollow = 1.6f;           // how fast it swings behind a moving player
        [SerializeField] float followDamping = 12f;
        [SerializeField] LayerMask obstacles = ~0;

        float yaw, idleInput;
        Vector3 focus;

        void Start() => Snap();

        /// <summary>Jump straight behind the target (after a teleport or respawn).</summary>
        public void Snap()
        {
            if (target == null) return;
            yaw = target.eulerAngles.y;
            focus = target.position + Vector3.up * height;
        }

        void LateUpdate()
        {
            if (target == null) return;
            float dt = Time.deltaTime;
            Vector2 look = Vector2.zero;
            if (Mouse.current != null) look += Mouse.current.delta.ReadValue() * mouseSensitivity;
            if (Gamepad.current != null) look += Gamepad.current.rightStick.ReadValue() * stickSpeed * dt;
            yaw += look.x;
            pitch = Mathf.Clamp(pitch - look.y, pitchLimits.x, pitchLimits.y);
            idleInput = look.sqrMagnitude > 0.0001f ? 0f : idleInput + dt;

            // after a moment without camera input, drift behind the direction the player faces
            var moving = target.GetComponent<CharacterController>();
            if (idleInput > 0.8f && moving != null && new Vector2(moving.velocity.x, moving.velocity.z).sqrMagnitude > 1f)
                yaw = Mathf.LerpAngle(yaw, target.eulerAngles.y, 1f - Mathf.Exp(-autoFollow * dt));

            focus = Vector3.Lerp(focus, target.position + Vector3.up * height, 1f - Mathf.Exp(-followDamping * dt));
            var rot = Quaternion.Euler(pitch, yaw, 0f);
            var pivot = focus + rot * Vector3.right * shoulder;
            float d = distance;
            if (Physics.SphereCast(pivot, 0.25f, rot * Vector3.back, out var hit, distance, obstacles, QueryTriggerInteraction.Ignore)
                && !hit.transform.IsChildOf(target))
                d = Mathf.Max(0.8f, hit.distance - 0.1f);
            transform.SetPositionAndRotation(pivot + rot * Vector3.back * d, rot);
        }
    }
}
