using System.Collections.Generic;
using Tinboots.Gameplay.Terrain;
using UnityEngine;

namespace Tinboots.Gameplay.Water
{
    /// <summary>
    /// Puts the starting water in a fresh map: a lake that fills the valleys below a common
    /// level, and a few sealed caves partly full of water, waiting for someone to dig into them.
    /// </summary>
    public static class WaterGenerator
    {
        public static void Fill(WaterGrid water, TerrainGrid terrain, int seed)
        {
            var rng = new System.Random(seed ^ 0x5bd1e995);
            int lake = Mathf.RoundToInt(water.Height * 0.54f);

            for (int x = 0; x < water.Width; x++)
            {
                if (water.Blocked(terrain, x, lake))
                    continue;
                for (int y = lake; y >= 0 && !water.Blocked(terrain, x, y); y--)
                    water.Amount[water.Index(x, y)] = WaterGrid.Full;
            }

            FillSealedCaves(water, terrain, rng);
            water.ViewDirty = true;
        }

        /// <summary>Open space that never reaches the sky is a sealed cave. Some are half flooded.</summary>
        static void FillSealedCaves(WaterGrid water, TerrainGrid terrain, System.Random rng)
        {
            int width = water.Width, height = water.Height;
            var seen = new bool[width * height];
            var stack = new Stack<int>();
            var cells = new List<int>();

            for (int start = 0; start < seen.Length; start++)
            {
                if (seen[start] || water.Amount[start] != 0 || water.Blocked(terrain, start % width, start / width))
                    continue;
                bool reachesSky = false;
                cells.Clear();
                seen[start] = true;
                stack.Push(start);
                while (stack.Count > 0)
                {
                    int i = stack.Pop();
                    cells.Add(i);
                    int x = i % width, y = i / width;
                    if (y == height - 1)
                        reachesSky = true;
                    for (int d = 0; d < 4; d++)
                    {
                        int nx = x + (d == 0 ? -1 : d == 1 ? 1 : 0);
                        int ny = y + (d == 2 ? -1 : d == 3 ? 1 : 0);
                        if (!water.InBounds(nx, ny))
                            continue;
                        int n = water.Index(nx, ny);
                        if (seen[n] || water.Blocked(terrain, nx, ny))
                            continue;
                        if (water.Amount[n] != 0)
                        {
                            reachesSky = true; // Joins the lake.
                            continue;
                        }
                        seen[n] = true;
                        stack.Push(n);
                    }
                }

                if (reachesSky || cells.Count < 300 || rng.NextDouble() > 0.6)
                    continue;
                int low = int.MaxValue, high = 0;
                foreach (int i in cells)
                {
                    low = Mathf.Min(low, i / width);
                    high = Mathf.Max(high, i / width);
                }
                int level = low + Mathf.RoundToInt((high - low) * Mathf.Lerp(0.35f, 0.8f, (float)rng.NextDouble()));
                foreach (int i in cells)
                    if (i / width <= level)
                        water.Amount[i] = WaterGrid.Full;
            }
        }
    }
}
