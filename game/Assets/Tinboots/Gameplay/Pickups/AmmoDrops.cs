using Tinboots.Gameplay.Terrain;
using Unity.Netcode;
using UnityEngine;

namespace Tinboots.Gameplay.Pickups
{
    /// <summary>
    /// Every so often a plane crosses the top of the map and drops a supply crate. The server
    /// times the drop; everyone sees the same plane fly over, and the crate leaves it as it
    /// passes the drop point.
    /// </summary>
    public sealed class AmmoDrops : NetworkBehaviour
    {
        [SerializeField] GameObject cratePrefab;
        [SerializeField] TerrainNetwork terrain;
        [SerializeField] float firstDropSeconds = 20f;
        [SerializeField] Vector2 gapSeconds = new Vector2(40f, 70f);

        const float FlightSeconds = 9f;

        float nextPlaneAt;
        float dropAt = -1f;
        Vector2 dropPoint;

        void Update()
        {
            if (!IsServer || !IsSpawned || terrain == null || !terrain.Ready)
                return;
            if (nextPlaneAt == 0f)
                nextPlaneAt = Time.time + firstDropSeconds;

            if (dropAt < 0f && Time.time >= nextPlaneAt)
                SendPlane(terrain.Grid);
            if (dropAt >= 0f && Time.time >= dropAt)
            {
                dropAt = -1f;
                nextPlaneAt = Time.time + Random.Range(gapSeconds.x, gapSeconds.y);
                var crate = Instantiate(cratePrefab, dropPoint, Quaternion.identity);
                crate.GetComponent<NetworkObject>().Spawn(true);
            }
        }

        void SendPlane(TerrainGrid grid)
        {
            float left = grid.Origin.x, right = grid.Origin.x + grid.WorldSize.x;
            float top = grid.Origin.y + grid.WorldSize.y;
            bool toRight = Random.value < 0.5f;
            float dropX = Random.Range(left + 8f, right - 8f);
            float from = (toRight ? left : right) + (toRight ? -14f : 14f);
            float to = (toRight ? right : left) + (toRight ? 14f : -14f);
            float fraction = Mathf.InverseLerp(from, to, dropX);
            dropPoint = new Vector2(dropX, top - 2f);
            dropAt = Time.time + FlightSeconds * fraction;
            PlaneRpc(from, to, top - 1f, FlightSeconds);
        }

        [Rpc(SendTo.Everyone)]
        void PlaneRpc(float fromX, float toX, float y, float seconds)
        {
            var plane = new GameObject("Supply Plane");
            var renderer = plane.AddComponent<SpriteRenderer>();
            renderer.sprite = ProceduralSprites.Plane;
            renderer.sortingOrder = 12;
            plane.transform.localScale = new Vector3(toX > fromX ? 1f : -1f, 1f, 1f);
            plane.AddComponent<Flyover>().Begin(fromX, toX, y, seconds);
        }

        /// <summary>Moves the plane across the map and removes it at the far side.</summary>
        sealed class Flyover : MonoBehaviour
        {
            float fromX, toX, y, seconds, started;

            public void Begin(float from, float to, float height, float duration)
            {
                fromX = from;
                toX = to;
                y = height;
                seconds = duration;
                started = Time.time;
                Update();
            }

            void Update()
            {
                float t = (Time.time - started) / seconds;
                transform.position = new Vector3(Mathf.Lerp(fromX, toX, t), y + Mathf.Sin(t * 9f) * 0.25f, 0f);
                if (t >= 1f)
                    Destroy(gameObject);
            }
        }
    }
}
