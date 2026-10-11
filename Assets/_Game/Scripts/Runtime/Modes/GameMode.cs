using System.Collections.Generic;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// Base class for a party mini-game. Runs on the host only: the GameManager calls BeginRound when
    /// the countdown starts, Tick every frame while playing, and EndRound once IsRoundOver is true.
    /// Change what clients see through NetworkPlayer's server API (SetInWorld, Teleport, ...).
    /// </summary>
    public abstract class GameMode : MonoBehaviour
    {
        [SerializeField] protected float roundTimeLimit = 90f;

        public abstract string DisplayName { get; }
        public virtual string Instructions => string.Empty;
        public float TimeRemaining { get; protected set; }
        public abstract bool IsRoundOver { get; }

        protected IReadOnlyList<NetworkPlayer> Players { get; private set; }

        public virtual void BeginRound(IReadOnlyList<NetworkPlayer> players)
        {
            Players = players;
            TimeRemaining = roundTimeLimit;
        }

        public virtual void Tick(float deltaTime)
        {
            TimeRemaining = Mathf.Max(0f, TimeRemaining - deltaTime);
        }

        /// <summary>A player disconnected mid-round.</summary>
        public virtual void OnPlayerLeft(NetworkPlayer player) { }

        /// <summary>Returns the players who earn a point this round (may be empty for a draw).</summary>
        public abstract List<NetworkPlayer> EndRound();
    }
}
