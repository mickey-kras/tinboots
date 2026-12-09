using System.Collections.Generic;
using UnityEngine;

namespace Tinboots.Gameplay.Terrain
{
    /// <summary>
    /// Cosmetic feedback for terrain changes: bullet tracers and debris that bounces off the
    /// ground. Runs on every machine from the same ops, but nothing here affects play, so the
    /// random spread can differ between players.
    /// </summary>
    [RequireComponent(typeof(TerrainNetwork))]
    public sealed class TerrainHitFx : MonoBehaviour
    {
        [SerializeField] Material fxMaterial;
        [SerializeField] float tracerLife = 0.05f;
        [SerializeField] Color tracerColor = new Color(1f, 0.86f, 0.45f, 0.9f);

        TerrainNetwork terrain;
        ParticleSystem debris;
        readonly List<LineRenderer> tracers = new List<LineRenderer>();
        readonly List<float> tracerExpiry = new List<float>();

        void Awake()
        {
            terrain = GetComponent<TerrainNetwork>();
            debris = BuildDebris();
        }

        void OnEnable() => terrain.OpApplied += OnOpApplied;

        void OnDisable() => terrain.OpApplied -= OnOpApplied;

        void Update()
        {
            for (int i = 0; i < tracers.Count; i++)
                if (tracers[i].enabled && Time.time >= tracerExpiry[i])
                    tracers[i].enabled = false;
        }

        void OnOpApplied(TerrainOp op, List<TerrainImpact> impacts)
        {
            TerrainGrid grid = terrain.Grid;
            switch (op.Kind)
            {
                case TerrainOpKind.Bullet:
                {
                    Vector2 from = grid.CellCenter(op.X, op.Y);
                    Vector2 dir = new Vector2(op.DirX, op.DirY).normalized;
                    Vector2 to = impacts.Count > 0 ? grid.CellCenter(impacts[0].X, impacts[0].Y) : from + dir * 200f;
                    ShowTracer(from, to);
                    foreach (var impact in impacts)
                    {
                        if (impact.Kind == TerrainImpactKind.Exit)
                            continue;
                        Vector2 at = grid.CellCenter(impact.X, impact.Y);
                        bool hard = impact.Material >= TerrainMaterial.Rock;
                        Burst(at, -dir, impact.Material, hard ? 5 : 9, hard ? 6f : 3.5f, hard ? 0.035f : 0.05f);
                    }
                    break;
                }
                case TerrainOpKind.Dig:
                    Burst(grid.CellCenter(op.X, op.Y), Vector2.up, TerrainMaterial.Dirt, 14, 3f, 0.06f);
                    break;
                case TerrainOpKind.Blast:
                    Burst(grid.CellCenter(op.X, op.Y), Vector2.up, TerrainMaterial.Dirt, 70, 9f, 0.08f, spread: 360f);
                    break;
            }
        }

        void Burst(Vector2 at, Vector2 dir, TerrainMaterial material, int count, float speed, float size, float spread = 70f)
        {
            Color32 colour = TerrainMaterials.DebrisColor[(int)material];
            if (colour.a == 0)
                colour = TerrainMaterials.DebrisColor[(int)TerrainMaterial.Dirt];
            var emit = new ParticleSystem.EmitParams();
            for (int i = 0; i < count; i++)
            {
                float angle = Random.Range(-spread * 0.5f, spread * 0.5f);
                Vector2 v = (Vector2)(Quaternion.Euler(0, 0, angle) * dir) * speed * Random.Range(0.4f, 1.2f);
                emit.position = at;
                emit.velocity = v;
                emit.startSize = size * Random.Range(0.6f, 1.3f);
                emit.startLifetime = Random.Range(0.5f, 1.1f);
                emit.startColor = Color.Lerp(colour, Color.black, Random.Range(0f, 0.3f));
                debris.Emit(emit, 1);
            }
        }

        void ShowTracer(Vector2 from, Vector2 to)
        {
            int index = tracers.FindIndex(t => !t.enabled);
            if (index < 0)
            {
                var go = new GameObject("Tracer");
                go.transform.SetParent(transform, false);
                var line = go.AddComponent<LineRenderer>();
                line.sharedMaterial = fxMaterial;
                line.positionCount = 2;
                line.widthMultiplier = 0.03f;
                line.numCapVertices = 2;
                line.sortingOrder = 10;
                tracers.Add(line);
                tracerExpiry.Add(0f);
                index = tracers.Count - 1;
            }
            var tracer = tracers[index];
            tracer.startColor = tracerColor;
            tracer.endColor = new Color(tracerColor.r, tracerColor.g, tracerColor.b, 0.2f);
            tracer.SetPosition(0, to);
            tracer.SetPosition(1, from);
            tracer.enabled = true;
            tracerExpiry[index] = Time.time + tracerLife;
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
