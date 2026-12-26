using Unity.Netcode;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>Which loot bags lie on the streets (a bit per loot point) and which getaway is open; host-written, replicated</summary>
    public class LootState : NetworkBehaviour
    {
        [SerializeField] GameObject[] loot = System.Array.Empty<GameObject>();
        [SerializeField] GameObject[] dropZones = System.Array.Empty<GameObject>();
        [SerializeField] float spinSpeed = 90f;

        readonly NetworkVariable<int> lootMask = new();
        readonly NetworkVariable<sbyte> openZone = new(-1);
        int shownMask = -1;
        // a ring round each bag that has lain on the street, made when it first does: the map stands by then
        LootPad[] pads = System.Array.Empty<LootPad>();
        int shownZone = int.MinValue;

        public int LootMask => lootMask.Value;

        /// <summary>Host: which loot points have a bag (bit i = loot point i).</summary>
        public void SetLoot(int mask)
        {
            if (IsServer && lootMask.Value != mask) lootMask.Value = mask;
        }

        /// <summary>The getaway that is open (its place in the mode's drop zones), or -1.</summary>
        public int OpenZone => IsSpawned ? openZone.Value : -1;

        /// <summary>Host: opens a getaway, the only one lit; -1 for none.</summary>
        public void SetOpenZone(int zone)
        {
            if (IsServer && openZone.Value != zone) openZone.Value = (sbyte)zone;
        }

        /// <summary>Any machine, every frame: no bag is being loaded, but for those told with <see cref="ShowLoad"/>.</summary>
        public void ClearLoads()
        {
            foreach (var pad in pads) pad?.SetLoad(0f);
        }

        public void ShowLoad(int bag, float share)
        {
            if (bag >= 0 && bag < pads.Length) pads[bag]?.SetLoad(share);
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
            pads[i] ??= new LootPad(loot[i].transform, CopsRules.LoadReach);
            pads[i].Empty();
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
                    loot[i].SetActive(lies);
                }
            }
            int open = OpenZone;
            if (open != shownZone)
            {
                shownZone = open;
                for (int i = 0; i < dropZones.Length; i++)
                    if (dropZones[i]) dropZones[i].SetActive(i == open);
            }

            foreach (var pad in pads) pad?.Tick(Time.deltaTime);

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
