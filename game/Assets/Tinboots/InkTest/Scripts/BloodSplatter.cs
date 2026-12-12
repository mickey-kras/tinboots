using System.Collections.Generic;
using UnityEngine;

namespace Tinboots.InkTest
{
    /// <summary>Blood drops that hit a surface soak into the ink map where they land.</summary>
    [RequireComponent(typeof(ParticleSystem))]
    public sealed class BloodSplatter : MonoBehaviour
    {
        readonly List<ParticleCollisionEvent> events = new();
        ParticleSystem ps;

        void Awake() => ps = GetComponent<ParticleSystem>();

        void OnParticleCollision(GameObject other)
        {
            var canvas = InkCanvas.Instance;
            if (canvas == null) return;
            int n = ps.GetCollisionEvents(other, events);
            for (int i = 0; i < n; i++)
                canvas.Blood(events[i].intersection, events[i].normal, Random.Range(0.04f, 0.13f));
        }
    }
}
