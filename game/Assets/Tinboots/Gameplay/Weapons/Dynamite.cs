using Tinboots.Gameplay.Miner;
using Tinboots.Gameplay.Structures;
using Tinboots.Gameplay.Terrain;
using Unity.Netcode;
using UnityEngine;

namespace Tinboots.Gameplay.Weapons
{
    /// <summary>
    /// A thrown stick of dynamite. The server simulates its flight and bounces, burns the fuse
    /// and sets off the blast: a ragged crater in the terrain, damage that falls off with
    /// distance and halves behind cover, and a shove away from the centre.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public sealed class Dynamite : NetworkBehaviour
    {
        [SerializeField] float fuseSeconds = 2.4f;

        [Tooltip("Crater radius in metres.")]
        [SerializeField] float craterRadius = 1.6f;

        [Tooltip("Miners inside this radius, in metres, are hurt and shoved.")]
        [SerializeField] float damageRadius = 3.2f;

        [SerializeField] float shove = 14f;

        static Sprite placeholder;

        ulong thrower;
        float explodeAt;
        bool exploded;

        void Awake()
        {
            // Placeholder look: a red stick with an inked edge.
            if (placeholder == null)
                placeholder = BuildSprite();
            var renderer = new GameObject("Stick").AddComponent<SpriteRenderer>();
            renderer.transform.SetParent(transform, false);
            renderer.sprite = placeholder;
            renderer.sortingOrder = 24;
        }

        static Sprite BuildSprite()
        {
            const int w = 36, h = 10;
            var texture = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = "Dynamite Placeholder" };
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    bool edge = x < 2 || x >= w - 2 || y < 2 || y >= h - 2;
                    texture.SetPixel(x, y, edge ? new Color32(50, 18, 12, 255) : new Color32(196, 48, 36, 255));
                }
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 120f);
        }

        /// <summary>Server only: sets who threw it and starts the fuse.</summary>
        public void Arm(ulong throwerId, Vector2 velocity)
        {
            thrower = throwerId;
            explodeAt = Time.time + fuseSeconds;
            var body = GetComponent<Rigidbody2D>();
            body.linearVelocity = velocity;
            body.angularVelocity = Random.Range(-720f, 720f);
        }

        void Update()
        {
            if (!IsSpawned)
                return;
            // Sparks from the fuse on every machine.
            if (TerrainHitFx.Instance != null && Random.value < 0.5f)
                TerrainHitFx.Instance.Burst(transform.position + transform.up * 0.15f, Vector2.up, new Color(1f, 0.75f, 0.3f), 1, 1.5f, 0.02f, 120f, 0.1f, 0.25f);
            if (IsServer && !exploded && Time.time >= explodeAt)
                Explode();
        }

        void Explode()
        {
            exploded = true;
            Vector2 center = transform.position;
            var terrain = FindAnyObjectByType<TerrainNetwork>();
            if (terrain != null && terrain.Grid != null)
            {
                Vector2Int cell = terrain.Grid.WorldToCell(center);
                terrain.Request(new TerrainOp
                {
                    Kind = TerrainOpKind.Blast,
                    X = cell.x,
                    Y = cell.y,
                    Radius = Mathf.RoundToInt(craterRadius * TerrainGrid.CellsPerUnit),
                    Power = 255,
                });
            }

            Structure.Blast(center, damageRadius, WeaponSpec.Dynamite.Damage * 2, thrower);

            foreach (var health in FindObjectsByType<MinerHealth>())
            {
                var collider = health.GetComponent<Collider2D>();
                Vector2 closest = collider.ClosestPoint(center);
                float distance = Vector2.Distance(center, closest);
                if (distance > damageRadius)
                    continue;
                float falloff = 1f - distance / damageRadius;
                // Solid ground between the blast and the miner soaks up half of it.
                bool covered = Physics2D.Linecast(center, collider.bounds.center, GameLayers.TerrainMask).collider != null;
                float scale = falloff * (covered ? 0.5f : 1f);
                Vector2 away = ((Vector2)collider.bounds.center - center).normalized;
                if (away == Vector2.zero)
                    away = Vector2.up;
                health.ApplyDamage(Mathf.RoundToInt(WeaponSpec.Dynamite.Damage * scale), thrower, closest, away, false, WeaponSpec.Dynamite.Id);
                health.GetComponent<MinerMotor>().Knockback((away + Vector2.up * 0.4f).normalized * (shove * scale));
            }

            ExplodedRpc(center);
            NetworkObject.Despawn();
        }

        [Rpc(SendTo.Everyone)]
        void ExplodedRpc(Vector2 center)
        {
            var fx = TerrainHitFx.Instance;
            if (fx == null)
                return;
            fx.Burst(center, Vector2.up, new Color(1f, 0.82f, 0.4f), 40, 14f, 0.06f, 360f, 0.08f, 0.25f);
            fx.Burst(center, Vector2.up, new Color(0.25f, 0.22f, 0.2f), 30, 4f, 0.25f, 360f, 0.6f, 1.4f);
        }
    }
}
