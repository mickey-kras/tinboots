using UnityEngine;

namespace Tinboots.Gameplay
{
    /// <summary>Physics layers shared by gameplay features. The scene builder creates them.</summary>
    public static class GameLayers
    {
        public const string TerrainName = "Terrain";
        public const string MinerName = "Miner";
        public const string CorpseName = "Corpse";
        public const string PropName = "Prop";
        public const string DebrisName = "Debris";

        public static int Terrain => LayerMask.NameToLayer(TerrainName);
        public static int Miner => LayerMask.NameToLayer(MinerName);
        public static int Prop => LayerMask.NameToLayer(PropName);
        public static int Debris => LayerMask.NameToLayer(DebrisName);
        public static int Corpse => LayerMask.NameToLayer(CorpseName);
        public static int CorpseMask => LayerMask.GetMask(CorpseName);
        public static int TerrainMask => LayerMask.GetMask(TerrainName);
        public static int SolidMask => LayerMask.GetMask(TerrainName, MinerName, PropName, DebrisName);

        /// <summary>Bodies fall on terrain but pass through miners and each other.</summary>
        public static void ConfigureCollisions()
        {
            int corpse = Corpse;
            if (corpse < 0)
                return;
            Physics2D.IgnoreLayerCollision(corpse, Miner, true);
            Physics2D.IgnoreLayerCollision(corpse, corpse, true);
        }

        /// <summary>
        /// Standing structures are solid platforms where they say so. Broken pieces fall on terrain
        /// and on each other but pass through miners, who take crush damage instead.
        /// </summary>
        public static void ConfigureStructureCollisions()
        {
            int debris = Debris, prop = Prop;
            if (debris < 0 || prop < 0)
                return;
            Physics2D.IgnoreLayerCollision(debris, Miner, true);
            if (Corpse >= 0)
            {
                Physics2D.IgnoreLayerCollision(debris, Corpse, true);
                Physics2D.IgnoreLayerCollision(prop, Corpse, true);
            }
        }
    }
}
