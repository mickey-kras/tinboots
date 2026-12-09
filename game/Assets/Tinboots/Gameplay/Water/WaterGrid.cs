using System.Collections.Generic;
using Tinboots.Gameplay.Terrain;
using UnityEngine;

namespace Tinboots.Gameplay.Water
{
    /// <summary>
    /// Water as a grid of cells, each holding 0 to 255 of a cell's volume. The server steps it:
    /// water falls, then levels sideways, and only cells near a change are ever processed, so a
    /// still lake costs nothing. Cells are 12.5 cm, two terrain cells across, and count as solid
    /// where at least two of their four terrain cells are, so bullet holes don't leak but dug
    /// tunnels do. Clients never step the grid; they receive the cells that changed.
    /// </summary>
    public sealed class WaterGrid
    {
        public const int Scale = 2;
        public const float CellSize = TerrainGrid.CellSize * Scale;
        public const int Full = 255;

        /// <summary>Volume at which a cell counts as water for swimming, breathing and drawing.</summary>
        public const int Wet = 96;

        public readonly int Width;
        public readonly int Height;
        public readonly byte[] Amount;

        /// <summary>How much blood tints each cell. Local decoration: never synced.</summary>
        public readonly byte[] Tint;

        public Vector2 Origin;

        /// <summary>Set whenever any cell changes, for the view to redraw.</summary>
        public bool ViewDirty;

        readonly bool[] queued;
        readonly List<int> active = new List<int>();
        readonly List<int> scratch = new List<int>();
        readonly bool[] changed;
        readonly List<int> changedList = new List<int>();
        readonly List<int> tinted = new List<int>();
        int tick;

        public WaterGrid(TerrainGrid terrain)
        {
            Width = terrain.Width / Scale;
            Height = terrain.Height / Scale;
            Origin = terrain.Origin;
            Amount = new byte[Width * Height];
            Tint = new byte[Width * Height];
            queued = new bool[Width * Height];
            changed = new bool[Width * Height];
        }

        public int ChangedCount => changedList.Count;

        public int ActiveCount => active.Count;

        public int Index(int x, int y) => y * Width + x;

        public bool InBounds(int x, int y) => (uint)x < (uint)Width && (uint)y < (uint)Height;

        public Vector2Int WorldToCell(Vector2 world) => new Vector2Int(
            Mathf.FloorToInt((world.x - Origin.x) / CellSize), Mathf.FloorToInt((world.y - Origin.y) / CellSize));

        public Vector2 CellCenter(int x, int y) => Origin + new Vector2((x + 0.5f) * CellSize, (y + 0.5f) * CellSize);

        public bool Blocked(TerrainGrid terrain, int x, int y)
        {
            if (!InBounds(x, y))
                return true;
            int tx = x * Scale, ty = y * Scale, solid = 0;
            for (int dy = 0; dy < Scale; dy++)
                for (int dx = 0; dx < Scale; dx++)
                    if (terrain.IsSolid(tx + dx, ty + dy))
                        solid++;
            return solid >= 2;
        }

        // ----- Queries, on every machine -----

        public int AmountAt(Vector2 world)
        {
            Vector2Int c = WorldToCell(world);
            return InBounds(c.x, c.y) ? Amount[Index(c.x, c.y)] : 0;
        }

        public bool IsWater(Vector2 world) => AmountAt(world) >= Wet;

        /// <summary>How much of a body of this height, standing at this centre, is under water: 0 to 1.</summary>
        public float Submersion(Vector2 centre, float height)
        {
            const int samples = 6;
            int wet = 0;
            for (int i = 0; i < samples; i++)
                if (IsWater(centre + Vector2.up * (height * ((i + 0.5f) / samples - 0.5f))))
                    wet++;
            return wet / (float)samples;
        }

        // ----- Server -----

        /// <summary>Sets a cell and wakes the cells that might flow into or out of it.</summary>
        public void Set(int i, int amount)
        {
            amount = Mathf.Clamp(amount, 0, Full);
            if (Amount[i] == amount)
                return;
            Amount[i] = (byte)amount;
            if (amount == 0)
                Tint[i] = 0;
            Mark(i);
            Wake(i);
            Wake(i - 1);
            Wake(i + 1);
            Wake(i + Width);
        }

        void Mark(int i)
        {
            ViewDirty = true;
            if (!changed[i])
            {
                changed[i] = true;
                changedList.Add(i);
            }
        }

        void Wake(int i)
        {
            if ((uint)i >= (uint)Amount.Length || Amount[i] == 0 || queued[i])
                return;
            queued[i] = true;
            active.Add(i);
        }

        /// <summary>Terrain changed in this box of terrain cells: drown or free the water there.</summary>
        public void Disturb(TerrainGrid terrain, int minX, int minY, int maxX, int maxY)
        {
            int x0 = Mathf.Max(0, minX / Scale - 3), x1 = Mathf.Min(Width - 1, maxX / Scale + 3);
            int y0 = Mathf.Max(0, minY / Scale - 3), y1 = Mathf.Min(Height - 1, maxY / Scale + 3);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    int i = Index(x, y);
                    if (Amount[i] == 0)
                        continue;
                    if (Blocked(terrain, x, y))
                        Set(i, 0); // Poured concrete or a falling wall displaces it.
                    else
                        Wake(i);
                }
        }

        /// <summary>Runs one step. Water falls first, then spreads toward lower neighbours.</summary>
        public void Step(TerrainGrid terrain)
        {
            if (active.Count == 0)
                return;
            scratch.Clear();
            scratch.AddRange(active);
            active.Clear();
            foreach (int i in scratch)
                queued[i] = false;
            scratch.Sort(); // Lowest rows first, so a column falls as one.
            bool leftFirst = (tick++ & 1) == 0;
            foreach (int i in scratch)
                Flow(terrain, i, leftFirst);
        }

        void Flow(TerrainGrid terrain, int i, bool leftFirst)
        {
            int amount = Amount[i];
            if (amount == 0)
                return;
            int x = i % Width, y = i / Width;
            if (Blocked(terrain, x, y))
            {
                Set(i, 0);
                return;
            }

            if (y > 0 && !Blocked(terrain, x, y - 1))
            {
                int below = Amount[i - Width];
                int move = Mathf.Min(amount, Full - below);
                if (move > 0)
                {
                    Set(i - Width, below + move);
                    amount -= move;
                    Set(i, amount);
                }
            }

            for (int k = 0; k < 2 && amount > 0; k++)
            {
                int dir = leftFirst == (k == 0) ? -1 : 1;
                int nx = x + dir;
                if ((uint)nx >= (uint)Width || Blocked(terrain, nx, y))
                    continue;
                int diff = amount - Amount[i + dir];
                if (diff < 2)
                    continue;
                int flow = Mathf.Max(1, diff / 2);
                Set(i + dir, Amount[i + dir] + flow);
                amount -= flow;
                Set(i, amount);
            }
        }

        /// <summary>Takes up to a batch of changed cells for sending, keeping the rest queued.</summary>
        public void TakeChanged(List<int> into, int max)
        {
            into.Clear();
            int n = Mathf.Min(max, changedList.Count);
            for (int k = 0; k < n; k++)
            {
                int i = changedList[k];
                changed[i] = false;
                into.Add(i);
            }
            changedList.RemoveRange(0, n);
        }

        // ----- Clients -----

        /// <summary>Applies a cell the server sent.</summary>
        public void SetRemote(int i, byte amount)
        {
            if ((uint)i >= (uint)Amount.Length || Amount[i] == amount)
                return;
            Amount[i] = amount;
            if (amount == 0)
                Tint[i] = 0;
            ViewDirty = true;
        }

        // ----- Blood tint, local on every machine -----

        public void AddTint(Vector2 world, int amount)
        {
            Vector2Int c = WorldToCell(world);
            if (!InBounds(c.x, c.y))
                return;
            int i = Index(c.x, c.y);
            if (Amount[i] < Wet)
                return;
            if (Tint[i] == 0)
                tinted.Add(i);
            Tint[i] = (byte)Mathf.Min(255, Tint[i] + amount);
            ViewDirty = true;
        }

        /// <summary>Tint spreads through neighbouring water and slowly clears.</summary>
        public void StepTint()
        {
            if (tinted.Count == 0)
                return;
            var current = new List<int>(tinted);
            tinted.Clear();
            foreach (int i in current)
            {
                if (Amount[i] < Wet || Tint[i] < 4)
                {
                    Tint[i] = 0;
                    continue;
                }
                int share = Tint[i] / 5;
                foreach (int n in new[] { i - 1, i + 1, i - Width, i + Width })
                {
                    if ((uint)n >= (uint)Amount.Length || Amount[n] < Wet || Tint[n] >= Tint[i])
                        continue;
                    if (Tint[n] == 0)
                        tinted.Add(n);
                    Tint[n] = (byte)Mathf.Min(255, Tint[n] + share);
                }
                Tint[i] = (byte)(Tint[i] * 0.985f - share * 0.5f);
                if (Tint[i] >= 4)
                    tinted.Add(i);
                else
                    Tint[i] = 0;
            }
            ViewDirty = true;
        }
    }
}
