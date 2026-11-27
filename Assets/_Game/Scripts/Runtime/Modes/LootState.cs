using Unity.Netcode;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// What <see cref="CopsAndRobbersMode"/> shows everyone: which loot bags lie on the streets (a bit per loot point)
    /// and whether the drop-off zones are lit. Written by the host, replicated; every machine shows its loot objects
    /// to match and spins the bags.
    /// </summary>
    public class LootState : NetworkBehaviour
    {
        [SerializeField] GameObject[] loot = System.Array.Empty<GameObject>();
        [SerializeField] GameObject[] dropZones = System.Array.Empty<GameObject>();
        [SerializeField] float spinSpeed = 90f;

        readonly NetworkVariable<int> lootMask = new();
        readonly NetworkVariable<bool> zonesLit = new();
        int shownMask = -1;
        int shownZones = -1;

        public int LootMask => lootMask.Value;

        /// <summary>Host: which loot points have a bag (bit i = loot point i).</summary>
        public void SetLoot(int mask)
        {
            if (IsServer && lootMask.Value != mask) lootMask.Value = mask;
        }

        /// <summary>Host: light the drop-off zones (while the mode runs).</summary>
        public void SetZonesLit(bool lit)
        {
            if (IsServer && zonesLit.Value != lit) zonesLit.Value = lit;
        }

        void Update()
        {
            int mask = IsSpawned ? lootMask.Value : 0;
            if (mask != shownMask)
            {
                shownMask = mask;
                for (int i = 0; i < loot.Length; i++)
                    if (loot[i]) loot[i].SetActive((mask & (1 << i)) != 0);
            }
            int zones = IsSpawned && zonesLit.Value ? 1 : 0;
            if (zones != shownZones)
            {
                shownZones = zones;
                foreach (var zone in dropZones)
                    if (zone) zone.SetActive(zones == 1);
            }

            // Each bag floats and turns at its own pace (from where it lies), never all in step.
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
