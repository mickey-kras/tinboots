using System.Collections.Generic;
using Tinboots.Gameplay.Terrain;
using UnityEngine;

namespace Tinboots.Gameplay.Backdrop
{
    /// <summary>
    /// A screen-filling quad behind the arena that draws the cave depths. It follows the
    /// camera and tells the shader the map's height so the colours span the whole arena.
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class Backdrop : MonoBehaviour
    {
        static readonly int ArenaBoundsId = Shader.PropertyToID("_ArenaBounds");

        [SerializeField] Camera viewCamera;
        [SerializeField] TerrainNetwork terrain;

        MeshRenderer meshRenderer;
        MaterialPropertyBlock block;

        void Awake()
        {
            meshRenderer = GetComponent<MeshRenderer>();
            meshRenderer.sortingOrder = -1000;
            block = new MaterialPropertyBlock();
            var mesh = new Mesh { name = "Backdrop Quad" };
            mesh.SetVertices(new List<Vector3> { new Vector3(-0.5f, -0.5f), new Vector3(0.5f, -0.5f), new Vector3(0.5f, 0.5f), new Vector3(-0.5f, 0.5f) });
            mesh.SetTriangles(new[] { 0, 2, 1, 0, 3, 2 }, 0);
            mesh.RecalculateBounds();
            GetComponent<MeshFilter>().sharedMesh = mesh;
        }

        void LateUpdate()
        {
            if (viewCamera == null)
                return;
            float height = viewCamera.orthographicSize * 2f + 1f;
            float width = height * viewCamera.aspect + 1f;
            Vector3 c = viewCamera.transform.position;
            transform.position = new Vector3(c.x, c.y, 50f);
            transform.localScale = new Vector3(width, height, 1f);

            Vector4 bounds = new Vector4(-40f, 40f);
            if (terrain != null && terrain.Grid != null)
                bounds = new Vector4(terrain.Grid.Origin.y, terrain.Grid.Origin.y + terrain.Grid.WorldSize.y + 20f);
            block.SetVector(ArenaBoundsId, bounds);
            meshRenderer.SetPropertyBlock(block);
        }
    }
}
