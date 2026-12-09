using Tinboots.Gameplay.Miner;
using Tinboots.Gameplay.Structures;
using Tinboots.Gameplay.Terrain;
using UnityEngine;

namespace Tinboots.Gameplay.Weapons
{
    /// <summary>
    /// Server-side pickaxe hit. The head sweeps along the aim and acts on the first thing it
    /// reaches. A miner takes melee damage and a shove. Terrain loses a ragged bite where the
    /// head lands, and a level swing while standing also clears the lower body, so a few strikes
    /// open a passage you can walk through. Nothing in reach means a swing at the air.
    /// </summary>
    public static class PickaxeStrike
    {
        const float HeadRadius = 0.18f;
        const int BiteRadiusCells = 7;
        const int BitePower = 70;
        const float Shove = 6f;

        static readonly RaycastHit2D[] Hits = new RaycastHit2D[8];

        public static void Resolve(MinerWeapons attacker, Vector2 shoulder, Vector2 direction, WeaponSpec spec)
        {
            var self = attacker.GetComponent<Collider2D>();
            int count = Physics2D.CircleCastNonAlloc(shoulder, HeadRadius, direction, Hits, spec.Reach, GameLayers.SolidMask);
            RaycastHit2D best = default;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                if (Hits[i].collider == null || Hits[i].collider == self || Hits[i].distance >= bestDistance)
                    continue;
                best = Hits[i];
                bestDistance = Hits[i].distance;
            }
            if (best.collider == null)
                return;

            if (best.collider.gameObject.layer == GameLayers.Miner)
            {
                var health = best.collider.GetComponent<MinerHealth>();
                if (health == null)
                    return;
                HitRegion region = health.RegionAt(best.point, best.collider);
                health.ApplyHit(spec, 1f, region, attacker.OwnerClientId, best.point, direction);
                best.collider.GetComponent<MinerMotor>().Knockback((direction + Vector2.up * 0.35f).normalized * Shove);
                return;
            }

            var piece = best.collider.GetComponentInParent<StructurePiece>();
            if (piece != null)
            {
                piece.Owner.Hit(piece, best.point, direction, spec.Damage, attacker.OwnerClientId);
                return;
            }

            var terrain = Object.FindAnyObjectByType<TerrainNetwork>();
            if (terrain == null || terrain.Grid == null)
                return;
            // Bite a little past the surface so each strike takes a solid chunk.
            Vector2 bite = best.point + direction * (BiteRadiusCells * TerrainGrid.CellSize * 0.5f);
            Dig(terrain, bite);
            var motor = attacker.GetComponent<MinerMotor>();
            if (Mathf.Abs(direction.y) < 0.45f && !motor.Crouched)
                Dig(terrain, bite + Vector2.down * 0.75f);
        }

        static void Dig(TerrainNetwork terrain, Vector2 at)
        {
            Vector2Int cell = terrain.Grid.WorldToCell(at);
            terrain.Request(new TerrainOp { Kind = TerrainOpKind.Dig, X = cell.x, Y = cell.y, Radius = BiteRadiusCells, Power = BitePower });
        }
    }
}
