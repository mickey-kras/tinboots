using UnityEngine;

namespace Tinboots.Gameplay.Miner
{
    /// <summary>Follows this machine's miner and leans toward the crosshair.</summary>
    [RequireComponent(typeof(Camera))]
    public sealed class MinerCamera : MonoBehaviour
    {
        [SerializeField] float lookAhead = 0.3f;
        [SerializeField] float maxLookAhead = 5f;
        [SerializeField] float smoothTime = 0.12f;

        Vector3 velocity;

        void LateUpdate()
        {
            var miner = MinerMotor.Local;
            if (miner == null)
                return;
            Vector2 position = miner.transform.position;
            Vector2 lean = Vector2.ClampMagnitude((miner.Aim - position) * lookAhead, maxLookAhead);
            Vector3 target = new Vector3(position.x + lean.x, position.y + lean.y, transform.position.z);
            transform.position = Vector3.SmoothDamp(transform.position, target, ref velocity, smoothTime);
        }
    }
}
