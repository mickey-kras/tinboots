using System;
using Tinboots.Gameplay.Terrain;
using UnityEngine;

namespace Tinboots.Gameplay.Structures
{
    /// <summary>
    /// One part of a structure that can break away on its own: a trunk segment, a wall, a roof.
    /// While it stands it only takes hits. When it breaks, or what holds it up goes, it turns
    /// into a loose rigid body and falls. The importer fills in the numbers.
    /// </summary>
    public sealed class StructurePiece : MonoBehaviour
    {
        public string Id;

        [Tooltip("Hit points before it breaks away.")]
        public int Hp = 100;

        public float Mass = 50f;

        [Tooltip("Energy a round loses passing through.")]
        public int Resistance = 80;

        [Tooltip("Miners stand on it while it stands. Otherwise they walk through.")]
        public bool SolidToMiners;

        [Tooltip("Hits can't break it away, but losing the ground under it can.")]
        public bool Indestructible;

        [Tooltip("Breaks away when the ground under it is dug out.")]
        public bool NeedsGround;

        [Tooltip("Ids of pieces that hold this one up. It falls when any of them does.")]
        public string[] SupportedBy = Array.Empty<string>();

        [NonSerialized] public Structure Owner;
        [NonSerialized] public int Index;
        [NonSerialized] public bool Loose;
        [NonSerialized] public Rigidbody2D Body;
        [NonSerialized] public Vector2 TargetPosition;
        [NonSerialized] public float TargetRotation;

        Collider2D[] colliders;

        public Collider2D[] Colliders => colliders ??= GetComponentsInChildren<Collider2D>();

        /// <summary>Standing pieces catch rounds and, where solid, miners.</summary>
        public void Stand()
        {
            gameObject.layer = GameLayers.Prop;
            foreach (var collider in Colliders)
                collider.isTrigger = !SolidToMiners;
        }

        /// <summary>Breaks away. The server simulates the fall; clients just follow it.</summary>
        public void BreakAway(bool simulate)
        {
            Loose = true;
            gameObject.layer = GameLayers.Debris;
            foreach (var collider in Colliders)
            {
                collider.gameObject.layer = GameLayers.Debris;
                collider.isTrigger = false;
                collider.enabled = simulate;
            }
            if (!simulate)
                return;
            Body = gameObject.AddComponent<Rigidbody2D>();
            Body.mass = Mass;
            Body.angularDamping = 0.4f;
            Body.linearDamping = 0.05f;
            Body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            Body.interpolation = RigidbodyInterpolation2D.Interpolate;
            Body.sharedMaterial = new PhysicsMaterial2D("Wood") { friction = 0.7f, bounciness = 0.1f };
        }

        /// <summary>World-space box around the piece's colliders.</summary>
        public Bounds WorldBounds
        {
            get
            {
                Bounds bounds = default;
                bool first = true;
                foreach (var collider in Colliders)
                {
                    if (first)
                        bounds = collider.bounds;
                    else
                        bounds.Encapsulate(collider.bounds);
                    first = false;
                }
                return bounds;
            }
        }

        /// <summary>True while there is ground, or nothing to check, under a piece that needs it.</summary>
        public bool HasGround(TerrainGrid grid)
        {
            if (!NeedsGround || grid == null || Colliders.Length == 0)
                return true;
            Bounds b = WorldBounds;
            foreach (float t in new[] { 0.15f, 0.5f, 0.85f })
            {
                Vector2Int cell = grid.WorldToCell(new Vector2(b.min.x + b.size.x * t, b.min.y - 0.1f));
                if (grid.IsSolid(cell.x, cell.y))
                    return true;
            }
            return false;
        }
    }
}
