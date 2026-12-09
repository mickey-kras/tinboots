using System.Collections.Generic;
using UnityEngine;

namespace Tinboots.Gameplay.Terrain
{
    /// <summary>
    /// Traces the outline of solid cells in one chunk with marching squares, chains the pieces
    /// into polylines and simplifies them. Samples run one cell past the chunk's right and top
    /// edges, so outlines from neighbouring chunks meet.
    /// </summary>
    public sealed class ContourTracer
    {
        readonly List<long> segA = new List<long>();
        readonly List<long> segB = new List<long>();
        readonly Dictionary<long, int> firstAt = new Dictionary<long, int>();
        readonly Dictionary<long, int> secondAt = new Dictionary<long, int>();
        readonly List<bool> used = new List<bool>();
        readonly List<List<Vector2>> result = new List<List<Vector2>>();
        readonly Stack<List<Vector2>> spare = new Stack<List<Vector2>>();
        readonly List<long> chain = new List<long>();
        readonly List<Vector2> raw = new List<Vector2>();

        public List<List<Vector2>> Trace(TerrainGrid grid, int x0, int y0, int size, float toleranceCells)
        {
            foreach (var line in result)
            {
                line.Clear();
                spare.Push(line);
            }
            result.Clear();
            segA.Clear();
            segB.Clear();
            firstAt.Clear();
            secondAt.Clear();
            used.Clear();

            for (int j = y0; j < y0 + size; j++)
            {
                for (int i = x0; i < x0 + size; i++)
                {
                    int c = (grid.IsSolid(i, j) ? 1 : 0)
                        | (grid.IsSolid(i + 1, j) ? 2 : 0)
                        | (grid.IsSolid(i + 1, j + 1) ? 4 : 0)
                        | (grid.IsSolid(i, j + 1) ? 8 : 0);
                    if (c == 0 || c == 15)
                        continue;

                    long b = Key(2 * i + 1, 2 * j);
                    long t = Key(2 * i + 1, 2 * j + 2);
                    long l = Key(2 * i, 2 * j + 1);
                    long r = Key(2 * i + 2, 2 * j + 1);
                    switch (c)
                    {
                        case 1: Add(l, b); break;
                        case 2: Add(b, r); break;
                        case 3: Add(l, r); break;
                        case 4: Add(r, t); break;
                        case 5: Add(l, b); Add(r, t); break;
                        case 6: Add(b, t); break;
                        case 7: Add(l, t); break;
                        case 8: Add(t, l); break;
                        case 9: Add(b, t); break;
                        case 10: Add(b, r); Add(t, l); break;
                        case 11: Add(r, t); break;
                        case 12: Add(l, r); break;
                        case 13: Add(b, r); break;
                        case 14: Add(l, b); break;
                    }
                }
            }

            float tolerance = toleranceCells * TerrainGrid.CellSize;
            for (int s = 0; s < segA.Count; s++)
            {
                if (used[s])
                    continue;
                BuildChain(s);
                raw.Clear();
                foreach (long key in chain)
                    raw.Add(ToWorld(grid, key));
                var line = spare.Count > 0 ? spare.Pop() : new List<Vector2>();
                Simplify(raw, tolerance, line);
                result.Add(line);
            }
            return result;
        }

        void Add(long a, long b)
        {
            int index = segA.Count;
            segA.Add(a);
            segB.Add(b);
            used.Add(false);
            Link(a, index);
            Link(b, index);
        }

        void Link(long point, int segment)
        {
            if (!firstAt.ContainsKey(point))
                firstAt[point] = segment;
            else
                secondAt[point] = segment;
        }

        int Other(long point, int segment)
        {
            if (firstAt.TryGetValue(point, out int a) && a != segment && !used[a])
                return a;
            if (secondAt.TryGetValue(point, out int b) && b != segment && !used[b])
                return b;
            return -1;
        }

        /// <summary>Walks forward from a segment, then backward from its start, into one chain.</summary>
        void BuildChain(int start)
        {
            chain.Clear();
            used[start] = true;
            chain.Add(segA[start]);
            chain.Add(segB[start]);

            long end = segB[start];
            int current = start;
            while (true)
            {
                int next = Other(end, current);
                if (next < 0)
                    break;
                used[next] = true;
                end = segA[next] == end ? segB[next] : segA[next];
                chain.Add(end);
                current = next;
            }

            long head = segA[start];
            current = start;
            int insertAt = 0;
            while (true)
            {
                int next = Other(head, current);
                if (next < 0)
                    break;
                used[next] = true;
                head = segA[next] == head ? segB[next] : segA[next];
                chain.Insert(insertAt, head);
                current = next;
            }
        }

        static long Key(int x2, int y2) => ((long)x2 << 32) | (uint)y2;

        static Vector2 ToWorld(TerrainGrid grid, long key)
        {
            int x2 = (int)(key >> 32);
            int y2 = (int)(key & 0xFFFFFFFF);
            return grid.Origin + new Vector2((x2 * 0.5f + 0.5f) * TerrainGrid.CellSize, (y2 * 0.5f + 0.5f) * TerrainGrid.CellSize);
        }

        /// <summary>Ramer-Douglas-Peucker simplification. Keeps both end points.</summary>
        static void Simplify(List<Vector2> points, float tolerance, List<Vector2> output)
        {
            output.Clear();
            if (points.Count < 3)
            {
                output.AddRange(points);
                return;
            }
            var keep = new bool[points.Count];
            keep[0] = true;
            keep[points.Count - 1] = true;
            var stack = new Stack<(int, int)>();
            stack.Push((0, points.Count - 1));
            float tol2 = tolerance * tolerance;
            while (stack.Count > 0)
            {
                var (a, b) = stack.Pop();
                float maxD = 0f;
                int index = -1;
                for (int i = a + 1; i < b; i++)
                {
                    float d = DistanceSq(points[i], points[a], points[b]);
                    if (d > maxD)
                    {
                        maxD = d;
                        index = i;
                    }
                }
                if (index >= 0 && maxD > tol2)
                {
                    keep[index] = true;
                    stack.Push((a, index));
                    stack.Push((index, b));
                }
            }
            for (int i = 0; i < points.Count; i++)
                if (keep[i])
                    output.Add(points[i]);
        }

        static float DistanceSq(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float len2 = ab.sqrMagnitude;
            if (len2 < 1e-12f)
                return (p - a).sqrMagnitude;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / len2);
            return (p - (a + ab * t)).sqrMagnitude;
        }
    }
}
