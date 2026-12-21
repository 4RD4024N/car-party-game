using CarParty.Players;
using Unity.Netcode;
using UnityEngine;

namespace CarParty.Core
{
    // the loading screen's ENTER: the round starts once every player has the map and has said they are ready (read the
    // rules), or a while after the last one loaded, so nobody is held up by someone away from the keyboard
    public partial class GameManager
    {
        /// <summary>Seconds after everyone has the map before the round starts without the last ENTERs.</summary>
        public const float ReadyWait = 25f;

        // a bit per player slot: pressed ENTER on this loading screen
        readonly NetworkVariable<ulong> playReady = new();
        // server time the round starts by itself (negative while someone is still loading)
        readonly NetworkVariable<double> playReadyDeadline = new(-1.0);

        public bool IsReadyToPlay(NetworkPlayer player) =>
            player && (player.IsBot || player.Slot is >= 0 and < 64 && (playReady.Value & (1UL << player.Slot)) != 0);

        /// <summary>Seconds until the round starts without the rest, -1 while someone is still loading.</summary>
        public float ReadyWaitRemaining => playReadyDeadline.Value < 0.0 ? -1f : RemainingUntil(playReadyDeadline.Value);

        /// <summary>The local player pressed ENTER on the loading screen.</summary>
        public void PressReadyToPlay()
        {
            if (State != GameState.Loading || !IsSpawned) return;
            ReadyToPlayRpc(map.Value.Token);
        }

        [Rpc(SendTo.Server)]
        void ReadyToPlayRpc(int token, RpcParams rpcParams = default)
        {
            if (State != GameState.Loading || token != map.Value.Token) return;
            ulong sender = rpcParams.Receive.SenderClientId;
            foreach (var p in Players)
                if (p && !p.IsBot && p.OwnerClientId == sender && p.Slot is >= 0 and < 64)
                    playReady.Value |= 1UL << p.Slot;
        }

        bool EveryoneReadyToPlay
        {
            get
            {
                // test runs have nobody at the keyboard
                if (Application.isBatchMode) return true;
                foreach (var p in Players)
                    if (p && !IsReadyToPlay(p)) return false;
                return true;
            }
        }

        void ResetPlayReady()
        {
            playReady.Value = 0;
            playReadyDeadline.Value = -1.0;
        }
    }
}
