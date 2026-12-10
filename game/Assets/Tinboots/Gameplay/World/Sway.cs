using UnityEngine;

namespace Tinboots.Gameplay.World
{
    /// <summary>Slow pendulum sway or steady spin, for hanging buckets and wheels.</summary>
    public sealed class Sway : MonoBehaviour
    {
        [SerializeField] Vector3 axis = Vector3.forward;
        [SerializeField] float degrees = 4f;     // swing amplitude; with spin, ignored
        [SerializeField] float period = 3.2f;
        [SerializeField] float spin;             // degrees per second, 0 = swing

        Quaternion rest;
        float phase;

        void Awake() { rest = transform.localRotation; phase = Random.value * 10f; }

        void Update()
        {
            float a = spin != 0f ? spin * Time.time : Mathf.Sin((Time.time + phase) * Mathf.PI * 2f / period) * degrees;
            transform.localRotation = rest * Quaternion.AngleAxis(a, axis);
        }
    }
}
