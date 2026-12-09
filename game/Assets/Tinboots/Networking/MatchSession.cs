using System;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace Tinboots.Networking
{
    public enum MatchMode : byte
    {
        Deathmatch = 0,
        TeamDeathmatch = 1,
    }

    /// <summary>What the host chose in match setup.</summary>
    public struct MatchSettings : INetworkSerializeByMemcpy, IEquatable<MatchSettings>
    {
        public MatchMode Mode;

        /// <summary>Minutes, or 0 for no time limit.</summary>
        public byte TimeLimit;

        /// <summary>Frags to win, or 0 for no frag limit.</summary>
        public byte FragLimit;

        public bool FriendlyFire;
        public byte Map;

        public static MatchSettings Default => new MatchSettings { Mode = MatchMode.Deathmatch, TimeLimit = 10, FragLimit = 25 };

        public bool Equals(MatchSettings o) =>
            Mode == o.Mode && TimeLimit == o.TimeLimit && FragLimit == o.FragLimit && FriendlyFire == o.FriendlyFire && Map == o.Map;
    }

    public enum Team : byte
    {
        None = 0,
        Red = 1,
        Blue = 2,
    }

    /// <summary>One player in the lobby and the match.</summary>
    public struct PlayerEntry : INetworkSerializable, IEquatable<PlayerEntry>
    {
        public ulong ClientId;
        public FixedString32Bytes Name;
        public byte Character;
        public Team Team;
        public bool Ready;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref ClientId);
            serializer.SerializeValue(ref Name);
            serializer.SerializeValue(ref Character);
            serializer.SerializeValue(ref Team);
            serializer.SerializeValue(ref Ready);
        }

        public bool Equals(PlayerEntry o) =>
            ClientId == o.ClientId && Name.Equals(o.Name) && Character == o.Character && Team == o.Team && Ready == o.Ready;
    }

    /// <summary>
    /// The lobby and match state every player shares: who's in, their names, chosen miners,
    /// teams and ready flags, and the host's match settings. The host spawns it when creating a
    /// lobby. It survives scene changes, so picks made in the lobby carry into the arena and
    /// back. The server owns it; players ask for changes through RPCs.
    /// </summary>
    public sealed class MatchSession : NetworkBehaviour
    {
        public const int MaxPlayers = 8;

        public readonly NetworkList<PlayerEntry> Players = new NetworkList<PlayerEntry>();

        public readonly NetworkVariable<MatchSettings> Settings = new NetworkVariable<MatchSettings>(MatchSettings.Default);

        /// <summary>The session in play, on any machine, or null.</summary>
        public static MatchSession Instance { get; private set; }

        /// <summary>Raised on every machine whenever players or settings change.</summary>
        public static event Action Changed;

        public override void OnNetworkSpawn()
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
            Players.OnListChanged += _ => Changed?.Invoke();
            Settings.OnValueChanged += (_, _) => Changed?.Invoke();
            if (IsServer)
            {
                NetworkManager.OnClientConnectedCallback += AddPlayer;
                NetworkManager.OnClientDisconnectCallback += RemovePlayer;
                foreach (ulong id in NetworkManager.ConnectedClientsIds)
                    AddPlayer(id);
            }
            Changed?.Invoke();
        }

        public override void OnNetworkDespawn()
        {
            if (IsServer && NetworkManager != null)
            {
                NetworkManager.OnClientConnectedCallback -= AddPlayer;
                NetworkManager.OnClientDisconnectCallback -= RemovePlayer;
            }
            if (Instance == this)
                Instance = null;
            Changed?.Invoke();
        }

        public bool TryGet(ulong clientId, out PlayerEntry entry)
        {
            for (int i = 0; i < Players.Count; i++)
            {
                if (Players[i].ClientId == clientId)
                {
                    entry = Players[i];
                    return true;
                }
            }
            entry = default;
            return false;
        }

        public string NameOf(ulong clientId) =>
            TryGet(clientId, out var e) && e.Name.Length > 0 ? e.Name.ToString() : $"Player {clientId + 1}";

        public bool IsTeamMode => Settings.Value.Mode == MatchMode.TeamDeathmatch;

        /// <summary>Everyone but the host has said they're ready.</summary>
        public bool AllReady
        {
            get
            {
                for (int i = 0; i < Players.Count; i++)
                    if (!Players[i].Ready && Players[i].ClientId != NetworkManager.ServerClientId)
                        return false;
                return true;
            }
        }

        void AddPlayer(ulong clientId)
        {
            if (TryGet(clientId, out _))
                return;
            int red = 0, blue = 0;
            foreach (var p in Players)
            {
                if (p.Team == Team.Red) red++;
                if (p.Team == Team.Blue) blue++;
            }
            Players.Add(new PlayerEntry
            {
                ClientId = clientId,
                Character = (byte)(Players.Count % 6),
                Team = red <= blue ? Team.Red : Team.Blue,
            });
        }

        void RemovePlayer(ulong clientId)
        {
            for (int i = Players.Count - 1; i >= 0; i--)
                if (Players[i].ClientId == clientId)
                    Players.RemoveAt(i);
        }

        void ChangePlayer(ulong clientId, Func<PlayerEntry, PlayerEntry> change)
        {
            for (int i = 0; i < Players.Count; i++)
            {
                if (Players[i].ClientId != clientId)
                    continue;
                Players[i] = change(Players[i]);
                return;
            }
        }

        [Rpc(SendTo.Server)]
        public void SetProfileRpc(FixedString32Bytes name, byte character, RpcParams rpc = default) =>
            ChangePlayer(rpc.Receive.SenderClientId, e => { e.Name = name; e.Character = character; return e; });

        [Rpc(SendTo.Server)]
        public void PickCharacterRpc(byte character, RpcParams rpc = default) =>
            ChangePlayer(rpc.Receive.SenderClientId, e => { e.Character = character; return e; });

        [Rpc(SendTo.Server)]
        public void PickTeamRpc(Team team, RpcParams rpc = default) =>
            ChangePlayer(rpc.Receive.SenderClientId, e => { e.Team = team; return e; });

        [Rpc(SendTo.Server)]
        public void SetReadyRpc(bool ready, RpcParams rpc = default) =>
            ChangePlayer(rpc.Receive.SenderClientId, e => { e.Ready = ready; return e; });

        /// <summary>Server: clears every ready flag, after a match, before the next one.</summary>
        public void ResetReady()
        {
            for (int i = 0; i < Players.Count; i++)
            {
                var e = Players[i];
                e.Ready = false;
                Players[i] = e;
            }
        }
    }
}
