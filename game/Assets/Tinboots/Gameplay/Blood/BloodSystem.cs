using System.Collections.Generic;
using Tinboots.Gameplay.Terrain;
using Tinboots.Gameplay.Water;
using UnityEngine;

namespace Tinboots.Gameplay.Blood
{
    /// <summary>
    /// Cartoon blood that behaves like a liquid. Drops fly with gravity and stretch along their
    /// path. Where one meets terrain it leaves a stain on the cells it hit. When those cells are
    /// later destroyed, the stain drips off as new drops, so blood never hangs in the air. In
    /// the soot style, drops are dark soot with a few sparks. Each machine simulates its own
    /// drops; it's decoration and never affects play.
    /// </summary>
    public sealed class BloodSystem : MonoBehaviour
    {
        const int MaxDrops = 2500;

        [SerializeField] Material dropMaterial;
        [SerializeField] TerrainNetwork terrain;

        struct Drop
        {
            public Vector2 Position;
            public Vector2 Velocity;
            public float Size;
            public float Age;
        }

        readonly List<Drop> drops = new List<Drop>(MaxDrops);
        ParticleSystem.Particle[] particles = new ParticleSystem.Particle[MaxDrops];
        ParticleSystem system;
        TerrainGrid subscribed;

        public static BloodSystem Instance { get; private set; }

        void Awake()
        {
            Instance = this;
            BloodSettings.Apply();
            system = BuildRenderer();
        }

        void OnDestroy()
        {
            if (subscribed != null)
                subscribed.StainedCellDestroyed -= OnStainedCellDestroyed;
            if (Instance == this)
                Instance = null;
        }

        /// <summary>A spray of drops from a wound, roughly along a direction.</summary>
        public void Spray(Vector2 at, Vector2 direction, int count, float speed, float spread = 50f)
        {
            if (BloodSettings.IsSoot && Spark(at, direction, count))
                return;
            for (int i = 0; i < count && drops.Count < MaxDrops; i++)
            {
                float angle = Random.Range(-spread * 0.5f, spread * 0.5f);
                Vector2 v = (Vector2)(Quaternion.Euler(0f, 0f, angle) * direction.normalized) * speed * Random.Range(0.35f, 1.15f);
                drops.Add(new Drop { Position = at + Random.insideUnitCircle * 0.04f, Velocity = v, Size = Random.Range(0.025f, 0.065f) });
            }
        }

        /// <summary>Soot style adds a few sparks; the soot drops still fly and stain.</summary>
        bool Spark(Vector2 at, Vector2 direction, int count)
        {
            if (TerrainHitFx.Instance != null)
                TerrainHitFx.Instance.Sparks(at, direction, Mathf.Max(2, count / 4));
            return false;
        }

        void OnStainedCellDestroyed(int x, int y, byte stain)
        {
            if (subscribed == null)
                return;
            Vector2 at = subscribed.CellCenter(x, y);
            int count = 1 + stain / 90;
            for (int i = 0; i < count && drops.Count < MaxDrops; i++)
                drops.Add(new Drop
                {
                    Position = at + Random.insideUnitCircle * 0.03f,
                    Velocity = new Vector2(Random.Range(-0.4f, 0.4f), Random.Range(-0.5f, 0.3f)),
                    Size = Random.Range(0.025f, 0.05f),
                });
        }

        void Update()
        {
            var grid = terrain != null ? terrain.Grid : null;
            if (grid != subscribed)
            {
                if (subscribed != null)
                    subscribed.StainedCellDestroyed -= OnStainedCellDestroyed;
                subscribed = grid;
                if (subscribed != null)
                    subscribed.StainedCellDestroyed += OnStainedCellDestroyed;
            }

            float dt = Time.deltaTime;
            Vector2 gravity = Physics2D.gravity;
            var water = WaterNetwork.Instance != null ? WaterNetwork.Instance.Grid : null;
            for (int i = drops.Count - 1; i >= 0; i--)
            {
                var d = drops[i];
                d.Age += dt;
                Vector2 next = d.Position + d.Velocity * dt;
                d.Velocity += gravity * dt;
                if (grid != null && Hit(grid, d.Position, next, out Vector2Int cell))
                {
                    Stain(grid, cell, d.Size);
                    drops.RemoveAt(i);
                    continue;
                }
                if (water != null && water.IsWater(next))
                {
                    // Blood that reaches water tints the water it touches.
                    water.AddTint(next, Mathf.RoundToInt(d.Size * 4200f));
                    drops.RemoveAt(i);
                    continue;
                }
                d.Position = next;
                if (d.Age > 8f || grid == null || d.Position.y < grid.Origin.y - 5f)
                {
                    drops.RemoveAt(i);
                    continue;
                }
                drops[i] = d;
            }
            Draw();
        }

        /// <summary>Steps along the drop's path a cell at a time, so fast drops can't tunnel.</summary>
        static bool Hit(TerrainGrid grid, Vector2 from, Vector2 to, out Vector2Int cell)
        {
            float distance = Vector2.Distance(from, to);
            int steps = Mathf.Max(1, Mathf.CeilToInt(distance / TerrainGrid.CellSize));
            for (int s = 1; s <= steps; s++)
            {
                cell = grid.WorldToCell(Vector2.Lerp(from, to, s / (float)steps));
                if (grid.InBounds(cell.x, cell.y) && grid.IsSolid(cell.x, cell.y))
                    return true;
            }
            cell = default;
            return false;
        }

        /// <summary>Paints a small splat: the cell hit, plus neighbours for bigger drops.</summary>
        static void Stain(TerrainGrid grid, Vector2Int cell, float size)
        {
            int amount = Mathf.RoundToInt(size * 2600f);
            grid.AddStain(cell.x, cell.y, amount);
            int radius = size > 0.045f ? 2 : 1;
            for (int dy = -radius; dy <= radius; dy++)
                for (int dx = -radius; dx <= radius; dx++)
                    if ((dx != 0 || dy != 0) && Random.value < 0.55f)
                        grid.AddStain(cell.x + dx, cell.y + dy, amount / 2);
        }

        void Draw()
        {
            Color colour = BloodSettings.Colour;
            for (int i = 0; i < drops.Count; i++)
            {
                var d = drops[i];
                particles[i] = new ParticleSystem.Particle
                {
                    position = d.Position,
                    velocity = d.Velocity,
                    startSize = d.Size,
                    startColor = colour,
                    remainingLifetime = 1f,
                    startLifetime = 1f,
                };
            }
            system.SetParticles(particles, drops.Count);
        }

        ParticleSystem BuildRenderer()
        {
            var go = new GameObject("Blood Drops");
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = MaxDrops;
            main.simulationSpeed = 0f; // We move the drops ourselves.
            var emission = ps.emission;
            emission.enabled = false;
            var shape = ps.shape;
            shape.enabled = false;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = dropMaterial;
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = 0.012f;
            renderer.lengthScale = 1.2f;
            renderer.sortingOrder = 26;
            ps.Play();
            return ps;
        }
    }
}
