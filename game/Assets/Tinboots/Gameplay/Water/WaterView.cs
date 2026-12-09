using System.Collections.Generic;
using UnityEngine;

namespace Tinboots.Gameplay.Water
{
    /// <summary>
    /// Draws the water: the whole grid as one small texture on a quad over the map, turned into
    /// a smooth, inked surface by the shader. Blood tint rides in the texture's second channel.
    /// </summary>
    [RequireComponent(typeof(WaterNetwork))]
    public sealed class WaterView : MonoBehaviour
    {
        [SerializeField] Material material;

        WaterNetwork network;
        Texture2D texture;
        byte[] pixels;
        MeshRenderer quad;
        float nextUpload;

        void Awake() => network = GetComponent<WaterNetwork>();

        void LateUpdate()
        {
            var grid = network.Grid;
            if (grid == null)
            {
                if (quad != null)
                    quad.enabled = false;
                return;
            }
            if (texture == null || texture.width != grid.Width)
                Build(grid);
            quad.enabled = true;
            if (!grid.ViewDirty || Time.time < nextUpload)
                return;
            grid.ViewDirty = false;
            nextUpload = Time.time + 1f / 20f;
            for (int i = 0; i < grid.Amount.Length; i++)
            {
                pixels[i * 2] = grid.Amount[i];
                pixels[i * 2 + 1] = grid.Tint[i];
            }
            texture.SetPixelData(pixels, 0);
            texture.Apply(false);
        }

        void Build(WaterGrid grid)
        {
            if (texture != null)
                Destroy(texture);
            if (quad != null)
                Destroy(quad.gameObject);
            texture = new Texture2D(grid.Width, grid.Height, TextureFormat.RG16, false, true)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                name = "Water",
            };
            pixels = new byte[grid.Width * grid.Height * 2];
            grid.ViewDirty = true;

            var go = new GameObject("Water Surface");
            go.transform.SetParent(transform, false);
            var filter = go.AddComponent<MeshFilter>();
            var mesh = new Mesh { name = "Water Quad" };
            mesh.SetVertices(new List<Vector3> { new Vector3(0f, 0f), new Vector3(1f, 0f), new Vector3(1f, 1f), new Vector3(0f, 1f) });
            mesh.SetUVs(0, new List<Vector2> { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) });
            mesh.SetTriangles(new[] { 0, 2, 1, 0, 3, 2 }, 0);
            mesh.bounds = new Bounds(new Vector3(0.5f, 0.5f), new Vector3(1f, 1f, 1f));
            filter.sharedMesh = mesh;
            go.transform.position = new Vector3(grid.Origin.x, grid.Origin.y, 0f);
            go.transform.localScale = new Vector3(grid.Width * WaterGrid.CellSize, grid.Height * WaterGrid.CellSize, 1f);

            quad = go.AddComponent<MeshRenderer>();
            quad.sortingOrder = 24;
            var instance = new Material(material);
            instance.SetTexture("_WaterTex", texture);
            instance.SetVector("_TexelSize", new Vector4(1f / grid.Width, 1f / grid.Height, grid.Width, grid.Height));
            quad.sharedMaterial = instance;
        }

        void OnDestroy()
        {
            if (texture != null)
                Destroy(texture);
        }
    }
}
