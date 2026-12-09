using UnityEngine;

namespace Tinboots.Gameplay.Terrain
{
    /// <summary>
    /// Cell storage for the destructible arena. Cell (0, 0) is the bottom-left corner of the map.
    /// Everything outside the map counts as bedrock, except above the top edge, which is open sky.
    /// </summary>
    public sealed class TerrainGrid
    {
        public const int CellsPerUnit = 16;
        public const float CellSize = 1f / CellsPerUnit;
        public const int ChunkSize = 64;

        /// <summary>How many cells past its own edge a chunk reads when it's drawn.</summary>
        public const int NeighbourReach = 5;

        public readonly int Width;
        public readonly int Height;
        public readonly int ChunksX;
        public readonly int ChunksY;

        /// <summary>Material per cell, as <see cref="TerrainMaterial"/> bytes.</summary>
        public readonly byte[] Material;

        /// <summary>Remaining hit points per cell.</summary>
        public readonly byte[] Hp;

        /// <summary>Visible wear per cell: chips, scorch and bullet marks. 0 is clean.</summary>
        public readonly byte[] Mark;

        /// <summary>
        /// 1 where the cell is inside the ground, so a back wall shows once it's dug out; 0 where
        /// it's open sky. Purely visual, and never changed by digging.
        /// </summary>
        public readonly byte[] Back;

        /// <summary>
        /// How much blood stains each cell, 0 to 255. Purely visual and local to each machine:
        /// it isn't synced, and it isn't part of the snapshot.
        /// </summary>
        public readonly byte[] Stain;

        /// <summary>Raised when a solid cell is destroyed and had a stain, so the blood can drip off.</summary>
        public event System.Action<int, int, byte> StainedCellDestroyed;

        /// <summary>World position of the bottom-left corner of cell (0, 0).</summary>
        public Vector2 Origin;

        readonly bool[] dirtyChunks;
        readonly bool[] stainDirty;

        public bool AnyStainDirty { get; private set; }

        public bool AnyDirty { get; private set; }

        public TerrainGrid(int width, int height)
        {
            Width = width;
            Height = height;
            ChunksX = (width + ChunkSize - 1) / ChunkSize;
            ChunksY = (height + ChunkSize - 1) / ChunkSize;
            Material = new byte[width * height];
            Hp = new byte[width * height];
            Mark = new byte[width * height];
            Back = new byte[width * height];
            Stain = new byte[width * height];
            stainDirty = new bool[ChunksX * ChunksY];
            dirtyChunks = new bool[ChunksX * ChunksY];
            MarkAllDirty();
        }

        public Vector2 WorldSize => new Vector2(Width * CellSize, Height * CellSize);

        public bool InBounds(int x, int y) => (uint)x < (uint)Width && (uint)y < (uint)Height;

        public int Index(int x, int y) => y * Width + x;

        public TerrainMaterial Get(int x, int y)
        {
            if (InBounds(x, y))
                return (TerrainMaterial)Material[Index(x, y)];
            return y >= Height ? TerrainMaterial.Air : TerrainMaterial.Bedrock;
        }

        public bool IsSolid(int x, int y) => Get(x, y) != TerrainMaterial.Air;

        public void Set(int x, int y, TerrainMaterial material)
        {
            if (!InBounds(x, y))
                return;
            int i = Index(x, y);
            Material[i] = (byte)material;
            Hp[i] = TerrainMaterials.CellHp[(int)material];
            Mark[i] = 0;
            Touch(x, y);
        }

        /// <summary>
        /// Flags the chunks whose texture or collider depends on this cell. Neighbouring chunks
        /// are included near chunk borders, because each chunk reads a few cells past its own edge.
        /// </summary>
        public void Touch(int x, int y)
        {
            int cx = x / ChunkSize;
            int cy = y / ChunkSize;
            int lx = x - cx * ChunkSize;
            int ly = y - cy * ChunkSize;
            int x0 = lx < NeighbourReach ? cx - 1 : cx;
            int x1 = lx >= ChunkSize - NeighbourReach ? cx + 1 : cx;
            int y0 = ly < NeighbourReach ? cy - 1 : cy;
            int y1 = ly >= ChunkSize - NeighbourReach ? cy + 1 : cy;
            for (int yy = y0; yy <= y1; yy++)
                for (int xx = x0; xx <= x1; xx++)
                    MarkChunkDirty(xx, yy);
        }

        public void MarkChunkDirty(int cx, int cy)
        {
            if ((uint)cx >= (uint)ChunksX || (uint)cy >= (uint)ChunksY)
                return;
            dirtyChunks[cy * ChunksX + cx] = true;
            AnyDirty = true;
        }

        public void MarkAllDirty()
        {
            for (int i = 0; i < dirtyChunks.Length; i++)
                dirtyChunks[i] = true;
            AnyDirty = true;
        }

        /// <summary>Returns true once for each chunk that changed since the last call.</summary>
        public bool ConsumeDirty(int cx, int cy)
        {
            int i = cy * ChunksX + cx;
            if (!dirtyChunks[i])
                return false;
            dirtyChunks[i] = false;
            return true;
        }

        public void ClearAnyDirty() => AnyDirty = false;

        /// <summary>Adds blood to a cell and flags its chunk to redraw stains only.</summary>
        public void AddStain(int x, int y, int amount)
        {
            if (!InBounds(x, y) || Material[Index(x, y)] == 0)
                return;
            int i = Index(x, y);
            Stain[i] = (byte)Mathf.Min(255, Stain[i] + amount);
            int cx = x / ChunkSize;
            int cy = y / ChunkSize;
            for (int yy = cy - 1; yy <= cy + 1; yy++)
                for (int xx = cx - 1; xx <= cx + 1; xx++)
                    if ((uint)xx < (uint)ChunksX && (uint)yy < (uint)ChunksY)
                    {
                        int lx = x - xx * ChunkSize, ly = y - yy * ChunkSize;
                        if (lx >= -NeighbourReach && lx < ChunkSize + NeighbourReach && ly >= -NeighbourReach && ly < ChunkSize + NeighbourReach)
                        {
                            stainDirty[yy * ChunksX + xx] = true;
                            AnyStainDirty = true;
                        }
                    }
        }

        public bool ConsumeStainDirty(int cx, int cy)
        {
            int i = cy * ChunksX + cx;
            if (!stainDirty[i])
                return false;
            stainDirty[i] = false;
            return true;
        }

        public void ClearAnyStainDirty() => AnyStainDirty = false;

        /// <summary>Called by the simulation when a cell breaks: its stain falls away.</summary>
        public void OnCellDestroyed(int x, int y)
        {
            int i = Index(x, y);
            byte stain = Stain[i];
            if (stain == 0)
                return;
            Stain[i] = 0;
            StainedCellDestroyed?.Invoke(x, y, stain);
        }

        public Vector2 CellCenter(int x, int y) =>
            Origin + new Vector2((x + 0.5f) * CellSize, (y + 0.5f) * CellSize);

        public Vector2Int WorldToCell(Vector2 world)
        {
            Vector2 local = (world - Origin) * CellsPerUnit;
            return new Vector2Int(Mathf.FloorToInt(local.x), Mathf.FloorToInt(local.y));
        }
    }
}
