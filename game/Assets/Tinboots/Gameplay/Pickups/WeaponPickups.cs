using System;
using System.Collections.Generic;
using Tinboots.Gameplay.Miner;
using Tinboots.Gameplay.Terrain;
using Tinboots.Gameplay.Weapons;
using Unity.Netcode;
using UnityEngine;

namespace Tinboots.Gameplay.Pickups
{
    /// <summary>One spot on the map where a gun lies, and whether it's there right now.</summary>
    public struct PickupPoint : INetworkSerializable, IEquatable<PickupPoint>
    {
        public Vector2 Position;
        public byte Weapon;
        public bool Active;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref Position);
            serializer.SerializeValue(ref Weapon);
            serializer.SerializeValue(ref Active);
        }

        public bool Equals(PickupPoint other) =>
            Position == other.Position && Weapon == other.Weapon && Active == other.Active;
    }

    /// <summary>
    /// Guns on the ground. The server picks fixed spots once the terrain exists, hands a gun to
    /// the first miner who walks over it, and puts it back after a delay, always the same gun
    /// at the same spot, so players learn where each one is. Everyone draws what the server
    /// says is there.
    /// </summary>
    public sealed class WeaponPickups : NetworkBehaviour
    {
        const float PickupRadius = 0.85f;
        const float RespawnSeconds = 25f;

        /// <summary>The guns on the map, in order across it.</summary>
        static readonly byte[] Layout = { 0, 5, 6, 0, 5, 0, 6, 5, 0, 5 };

        [SerializeField] Texture2D[] icons; // By weapon id.
        [SerializeField] Material spriteMaterial;
        [SerializeField] TerrainNetwork terrain;

        readonly NetworkList<PickupPoint> points = new NetworkList<PickupPoint>();
        readonly List<float> respawnAt = new List<float>();
        readonly List<Transform> visuals = new List<Transform>();
        readonly Dictionary<byte, Sprite> sprites = new Dictionary<byte, Sprite>();
        Sprite glow;
        bool placed;

        public override void OnNetworkSpawn()
        {
            points.OnListChanged += _ => Refresh();
            Refresh();
        }

        public override void OnNetworkDespawn()
        {
            foreach (var visual in visuals)
                if (visual != null)
                    Destroy(visual.gameObject);
            visuals.Clear();
        }

        void Update()
        {
            if (!IsSpawned)
                return;
            if (IsServer)
                ServerUpdate();
            Animate();
        }

        // ----- Server -----

        void ServerUpdate()
        {
            if (!placed)
            {
                if (terrain != null && terrain.Ready)
                    Place(terrain.Grid);
                return;
            }

            var miners = FindObjectsByType<MinerHealth>();
            for (int i = 0; i < points.Count; i++)
            {
                PickupPoint point = points[i];
                if (!point.Active)
                {
                    if (Time.time >= respawnAt[i])
                    {
                        point.Active = true;
                        points[i] = point;
                    }
                    continue;
                }
                foreach (var miner in miners)
                {
                    if (!miner.IsSpawned || miner.Health <= 0 || Vector2.Distance(miner.transform.position, point.Position) > PickupRadius)
                        continue;
                    miner.GetComponent<MinerWeapons>().GrantRpc(point.Weapon);
                    point.Active = false;
                    points[i] = point;
                    respawnAt[i] = Time.time + RespawnSeconds;
                    break;
                }
            }
        }

        /// <summary>Puts one gun on the highest ground at evenly spaced columns across the map.</summary>
        void Place(TerrainGrid grid)
        {
            placed = true;
            points.Clear();
            respawnAt.Clear();
            for (int i = 0; i < Layout.Length; i++)
            {
                int x = Mathf.RoundToInt(Mathf.Lerp(grid.Width * 0.06f, grid.Width * 0.94f, (i + 0.5f) / Layout.Length));
                for (int y = grid.Height - 1; y > 0; y--)
                {
                    if (!grid.IsSolid(x, y))
                        continue;
                    points.Add(new PickupPoint
                    {
                        Position = grid.CellCenter(x, y) + Vector2.up * 0.6f,
                        Weapon = Layout[i],
                        Active = true,
                    });
                    respawnAt.Add(0f);
                    break;
                }
            }
        }

        // ----- Every machine -----

        void Refresh()
        {
            while (visuals.Count < points.Count)
                visuals.Add(BuildVisual(points[visuals.Count]));
            for (int i = 0; i < points.Count; i++)
                visuals[i].gameObject.SetActive(points[i].Active);
        }

        Transform BuildVisual(PickupPoint point)
        {
            var root = new GameObject($"Pickup {WeaponSpec.Get(point.Weapon)?.Name}").transform;
            root.SetParent(transform, false);
            root.position = point.Position;

            var ring = new GameObject("Glow").AddComponent<SpriteRenderer>();
            ring.transform.SetParent(root, false);
            ring.sprite = Glow();
            ring.sharedMaterial = spriteMaterial;
            ring.color = new Color(1f, 0.85f, 0.4f, 0.45f);
            ring.sortingOrder = 14;

            var icon = new GameObject("Icon").AddComponent<SpriteRenderer>();
            icon.transform.SetParent(root, false);
            icon.sprite = IconFor(point.Weapon);
            icon.sharedMaterial = spriteMaterial;
            icon.sortingOrder = 15;
            return root;
        }

        Sprite IconFor(byte weapon)
        {
            if (sprites.TryGetValue(weapon, out var sprite))
                return sprite;
            Texture2D texture = icons != null && weapon < icons.Length ? icons[weapon] : null;
            if (texture == null)
                texture = Texture2D.whiteTexture;
            sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f), Mathf.Max(texture.width, texture.height) / 0.95f);
            sprites[weapon] = sprite;
            return sprite;
        }

        Sprite Glow()
        {
            if (glow != null)
                return glow;
            const int size = 64;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), Vector2.one * (size - 1) * 0.5f) / (size * 0.5f);
                    texture.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(1f - d) * Mathf.Clamp01(1f - d)));
                }
            texture.Apply();
            glow = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size / 1.5f);
            return glow;
        }

        /// <summary>A gentle bob and pulse so a pickup reads from across the map.</summary>
        void Animate()
        {
            for (int i = 0; i < visuals.Count && i < points.Count; i++)
            {
                if (!visuals[i].gameObject.activeSelf)
                    continue;
                float phase = Time.time * 2.2f + i;
                visuals[i].position = points[i].Position + Vector2.up * (Mathf.Sin(phase) * 0.06f);
                visuals[i].GetChild(0).localScale = Vector3.one * (1f + 0.12f * Mathf.Sin(phase * 1.3f));
            }
        }
    }
}
