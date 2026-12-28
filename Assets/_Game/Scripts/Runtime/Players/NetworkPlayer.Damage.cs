using CarParty.Cars;
using Unity.Netcode;

namespace CarParty.Players
{
    /// <summary>Keeps the car's damage alike on every machine (CarDamage.Sync).</summary>
    public partial class NetworkPlayer
    {
        CarDamage damage;
        int damageBuild = -1;
        bool damageAsked;

        void SyncDamage()
        {
            if (!damage && !TryGetComponent(out damage)) return;
            damage.FollowsOwner = !IsOwner;
            if (IsOwner)
            {
                uint lost = damage.LostPieces;
                if (lost != lostPieces.Value) lostPieces.Value = lost;
                return;
            }
            if (!damage.HasBody) return;
            if (damageBuild != damage.Builds)
            {
                // a new body is whole; its owner's may not be
                damageBuild = damage.Builds;
                if (lostPieces.Value != 0) damage.MatchPiecesQuietly(lostPieces.Value);
            }
            if (damageAsked || IsServer) return;
            damageAsked = true;
            AskDamageRpc();
        }

        void OnLostPiecesChanged(uint before, uint now)
        {
            // a body not looked at yet takes them all at once in SyncDamage
            if (!IsOwner && damage && damageBuild == damage.Builds) damage.MatchPieces(before, now);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        void AskDamageRpc(RpcParams rpcParams = default)
        {
            if (!damage) return;
            var hits = damage.Taken;
            if (hits.Length > 0) DamageSoFarRpc(hits, RpcTarget.Single(rpcParams.Receive.SenderClientId, RpcTargetUse.Temp));
        }

        [Rpc(SendTo.SpecifiedInParams, InvokePermission = RpcInvokePermission.Server)]
        void DamageSoFarRpc(HitRecord[] hits, RpcParams rpcParams)
        {
            if (damage && !IsOwner) damage.CatchUp(hits, lostPieces.Value, MaxImpact);
        }
    }
}
