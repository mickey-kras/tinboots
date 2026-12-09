using System;
using System.Collections.Generic;
using Tinboots.Gameplay.Miner;
using Tinboots.Networking;
using Unity.Netcode;
using UnityEngine;

namespace Tinboots.Gameplay.Match
{
    /// <summary>
    /// Runs a match in the arena. The server spawns a miner for every player, including ones who
    /// join late, and watches the limits from match setup. The first limit reached ends the
    /// match. If time runs out on a tie for first, play goes on until someone takes the lead.
    /// Then everyone sees the results, and the server takes them back to the lobby.
    /// </summary>
    public sealed class MatchDirector : NetworkBehaviour
    {
        public const string LobbyScene = "MainMenu";

        [SerializeField] GameObject minerPrefab;
        [SerializeField] float resultsSeconds = 10f;

        /// <summary>Server clock time when the match ends; 0 when there's no time limit.</summary>
        readonly NetworkVariable<double> endsAt = new NetworkVariable<double>();
        readonly NetworkVariable<bool> over = new NetworkVariable<bool>();

        double returnAt;
        bool spawning;
        float spawnFallbackAt;

        public static MatchDirector Instance { get; private set; }

        /// <summary>Raised on every machine when the match ends.</summary>
        public static event Action Ended;

        public bool Over => over.Value;

        /// <summary>Seconds left, or -1 with no time limit. 0 in sudden death.</summary>
        public float SecondsLeft => endsAt.Value <= 0 ? -1f
            : Mathf.Max(0f, (float)(endsAt.Value - NetworkManager.ServerTime.Time));

        public override void OnNetworkSpawn()
        {
            Instance = this;
            over.OnValueChanged += (_, isOver) => { if (isOver) Ended?.Invoke(); };
            if (!IsServer)
                return;
            var settings = MatchSession.Instance != null ? MatchSession.Instance.Settings.Value : MatchSettings.Default;
            if (MatchSession.Instance == null)
                settings.TimeLimit = 0; // A sandbox session plays on until stopped.
            endsAt.Value = settings.TimeLimit > 0 ? NetworkManager.ServerTime.Time + settings.TimeLimit * 60.0 : 0;
            NetworkManager.OnClientConnectedCallback += SpawnMiner;
            if (MatchSession.Instance == null)
            {
                // Played directly from the arena scene: nobody is still loading.
                SpawnAll();
                return;
            }
            // Arrived from the lobby: wait until every client has loaded the arena, or a miner
            // spawned now would land in a client's old scene and vanish with it.
            NetworkManager.SceneManager.OnLoadEventCompleted += OnArenaLoaded;
            spawnFallbackAt = Time.time + 15f;
        }

        void OnArenaLoaded(string sceneName, UnityEngine.SceneManagement.LoadSceneMode mode, List<ulong> done, List<ulong> timedOut)
        {
            NetworkManager.SceneManager.OnLoadEventCompleted -= OnArenaLoaded;
            SpawnAll();
        }

        void SpawnAll()
        {
            if (spawning)
                return;
            spawning = true;
            foreach (ulong id in NetworkManager.ConnectedClientsIds)
                SpawnMiner(id);
        }

        public override void OnNetworkDespawn()
        {
            if (IsServer && NetworkManager != null)
            {
                NetworkManager.OnClientConnectedCallback -= SpawnMiner;
                if (NetworkManager.SceneManager != null)
                    NetworkManager.SceneManager.OnLoadEventCompleted -= OnArenaLoaded;
            }
            if (Instance == this)
                Instance = null;
        }

        void SpawnMiner(ulong clientId)
        {
            if (!spawning || minerPrefab == null || NetworkManager.SpawnManager.GetPlayerNetworkObject(clientId) != null)
                return;
            var miner = Instantiate(minerPrefab);
            miner.GetComponent<NetworkObject>().SpawnAsPlayerObject(clientId, destroyWithScene: true);
        }

        void Update()
        {
            if (!IsSpawned || !IsServer)
                return;
            if (!spawning && Time.time >= spawnFallbackAt)
                SpawnAll();
            if (over.Value)
            {
                if (NetworkManager.ServerTime.Time >= returnAt)
                    ReturnToLobby();
                return;
            }
            if (ShouldEnd())
            {
                over.Value = true;
                returnAt = NetworkManager.ServerTime.Time + resultsSeconds;
            }
        }

        bool ShouldEnd()
        {
            var session = MatchSession.Instance;
            if (session == null)
                return false;
            var settings = session.Settings.Value;
            var standings = Standings();
            if (standings.Count == 0)
                return false;
            if (settings.FragLimit > 0 && standings[0].Score >= settings.FragLimit)
                return true;
            bool timeUp = endsAt.Value > 0 && NetworkManager.ServerTime.Time >= endsAt.Value;
            bool tied = standings.Count > 1 && standings[0].Score == standings[1].Score;
            return timeUp && !tied;
        }

        public struct Standing
        {
            public string Name;
            public Team Team;
            public int Score;
        }

        /// <summary>Teams in team play, players otherwise, best first.</summary>
        public static List<Standing> Standings()
        {
            var list = new List<Standing>();
            var session = MatchSession.Instance;
            bool teams = session != null && session.IsTeamMode;
            var miners = FindObjectsByType<MinerHealth>();
            if (teams)
            {
                int red = 0, blue = 0;
                foreach (var m in miners)
                {
                    var team = TeamOf(m.OwnerClientId);
                    if (team == Team.Red) red += m.Frags;
                    if (team == Team.Blue) blue += m.Frags;
                }
                list.Add(new Standing { Name = "Red", Team = Team.Red, Score = red });
                list.Add(new Standing { Name = "Blue", Team = Team.Blue, Score = blue });
            }
            else
            {
                foreach (var m in miners)
                    list.Add(new Standing { Name = m.DisplayName, Team = Team.None, Score = m.Frags });
            }
            list.Sort((a, b) => b.Score.CompareTo(a.Score));
            return list;
        }

        public static Team TeamOf(ulong clientId) =>
            MatchSession.Instance != null && MatchSession.Instance.TryGet(clientId, out var e) ? e.Team : Team.None;

        void ReturnToLobby()
        {
            if (MatchSession.Instance == null)
                return;
            MatchSession.Instance.ResetReady();
            NetworkManager.SceneManager.LoadScene(LobbyScene, UnityEngine.SceneManagement.LoadSceneMode.Single);
        }
    }
}
