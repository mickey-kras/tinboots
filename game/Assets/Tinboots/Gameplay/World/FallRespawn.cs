using UnityEngine;

namespace Tinboots.Gameplay.World
{
    /// <summary>
    /// Puts the player back on the last solid ground after a long fall (into the mine chasm,
    /// off the world edge). Short drops between quarry terraces are allowed.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class FallRespawn : MonoBehaviour
    {
        [SerializeField] float maxDrop = 10f;
        CharacterController body;
        Vector3 safe;
        Quaternion safeRot;
        float groundedFor;

        void Awake() { body = GetComponent<CharacterController>(); MarkSafe(); }

        public void MarkSafe() { safe = transform.position; safeRot = transform.rotation; groundedFor = 0f; }

        void LateUpdate()
        {
            if (body.isGrounded)
            {
                groundedFor += Time.deltaTime;
                if (groundedFor > 0.4f) { safe = transform.position; safeRot = transform.rotation; }
            }
            else groundedFor = 0f;

            if (transform.position.y < safe.y - maxDrop)
            {
                body.enabled = false;
                transform.SetPositionAndRotation(safe + Vector3.up * 0.1f, safeRot);
                body.enabled = true;
                var cam = Camera.main != null ? Camera.main.GetComponent<Player.ChaseCamera>() : null;
                if (cam != null) cam.Snap();
            }
        }
    }
}
