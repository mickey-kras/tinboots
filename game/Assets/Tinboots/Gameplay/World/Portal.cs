using UnityEngine;

namespace Tinboots.Gameplay.World
{
    /// <summary>
    /// Doorway volume: when the player's character controller centre enters the box, it is moved to
    /// the exit point, facing its forward, and the chase camera snaps behind it. Used for the quarry's
    /// mine entrance and the way back. Checks overlap itself each frame rather than relying on trigger
    /// callbacks, which a character controller does not always raise.
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public sealed class Portal : MonoBehaviour
    {
        [SerializeField] Transform exit;

        BoxCollider box;
        CharacterController player;
        bool inside;

        void Reset() => GetComponent<BoxCollider>().isTrigger = true;

        void Awake()
        {
            box = GetComponent<BoxCollider>();
            player = FindFirstObjectByType<Player.ThirdPersonController>()?.GetComponent<CharacterController>();
        }

        void Update()
        {
            if (exit == null || player == null) return;
            bool now = box.bounds.Contains(player.bounds.center);
            if (now && !inside) Send(player);
            inside = now;
        }

        void Send(CharacterController cc)
        {
            cc.enabled = false;
            cc.transform.SetPositionAndRotation(exit.position, Quaternion.Euler(0f, exit.eulerAngles.y, 0f));
            cc.enabled = true;
            Physics.SyncTransforms();
            var cam = Camera.main != null ? Camera.main.GetComponent<Player.ChaseCamera>() : null;
            if (cam != null) cam.Snap();
            if (cc.TryGetComponent<FallRespawn>(out var r)) r.MarkSafe();
        }
    }
}
