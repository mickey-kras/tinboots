using System.Collections.Generic;
using UnityEngine;

namespace Tinboots.Gameplay.Terrain
{
    /// <summary>
    /// Cosmetic particles: debris from terrain changes, plus bursts other features ask for,
    /// such as sparks and hits on miners. Runs on every machine from the same ops, but nothing
    /// here affects play, so the random spread can differ between players.
    /// </summary>
    [RequireComponent(typeof(TerrainNetwork))]
    public sealed class TerrainHitFx : MonoBehaviour
    {
        [SerializeField] Material fxMaterial;

        TerrainNetwork terrain;
        ParticleSystem debris;

        public static TerrainHitFx Instance { get; private set; }

        void Awake()
        {
            Instance = this;
            terrain = GetComponent<TerrainNetwork>();
            debris = BuildDebris();
        }

        void OnEnable() => terrain.OpApplied += OnOpApplied;

        void OnDisable() => terrain.OpApplied -= OnOpApplied;

        void OnOpApplied(TerrainOp op, List<TerrainImpact> impacts)
        {
            TerrainGrid grid = terrain.Grid;
            switch (op.Kind)
            {
                case TerrainOpKind.Bullet:
                {
                    Vector2 dir = new Vector2(op.DirX, op.DirY).normalized;
                    foreach (var impact in impacts)
                    {
                        Vector2 at = grid.CellCenter(impact.X, impact.Y);
                        if (impact.Kind == TerrainImpactKind.Exit)
                        {
                            Burst(at, dir, TerrainMaterial.Dirt, 6, 4f, 0.04f);
                            continue;
                        }
                        bool hard = impact.Material >= TerrainMaterial.Rock;
                        Burst(at, -dir, impact.Material, hard ? 5 : 9, hard ? 6f : 3.5f, hard ? 0.035f : 0.05f);
                        if (hard)
                            Sparks(at, -dir, 6);
                    }
                    break;
                }
                case TerrainOpKind.Scrape:
                    Sparks(grid.CellCenter(op.X, op.Y), new Vector2(op.DirX, op.DirY).normalized, 10);
                    break;
                case TerrainOpKind.Dig:
                    Burst(grid.CellCenter(op.X, op.Y), Vector2.up, TerrainMaterial.Dirt, 14, 3f, 0.06f);
                    break;
                case TerrainOpKind.Blast:
                    Burst(grid.CellCenter(op.X, op.Y), Vector2.up, TerrainMaterial.Dirt, 70, 9f, 0.08f, spread: 360f);
                    Tinboots.Gameplay.Miner.Corpse.Blast(grid.CellCenter(op.X, op.Y), Mathf.Max(3f, op.Radius * TerrainGrid.CellSize * 1.6f));
                    break;
            }
        }

        void Burst(Vector2 at, Vector2 dir, TerrainMaterial material, int count, float speed, float size, float spread = 70f)
        {
            Color32 colour = TerrainMaterials.DebrisColor[(int)material];
            if (colour.a == 0)
                colour = TerrainMaterials.DebrisColor[(int)TerrainMaterial.Dirt];
            Burst(at, dir, colour, count, speed, size, spread);
        }

        /// <summary>Bright, short-lived sparks, for ricochets and rounds striking hard material.</summary>
        public void Sparks(Vector2 at, Vector2 dir, int count) =>
            Burst(at, dir, new Color(1f, 0.85f, 0.45f), count, 9f, 0.025f, 80f, 0.12f, 0.3f);

        /// <summary>Emits particles that fly, fall and bounce off terrain.</summary>
        public void Burst(Vector2 at, Vector2 dir, Color colour, int count, float speed, float size,
            float spread = 70f, float minLife = 0.5f, float maxLife = 1.1f)
        {
            var emit = new ParticleSystem.EmitParams();
            for (int i = 0; i < count; i++)
            {
                float angle = Random.Range(-spread * 0.5f, spread * 0.5f);
                Vector2 v = (Vector2)(Quaternion.Euler(0, 0, angle) * dir) * speed * Random.Range(0.4f, 1.2f);
                emit.position = at;
                emit.velocity = v;
                emit.startSize = size * Random.Range(0.6f, 1.3f);
                emit.startLifetime = Random.Range(minLife, maxLife);
                emit.startColor = Color.Lerp(colour, Color.black, Random.Range(0f, 0.3f));
                debris.Emit(emit, 1);
            }
        }

        ParticleSystem BuildDebris()
        {
            var go = new GameObject("Debris");
            go.transform.SetParent(transform, false);
            var system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = system.main;
            main.loop = false;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 1f;
            main.maxParticles = 5000;

            var emission = system.emission;
            emission.enabled = false;
            var shape = system.shape;
            shape.enabled = false;

            var collision = system.collision;
            collision.enabled = true;
            collision.type = ParticleSystemCollisionType.World;
            collision.mode = ParticleSystemCollisionMode.Collision2D;
            collision.bounce = 0.25f;
            collision.dampen = 0.5f;
            collision.lifetimeLoss = 0.2f;
            collision.radiusScale = 0.5f;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = fxMaterial;
            renderer.sortingOrder = 5;

            system.Play();
            return system;
        }
    }
}
