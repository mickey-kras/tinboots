using System.Collections.Generic;
using UnityEngine;

namespace Tinboots.Gameplay.Terrain
{
    /// <summary>
    /// Builds a Worms-style arena: a rolling landmass with caves and tunnels, rock veins and a
    /// floating island. The map's edges are invisible, unbreakable limits (see
    /// <see cref="TerrainGrid.Get"/>), so nothing frames the map. Runs on the server only, and
    /// clients receive the finished cells, so floating-point differences between machines
    /// don't matter here.
    /// </summary>
    public static class TerrainGenerator
    {
        /// <summary>Half the width of a flat building pad, and the slope that blends it into the land, in metres.</summary>
        const float PadHalfWidth = 5.5f;
        const float PadBlend = 3.5f;

        public static TerrainGrid Generate(int seed, int widthUnits, int heightUnits)
        {
            const int cpu = TerrainGrid.CellsPerUnit;
            int width = widthUnits * cpu;
            int height = heightUnits * cpu;
            var grid = new TerrainGrid(width, height)
            {
                Origin = new Vector2(-widthUnits * 0.5f, -heightUnits * 0.5f),
            };

            var rng = new System.Random(seed);
            float surfaceSeed = rng.Next(1, 100000);
            float caveSeed = rng.Next(1, 100000);
            float tunnelSeed = rng.Next(1, 100000);
            float rockSeed = rng.Next(1, 100000);
            float claySeed = rng.Next(1, 100000);

            float NaturalSurface(float u) => height * 0.58f + (Fbm(u * 0.035f, surfaceSeed, 4) - 0.5f) * height * 0.5f;

            // Flat pads of dry ground for buildings, spread across the map.
            var pads = new List<(float U, float Level)>();
            for (int attempt = 0; attempt < 300 && pads.Count < 3; attempt++)
            {
                float u = Mathf.Lerp(12f, widthUnits - 12f, (float)rng.NextDouble());
                float level = NaturalSurface(u);
                bool apart = true;
                foreach (var pad in pads)
                    apart &= Mathf.Abs(pad.U - u) > widthUnits * 0.2f;
                if (apart && level > height * 0.54f + 3f * cpu)
                    pads.Add((u, level));
            }

            for (int x = 0; x < width; x++)
            {
                float u = x / (float)cpu;
                float surface = NaturalSurface(u);
                foreach (var pad in pads)
                {
                    float d = Mathf.Abs(u - pad.U);
                    if (d < PadHalfWidth)
                        surface = pad.Level;
                    else if (d < PadHalfWidth + PadBlend)
                        surface = Mathf.Lerp(pad.Level, surface, Mathf.SmoothStep(0f, 1f, (d - PadHalfWidth) / PadBlend));
                }

                for (int y = 0; y < height; y++)
                {
                    var material = TerrainMaterial.Air;
                    if (y < surface)
                    {
                        float v = y / (float)cpu;
                        float depth = (surface - y) / cpu;
                        bool cave = depth > 2f && Fbm(u * 0.07f + caveSeed, v * 0.11f, 3) > 0.63f;
                        bool tunnel = depth > 1.5f && Mathf.Abs(Fbm(u * 0.045f + tunnelSeed, v * 0.06f, 3) - 0.5f) < 0.022f;
                        if (!cave && !tunnel)
                        {
                            material = TerrainMaterial.Dirt;
                            if (Fbm(u * 0.11f + rockSeed, v * 0.11f, 3) > 0.66f)
                                material = TerrainMaterial.Rock;
                            else if (depth > 5f && Fbm(u * 0.08f + claySeed, v * 0.08f, 2) > 0.6f)
                                material = TerrainMaterial.Clay;
                        }
                    }

                    int i = grid.Index(x, y);
                    grid.Material[i] = (byte)material;
                    grid.Hp[i] = TerrainMaterials.CellHp[(int)material];
                    grid.Back[i] = y < surface ? (byte)1 : (byte)0;
                }
            }

            BuildIsland(grid, width * 70 / 100);
            grid.MarkAllDirty();
            return grid;
        }

        /// <summary>A floating lump of dirt with a rock core, high above the ground.</summary>
        static void BuildIsland(TerrainGrid grid, int centerX)
        {
            const int cpu = TerrainGrid.CellsPerUnit;
            int centerY = SurfaceAt(grid, centerX) + 9 * cpu;
            int rx = 7 * cpu;
            int ry = 2 * cpu;
            if (centerY + ry >= grid.Height - cpu)
                return;

            for (int y = centerY - ry * 2; y <= centerY + ry; y++)
            {
                for (int x = centerX - rx; x <= centerX + rx; x++)
                {
                    float nx = (x - centerX) / (float)rx;
                    float ny = (y - centerY) / (float)(y < centerY ? ry * 2 : ry);
                    float d = nx * nx + ny * ny;
                    if (d > 1f)
                        continue;
                    SetRaw(grid, x, y, d < 0.25f ? TerrainMaterial.Rock : TerrainMaterial.Dirt);
                    grid.Back[grid.Index(x, y)] = 1;
                }
            }
        }

        static int SurfaceAt(TerrainGrid grid, int x)
        {
            for (int y = grid.Height - 1; y > 0; y--)
                if (grid.Get(x, y) != TerrainMaterial.Air)
                    return y + 1;
            return 0;
        }

        static void SetRaw(TerrainGrid grid, int x, int y, TerrainMaterial material)
        {
            if (!grid.InBounds(x, y))
                return;
            int i = grid.Index(x, y);
            grid.Material[i] = (byte)material;
            grid.Hp[i] = TerrainMaterials.CellHp[(int)material];
            grid.Mark[i] = 0;
        }

        static float Fbm(float x, float y, int octaves)
        {
            float sum = 0f;
            float amplitude = 0.5f;
            float total = 0f;
            for (int o = 0; o < octaves; o++)
            {
                sum += ValueNoise(x, y) * amplitude;
                total += amplitude;
                x *= 2.03f;
                y *= 2.03f;
                amplitude *= 0.5f;
            }
            return sum / total;
        }

        static float ValueNoise(float x, float y)
        {
            int ix = Mathf.FloorToInt(x);
            int iy = Mathf.FloorToInt(y);
            float fx = x - ix;
            float fy = y - iy;
            float ux = fx * fx * (3f - 2f * fx);
            float uy = fy * fy * (3f - 2f * fy);
            float a = Hash(ix, iy);
            float b = Hash(ix + 1, iy);
            float c = Hash(ix, iy + 1);
            float d = Hash(ix + 1, iy + 1);
            return Mathf.Lerp(Mathf.Lerp(a, b, ux), Mathf.Lerp(c, d, ux), uy);
        }

        static float Hash(int x, int y)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / 16777215f;
            }
        }
    }
}
