using UnityEngine;

namespace CarParty.Networking
{
    /// <summary>Deactivates itself when an online session starts (e.g. the playground's offline car); leaving the room reloads the scene.</summary>
    public class OfflineOnly : MonoBehaviour
    {
        void Update()
        {
            var session = SessionManager.Instance;
            if (session && session.Status != SessionStatus.Offline) gameObject.SetActive(false);
        }
    }
}
