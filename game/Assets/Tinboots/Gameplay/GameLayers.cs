using UnityEngine;

namespace Tinboots.Gameplay
{
    /// <summary>Physics layers shared by gameplay features. The scene builder creates them.</summary>
    public static class GameLayers
    {
        public const string TerrainName = "Terrain";
        public const string MinerName = "Miner";

        public static int Terrain => LayerMask.NameToLayer(TerrainName);
        public static int Miner => LayerMask.NameToLayer(MinerName);
        public static int TerrainMask => LayerMask.GetMask(TerrainName);
        public static int SolidMask => LayerMask.GetMask(TerrainName, MinerName);
    }
}
