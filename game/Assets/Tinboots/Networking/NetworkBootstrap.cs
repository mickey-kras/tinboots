using Unity.Netcode;
using UnityEngine;

namespace Tinboots.Networking
{
    /// <summary>
    /// Makes sure exactly one NetworkManager exists. Every scene carries one of these; the first
    /// creates the manager from its prefab, and it then lives across scene changes. Scenes never
    /// contain a NetworkManager themselves, so loading the menu or an arena can't duplicate it.
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public sealed class NetworkBootstrap : MonoBehaviour
    {
        [SerializeField] NetworkManager managerPrefab;

        void Awake()
        {
            if (NetworkManager.Singleton == null && managerPrefab != null)
            {
                var manager = Instantiate(managerPrefab);
                manager.name = managerPrefab.name;
                DontDestroyOnLoad(manager.gameObject);
            }
        }
    }
}
