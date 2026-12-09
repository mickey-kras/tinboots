using Tinboots.Gameplay.Miner;
using Tinboots.Gameplay.Weapons;
using Unity.Netcode;
using UnityEngine;

namespace Tinboots.Gameplay.Pickups
{
    /// <summary>
    /// A box of loose ammunition from a broken supply crate. The server drops it as a rigid body
    /// and gives it to the first miner who touches it: a new gun arrives loaded, a gun already
    /// carried gets spare rounds.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public sealed class AmmoItem : NetworkBehaviour
    {
        const float LifeSeconds = 60f;
        const float PickupRadius = 0.8f;

        readonly NetworkVariable<byte> weapon = new NetworkVariable<byte>();
        float expiresAt;
        float nextCheck;

        void Awake()
        {
            gameObject.layer = GameLayers.Debris;
            var renderer = new GameObject("Box").AddComponent<SpriteRenderer>();
            renderer.transform.SetParent(transform, false);
            renderer.sprite = ProceduralSprites.AmmoBox;
            renderer.sortingOrder = 16;
        }

        /// <summary>Server only: which gun this ammunition is for, and how it was thrown.</summary>
        public void Launch(byte weaponId, Vector2 velocity)
        {
            weapon.Value = weaponId;
            var body = GetComponent<Rigidbody2D>();
            body.linearVelocity = velocity;
            body.angularVelocity = Random.Range(-200f, 200f);
        }

        public override void OnNetworkSpawn() => expiresAt = Time.time + LifeSeconds;

        void Update()
        {
            if (!IsServer || !IsSpawned)
                return;
            if (Time.time > expiresAt)
            {
                NetworkObject.Despawn();
                return;
            }
            if (Time.time < nextCheck)
                return;
            nextCheck = Time.time + 0.1f;
            foreach (var miner in FindObjectsByType<MinerHealth>())
            {
                if (!miner.IsSpawned || miner.Health <= 0 || Vector2.Distance(miner.transform.position, transform.position) > PickupRadius)
                    continue;
                miner.GetComponent<MinerWeapons>().GrantRpc(weapon.Value);
                NetworkObject.Despawn();
                return;
            }
        }
    }
}
