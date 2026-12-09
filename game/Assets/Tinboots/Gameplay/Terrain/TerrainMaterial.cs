using UnityEngine;

namespace Tinboots.Gameplay.Terrain
{
    /// <summary>What a terrain cell is made of. Stored as one byte per cell.</summary>
    public enum TerrainMaterial : byte
    {
        Air = 0,
        Dirt = 1,
        Clay = 2,
        Rock = 3,
        Concrete = 4,
        Bedrock = 5,
    }

    /// <summary>
    /// Physical properties per material. One world unit is one metre and a cell is 1/16 m (6.25 cm),
    /// so values are tuned to real-world scale: a rifle round digs about half a metre into soil
    /// but only chips concrete.
    /// </summary>
    public static class TerrainMaterials
    {
        /// <summary>Damage a cell absorbs before it breaks. Bedrock never breaks.</summary>
        public static readonly byte[] CellHp = { 0, 20, 45, 120, 220, 255 };

        /// <summary>Energy a projectile loses for every cell of this material it passes through.</summary>
        public static readonly int[] Resistance = { 0, 30, 45, 400, 600, 100000 };

        /// <summary>Colour of debris knocked out of this material.</summary>
        public static readonly Color32[] DebrisColor =
        {
            new Color32(0, 0, 0, 0),
            new Color32(140, 92, 52, 255),
            new Color32(156, 84, 56, 255),
            new Color32(120, 116, 110, 255),
            new Color32(196, 190, 176, 255),
            new Color32(52, 60, 80, 255),
        };

        public static bool IsIndestructible(TerrainMaterial material) => material == TerrainMaterial.Bedrock;
    }
}
