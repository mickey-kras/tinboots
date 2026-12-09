using Tinboots.Gameplay.Structures;
using Tinboots.Gameplay.Terrain;
using Tinboots.Gameplay.Weapons;
using Unity.Netcode;
using UnityEngine;

namespace Tinboots.Gameplay.Pickups
{
    /// <summary>
    /// A crate under a parachute. It drifts down on its canopy and lands intact, and players must
    /// break it open. Shoot the canopy and the crate falls and breaks on impact. Break the crate
    /// in the air and loose ammunition spills out for anyone quick enough to catch it. The canopy
    /// and the crate are the pieces of a <see cref="Structure"/>, so rounds and blasts wear them
    /// down like any other structure.
    /// </summary>
    [RequireComponent(typeof(Structure))]
    public sealed class SupplyCrate : NetworkBehaviour
    {
        const float DescentSpeed = 2.1f;
        const int AmmoBoxes = 3;

        static readonly byte[] Guns = { 0, 1, 5, 6 };

        [SerializeField] GameObject ammoPrefab;

        readonly NetworkVariable<bool> opened = new NetworkVariable<bool>();
        Structure structure;
        StructurePiece canopy;
        StructurePiece crate;
        TerrainNetwork terrain;
        bool landed;
        float looseSince = -1f;
        float removeAt;

        void Awake()
        {
            structure = GetComponent<Structure>();
            canopy = structure.Pieces[0];
            crate = structure.Pieces[1];
            AddSprite(canopy, ProceduralSprites.Canopy, 17);
            AddSprite(crate, ProceduralSprites.Crate, 16);
        }

        static void AddSprite(StructurePiece piece, Sprite sprite, int order)
        {
            var renderer = new GameObject("Drawing").AddComponent<SpriteRenderer>();
            renderer.transform.SetParent(piece.transform, false);
            renderer.sprite = sprite;
            renderer.sortingOrder = order;
        }

        public override void OnNetworkSpawn()
        {
            terrain = FindAnyObjectByType<TerrainNetwork>();
            opened.OnValueChanged += (_, isOpen) => { if (isOpen) ShowOpen(); };
            if (opened.Value)
                ShowOpen();
            if (IsServer)
                removeAt = Time.time + 150f;
        }

        void Update()
        {
            if (!IsServer || !IsSpawned || opened.Value)
                return;
            if (Time.time > removeAt)
            {
                NetworkObject.Despawn();
                return;
            }

            if (crate.Loose)
            {
                if (looseSince < 0f)
                    looseSince = Time.time;
                bool broken = crate.Hp <= 0;
                bool landedHard = Time.time - looseSince > 0.4f && crate.Body != null && crate.Body.IsTouchingLayers(GameLayers.TerrainMask);
                if (broken || landedHard)
                    Open();
                return;
            }

            if (canopy.Loose || landed)
                return;
            // Drifts down with a gentle sway until it touches the ground.
            float sway = Mathf.Sin(Time.time * 1.4f) * 0.35f;
            transform.position += new Vector3(sway, -DescentSpeed, 0f) * Time.deltaTime;
            var grid = terrain != null ? terrain.Grid : null;
            if (grid != null)
            {
                Vector2Int cell = grid.WorldToCell((Vector2)crate.transform.position + Vector2.down * 0.4f);
                landed = grid.IsSolid(cell.x, cell.y);
            }
        }

        void Open()
        {
            opened.Value = true;
            Vector2 at = crate.transform.position;
            if (ammoPrefab != null)
                for (int i = 0; i < AmmoBoxes; i++)
                {
                    var item = Instantiate(ammoPrefab, at + Vector2.up * 0.3f, Quaternion.identity);
                    item.GetComponent<NetworkObject>().Spawn(true);
                    var velocity = new Vector2(Random.Range(-2.5f, 2.5f), Random.Range(2f, 5f));
                    item.GetComponent<AmmoItem>().Launch(Guns[Random.Range(0, Guns.Length)], velocity);
                }
            removeAt = Time.time + 8f;
            OpenedRpc(at);
        }

        [Rpc(SendTo.Everyone)]
        void OpenedRpc(Vector2 at)
        {
            var fx = TerrainHitFx.Instance;
            if (fx == null)
                return;
            fx.Burst(at, Vector2.up, new Color(0.7f, 0.5f, 0.28f), 22, 5f, 0.06f, 360f, 0.4f, 0.9f);
            fx.Burst(at, Vector2.up, new Color(0.8f, 0.75f, 0.68f), 8, 2f, 0.2f, 360f, 0.5f, 1.1f);
        }

        /// <summary>A broken crate disappears; the canopy is left to fall.</summary>
        void ShowOpen()
        {
            foreach (var renderer in crate.GetComponentsInChildren<SpriteRenderer>())
                renderer.enabled = false;
            foreach (var collider in crate.Colliders)
                collider.enabled = false;
        }
    }
}
