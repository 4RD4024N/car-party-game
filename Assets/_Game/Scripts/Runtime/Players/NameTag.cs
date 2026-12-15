using CarParty.Core;
using UnityEngine;

namespace CarParty.Players
{
    /// <summary>Name plate over a player's car, drawn by GameUI; shrinks with distance, hidden on your own car and in anonymous modes</summary>
    [RequireComponent(typeof(NetworkPlayer))]
    public class NameTag : MonoBehaviour
    {
        [SerializeField] float height = 2.3f;

        /// <summary>Metres from the camera past which no plate shows.</summary>
        public const float MaxDistance = 110f;

        NetworkPlayer player;

        void Awake() => player = GetComponent<NetworkPlayer>();

        public Vector3 Anchor => transform.position + Vector3.up * height;

        /// <summary>Another player's car in the world (bots too), in a mode that shows names.</summary>
        public bool Visible
        {
            get
            {
                var gm = GameManager.Instance;
                bool modeHides = gm && gm.IsSpawned && gm.State is GameState.Countdown or GameState.Playing && gm.Mode && !gm.Mode.ShowNameTags;
                return player && player.IsSpawned && player != NetworkPlayer.Local && player.IsInWorld && !modeHides;
            }
        }
    }
}
