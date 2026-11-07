using System.Collections.Generic;
using CarParty.Fx;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// The floating market's canal: a car that goes over the side hits the water with a splash (a burst of foam and a
    /// ring running out over the water), seen on every machine from its own copy of the cars - the elimination's
    /// look, a moment before the sumo takes the car out further down.
    /// </summary>
    public class SumoMarketSplash : MonoBehaviour
    {
        [Tooltip("The water's surface (world height).")]
        [SerializeField] float waterLevel;
        [SerializeField] Vector3 centre;
        [Tooltip("Splashes this near the centre only (m).")]
        [SerializeField] float reach = 140f;

        static readonly Color Foam = new(0.88f, 0.97f, 0.95f);
        static readonly Color Spray = new(0.66f, 0.88f, 0.84f);
        const float Lip = 0.25f;       // the car's origin this far above the water: it touches
        const float MaxDrop = 3f;      // further in one frame: a teleport, not a fall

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
            if (!FxBursts.Paint(at, 3.4f, Foam)) return;
            FxBursts.After(0.14f, () => FxBursts.Paint(at + Vector3.up * 0.15f, 2.2f, Spray));
        }
    }
}
