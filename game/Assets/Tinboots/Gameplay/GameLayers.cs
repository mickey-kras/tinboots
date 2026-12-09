using UnityEngine;

namespace Tinboots.Gameplay
{
    /// <summary>Physics layers shared by gameplay features. The scene builder creates them.</summary>
    public static class GameLayers
    {
        public const string TerrainName = "Terrain";
        public const string MinerName = "Miner";
        public const string CorpseName = "Corpse";

        public static int Terrain => LayerMask.NameToLayer(TerrainName);
        public static int Miner => LayerMask.NameToLayer(MinerName);
        public static int Corpse => LayerMask.NameToLayer(CorpseName);
        public static int CorpseMask => LayerMask.GetMask(CorpseName);
        public static int TerrainMask => LayerMask.GetMask(TerrainName);
        public static int SolidMask => LayerMask.GetMask(TerrainName, MinerName);

        /// <summary>Bodies fall on terrain but pass through miners and each other.</summary>
        public static void ConfigureCollisions()
        {
            int corpse = Corpse;
            if (corpse < 0)
                return;
            Physics2D.IgnoreLayerCollision(corpse, Miner, true);
            Physics2D.IgnoreLayerCollision(corpse, corpse, true);
        }
    }
}
