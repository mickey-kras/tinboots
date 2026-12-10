using UnityEngine;

namespace Tinboots.AnimationStage
{
    /// <summary>
    /// Test driver for the layered stage: walks the character back and forth along the floor
    /// and keeps the camera on him, so the painted planes show their parallax.
    /// </summary>
    public sealed class StageWalkTest : MonoBehaviour
    {
        [SerializeField] Transform character;
        [SerializeField] Transform cameraRig;
        [SerializeField] float speed = 1.1f;
        [SerializeField] float range = 8f;
        [SerializeField] float cameraLag = 3f;

        float direction = 1f;

        void Update()
        {
            if (character == null)
                return;
            var p = character.position;
            p.x += direction * speed * Time.deltaTime;
            if (Mathf.Abs(p.x) > range)
            {
                p.x = Mathf.Sign(p.x) * range;
                direction = -direction;
            }
            character.position = p;
            character.rotation = Quaternion.Euler(0f, direction > 0f ? 90f : -90f, 0f);

            if (cameraRig != null)
            {
                var c = cameraRig.position;
                c.x = Mathf.Lerp(c.x, p.x, 1f - Mathf.Exp(-cameraLag * Time.deltaTime));
                cameraRig.position = c;
            }
        }
    }
}
