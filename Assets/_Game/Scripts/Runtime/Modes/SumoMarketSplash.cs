using System.Collections.Generic;
using CarParty.Fx;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>Canal water for the market: a car going over the side makes a foam burst and ring, shown on every machine.</summary>
    public class SumoMarketSplash : MonoBehaviour
    {
        [Tooltip("The water's surface (world height).")]
        [SerializeField] float waterLevel;
        [SerializeField] Vector3 centre;
        [Tooltip("Splashes this near the centre only (m).")]
        [SerializeField] float reach = 140f;

        const float Lip = 0.25f; // origin height above water at contact
        const float MaxDrop = 3f; // a bigger one-frame drop is a teleport

        readonly Dictionary<NetworkPlayer, float> lastHeight = new();

        public void Configure(float waterLevel, Vector3 centre, float reach)
        {
            this.waterLevel = waterLevel;
            this.centre = centre;
            this.reach = reach;
        }

        void OnDisable() => lastHeight.Clear();

        void Update()
        {
            float line = waterLevel + Lip;
            foreach (var player in NetworkPlayer.All)
            {
                if (!player) continue;
                Vector3 p = player.transform.position;
                if (player.IsInWorld && lastHeight.TryGetValue(player, out float was) && was > line && p.y <= line && was - p.y < MaxDrop)
                {
                    Vector3 flat = p - centre;
                    flat.y = 0f;
                    if (flat.sqrMagnitude < reach * reach) Splash(new Vector3(p.x, waterLevel + 0.05f, p.z));
                }
                lastHeight[player] = p.y;
            }
        }

        static void Splash(Vector3 at)
        {
            FxBursts.Water(at, 4.6f);
        }
    }
}
