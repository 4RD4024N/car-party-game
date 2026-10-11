using Unity.Netcode;
using UnityEngine;

namespace CarParty.Networking
{
    /// <summary>
    /// Creates the persistent NetworkRoot (NetworkManager, transports, Steam, sessions) once.
    /// NetworkManager always moves itself to DontDestroyOnLoad, so scenes must not contain one directly.
    /// </summary>
    [DefaultExecutionOrder(-2000)]
    public class NetworkBootstrapper : MonoBehaviour
    {
        [SerializeField] GameObject networkRootPrefab;

        void Awake()
        {
            if (NetworkManager.Singleton == null) Instantiate(networkRootPrefab).name = networkRootPrefab.name;
        }
    }
}
