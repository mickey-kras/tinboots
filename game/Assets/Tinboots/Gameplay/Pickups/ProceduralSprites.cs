using UnityEngine;

namespace Tinboots.Gameplay.Pickups
{
    /// <summary>
    /// Inked placeholder drawings for the supply drop, made in code until the artist's versions
    /// exist: a crate, a striped parachute canopy, an ammo box and a plane. Each is drawn once.
    /// </summary>
    public static class ProceduralSprites
    {
        const float Ppu = 100f;
        static readonly Color32 Ink = new Color32(30, 24, 20, 255);
        static Sprite crate, canopy, ammo, plane;

        public static Sprite Crate => crate ??= Draw(90, 70, (x, y, w, h) =>
        {
            if (Edge(x, y, w, h, 4))
                return Ink;
            bool strap = x > w * 0.42f && x < w * 0.58f || y > h * 0.42f && y < h * 0.58f;
            return strap ? new Color32(120, 82, 46, 255) : new Color32(176, 126, 70, 255);
        });

        public static Sprite Canopy => canopy ??= Draw(190, 80, (x, y, w, h) =>
        {
            // A half-ellipse with red and cream gores.
            float nx = (x + 0.5f) / w * 2f - 1f;
            float ny = (y + 0.5f) / h;
            float d = nx * nx + ny * ny;
            if (d > 1f || ny < 0.18f + 0.0f * nx)
                return default;
            if (d > 0.9f || ny < 0.24f)
                return Ink;
            int gore = Mathf.FloorToInt((nx + 1f) * 3.5f);
            return gore % 2 == 0 ? new Color32(212, 70, 52, 255) : new Color32(244, 228, 196, 255);
        });

        public static Sprite AmmoBox => ammo ??= Draw(34, 24, (x, y, w, h) =>
            Edge(x, y, w, h, 3) ? Ink : y > h * 0.55f ? new Color32(214, 172, 62, 255) : new Color32(96, 112, 70, 255));

        public static Sprite Plane => plane ??= Draw(260, 84, (x, y, w, h) =>
        {
            float u = (x + 0.5f) / w, v = (y + 0.5f) / h;
            bool body = Mathf.Abs(v - 0.5f) < 0.16f * Mathf.Sin(Mathf.Clamp01(u) * Mathf.PI * 0.9f + 0.2f) + 0.04f && u > 0.05f && u < 0.95f;
            bool wing = u > 0.35f && u < 0.62f && v > 0.5f - 0.38f * (1f - Mathf.Abs(u - 0.48f) * 4f) && v < 0.52f;
            bool tail = u < 0.2f && v > 0.5f && v < 0.5f + 0.4f * (0.2f - u) / 0.2f + 0.1f;
            bool prop = u > 0.93f && Mathf.Abs(v - 0.5f) < 0.3f;
            if (!(body || wing || tail || prop))
                return default;
            bool rim = !Inside(x - 3, y, w, h, u, v) || !Inside(x + 3, y, w, h, u, v);
            return rim ? Ink : new Color32(150, 160, 170, 255);
        });

        static bool Inside(int x, int y, int w, int h, float u, float v) => x >= 0 && x < w;

        static bool Edge(int x, int y, int w, int h, int thickness) =>
            x < thickness || y < thickness || x >= w - thickness || y >= h - thickness;

        static Sprite Draw(int width, int height, System.Func<int, int, int, int, Color32> paint)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
            };
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                    texture.SetPixel(x, y, paint(x, y, width, height));
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), Ppu);
        }
    }
}
