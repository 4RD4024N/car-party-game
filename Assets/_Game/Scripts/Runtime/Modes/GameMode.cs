using System;
using System.Collections.Generic;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// Base class for a party mini-game. Rules run on the host only: the GameManager calls BeginRound when
    /// the countdown starts, Tick every frame while playing, and EndRound once IsRoundOver is true.
    /// Change what clients see through NetworkPlayer's server API (SetInWorld, Teleport, SetBadge,
    /// SetModeValue, ...) and <see cref="Status"/>, which the GameManager replicates for the HUD.
    /// Client-side presentation can read <see cref="DescribeForPlayer"/> and the replicated player state.
    /// </summary>
    public abstract class GameMode : MonoBehaviour
    {
        [SerializeField] protected float roundTimeLimit = 90f;
        [Tooltip("Round start positions, indexed by player slot.")]
        [SerializeField] protected Transform[] spawnPoints = Array.Empty<Transform>();

        public abstract string DisplayName { get; }
        public virtual string Instructions => string.Empty;
        public float TimeRemaining { get; protected set; }
        public abstract bool IsRoundOver { get; }

        /// <summary>Host: one line of live round info for everyone's HUD (leader, timer, score...).</summary>
        public virtual string Status => string.Empty;

        protected IReadOnlyList<NetworkPlayer> Players { get; private set; }

        public Pose GetSpawnPose(int slot)
        {
            if (spawnPoints.Length == 0) return new Pose(transform.position + Vector3.up * 2f, Quaternion.identity);
            var spawn = spawnPoints[Mathf.Abs(slot) % spawnPoints.Length];
            return new Pose(spawn.position, spawn.rotation);
        }

        public virtual void BeginRound(IReadOnlyList<NetworkPlayer> players)
        {
            Players = players;
            TimeRemaining = roundTimeLimit;
        }

        /// <summary>Host: the countdown is over and everyone's input was just enabled (hold some back here).</summary>
        public virtual void OnPlayingStarted() { }

        public virtual void Tick(float deltaTime)
        {
            TimeRemaining = Mathf.Max(0f, TimeRemaining - deltaTime);
        }

        /// <summary>A player disconnected mid-round.</summary>
        public virtual void OnPlayerLeft(NetworkPlayer player) { }

        /// <summary>Host: the player asked to be put back on track (reset key). Ignored by default.</summary>
        public virtual void OnRespawnRequested(NetworkPlayer player) { }

        /// <summary>Returns the players who earn a point this round (may be empty for a draw).</summary>
        public abstract List<NetworkPlayer> EndRound();

        /// <summary>Any machine: personal progress line for the HUD (e.g. lap and checkpoint), from replicated state.</summary>
        public virtual string DescribeForPlayer(NetworkPlayer player) => string.Empty;

        protected static string Seconds(float seconds) => Mathf.CeilToInt(seconds).ToString();

        protected void PlaceAtSpawn(NetworkPlayer player)
        {
            var pose = GetSpawnPose(player.Slot);
            player.Teleport(pose.position, pose.rotation);
        }
    }
}
