using System;
using System.Collections.Generic;
using UnityEngine;

namespace Tinboots.InkTest
{
    /// <summary>
    /// World-space ink maps read by the InkWash shader: one over the XY plane for walls and one over
    /// XZ for floors. R = blood soaked into surfaces, G = colour wash. Wash "blooms" spread out over a second or two
    /// from wherever violence happens, so the page colours itself in as the fight goes on.
    /// Also owns the style's global colours and depth-fade range.
    /// </summary>
    [ExecuteAlways]
    public sealed class InkCanvas : MonoBehaviour
    {
        [SerializeField] Rect area = new(-26f, 0f, 52f, 26f);         // walls: x, y (nothing below ground level)
        [SerializeField] Rect floorArea = new(-26f, -6f, 52f, 26f);   // floors: x, z
        [SerializeField] int resolution = 1024;
        [SerializeField] Color paper = new(0.93f, 0.89f, 0.82f);
        [SerializeField] Color ink = new(0.07f, 0.06f, 0.06f);
        [SerializeField] Color blood = new(0.86f, 0.02f, 0.04f);
        [SerializeField] float frontZ = 4f, backZ = 34f;
        [SerializeField] float boilRate = 8f;

        public static InkCanvas Instance { get; private set; }

        struct Bloom { public Vector3 at; public float radius, start, duration; }

        sealed class Layer
        {
            public Rect area;
            public Texture2D tex;
            public Color32[] px;
            public int w, h;
            public bool dirty;
        }

        readonly List<Bloom> blooms = new();
        Layer walls, floors;

        void OnEnable()
        {
            Instance = this;
            walls = NewLayer(area);
            floors = NewLayer(floorArea);
            Upload();
        }

        Layer NewLayer(Rect r)
        {
            var l = new Layer { area = r, w = resolution, h = Mathf.RoundToInt(resolution * r.height / r.width), dirty = true };
            l.tex = new Texture2D(l.w, l.h, TextureFormat.RGBA32, false, true)
            {
                wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave
            };
            l.px = new Color32[l.w * l.h];
            return l;
        }

        void OnDisable()
        {
            if (Instance == this) Instance = null;
            if (walls != null) DestroyImmediate(walls.tex);
            if (floors != null) DestroyImmediate(floors.tex);
        }

        public void Clear()
        {
            foreach (var l in new[] { walls, floors }) { Array.Clear(l.px, 0, l.px.Length); l.dirty = true; }
            blooms.Clear();
        }

        /// <summary>Soak blood in where a drop landed; the surface normal picks the wall or floor map.</summary>
        public void Blood(Vector3 at, Vector3 normal, float radius)
        {
            if (Mathf.Abs(normal.y) > 0.6f) Stamp(floors, new Vector2(at.x, at.z), radius, 0, 1f);
            else Stamp(walls, at, radius, 0, 1f);
        }

        public void Wash(Vector3 at, float radius, float seconds = 1.8f) =>
            blooms.Add(new Bloom { at = at, radius = radius, start = Time.time, duration = seconds });

        static void Stamp(Layer l, Vector2 at, float radius, int channel, float amount)
        {
            var px = l.px; int w = l.w, h = l.h; var area = l.area;
            float ppm = w / area.width;
            int cx = Mathf.RoundToInt((at.x - area.x) * ppm), cy = Mathf.RoundToInt((at.y - area.y) * ppm);
            int r = Mathf.Max(1, Mathf.CeilToInt(radius * ppm));
            for (int y = Mathf.Max(0, cy - r); y <= Mathf.Min(h - 1, cy + r); y++)
            for (int x = Mathf.Max(0, cx - r); x <= Mathf.Min(w - 1, cx + r); x++)
            {
                float d = ((x - cx) * (x - cx) + (y - cy) * (y - cy)) / (float)(r * r);
                if (d > 1f) continue;
                byte v = (byte)Mathf.Clamp((1f - d) * amount * 255f, 0f, 255f);
                ref var c = ref px[y * w + x];
                if (channel == 0) { if (v > c.r) c.r = v; }
                else if (v > c.g) c.g = v;
            }
            l.dirty = true;
        }

        void Update()
        {
            for (int i = blooms.Count - 1; i >= 0; i--)
            {
                var b = blooms[i];
                float t = Mathf.Clamp01((Time.time - b.start) / b.duration);
                float r = b.radius * (1f - (1f - t) * (1f - t));              // ease-out spread
                Stamp(walls, b.at, r, 1, 0.95f);                                // floors keep only blood: snow stays white
                if (t >= 1f) blooms.RemoveAt(i);
            }
            Upload();
        }

        void Upload()
        {
            foreach (var l in new[] { walls, floors })
                if (l != null && l.dirty) { l.tex.SetPixels32(l.px); l.tex.Apply(false); l.dirty = false; }
            Shader.SetGlobalTexture("_InkMap", walls?.tex);
            Shader.SetGlobalTexture("_InkFloorMap", floors?.tex);
            Shader.SetGlobalVector("_InkMapRect", new Vector4(area.x, area.y, area.width, area.height));
            Shader.SetGlobalVector("_InkFloorRect", new Vector4(floorArea.x, floorArea.y, floorArea.width, floorArea.height));
            // global colours are not colour-space converted for us
            bool linear = QualitySettings.activeColorSpace == ColorSpace.Linear;
            Shader.SetGlobalColor("_InkPaper", linear ? paper.linear : paper);
            Shader.SetGlobalColor("_InkColor", linear ? ink.linear : ink);
            Shader.SetGlobalColor("_InkBlood", linear ? blood.linear : blood);
            Shader.SetGlobalFloat("_InkFrontZ", frontZ);
            Shader.SetGlobalFloat("_InkBackZ", backZ);
            Shader.SetGlobalFloat("_InkBoil", boilRate);
        }

        public Color Paper => paper;
        public Color BloodColor => blood;
    }
}
