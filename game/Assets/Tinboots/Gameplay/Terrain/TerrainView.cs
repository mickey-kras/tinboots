using System.Collections.Generic;
using UnityEngine;

namespace Tinboots.Gameplay.Terrain
{
    /// <summary>
    /// Draws the terrain grid and keeps its colliders in step with it. The map is split into
    /// chunks. Each chunk has a small texture of its cells, which the TerrainCells shader turns
    /// into smooth, inked edges, and a set of edge colliders traced around its solid cells.
    /// Only chunks whose cells changed are rebuilt.
    /// </summary>
    public sealed class TerrainView : MonoBehaviour
    {
        const int ChunkSize = TerrainGrid.ChunkSize;
        // Cells of apron on each side, so the shader can look a few cells past the chunk edge
        // for rims and shadows without seams.
        const int Apron = 4;
        const int TexSize = ChunkSize + Apron * 2;

        static readonly int MainTexId = Shader.PropertyToID("_MainTex");
        static readonly int CellTexSizeId = Shader.PropertyToID("_CellTexSize");
        static readonly int StainTexId = Shader.PropertyToID("_StainTex");

        [SerializeField] Material cellMaterial;

        [Tooltip("How far, in cells, a simplified collider edge may stray from the traced outline.")]
        [SerializeField] float colliderTolerance = 0.35f;

        TerrainGrid grid;
        Chunk[] chunks;
        Mesh quad;
        MaterialPropertyBlock block;
        readonly Color32[] pixels = new Color32[TexSize * TexSize];
        readonly byte[] stainPixels = new byte[TexSize * TexSize];
        readonly ContourTracer tracer = new ContourTracer();

        sealed class Chunk
        {
            public Transform Transform;
            public MeshRenderer Renderer;
            public Texture2D Texture;
            public Texture2D Stains;
            public readonly List<EdgeCollider2D> Edges = new List<EdgeCollider2D>();
        }

        public TerrainGrid Grid => grid;

        public void Bind(TerrainGrid newGrid)
        {
            Clear();
            grid = newGrid;
            if (grid == null)
                return;

            if (quad == null)

                quad = BuildQuad();
            block ??= new MaterialPropertyBlock();
            chunks = new Chunk[grid.ChunksX * grid.ChunksY];
            float chunkWorld = ChunkSize * TerrainGrid.CellSize;
            for (int cy = 0; cy < grid.ChunksY; cy++)
            {
                for (int cx = 0; cx < grid.ChunksX; cx++)
                {
                    var go = new GameObject($"Chunk {cx},{cy}") { layer = Mathf.Max(0, GameLayers.Terrain) };
                    go.transform.SetParent(transform, false);
                    go.transform.position = grid.Origin + new Vector2(cx * chunkWorld, cy * chunkWorld);
                    go.AddComponent<MeshFilter>().sharedMesh = quad;
                    var renderer = go.AddComponent<MeshRenderer>();
                    renderer.sharedMaterial = cellMaterial;
                    var texture = new Texture2D(TexSize, TexSize, TextureFormat.RGBA32, false, true)
                    {
                        filterMode = FilterMode.Bilinear,
                        wrapMode = TextureWrapMode.Clamp,
                        name = go.name,
                    };
                    var stains = new Texture2D(TexSize, TexSize, TextureFormat.R8, false, true)
                    {
                        filterMode = FilterMode.Bilinear,
                        wrapMode = TextureWrapMode.Clamp,
                        name = go.name + " Stains",
                    };
                    chunks[cy * grid.ChunksX + cx] = new Chunk { Transform = go.transform, Renderer = renderer, Texture = texture, Stains = stains };
                }
            }
            grid.MarkAllDirty();
            RebuildDirty();
        }

        void LateUpdate()
        {
            if (grid != null && grid.AnyDirty)
                RebuildDirty();
            if (grid != null && grid.AnyStainDirty)
                RebuildStains();
        }

        /// <summary>Blood changes often and never moves terrain, so it redraws on its own.</summary>
        void RebuildStains()
        {
            grid.ClearAnyStainDirty();
            for (int cy = 0; cy < grid.ChunksY; cy++)
                for (int cx = 0; cx < grid.ChunksX; cx++)
                    if (grid.ConsumeStainDirty(cx, cy))
                        WriteStains(chunks[cy * grid.ChunksX + cx], cx, cy);
        }

        void WriteStains(Chunk chunk, int cx, int cy)
        {
            int baseX = cx * ChunkSize - Apron;
            int baseY = cy * ChunkSize - Apron;
            for (int ty = 0; ty < TexSize; ty++)
                for (int tx = 0; tx < TexSize; tx++)
                {
                    int x = baseX + tx, y = baseY + ty;
                    stainPixels[ty * TexSize + tx] = grid.InBounds(x, y) ? grid.Stain[grid.Index(x, y)] : (byte)0;
                }
            chunk.Stains.SetPixelData(stainPixels, 0);
            chunk.Stains.Apply(false);
        }

        void OnDestroy() => Clear();

        void RebuildDirty()
        {
            grid.ClearAnyDirty();
            for (int cy = 0; cy < grid.ChunksY; cy++)
            {
                for (int cx = 0; cx < grid.ChunksX; cx++)
                {
                    if (!grid.ConsumeDirty(cx, cy))
                        continue;
                    var chunk = chunks[cy * grid.ChunksX + cx];
                    RebuildTexture(chunk, cx, cy);
                    WriteStains(chunk, cx, cy);
                    RebuildColliders(chunk, cx, cy);
                }
            }
        }

        void RebuildTexture(Chunk chunk, int cx, int cy)
        {
            int baseX = cx * ChunkSize - Apron;
            int baseY = cy * ChunkSize - Apron;
            for (int ty = 0; ty < TexSize; ty++)
            {
                for (int tx = 0; tx < TexSize; tx++)
                {
                    int x = baseX + tx;
                    int y = baseY + ty;
                    // Outside the map is solid for collisions but drawn as empty.
                    var material = TerrainMaterial.Air;
                    byte mark = 0;
                    if (grid.InBounds(x, y))
                    {
                        material = grid.Get(x, y);
                        mark = grid.Mark[grid.Index(x, y)];
                    }
                    pixels[ty * TexSize + tx] = new Color32(SoftSolid(x, y), (byte)material, mark, SoftBack(x, y));
                }
            }
            chunk.Texture.SetPixels32(pixels);
            chunk.Texture.Apply(false);
            block.Clear();
            block.SetTexture(MainTexId, chunk.Texture);
            block.SetTexture(StainTexId, chunk.Stains);
            block.SetVector(CellTexSizeId, new Vector4(TexSize, TexSize, 1f / TexSize, 1f / TexSize));
            chunk.Renderer.SetPropertyBlock(block);
        }

        /// <summary>
        /// How solid a cell looks, weighted with its neighbours, so the shader's outline rounds
        /// off stair-steps instead of tracing every cell corner. The centre outweighs all
        /// neighbours together, so a lone cell or a one-cell bullet hole still shows.
        /// </summary>
        byte SoftSolid(int x, int y)
        {
            int sum = 0;
            if (Drawn(x, y)) sum += 16;
            if (Drawn(x - 1, y)) sum += 2;
            if (Drawn(x + 1, y)) sum += 2;
            if (Drawn(x, y - 1)) sum += 2;
            if (Drawn(x, y + 1)) sum += 2;
            if (Drawn(x - 1, y - 1)) sum += 1;
            if (Drawn(x + 1, y - 1)) sum += 1;
            if (Drawn(x - 1, y + 1)) sum += 1;
            if (Drawn(x + 1, y + 1)) sum += 1;
            return (byte)(sum * 255 / 28);
        }

        bool Drawn(int x, int y) => grid.InBounds(x, y) && grid.IsSolid(x, y);

        /// <summary>How much back wall a cell shows, softened like <see cref="SoftSolid"/>.</summary>
        byte SoftBack(int x, int y)
        {
            int sum = 0;
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                    if (grid.InBounds(x + dx, y + dy) && grid.Back[grid.Index(x + dx, y + dy)] != 0)
                        sum += dx == 0 && dy == 0 ? 4 : 1;
            return (byte)(sum * 255 / 12);
        }

        void RebuildColliders(Chunk chunk, int cx, int cy)
        {
            List<List<Vector2>> lines = tracer.Trace(grid, cx * ChunkSize, cy * ChunkSize, ChunkSize, colliderTolerance);
            Vector2 offset = chunk.Transform.position;
            int used = 0;
            foreach (var line in lines)
            {
                if (line.Count < 2)
                    continue;
                for (int i = 0; i < line.Count; i++)
                    line[i] -= offset;
                EdgeCollider2D edge;
                if (used < chunk.Edges.Count)
                {
                    edge = chunk.Edges[used];
                    edge.enabled = true;
                }
                else
                {
                    edge = chunk.Transform.gameObject.AddComponent<EdgeCollider2D>();
                    chunk.Edges.Add(edge);
                }
                edge.SetPoints(line);
                used++;
            }
            for (int i = used; i < chunk.Edges.Count; i++)
                chunk.Edges[i].enabled = false;
        }

        void Clear()
        {
            if (chunks != null)
            {
                foreach (var chunk in chunks)
                {
                    if (chunk == null)
                        continue;
                    if (chunk.Texture != null)
                        Destroy(chunk.Texture);
                    if (chunk.Stains != null)
                        Destroy(chunk.Stains);
                    if (chunk.Transform != null)
                        Destroy(chunk.Transform.gameObject);
                }
            }
            chunks = null;
            grid = null;
        }

        static Mesh BuildQuad()
        {
            float size = ChunkSize * TerrainGrid.CellSize;
            float uv0 = (float)Apron / TexSize;
            float uv1 = (float)(TexSize - Apron) / TexSize;
            var mesh = new Mesh { name = "Terrain Chunk Quad" };
            mesh.SetVertices(new List<Vector3>
            {
                new Vector3(0, 0, 0), new Vector3(size, 0, 0), new Vector3(size, size, 0), new Vector3(0, size, 0),
            });
            mesh.SetUVs(0, new List<Vector2>
            {
                new Vector2(uv0, uv0), new Vector2(uv1, uv0), new Vector2(uv1, uv1), new Vector2(uv0, uv1),
            });
            mesh.SetTriangles(new[] { 0, 2, 1, 0, 3, 2 }, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
