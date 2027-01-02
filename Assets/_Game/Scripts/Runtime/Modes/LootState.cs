using Unity.Netcode;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>Which loot bags lie on the streets (a bit per loot point) and how many of the round's have been delivered; host-written, replicated</summary>
    public class LootState : NetworkBehaviour
    {
        [SerializeField] GameObject[] loot = System.Array.Empty<GameObject>();
        [SerializeField] GameObject[] dropZones = System.Array.Empty<GameObject>();
        [SerializeField] float spinSpeed = 90f;

        readonly NetworkVariable<int> lootMask = new();
        readonly NetworkVariable<byte> delivered = new();
        readonly NetworkVariable<byte> bags = new();
        int shownMask = -1;
        // a ring round each bag that has lain on the street, made when it first does: the map stands by then
        LootPad[] pads = System.Array.Empty<LootPad>();
        bool? shownZones;

        public int LootMask => lootMask.Value;

        /// <summary>Host: which loot points have a bag (bit i = loot point i).</summary>
        public void SetLoot(int mask)
        {
            if (IsServer && lootMask.Value != mask) lootMask.Value = mask;
        }

        /// <summary>Bags brought to a delivery point this round.</summary>
        public int Delivered => IsSpawned ? delivered.Value : 0;

        /// <summary>The round's bags in all; 0 while none is played. The delivery points are lit as long as there are some.</summary>
        public int Bags => IsSpawned ? bags.Value : 0;

        /// <summary>Host: how far the round is.</summary>
        public void SetCount(int brought, int all)
        {
            if (!IsServer) return;
            if (delivered.Value != brought) delivered.Value = (byte)brought;
            if (bags.Value != all) bags.Value = (byte)all;
        }

        void ShowPad(int i)
        {
            if (pads.Length != loot.Length)
            {
                foreach (var pad in pads) pad?.Destroy();
                pads = new LootPad[loot.Length];
            }
            // another map's bags took this place
            if (pads[i] is { Gone: true })
            {
                pads[i].Destroy();
                pads[i] = null;
            }
            pads[i] ??= new LootPad(loot[i].transform, CopsRules.BagReach);
        }

        public override void OnDestroy()
        {
            foreach (var pad in pads) pad?.Destroy();
            base.OnDestroy();
        }

        void Update()
        {
            int mask = IsSpawned ? lootMask.Value : 0;
            if (mask != shownMask)
            {
                shownMask = mask;
                for (int i = 0; i < loot.Length; i++)
                {
                    if (!loot[i]) continue;
                    bool lies = (mask & (1 << i)) != 0;
                    if (lies && !loot[i].activeSelf) ShowPad(i);
                    // taken by somebody, not put away with the round
                    if (!lies && loot[i].activeSelf && Bags > 0) Audio.SoundBank.PlayAt(Audio.SoundBank.PickupBox, loot[i].transform.position, 0.9f);
                    loot[i].SetActive(lies);
                }
            }
            bool open = Bags > 0;
            if (open != shownZones)
            {
                shownZones = open;
                foreach (var zone in dropZones) if (zone) zone.SetActive(open);
            }

            // each bag bobs at its own pace, never in step
            float time = Time.time;
            foreach (var bag in loot)
            {
                if (!bag || !bag.activeSelf || bag.transform.childCount == 0) continue;
                var sack = bag.transform.GetChild(0);
                float seed = CarParty.Fx.IdleMotion.Seed(bag.transform.position);
                sack.localRotation = Quaternion.Euler(0f, time * spinSpeed * (0.8f + 0.004f * seed) + seed * 37f, 0f);
                sack.localPosition = new Vector3(0f, 1.2f + 0.2f * CarParty.Fx.IdleMotion.Drift(time, seed, 0.6f), 0f);
            }
        }
    }
}
