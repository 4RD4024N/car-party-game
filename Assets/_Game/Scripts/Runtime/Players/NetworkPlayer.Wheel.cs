using CarParty.Core;
using CarParty.Modes;
using Unity.Netcode;
using UnityEngine;

namespace CarParty.Players
{
    // The lobby's prize wheel. The player's own machine holds the save, so it draws the car; the host gives the wheel to one
    // player at a time; the turn is spent only when the host's answer says it spins.
    public partial class NetworkPlayer
    {
        const float WheelReach = 25f;

        /// <summary>The car's own machine: hit the wheel's button this hard (m/s), <paramref name="slice"/> (an index in WheelTickets.Cars) drawn.</summary>
        public void HitWheel(float speed, int slice, float within)
        {
            if (IsSpawned && IsOwner && !IsBot) WheelHitRpc(speed, (byte)slice, within);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        void WheelHitRpc(float speed, byte slice, float within)
        {
            if (!GameManager.Instance || GameManager.Instance.State != GameState.Lobby || !IsInWorld) return;
            var wheel = PrizeWheel.Active;
            if (!wheel || slice >= WheelTickets.Cars.Length || !float.IsFinite(speed) || !float.IsFinite(within)) return;
            if (Vector3.Distance(transform.position, wheel.transform.position) > WheelReach) return;
            speed = Mathf.Clamp(speed, 0f, WheelSpin.HardestHit);
            if (wheel.Claim(speed)) WheelSpinRpc(speed, slice, Mathf.Clamp(within, -1f, 1f));
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void WheelSpinRpc(float speed, byte slice, float within)
        {
            // kept at once: leaving before the wheel stops loses nothing
            if (IsOwner && !IsBot && !WheelTickets.Take(slice)) Debug.LogWarning("[PrizeWheel] it spun without a turn to spend");
            if (PrizeWheel.Active) PrizeWheel.Active.Spin(this, speed, slice, within);
        }
    }
}
