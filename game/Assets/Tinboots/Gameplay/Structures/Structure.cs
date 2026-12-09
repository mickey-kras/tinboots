using System;
using System.Collections.Generic;
using Tinboots.Gameplay.Miner;
using Tinboots.Gameplay.Terrain;
using Unity.Netcode;
using UnityEngine;

namespace Tinboots.Gameplay.Structures
{
    /// <summary>Where a piece is and whether it has broken away. Standing pieces never change.</summary>
    public struct PieceState : INetworkSerializable, IEquatable<PieceState>
    {
        public bool Loose;
        public Vector2 Position;
        public float Rotation;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref Loose);
            serializer.SerializeValue(ref Position);
            serializer.SerializeValue(ref Rotation);
        }

        public bool Equals(PieceState other) => Loose == other.Loose && Position == other.Position && Rotation.Equals(other.Rotation);
    }

    /// <summary>
    /// A tree or a building made of pieces. The server decides everything: rounds, pick strokes
    /// and blasts wear pieces down, a broken piece drops whatever it held up, ground dug out from
    /// under a piece lets it fall, and loose pieces fall as rigid bodies that crush miners they
    /// land on. Clients hear which pieces are loose and where they are, and follow along.
    /// </summary>
    public sealed class Structure : NetworkBehaviour
    {
        const float SyncSeconds = 1f / 20f;
        const float GroundCheckSeconds = 0.4f;
        const float CrushSpeed = 2.2f;
        const float CrushCooldown = 0.7f;

        [SerializeField] StructurePiece[] pieces;

        readonly NetworkList<PieceState> states = new NetworkList<PieceState>();
        readonly List<(float At, StructurePiece Piece, Vector2 Direction)> delayed = new List<(float, StructurePiece, Vector2)>();
        readonly Dictionary<long, float> crushed = new Dictionary<long, float>();
        readonly Collider2D[] overlaps = new Collider2D[8];
        TerrainNetwork terrain;
        float nextSync;
        float nextGround;
        ulong instigator = ulong.MaxValue;

        public static readonly List<Structure> All = new List<Structure>();

        public IReadOnlyList<StructurePiece> Pieces => pieces;

        void Awake()
        {
            GameLayers.ConfigureStructureCollisions();
            for (int i = 0; i < pieces.Length; i++)
            {
                pieces[i].Owner = this;
                pieces[i].Index = i;
                pieces[i].Stand();
            }
        }

        public override void OnNetworkSpawn()
        {
            All.Add(this);
            terrain = FindAnyObjectByType<TerrainNetwork>();
            if (IsServer)
            {
                foreach (var piece in pieces)
                    states.Add(new PieceState { Position = piece.transform.position });
                return;
            }
            states.OnListChanged += _ => ApplyStates();
            ApplyStates();
        }

        public override void OnNetworkDespawn() => All.Remove(this);

        // ----- Clients -----

        void ApplyStates()
        {
            for (int i = 0; i < pieces.Length && i < states.Count; i++)
            {
                PieceState state = states[i];
                if (!state.Loose)
                    continue;
                var piece = pieces[i];
                if (!piece.Loose)
                {
                    piece.BreakAway(false);
                    piece.transform.SetPositionAndRotation(state.Position, Quaternion.Euler(0f, 0f, state.Rotation));
                }
                piece.TargetPosition = state.Position;
                piece.TargetRotation = state.Rotation;
            }
        }

        void Update()
        {
            if (!IsSpawned)
                return;
            if (IsServer)
            {
                ServerUpdate();
                return;
            }
            foreach (var piece in pieces)
            {
                if (!piece.Loose)
                    continue;
                float t = 1f - Mathf.Exp(-18f * Time.deltaTime);
                Transform tr = piece.transform;
                tr.position = Vector2.Lerp(tr.position, piece.TargetPosition, t);
                tr.rotation = Quaternion.Euler(0f, 0f, Mathf.LerpAngle(tr.eulerAngles.z, piece.TargetRotation, t));
            }
        }

        // ----- Server -----

        void ServerUpdate()
        {
            for (int i = delayed.Count - 1; i >= 0; i--)
            {
                if (Time.time < delayed[i].At)
                    continue;
                var (_, piece, direction) = delayed[i];
                delayed.RemoveAt(i);
                if (!piece.Loose)
                    Release(piece, direction);
            }

            if (Time.time >= nextGround)
            {
                nextGround = Time.time + GroundCheckSeconds;
                var grid = terrain != null ? terrain.Grid : null;
                foreach (var piece in pieces)
                    if (!piece.Loose && !piece.HasGround(grid))
                        Release(piece, UnityEngine.Random.value < 0.5f ? Vector2.left : Vector2.right);
            }

            if (Time.time >= nextSync)
            {
                nextSync = Time.time + SyncSeconds;
                SyncLoosePieces();
            }
            CrushMiners();
        }

        /// <summary>Server: wears a piece down. Returns whether the piece took the hit.</summary>
        public void Hit(StructurePiece piece, Vector2 point, Vector2 direction, int damage, ulong attacker)
        {
            if (!IsServer)
                return;
            if (piece.Loose)
            {
                if (piece.Body != null)
                    piece.Body.AddForceAtPosition(direction.normalized * Mathf.Min(damage, 80) * 0.15f * Mathf.Sqrt(piece.Mass), point, ForceMode2D.Impulse);
                return;
            }
            instigator = attacker;
            if (piece.Indestructible || damage <= 0)
                return;
            piece.Hp -= damage;
            if (piece.Hp <= 0)
                Release(piece, direction);
        }

        void Release(StructurePiece piece, Vector2 direction)
        {
            if (piece.Loose)
                return;
            piece.BreakAway(true);
            float side = direction.x >= 0f ? 1f : -1f;
            piece.Body.linearVelocity = new Vector2(side * UnityEngine.Random.Range(0.6f, 1.6f), 0.4f);
            piece.Body.angularVelocity = -side * UnityEngine.Random.Range(15f, 40f);
            states[piece.Index] = new PieceState { Loose = true, Position = piece.transform.position, Rotation = piece.transform.eulerAngles.z };
            BrokeRpc(piece.Index, piece.transform.position);

            // Whatever this piece held up comes down a moment later.
            foreach (var other in pieces)
                if (!other.Loose && Array.IndexOf(other.SupportedBy, piece.Id) >= 0)
                    delayed.Add((Time.time + UnityEngine.Random.Range(0.1f, 0.3f), other, direction));
        }

        void SyncLoosePieces()
        {
            foreach (var piece in pieces)
            {
                if (!piece.Loose || piece.Body == null)
                    continue;
                PieceState old = states[piece.Index];
                Vector2 position = piece.Body.position;
                float rotation = piece.Body.rotation;
                if ((old.Position - position).sqrMagnitude < 0.0001f && Mathf.Abs(Mathf.DeltaAngle(old.Rotation, rotation)) < 0.3f)
                    continue;
                states[piece.Index] = new PieceState { Loose = true, Position = position, Rotation = rotation };
            }
        }

        /// <summary>A heavy piece moving fast through a miner hurts them, once in a while.</summary>
        void CrushMiners()
        {
            foreach (var piece in pieces)
            {
                if (!piece.Loose || piece.Body == null || piece.Body.linearVelocity.magnitude < CrushSpeed)
                    continue;
                Bounds bounds = piece.WorldBounds;
                var filter = new ContactFilter2D { useLayerMask = true, layerMask = LayerMask.GetMask(GameLayers.MinerName), useTriggers = true };
                int count = Physics2D.OverlapBox(bounds.center, bounds.size * 0.9f, piece.Body.rotation, filter, overlaps);
                for (int i = 0; i < count; i++)
                {
                    var health = overlaps[i].GetComponent<MinerHealth>();
                    if (health == null)
                        continue;
                    long key = piece.Index * 100000L + (long)health.OwnerClientId;
                    if (crushed.TryGetValue(key, out float last) && Time.time - last < CrushCooldown)
                        continue;
                    crushed[key] = Time.time;
                    int damage = Mathf.Min(200, Mathf.RoundToInt(piece.Mass * piece.Body.linearVelocity.magnitude * 0.3f));
                    ulong credit = instigator != ulong.MaxValue ? instigator : health.OwnerClientId;
                    health.ApplyDamage(damage, credit, overlaps[i].bounds.center, piece.Body.linearVelocity.normalized, false, MinerHealth.NoWeapon);
                }
            }
        }

        /// <summary>An explosion wears down every standing piece it reaches and throws loose ones.</summary>
        public static void Blast(Vector2 centre, float radius, int damage, ulong attacker)
        {
            foreach (var structure in All.ToArray())
            {
                if (structure == null || !structure.IsServer)
                    continue;
                foreach (var piece in structure.pieces)
                {
                    if (piece.Colliders.Length == 0)
                        continue;
                    Vector2 closest = piece.WorldBounds.ClosestPoint(centre);
                    float distance = Vector2.Distance(centre, closest);
                    if (distance > radius)
                        continue;
                    float scale = 1f - distance / radius;
                    Vector2 away = (Vector2)piece.WorldBounds.center - centre;
                    if (away.sqrMagnitude < 1e-4f)
                        away = Vector2.up;
                    if (piece.Loose && piece.Body != null)
                        piece.Body.AddForce(away.normalized * (12f * scale * piece.Mass), ForceMode2D.Impulse);
                    else
                        structure.Hit(piece, closest, away, Mathf.RoundToInt(damage * scale), attacker);
                }
            }
        }

        [Rpc(SendTo.Everyone)]
        void BrokeRpc(int index, Vector2 at)
        {
            var fx = TerrainHitFx.Instance;
            if (fx == null)
                return;
            // Splinters and dust where it let go.
            fx.Burst(at, Vector2.up, new Color(0.62f, 0.4f, 0.22f), 18, 5f, 0.05f, 200f, 0.4f, 0.9f);
            fx.Burst(at, Vector2.up, new Color(0.7f, 0.62f, 0.5f), 8, 2f, 0.18f, 200f, 0.5f, 1.1f);
        }
    }
}
