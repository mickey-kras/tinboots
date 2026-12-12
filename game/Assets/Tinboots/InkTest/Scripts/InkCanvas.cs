using System;
using System.Collections.Generic;
using UnityEngine;

namespace Tinboots.InkTest
{
    /// <summary>
    /// World-space ink maps read by the InkWash shader: one over the XY plane for walls and one over
    /// XZ for floors. Channels: R = blood soaked in (builds up into pools), G = colour wash level,
    /// B = blood freshness (fresh red dries to maroon, then brown).
    /// Violence makes the page colour itself in: each bloom spreads out from where it happened, and
    /// repeated violence in the same spot deepens the wash, like layered watercolour, up to a cap.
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
        [SerializeField] float dryingSeconds = 40f;                    // fresh red to fully dried brown

        public static InkCanvas Instance { get; private set; }

        struct Bloom { public Vector3 at; public float radius, start, duration, level; }
        struct Drip { public Vector3 at; public float length, start, duration, width; }
        struct Pool { public Transform follow; public float radius, start, duration; }

        sealed class Layer
        {
            public Rect area;
            public Texture2D tex;
            public Color32[] px;
            public int w, h;
            public bool dirty;
        }

        readonly List<Bloom> blooms = new();
        readonly List<Drip> drips = new();
        readonly List<Pool> pools = new();
        Layer walls, floors;
        float nextDry;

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
            blooms.Clear(); drips.Clear(); pools.Clear();
        }

        // ------------------------------------------------------------ blood

        /// <summary>A drop soaks in where it landed; the surface normal picks the wall or floor map.
        /// Drops on walls also water the page with a little colour, and some run down.</summary>
        public void Blood(Vector3 at, Vector3 normal, float radius)
        {
            if (Mathf.Abs(normal.y) > 0.6f) { Stamp(floors, new Vector2(at.x, at.z), radius, Channel.Blood, 1f); return; }
            Stamp(walls, at, radius, Channel.Blood, 1f);
            Wash(at, radius * 5f, 0.9f, 0.08f, 0.32f);
            if (UnityEngine.Random.value < 0.35f)
                drips.Add(new Drip
                {
                    at = at, length = UnityEngine.Random.Range(0.25f, 1.3f), start = Time.time,
                    duration = UnityEngine.Random.Range(1.5f, 4f), width = radius * 0.35f,
                });
        }

        /// <summary>A pool that spreads under a body for a few seconds, following it as it settles.</summary>
        public void PoolUnder(Transform body, float radius, float seconds) =>
            pools.Add(new Pool { follow = body, radius = radius, start = Time.time, duration = seconds });

        // ------------------------------------------------------------ colour

        /// <summary>Colour blooms in around a spot. Each layer deepens what is already there (by
        /// <paramref name="layer"/>), starting at <paramref name="firstLevel"/> on clean paper.</summary>
        public void Wash(Vector3 at, float radius, float seconds = 1.8f, float layer = 0.3f, float firstLevel = 0.5f)
        {
            float current = Sample(walls, at).g / 255f;
            float level = Mathf.Min(1f, Mathf.Max(current + layer, firstLevel));
            blooms.Add(new Bloom { at = at, radius = radius, start = Time.time, duration = seconds, level = level });
        }

        // ------------------------------------------------------------ maps

        enum Channel { Blood, Wash }

        static Color32 Sample(Layer l, Vector2 at)
        {
            int x = Mathf.RoundToInt((at.x - l.area.x) / l.area.width * l.w);
            int y = Mathf.RoundToInt((at.y - l.area.y) / l.area.height * l.h);
            return x < 0 || y < 0 || x >= l.w || y >= l.h ? default : l.px[y * l.w + x];
        }

        static void Stamp(Layer l, Vector2 at, float radius, Channel channel, float amount)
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
                float v = (1f - d) * amount * 255f;
                ref var c = ref px[y * w + x];
                if (channel == Channel.Blood)
                {
                    c.r = (byte)Mathf.Min(255f, c.r + v * 0.6f);              // drops add up into pools
                    if (v > 40f) c.b = 255;                                     // fresh
                }
                else if (v > c.g) c.g = (byte)Mathf.Min(255f, v);
            }
            l.dirty = true;
        }

        void Update()
        {
            float now = Time.time;
            for (int i = blooms.Count - 1; i >= 0; i--)
            {
                var b = blooms[i];
                float t = Mathf.Clamp01((now - b.start) / b.duration);
                float r = b.radius * (1f - (1f - t) * (1f - t));              // ease-out spread
                Stamp(walls, b.at, r, Channel.Wash, b.level);                   // floors keep only blood: snow stays white
                if (t >= 1f) blooms.RemoveAt(i);
            }
            for (int i = drips.Count - 1; i >= 0; i--)
            {
                var d = drips[i];
                float t = Mathf.Clamp01((now - d.start) / d.duration);
                float run = d.length * (1f - (1f - t) * (1f - t) * (1f - t)); // fast, then slows as it thins
                Stamp(walls, d.at + Vector3.down * run, Mathf.Lerp(d.width, d.width * 0.5f, t), Channel.Blood, 1f);
                if (t >= 1f) drips.RemoveAt(i);
            }
            for (int i = pools.Count - 1; i >= 0; i--)
            {
                var p = pools[i];
                float t = Mathf.Clamp01((now - p.start) / p.duration);
                if (p.follow != null)
                    Stamp(floors, new Vector2(p.follow.position.x, p.follow.position.z),
                        p.radius * Mathf.Sqrt(t), Channel.Blood, 0.5f);
                if (t >= 1f || p.follow == null) pools.RemoveAt(i);
            }
            if (Application.isPlaying && now >= nextDry) { nextDry = now + 0.5f; Dry(0.5f); }
            Upload();
        }

        void Dry(float seconds)
        {
            int step = Mathf.Max(1, Mathf.RoundToInt(255f * seconds / dryingSeconds));
            foreach (var l in new[] { walls, floors })
            {
                var px = l.px;
                for (int i = 0; i < px.Length; i++)
                    if (px[i].b > 0) { px[i].b = (byte)Mathf.Max(0, px[i].b - step); l.dirty = true; }
            }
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
