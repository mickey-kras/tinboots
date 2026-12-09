using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace Tinboots.Gameplay.Terrain
{
    /// <summary>
    /// Server-authoritative terrain. The server generates the map and owns every change.
    /// Clients ask for changes, the server applies them, numbers them and sends each one to
    /// every client, and clients apply them in order. A joining client first receives a full
    /// snapshot. If a client misses a change, it asks for a fresh snapshot.
    /// </summary>
    [RequireComponent(typeof(TerrainView))]
    public sealed class TerrainNetwork : NetworkBehaviour
    {
        const string SnapshotMessage = "tinboots.terrain.snapshot";
        const int SnapshotPieceSize = 32 * 1024;
        const int MaxRadius = 64;
        const int MaxPower = 100000;

        [SerializeField] int widthUnits = 128;
        [SerializeField] int heightUnits = 64;

        [Tooltip("0 picks a new map every time the host starts.")]
        [SerializeField] int seed;

        TerrainView view;
        uint appliedSeq;
        bool awaitingSnapshot;
        byte[] incoming;
        int incomingReceived;
        readonly List<TerrainOp> pending = new List<TerrainOp>();
        readonly List<TerrainImpact> impacts = new List<TerrainImpact>();

        public TerrainGrid Grid { get; private set; }

        public bool Ready => Grid != null && !awaitingSnapshot;

        /// <summary>Raised on every machine after a change is applied, with where bullets hit.</summary>
        public event Action<TerrainOp, List<TerrainImpact>> OpApplied;

        void Awake() => view = GetComponent<TerrainView>();

        public override void OnNetworkSpawn()
        {
            if (IsServer)
            {
                int mapSeed = seed != 0 ? seed : Environment.TickCount;
                SetGrid(TerrainGenerator.Generate(mapSeed, widthUnits, heightUnits), 0);
                return;
            }

            NetworkManager.CustomMessagingManager.RegisterNamedMessageHandler(SnapshotMessage, OnSnapshotPiece);
            awaitingSnapshot = true;
            RequestSnapshotRpc();
        }

        public override void OnNetworkDespawn()
        {
            if (!IsServer && NetworkManager != null && NetworkManager.CustomMessagingManager != null)
                NetworkManager.CustomMessagingManager.UnregisterNamedMessageHandler(SnapshotMessage);
            pending.Clear();
            incoming = null;
            awaitingSnapshot = false;
            SetGrid(null, 0);
        }

        /// <summary>Asks for a terrain change. The server decides; every machine then applies it.</summary>
        public void Request(TerrainOp op)
        {
            if (!IsSpawned)
                return;
            if (IsServer)
                ApplyAuthoritative(op);
            else
                RequestOpRpc(op);
        }

        /// <summary>
        /// Server only: applies a change now and copies out where a bullet entered, exited or
        /// stopped, so server-side ballistics can carry on.
        /// </summary>
        public bool ApplyOnServer(TerrainOp op, List<TerrainImpact> results)
        {
            results.Clear();
            if (!IsServer || !ApplyAuthoritative(op))
                return false;
            results.AddRange(impacts);
            return true;
        }

        [Rpc(SendTo.Server)]
        void RequestOpRpc(TerrainOp op) => ApplyAuthoritative(op);

        [Rpc(SendTo.Server)]
        void RequestSnapshotRpc(RpcParams rpcParams = default) => SendSnapshot(rpcParams.Receive.SenderClientId);

        [Rpc(SendTo.NotServer)]
        void BroadcastOpRpc(TerrainOp op)
        {
            if (awaitingSnapshot || Grid == null)
            {
                pending.Add(op);
                return;
            }
            if (op.Seq <= appliedSeq)
                return;
            if (op.Seq != appliedSeq + 1)
            {
                Resync(op);
                return;
            }
            ApplyLocal(op);
        }

        bool ApplyAuthoritative(TerrainOp op)
        {
            if (Grid == null || !Sanitize(ref op))
                return false;
            op.Seq = appliedSeq + 1;
            ApplyLocal(op);
            BroadcastOpRpc(op);
            return true;
        }

        void ApplyLocal(in TerrainOp op)
        {
            impacts.Clear();
            TerrainSimulation.Apply(Grid, op, impacts);
            appliedSeq = op.Seq;
            OpApplied?.Invoke(op, impacts);
        }

        void Resync(TerrainOp held)
        {
            awaitingSnapshot = true;
            pending.Clear();
            pending.Add(held);
            RequestSnapshotRpc();
        }

        void SendSnapshot(ulong clientId)
        {
            if (Grid == null)
                return;
            byte[] data = TerrainSnapshot.Encode(Grid, appliedSeq);
            for (int offset = 0; offset < data.Length; offset += SnapshotPieceSize)
            {
                int length = Math.Min(SnapshotPieceSize, data.Length - offset);
                using var writer = new FastBufferWriter(length + 16, Allocator.Temp);
                writer.WriteValueSafe(data.Length);
                writer.WriteValueSafe(offset);
                writer.WriteValueSafe(length);
                writer.WriteBytesSafe(data, length, offset);
                NetworkManager.CustomMessagingManager.SendNamedMessage(
                    SnapshotMessage, clientId, writer, NetworkDelivery.ReliableFragmentedSequenced);
            }
        }

        void OnSnapshotPiece(ulong senderId, FastBufferReader reader)
        {
            reader.ReadValueSafe(out int total);
            reader.ReadValueSafe(out int offset);
            reader.ReadValueSafe(out int length);
            if (incoming == null || incoming.Length != total || offset == 0)
            {
                incoming = new byte[total];
                incomingReceived = 0;
            }
            reader.ReadBytesSafe(ref incoming, length, offset);
            incomingReceived += length;
            if (incomingReceived < total)
                return;

            TerrainGrid grid = TerrainSnapshot.Decode(incoming, out uint seq);
            incoming = null;
            awaitingSnapshot = false;
            SetGrid(grid, seq);
            FlushPending();
        }

        void FlushPending()
        {
            pending.Sort((a, b) => a.Seq.CompareTo(b.Seq));
            var queued = pending.ToArray();
            pending.Clear();
            for (int i = 0; i < queued.Length; i++)
            {
                if (queued[i].Seq <= appliedSeq)
                    continue;
                if (queued[i].Seq != appliedSeq + 1)
                {
                    awaitingSnapshot = true;
                    for (int j = i; j < queued.Length; j++)
                        pending.Add(queued[j]);
                    RequestSnapshotRpc();
                    return;
                }
                ApplyLocal(queued[i]);
            }
        }

        void SetGrid(TerrainGrid grid, uint seq)
        {
            Grid = grid;
            appliedSeq = seq;
            view.Bind(grid);
        }

        static bool Sanitize(ref TerrainOp op)
        {
            if (op.Kind < TerrainOpKind.Bullet || op.Kind > TerrainOpKind.Scrape)
                return false;
            op.Radius = Mathf.Clamp(op.Radius, 0, MaxRadius);
            op.Power = Mathf.Clamp(op.Power, 0, MaxPower);
            if (op.Kind == TerrainOpKind.Bullet || op.Kind == TerrainOpKind.Scrape)
            {
                long lengthSq = (long)op.DirX * op.DirX + (long)op.DirY * op.DirY;
                if (lengthSq == 0)
                    return false;
                // Renormalise so a client can't send a long step that skips cells.
                float length = Mathf.Sqrt(lengthSq);
                op.DirX = Mathf.RoundToInt(op.DirX / length * TerrainSimulation.FixedOne);
                op.DirY = Mathf.RoundToInt(op.DirY / length * TerrainSimulation.FixedOne);
            }
            return true;
        }
    }
}
