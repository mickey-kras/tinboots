using Tinboots.Gameplay.Terrain;
using Tinboots.Gameplay.Water;
using UnityEngine;

namespace Tinboots.Gameplay.Miner
{
    /// <summary>Picks where a miner appears: on open ground, as far from other miners as possible.</summary>
    public static class MinerSpawns
    {
        const int Candidates = 24;

        public static Vector2 Choose(TerrainGrid grid, MinerMotor self, float height)
        {
            var others = Object.FindObjectsByType<MinerMotor>();
            var water = WaterNetwork.Instance != null ? WaterNetwork.Instance.Grid : null;
            Vector2 best = Vector2.zero;
            float bestScore = float.NegativeInfinity;
            for (int i = 0; i < Candidates; i++)
            {
                float t = (i + Random.value) / Candidates;
                int x = Mathf.RoundToInt(Mathf.Lerp(grid.Width * 0.05f, grid.Width * 0.95f, t));
                if (!TryStandingSpot(grid, x, height, out Vector2 spot))
                    continue;

                float nearest = 1000f;
                foreach (var other in others)
                    if (other != self && other.IsSpawned)
                        nearest = Mathf.Min(nearest, Vector2.Distance(other.transform.position, spot));
                float score = nearest + Random.value * 2f;
                // Never start a miner under water if there's dry ground to pick instead.
                if (water != null && water.Submersion(spot, height) > 0f)
                    score -= 10000f;
                if (score > bestScore)
                {
                    bestScore = score;
                    best = spot;
                }
            }
            return best;
        }

        /// <summary>The highest ground in a column, with the miner's centre standing on it.</summary>
        static bool TryStandingSpot(TerrainGrid grid, int x, float height, out Vector2 spot)
        {
            for (int y = grid.Height - 1; y > 0; y--)
            {
                if (!grid.IsSolid(x, y))
                    continue;
                spot = grid.CellCenter(x, y) + Vector2.up * (TerrainGrid.CellSize * 0.5f + height * 0.5f + 0.05f);
                return true;
            }
            spot = default;
            return false;
        }
    }
}
