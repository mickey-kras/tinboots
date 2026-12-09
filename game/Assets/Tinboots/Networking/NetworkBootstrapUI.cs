using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

namespace Tinboots.Networking
{
    /// <summary>
    /// Bare-bones host and join panel for playing an arena scene directly, without the menu.
    /// A host listens on every network interface; a client connects to the address typed in.
    /// Hidden during a match started from the lobby.
    /// </summary>
    public sealed class NetworkBootstrapUI : MonoBehaviour
    {
        [SerializeField] string address = "127.0.0.1";
        [SerializeField] ushort port = 7777;

        NetworkManager manager;

        void OnGUI()
        {
            manager = NetworkManager.Singleton;
            if (manager == null || MatchSession.Instance != null)
                return;
            GUILayout.BeginArea(new Rect(10, 10, 260, 140), GUI.skin.box);
            if (!manager.IsListening)
            {
                GUILayout.Label("Tinboots sandbox");
                GUILayout.BeginHorizontal();
                GUILayout.Label("Address", GUILayout.Width(60));
                address = GUILayout.TextField(address);
                GUILayout.EndHorizontal();
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Host"))
                    StartHost();
                if (GUILayout.Button("Join"))
                    StartClient();
                GUILayout.EndHorizontal();
            }
            else
            {
                string role = manager.IsHost ? "Host" : manager.IsServer ? "Server" : "Client";
                GUILayout.Label($"{role} · {manager.ConnectedClientsIds.Count} connected");
                if (GUILayout.Button("Disconnect"))
                    manager.Shutdown();
            }
            GUILayout.EndArea();
        }

        void StartHost()
        {
            Transport.SetConnectionData("127.0.0.1", port, "0.0.0.0");
            manager.StartHost();
        }

        void StartClient()
        {
            Transport.SetConnectionData(address, port);
            manager.StartClient();
        }

        UnityTransport Transport => (UnityTransport)manager.NetworkConfig.NetworkTransport;
    }
}
