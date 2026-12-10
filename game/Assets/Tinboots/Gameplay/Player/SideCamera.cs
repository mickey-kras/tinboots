using UnityEngine;

namespace Tinboots.Gameplay.Player
{
    /// <summary>Follows the target along x with a little look-ahead, inside the level's bounds.</summary>
    public sealed class SideCamera : MonoBehaviour
    {
        [SerializeField] Transform target;
        [SerializeField] float lookAhead = 1.2f;
        [SerializeField] float damping = 3.5f;
        [SerializeField] float minX = -9f;
        [SerializeField] float maxX = 9f;

        float lead;

        void LateUpdate()
        {
            if (target == null) return;
            float facing = Mathf.Sign(Vector3.Dot(target.forward, Vector3.right) + 1e-4f);
            lead = Mathf.Lerp(lead, facing * lookAhead, 1f - Mathf.Exp(-2f * Time.deltaTime));
            var p = transform.position;
            float x = Mathf.Clamp(target.position.x + lead, minX, maxX);
            p.x = Mathf.Lerp(p.x, x, 1f - Mathf.Exp(-damping * Time.deltaTime));
            transform.position = p;
        }
    }
}
