using CarParty.Core;
using UnityEngine;

namespace CarParty.Players
{
    /// <summary>
    /// Whether the player's name plate (name, the mode's badge, ready in the room) shows over their car, and where.
    /// The plate itself is drawn by the UI (GameUI's world labels): smaller the further the car, gone past
    /// <see cref="MaxDistance"/>, never over this machine's own car, and hidden in the modes that hide who is who.
    /// </summary>
    [RequireComponent(typeof(NetworkPlayer))]
    public class NameTag : MonoBehaviour
    {
        [SerializeField] float height = 2.3f;

        /// <summary>Metres from the camera past which no plate shows.</summary>
        public const float MaxDistance = 110f;

        NetworkPlayer player;

        void Awake() => player = GetComponent<NetworkPlayer>();

        /// <summary>Where the plate's foot is, in the world.</summary>
        public Vector3 Anchor => transform.position + Vector3.up * height;

        /// <summary>The plate is up: another player's car in the world, in a mode that shows names.</summary>
        public bool Visible
        {
            get
            {
                var gm = GameManager.Instance;
                bool modeHides = gm && gm.IsSpawned && gm.State is GameState.Countdown or GameState.Playing && gm.Mode && !gm.Mode.ShowNameTags;
                return player && player.IsSpawned && player != NetworkPlayer.Local && player.IsInWorld && !modeHides; // bots too
            }
        }
    }
}
