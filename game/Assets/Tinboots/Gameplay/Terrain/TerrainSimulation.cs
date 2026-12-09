using System.Collections.Generic;
using Unity.Netcode;

namespace Tinboots.Gameplay.Terrain
{
    public enum TerrainOpKind : byte
    {
        /// <summary>
        /// A projectile entering terrain: carves a thin tunnel until it runs out of energy or
        /// comes out the other side. Flight through open air is simulated elsewhere.
        /// </summary>
        Bullet = 1,

        /// <summary>A pickaxe strike: damages a disc of cells, strongest at the centre.</summary>
        Dig = 2,

        /// <summary>An explosion: a crater with a scorched rim.</summary>
        Blast = 3,

        /// <summary>Fills empty cells in a square with poured concrete.</summary>
        PlaceBlock = 4,

        /// <summary>A ricochet: a short scrape mark and a chip along the surface.</summary>
        Scrape = 5,
    }

    /// <summary>
    /// One change to the terrain. Every field is an integer, so applying the same ops in the same
    /// order produces identical terrain on every machine. The server assigns <see cref="Seq"/>.
    /// </summary>
    public struct TerrainOp : INetworkSerializeByMemcpy
    {
        public uint Seq;
        public TerrainOpKind Kind;

        /// <summary>Origin cell (bullets) or centre cell (everything else).</summary>
        public int X;
        public int Y;

        /// <summary>Bullet direction, a unit vector scaled by <see cref="TerrainSimulation.FixedOne"/>.</summary>
        public int DirX;
        public int DirY;

        /// <summary>Bullet energy, or damage at the centre of a dig or blast.</summary>
        public int Power;

        /// <summary>Radius or half-size in cells.</summary>
        public int Radius;
    }

    public enum TerrainImpactKind : byte
    {
        Entry,
        Exit,
        Stop,
    }

    /// <summary>Where a bullet entered, left or stopped in solid terrain.</summary>
    public struct TerrainImpact
    {
        public TerrainImpactKind Kind;
        public int X;
        public int Y;
        public TerrainMaterial Material;

        /// <summary>Energy the bullet still had at this point.</summary>
        public int Energy;
    }

    /// <summary>Deterministic terrain rules. Integer math only.</summary>
    public static class TerrainSimulation
    {
        public const int FixedShift = 12;
        public const int FixedOne = 1 << FixedShift;

        /// <summary>Damage a bullet deals to each cell on its path.</summary>
        public const int BulletCellDamage = 40;

        public static void Apply(TerrainGrid grid, in TerrainOp op, List<TerrainImpact> impacts)
        {
            switch (op.Kind)
            {
                case TerrainOpKind.Bullet:
                    Bullet(grid, op, impacts);
                    break;
                case TerrainOpKind.Dig:
                    Disc(grid, op.X, op.Y, op.Radius, op.Power, falloffToZero: false);
                    MarkRing(grid, op.X, op.Y, op.Radius + 2, 24);
                    break;
                case TerrainOpKind.Blast:
                    Disc(grid, op.X, op.Y, op.Radius, op.Power, falloffToZero: true);
                    MarkRing(grid, op.X, op.Y, op.Radius + op.Radius / 3 + 3, 150);
                    break;
                case TerrainOpKind.PlaceBlock:
                    PlaceBlock(grid, op.X, op.Y, op.Radius);
                    break;
                case TerrainOpKind.Scrape:
                    Scrape(grid, op);
                    break;
            }
        }

        static void Bullet(TerrainGrid grid, in TerrainOp op, List<TerrainImpact> impacts)
        {
            long stepX = op.DirX / 2;
            long stepY = op.DirY / 2;
            if (stepX == 0 && stepY == 0)
                return;

            long px = ((long)op.X << FixedShift) + FixedOne / 2;
            long py = ((long)op.Y << FixedShift) + FixedOne / 2;
            int energy = op.Power;
            bool inside = false;
            int lastX = int.MinValue;
            int lastY = int.MinValue;
            int maxSteps = (grid.Width + grid.Height) * 4;

            for (int s = 0; s < maxSteps; s++)
            {
                px += stepX;
                py += stepY;
                int cx = (int)(px >> FixedShift);
                int cy = (int)(py >> FixedShift);
                if (cx == lastX && cy == lastY)
                    continue;
                lastX = cx;
                lastY = cy;

                if (cy >= grid.Height)
                    return; // Left through the open sky.

                TerrainMaterial material = grid.Get(cx, cy);
                if (material == TerrainMaterial.Air)
                {
                    if (inside)
                    {
                        // Out the far side: the caller flies the bullet on through the air.
                        impacts.Add(new TerrainImpact { Kind = TerrainImpactKind.Exit, X = cx, Y = cy, Material = material, Energy = energy });
                        return;
                    }
                    if (s > 8)
                        return; // Never reached terrain near where the caller said it would.
                    continue;
                }

                if (!inside)
                {
                    inside = true;
                    impacts.Add(new TerrainImpact { Kind = TerrainImpactKind.Entry, X = cx, Y = cy, Material = material, Energy = energy });
                    MarkRing(grid, cx, cy, 2, 70);
                }

                Damage(grid, cx, cy, BulletCellDamage);
                if (op.Radius > 0)
                {
                    int side = BulletCellDamage / 2;
                    Damage(grid, cx + 1, cy, side);
                    Damage(grid, cx - 1, cy, side);
                    Damage(grid, cx, cy + 1, side);
                    Damage(grid, cx, cy - 1, side);
                }

                energy -= TerrainMaterials.Resistance[(int)material];
                if (energy <= 0)
                {
                    impacts.Add(new TerrainImpact { Kind = TerrainImpactKind.Stop, X = cx, Y = cy, Material = material, Energy = 0 });
                    return;
                }
            }
        }

        /// <summary>Marks and lightly chips the cells along a ricochet's path over the surface.</summary>
        static void Scrape(TerrainGrid grid, in TerrainOp op)
        {
            long px = ((long)op.X << FixedShift) + FixedOne / 2;
            long py = ((long)op.Y << FixedShift) + FixedOne / 2;
            for (int s = 0; s < op.Radius; s++)
            {
                int cx = (int)(px >> FixedShift);
                int cy = (int)(py >> FixedShift);
                MarkRing(grid, cx, cy, 1, 90);
                Damage(grid, cx, cy, op.Power);
                px += op.DirX;
                py += op.DirY;
            }
        }

        static void Disc(TerrainGrid grid, int cx, int cy, int radius, int power, bool falloffToZero)
        {
            int r2 = radius * radius;
            if (r2 <= 0)
                return;
            for (int dy = -radius; dy <= radius; dy++)
            {
                for (int dx = -radius; dx <= radius; dx++)
                {
                    int d2 = dx * dx + dy * dy;
                    if (d2 > r2)
                        continue;
                    int damage = falloffToZero
                        ? power * (r2 - d2) / r2
                        : power - power * d2 / (2 * r2);
                    Damage(grid, cx + dx, cy + dy, damage);
                }
            }
        }

        static void PlaceBlock(TerrainGrid grid, int cx, int cy, int half)
        {
            for (int y = cy - half; y < cy + half; y++)
                for (int x = cx - half; x < cx + half; x++)
                    if (grid.InBounds(x, y) && grid.Get(x, y) == TerrainMaterial.Air)
                        grid.Set(x, y, TerrainMaterial.Concrete);
        }

        /// <summary>Applies damage to one cell. Broken cells turn to air; survivors show wear.</summary>
        public static void Damage(TerrainGrid grid, int x, int y, int damage)
        {
            if (damage <= 0 || !grid.InBounds(x, y))
                return;
            int i = grid.Index(x, y);
            var material = (TerrainMaterial)grid.Material[i];
            if (material == TerrainMaterial.Air)
                return;

            if (TerrainMaterials.IsIndestructible(material))
            {
                grid.Mark[i] = AddSaturated(grid.Mark[i], damage / 4);
                grid.Touch(x, y);
                return;
            }

            int hp = grid.Hp[i] - damage;
            if (hp <= 0)
            {
                grid.Material[i] = (byte)TerrainMaterial.Air;
                grid.Hp[i] = 0;
                grid.Mark[i] = 0;
            }
            else
            {
                grid.Hp[i] = (byte)hp;
                grid.Mark[i] = AddSaturated(grid.Mark[i], damage);
            }
            grid.Touch(x, y);
        }

        /// <summary>Adds wear to the solid cells around a point, fading with distance.</summary>
        static void MarkRing(TerrainGrid grid, int cx, int cy, int radius, int amount)
        {
            int r2 = radius * radius;
            for (int dy = -radius; dy <= radius; dy++)
            {
                for (int dx = -radius; dx <= radius; dx++)
                {
                    int d2 = dx * dx + dy * dy;
                    int x = cx + dx;
                    int y = cy + dy;
                    if (d2 > r2 || !grid.InBounds(x, y))
                        continue;
                    int i = grid.Index(x, y);
                    if (grid.Material[i] == (byte)TerrainMaterial.Air)
                        continue;
                    grid.Mark[i] = AddSaturated(grid.Mark[i], amount * (r2 - d2 + 1) / (r2 + 1));
                    grid.Touch(x, y);
                }
            }
        }

        static byte AddSaturated(byte value, int add)
        {
            int v = value + add;
            return (byte)(v > 255 ? 255 : v);
        }
    }
}
