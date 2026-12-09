using System;
using System.Collections.Generic;
using Tinboots.Gameplay.Terrain;
using Unity.Netcode;
using UnityEngine;

namespace Tinboots.Gameplay.Structures
{
    /// <summary>
    /// Plants trees and shacks on flat, dry ground once the terrain exists. Server only; each
    /// structure is a networked object that replicates to everyone as it spawns.
    /// </summary>
    public sealed class StructureSpawner : NetworkBehaviour
    {
        [SerializeField] GameObject treePrefab;
        [SerializeField] GameObject shackPrefab;
        [SerializeField] TerrainNetwork terrain;
        [SerializeField] int trees = 14;
        [SerializeField] int shacks = 2;

        bool placed;
        readonly List<(float X, float Half)> taken = new List<(float, float)>();

        void Update()
        {
            if (!IsServer || !IsSpawned || placed || terrain == null || !terrain.Ready)
                return;
            placed = true;
            var rng = new System.Random(Environment.TickCount);
            Plant(terrain.Grid, rng, shackPrefab, shacks, 4.6f, 0.35f);
            Plant(terrain.Grid, rng, treePrefab, trees, 1.4f, 0.4f);
        }

        void Plant(TerrainGrid grid, System.Random rng, GameObject prefab, int count, float halfWidth, float tolerance)
        {
            if (prefab == null)
                return;
            float lake = grid.Origin.y + grid.Height * TerrainGrid.CellSize * 0.54f;
            int planted = 0;
            for (int attempt = 0; attempt < 600 && planted < count; attempt++)
            {
                int x = (int)Mathf.Lerp(grid.Width * 0.04f, grid.Width * 0.96f, (float)rng.NextDouble());
                float worldX = grid.CellCenter(x, 0).x;
                if (TooClose(worldX, halfWidth))
                    continue;

                float low = float.MaxValue, high = float.MinValue;
                var heights = new List<float>();
                for (int s = -3; s <= 3; s++)
                {
                    int sx = x + Mathf.RoundToInt(s / 3f * halfWidth * TerrainGrid.CellsPerUnit);
                    if (!SurfaceAt(grid, sx, out float y))
                    {
                        low = float.MinValue;
                        break;
                    }
                    heights.Add(y);
                    low = Mathf.Min(low, y);
                    high = Mathf.Max(high, y);
                }
                if (heights.Count < 7 || high - low > tolerance || low < lake + 0.4f)
                    continue;
                heights.Sort();
                var instance = Instantiate(prefab, new Vector3(worldX, heights[3] - 0.04f, 0f), Quaternion.identity);
                instance.GetComponent<NetworkObject>().Spawn(true);
                taken.Add((worldX, halfWidth));
                planted++;
            }
        }

        bool TooClose(float x, float half)
        {
            foreach (var (other, otherHalf) in taken)
                if (Mathf.Abs(other - x) < half + otherHalf + 1f)
                    return true;
            return false;
        }

        /// <summary>The top of the highest solid cell in a column, if the column is inside the map.</summary>
        static bool SurfaceAt(TerrainGrid grid, int x, out float y)
        {
            y = 0f;
            if (x < 0 || x >= grid.Width)
                return false;
            for (int cy = grid.Height - 1; cy > 0; cy--)
            {
                if (!grid.IsSolid(x, cy))
                    continue;
                y = grid.CellCenter(x, cy).y + TerrainGrid.CellSize * 0.5f;
                return true;
            }
            return false;
        }
    }
}
