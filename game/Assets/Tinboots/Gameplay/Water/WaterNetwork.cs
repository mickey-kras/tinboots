using System.Collections.Generic;
using Tinboots.Gameplay.Terrain;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace Tinboots.Gameplay.Water
{
    /// <summary>
    /// Server-authoritative water. The server fills the map, steps the simulation and watches
    /// terrain changes, since a dug wall can free a lake. It sends the cells that changed to
    /// every client a few times a second, and the whole picture to anyone who joins. Clients
    /// only store and draw what they're told, so the water level, and who is drowning, is the
    /// same for everyone.
    /// </summary>
    [RequireComponent(typeof(TerrainNetwork))]
    public sealed class WaterNetwork : NetworkBehaviour
    {
        const string Message = "tinboots.water";
        const float StepSeconds = 1f / 30f;
        const float SendSeconds = 1f / 15f;
        const int BatchCells = 3000;

        TerrainNetwork terrain;
        float nextStep;
        float nextSend;
        float nextTint;
        bool generated;
        bool requested;
        readonly List<int> batch = new List<int>();

        public static WaterNetwork Instance { get; private set; }

        public WaterGrid Grid { get; private set; }

        void Awake() => terrain = GetComponent<TerrainNetwork>();

        public override void OnNetworkSpawn()
        {
            Instance = this;
            terrain.OpApplied += OnTerrainChanged;
            if (!IsServer)
                NetworkManager.CustomMessagingManager.RegisterNamedMessageHandler(Message, OnCells);
        }

        public override void OnNetworkDespawn()
        {
            terrain.OpApplied -= OnTerrainChanged;
            if (!IsServer && NetworkManager != null && NetworkManager.CustomMessagingManager != null)
                NetworkManager.CustomMessagingManager.UnregisterNamedMessageHandler(Message);
            Grid = null;
            generated = requested = false;
            if (Instance == this)
                Instance = null;
        }

        void Update()
        {
            if (!IsSpawned || !terrain.Ready)
                return;
            if (Grid == null || Grid.Width != terrain.Grid.Width / WaterGrid.Scale)
            {
                Grid = new WaterGrid(terrain.Grid);
                generated = requested = false;
            }

            if (IsServer)
                ServerUpdate();
            else if (!requested)
            {
                requested = true;
                RequestCellsRpc();
            }

            if (Time.time >= nextTint)
            {
                nextTint = Time.time + 0.2f;
                Grid.StepTint();
            }
        }

        // ----- Server -----

        void ServerUpdate()
        {
            if (!generated)
            {
                generated = true;
                WaterGenerator.Fill(Grid, terrain.Grid, System.Environment.TickCount);
                SendAllTo(null);
                return;
            }

            int steps = 0;
            while (Time.time >= nextStep && steps++ < 3)
            {
                nextStep += StepSeconds;
                Grid.Step(terrain.Grid);
            }
            if (Time.time > nextStep + 0.5f)
                nextStep = Time.time;

            if (Time.time >= nextSend && Grid.ChangedCount > 0)
            {
                nextSend = Time.time + SendSeconds;
                Grid.TakeChanged(batch, BatchCells);
                Send(batch, null);
            }
        }

        /// <summary>A change to the terrain may free water or flood new ground.</summary>
        void OnTerrainChanged(TerrainOp op, List<TerrainImpact> impacts)
        {
            if (!IsServer || Grid == null || !generated)
                return;
            int minX = op.X, maxX = op.X, minY = op.Y, maxY = op.Y;
            int reach = op.Kind == TerrainOpKind.Bullet || op.Kind == TerrainOpKind.Scrape ? 4 : op.Radius + 2;
            foreach (var impact in impacts)
            {
                minX = Mathf.Min(minX, impact.X);
                maxX = Mathf.Max(maxX, impact.X);
                minY = Mathf.Min(minY, impact.Y);
                maxY = Mathf.Max(maxY, impact.Y);
            }
            Grid.Disturb(terrain.Grid, minX - reach, minY - reach, maxX + reach, maxY + reach);
        }

        [Rpc(SendTo.Server)]
        void RequestCellsRpc(RpcParams rpcParams = default)
        {
            if (generated)
                SendAllTo(rpcParams.Receive.SenderClientId);
        }

        /// <summary>Sends every wet cell, to one client or to everyone.</summary>
        void SendAllTo(ulong? client)
        {
            var cells = new List<int>();
            for (int i = 0; i < Grid.Amount.Length; i++)
            {
                if (Grid.Amount[i] == 0)
                    continue;
                cells.Add(i);
                if (cells.Count == BatchCells)
                {
                    Send(cells, client);
                    cells.Clear();
                }
            }
            if (cells.Count > 0)
                Send(cells, client);
        }

        void Send(List<int> cells, ulong? client)
        {
            if (cells.Count == 0)
                return;
            foreach (ulong id in NetworkManager.ConnectedClientsIds)
            {
                if (id == NetworkManager.ServerClientId || (client.HasValue && id != client.Value))
                    continue;
                using var writer = new FastBufferWriter(4 + cells.Count * 5, Allocator.Temp);
                writer.WriteValueSafe(cells.Count);
                foreach (int i in cells)
                {
                    writer.WriteValueSafe(i);
                    writer.WriteValueSafe(Grid.Amount[i]);
                }
                NetworkManager.CustomMessagingManager.SendNamedMessage(Message, id, writer, NetworkDelivery.ReliableFragmentedSequenced);
            }
        }

        // ----- Clients -----

        void OnCells(ulong sender, FastBufferReader reader)
        {
            reader.ReadValueSafe(out int count);
            for (int k = 0; k < count; k++)
            {
                reader.ReadValueSafe(out int index);
                reader.ReadValueSafe(out byte amount);
                if (Grid != null)
                    Grid.SetRemote(index, amount);
            }
        }
    }
}
