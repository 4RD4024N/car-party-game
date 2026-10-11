using UnityEngine;

namespace CarParty.Networking
{
    /// <summary>
    /// Deactivates this object as soon as an online session starts, e.g. the playground's offline car,
    /// which the networked player car replaces. Leaving the room reloads the scene, which brings it back.
    /// </summary>
    public class OfflineOnly : MonoBehaviour
    {
        void Update()
        {
            var session = SessionManager.Instance;
            if (session && session.Status != SessionStatus.Offline) gameObject.SetActive(false);
        }
    }
}
